# AOC-ROTP-CS

A C# / .NET port of **AOC-ROTP** — the Ashes of Creation *Intrepid Client Services (ICS)*
emulator. It re-implements the server-side handshake that the real game client
(`AOCClient.exe`) and launcher expect, so you can drive the client against a local
emulator instead of the live Intrepid backend.

The port is **emulation-only**: it returns canned, deterministic data. It does not
proxy to or simulate the real game world. (Proxy-mode forwarding in the original C++
code was intentionally **not** ported.)

## Status

| Subsystem | State | Notes |
|-----------|-------|-------|
| UE5 wire format (bit reader/writer, packet parser) | ✅ done | `Aoc.Protocol` |
| Stateless-connect handshake (HMAC-SHA1 cookie) | ✅ done | `Aoc.Protocol` |
| gRPC contracts (auth/launcher/tether/xclient) | ✅ done | `Aoc.Contracts` (from `.proto`) |
| Auth emulator (JWT, AuthBegin/Steam/Refresh) | ✅ done | `Aoc.Services` |
| Launcher emulator (connection-infos, NDA, patch) | ✅ done | `Aoc.Services` |
| Tether — gRPC auth-tag handshake | ✅ done | `Aoc.Services` |
| Tether — **real UDP transport** (ARQ) | ✅ done | `Aoc.Tether` |
| XClient emulator (session, worlds, characters, play) | ✅ done | `Aoc.Services` |
| Runnable host (gRPC + UDP) | ✅ done | `Aoc.Server` |
| **Game server — live-world transport** | ✅ done | `Aoc.GameServer` |
| Game-packet framing (38-bit outer, FNetPacketNotify, custom field) | ✅ done | `Aoc.GameServer` |
| StatelessConnect over UDP 7229 | ✅ done | `Aoc.GameServer` |
| NMT (Welcome/Challenge/NetGuidAssign + 25 opcodes) | ✅ done | `Aoc.GameServer` |
| NetGUID allocator / IntrepidNetGuid / PackageMapExporter | ✅ done | `Aoc.GameServer` |
| Actor spawn emitters (PC/Pawn/PlayerState + NameUpdate) | ✅ done | `Aoc.GameServer` |
| World sim (WorldClock, ActorRegistry, BroadcastManager @ 20 Hz) | ✅ done | `Aoc.GameServer` |
| Session-G spawn delivery after handshake | ✅ done | `Aoc.GameServer` |
| Possession / HUD (`ClientRestart` RPC) | ✅ done | `Aoc.GameServer` — generative PossessionEmitter + ClientRestart; landed on every world-entry run since r49 (the old raw-replay-of-captured-tail route is retired); see `docs/STATUS.md` |
| ch19 appearance chain + character customization | 🟡 conversion at the last gate | `Aoc.GameServer` — the 972-983 component window + storage chunk are fully generative on the default path (r85b/r97b); the region's morph block is the LAST live-path captured region: the generative M1 struct writer shipped at r104 (offline bit-exact vs the genuine payload) behind `AOC_SYNTH_MORPH` + `AOC_APPEARANCE_FROM_STORE`, pending the r104 live A/B — PASS closes the Generative Emission Conversion program at 0 emitted-captured; see `docs/RUNBOOK-batch-r104.md` |
| Persistent character/world store (EF Core + SQLite) | ✅ done | `Aoc.Store` |
| Game launcher — console CLI (login, launch, list) | ✅ done | `Aoc.Launcher` |
| Game launcher — WinForms GUI (dark theme, auth, launch) | ✅ done | `Aoc.Launcher.Gui` |
| AES-GCM / NMT channel encryption | ❌ not in scope | absent from the C++ emulator too |

## Requirements

- **.NET 9 SDK / runtime** (the solution targets `net9.0`).
- **Visual Studio 2022 17.12+** (supports .NET 9). Open `AOC-ROTP-CS.sln`.
  - VS 2022 (17.x) *cannot* target .NET 10, which is why the solution is pinned to
    net9.0. (The `.slnx` is also provided but the classic `.sln` is the one to open.)
- On Linux/macOS you can use `dotnet` CLI instead of VS.

## Build & test

```bash
dotnet build src/Aoc.Protocol.Tests src/Aoc.GameServer.Tests   # 0 errors (3 pre-existing warnings)
dotnet test  src/Aoc.Protocol.Tests src/Aoc.GameServer.Tests   # green (counts: docs/STATUS.md)
```

> If you only have the .NET 10 runtime installed (e.g. this dev box), run tests with
> roll-forward: `DOTNET_ROLL_FORWARD=LatestMajor dotnet test AOC-ROTP-CS.sln`.
> A clean `Rebuild` is recommended the first time you open in VS, to clear any stale
> `net10` `obj/` artifacts.

## Run the emulator host

```bash
dotnet run --project src/Aoc.Server
```

The host:
- Serves **HTTP/1.1 REST** on port **5000** — the launcher's `/api/v1/auth/login`
  and a liveness probe on `GET /`.
- Serves an **HTTPS endpoint on port 5001 that speaks both HTTP/1.1 and HTTP/2** — the
  game client REST-auth-logs in here *and* opens its gRPC ICS channel
  (`AuthService`, `LauncherService`, `TetherService`, `XClientService`) here. The
  client takes its gRPC target from the tether `auth_endpoint` tag, which points at
  5001, so REST and gRPC MUST share this one endpoint.
- Starts the **UDP tether transport** on port **19021**.
- Starts the **game-world transport** (`Aoc.GameServer`) on UDP port **7229** — it
  performs the StatelessConnect handshake and, on completion, delivers the Session-G
  spawn bunches (PlayerController / Pawn / PlayerState / NameUpdate) to the client and
  runs a 20 Hz world-replication tick.

### Configuration

Set via environment (`ASPNETCORE_<Name>` or `DOTNET_<Name>`) or `appsettings.json`:

| Key | Default | Purpose |
|-----|---------|---------|
| `HttpPort` | `5000` | HTTP/1.1 REST listen port (launcher login + liveness `GET /`) |
| `GrpcPort` | `5001` | HTTPS endpoint (HTTP/1.1 + HTTP/2). Game-client REST auth login **and** gRPC ICS share this port |
| `TetherPort` | `19021` | UDP tether listen port |
| `GamePort` | `7229` | UDP game-world transport listen port. Advertised to the client via `PlayReply.GameConnectionString` (emulator default is `7777`; the host reconciles it to this value) |
| `EmulatorDb` | `data/emulator.db` | SQLite DB for characters/worlds/selections, created under the server's content root (`src/Aoc.Server/data`, gitignored). Persists across server restarts; override with a fixed path if desired |

The launcher connection-infos reply tells the game client where to open its tether:
`127.0.0.1:7229 -LauncherTetherPort=19021`. The game address advertised by
`PlayReply` is reconciled by the host to `127.0.0.1:7229` (`GamePort`).

### Using the game launcher

Two launchers are provided:

**Console launcher** (`Aoc.Launcher`):
```bash
dotnet run --project src/Aoc.Launcher -- list                    # show configured exes
dotnet run --project src/Aoc.Launcher -- login test222 test      # test credentials
dotnet run --project src/Aoc.Launcher -- launch original         # launch game
dotnet run --project src/Aoc.Launcher -- launch --auto test222:test  # login + launch
```

**WinForms GUI** (`Aoc.Launcher.Gui` / `AocLauncher.exe`): dark-theme port of the C++ launcher. Run from Windows:
```bash
dotnet run --project src/Aoc.Launcher.Gui
```

Both launchers talk HTTP to `Aoc.Server` at `/api/v1/auth/login` (port 5000), then launch `AOCClient.exe` with `-LauncherTetherPort=19021` and the EAC-null env vars.

### Persistence & end-to-end verification

- **Character save/load is verified working.** `CreateCharacter`/`SelectCharacter`
  persist to the SQLite store (`Aoc.Store` / `EmulatorDbContext`) and `GetCharacters`
  reads them back on client reconnect/reload. A real `AOCClient.exe` session created a
  character and saw it again after a client reload — the row, full `CustomizationJson`,
  `RawProfileBytes` and the `Selections` token are all durable on disk.
- **Default DB is `data/emulator.db`** under the server's content root (`src/Aoc.Server/data`,
  gitignored). Characters therefore **persist across server restarts** by default. Override
  the location via the `EmulatorDb` config key (e.g. `EmulatorDb=data/emulator.db`, or the
  `ASPNETCORE_EmulatorDb` env var). `EmulatorDbContext` uses `EnsureCreated()` (no EF
  migrations) — delete the DB file if you change the schema.
- **Full login → in-game flow is verified up to the spawn handshake** against the real
  `AOCClient.exe`: launcher REST login (5000) → tether UDP (19021) → client REST+gRPC on 5001 →
  `GetWorlds` / `GetCharacters` / `SelectCharacter` / `Play` → UDP game handshake (7229) →
  Session-G spawn bunches **delivered**. The spawn bunches are now confirmed sent to the client, but
  the client currently **silently drops the actor-open bunch at parse time** (`Channels:3`, no
  `PlayerPawn_C` / `ServerAcknowledgePossession`) — see `docs/STATUS.md` (open items) and
  `docs/RUNBOOK-live-client.md` for the live-client investigation. The client requires a trusted
  TLS cert (see cert notes below).

## Solution layout

```
AOC-ROTP-CS.sln            classic VS2022 solution (open this)
AOC-ROTP-CS.slnx           XML solution (alternative)
Directory.Build.props      disables Roslyn shared compilation (see AGENTS.md)
src/
  Aoc.Contracts/           gRPC stubs generated from proto/*.proto
  Aoc.Protocol/            wire format + crypto + handshake + replication grammar (no I/O)
    Wire/                  Ue5BitReader/Writer, PacketParser, ParsedPacket, BunchType
    Crypto/                HandshakeCrypto (HMAC-SHA1 stateless-connect)
    Handshake/             HandshakePacket build/parse
    Replication/           ActorRootReader (SIP command-tree), ContentBlockReader, NetGuidExportTracker
   Aoc.Services/            emulator logic + gRPC service wrappers
     Auth/  Launcher/  Tether/  XClient/
   Aoc.Tether/              real UDP ARQ tether transport
     Wire/                  TetherHeader, Varint, TetherMessage
     Aoc.Launcher/            Game launcher (console): CLI auth + launch (+ GameLauncher lib)
     Aoc.Launcher.Gui/        Game launcher (WinForms): dark-theme port of launcher_main.cpp
     Aoc.Store/               persistent character/world/selection store (EF Core + SQLite)
       CharacterStore.cs, IEmulatorStore.cs, EmulatorDbContext.cs, {Character,World,Selection}.cs
     Aoc.GameServer/         live-world game transport (framing, handshake, NMT,
                             NetGUID, actor spawn emitters, world sim, host)
       Wire/  Net/  World/  Replication/  Protocol/{Schema,Emit}/
     Aoc.Server/              Grpc.AspNetCore host (Program.cs) + GameServerHost
    *Tests/                  xUnit test projects
```

## Tests

Per-project test **counts are owned by `docs/STATUS.md`** (single source of truth — this
README no longer restates numbers). Verified green on this box (run per project — full
`AOC-ROTP-CS.sln` test is blocked by the Aoc.Server DLL lock):

- `Aoc.Protocol.Tests`: bit primitives, packet parser round-trips, handshake crypto/packet,
  bunch-type classifier, NetGUID export tracker, content-block reader.
- `Aoc.GameServer.Tests`: game-packet framing + handshake, NMT, NetGUID/package-map,
  actor spawn emitters + actor-root decoding (Phase 2), world-sim (EventBus/registry/
  BroadcastManager), spawn-name resolution from store, and a real-UDP host test asserting
  the 5 spawn packets are delivered.

Also in the solution: `Aoc.Services.Tests` (auth, launcher, tether auth-tags, xclient +
store integration), `Aoc.Tether.Tests` (header/varint/message codecs, protocol state
machine, real-socket UDP), `Aoc.Server.Tests` (end-to-end gRPC via
`WebApplicationFactory<Program>`), `Aoc.Store.Tests` (CRUD on Character/World/Selection,
token lookup, concurrent store access).

## Implementation notes

- Wire code is **byte-faithful** to the C++ (LSB-first bit reader, big-endian tether
  header, hand-rolled protobuf for tether payloads and character blobs).
- The UDP tether implements the canonical two-packet `open_session` exchange
  (seq=0 echo + seq=1 reply). Without it the real client loops in `AskWindow` and
  disconnects.
- Character data uses hand-rolled protobuf (no `aoc_character.proto` exists); the two
  layouts for *Create* vs *Get* characters differ and are preserved.
- The game-world transport (`Aoc.GameServer`) mirrors the C++ `game_server.h` path:
  38-bit outer header + `FNetPacketNotify` + 48-bit AoC custom field, full
  StatelessConnect (HMAC-SHA1 cookie), NMT negotiation, NetGUID export, and schema-driven
  actor spawn emitters. The Session-G spawn bunches (PC/Pawn/PlayerState/NameUpdate) are
  built after the handshake and wrapped as game packets (AoC sentinel bit **then** UE5
  termination, jitter = 1023). See `AGENTS.md` → "Game-packet wire-format fidelity" for
  the non-obvious byte-level rules that keep the real client from dropping packets.
- The PC / Pawn / PlayerState property blocks are **generative** (`PcV3BlockGenerator` /
  `PawnV3BlockGenerator` / `PlayerStateV3BlockGenerator` + the walk-chain writers). The historical
  `captured_pc_tail_bytes.bin` splice is RETIRED - the fixture survives test-only
  (`SpawnTailSubstitutionInspectTests`).
- Null cipher: no AES-GCM / NMT encryption is implemented (matches the C++ emulator).
- **TLS / cert requirement.** The game client verifies the server cert (`bVerifyPeer=true`)
  and connects its gRPC ICS channel to the tether `auth_endpoint` (5001). The server cert
  must (a) chain to a CA the client trusts, (b) carry `SAN: IP:127.0.0.1` (the client
  connects by IP), and (c) be loaded with a persisted private key so Schannel can use it
  (`IcsCertificateLoader.PersistForSchannel` re-exports to PFX + `PersistKeySet`). The
  AOC-Emu Root CA is installed into the client machine's `Root` store (CurrentUser and/or
  LocalMachine) and the CA-signed bundle is `src/Aoc.Server/certs/server.pem` (gitignored;
  regenerate via `regenerate.ps1`; path configurable via `IcsCertPemPath`/`IcsCertPath`/`IcsCertKeyPath`).
