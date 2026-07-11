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

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    // gRPC requires HTTP/2; the launcher auth endpoints use HTTP/1.1 POSTs.
    // Accept both so the launcher (HttpClient) and gRPC clients both work.
    var httpPort = builder.Configuration.GetValue<int>("HttpPort", 5000);
    options.ListenAnyIP(httpPort, o => o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1AndHttp2);
});

builder.Services.AddGrpc(options =>
{
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

// Persistent store (EF Core + SQLite). A single file is the source of truth
// for characters/worlds and the active selection, shared by the XClient
// gRPC service (writes) and the UDP game server (spawn reads). The
// file lives on the temp volume (which supports SQLite file locking, unlike
// some overlay mounts); override via the EmulatorDb config key if needed.
var dbFile = builder.Configuration["EmulatorDb"] ?? Path.GetTempFileName();
var store = new CharacterStore($"Data Source={dbFile}");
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
var httpPort = builder.Configuration.GetValue<int>("HttpPort", 5000);
var tetherPort = builder.Configuration.GetValue<int>("TetherPort", 19021);
var tetherServer = new UdpTetherServer(new TetherAuthTags(), tetherPort, "127.0.0.1", httpPort);
tetherServer.Start();

var app = builder.Build();

// Stamp the actual (runtime) UDP tether port onto the launcher connection-infos
// reply so AOCClient.exe is told where to open its tether.
app.Services.GetRequiredService<LauncherEmulator>().TetherPort = tetherServer.Port;

app.Lifetime.ApplicationStopping.Register(() => tetherServer.Stop());

// Live-world game-server transport (UDP 7229): StatelessConnect handshake +
// Session-G player spawn (PC/Pawn/PlayerState) replication. The host owns the
// NetGuid allocator, actor registry, visibility + broadcast manager, and the
// native connect sequencer that emits the spawn bunches after handshake.
var gameServerHost = new GameServerHost(null, store);
gameServerHost.Start();

// Reconcile the game-server port end-to-end: tell the XClient PlayReply and the
// Launcher launch args the real UDP endpoint (7229, not the hardwired 7777) so
// the client connects to the correct port.
var gamePort = gameServerHost.Port;
app.Services.GetRequiredService<XClientEmulator>().SetGameAddress("127.0.0.1", gamePort);
app.Services.GetRequiredService<LauncherEmulator>().GameServerPort = gamePort;

app.Lifetime.ApplicationStopping.Register(() => gameServerHost.Stop());

app.MapGrpcService<AuthServiceImpl>();
app.MapGrpcService<LauncherServiceImpl>();
app.MapGrpcService<TetherServiceImpl>();
app.MapGrpcService<XClientServiceImpl>();

// Minimal health/liveness endpoint (HTTP/1.1) so the host can be probed.
app.MapGet("/", () => $"AoC-ROTP-CS emulator host. gRPC endpoints: AuthService, LauncherService, TetherService, XClientService. UDP tether: {tetherServer.Port}. UDP game server: {gameServerHost.Port}.");

// HTTP auth endpoint — matches the JSON schema the C++ launcher (launcher_main.cpp)
// sends: POST /api/v1/auth/login with {"username":"x","password":"y"} →
// {"access_token":"..."}.  Used by Aoc.Launcher and the original C++ launcher.exe.
// The gRPC AuthService handles the real ICS client; this is a convenience bridge
// for launcher-initiated auth (no gRPC dependency in the launcher).
var authEmu = app.Services.GetRequiredService<AuthEmulator>();

app.MapPost("/api/v1/auth/login", (AuthLoginRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
        return Results.Unauthorized();
    var token = authEmu.GenerateJwt("auth");
    return Results.Ok(new { access_token = token });
});

app.MapPost("/api/v1/auth/register", (AuthLoginRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
        return Results.BadRequest(new { message = "Username and password required." });
    var token = authEmu.GenerateJwt("auth");
    return Results.Ok(new { access_token = token });
});

app.Logger.LogInformation("UDP tether transport bound on port {Port}; UDP game server bound on port {GamePort}; advertises ICS endpoint 127.0.0.1:{HttpPort}", tetherServer.Port, gameServerHost.Port, httpPort);

app.Run();

record AuthLoginRequest(string Username, string Password);

// Make the entry-point type reachable by the integration-test project
// (WebApplicationFactory<Program>) under .NET 9, which is stricter than .NET 10.
public partial class Program;
