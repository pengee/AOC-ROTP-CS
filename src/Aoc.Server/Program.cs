using Aoc.Services.Launcher;
using Aoc.Services.Tether;
using Aoc.Services.XClient;
using Aoc.Services.Auth;
using Aoc.GameServer;
using Aoc.GameServer.World;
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
store.Initialize(); // idempotent; schema + default world guaranteed at boot (before r121b
                    // the every-boot catalog import did this implicitly)
builder.Services.AddSingleton<IEmulatorStore>(store);

// r121 GENERIC ABILITY CATALOG (docs/plans/PLAN - Generic Ability Catalog.md), r121b
// ONE-SHOT IMPORT COMMAND (user decision: importing must not be part of running the
// server): `dotnet run --project src/Aoc.Server -- import-abilities [path]` imports the
// extraction artifact (Debugging/dbc_export_abilities.py generates SeedData/abilities.json
// from the client's CacheDB.dbc; the CHECKED-IN SeedData/ dir, NOT the git-ignored
// runtime data/) into the store's Abilities table and EXITS before any port binds. Re-run
// it after regenerating the artifact (idempotent upsert). Path precedence for the command:
// positional arg > AOC_ABILITY_CATALOG_PATH (CLI > env) > content-root/SeedData default.
// The artifact is the hand-off; SQLite is the only runtime store (the server reads the
// table via the AbilityCatalog snapshot, never the JSON).
string catalogDefault = Path.Combine(builder.Environment.ContentRootPath, "SeedData", "abilities.json");
if (AbilityCatalogImport.IsImportCommand(args))
{
    AbilityCatalogImport.Result imported = AbilityCatalogImport.Run(store,
        AbilityCatalogImport.ImportPathFrom(args,
            GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_ABILITY_CATALOG_PATH, catalogDefault)));
    Console.Error.WriteLine(imported.Found
        ? $"[IMPORT] ABILITY CATALOG: {imported.Imported} rows from {imported.ResolvedPath} ({imported.GuidResolved} guid-resolved, {imported.CooldownResolved} cooldown-resolved, {imported.GuidConflictsDropped} guid conflicts downgraded) - server NOT started"
        : $"[IMPORT] ABILITY CATALOG: artifact NOT FOUND at {imported.ResolvedPath} - nothing imported");
    // Nothing is live yet (no ports bound, no services): Exit is safe, and it keeps the
    // top-level body reachable to the compiler (a mid-file `return` = CS0162 everywhere).
    Environment.Exit(imported.Found ? 0 : 1);
}
// Server mode: boot NEVER imports. An empty table is a valid state (statics + knobs
// carry, byte-identical baseline) - point at the one-shot command anyway.
if (store.GetAbilities().Count == 0)
{
    Console.Error.WriteLine("[HOST] ABILITY CATALOG: store EMPTY (statics + knobs carry) - seed once with: dotnet run --project src/Aoc.Server -- import-abilities");
}

// Register all emulators as singletons — stateless and cheap to construct.
builder.Services.AddSingleton<AuthEmulator>();
builder.Services.AddSingleton<LauncherEmulator>();
builder.Services.AddSingleton<Aoc.Services.Tether.TetherSession>();
XClientEmulator xclientEmulator = new XClientEmulator("data/characters.json", store);
// r107d: the AOC_SESSION_STATE gate (off|raw|b64) resolves AT CALL TIME in the session surfaces
// (Auth/Launcher/XClient all arm - see SessionStateGate). Do NOT read the env here: the r107c
// construction-time read produced an off/raw split in the host console (wiring bug, user run).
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
// r107d: the launcher surface answers an armed SessionOpen with the roster session-state.
app.Services.GetRequiredService<LauncherEmulator>().StateProvider = xclientEmulator.BuildArmedPlayerSessionState;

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
// r107d: the auth surface answers an armed SessionOpen with the roster session-state.
authEmu.StateProvider = xclientEmulator.BuildArmedPlayerSessionState;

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
