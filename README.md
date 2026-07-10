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
| AES-GCM / NMT channel encryption | ❌ not in scope | absent from the C++ emulator too |

## Requirements

- **.NET 9 SDK / runtime** (the solution targets `net9.0`).
- **Visual Studio 2022 17.12+** (supports .NET 9). Open `AOC-ROTP-CS.sln`.
  - VS 2022 (17.x) *cannot* target .NET 10, which is why the solution is pinned to
    net9.0. (The `.slnx` is also provided but the classic `.sln` is the one to open.)
- On Linux/macOS you can use `dotnet` CLI instead of VS.

## Build & test

```bash
dotnet build AOC-ROTP-CS.sln          # Build succeeded, 0 warnings/0 errors
dotnet test  AOC-ROTP-CS.sln          # 82 tests pass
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
- Serves **gRPC** (HTTP/2) on port **5000** — `AuthService`, `LauncherService`,
  `TetherService`, `XClientService`.
- Serves a liveness probe on `GET /` (HTTP/1.1).
- Starts the **UDP tether transport** on port **19021**.

### Configuration

Set via environment (`ASPNETCORE_<Name>` or `DOTNET_<Name>`) or `appsettings.json`:

| Key | Default | Purpose |
|-----|---------|---------|
| `HttpPort` | `5000` | gRPC HTTP/2 listen port |
| `TetherPort` | `19021` | UDP tether listen port |

The launcher connection-infos reply tells the game client where to open its tether:
`127.0.0.1:7777 -LauncherTetherPort=<live UDP port>`. The game address advertised by
`PlayReply` defaults to `127.0.0.1:7777`.

### Pointing the real client at the emulator

Launch the game with the launcher tether port wired up (the emulator emits the
correct `-LauncherTetherPort=` argument via the launcher `GetGameClientConnectionInfos`
call). The actual `AOCClient.exe` launch is the operator's responsibility — this repo
only emulates the ICS services it talks to.

## Solution layout

```
AOC-ROTP-CS.sln            classic VS2022 solution (open this)
AOC-ROTP-CS.slnx           XML solution (alternative)
Directory.Build.props      disables Roslyn shared compilation (see AGENTS.md)
src/
  Aoc.Contracts/           gRPC stubs generated from proto/*.proto
  Aoc.Protocol/            wire format + crypto + handshake (no I/O)
    Wire/                  Ue5BitReader/Writer, PacketParser, ParsedPacket
    Crypto/                HandshakeCrypto (HMAC-SHA1 stateless-connect)
    Handshake/             HandshakePacket build/parse
  Aoc.Services/            emulator logic + gRPC service wrappers
    Auth/  Launcher/  Tether/  XClient/
  Aoc.Tether/              real UDP ARQ tether transport
    Wire/                  TetherHeader, Varint, TetherMessage
  Aoc.Server/              Grpc.AspNetCore host (Program.cs)
  *Tests/                  xUnit test projects
```

## Tests (82)

- `Aoc.Protocol.Tests` (30): bit primitives, packet parser round-trips, handshake crypto/packet.
- `Aoc.Services.Tests` (30): auth, launcher, tether auth-tags, xclient.
- `Aoc.Tether.Tests` (19): header/varint/message codecs, protocol state machine, real-socket UDP.
- `Aoc.Server.Tests` (3): end-to-end gRPC via `WebApplicationFactory<Program>`.

## Implementation notes

- Wire code is **byte-faithful** to the C++ (LSB-first bit reader, big-endian tether
  header, hand-rolled protobuf for tether payloads and character blobs).
- The UDP tether implements the canonical two-packet `open_session` exchange
  (seq=0 echo + seq=1 reply). Without it the real client loops in `AskWindow` and
  disconnects.
- Character data uses hand-rolled protobuf (no `aoc_character.proto` exists); the two
  layouts for *Create* vs *Get* characters differ and are preserved.
- Null cipher: no AES-GCM / NMT encryption is implemented (matches the C++ emulator).
