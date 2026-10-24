using Aoc.Services.Launcher;
using Aoc.Services.Tether;
using Aoc.Services.XClient;
using Aoc.Services.Auth;
using Aoc.GameServer;
using Aoc.Tether;
using Aoc.Store;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    // HTTP/1.1 for launcher REST auth endpoints; HTTPS+HTTP2 for gRPC (UE5 client requires TLS).
    int httpPort = builder.Configuration.GetValue<int>("HttpPort", 5000);
    options.ListenAnyIP(httpPort, o => o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1);

    // HTTPS+HTTP2 for gRPC — the UE5 client connects to port 5001 for both REST and gRPC.
    int grpcPort = builder.Configuration.GetValue<int>("GrpcPort", 5001);
    options.ListenAnyIP(grpcPort, o =>
    {
        // Http1AndHttp2 is required because the client's REST login uses HTTP/1.1 on the same port.
        o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1AndHttp2;
        o.UseHttps(Aoc.Server.IcsCertificateLoader.LoadOrCreate(builder.Configuration));
    });
});

// Enable detailed gRPC errors in development for debugging.
builder.Services.AddGrpc(options =>
{
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

// Persistent store (EF Core + SQLite): single-file source of truth for characters, worlds, and active selection.
string dbFile = builder.Configuration["EmulatorDb"] ?? Path.Combine(builder.Environment.ContentRootPath, "data", "emulator.db");
Directory.CreateDirectory(Path.GetDirectoryName(dbFile)!);
CharacterStore store = new CharacterStore($"Data Source={dbFile}");
builder.Services.AddSingleton<IEmulatorStore>(store);

// Register all emulators as singletons — stateless and cheap to construct.
builder.Services.AddSingleton<AuthEmulator>();
builder.Services.AddSingleton<LauncherEmulator>();
builder.Services.AddSingleton<Aoc.Services.Tether.TetherSession>();
XClientEmulator xclientEmulator = new XClientEmulator("data/characters.json", store);
builder.Services.AddSingleton(xclientEmulator);

// UDP tether transport — the real transport the game client (AOCClient.exe) speaks.
int httpPort = builder.Configuration.GetValue<int>("HttpPort", 5000);
int grpcPort = builder.Configuration.GetValue<int>("GrpcPort", 5001);
int tetherPort = builder.Configuration.GetValue<int>("TetherPort", 19021);
UdpTetherServer tetherServer = new UdpTetherServer(new TetherAuthTags(), tetherPort, "127.0.0.1", grpcPort);
tetherServer.Start();

WebApplication app = builder.Build();

// Stamp the actual runtime UDP tether port onto the launcher connection-infos reply.
app.Services.GetRequiredService<LauncherEmulator>().TetherPort = tetherServer.Port;

app.Lifetime.ApplicationStopping.Register(() => tetherServer.Stop());

// Live-world game-server transport (UDP 7229): StatelessConnect handshake + Session-G player spawn.
GameServerHost gameServerHost = new GameServerHost(null, store, xclientEmulator);
gameServerHost.Start();

// Reconcile the game-server port end-to-end: tell XClient PlayReply and Launcher launch args the real UDP endpoint.
int gamePort = gameServerHost.Port;
app.Services.GetRequiredService<XClientEmulator>().SetGameAddress("127.0.0.1", gamePort);
app.Services.GetRequiredService<LauncherEmulator>().GameServerPort = gamePort;

app.Lifetime.ApplicationStopping.Register(() => gameServerHost.Stop());

// Register all gRPC service implementations with the ASP.NET Core host.
app.MapGrpcService<AuthServiceImpl>();
app.MapGrpcService<LauncherServiceImpl>();
app.MapGrpcService<TetherServiceImpl>();
app.MapGrpcService<XClientServiceImpl>();

// Minimal health/liveness endpoint (HTTP/1.1) so the host can be probed.
app.MapGet("/", () => $"AoC-ROTP-CS emulator host. HTTP auth: {httpPort}. gRPC: {grpcPort}. UDP tether: {tetherServer.Port}. UDP game server: {gameServerHost.Port}.");

// HTTP auth endpoint — convenience bridge for launcher-initiated auth (no gRPC dependency in the launcher).
AuthEmulator authEmu = app.Services.GetRequiredService<AuthEmulator>();

// POST /api/v1/auth/login — matches the JSON schema the C++ launcher sends.
app.MapPost("/api/v1/auth/login", (AuthLoginRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
    {
        return Results.Unauthorized();
    }
    string token = authEmu.GenerateJwt("auth");
    return Results.Ok(new { access_token = token });
});

// POST /api/v1/auth/register — stub registration that returns a JWT token.
app.MapPost("/api/v1/auth/register", (AuthLoginRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
    {
        return Results.BadRequest(new { message = "Username and password required." });
    }
    string token = authEmu.GenerateJwt("auth");
    return Results.Ok(new { access_token = token });
});

// Print the bound ports to stderr for operator visibility.
Console.Error.WriteLine($"UDP tether transport bound on port {tetherServer.Port}");
Console.Error.WriteLine($"gRPC endpoint 127.0.0.1:{grpcPort}");
Console.Error.WriteLine($"HTTP auth 127.0.0.1:{httpPort}");
Console.Error.WriteLine($"UDP game server bound on port {gameServerHost.Port}");

app.Run();

/// <summary>
/// Request record for the HTTP auth login/register endpoints.
/// </summary>
record AuthLoginRequest(string Username, string Password);

// Make the entry-point type reachable by WebApplicationFactory<Program> under .NET 9.
public partial class Program;
