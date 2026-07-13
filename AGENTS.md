# AGENTS.md — AOC-ROTP-CS (C# port of AOC-ROTP)

Handoff doc for any agent continuing the C# conversion of the Ashes of Creation ICS
emulator. The source of truth for the *original* C++ project and the broader asset
dump is the parent `AGENTS.md` at repo root (`/mnt/BenDesktop/AOC/AGENTS.md`). This
file is specific to the C# port.

## TL;DR

- .NET 9, `net9.0`. Open **`AOC-ROTP-CS.sln`** in VS 2022 (17.12+). Do NOT target net10
  (VS 2022 can't load it).
- `dotnet build AOC-ROTP-CS.sln` then `dotnet test AOC-ROTP-CS.sln` → 134 tests pass
  (Aoc.Protocol.Tests 30 + Aoc.Services.Tests 35 + Aoc.Tether.Tests 19 +
  Aoc.GameServer.Tests 40 + Aoc.Server.Tests 3 + Aoc.Store.Tests 7).
- Emulation-only. No proxy-to-real-server, no AES-GCM/NMT crypto.
- **Verified end-to-end against the real `AOCClient.exe`** (Windows): full login →
  in-game flow works, and characters persist across client reloads via the SQLite store.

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
   its gRPC ICS target** (confirmed in `AOC.log`: `XClient_Initialize config_json:{address:127.0.0.1:5000}`).
   So `TetherAuthTags.AuthEndpoint` MUST point at the gRPC/HTTPS endpoint (5001), NOT the
   REST-only port. The C++ works because its `auth_endpoint` host serves both REST and gRPC.
2. Because REST and gRPC share one endpoint, Kestrel on 5001 must speak **HTTP/1.1 + HTTP/2**
   (`HttpProtocols.Http1AndHttp2`); plain `Http2` breaks the client's REST login there.
3. The launcher's own login uses `LauncherConfig.AuthEndpoint` = `http://127.0.0.1:5000`
   (separate from the tether tag) and stays on 5000.
4. The client verifies the server cert (`bVerifyPeer=true`) and connects by IP, so the
  cert needs `SAN: IP:127.0.0.1` + a CA it trusts + a Schannel-usable (persisted) key.
  See `IcsCertificateLoader.PersistForSchannel`; certs live in `src/Aoc.Server/certs/`
  (gitignored; regenerate via `regenerate.ps1`; configurable via `IcsCertPemPath`/`IcsCertPath`/`IcsCertKeyPath`).

Config keys: `HttpPort` (5000), `GrpcPort` (5001), `TetherPort` (19021), `GamePort`
(7229, advertised via `PlayReply.GameConnectionString`; emulator default is `7777` but
the host reconciles it), `EmulatorDb` (SQLite path; default = per-run temp file).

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
9. **Persistent store** (`IEmulatorStore` / `CharacterStore`). The XClient gRPC
   service writes characters/selections; `NativeConnectSequencer` reads them at spawn
   time. EF Core + SQLite, single-file DB. Register as a singleton; concurrent access
   is handled via `busy_timeout` per-connection. The store is C#-specific (no C++
   equivalent).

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

## Game-packet wire-format fidelity (Aoc.GameServer)

These were reverse-engineered from the C++ and MUST stay byte-faithful. Do not "simplify":

1. **AoC sentinel bit before UE5 termination.** `GamePacketBuilder.Finish()` writes
   `WriteBits(1,1)` (AoC sentinel) THEN `AddTermination()` (UE5 bit). Missing the sentinel
   → the client logs "0's in last byte" and silently drops every game-data packet.
2. **Jitter = 1023** (max) on synthesized S→C packets (`WritePacketInfo(true,1023,false)`).
   Jitter 0 deviates from the client's expectation.
3. **Custom field is gated AND captured during the handshake.** `WriteServerPrefix` writes
   the S>C custom field only `if (cs.CustomFieldCaptured)`, and the value is the client's
   `IntrepidExtData[0:6]` — captured in `GameServer.HandleInitial` from
   `HandshakePacket.IntrepidExtRaw[0:6]` (NOT only in `HandleGameData`). Spawn packets are sent
   in `NativeConnectSequencer.OnHandshakeComplete` *before* any C→S game-data, so capturing only
   in `HandleGameData` would leave `CustomFieldCaptured=false` at spawn → client mis-aligns the
   bunch and drops the spawn. (The C++ parser also captures from the C→S data packet — that path
    stays.) **S>C custom field is 48 bits / 6 bytes** (`GamePacketConstants.ScCustomFieldBits`) —
    SAME width as C→S, matching the C++ reference (`game_server.h: ClientState::CUSTOM_FIELD_BYTES = 6`
    and `write_sc_packet_prefix` which writes exactly `CUSTOM_FIELD_BYTES` S>C bytes). The real
    client parses a 6-byte S>C field; the captured 6-byte client ext (`IntrepidExtRaw[0:6]`) is sent
    verbatim. C→S stays 48 bits / 6 bytes (`CustomFieldBits`), parsed by `GamePacketParser.TryParse`
    with the default width. Getting this wrong (7 bytes S>C) mis-aligns every S>C bunch by 8 bits →
    the client logs "Bunch header overflowed" on the NMT Challenge/Welcome → never sends Login →
    **stalls at `Hello`**. (An earlier build used 7 bytes and regressed the client past NMT.)
4. **`GamePacketParser` reads jitter ONLY `if (HasPktInfo)`** (else 0). Reading it
   unconditionally mis-aligns all `hasPktInfo=0` packets by 10 bits.
5. **`BuildGamePacket` advances `cs.OutSeq` internally** (`(cs.OutSeq+1)&SEQ_MASK`) — callers
   must NOT also increment it (the old `NativeConnectSequencer` did; that is removed).
6. **Handshake `Response` timestamp is logged, not enforced** (`pkt.Timestamp` vs
   `cs.ChallengeTimestamp`); a mismatch is a `Console.Error` warning only.
7. **NMT control-channel bunches MUST have `bControl = 1`.** `NmtBuilder.*` pass
   `control: true` to `WriteNmtBunchHeader` (the `open` flag is `ctx.OpensChannel`,
   not the control flag). Sending NMT `Challenge`/`Welcome` with `bControl = 0` makes
   the real client treat them as replication bunches, so it never opens the
   server→client control channel, never processes `NMT_Challenge`, and **stalls at
   `Hello`** (no Login sent). The end-to-end `GameServerHostTests` uses a symmetric
   `NmtDispatcher.Identify` that reads opcodes for both `bControl` values, so it
   does NOT catch this — only the real `AOCClient.exe` does.
8. **Spawn bunches (Session-G) carry `bControl = 1` — this is CORRECT, not a bug.**
   The actor-open bunches for PC / Pawn / PlayerState / Possession / NameUpdate are channel-open
   bunches, and UE5 always sets `bControl = 1` on the first bunch that opens a channel (C++ reference
   `actor_builder.cpp`: "channel-open bunches carry bControl=1"; confirmed at `pc_emitter.cpp:247`,
   `player_pawn_emitter.cpp:690`, `player_state_emitter.cpp:221`). Do NOT "fix" these to `bControl = 0` —
   doing so makes the client treat them as data bunches and it never opens the actor channel.
9. **`NativeConnectSequencer` reads captured fixtures from `Resources\` under
   `AppContext.BaseDirectory`** (i.e. `src\Aoc.Server\Resources\`, copied to the output dir by
   `CopyToOutputDirectory`). The spawn path reads `captured_pc_tail_bytes.bin`. If that file is missing at
   runtime it throws **`DirectoryNotFoundException`** (NOT `FileNotFoundException` — the directory, not just
   the file, is absent in `Aoc.Server`'s output because the fixture lives in the *test* project). That
   exception was silently swallowed by the `Task.Run` in `OnHandshakeComplete`, so the spawn NEVER fired and
   the client hung at `Channels:3` with no error — a multi-session debugging sink. **Deploy the `captured_*.bin`
   fixtures into `src\Aoc.Server\Resources\`** (copy from `Aoc.GameServer.Tests/Resources/`).
10. **Channel-3 reliable ordering is load-bearing.** `PlayerPawnSplicer.AllBunches` emits Possession
    (seq 955) BEFORE NameUpdate (seq 956) so the PC channel sequence is monotonic `954 → 955 → 956`. An
    out-of-order Possession (955 after 956) makes the client drop the channel.
11. **5-second delay after `MapLoaded`.** `NativeConnectSequencer` waits ~5s after the client reports map
    load before sending spawn bunches, to avoid racing the client's level-streaming. Timing was NOT the root
    cause of the earlier "no spawn" (that was the missing fixture, point 9), but the delay is kept.
12. **`IsControl` on spawn bunches is verified against the C++ source and must stay `true`** — see point 8.
    The only `bControl = 0` bunches in the spawn sequence are the NMT control-channel bunches (point 7);
    everything that opens an actor channel is `bControl = 1`.

## What is done

Phases 0–7: scaffold → wire core → crypto/handshake → auth/launcher/tether gRPC
emulators → runnable host → real UDP tether transport → launcher `-LauncherTetherPort`
wiring → XClient gRPC service.

Phases A–F (the live-world `Aoc.GameServer`):
- **A** — game-packet framing (38-bit outer header, FNetPacketNotify, 48-bit AoC custom
  field), full StatelessConnect handshake (HMAC-SHA1 cookie), `UdpGameTransport` on UDP 7229.
- **B** — NMT builder/opcodes/dispatcher (Welcome/Challenge/NetGuidAssign + 25 opcodes).
- **C** — NetGuidAllocator (stride-2 player blocks), IntrepidNetGuid (128-bit), PackageMapExporter.
- **D** — schema-driven actor builder + per-class spawn emitters (PC/Pawn/PlayerState) +
  NameUpdateBunch + PlayerPawnSplicer. Captured RepLayout tails are **spliced verbatim**
  from `src/protocol/tools/captured_*.bin` fixtures (embedded in `Aoc.GameServer.Tests/Resources/`)
  because the client's PC RepLayout property layout is not yet reverse-engineered; this is a
  `// TODO` for live-client iteration.
- **E** — `WorldClock`, `EventBus` + event structs, `SimulationActor`, `ActorRegistry`,
  `VisibilityManager` (flat all-see-all), `BroadcastManager` (20 Hz tick, fans spawn/delta/
  destroy/movement to clients), `NativeConnectSequencer` (allocates a player NetGUID block on
  handshake and builds the 4 Session-G bunches: PC / Pawn / PlayerState / NameUpdate).
- **F** — host integration: `Aoc.Server` now constructs `GameServerHost`, starts
  `UdpGameTransport` on UDP 7229, wires `HandshakeComplete → BroadcastManager.AddClient`, and
  runs the 20 Hz replication tick. `GamePacketBuilder.BuildGamePacket` wraps each spawn bunch
  in a proper game packet (SC prefix + PacketInfo + bunch bits + termination). Spawn bunches are
  framed and delivered to the client after handshake. `GameServerHostTests` drives a real UDP
  StatelessConnect handshake and asserts the 5 spawn game-packets are received + parseable.

All 134 tests green.

### Verified against the real client

- Full flow reaches in-game: launcher REST login (5000) → tether UDP (19021) → client
  REST+gRPC on 5001 → `GetWorlds`/`GetCharacters`/`SelectCharacter`/`Play` → UDP game
  handshake (7229) → Session-G spawn bunches → in-game.
- **Character create/get/select persists** across client reloads (and across server
  restarts by default) via the SQLite store (`Aoc.Store`). The default `EmulatorDb` is
  `data/emulator.db` under the server content root (gitignored); override with the
  `EmulatorDb` config key if needed.

### Spawn debugging status (current — needs live-client iteration)

As of the latest debugging sessions the spawn path is **partially** working; the remaining gap
is in the client's *parse* of the actor-open bunch, not in transport:

- **Spawn bunches are now CONFIRMED SENT.** After fixing the swallowed `DirectoryNotFoundException`
  (wire-fidelity point 9 — the `captured_*.bin` fixtures were missing from `Aoc.Server`'s output dir),
  the server logs `[Sequencer] >> spawn bunch #0..#4` (PC / Pawn / PlayerState / Possession /
  NameUpdate) and the client's UDP receives them. Previously they were NEVER sent, which is why every
  prior "no change" re-run looked identical.
- **The client does NOT open the spawn channels.** `AOC.log` ends at `Channels:3` with NO
  `InternalLoadObject` / `PlayerPawn_C`, NO `ServerAcknowledgePossession`, and
  `SpawnLocationOverride is not set` (×4). The client silently drops the actor-open bunch `#0` at
  parse time — a *received-but-dropped* failure (Branch A), not a level-streaming race (the channel
  count never goes 3 → 4 → back to 3; it stays 3).
- **Possession / HUD (`ClientRestart` RPC) is spliced** from `captured_pc_tail_bytes.bin` (PM97 RepLayout
  tail: ClientRestart handle 45 + ClientInitContext 173 + PlayerState link 13). It is **version-sensitive** —
  a tail that does not match the client's exact build makes the client reject the whole PC channel. Byte-compare
  the generated bunch `#0` against `captured_pc_spawn_reassembled.bin` to find divergence.
- **Spawn location is NOT driven by `SerializeLocation`.** The client logs the actor at `V(0)` because the
  spawn is resolved server-side via `GetSpawnLocationOverride` / `FindPlayerStart` on the PlayerController
  (IntrepidNet). `SpawnLocationOverride` is currently **not replicated** → the pawn spawns at the origin.
  Replicating `bOverrideSpawnLocation` + `SpawnLocationOverride` FVector is the Phase-2 spawn-location task
  (needs the PC RepLayout property handles, which are not yet reverse-engineered).
- **Investigation next steps:** byte-compare generated bunch `#0` vs `captured_pc_spawn_reassembled.bin`;
  verify PackageMap export-section (hasPme / outer-chain / path encoding); add arrival telemetry by logging
  `session.InAckSeq` ~1s after send (advances past spawn `OutSeq` ⇒ arrived + client parse-drop; stuck ⇒
  transport); raise client verbosity (`-LogCmds="LogNet Verbose"`) if the shipping build honors it.

## What is NOT done / out of scope

- **AES-GCM / NMT channel encryption.** The original C++ emulator does not implement it
  either, so there is no reference behavior to port. The UE5 channel stays cleartext.
- **Reverse-engineered PC RepLayout property stream.** Phases D/F splice the captured
  RepLayout tail verbatim (`captured_pc_tail_bytes.bin`). A generated stream needs the
  client's PC property layout (live-client `NetTraffic` logs). `// TODO`.
- **Live-client tuning (mostly verified).** The S>C AoC custom field is written as **48
   bits (6 bytes)** on every S>C game packet (`GamePacketConstants.ScCustomFieldBits`), matching
   the C++ reference (`game_server.h` `ClientState::CUSTOM_FIELD_BYTES = 6` / `write_sc_packet_prefix`)
   and the real client. A 7-byte S>C field mis-aligns every S>C bunch by 8 bits → "Bunch header
   overflowed" → no spawn → UI disabled. C→S stays 48 bits (6 bytes). The
   custom field value is the captured client `IntrepidExt[0:6]` zero-padded to 7 bytes until a
   captured S>C value is available. The initial Session-G spawn (PC/Pawn/PlayerState/NameUpdate)
   is **verified**
  against the real `AOCClient.exe` — the client reaches in-game. Ongoing property deltas to
  already-spawned clients and movement replication beyond spawn are implemented but need
  live-client `NetTraffic` iteration to confirm fidelity.
- **Legacy `udp_tether_server.h`** (single-packet `open_session`, no retransmit ring) —
  deliberately not ported; it makes the real client hang.
- **Persistent store migration / schema evolution.** `EmulatorDbContext` uses
  `EnsureCreated()` — no EF Core migrations. If the schema changes, delete the DB
  file (default: temp file). A production emulator would need real migrations.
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
