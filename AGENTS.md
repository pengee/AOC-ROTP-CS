# AGENTS.md — AOC-ROTP-CS (C# port of AOC-ROTP)

Handoff doc for any agent continuing the C# conversion of the Ashes of Creation ICS
emulator. The source of truth for the *original* C++ project and the broader asset
dump is the parent `AGENTS.md` at repo root (`/mnt/BenDesktop/AOC/AGENTS.md`). This
file is specific to the C# port.

## TL;DR

- .NET 9, `net9.0`. Open **`AOC-ROTP-CS.sln`** in VS 2022 (17.12+). Do NOT target net10
  (VS 2022 can't load it).
- `dotnet build AOC-ROTP-CS.sln` then `dotnet test AOC-ROTP-CS.sln` → 82 tests pass.
- Emulation-only. No proxy-to-real-server, no AES-GCM/NMT crypto.

## Project map (C++ source → C#)

| C++ source | C# location |
|------------|-------------|
| `src/wire/*.h` (`ue5_primitives`, `packet_reader`, `bunch_types`, `packet_parser`) | `Aoc.Protocol/Wire/*` |
| `src/crypto/handshake.h` (stateless-connect HMAC) | `Aoc.Protocol/Crypto/HandshakeCrypto.cs`, `Aoc.Protocol/Handshake/*` |
| `proto/ics_*.proto` (7 files, already `option csharp_namespace`) | `Aoc.Contracts` (generated) |
| `src/services/auth/*` | `Aoc.Services/Auth/*` |
| `src/services/launcher/*` (+ `launcher_main.cpp`) | `Aoc.Services/Launcher/*` |
| `src/services/tether/tether_service.h` (CANONICAL UDP impl) | `Aoc.Services/Tether/*` + `Aoc.Tether/*` |
| `src/services/xclient/xclient_service.h` | `Aoc.Services/XClient/*` |
| `src/tether_server_main.cpp` / `src/launcher_main.cpp` launch wiring | `Aoc.Server/Program.cs` |
| `udp_tether_server.h` (legacy, never compiled) | **NOT ported** (do not copy) |

## Porting conventions (follow these)

1. **Mechanical, byte-faithful ports.** Match the C++ wire behavior exactly. Tests are
   fixture-free round-trips (build with the writer, parse with the reader, assert).
2. **`ref struct` for bit/byte readers** (`Ue5BitReader`, `TetherHeader` decode). C#
   passes `ref struct` by `ref` — a function that advances the cursor MUST take
   `ref Ue5BitReader r`, or position changes are lost on return (this bit a real bug once).
3. **Hand-rolled protobuf** where no `.proto` exists: tether payloads
   (`Aoc.Tether/Wire/TetherMessage.cs`) and character blobs
   (`Aoc.Services/XClient/RawProtoCodec.cs`). Use varint + wire-type-2 only; keep a
   tolerant decoder (skip fixed64/fixed32/unknown). Do not add a `libprotobuf`
   dependency for these.
4. **Split logic from gRPC.** Each service has an `*Emulator.cs` (pure, testable, no
   gRPC types beyond the generated message classes) and an `*ServiceImpl.cs`
   (`: <Ns>.XxxService.XxxServiceBase`, thin dispatch over bidi/`IAsyncStreamReader`).
5. **protobuf message sub-fields are `null` until assigned.** Always `new` a nested
   `SystemData`/`MessageWrapper` before setting `.Tags[...]`. Nested initializers
   `SystemData = { Tags = { ... } }` throw NRE if `SystemData` is null.
6. **C# interpolated-string brace gotcha.** `}}` is ONE literal `}` in an
   interpolated string. JWT/JSON payloads that need two closing braces must use FOUR
   (`}}}}`). This caused a real malformed-token bug.
7. **Pseudo-RNG for secrets** (`RandomNumberGenerator`, `RandomHex(n)`) — mirror the
   C++ `random_hex`/`generate_cookie`. No real crypto keys.
8. **Test naming**: xUnit `[Fact]`s in a `*Tests.cs` next to the code; integration
   tests use `WebApplicationFactory<Program>` in `Aoc.Server.Tests`.

## Build / toolchain gotchas (environment-specific)

- **`Directory.Build.props`** sets `<UseSharedCompilation>false</UseSharedCompilation>`.
  Reason: the Roslyn shared build server (`VBCSCompiler`) was caching stale generated
  `GlobalUsings.g.cs` files and producing NUL-byte compile errors after TFM changes.
  Do not remove this unless you understand why it is there.
- **`Aoc.Contracts.csproj`** has `<ImplicitUsings>disable</ImplicitUsings>` — the
  proto-generated code is self-sufficient and a global-usings file there only caused
  collisions.
- **`Aoc.Server/Program.cs`** ends with `public partial class Program;` so
  `WebApplicationFactory<Program>` works under net9 (stricter than net10).
- **Two solution files**: `AOC-ROTP-CS.sln` (classic, open in VS) and `AOC-ROTP-CS.slnx`
  (XML). Keep both in sync if you add projects (`dotnet sln add`).
- To add a project, remember `dotnet new sln --format sln` is required to regenerate a
  classic `.sln` (plain `dotnet new sln` now defaults to `.slnx`).

## What is done

Phases 0–7: scaffold → wire core → crypto/handshake → auth/launcher/tether gRPC
emulators → runnable host → real UDP tether transport → launcher `-LauncherTetherPort`
wiring → XClient gRPC service. All 82 tests green.

## What is NOT done / out of scope

- **AES-GCM / NMT channel encryption.** The original C++ emulator does not implement it
  either, so there is no reference behavior to port. The UE5 channel stays cleartext.
- **Legacy `udp_tether_server.h`** (single-packet `open_session`, no retransmit ring) —
  deliberately not ported; it makes the real client hang.
- **XClient proxy-mode forwarding** (`proxy_forward`, `set_proxy_channel`,
  `set_relay_callback`) — emulator is emulation-only.
- **Actual game client launch** — operator responsibility. The emulator only serves the
  ICS services the client talks to.

## Where to start new work

- New gRPC service? Copy the `Auth`/`XClient` split: add `*Emulator.cs` + `*ServiceImpl.cs`
  in `Aoc.Services`, register in `Aoc.Server/Program.cs`, add tests in `Aoc.Services.Tests`.
- New wire codec? Add to `Aoc.Protocol` (or `Aoc.Tether/Wire` for tether framing) with a
  round-trip test in the matching `*.Tests` project.
- Keep the emulator `net9.0` + VS2022-compatible. Do not bump to net10.
