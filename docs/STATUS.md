# STATUS — Current State

> **The one current-state page.** If a fact about "where we are" exists in AGENTS.md or a
> wire doc, this page is its owner. Every claim carries a date. When something changes,
> update this file (and the owning canonical doc) in the same commit — that's the
> keep-current contract.
>
> Updated: 2026-08-13 (docs reorganization)

## End-to-end state

Verified against the real `AOCClient.exe` (as of 2026-08-09 P5; live re-test pending):

- Full flow reaches in-game: launcher REST login (5000) → tether UDP (19021) → client
  REST+gRPC on 5001 → `GetWorlds`/`GetCharacters`/`SelectCharacter`/`Play` → UDP game
  handshake (7229) → Session-G spawn bunches → in-game.
- Character create/get/select persists across client reloads and server restarts (SQLite store).
- **Spawn: writer parity DONE (P5, 2026-08-09).** `SpawnHeaderWriter` +
  `ActorBuilder.WriteSerializeNewActor` emit the IDA-grounded MAIN vector codec and the
  113-bit SNA-caller residual constant, byte-faithful to the fixture (SNA 3545..4126).
  **Remaining gate: live-client re-test** — does the real client spawn the pawn at
  `[-777664.5, 616578.7, 15952.0]` cm and render it, or silently drop the actor-open bunch?
  (Procedure: `docs/RUNBOOK-live-client.md`.)

## Open items (dated)

| Item | Since | Owner doc | Status |
|------|-------|-----------|--------|
| Live-client re-test after P5 writer parity (pawn spawn location + render) | 2026-08-09 | `wire/V3_Spawn_Wire_Format.md` §1 | **BLOCKING GATE** — next live session |
| V3 → post-V3 boundary rule (no explicit terminator; hand-off after actor-root block) not formally proven for all actor types | 2026-08-12 | `wire/ReplicationGrammar.md` §3 | Open — IDA trace of `sub_3F2F820`→`ReceiveProperties_r` pending for Pawn/PlayerState |
| Post-V3 root property substream: handle maps for PC/Pawn/PlayerState not extracted from `Z_Construct_UClass_*` (symbols stripped; using SDK headers) | 2026-08-12 | `wire/ReplicationGrammar.md` §5, `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | Partial — PC from SDK headers; Pawn/PS placeholders |
| `SpawnTailResidualBits` (127) / `CloseReason` / `LocationMaxBits` are capture-derived, not first-principles | 2026-08-09 | `wire/ReplicationGrammar.md` §1.2 | Open |
| NetGUID export interaction with V3 blocks: SIP-peek/rewind discriminator retained as heuristic | 2026-08-04 | `wire/ReplicationGrammar.md` §4 (open items) | Open |
| Possession/NameUpdate RPC handles + channel/sequence constants are capture-derived | 2026-08-09 | `wire/ReplicationGrammar.md` §6 | Open |
| Pawn / PlayerState spawn V3 topology unverified (only PC has verified 2-block topology) | 2026-08-09 | `wire/ReplicationGrammar.md` §7 | Open |
| Character appearance emission (pawn channel, stably-named sub-object) | 6a | `plans/PLAN - Emit Character Appearance.md` | Active plan; prereq = PC ContentBlockFail fix |
| Full-replay oracle parity: 34,295 MALFORMED blocks, channel count 676 vs 362, `actor_path` null pending export-FString | Phase 3 | `wire/ReplicationGrammar.md` (full-replay section) | Open |
| vtable[832] / GlobalGMCommands "SubObj: Null" root cause | 2026-08-03 | `ida/TRACE - ReadSubObject Registration.md` §7 | Untraced |
| Movement replication beyond spawn needs live-client `NetTraffic` iteration | 2026-08-09 | — | Open |

## Resolved (recent)

- **2026-08-12 (Phase A):** client-exact V3 content-block start = **bit 4140** in
  `captured_pc_spawn_reassembled.bin` (127-bit `SpawnTailResidualBits`); 4126 = fixture
  walker anchor (113-bit `FixtureResidualBits` = 4140 − 14). Code: `SpawnHeaderReader.cs`.
- **2026-08-09 (P5):** SNA writer parity; 2-block PC content topology (destroy 140b +
  actor-root 106b, ends @4372); "pawn spawns at V(0)" claim retired.
- **2026-08-07 (T2):** replay↔client PacketId closed form: `clientPacketId =
  InitialSeq(14265) + 4 + nonKeepaliveIndex(pkt)`. Supersedes the "measured +2 drift"
  (that's only the asymptotic value). Details: `evidence/replay_alignment_T2.md`.
- **2026-08-04:** NetGUID export grammar RESOLVED (`gate(1)+count(int32)`, null-GUID
  entry end; 15/15 oracle chains). Overturns the `<<1` shift / 411-bit mask / uint16-count
  claims. Owner: `wire/NetGUID_Exports_Wire_Format.md`.
- **2026-08-03 (live x64dbg):** 15,685/15,685 content-block batches close exactly to the
  bit; every `[0x]` block reads `SIP(NumPayloadBits)` then carves the payload sub-reader.
  This **supersedes** the 2026-07-30 "no block-level SIP" claim (which is archived with
  the correction noted in `wire/ReplicationGrammar.md` §2.2).
- **2026-08-01:** `PcV3BlockGenerator.cs` compiles; no trailing block SIP in
  `WriteSubobjDynamic`. (Earlier "does not compile" claims are stale.)

## Test status (single home for counts)

Verified green **2026-08-13** on this box (re-run to refresh; numbers drift as work lands):

- `Aoc.Protocol.Tests` + `Aoc.GameServer.Tests` — the two reliably-runnable projects
  (full-sln test blocked locally by the Aoc.Server DLL lock).
- Run: `dotnet build src/Aoc.Protocol.Tests src/Aoc.GameServer.Tests` then
  `dotnet test` on each. If only the .NET 10 runtime is present: `DOTNET_ROLL_FORWARD=LatestMajor`.
- Total `[Fact]`+`[Theory]` attributes at 2026-08-13: 302 (Protocol 74, GameServer 169,
  Services 35, Tether 13, Server 4, Store 7).

## Env-var gates (single owner)

| Var | Default | Effect |
|-----|---------|--------|
| `AOC_SPAWN_MINIMAL` | unset | unset/default = 4 bunches {PC, Pawn, PlayerState, Possession}; `=0` adds NameUpdate (5) |
| `AOC_SPAWN_NPC` | unset | 6a proof-of-loop: spawn ONE NPC at the fixture ground-truth location |
| `AOC_SEND_ACK_GOODMOVE` | off | reply to client ServerMove acks (M5) |
| `AOC_SEND_SULV_ACK` | off | ack level-visibility (SULV) changes (M5) |
| `AOC_DUMP_CS` | off | dump first 30 post-handshake C→S packets to `Debugging/output/cs_capture_<ts>.log` |
| `AOC_SPAWN_V3_DUMP` / `AOC_SPAWN_V3_JSON` / `AOC_SPAWN_V3_DUMP_FILE` / `AOC_SPAWN_V3_VERBATIM` | off | V3 per-block dump pipeline (CSV/JSON) + verbatim capture region |
| `AOC_SPAWN_V3_DIFF_REPLAY` | off | offline re-gen of V3 dump from replay without a running server |
| `AOC_SPAWN_V3_REPLAY_FILE` / `AOC_SPAWN_V3_SPAWN_FILE` | default | fixture paths for the V3 dump pipeline |
| `AOC_SPAWN_REPLAY_MAX_PACKETS` | unset | cap packets in replay mode |
| `AOC_SPAWN_BUNCH_KINDS` / `AOC_SPAWN_BUNCH_KINDS_CPP_DECODED` | off | test-only bunch-kind histogram gates |

`AOC_SPAWN_SOURCE` is **retired** (2026-08-09): the generated path is the only spawn source;
captured-replay paths exist for diagnostics only.

## Verified-correct — do NOT touch

- Export section + `SerializeNewActor` + bunch bit-length framing (`payloadBits` /
  `bunchDataBits`). PME=1 on PC bunch.
- Wire-fidelity rules 1–13 in `AGENTS.md` / `src/Aoc.GameServer/DOX_AGENTS.md`
  (sentinel bit, jitter 1023, 48-bit custom field, bControl rules, fixture deployment…).
