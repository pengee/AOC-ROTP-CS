// Runnable emulator host. Serves the Auth, Launcher and Tether gRPC services
// (the emulator subset of ICS). Bindings are configurable via the usual
// ASP.NET Core config: env DOTNET_ / ASPNETCORE_ vars or appsettings.json.
// Defaults: HTTP/2 on port 5000 (http) and 5001 (https).

using Aoc.Services.Auth;
using Aoc.Services.Launcher;
using Aoc.Services.Tether;
using Aoc.Services.XClient;
using Aoc.Tether;
using Aoc.GameServer;
using Aoc.Store;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    // HTTP/1.1 for launcher auth endpoints; HTTPS+HTTP2 for gRPC (UE5 client requires TLS).
    int httpPort = builder.Configuration.GetValue<int>("HttpPort", 5000);
    options.ListenAnyIP(httpPort, o => o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1);

    int grpcPort = builder.Configuration.GetValue<int>("GrpcPort", 5001);
    options.ListenAnyIP(grpcPort, o =>
    {
        o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1AndHttp2;
        o.UseHttps(Aoc.Server.IcsCertificateLoader.LoadOrCreate(builder.Configuration));
    });
});

builder.Services.AddGrpc(options =>
{
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

// Persistent store (EF Core + SQLite). A single file is the source of truth
// for characters/worlds and the active selection, shared by the XClient
// gRPC service (writes) and the UDP game server (spawn reads). It lives in
// <content-root>/data/emulator.db (gitignored, see .gitignore); override via
// the EmulatorDb config key (e.g. EmulatorDb=data/emulator.db).
string dbFile = builder.Configuration["EmulatorDb"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "data", "emulator.db");
Directory.CreateDirectory(Path.GetDirectoryName(dbFile)!);
CharacterStore store = new CharacterStore($"Data Source={dbFile}");
builder.Services.AddSingleton<IEmulatorStore>(store);

// The emulators are stateless and cheap to construct; register as singletons
// so a single instance serves all calls. XClientEmulator takes the store so
// character writes and play selections are persisted.
builder.Services.AddSingleton<AuthEmulator>();
builder.Services.AddSingleton<LauncherEmulator>();
builder.Services.AddSingleton<Aoc.Services.Tether.TetherSession>();
builder.Services.AddSingleton(sp => new XClientEmulator("data/characters.json", sp.GetRequiredService<IEmulatorStore>()));

// UDP tether transport — the real transport the game client (AOCClient.exe) speaks.
// It delivers the auth tags + advertises the ICS gRPC endpoint (our own host).
int httpPort = builder.Configuration.GetValue<int>("HttpPort", 5000);
int grpcPort = builder.Configuration.GetValue<int>("GrpcPort", 5001);
int tetherPort = builder.Configuration.GetValue<int>("TetherPort", 19021);
UdpTetherServer tetherServer = new UdpTetherServer(new TetherAuthTags(), tetherPort, "127.0.0.1", grpcPort);
tetherServer.Start();

WebApplication app = builder.Build();

// Stamp the actual (runtime) UDP tether port onto the launcher connection-infos
// reply so AOCClient.exe is told where to open its tether.
app.Services.GetRequiredService<LauncherEmulator>().TetherPort = tetherServer.Port;

app.Lifetime.ApplicationStopping.Register(() => tetherServer.Stop());

// Live-world game-server transport (UDP 7229): StatelessConnect handshake +
// Session-G player spawn (PC/Pawn/PlayerState) replication. The host owns the
// NetGuid allocator, actor registry, visibility + broadcast manager, and the
// native connect sequencer that emits the spawn bunches after handshake.
GameServerHost gameServerHost = new GameServerHost(null, store);
gameServerHost.Start();

// Reconcile the game-server port end-to-end: tell the XClient PlayReply and the
// Launcher launch args the real UDP endpoint (7229, not the hardwired 7777) so
// the client connects to the correct port.
int gamePort = gameServerHost.Port;
app.Services.GetRequiredService<XClientEmulator>().SetGameAddress("127.0.0.1", gamePort);
app.Services.GetRequiredService<LauncherEmulator>().GameServerPort = gamePort;

app.Lifetime.ApplicationStopping.Register(() => gameServerHost.Stop());

app.MapGrpcService<AuthServiceImpl>();
app.MapGrpcService<LauncherServiceImpl>();
app.MapGrpcService<TetherServiceImpl>();
app.MapGrpcService<XClientServiceImpl>();

// Minimal health/liveness endpoint (HTTP/1.1) so the host can be probed.
app.MapGet("/", () => $"AoC-ROTP-CS emulator host. HTTP auth: {httpPort}. gRPC: {grpcPort}. UDP tether: {tetherServer.Port}. UDP game server: {gameServerHost.Port}.");

// HTTP auth endpoint — matches the JSON schema the C++ launcher (launcher_main.cpp)
// sends: POST /api/v1/auth/login with {"username":"x","password":"y"} →
// {"access_token":"..."}.  Used by Aoc.Launcher and the original C++ launcher.exe.
// The gRPC AuthService handles the real ICS client; this is a convenience bridge
// for launcher-initiated auth (no gRPC dependency in the launcher).
AuthEmulator authEmu = app.Services.GetRequiredService<AuthEmulator>();

app.MapPost("/api/v1/auth/login", (AuthLoginRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
    {
        return Results.Unauthorized();
    }
    string token = authEmu.GenerateJwt("auth");
    return Results.Ok(new { access_token = token });
});

app.MapPost("/api/v1/auth/register", (AuthLoginRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
    {
        return Results.BadRequest(new { message = "Username and password required." });
    }
    string token = authEmu.GenerateJwt("auth");
    return Results.Ok(new { access_token = token });
});

app.Logger.LogInformation("UDP tether transport bound on port {TetherPort}", tetherServer.Port);
app.Logger.LogInformation("gRPC endpoint 127.0.0.1:{GrpcPort}", grpcPort);
app.Logger.LogInformation("HTTP auth 127.0.0.1:{HttpPort}", httpPort);
app.Logger.LogInformation("UDP game server bound on port {GamePort}", gameServerHost.Port);

app.Run();

record AuthLoginRequest(string Username, string Password);

// Make the entry-point type reachable by the integration-test project
// (WebApplicationFactory<Program>) under .NET 9, which is stricter than .NET 10.
public partial class Program;
