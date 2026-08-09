# AGENTS.md â AOC-ROTP-CS (C# port of AOC-ROTP)

Handoff doc for any agent continuing the C# conversion of the Ashes of Creation ICS
emulator. The source of truth for the *original* C++ project and the broader asset
dump is the parent `AGENTS.md` at repo root (`/mnt/BenDesktop/AOC/AGENTS.md`). This
file is specific to the C# port.

## TL;DR

- .NET 9, `net9.0`. Open **`AOC-ROTP-CS.sln`** in VS 2022 (17.12+). Do NOT target net10
  (VS 2022 can't load it).
- Build/test per test project (full `AOC-ROTP-CS.sln` test is blocked on this dev box by
  the Aoc.Server DLL lock): `Aoc.Protocol.Tests` 114 + `Aoc.GameServer.Tests` 136 â 250
  tests pass. Counted, not run: Aoc.Services.Tests 35 + Aoc.Tether.Tests 19 +
  Aoc.Server.Tests 4 + Aoc.Store.Tests 7 â 315 total test cases.
- Emulation-only. No proxy-to-real-server, no AES-GCM/NMT crypto.
- **Verified end-to-end against the real `AOCClient.exe`** (Windows): full login â
  in-game flow works, and characters persist across client reloads via the SQLite store.

## Project map (C++ source â C#)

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
| *no C++ equivalent* â C#-specific persistent store | `Aoc.Store` (EF Core + SQLite): `IEmulatorStore`, `CharacterStore` |
| `udp_tether_server.h` (legacy, never compiled) | **NOT ported** (do not copy) |

## Runtime / endpoint architecture (VERIFIED against real AOCClient.exe)

Ports and protocol split that actually get the real client in-game (discovered by
debugging `AOC.log` on the client machine):

- **5000** â HTTP/1.1 only. Launcher REST login (`/api/v1/auth/login`) + liveness `GET /`.
- **5001** â HTTPS, configured `Http1AndHttp2`. The game client does BOTH here:
  - REST auth login (`https://127.0.0.1:5001/api/v1/auth/login`)
  - its gRPC ICS channel (`AuthService`/`LauncherService`/`TetherService`/`XClientService`)
- **19021** â UDP tether transport (ARQ).
- **7229** â UDP game-world transport (`Aoc.GameServer` StatelessConnect + spawn).

Key non-obvious facts (cost real debugging time â do not "simplify"):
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
   passes `ref struct` by `ref` â a function that advances the cursor MUST take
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
7. **Pseudo-RNG for secrets** (`RandomNumberGenerator`, `RandomHex(n)`) â mirror the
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
- **`Aoc.Contracts.csproj`** has `<ImplicitUsings>disable</ImplicitUsings>` â the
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
   â the client logs "0's in last byte" and silently drops every game-data packet.
2. **Jitter = 1023** (max) on synthesized SâC packets (`WritePacketInfo(true,1023,false)`).
   Jitter 0 deviates from the client's expectation.
3. **Custom field is gated AND captured during the handshake.** `WriteServerPrefix` writes
   the S>C custom field only `if (cs.CustomFieldCaptured)`, and the value is the client's
   `IntrepidExtData[0:6]` â captured in `GameServer.HandleInitial` from
   `HandshakePacket.IntrepidExtRaw[0:6]` (NOT only in `HandleGameData`). Spawn packets are sent
   in `NativeConnectSequencer.OnHandshakeComplete` *before* any CâS game-data, so capturing only
   in `HandleGameData` would leave `CustomFieldCaptured=false` at spawn â client mis-aligns the
   bunch and drops the spawn. (The C++ parser also captures from the CâS data packet â that path
    stays.) **S>C custom field is 48 bits / 6 bytes** (`GamePacketConstants.ScCustomFieldBits`) â
    SAME width as CâS, matching the C++ reference (`game_server.h: ClientState::CUSTOM_FIELD_BYTES = 6`
    and `write_sc_packet_prefix` which writes exactly `CUSTOM_FIELD_BYTES` S>C bytes). The real
    client parses a 6-byte S>C field; the captured 6-byte client ext (`IntrepidExtRaw[0:6]`) is sent
    verbatim. CâS stays 48 bits / 6 bytes (`CustomFieldBits`), parsed by `GamePacketParser.TryParse`
    with the default width. Getting this wrong (7 bytes S>C) mis-aligns every S>C bunch by 8 bits â
    the client logs "Bunch header overflowed" on the NMT Challenge/Welcome â never sends Login â
    **stalls at `Hello`**. (An earlier build used 7 bytes and regressed the client past NMT.)
4. **`GamePacketParser` reads jitter ONLY `if (HasPktInfo)`** (else 0). Reading it
   unconditionally mis-aligns all `hasPktInfo=0` packets by 10 bits.
5. **`BuildGamePacket` advances `cs.OutSeq` internally** (`(cs.OutSeq+1)&SEQ_MASK`) â callers
   must NOT also increment it (the old `NativeConnectSequencer` did; that is removed).
6. **Handshake `Response` timestamp is logged, not enforced** (`pkt.Timestamp` vs
   `cs.ChallengeTimestamp`); a mismatch is a `Console.Error` warning only.
7. **NMT control-channel bunches MUST have `bControl = 1`.** `NmtBuilder.*` pass
   `control: true` to `WriteNmtBunchHeader` (the `open` flag is `ctx.OpensChannel`,
   not the control flag). Sending NMT `Challenge`/`Welcome` with `bControl = 0` makes
   the real client treat them as replication bunches, so it never opens the
   serverâclient control channel, never processes `NMT_Challenge`, and **stalls at
   `Hello`** (no Login sent). The end-to-end `GameServerHostTests` uses a symmetric
   `NmtDispatcher.Identify` that reads opcodes for both `bControl` values, so it
   does NOT catch this â only the real `AOCClient.exe` does.
8. **Spawn bunches (Session-G) carry `bControl = 1` â this is CORRECT, not a bug.**
   The actor-open bunches for PC / Pawn / PlayerState / Possession / NameUpdate are channel-open
   bunches, and UE5 always sets `bControl = 1` on the first bunch that opens a channel (C++ reference
   `actor_builder.cpp`: "channel-open bunches carry bControl=1"; confirmed at `pc_emitter.cpp:247`,
   `player_pawn_emitter.cpp:690`, `player_state_emitter.cpp:221`). Do NOT "fix" these to `bControl = 0` â
   doing so makes the client treat them as data bunches and it never opens the actor channel.
9. **`NativeConnectSequencer` reads captured fixtures from `Resources\` under
   `AppContext.BaseDirectory`** (i.e. `src\Aoc.Server\Resources\`, copied to the output dir by
   `CopyToOutputDirectory`). The spawn path reads `captured_pc_tail_bytes.bin`. If that file is missing at
   runtime it throws **`DirectoryNotFoundException`** (NOT `FileNotFoundException` â the directory, not just
   the file, is absent in `Aoc.Server`'s output because the fixture lives in the *test* project). That
   exception was silently swallowed by the `Task.Run` in `OnHandshakeComplete`, so the spawn NEVER fired and
   the client hung at `Channels:3` with no error â a multi-session debugging sink. **Deploy the `captured_*.bin`
   fixtures into `src\Aoc.Server\Resources\`** (copy from `Aoc.GameServer.Tests/Resources/`).
10. **Channel-3 reliable ordering is load-bearing.** `PlayerPawnSplicer.AllBunches` emits Possession
    (seq 955) BEFORE NameUpdate (seq 956) so the PC channel sequence is monotonic `954 â 955 â 956`. An
    out-of-order Possession (955 after 956) makes the client drop the channel.
11. **5-second delay after `MapLoaded`.** `NativeConnectSequencer` waits ~5s after the client reports map
    load before sending spawn bunches, to avoid racing the client's level-streaming. Timing was NOT the root
    cause of the earlier "no spawn" (that was the missing fixture, point 9), but the delay is kept.
12. **`IsControl` on spawn bunches is verified against the C++ source and must stay `true`** â see point 8.
    The only `bControl = 0` bunches in the spawn sequence are the NMT control-channel bunches (point 7);
    everything that opens an actor channel is `bControl = 1`.

## What is done

Phases 0â7: scaffold â wire core â crypto/handshake â auth/launcher/tether gRPC
emulators â runnable host â real UDP tether transport â launcher `-LauncherTetherPort`
wiring â XClient gRPC service.

Phases AâF (the live-world `Aoc.GameServer`):
- **A** â game-packet framing (38-bit outer header, FNetPacketNotify, 48-bit AoC custom
  field), full StatelessConnect handshake (HMAC-SHA1 cookie), `UdpGameTransport` on UDP 7229.
- **B** â NMT builder/opcodes/dispatcher (Welcome/Challenge/NetGuidAssign + 25 opcodes).
- **C** â NetGuidAllocator (stride-2 player blocks), IntrepidNetGuid (128-bit), PackageMapExporter.
- **D** â schema-driven actor builder + per-class spawn emitters (PC/Pawn/PlayerState) +
  NameUpdateBunch + PlayerPawnSplicer + `PcV3BlockGenerator` (16-block V3 content-block
  generator). The PC spawn path is fully generated (no captured-tail splice). PC V3
  block headers are correct but payloads for blocks 8/10/11/14 diverge from the capture
  at payload byte 516, causing `ContentBlockFail` â see spawn debugging status below.
- **E** â `WorldClock`, `EventBus` + event structs, `SimulationActor`, `ActorRegistry`,
  `VisibilityManager` (flat all-see-all), `BroadcastManager` (20 Hz tick, fans spawn/delta/
  destroy/movement to clients), `NativeConnectSequencer` (allocates a player NetGUID block on
  handshake and builds the 4 Session-G bunches: PC / Pawn / PlayerState / NameUpdate).
- **F** â host integration: `Aoc.Server` now constructs `GameServerHost`, starts
  `UdpGameTransport` on UDP 7229, wires `HandshakeComplete â BroadcastManager.AddClient`, and
  runs the 20 Hz replication tick. `GamePacketBuilder.BuildGamePacket` wraps each spawn bunch
  in a proper game packet (SC prefix + PacketInfo + bunch bits + termination). Spawn bunches are
  framed and delivered to the client after handshake. `GameServerHostTests` drives a real UDP
  StatelessConnect handshake and asserts the 5 spawn game-packets are received + parseable.

All 250 verified tests green (Aoc.Protocol.Tests 114 + Aoc.GameServer.Tests 136).

### Verified against the real client

- Full flow reaches in-game: launcher REST login (5000) â tether UDP (19021) â client
  REST+gRPC on 5001 â `GetWorlds`/`GetCharacters`/`SelectCharacter`/`Play` â UDP game
  handshake (7229) â Session-G spawn bunches â in-game.
- **Character create/get/select persists** across client reloads (and across server
  restarts by default) via the SQLite store (`Aoc.Store`). The default `EmulatorDb` is
  `data/emulator.db` under the server content root (gitignored); override with the
  `EmulatorDb` config key if needed.

### Spawn debugging status (current â P5 writer parity done, live-client re-test pending)
> **Spawn-info tail grammar RESOLVED (2026-08-08, IDA).** The 197-bit spawn-info tail
> (3929..4125) that the 4011 misparse fell inside is **stock UE5.6 SerializeNewActor** -
> the "AoC forks SerializeNewActor" hypothesis is RETIRED. FInBunch vtable = off_A8A13A8
> (ctor sub_3F176F0); slot 69 = sub_14E8CA0 = **0-wire-bit** in-memory custom-version cache
> lookup (the old "mystery width V" was a phantom); slot 9 = sub_3F20F00 = custom-version
> lookup, NOT GetBitsLeft - SMALL/MAIN and force-quantize are **EngineNetworkVersion gates**
> (version<13 forces quantize; version<23 || ==26 -> SMALL; else MAIN sub_1D30010).
> Decoder: SpawnHeaderReader (src/Aoc.GameServer/Replay/SpawnHeaderReader.cs) - implemented and
> fixture-asserted in SpawnHeaderTests: ReadSpawnTransformTail 3929->4126 (84-bit transform +
> 113-bit documented residual skip), ReadSerializeNewActor 3545->4126 (3 x 128-bit GUIDs + tail).
> Transform loc decodes to [-777664.5, 616578.7, 15952.0] cm (MAIN, prefix 88, v7=1, numbits=24, a1=10);
> the 113-bit residual (4013..4126) is the SNA-caller (ProcessBunch) field, undecoded - see T2.5 section 4.
> **P5 writer parity (2026-08-09): RESOLVED at the writer side.** `SpawnHeaderWriter` +
> `ActorBuilder.WriteSerializeNewActor` now emit the IDA-grounded MAIN vector codec
> (prefix 88 = `|((1<<6) v7 + numbits 24)`, comps = cm×10 = `[-7776645, 6165787, 159520]`) and the
> 113-bit SNA-caller residual constant, byte-faithful to the fixture (SNA 3545..4126). The
> `SpawnLocationOverride` / "pawn spawns at V(0)" claim is retired — the writer replicates the
> resolved transform. Remaining gate: **live-client re-test** (does the real client spawn the
> pawn at `[-777664.5, 616578.7, 15952.0]` cm and render it, not silently drop the actor-open
> bunch at parse time?).
> See docs/Consolidated/V3_Spawn_Wire_Format.md section 1 callout + Debugging/output/T2.5_content_block_region.md section 4.


> ## ?? VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> **SUPERSEDED (2026-08-09, P5):** the "11 blocks (0-10), clean parse ends @4372" profile
> below is the SNA-tail misparse. Authoritative capture content-block region is **exactly 2
> blocks (4126..4372)**: block 0 = destroy `[0][0]` + 128-bit GUID (Obj=169435597217) + stably=0
> + bNew=1 + `0xEE` (140b @4126); block 1 = actor-root `[0][1]` + SIP(88) `0xB1 0x00` + 88b payload
> (106b @4266). Bits 3545..4126 are the **SNA** (3×128-bit GUID + transform + residual) emitted by
> `WriteSerializeNewActor` — NOT 9 stub content blocks. `PcV3BlockGenerator` now emits this 2-block
> topology (P5 Step 3); the `WriteSubobjDynamic` trailing-block-SIP and `WriteSubobjDynamicWithFullGuid`
> compile issues are also resolved. See `PcSpawnGroundTruthTest.CaptureContentRegion_HasExactlyTwoBlocks_EndingAt4372`.
>
> The bullets below were written against **misaligned walkers** and several are now known WRONG:
> - The generator is NOT a "16-block" match: verified capture blocks 0â10 only (block 9 @4126 =
>   `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 +
>   byte `0xEE`, 140b; block 10 @4266 = `[0][1]` + SIP(88) 2-byte `0xB1 0x00` + 88-bit payload,
>   106b; blocks 0â8 = `[0][0]` stubs, block 4 = SIP(1) stably=1, 11b). Clean parse ends at
>   **bit 4372**; blocks 11+ in the capture are garbage/truncation.
> - **"Block 16 (GlobalGMCommands) â RE-ADDED" is FALSE for the capture**: in the bit walk,
>   block 16 is a `[0][0]` stub and the 524-bit GlobalGMCommands sub-object only appears in
>   truncated-tail interpretation (HYPOTHESIS, not capture-verified).
> - **"payloadBits = 4428 (ends exactly at block 15)" is superseded**: the clean parse ends at
>   4372 (block 10 end). 4428 was an artifact of the misaligned walker.
> - **"Block 8 (8 bits) and block 14 (96 bits)" are wrong**: block 8 is `[0][0]` SIP(33) 13b;
>   block 14 is a `[0][0]` stub. The `DD 93 60 ...` 96-bit payload exists in **zero** fixtures.
> - The "block 10 fully consumed / DecodeRepLayoutStream" claim was based on `[1][1]`
>   misalignment â block 10 is actually `[0][1]` actor-root SIP(88).
> - Per-block SIP after `[0][0]` blocks does NOT exist in the capture (stably=1 block 4 and
>   bNew=1 block 9 have no block SIP) â contradicts the "SIP(payloadBits) always read" bullet.
> - What remains actionable: `PcV3BlockGenerator.cs` does not even compile
>   (`WriteSubobjDynamicWithFullGuid` undefined @line 94) and `WriteSubobjDynamic` still emits
>   a trailing block SIP. See `docs/archive/INFO - V3 [1][0] Block Format.md` for the verified topology.

> **`AOC_SPAWN_SOURCE` is retired.** The *generated* path is the **only** spawn source:
> `NativeConnectSequencer.OnHandshakeComplete` calls `PlayerPawnSplicer.Assemble`
> unconditionally. The captured-replay paths (`AssembleWithCapturedTail`,
> `PossessionBunch.BuildVerbatim`) are retained for diagnostics only.
> The one live spawn env var is **`AOC_SPAWN_MINIMAL`** (`NativeConnectSequencer.cs`):
> unset/default emits 4 bunches `{PC, Pawn, PlayerState, Possession}`;
> `AOC_SPAWN_MINIMAL=0` emits all 5 (adds NameUpdate).

### Replay<->client PacketId alignment (VERIFIED 2026-08-07, T2 x64dbg trace x T0 fixture)

Closed-form rule: `clientPacketId = InitialSeq(14265) + 4 + nonKeepaliveIndex(pkt)`.
The **+4** is the NMT handshake burning OutSeq 14265-14268 (Challenge ch0/954, Welcome
ch0/955, then 2 empty keepalives) before the ReplayLoop starts at 14269. Verified anchors
(exact): pkt#0->14269 ch0/954, pkt#2->14270 ch0/955, pkt#22->14289 ch3 seq 954/955/956/957
(4 bunches), pkt#23->14290, pkt#81->14348 ch19/957. This supersedes the "measured +2 drift"
in `docs/Consolidated/Correlated_NetGUID_Export_Schema.md` section 2.2 (+2 is only the
asymptotic value; the offset is +4 at pkt#0, +3 at pkt#2, +2 thereafter).

- **Fixture oseq is NOT a valid alignment key** (3,494 packets span only 2,141 oseq
  values - oseqs repeat and gap). Client PacketId = emulator OutSeq (compressed:
  keepalives with `bunch_bits==0` do NOT advance it; NMT Challenge/Welcome/keepalives
  DO advance it via `GamePacketBuilder.BuildGamePacket`/`BuildKeepAlive`).
- **Missing client log line != missing packet.** The client consumes PacketIds for
  packets whose content it drops (pkt#4-21 -> 14271-14288 logged zero "Received" lines).
- **The client's `Received: Channel[%d]` prints the LOCAL remapped channel index, not
  the wire channel** (name-keyed wire->local hash table, IDA `a1+6656`, "Adding channel
  mapping %d to %d" @0xA9D16C8; confirmed wire ch85->local ch4, ch15753->local ch19).
- **Replay feed overruns the client during level load** (~1.7-1.8s game-thread stall
  right after the Verra map-load packet in both runs; ~40% of packets dropped, so
  client-log-derived statistics are lossy). See `Debugging/output/replay_alignment_T2.md`.

### NetGUID exports wire format (RESOLVED 2026-08-04) - Phase 0E complete

The S->C NetGUID export section is fully resolved via IDA decompile
(`sub_427E810` ReceiveNetGUIDBunch, `sub_42740F0` InternalLoadObject). Plain grammar,
no shift: `gate(1) + count(int32 LE)` then per-entry `GUID(128) + flags(1B)`; if
`flags&1` (hasPath): `[recursive outer entry] + FString` (int32 len incl NUL; ANSI or
wide byte-swapped) and only then, if `flags&4`, a `uint32` checksum. A null GUID
(low-64 == 0) ends an entry after exactly 128 bits. All 15 oracle chains validate
`consumed == BunchDataBits == trace BitPos` (`Debugging/output/probe_exports12.py`).
Overturns the prior "<<1" shift theory and the "411-bit field mask" model; the
export count is int32, not uint16 (uint16 applies only to MustBeMappedGUIDs). Full
grammar: `docs/Consolidated/NetGUID_Exports_Wire_Format.md`.

Phase 1 pending: `BunchFramingWalker` ChName gate -> `reliable||open`; stream-start
correction `bsb - (hpkt ? 0 : 1 + 8*hsrv)`; `PartialReassembler` exports-stripping.

### Live content-block parse verification (2026-08-03, runtime - resolves the block-SIP contradiction)

Six x64dbg log-only breakpoints were validated against the live `AOCClient-Win64-Shipping.exe`
parser during a replay-mode capture. Full detail: `Debugging/x64_breakpoints.csv`,
`Debugging/analysis_v3_blocks.md`, `docs/Consolidated/TRACE - ReadSubObject Registration.md` (section 7).

- **15,685 / 15,685 content-block batches closed exactly to the bit** (header + SIP NumPayloadBits
  + payload == batch TotalBits for every batch; e.g. a 7094-bit batch ends at exactly 7094).
- **Every `[0x]` block reads `SIP(NumPayloadBits)` then carves a payload sub-reader** -
  `ApplyContentBlock.total == NumPayloadBits` on every block; `ReadFieldHeaderAndPayload` consumes
  pos 0->total. `[01]` header = 2 + 8/16 SIP bits; `[00]` header = 2 + variable sub-object fields +
  8/16 SIP bits. **This confirms the "ALWAYS reads SIP(payloadBits)" IDA bullet below and supersedes
  the "no block SIP" claim inside the 2026-07-30 VERIFIED CORRECTION block above** - the generator's
  `WriteSip(payloadBits)` (SIP(0) for empty blocks) is correct.
- **No parse errors** across the capture (FBitReader error byte +0x29 bit 0x02 never set).
- FBitReader fields: `buf@+0x90, total@+0xA0, pos@+0xA8` (64-bit). The reader is **not always `rcx`**:
  `rdx` for `ReadContentBlockPayload`/`ProcessContentBlock`; 5th stack arg for
  `ReadFieldHeaderAndPayload`; `ActorRootMainLoop` = recursive RepLayout walk (32-bit idx/cnt @ a2+0x18/0x1C).
- Open item: the vtable[832] / GlobalGMCommands "SubObj: Null" root cause is still untraced (TRACE doc section 7).

- **PC V3 bit-length framing â FIXED.** `PcV3BlockGenerator.Build` no longer appends a
  synthetic V3 end marker and returns exact `out int payloadBits`; `BuildBunch` declares
  `bunchDataBits = (uint)payloadBits`. Verified: `payloadBits = 4428` (ends exactly at
  block 15), old path over-declared by 4 pad bits. The client now reports the PC bunch
  as `Size 6.0+553.5` (553.5 B = exactly 4428 bits).

- **PC bunch `bHasPackageMapExports=1` â FIXED.** `BuildBunch` now sets
  `ExplicitHasPme = true, HasPmeValue = true` (PC always emits exports via
  `BuildPcExportEntries`). The client no longer reads the export table as the actor
  NetGUID.

- **Block 16 (GlobalGMCommands)  RE-ADDED.** `PcV3BlockGenerator.Build` now emits
  blocks **0..16** (block 16 is GlobalGMCommands dynamic sub-object, subIdx=48, classObjId=12928).
  Block 16 in the capture was truncated; the generator produces a complete [0][0] block.

- **PC V3 block-frame SIP/payloadBits framing  FIXED (IDA confirmed).** `ReadContentBlockPayload`
  `(sub_3F2DA40)` ALWAYS reads `SIP(payloadBits)` after the block header + sub-path for
  `[0][0]`/`[1][0]` blocks. The generator was missing this per-block SIP, causing the reader
  to consume the next block&#39;s header bits as the SIP value, misaligning all subsequent blocks
  and eventually reading past the bunch end ? `ContentBlockFail`. Fixed: `WriteSubobjDynamic`
  and `WriteStablyNamedSubobj` now emit `w.WriteSip(payloadBits)` after sub-path data (always
  `SIP(0)` for blocks without payload). IDA bit order confirmed: first read bit = isChannelActor,
  second bit = hasRep (comments updated to match).
- **`SerializeNewActor` succeeds â channel 3 opens.** The client resolves `AoCPlayerControllerBP_C`
  (NetGUID 16777216, replicator created). PC channel 3 is open.

- **LEGACY format (`[1][1]` RepLayout) â VERIFIED via IDA.** `sub_143F2DC60` (ReadPropertyChangeHeader, ported as `ActorRootReader.DecodeProperties`)
  reads `[SerializeInt(handle, MAX=37)][SIP(payloadBits)][value]`. `ActorRootReader.DecodeProperties` and
  `WriteRepLayoutBlock` now match this format. 3 RepLayout decoder tests pass (block 10 fully
  consumed, capture structural comparison matches).

- **Actor-root format (`[0][1]` blocks) â VERIFIED via IDA.** `ActorRootReader.Decode`
  (`Aoc.Protocol.Replication`, port of `sub_1444E55B0` / ReceiveProperties_r) decodes the
  SIP command tree: `[SIP(cmdIndex+1)] [SIP(valueBits)] [value]` with `SIP(0)` terminator.
  The legacy `DecodeActorRootStream`/`V3PayloadDecoder` were removed in Phase 2 (2e).

- **Two different vtable functions confirmed via IDA:**
  - `vtable[400]` (offset 0x190) = `SerializeInt(this, &value, max)` â bounded bits,
    `ceil(log2(max))`. Used for LEGACY handles.
  - `vtable[408]` (offset 0x198) = `ReadIntPacked(this, &value)` â LSB SIP bytes.
    Used for LEGACY payload sizes AND all actor-root reads.
  The earlier "MSB-vs-LSB encoding" diagnosis was incomplete; those are genuinely
  separate virtual functions with different call signatures.

- **Verified-correct, do NOT touch:** export section + `SerializeNewActor` + bunch
  bit-length framing (`payloadBits` / `bunchDataBits`). PME=1 on PC bunch.

- **Pawn and PlayerState spawn bunches:** Generated by `SpawnEmitters.BuildPawnSpawn` /
  `BuildPlayerStateSpawn` with correct export + SNA structure. The actor-root format is
  decoded now (Phase 2: `ActorRootReader.Decode`); a live-client re-test confirming the
  full spawn sequence is still pending.

- **Phase B (delta updates):** `ActorState` + `PropertyEmitter` implemented, per-channel
  flush policy active (reliable channels emit, unreliable discard). Not yet tested
  end-to-end.- **V3 per-block dump + client diff - added (2026-08-03).** `V3BlockDump` walks each replay
  content region with `ContentBlockReader` (capturePayload) and writes one CSV record per
  block; `Debugging/diff_v3_blocks.py` diffs it against the RCP trace. Gated by
  `AOC_SPAWN_V3_DUMP`; outputs land in `Debugging/output/` (never %TEMP%). Offline re-gen
  without restarting a running server:
  `AOC_SPAWN_V3_DIFF_REPLAY=1 dotnet test src/Aoc.GameServer.Tests/... --filter DumpReplayContentBlocks`.
- **First-run finding: content regions are NOT packet `BunchBits` windows.** The client logged
  18,221 blocks in 15,685 regions (dominant `(consumed=31, numBits=21)` x13,247; all regions
  close exactly). Replay packets carry ~843-bit windows hosting MANY channel bunches (trace
  Seq=954 spans 6 channels). Walking the whole window over-parses to 182k phantom records with
  28k MALFORMED stops; the walker still reproduces 55/294 client shapes (incl. 363x of the
  dominant (31,21)) - so the block grammar is correct and content-region extraction from the
  channel-bunch framing is the missing piece. `ReadBitsToBytes` now refuses payloads larger
  than the region's remaining bits (previously pre-allocated ~256MB/block on garbage SIP ->
  10+GB RSS / OOM). Full detail: `Debugging/v3_block_dump.md`.



## What is NOT done / out of scope

- **AES-GCM / NMT channel encryption.** The original C++ emulator does not implement it
  either, so there is no reference behavior to port. The UE5 channel stays cleartext.
- **Full-replay parity (Phase 3).** The actor-root format itself is done (Phase 2:
  `ActorRootReader.Decode`, port of `sub_1444E55B0`), but full-replay parsing still
  diverges from the client: 34,295 blocks flagged MALFORMED (trailing-SIP grammar
  divergence), channel count 676 vs the schema's 362, and `actor_path` is null pending
  export-FString capture. Precise ActorClass/actor-path mapping remains best-effort.
- **Live-client tuning (mostly verified).** The S>C AoC custom field is written as **48
   bits (6 bytes)** on every S>C game packet (`GamePacketConstants.ScCustomFieldBits`), matching
   the C++ reference (`game_server.h` `ClientState::CUSTOM_FIELD_BYTES = 6` / `write_sc_packet_prefix`)
   and the real client. A 7-byte S>C field mis-aligns every S>C bunch by 8 bits â "Bunch header
   overflowed" â no spawn â UI disabled. CâS stays 48 bits (6 bytes). The
   custom field value is the captured client `IntrepidExt[0:6]` zero-padded to 7 bytes until a
   captured S>C value is available. The SIP framing fix resolves the root cause
   of `ContentBlockFail`; live-client re-test in progress.
   clients and movement replication beyond spawn are implemented but need live-client
   `NetTraffic` iteration to confirm fidelity.
- **Legacy `udp_tether_server.h`** (single-packet `open_session`, no retransmit ring) â
  deliberately not ported; it makes the real client hang.
- **Persistent store migration / schema evolution.** `EmulatorDbContext` uses
  `EnsureCreated()` â no EF Core migrations. If the schema changes, delete the DB
  file (default: temp file). A production emulator would need real migrations.
- **XClient proxy-mode forwarding** (`proxy_forward`, `set_proxy_channel`,
  `set_relay_callback`) â emulator is emulation-only.
- **Actual game client launch** â operator responsibility. The emulator only serves the
  ICS services the client talks to.

## Where to start new work

- New gRPC service? Copy the `Auth`/`XClient` split: add `*Emulator.cs` + `*ServiceImpl.cs`
  in `Aoc.Services`, register in `Aoc.Server/Program.cs`, add tests in `Aoc.Services.Tests`.
- New wire codec? Add to `Aoc.Protocol` (or `Aoc.Tether/Wire` for tether framing) with a
  round-trip test in the matching `*.Tests` project.
- Keep the emulator `net9.0` + VS2022-compatible. Do not bump to net10.

