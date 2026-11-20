# AGENTS.md — AOC-ROTP-CS (C# port of AOC-ROTP)

Handoff doc for any agent continuing the C# conversion of the Ashes of Creation ICS
emulator. The source of truth for the *original* C++ project and the broader asset
dump is the parent `AGENTS.md` at repo root. This file is specific to the C# port.

## TL;DR

- .NET 9, `net9.0`. Open **`AOC-ROTP-CS.sln`** in VS 2022 (17.12+). Do NOT target net10
  (VS 2022 can't load it).
- Build/test per test project (full `AOC-ROTP-CS.sln` test is blocked on this dev box by
  the Aoc.Server DLL lock): `Aoc.Protocol.Tests` + `Aoc.GameServer.Tests` are the two
  reliably-runnable projects. Run:
  ```
  dotnet build src/Aoc.Protocol.Tests src/Aoc.GameServer.Tests
  dotnet test  src/Aoc.Protocol.Tests src/Aoc.GameServer.Tests
  ```
  (Only the .NET 10 runtime installed? `DOTNET_ROLL_FORWARD=LatestMajor`.)
- Emulation-only. No proxy-to-real-server, no AES-GCM/NMT crypto.
- **Verified end-to-end against the real `AOCClient.exe`** (Windows): full login →
  in-game flow works, and characters persist across client reloads via the SQLite store.

## Docs (read these, not this file, for "where we are")

| Doc | Use it for |
|-----|-----------|
| `docs/INDEX.md` | **Entry point.** Maps every doc to its topic; one owner per fact |
| `docs/STATUS.md` | **Current state**: what works, open items (dated), env-var gates, test status |
| `docs/GRAMMAR_PARITY_PLAN.md` | The L0-L7 layer inventory + Phases A-D: the systematic program to finish the wire grammar |
| `docs/DOX_AGENTS.md` | **Rules of the tree**: when and how any doc gets updated (ownership, supersession, plan lifecycle, evidence) |
| `docs/RUNBOOK-live-client.md` | Driving the real `AOCClient.exe` against the emulator (prereqs, cert, env vars, failure table) |
| `docs/wire/ReplicationGrammar.md` | Canonical SNA → V3 → post-V3 grammar (IDA-grounded) |
| `docs/wire/Game_Packet_Wire_Format.md` | Outer framing, bunch headers, NMT, struct layouts |
| `docs/archive/audit-2026-08.md` | The conflict-reconciliation record behind this reorganization (archived 2026-08-13) |

**Rule:** when a wire-format fact changes, edit the owning canonical doc (see
`docs/INDEX.md`), update `docs/STATUS.md` open items in the same commit, and run
`dotnet test src/Aoc.DocTests` (path/status/consistency guards). Superseded claims move
to a `## Superseded` section in the same file — never stacked correction banners. For any
other doc edit (plan lifecycle, new evidence, RUNBOOK currency), follow `docs/DOX_AGENTS.md`.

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
| `src/net/game_server.h` (handshake + game packet framing) | `Aoc.GameServer/Net/*`, `Aoc.GameServer/Wire/*` |
| `src/net/bootstrap/packet_recipe.h` + `src/protocol/emit/nmt_builder.h` | `Aoc.GameServer/Wire/NmtBuilder.cs`, `Net/NmtOpcodes.cs`, `Net/NmtDispatcher.cs` |
| `src/protocol/net_guid_allocator.h` / `emit/intrepid_netguid.h` / `emit/package_map_exporter.*` | `Aoc.GameServer/Net/NetGuidAllocator.cs`, `Aoc.GameServer/Wire/{IntrepidNetGuid,PackageMapExporter}.cs` |
| `src/protocol/emit/actor_builder.*` + `protocol/schema/*` | `Aoc.GameServer/Protocol/{Schema,Emit}/*` |
| `src/world/simulation/world_clock.h` | `Aoc.GameServer/World/WorldClock.cs` |
| `src/world/events/world_events.h` | `Aoc.GameServer/World/WorldEvents.cs` |
| `src/world/simulation/{actor_registry,simulation_actor}.h` | `Aoc.GameServer/World/{ActorRegistry,SimulationActor}.cs` |
| `src/world/replication/{visibility_manager,broadcast_manager,packet_emitter}.h` | `Aoc.GameServer/Replication/{VisibilityManager,BroadcastManager,PacketEmitter}.cs` |
| `src/net/bootstrap/native_connect_sequencer.*` | `Aoc.GameServer/Net/NativeConnectSequencer.cs` (+ `Wire/GamePacketBuilder.cs`, `GameServerHost.cs`) |
| `src/tether_server_main.cpp` / `src/launcher_main.cpp` launch wiring | `Aoc.Server/Program.cs` |
| `src/launcher_main.cpp` (Win32 GUI) | `Aoc.Launcher` (console) + `Aoc.Launcher.Gui` (WinForms port) |
| *no C++ equivalent* — C#-specific persistent store | `Aoc.Store` (EF Core + SQLite): `IEmulatorStore`, `CharacterStore` |
| `udp_tether_server.h` (legacy, never compiled) | **NOT ported** (do not copy) |

## Runtime / endpoint architecture (VERIFIED against real AOCClient.exe)

Ports and protocol split that actually get the real client in-game (discovered by
debugging `AOC.log` on the client machine):

- **5000** — HTTP/1.1 only. Launcher REST login (`/api/v1/auth/login`) + liveness `GET /`.
- **5001** — HTTPS, configured `Http1AndHttp2`. The game client does BOTH here:
  - REST auth login (`https://127.0.0.1:5001/api/v1/auth/login`)
  - its gRPC ICS channel (`AuthService`/`LauncherService`/`TetherService`/`XClientService`)
- **19021** — UDP tether transport (ARQ).
- **7229** — UDP game-world transport (`Aoc.GameServer` StatelessConnect + spawn).

Key non-obvious facts (cost real debugging time — do not "simplify"):
1. **The client reads `auth_endpoint` from the tether `reply_open_session` and uses it as
   its gRPC ICS target.** So `TetherAuthTags.AuthEndpoint` MUST point at the gRPC/HTTPS
   endpoint (5001), NOT the REST-only port.
2. Because REST and gRPC share one endpoint, Kestrel on 5001 must speak **HTTP/1.1 + HTTP/2**
   (`HttpProtocols.Http1AndHttp2`); plain `Http2` breaks the client's REST login there.
3. The launcher's own login uses `LauncherConfig.AuthEndpoint` = `http://127.0.0.1:5000`
   (separate from the tether tag) and stays on 5000.
4. The client verifies the server cert (`bVerifyPeer=true`) and connects by IP, so the
   cert needs `SAN: IP:127.0.0.1` + a CA it trusts + a Schannel-usable (persisted) key.
   See `IcsCertificateLoader.PersistForSchannel`; certs live in `src/Aoc.Server/certs/`
   (gitignored; regenerate via `regenerate.ps1`). Full live-client prerequisites:
   `docs/RUNBOOK-live-client.md`.

Config keys: `HttpPort` (5000), `GrpcPort` (5001), `TetherPort` (19021), `GamePort`
(7229, advertised via `PlayReply.GameConnectionString`; emulator default is `7777` but
the host reconciles it), `EmulatorDb` (SQLite path; default `data/emulator.db` under the
server content root).

## Porting conventions (follow these)

1. **Mechanical, byte-faithful ports.** Match the C++ wire behavior exactly. Tests are
   fixture-free round-trips (build with the writer, parse with the reader, assert).
2. **`ref struct` for bit/byte readers** (`Ue5BitReader`, `TetherHeader` decode). A
   function that advances the cursor MUST take `ref Ue5BitReader r`, or position changes
   are lost on return (this bit a real bug once).
3. **Hand-rolled protobuf** where no `.proto` exists: tether payloads
   (`Aoc.Tether/Wire/TetherMessage.cs`) and character blobs
   (`Aoc.Services/XClient/RawProtoCodec.cs`). Varint + wire-type-2 only; keep a tolerant
   decoder (skip fixed64/fixed32/unknown). Do not add a `libprotobuf` dependency for these.
4. **Split logic from gRPC.** Each service has an `*Emulator.cs` (pure, testable) and an
   `*ServiceImpl.cs` (thin dispatch over bidi/`IAsyncStreamReader`).
5. **protobuf message sub-fields are `null` until assigned.** Always `new` a nested
   `SystemData`/`MessageWrapper` before setting `.Tags[...]`.
6. **C# interpolated-string brace gotcha.** `}}` is ONE literal `}`. JWT/JSON payloads
   that need two closing braces must use FOUR (`}}}}`). Caused a real malformed-token bug.
7. **Pseudo-RNG for secrets** (`RandomNumberGenerator`, `RandomHex(n)`) — mirror the C++
   `random_hex`/`generate_cookie`. No real crypto keys.
8. **Test naming**: xUnit `[Fact]`s in a `*Tests.cs` next to the code; integration tests
   use `WebApplicationFactory<Program>` in `Aoc.Server.Tests`.
9. **Persistent store** (`IEmulatorStore` / `CharacterStore`). EF Core + SQLite,
   single-file DB. Register as a singleton; concurrent access via `busy_timeout`.
   C#-specific (no C++ equivalent).

## Build / toolchain gotchas (environment-specific)

- **`Directory.Build.props`** sets `<UseSharedCompilation>false</UseSharedCompilation>`.
  The Roslyn shared build server was caching stale generated files and producing NUL-byte
  compile errors after TFM changes. Do not remove this unless you understand why.
- **`Aoc.Contracts.csproj`** has `<ImplicitUsings>disable</ImplicitUsings>` — the
  proto-generated code is self-sufficient.
- **`Aoc.Server/Program.cs`** ends with `public partial class Program;` so
  `WebApplicationFactory<Program>` works under net9.
- **Two solution files**: `AOC-ROTP-CS.sln` (classic, open in VS) and `AOC-ROTP-CS.slnx`
  (XML). Keep both in sync if you add projects (`dotnet sln add`).

## Game-packet wire-format fidelity (Aoc.GameServer)

These were reverse-engineered from the C++ and MUST stay byte-faithful. Do not
"simplify". (The full canonical wire specs live in `docs/wire/`; the numbered rules here
are the edit contract for `Aoc.GameServer` code — they are mirrored in
`src/Aoc.GameServer/DOX_AGENTS.md`.)

1. **AoC sentinel bit before UE5 termination.** `GamePacketBuilder.Finish()` writes
   `WriteBits(1,1)` (AoC sentinel) THEN `AddTermination()`. Missing the sentinel → the
   client logs "0's in last byte" and silently drops every game-data packet.
2. **Jitter = 1023** (max) on synthesized S→C packets. Jitter 0 deviates from the client's expectation.
3. **S→C custom field is 48 bits / 6 bytes** (`GamePacketConstants.ScCustomFieldBits = 48`),
   gated on `cs.CustomFieldCaptured`, value = the client's captured `IntrepidExtRaw[0:6]`
   echoed verbatim (captured in `GameServer.HandleInitial`, NOT only in `HandleGameData`
   — spawn packets go out before any C→S game-data). C→S is also 48 bits / 6 bytes.
   A 7-byte S→C field mis-aligns every S→C bunch by 8 bits → "Bunch header overflowed"
   → no Login → stalls at `Hello`. (An earlier build used 7 bytes and regressed the client.)
4. **`GamePacketParser` reads jitter ONLY `if (HasPktInfo)`** (else 0). Unconditional
   reads mis-align all `hasPktInfo=0` packets by 10 bits.
5. **`BuildGamePacket` advances `cs.OutSeq` internally** — callers must NOT also increment it.
6. **Handshake `Response` timestamp is logged, not enforced.**
7. **NMT control-channel bunches MUST have `bControl = 1`.** `bControl = 0` makes the
   client treat them as replication bunches → never opens the S→C control channel →
   stalls at `Hello`.
8. **Spawn bunches (Session-G) carry `bControl = 1` — CORRECT, not a bug.** Channel-open
   bunches always set `bControl = 1`. Do NOT "fix" these to 0.
9. **`NativeConnectSequencer` reads captured fixtures from `Resources\` under
   `AppContext.BaseDirectory`** (i.e. `src\Aoc.Server\Resources\`, copied by
   `CopyToOutputDirectory`). If a fixture is missing it throws
   `DirectoryNotFoundException`, which the `Task.Run` in `OnHandshakeComplete` used to
   swallow silently → spawn never fired, client hung at `Channels:3` with no error.
   **Deploy `captured_*.bin` into `src\Aoc.Server\Resources\`.**
10. **Channel-3 reliable ordering is load-bearing.** Possession (seq 955) BEFORE
    NameUpdate (seq 956) keeps the PC channel sequence monotonic `954 → 955 → 956`.
11. **5-second delay after `MapLoaded`** before sending spawn bunches (avoids racing
    level-streaming).
12. **`FNetBunch.DataStartBit` must be set AFTER reading BunchDataBits** — the SIP read
    advances the position; setting it before captures a stale offset.
13. **Floats have TWO wire forms; struct-bulk interiors are NATIVE.** Chain-form leaves
    read f32 as 64 bits (the vtable+200 8-byte reader), but inside a `0x202` struct-bulk
    value (e.g. the ch19 morph block's `FCharacterCustomizationSaveData`) the native
    serializer writes f32 as 32-bit raw LE, array counts are RAW u32 (never slot-51
    varints), and scalars ride `[1b presence][value]` where presence means "overrides the
    client template default", NOT non-zeroness. Law M1, fixture-proven — writer/reader =
    `MorphBlockSynthesizer.WriteStructValue`/`ReadStructValue`, spec in
    `docs/wire/ReplicationGrammar.md` §2.7 + `Debugging/output/G3-header-law-2026-11-19.txt`.
    Element presence in the arrays is separate: an all-zero element rides pres 0.

## Where to start new work

- New gRPC service? Copy the `Auth`/`XClient` split: `*Emulator.cs` + `*ServiceImpl.cs`
  in `Aoc.Services`, register in `Aoc.Server/Program.cs`, add tests in `Aoc.Services.Tests`.
- New wire codec? Add to `Aoc.Protocol` (or `Aoc.Tether/Wire` for tether framing) with a
  round-trip test in the matching `*.Tests` project.
- New wire-format finding? Edit the owning canonical doc (`docs/INDEX.md`), update
  `docs/STATUS.md`, run `dotnet test src/Aoc.DocTests`.
- Keep the emulator `net9.0` + VS2022-compatible. Do not bump to net10.

## Out of scope

- **AES-GCM / NMT channel encryption** — absent from the C++ emulator too.
- **Full-replay oracle parity** — actor-root format done; full-replay still diverges
  (see `docs/STATUS.md` open items).
- **Legacy `udp_tether_server.h`** — deliberately not ported; makes the real client hang.
- **Store migrations** — `EnsureCreated()` only; delete the DB file on schema change.
- **XClient proxy-mode forwarding** — emulator is emulation-only.
- **Actual game client launch** — operator responsibility.
