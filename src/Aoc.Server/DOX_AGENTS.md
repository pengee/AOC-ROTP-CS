# DOX — Aoc.Server

## Purpose

Composition root for the emulator host. Configures Kestrel (dual-port: 5000 HTTP/1.1, 5001 HTTPS+HTTP/2), registers all gRPC services, loads TLS certificates, starts `UdpTetherServer`, and starts `GameServerHost`. Entry point for the running emulator.

## Ownership

- `Program.cs` — Kestrel config, gRPC registration, `GameServerHost` startup, port wiring
- `IcsCertificateLoader.cs` — TLS cert loader: PEM/CRT+KEY paths, self-signed fallback, Schannel persistence
- `certs/` — TLS certificates and OpenSSL config (gitignored except `.cnf` files and scripts)
- `data/` — Seed data (`characters.json`), SQLite database (`emulator.db`, gitignored)
- `Properties/launchSettings.json` — VS launch profile (ASPNETCORE_ENVIRONMENT=Development)

## Local Contracts

- **`Program.cs` is `public partial class Program`** — required for `WebApplicationFactory<Program>` to work under net9.
- **Port split is load-bearing.** 5000 = HTTP/1.1 REST only (launcher login). 5001 = HTTPS, `Http1AndHttp2` (client's REST + gRPC). The tether `AuthEndpoint` tag points at 5001. Do not collapse these.
- **TLS cert needs `SAN: IP:127.0.0.1`** + a CA the Windows cert store trusts. `IcsCertificateLoader.PersistForSchannel` handles this. See `certs/regenerate.ps1`.
- **`EmulatorDb` config key** sets SQLite path (default: `data/emulator.db` under content root). Override via config.
- **Do not add service logic to `Program.cs`.** Services register via their `*ServiceImpl` classes; `Program.cs` wires them only.
- **`UseSharedCompilation=false`** in `Directory.Build.props` — do not remove (Roslyn build server causes stale generated file errors).

## Work Guidance

- New gRPC service? Register it in `Program.cs` with `services.AddGrpc()` and `app.MapGrpcService<T>()`.
- Cert trouble? Run `certs/regenerate.ps1` from an admin PowerShell to regenerate CA + server certs.

## Verification

```
dotnet test src/Aoc.Server.Tests
```

Includes: `CleartextGrpcTests`, `HostGrpcTests` (WebApplicationFactory integration).

## Child DOX Index

None. Single project, no subdirectories with distinct contracts.
