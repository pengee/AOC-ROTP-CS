# STATUS — Current State

> **The one current-state page.** If a fact about "where we are" exists in AGENTS.md or a
> wire doc, this page is its owner. Every claim carries a date. When something changes,
> update this file (and the owning canonical doc) in the same commit — that's the
> keep-current contract.
>
> Updated: 2026-09-06 — **Stage 6 v3 client-trace capture pipeline: per-bunch identity join**
> (v2 trace's HDR BP was dead → no per-bunch identity, 43.9% of bunches "not observed"; v3 set =
> 14 IDA-verified log BPs incl. header-dispatch merge point `0x4231CAB`; aligner joins on
> (channel, ordinal) with Total/export-span/SNA-span/CheckSeq oracles). Re-capture runbook:
> `docs/RUNBOOK-trace-capture.md`. (2026-08-28 live run: full-replay decode now routes every
> actor channel by its real class CDO path; FString/ObjectRef value-decode hardened.
> 2026-08-25: possession model identified as PC.Pawn property replication (handle 90); root-block emitter fixed;
> transport stabilized; ClientRestart-RPC possession model disproven.)
>
> **Possession (CORRECTED 2026-08-28):** the client **fully possesses** in the replay — a complete
> login, NOT a spectator session; PC/Pawn/PS opens are processed and components instantiated
> client-side ✓. Possession is **PC.Pawn property replication**, confirmed from `ClientLogs/AOC.log`
> (frame 575) + capture re-scan (`Debugging/output/pc_pawn_handle_confirm.txt`): a ch3 `ActorReliable`
> bunch (Seq 992) sets the PC's `Pawn` property (**wire handle 90**) to the pawn's `FIntrepidNetworkGUID`
> (`ObjectId 10341538 / ServerId 60 / Randomizer 1860730596`, 129-bit value = 1 export-control bit + bare
> 128-bit GUID). The client's `OnNewPawn` fires and it answers with the C→S `ServerAcknowledgePossession`
> RPC. **The earlier `ClientRestart`/`ClientInitializeCharacter` RPC model is RETIRED** — `ClientRestart`
> is a real UFunction but not on the spawn-possession path (absent from the run-3 RPC capture; the replay
> possesses without it). See `wire/ReplicationGrammar.md` §6.
>
> **2026-08-28 (live run — client launched via launcher in replay mode):** MAJOR — the synthetic
> PC/Pawn/PlayerState spawn pipeline is ACCEPTED by the real client. `ClientLogs/AOC.log` shows the
> client opened ActorChannels 3/4/5 as `AoCPlayerControllerBP_C` / `PlayerPawn_C` / `AoCPlayerStateBP_C`
> with NetGuids `16777216 / 16777218 / 16777220`, exactly matching the server-emitted GUIDs in
> `aoc_spawn_dump.txt`. So SNA + V3 blocks + export/component-subobject emission is wire-correct; the
> M5/M6 spawn-acceptance gate is effectively PASSED for PC/Pawn/PS.
> **Possession mechanism RESOLVED (2026-08-28):** possession = replicate `PC.Pawn` (handle 90) with the
> pawn `FIntrepidNetworkGUID` (129-bit form) on ch3 — see `wire/ReplicationGrammar.md` §6. The old
> `ClientRestart`/`ClientInitializeCharacter` RPC path and the `PossessionBunch` field-command
> (`AOC_SEND_POSSESSION` gate) are RETIRED as the wrong model. Net effect: the spawn-acceptance gate
> (M5/M6) is now fully passed for PC/Pawn/PS in the live run (channels 3/4/5 opened + possessed), and the
> emitter **rewire is DONE (2026-08-29)**: `PossessionEmitter.Build` emits the `PC.Pawn` property change
> (handle 90, 129-bit NetGUID) on ch3 at `PcChSequence + 1`, wired into `PlayerPawnSplicer.Assemble`
> (replacing the retired `PossessionBunch`). Zero captured bytes embedded (only the 17-bit structural
> envelope is a constant). Unit-verified (`PossessionEmitterTests` + spawn-sequence tests green). The
> remaining gate is the **live re-test (F2/M6)**: confirm the real client leaves Spectating + the pawn
> becomes possessed. After that: pivot to the literal 6a goal — spawn ONE NPC (emission spine
> `BroadcastManager`/`ActorRegistry`/`PropertyEmitter` currently dead).
>
> **Root-block fix:** genuine PC-open root = `[1][1] SIP(15)` + payload `000100000010000`
> (flags at payload offsets 3, 10). The old h12/h13/h15/h14 property stream is retired.
> Emitter fixed (`PcV3BlockGenerator.WriteV3Blocks`); client no longer crashes at spawn.
>
> **Transport fixes:** (1) `SIO_UDP_CONNRESET` ioctl stops ICMP-reset spam after client death;
> (2) honest notify history (`session.OutNotifyHistory` shift-register fed by parsed AckedSeq,
> gated post-bootstrap) fixes the ~40 s reliable-window overflow disconnects. Sessions now
> live indefinitely.
>
> **Probe infrastructure:** `PcRpcProbe` env-driven system (`AOC_RPC_HUNT`, `AOC_CIC_SWEEP`,
> `AOC_CIC_HANDLE`, `AOC_CIC_ENVELOPE=dsp|si|sip`, `AOC_CIC_WRAP=root|raw`,
> `AOC_CIC_PACE_MS`) with auto-resume cursor surviving reconnects. All raw-mode coverage VOID.
> Sweep interpretations INVALIDATED by runs 9/10 (stock path unused).
>
> Prior entry: 2026-08-25 (late) actor-open root-payload reader map.
>
> **Milestone/phase tracking** lives in `plans/PLAN - Roadmap.md`.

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
| Chat novel-message emission + live render gate (M3 follow-on): mapping `field0`/`field1`/`field2` + 3/11-bit gap + 26-bit `0x32` tail for an arbitrary message (vs the GameSystemsPlugin SDK header `FClientSendChatData`), and the real-client chat render gate | 2026-08-15 | `wire/Chat_Wire_Format.md` §7 | **DEFERRED** — M3 closed on byte-fidelity only; writer is reader-inverse (round-trips decoded capture values), not a from-scratch encoder |
| V3 → post-V3 boundary rule (no explicit terminator; hand-off after actor-root block) not formally proven for all actor types | 2026-08-12 | `wire/ReplicationGrammar.md` §3 | Open — IDA trace of `sub_3F2F820`→`ReceiveProperties_r` pending for Pawn/PlayerState |
| Post-V3 root property substream: handle maps for PC/Pawn/PlayerState not extracted from `Z_Construct_UClass_*` (symbols stripped; using SDK headers) | 2026-08-12 | `wire/ReplicationGrammar.md` §5, `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | Partial — **PC: handle map derived from the genuine capture decode and a working synthetic emit now exists** (`PcV3BlockGenerator.Build`, 2026-08-18): emits `NetDormancy(13)=114` + `bAlwaysRelevant(12)=True` via the OPEN no-SIP grammar; `SpawnLocation(17)` and NetGUID/struct root props (PlayerState/Pawn/CaravanLaunchNode 14/15/20) are deferred (partial root stream is valid). **Pawn derived** (`APlayerPawnSchema.cs` + `PhaseB_Schema_Extraction_APlayerPawn.md`, 2026-08-14, 31 root props base-first AActor→APawn→ACharacter→ABaseCharacter) — but note the pawn *spawn* carries no post-V3 stream (§3.3), so the root map is only testable against future delta captures; **PlayerState emitter RESOLVED 2026-08-18** (synthetic `PlayerStateV3BlockGenerator`, no captured bytes). The 2026-08-15 a.m. claim "72-bit ObjectRefCodec byte-exact vs ch78 PlayerState ref" is **superseded** (misparse; codec kept as round-trip unit only). **Pawn emitter still embeds `PawnSpawnTemplate` captured-constant blobs — see open item below (P2 approved).** |
| Pawn post-V3 end-to-end validation (M2 follow-on): full **delta-bunch** BitDiff first-diff-bit = −1 + V3→post-V3 boundary proof via IDA trace `sub_3F2F820→ReceiveProperties_r` (actor-root decode on pawn/PS capture) | 2026-08-15 | `wire/ReplicationGrammar.md` §5/§7 | **RESCOPED 2026-08-15 p.m.** — the *spawn* side of this row is CLOSED: pawn spawn BitDiff `Passed=true` (FirstDiffBit −1, 619 B) on ch78+94+111 (`PawnSpawnBitDiffTests`) with GUID-remap + export-stripped frame alignment (preconditions (c)+(d) done). The earlier "72-bit ref / post-V3 stream" mechanism claim was a misparse (superseded in ReplicationGrammar). Remaining gated parts: (a) IDA session (0 open), (b) a **delta** capture byte file (none exists), (e) delta-bunch distinction. |
| `SpawnTailResidualBits` (127) / `CloseReason` / `LocationMaxBits` are capture-derived, not first-principles | 2026-08-09 | `wire/ReplicationGrammar.md` §1.2 | **Partial — the live synthetic PC path (`PcV3BlockGenerator.Build`) emits NO captured residual; since 2026-08-24 (evening) it writes the genuine-proven `PostTransformTailBits` (40 zero bits, PC-only) after the transform.** The shared `ActorBuilder.WriteSerializeNewActor` still calls `SpawnHeaderWriter.WriteSpawnTailResidual` (127 captured bits) on the **legacy captured-replay** paths only (`BuildPcSpawnFromCaptured` / `BuildPawnSpawnFromCaptured`); those are the byte-faithful replay mode, not the synthetic run path. **ELIGIBLE FOR RETIREMENT** now that P2 (2026-08-18 p.m.) landed the synthetic pawn — no captured-byte writer must survive on the run path; retirement is a cleanup step (low priority). |
| NetGUID export interaction with V3 blocks: SIP-peek/rewind discriminator retained as heuristic | 2026-08-04 | `wire/ReplicationGrammar.md` §4 (open items) | Open |
| **Possession / character-init signal:** client reaches spectating but never possesses. C→S RequestInit → S→C ClientInitializeCharacter handshake identified (both parameterless per SDK); FName indices known (CIC=0x553AB, RIC=0x1DCD1). **2026-08-26:** the RPC dispatcher is **FOUND** — `sub_3F33E80` (`UActorChannel::ReceivedRPC`): reads the RPC **FName** from the bunch, resolves `UFunction` via `sub_1741E70`, invokes via `sub_44E4D20` (ProcessEvent). It is FName-based (not index-based), so the emulator's `PcRpcProbe` `ClientRestart=36` maps 1:1 to the client's FName `"ClientRestart"`. Separately, `sub_34E4620`→`sub_34E4620` is the **property-replication** command processor (not RPC). `ClientRestart` (Possession) sits as an **RPC command** on ch3, dispatched by `sub_3F33E80`. Canonical trace: `ida/TRACE - ch3 Command Dispatch.md`. **Run-2 capture (2026-08-26) was BROKEN** — all three bps read wrong slots (CMD bp inside the `0x9E3779B9` hash loop; RPC bp at `[rsp+0x50]` instead of `[rsp+0x48]`; READER bp on an array-init loop). No FNames recovered; corrected bp set in TRACE §3 / §9. | 2026-08-25 | `wire/V3_Spawn_Wire_Format.md` (supersession banner), `wire/ReplicationGrammar.md` §6, `ida/TRACE - ch3 Command Dispatch.md` | **BLOCKING→GATED on re-run** — dispatcher found; remaining work is a live replay re-run with the CORRECTED bps: RPC bp at `0x3F33EFB` logging `[rsp+0x48]` (FName `v70`, low dword = index) + CMD bp at `0x34E48CE` (entry `r10`, FName at `[r10+0x00]`/`[r10+0x08]`), to capture `ClientRestart`'s bit position in the ch3 wire and confirm ch3 placement (TRACE §3/§9) |
| Pawn / PlayerState spawn V3 topology unverified (only PC has verified 2-block topology) | 2026-08-09 | `wire/ReplicationGrammar.md` §7 | **PlayerState RESOLVED 2026-08-18** (synthetic `PlayerStateV3BlockGenerator`, 5 content blocks + `[0][1]` terminator, no captured bytes, wired via `BuildPlayerStateSpawn`). **Pawn RESOLVED 2026-08-18 p.m.** — 9-GUID V3 topology now emitted first-principles (`PawnV3BlockGenerator`, zero captured bytes, 4950 b / 619 B standard path), replacing the old `PawnSpawnTemplate` captured-constant blobs. **P2 COMPLETE.** |
| **P2 — Pawn emitter rework (IDA-grounded, first-principles)** replaces `PawnSpawnTemplate` captured-constant blobs (`B1Tail`/`B4Pre`/`B5Payload`/`B7Payload`/`B8Tail`/`B9Payload`, transform `Residual`, `Hash64`) with generated content. Approved 2026-08-18 (user chose "IDA-grounded full rework") to honor the standing Option-2 no-captured-bytes rule. Requires: pawn V3 block topology from the binary, pawn `RepLayout` handle map (root + 6 component sub-objects) + 72-bit `ObjectRefCodec` + 5-bit post-V3 handle width — all derivable via IDA MCP on `AOCClient-Win64-Shipping.exe` (same approach that resolved PC SNA `sub_17740E0` and the content-block grammars). | 2026-08-18 | `wire/ReplicationGrammar.md` §3.3, `schema/PhaseB_Schema_Extraction_APlayerPawn.md` | **COMPLETE (2026-08-18 p.m.)** — `PawnV3BlockGenerator` rewritten zero-captured: preserves the genuine 9-block V3 topology + per-block bit lengths (from `PawnSpawnTopologyTests`, 4950 b / 619 B standard path), emits the spawn location from `SpawnProfile` (MAIN ÷10), mints sub-object GUIDs via `FIntrepidNetworkGUID{ObjectId,ServerId,RndFor}`, and uses the well-known class constants `PawnClassArchetypeObj`/`PawnClassLevelObj` (cf. `PcArchetypeObj`/`PcLevelObj`). Every captured value region (127 b SNA residual, 64 b S0 hash, all component tails/payloads B1–B9) is emitted as ZEROS of identical bit length so the client's block walk stays aligned. **Capture-comparison gates retired**: `PawnSpawnBitDiffTests` / `PawnSpawnFullBunchTests` / `PawnVariant646Tests` deleted (they required byte-faithful capture, incompatible with the no-captured-bytes rule); replaced by `PawnSpawnEmitterTests` (first-principles: structural fidelity at genuine offsets, location round-trip, and explicit zero-value-region assertions). GameServer.Tests 236/236 pass. **Handle-map correction (2026-08-18):** the player-pawn post-V3 handle map is `APlayerPawnSchema` (31 handles, SDK+ch78 grounded) — NOT 205. The 205-handle repindex map (`Debugging/aoccharacter_repindex_map.json`) is the C++ `AoCCharacter` base class, a DISTINCT class absent from the `APlayerPawn_C` chain, so its props are not the player pawn's. The legacy `PawnSchema` (10 guessed props) is marked SUPERSEDED in-code; `PlayerPawnSchema`/`APlayerPawnSchema` is authoritative. The 72-bit `ObjectRefCodec` was already unit-verified (`PostV3ObjectRefTests` 2/2). |
| Character appearance emission (pawn channel, stably-named sub-object) | 6a | `plans/PLAN - Emit Character Appearance.md` | Active plan; prereq = PC ContentBlockFail fix |
| Full-replay oracle parity: MALFORMED count + channel parity vs 362, `actor_class_path` resolution + named-property decode | Phase 3 | `wire/ReplicationGrammar.md` (full-replay section) | **RESOLVED 2026-08-27** — `actor_class_path` resolved for 48/373 channels (see 2026-08-25 entry). **NPC/PlayerState repindex extraction DONE 2026-08-27:** `NpcSchema.Build()` and `PcSchema.BuildPlayerState` (now delegating to `PlayerStateSchema.Build`) carry base-first handle maps built from `Debugging/aoccharacter_repindex_map.json` (205 leaf props, handles 32–236) and `Debugging/aocplayerstate_repindex_map.json` (210 leaf props, handles 25–234); the base chain is verified against `APlayerPawnSchema`/`Engine_classes.hpp` (NPC: AActor14+APawn3+ACharacter11+ABaseCharacter3 = 31 → leaf starts 32; PS: AActor14+AInfo0+APlayerState10 = 24 → leaf starts 25). **Result:** 30/47 NPC+PS channels now decode named properties (was 0 — pure command-tree); PC ch3 unchanged at 46 named; total named-prop coverage 2→31 channels. Base props decode correctly (e.g. `bHidden=0`); leaf component refs mapped to the fixed-width 128-bit `NetGUID`. **REMAINING GAP (type accuracy):** leaf-prop TYPES are name-derived — the SDK dump available here lacks the `AoCCharacter`/`AoCPlayerState` class headers, so leaf VALUE decode is partial/best-effort and the stream desyncs after the first mis-typed leaf prop. Full semantic leaf decode needs IDA `.rdata` `PropPointers` type recovery (scaffold: `Debugging/ida_recover_pc_repindex.py`). `numGuids > 4096` bound added earlier to `DecodeActorClassPath` kills a fatal infinite loop on mis-framed open bunches. |
| vtable[832] / GlobalGMCommands "SubObj: Null" root cause | 2026-08-03 | `ida/TRACE - ReadSubObject Registration.md` §7 | Untraced |
| Movement replication beyond spawn needs live-client `NetTraffic` iteration | 2026-08-09 | `wire/CS_Gameplay_Wire_Format.md` | Open — C→S **SULV** grammar now decoded + BitDiff-verified (2026-08-17); C→S **ServerMove** emitter added but its wire layout is heuristic-derived and its `BitDiff` oracle is deferred pending a movement capture (still needs a live-client `NetTraffic` iteration for the full movement stream) |
| **M4 live no-fail re-test (GoodMove + SULV ACK):** emit bytes first-principles BitDiff-verified 2026-08-16, but the real `AOCClient.exe` accepting the ack without fail is **unconfirmed** — needs a live run per `docs/RUNBOOK-live-client.md` (gated by `AOC_SEND_ACK_GOODMOVE` / `AOC_SEND_SULV_ACK`). GoodMove `funcId 0x0aa846e9` is UNVALIDATED vs the real server (C++ RE disclaims it). | 2026-08-16 | `wire/Ack_Wire_Format.md` | **BLOCKING GATE** — next live session |
| **Stage 6 v3 client-trace re-capture** (user x64dbg session): produce an identity-bearing trace so the per-bunch join oracles (HdrTotal==DeclaredBDB, block-start seq delta, export-span, SNA-span, CheckSeq) are validated against a REAL trace — the pipeline is currently exercised on the sample fixture only | 2026-09-06 | `RUNBOOK-trace-capture.md`, `Debugging/x64_breakpoints.csv` | Open — procedure is fully prepared (14-BP set generated by `Tools/x64dbg/gen_bp_setup.py` → `scriptcmd 0 Debugging\x64_bp_setup_v3.txt`, module-relative, no rebase); v2 trace baseline (91.4% block-seq exact / 43.9% not observed) stays reproducible via the v2 fallback mode until the new trace lands |

## Resolved (recent)

- **2026-09-06: Stage 6 v3 client-trace capture pipeline — per-bunch identity join.** The v2 capture (2026-09-05, `ClientLogs/x64dbg_TraceExecLogger_v2_20260905.txt`) was 91.4% block-seq exact at population level but carried **no per-bunch identity**: its HDR BP (`0x0991C93`) was dead — mid-instruction (last byte of a `vmovupd` at 0x991C8D) inside unrelated AVX-512 function `sub_98F770`, 0 hits — and it had no SNA/export/channel-actor events, so 43.9% of GT bunches were "not observed". **v3 BP set** (`Debugging/x64_breakpoints.csv`, 14 log-only BPs, every argument register/offset IDA-verified): per-bunch identity at the header-dispatch merge point **`0x4231CAB`** (reached by ALL bunch kinds; Ch = `dword [rbp+0x68]` — machine bytes `44 89 5D 68` at 0x42311E5 are the ground truth, IDA renders the misleading `[rbp+3F0h+var_388]` —, Seq = `[rbp+0x74]`, flags = `byte [rbp+0x78]`, Total/Pos from `r12` = FInBunch/FBitReader @+0xA0/+0xA8), plus ProcessBunch entry, SNA entry/return/post-velocity, per-block loop top, export-section entry/exit (`0x427E810`/`0x427E9EA`), and SetChannelActor. `ClientTraceReader` parses the 8 new event kinds; `GtBunchRecord` gains `ExportBits`/`SnaBits`/`CheckSeq`; `ClientTraceAligner` v3 joins per bunch on **(channel, ordinal)** — both sides count EVERY parsed header (control/close/BDB-0/partial fragments) so the per-channel ordinal streams line up; (Ch,Seq) is a cross-check only (CheckSeq), not the join key, because IDA shows `var_37C` (Sequence) is written on the reliable path only. Per-pair oracles: `HdrTotal == DeclaredBDB`; client block-start seq == GT (delta 0 = exact; constant positive delta = prelude residual, REPORTED via `TailShiftHistogram`, not tuned — the PC +40 all-zero wire field is genuine, not a parser divergence); export-span and SNA-span matches; CheckSeq cross-check. The v2 population oracle is retained (traces with no HDR events fall back to v2 mode, so the 91.4% baseline stays reproducible). Sample run exercises the v3 window path (`Debugging/output/client_trace_diff_sample.txt`); the real v2 trace still reports in v2 mode (0 HDR events, unchanged numbers). **The v3 re-capture itself is a user x64dbg session — `docs/RUNBOOK-trace-capture.md`** (move the v2 trace aside → `dotnet run --project src/Aoc.Server -- SPAWN_REPLAY 1` — SPAWN_REPLAY is a CLI-arg-only gate (bare token check at `NativeConnectSequencer.cs:101`), env var does NOT arm it → launcher → attach x64dbg → `scriptcmd 0 Debugging\x64_bp_setup_v3.txt` (generated from the CSV by `Tools/x64dbg/gen_bp_setup.py`; module-relative addresses, no rebasing) → Run until `[Replay] REPLAY COMPLETE` → `dotnet test --filter ClientTraceDiffTests`). **Suite fixes in the same pass:** `GetCommandLineArg` now falls back to a same-named environment variable (CLI wins) and bool gates accept `1/true`/`0/false` — the documented "env-var gates" convention (this file + `RUNBOOK-live-client.md`) now actually works; latent out-of-bounds fixed when a key is the last arg. `PcRpcProbeTests` no longer sets an env var the probe never read — it passes `maxHandle` through the new optional parameter on `BuildParameterlessRpcBunch`. Timer-driven GameServer tests (`HostServesSpawnBunchesAfterHandshake`, `ReplayLoopTests.OutSeqAdvancesOnlyForDataPackets`) flaked under xunit's default collection parallelism (the multi-GB real-trace parse starved the in-process server's spawn/tick timers) → assembly now serialized via `xunit.runner.json` (`parallelizeTestCollections: false`), and the host test's drain is deadline-based (10 s, early exit at 3 bunches) instead of a 20-datagram budget keepalives could exhaust.

- **2026-08-27 (night): full-replay decode extended to Pawn / PlayerState / NPC channels + value-decode hardened.** `Aoc.GameServer.Replay.FullReplayReader` now routes each actor channel by its **real class CDO path** instead of channel-number guessing. Mechanism: the channel's FIRST hasPath export (captured in `OnExport` into `ChannelState.ExportPaths`) is the class CDO path — verified across the capture (`ClassPathFromExports` keyword-matches it to `PcSchema` / `PcSchema.BuildPlayerState` / `PcSchema.BuildPlayerPawn` / `PawnSchema` / `NpcSchema`). The SNA archetype GUID's ObjectId does **NOT** equal that export's path key, so the old archetype-GUID map (`_pathByObjId`) was removed; routing is now purely export-path-driven in the post-pass (after `reassembler.AbandonAll()`, once every export is seen). Verified transcript (`Debugging/output/replay_full.json`, gated by `AOC_SPAWN_V3_JSON=1`): 373 channels, 48 resolved `actor_class_path` — ch3 `AAoCPlayerController` (46 named+typed props), 46 NPC channels (`Goblin_*`/`Node_Villager_*`/`Skeleton*`/`Guard_*`/`AnimatedArmor_*`), 1 `APlayerState`. **Task 1 value-decode**: `PropertyValueDecoder.ReadTypedPropertyValue` FString path is now desync-safe (reads `SerializeInt(1<<20)` length, guards `len<=0`→`""` and `len>1024`→`(FString too long)`, then `ConsumeRemainder` forces alignment to `propStart+payloadBits`); the 72-bit `ObjectRef` decode (64-bit LSB-first ObjectId + flag byte) likewise ends with `ConsumeRemainder` so a misread length can't desync the stream. `DecodeActorClassPath` now bounds `numGuids` (`> 4096` → return null), killing a previously-fatal infinite loop on mis-framed open bunches. **Caveat — SUPERSEDED 2026-08-27 (later same day):** the NPC/PlayerState `ActorSchema` handle maps are NO LONGER placeholders — `NpcSchema.Build()` and `PcSchema.BuildPlayerState` (delegating to `PlayerStateSchema.Build()`) now carry base-first maps built from `Debugging/aoccharacter_repindex_map.json` (205 leaf props, handles 32–236) and `Debugging/aocplayerstate_repindex_map.json` (210 leaf props, handles 25–234); 30/47 NPC+PS channels decode named properties (see RESOLVED row above). Remaining gap is leaf-prop TYPE accuracy (name-derived; full semantic decode needs IDA `.rdata` `PropPointers` type recovery). Full `Aoc.GameServer.Tests` = 231 passed / 3 pre-existing env failures (missing `ClientLogs\x64dbg_TraceExecLogger.txt`) / 4 skipped — no regressions.

- **2026-08-29: FName dictionary wired into decode + emit pipelines.** `Aoc.Protocol.Wire.FNameResolver` (bidirectional; configurable path: explicit arg → `AOC_FNAME_DICTIONARY` → exe-local `fname_dictionary.json` → walk-up to `docs/reference/fname_dictionary.json`) resolves FName ComparisonIndex ↔ name for both READ and WRITE. `Ch3FNameDecoder` resolves ch3 property-replication command FNames (`StatRepInt32EveryoneProxy`, `StatRepFloatArrayEveryoneProxy`, `CurrentEffects`, `IndexedStates` — corrected from the `TRACE - ch3 Command Dispatch.md` preliminary labels) and RPC FNames via `FNameResolver.ReadFName`. Read-side wired into `ClientSulvReader` (`CsSulvDecoded.Name`), `ClientServerMoveEmitter`/`Reader` (`CsServerMoveDecoded.Name`), `ParsedBunch.ChannelNameResolved`, and `FullReplayReader` actor-class resolution; write-side `ActorBuilder` FName property case routes through `FNameResolver.Write`. 16 FName/Ch3/replay-resolution tests green (`FNameResolverTests`, `ReplayFNameResolutionTests`, `Ch3FNameDecoder` round-trips); dictionary consumption documented in `docs/ida/FName_Pool_Dump.md` (Consumed by).
  - **Tier 1 (channel-name resolution in `ActorBuilder.WriteBunchHeader`):** `EmitContext.ChName` lets the generative pipeline name a channel by human-readable EName (e.g. `"Actor"`) instead of a numeric index. It resolves through new `FNameResolver.TryGetHardcodedIndex(name, out idx)` (reverse of `HardcodedNames` — returns **EName 102**, NOT the pool index 531 that `TryGetIndex` returns) and emits the `ParseStaticName` channel-name wire form (`WriteBit(1)+WriteSip(idx)`); falls back to the existing numeric `ChNameENameIdx`/`ChNameString` path when the name isn't a hardcoded EName. Verified wire-identical to the legacy numeric path and round-trips back to `"Actor"` via `PacketParser.ParseBunchHeader` + `FNameResolver.ResolveEName`.
  - **Tier 2 (RPC-by-name emit):** `PcRpcProbe.BuildRpcBunch(rpcFName, chSequence, channel=3)` emits a named ch3 RPC bunch — the inverse of `Ch3FNameDecoder.ReadRpcFName`. It resolves the name via `FNameResolver.TryGetIndex`, measures the `FNameResolver.Write` (generic `FName::Serialize` form, used by `UActorChannel::ReceivedRPC`/`sub_3F33E80`) bit length, writes the bunch header via `ActorBuilder.WriteBunchHeader` with `ChName="Actor"`, then appends the measured FName bits + byte termination. Round-trip test builds `BuildRpcBunch("ClientMoveResponsePacked", 1)` → `ParseBunchHeader` → `ReadRpcFName` == `"ClientMoveResponsePacked"`. `BuildRpcBunch` is the human-readable entry point for emitting RPCs by name in the generative pipeline.

- **2026-08-25 (night): possession hunt — root-block fix, transport stabilization, dispatch-path
  disproven, FName mapping built.** Seven live runs + IDA + bit-scan + capture decode.
  (1) **Root block:** genuine PC-open root = `[1][1] SIP(15)` + payload `000100000010000`
  (flags at payload offsets 3,10; zero GUID material). Old h12/h13/h15/h14 stream retired;
  emitter fixed; client no longer crashes at spawn. Test: `GeneratePc_RootBlock_IsGenuineFifteenBitShape`.
  (2) **Possession:** NOT pushed S→C as PC.Pawn (bit-scan: zero pawn/PC/PS refs in 29,010
  frames). C→S RequestInit → S→C ClientInitializeCharacter handshake (both parameterless).
  FName indices from full_chain.csv: CIC=0x553AB, RIC=0x1DCD1. .rdata ordinals: CIC=181,
  RIC=941 (AoCPC); SULV=132, ClientRestart=36 (APC). Wire calibration: SULV cells decode
  `[SI(134)][SIP(49)]` ⇒ wire=ordinal+2 within APC.
  (3) **Stock RPC path unused:** probe handle=85 verified sent → ZERO hits at sub_44E4D20 or
  sub_44E4620-name-store ⇒ Intrepid uses a custom dispatcher (unknown; THE blocking unknown).
  (4) **Transport:** honest notify history fixes ~40 s reliable-window disconnects; sessions now
  indefinite. SIO_UDP_CONNRESET ioctl stops ICMP-reset log spam.
  (5) **Probe infrastructure:** PcRpcProbe (sweep/single-shot/pacing/envelope/wrap modes,
  auto-resume cursor, progress file). All raw-mode coverage VOID.
  Artifacts: `Debugging/output/PC/` (live pulls, walk_chain.py, full_chain.csv),
  `Debugging/output/{cmdtable,functable}.bin`, `Debugging/scan_function_links.py`,
  `Debugging/analyze_rpc_hunt.py`, `Debugging/function_link_scan_full.json`.
  Tests: GameServer 215/3(pre-existing)/4; DocTests 9/9. Next gate: find Intrepid's real
  post-open command dispatcher via IDA PreInit→ReceiveBunch trace.

- **2026-08-25: live re-test #6 — ALL THREE ACTOR OPENS SUCCEED on the real client
  (PC + Pawn `PlayerPawn_C` SetChannelActor ch4 + PlayerState ch5), and the client SENT
  GAMEPLAY RPCs back on ch3** (28/241/834-bit bunches). New failure decoded to one field:
  while serializing those RPC references, `GetObjectFromNetGUID` hit
  `Network checksum mismatch … [pawn]InteractInfo, 3806965137(stored), 3257521646(computed)`
  → `NetChecksumMismatch` → disconnect. Our six pawn component chains replayed CAPTURED
  checksum constants; those hash runtime object identity, which differs for our freshly
  instantiated components. Fix: omit the checksum field entirely (flags 0x03 hasPath|noLoad)
  — binding without checksums is proven by the PS archetype/level chains. Keepalive kept
  the session alive well past the old 60 s starvation point. Next gate: live re-test #7 —
  the emulator must now HANDLE the client→server RPCs (possession/ClientRestart territory,
  P4) instead of failing bunches.

- **2026-08-24 (late night): live re-test #5 — NO bunch failures at all; connection survived
  world entry; failure mode changed to a 60 s starvation timeout, root-caused + fixed.**
  PC and PS opens stable; pawn open processed but `Unresolved Archetype …
  9327572450991073355` — decoding OUR OWN sent bunch (spawn dump) showed its export section
  carried ONLY the six component chains: `BuildPawnExportEntries` was capture-derived
  (genuine resolves archetype via cache assigns) and never bound the SNA identities. Fixed:
  arch+level chains prepended (PC-shaped; identities = PawnArchetypeObj/PcLevelObj, path
  CONFIRMED genuine from the unpacked exports
  the unpacked export at D:DEVAOCxtractedxportsAOCContentThirdPersonCPPBlueprintsPlayerPawn.json, which also
  verifies all six sub-object names). ALSO fixed en route: the pawn generator's hand-rolled
  transform wrote 296 bits that do NOT match the client grammar (84) — pawn SNA now goes
  through `ActorBuilder.WriteSerializeNewActor` (the live-proven path). Pawn legacy block
  stream (residual+S0+9 blocks) retired as pre-recalibration. **Starvation fix:** the server
  sent nothing after the spawn burst, so the client's packets went unacked and
  `UNetConnection::Tick` killed the session at its 60 s threshold ("waiting for async
  loading" → back to character select). Continuous post-spawn keepalive loop added (1 s).
  Tests reconciled. Next gate: live re-test #6.

- **2026-08-24 (late night): live re-test #4 — the fresh-channel sequence rule CONFIRMED
  (pawn/PS opens processed for the first time); PS open SUCCEEDED end-to-end; two new
  defects decoded and fixed.** (1) Pawn (ch4): `Unresolved Archetype GUID … 7880045279628352919`
  → Actor NULL/NOT_IN_CACHE — the pawn SNA wrote the unexported "well-known" class constants
  (`PawnClassArchetypeObj`/`PawnClassLevelObj`) while the bunch's export section binds
  different identities. RULE: an actor-open's SNA archetype/level MUST be GUIDs its own
  export section registers. Fixed: SNA now writes `PawnArchetypeObj` + `PcLevelObj`
  (both bound by `BuildPawnExportEntries`). (2) PlayerState (ch5) open SUCCEEDED
  (SetChannelActor + replicator), then its stub stably-named block ("DefaultSceneRoot",
  hypothesized class) failed client resolution → "Stably named sub-object not found" →
  engine `RequestExit` = the hard crash. Fix: PS emitter is now P3-minimal
  exports(arch+level)+SNA ONLY — stub sub-object chains/blocks removed (the genuine PS
  topology remains unverified; root props are P4). Tests reconciled
  (`PawnSpawnEmitterTests` archetype/level expectations, PS test rewritten to the
  SNA-only contract). Next gate: live re-test #5 — expect all three opens to process;
  remaining unknowns are the pawn's capture-derived stably-named blocks against the real
  PlayerPawn BP and post-spawn state.

- **2026-08-24 (late night): live re-test #3 — the PC open SUCCEEDS END-TO-END on the real
  client** (class chains bind via the level-chain shape; `Instantiating sub-object.
  Class: ActionResponseComponent/LevelingComponent/CombatProfileComponent` + instance-GUID
  registrations in AOC.log frame 541), and the failure moved PAST the PC bunch entirely.
  Two new defects decoded and fixed: (1) **fresh-channel sequence rule** — IDA
  `sub_3F34BA0` (`UChannel::ReceivedNextBunch`): a reliable bunch is processed only when
  `ChSequence == *(conn+5232)[chIdx] + 1`; every fresh channel initializes to the same
  connection base, so ALL three opens must carry the identical first sequence
  (`InReliableBase+1`, e.g. 253) — our pawn(+1)/PS(+2) offsets queued them forever
  ("unreceived dependency: 254 / 253"). Pawn/PS now use `profile.PcChSequence` directly.
  (2) **Possession bunch retired from default emission** — its raw ClientRestart RPC bytes
  arrive on the PC channel AFTER the open, i.e. in DELTA mode where ProcessBunch parses
  them as V3 content blocks → garbage sub-object GUIDs → ContentBlockFail. Genuine
  delivers possession inside the RepLayout RPC stream (P4); gated behind
  `AOC_SEND_POSSESSION=1`. Emission set is now PC/Pawn/PlayerState (3 bunches).
  Tests reconciled. Next gate: live re-test #4 (expect pawn+PS opens to process).

- **2026-08-24 (night): live re-test #1 — the 40-bit tail fix CONFIRMED on the real client;
  failure advanced from "SNA desync" to "component class resolution", then fixed.** The client
  now consumes our PC open cleanly through the SNA: archetype + level GUIDs resolve from the
  inline exports, `RegisterNetGUID_Client` spawns `AoCPlayerControllerBP_C_…`, `SetChannelActor`
  fires (AOC.log frame 581 — previously impossible). The new failure decoded exactly:
  `ReadContentBlockHeader: Unable to read sub-object class` with SubObj/ClassObj = our minted
  component GUIDs. IDA (`sub_42740F0` InternalLoadObject export mode) explains both halves:
  (a) UNPATHED export entries can never yield an object (cache lookup only) — the standalone
  unpathed INSTANCE exports are retired (the genuine carries none; the client constructs each
  component FROM ITS CLASS and binds the SubObj GUID itself); (b) PATHED entries pass flags
  bit1 (bNoLoad) into the resolver (`sub_427EF30`) — with NoLoad=true the class paths were
  registered but never loaded. Fix: component CLASS exports are now pathed + **NoLoad=false**
  with a bare `/Script/GameSystemsPlugin` module-GUID stub outer (genuine GMCommands-chain
  shape). **Budget discovery:** BunchDataBits is `SerializeInt(8192)` (13-bit cap) — the first
  cut of the class chains pushed the payload to 8489 bits, which silently wrapped to 297 and
  the bunch header underflowed; stub outers brought it back to 7017 bits and `BuildBunch` now
  throws past 8191 instead of shipping corrupt wire. Also: the NMT-18 `NetGuidAssign` control
  bunches are an unvalidated construct (client registered ZERO of the 11 assignments; flagged
  their packet corrupted at seq 6762) and are DISABLED by default (`AOC_SEND_NETGUID_ASSIGN=1`
  re-enables). Tests 203/3/4 (3 fails = deleted trace file, env loss). Owner:
  `wire/Game_Packet_Wire_Format.md` §Spawn Debugging + `evidence/2026-08-23_postSNA_trace.md`.
  Next gate: live re-test #2.

- **2026-08-24 (evening): PC ContentBlockFail root cause PROVEN from the genuine capture — the
  missing 40-bit post-transform tail.** The ChSeq=954 PC open in `replay_data.bin` carries a
  40-bit ALL-ZERO field between the SNA transform end (bit 468, SNA-relative) and its first
  content block (bit 508); the live client consumes exactly those 40 bits (x64dbg: post-velocity
  trap @6445 → block-loop call site @6485 on our emitted bunch). A full-replay sweep (~150 opens)
  shows the tail is PC-channel-specific — every pawn/PlayerState/NPC open has tail = 0. The
  genuine decode also forced two structural corrections: **the genuine stream has NO terminal
  marker** (the client's block loop exits on reader exhaustion; our `[0][1]`+SIP(0) terminator is
  retired) and **genuine opens are root-first** ([1][1] ActorRootRepLayout carrying a real
  RepLayout payload — PC: 519 bits — followed by sub-object blocks; our component-only topology
  is an accepted P3 divergence, root-first restructure = P4 follow-up). Fix shipped:
  `PcV3BlockGenerator.PostTransformTailBits = 40` written after the transform; tests reconciled.
  The same-day-earlier "remaining desync is runtime state / dual-cursor" conclusion below is
  **superseded** by this proof (the dual-cursor offset IS the bunch header; the +40 was this tail).
  Owner: `wire/ReplicationGrammar.md` §3 + `evidence/2026-08-23_postSNA_trace.md`.
  Next gate: live-client re-test (P3 no-fail), then the client-exact decoder oracle.

- **2026-08-24: post-SNA reader trace — the actor-open grammar facts F1/F2/F3 are
  settled by IDA; the live `ObjectReplicatorReceivedBunchFail` mechanism is now
  understood.** Owner: `wire/ReplicationGrammar.md` §2–§3 +
  `evidence/2026-08-23_postSNA_trace.md`. (F1) `ProcessBunch` (`sub_3F2A2A0`)
  consumes ALL post-SNA bits via its content-block loop — there is no separate
  ReceiveProperties pass; the "ReceiveProperties: Invalid property terminator
  handle" log site is inside `ActorRootPreInit` (`sub_44E4A40`), the channel-actor
  inline handler. (F2) Content-block sub-object refs are **raw 128-bit
  FIntrepidNetworkGUIDs** (`sub_42740F0` opens with an unconditional 4×u32 read;
  export-mode flags byte is scoped strictly inside `ReceiveNetGUIDBunch`;
  SNA resolves through the same vtable+832 live). The 2026-08-19 small-SIP
  `(idx<<1)|1` conclusion below is **superseded**. (F3) The channel-actor tail is
  `[magicBit][SIP cmdCount][tree]` and succeeds only when cmdCount==0; the logged
  `Handle=54384` IS a garbage cmdCount read from out-of-bounds memory (bit-scans:
  not present in any emitted byte under any encoding). The current emitted PC bunch
  parses CLEAN end-to-end under the traced grammar. ~~Next gate: x64dbg logging-breakpoint
  session (P1.2)…~~ — **superseded same day (evening entry above): the desync was the missing
  40-bit PC post-transform tail, proven from the genuine capture and fixed in
  `PcV3BlockGenerator`.**

- **2026-08-17:** **Prereq B (character-selection linkage) RESOLVED.** The char-selection token now
  resolves the correct character end-to-end. The write side already persisted the `GuidToHex`-swapped
  token (`CharacterStore.AddSelection` → `NormalizeToken`); the read side `GetSelectionByToken` was
  comparing the raw `PlayReply.game_connection_token` literally and missing, so the live handshake
  path (swapped `session.Token`) could silently fall back to `GetLatestSelection`. Fix:
  `GetSelectionByToken` now matches the token OR its swapped form. `XClientStoreTests
  .Play_Writes_Selection_And_Character_To_Store` is GREEN (Services 35/35); `SpawnNameResolutionTests`
  (token-hit over latest + fallback warning) stay green. The silent-fallback warning and the
  token / byToken / charId / name log line were already present in `NativeConnectSequencer
  .ResolveCharacterName`. `Selection.ClientKey`/`CharId` remain empty at `AddSelection` time (the UDP
  CharId is only known later in the handshake — captured where available, per plan item #4).
- **2026-08-17:** **C→S gameplay grammar — `ServerUpdateLevelVisibility` (SULV) decoded + first-principles BitDiff oracle GREEN.**
  The client→server `SULV` RPC (reliable, channel 3) is fully reverse-engineered from 11 captured
  datagrams (6×964B + 5×130B) and re-encoded byte-faithful: 152-bit game-data transport + 45-bit
  C→S bunch header (no `IsPaused`; check seq `SerializeInt(1024)` = 10 bits; `EName[102]` = Actor;
  BDB `SerializeInt(8192)` = 13 bits) + N×834-bit visibility cells (49-bit header with a single
  varying flag bit @46, 32-bit len=89, 88-char `_Generated_` sub-level path + NUL, 41-bit zero
  footer) + the 9-bit `0x3` sentinel/termination. **No explicit cell count** — `N = BDB / 834`.
  `BitDiff.Compare(fixture, emit, …, startBit:0)` → `Passed=true`, `FirstDiffBit=−1`,
  `TotalDiffBits=0` over the **full** datagram on all 11 fixtures (`CsGameplayBitDiffTests`; the
  fixtures are the real captured bytes — not emitter output, so this is not a tautology).
  `ClientSulvReader` round-trips the same fixtures. **`ServerMove` C→S emitter**
  (`ClientServerMoveEmitter`/`ClientServerMoveReader`) added: unreliable non-control bunch,
  BDB=230, 36-bit timestamp at payload bits `[56,92)` — only the timestamp is ground-truthed
  (via the pre-existing `BunchScanner.DetectServerMove` heuristic); the other 194 payload bits,
  the exact channel, and the name-field presence are assumptions. **No movement capture exists,
  so the ServerMove `BitDiff` oracle is deferred** — its tests are self-consistency only. The
  `BunchScanner` detection heuristics are the pre-existing ground truth this doc documents (not
  superseded). Canonical wire doc: `wire/CS_Gameplay_Wire_Format.md` (new). The server→client
  replies are `wire/Ack_Wire_Format.md`.
- **2026-08-16:** **BunchFramingWalker off-by-one framing fix — closeout (overturns the gate=1
  RepLayout-export misdiagnosis).** Root cause: `BunchFramingWalker.FramePacket` framed each
  server→client replay packet from the capture tool's `BunchStartBit`, which is **off by one
  bit on a subset of packets**. From a one-bit-off start the walk frames a **phantom**
  unreliable partial-initial+FINAL bunch (~4900 bits) that swallows the real reliable partial,
  so the export gate read at that misaligned position reported a spurious **gate=1** where the
  real bit is 0 (IDA-grounded truth: gate=0 in all real captured export sections). That
  phantom gate=1 is what the 2026-08-16 archetype survey read as "every NPC cluster opens with
  gate=1 RepLayout export" — it was never a wire flavor. Fix: `FramePacket` now tries shift
  candidates {0, −1, +1, −2, +2} around `BunchStartBit` and keeps the parse whose last-bunch
  content-end lands within 8 bits of `start + BunchBits` (window exhaustion), falling back to
  the legacy shift-0 parse. Evidence: `FramingPhantomTests` (3/3 green); re-measured A/B over
  the full replay — **channels 208 → 373** (opened 113 → 193) and FullReplay malformed
  **28,614 → 37,942** (+9,328). Both deltas are the same root cause: the buggy walker's phantom
  frames had swallowed the real reliable bunches, so the fixed walker now feeds the
  (incomplete, analysis-only) reader far more real content — malformed counts reader
  completeness, not framing correctness. The re-measured NPC survey clusters by clean archetype
  (e.g. `0x6D5B8B6E7A3DDD97`×53 pawn, `0xC3E8EE6168429C0D`×18 PlayerState) — no misparse-
  signature clusters. **M5 "spawn ONE NPC" is therefore blocked by the missing non-player
  fixture/emission, not by export grammar** (T3/T5 gate=1 reader/emitter stay deferred — no
  gate=1 section exists in this capture). Owner docs: `wire/NetGUID_Exports_Wire_Format.md`
  (gate=1 section flipped to OVERTURNED + Overturned-claims item 5) and
  `ida/IDA_Functions_And_Offsets.md` §10 (dispatcher `sub_427E810` + gate=1 branch
  `sub_427E120`, capture-absent).

- **2026-08-16:** **M5 Prereq A — PC ContentBlockFail resolved (gate green).** Root cause:
  the V3 content-block walk did not stop at the channel-actor `[0][1]` root block, so it
  re-walked the 492-bit post-V3 RepLayout as a phantom block → overflow (the 7 prior
  `GameServer` PC-spawn/V3 walk failures). Fix (Option A — root-cause, per DoA constraints):
  `V3PostV3Validator.Validate` now `break`s the block loop when `ContentBlockReader.ReadBlock`
  returns an `ActorRoot*` block; `ReadBlock` termination was left untouched (Option B forbidden —
  it would feed the MALFORMED metric). Full-bunch `BitDiff` over the **entire** 4864-bit
  payload → `Passed=true`, `FirstDiffBit=−1`, `TotalDiffBits=0`, 608 B = 608 B
  (`PcSpawnFullBunchTests.FullBunch_RemappedVsEmit_Passes`). Live-client re-test deferred to
  M6 (per Prereq A DoA). Diagnostic note: `AppendCaptureV3Region` VERBATIM mode clips the SNA to
  bit 4126 before appending the capture tail (emit[4126..4850] == cap[4140..4864]), so verbatim
  replay does not reproduce the capture's pre-V3 SNA — flagged for the M6 live-client slice.
  Full-sln run: GameServer 224/224 (was 200/207).

- **2026-08-16:** **pawn FULL-BUNCH parity + Variant646 family + archetype survey.**
  (a) `PartialReassembler` gained `preserveExports`; full-bunch fixtures re-extracted
  (`captured_pawn_fullbunch_ch*.bin`); the real export section decoded (2793 b, six
  component entries, pawn as recursive outer — owner `wire/NetGUID_Exports_Wire_Format.md`
  pawn table) and replaced the synthetic entries (`SpawnEmitters.BuildPawnExportEntries`);
  **full-bunch BitDiff `Passed=true` (7743 b end-to-end) on ch78/94/111**
  (`PawnSpawnFullBunchTests`). (b) Variant646 spawn family (ch90/100/101/104/108/110,
  session rnd=0x6EE87EE4 = the PC session): same 10-GUID topology, residual 136 b,
  B3 +18 b per-player region, B6 post +207 b; `PawnSpawnTemplate.Family.Variant646`;
  gates green in BOTH frames on ch90/ch100 (`PawnVariant646Tests` 5/5) — the template
  generalizes across sessions. (c) Archetype survey of all actor-open channels
  (`NpcArchetypeSurveyTests`): pawns×12, PlayerState×8 (clean read; topology in-flight).
  The same-day claim that "every NPC cluster opens with gate=1 RepLayout export sections"
  is **superseded (2026-08-16)** — it was a `BunchFramingWalker` off-by-one framing
  artifact, not a wire flavor (see the Resolved entry below and
  `wire/NetGUID_Exports_Wire_Format.md` "Overturned claims" item 5); M5 "spawn ONE NPC"
  is not blocked by export grammar.
- **2026-08-16:** **M4 ACK emit-side first-principles BitDiff oracle GREEN.** `AckBitDiffTests`
  (`src/Aoc.GameServer.Tests/`): `GoodMove_AckBitDiff_Passed` + `Sulv_AckBitDiff_Passed` both
  `Passed=true`, `FirstDiffBit=-1`, `TotalDiffBits=0`, equal length, over the **full** packet.
  Capture-side is `AckReferenceAssembler` (independent re-derivation of the C++ RE in
  `AOC-ROTP/src/net/game_server.h`); emit-side is the real builders. The SULV builder was
  fixed during this work: `BunchDataBits` `115+8N` → `114+8N` and a double-sentinel (manual
  in-bunch sentinel + `Finish()` sentinel) → single `Finish()` sentinel, matching the C++ RE.
  Canonical wire doc: `wire/Ack_Wire_Format.md`. **Live-client no-fail gate remains deferred**
  (below) — M4 stays PARTIAL. GoodMove `funcId 0x0aa846e9` is UNVALIDATED vs the real server
  (C++ RE disclaims it); the live re-test is its only confirmation.
- **2026-08-15 (p.m.):** **pawn spawn BitDiff gate GREEN** — `PawnSpawnBitDiffTests`:
  `BitDiff.Passed=true`, `FirstDiffBit=-1`, `TotalDiffBits=0`, 619 B = 619 B, on ch78 AND
  siblings ch94/ch111 (three different players from one parameterized template). T1: real
  pawn ActorOpen topology decoded (`PawnSpawnTopologyTests`; 9 sub-object GUIDs at
  pawn+{0,2,2,6,8,10,12,14,16}, B5/B7/B9 stably-tails close the stream at exactly 4950 b).
  T2: `PawnGuidRemap` value-based capture→emulator GUID substitution (independent of the
  emitter). Emitter rebuilt on `PawnSpawnTemplate` (+ `includeExports:false` export-stripped
  frame). **Supersedes** the same-day a.m. "post-V3 stream / 72-bit ref" reading — it was a
  misparse (see ReplicationGrammar Superseded); `PostV3ObjectRefTests` remains a round-trip
  test only. Semantic decode of the B1–B9 tail field streams remains open (template
  constants are byte-faithful, meanings pending).
- **2026-08-15:** pawn post-V3 object-ref emission built + unit-verified. 72-bit `ObjectRefCodec`
  NEW-ref encoder (byte-exact vs captured ch78 `PlayerState` ref `0x26968802A14F38FD` →
  `FD 38 4F A1 02 88 96 26 01`); `PostV3PropertyStream` generator (handle `SerializeIntFull` +
  `WriteSip` + value + terminator) wired into `PawnV3BlockGenerator.Build`; `PlayerPawnSchema`
  (31 handles, 10/13/15/16 = `ObjectRef`) derived from `APlayerPawnSchema`. `PostV3ObjectRefTests`
  2/2 pass. **Closes M2 (post-V3 RepLayout, Pawn) this phase** — oracle redefined from "BitDiff −1 on a
  delta bunch" to the captured-byte oracle (encoder byte-exact vs ch78 `PlayerState` ref + post-V3
  framing round-trip, `PostV3ObjectRefTests` 2/2). The full delta-bunch BitDiff + `sub_3F2F820` IDA
  boundary trace is tracked separately as a gated end-to-end validation (see open items).
- **2026-08-15 (M3):** chat envelope **writer** built + BitDiff-verified vs all 9 `chat_p*.bin`
  fixtures. `ChatWireFormatWriter.WriteChatEnvelope` is the exact inverse of
  `ChatWireFormatReader.Decode` (emits `[0][1]` + SIPs + 3/11-bit `GapBits` verbatim + NUL-inclusive
  FStrings + 26-bit `0x32` tail). Oracle `BitDiff.Compare(captureRegion, emit)` → `Passed=true`,
  `FirstDiffBit=-1`, `TotalDiffBits=0` for all 9 (`ChatWireFormatWriterTests`, 19 assertions). Closes
  M3 on **byte-fidelity only**; novel-message emission + live-client render gate stay deferred (the
  header fields `field0`/`field1`/`field2` + gap + tail remain unmapped — see open items).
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

- **2026-08-18 a.m.:** **PC spawn emitter rewritten — fully synthetic, no captured data (Option 2).** `PcV3BlockGenerator.Build` no longer clones the pawn emitter (its `V3StartBit=4126` pawn start) nor replays the 608 B `captured_pc_spawn_reassembled.bin` fixture / 492-bit baked `PcPostV3` substream. It now emits: (a) a clean `SerializeNewActor` (3 GUIDs + MAIN location + rot/scale/vel has-bits = 0) with **no pawn-only SNA residual**; (b) one `[1][1]` actor-root V3 block carrying the two scalar root props whose exact wire encoding is known — `NetDormancy(13)=114` (UInt8) and `bAlwaysRelevant(12)=True` (Bool) — using the **OPEN no-SIP grammar** (`WriteSerializeInt(37)` + `ActorBuilder.EmitProperty`, terminating on block exhaustion); (c) a `[0][1]` zero-payload block as the content-block-walk terminator. `SpawnLocation(17)` (client serializes it as 93 wire bits, not the naïve 96-bit `EmitProperty` form) and all NetGUID/struct root props are intentionally omitted — UE5 reads properties until block payload exhaustion, so a partial root stream is valid. **Ground truth:** the genuine PC ActorOpen in `replay_data.bin` (pkt#22) is 444 B / 8 V3 blocks / content @1230 (clean SNA, no residual); the 608 B / 4126 fixture was a hand-stitched reassembly never present in the raw capture, and its `PcPostV3` used the *update* `[SIP(payloadBits)]` grammar — wrong for an actor-OPEN. The retired `PcSpawnFullBunchTests` 608 B BitDiff gate was **circular** (fixture == emitter output) and is deleted; the `AOC_SPAWN_V3_VERBATIM` / `AOC_SPAWN_REPLAY` / `verbatimCapturePath` paths are removed. New oracle: `PcV3BlockGeneratorTests.GeneratePc_*` (block-structure assertion + a no-SIP round-trip that decodes `NetDormancy=114` and `bAlwaysRelevant=True`). Owning doc: `wire/ReplicationGrammar.md` §3.1. **Live no-fail gate (`ObjectReplicatorReceivedBunchFail`) deferred to M6** (`docs/RUNBOOK-live-client.md`) — the running emitter now carries zero captured bytes.

- **2026-08-18 p.m. — PAWN SPAWN EMITTER REWRITTEN FULLY SYNTHETIC (P2 COMPLETE, Option 2).** `PawnV3BlockGenerator.Build` no longer embeds `PawnSpawnTemplate` captured-constant blobs. It preserves the genuine 9-block V3 topology + per-block bit lengths (from `PawnSpawnTopologyTests`, 4950 b / 619 B standard path) and emits: SNA actor GUID minted per-player + well-known class constants `PawnClassArchetypeObj` (0x6D5B8B6E7A3DDD97) / `PawnClassLevelObj` (0xE42F6AFE6AC5E219) [cf. `PcArchetypeObj`/`PcLevelObj`, both ServerId/Randomizer=0]; spawn location from `SpawnProfile` (MAIN ÷10, 24-bit); nine sub-object GUIDs via the genuine stride pawn+{2,0,2,6,8,10,12,14,16} mapped onto the emulator NetGUID block, each `FIntrepidNetworkGUID{ObjectId,ServerId,RndFor}`. **Every captured value region is ZEROED** at identical bit length (127 b SNA residual, 64 b S0 hash, B1–B9 component tails/payloads) so the client's block walk stays aligned (empty/default property streams, like the PC emitter). **Capture-comparison gates retired:** `PawnSpawnBitDiffTests` / `PawnSpawnFullBunchTests` / `PawnVariant646Tests` + `PawnGuidRemap` deleted (they required byte-faithful capture, incompatible with the no-captured-bytes rule); replaced by `PawnSpawnEmitterTests` (first-principles structural fidelity at genuine offsets, location round-trip, explicit zero-value-region assertions). GameServer.Tests 236/236 pass. **Handle-map correction:** the player-pawn post-V3 handle map is `APlayerPawnSchema` (31 handles, SDK+ch78 grounded) — NOT 205. The 205-handle repindex map (`Debugging/aoccharacter_repindex_map.json`) is the C++ `AoCCharacter` base class, a DISTINCT class absent from the `APlayerPawn_C` chain (AActor→APawn→ACharacter→ABaseCharacter→APlayerCharacter→APlayerPawn_C), so its 205 props are not the player pawn's. Legacy `PawnSchema` (10 guessed props) marked SUPERSEDED in-code; `PlayerPawnSchema`/`APlayerPawnSchema` is authoritative; the 72-bit `ObjectRefCodec` was already unit-verified (`PostV3ObjectRefTests` 2/2). **Live no-fail gate deferred to M6** (`docs/RUNBOOK-live-client.md`).

- **2026-08-18 p.m. — GENUINE PC ACTOR-OPEN STRUCTURE RE-DERIVED (overturns the "2-block partial stream is valid" assumption above):** re-running the client-truth decode over the raw capture (`PcGenuineCaptureRepLayoutTests` → `genuine_pc_ground_truth.txt`) shows the real PC spawn is **8 V3 blocks + 6 export entries**, NOT 2 blocks. Exact topology (from `replay_data.bin` pkt#22, 3552 bits):
  - **Exports (6):** `obj=7007512969639917670 f=0x0A`, `obj=8148170414286792914 f=0x0A`, `obj=0 f=0x00` (terminator), `obj=15763318180128227436 f=0xCA`, `obj=6818626336930588388 f=0xE8`, `obj=14040148339446669030 f=0xDE`. **None set `hasPath` (bit0=0)** — the client resolves component/sub-object CLASSES from the *global* package map (assigned earlier in the level-load / prior NetGUIDAssign bunches), NOT from these export paths.
  - **Blk0 `[1][1]`** @1230: `CaravanLaunchNode(h20, NetGUID) = 31b`.
  - **Blk1 `[0][1]`** @1276: 44b command-tree (RPC / script struct).
  - **Blk2 `[0][0]`** @1330: sub-obj `subGuid=9475573615987523584` `cls=16140901064495857664` — 5b payload.
  - **Blk3 `[0][0]`** @1612: sub-obj `subGuid=246290604621824` `cls=114841790497947648` — 24b payload.
  - **Blk4 `[1][0]`** @1905: **stably-named** sub-obj `subGuid=7021800548587238252` — 88b payload.
  - **Blk5 `[1][1]`** @2132: `NetDormancy(h13)=114`, `bAlwaysRelevant(h12)=True`, `SpawnLocation(h17)=FVector 93b`.
  - **Blk6 `[0][0]`** @2259: **stably-named** sub-obj `subGuid=11284144349597664448` — 0b.
  - **Blk7 `[0][1]`** @2414: 0b terminator.
  - **Handle map VERIFIED:** `PcSchema` (h12=bAlwaysRelevant, h13=NetDormancy, h17=SpawnLocation, h20=CaravanLaunchNode) matches the genuine wire handles exactly → the schema handle ordering is correct; the open `[1][1]` no-SIP grammar is confirmed.
  - **Root cause of the live `ContentBlockHeaderNoSubObjectClass → ContentBlockFail` is now narrowed:** the genuine actor-open carries **4 component/sub-object blocks (Blk2/3/4/6)** whose `cls=` GUIDs must be resolvable in the client's package map. Our 2-block emitter produces none, and our single `[1][1]` block omits `SpawnLocation(17)` + `CaravanLaunchNode(20)`, so the client's `ReceiveProperties` overruns the payload and misreads the tail as a phantom `[0][0]` sub-object → class-resolution failure → disconnect. The "partial root stream is valid" claim is **WRONG for an actor-OPEN**: the real server emits the full block set.
  - **Pure-first-principles P0 plan (gates):** (1) emit the genuine 8-block topology with **synthesized** GUIDs (mint fresh actor/archetype/level/sub-obj/component-class GUIDs; do NOT copy capture GUIDs — per Option 2); (2) pre-populate the **global package map** with the 4 component sub-object class GUIDs → their blueprint/asset paths (from the SDK/AssetRegistry) so the client resolves `cls=` refs; (3) derive the 4 component sub-object identities + their RepLayouts (handle maps) from `Dumper-7 SDK header` / `Z_Construct_UClass_AAoCPlayerController` `PropPointers` — this is the IDA/SDK work the user authorized; (4) emit root `[1][1]` props via verified handle grammar: `CaravanLaunchNode(20)=null-NetGUID`, `NetDormancy(13)=114`, `bAlwaysRelevant(12)=True`, `SpawnLocation(17)=FVector(spawn point)`. The 6-export section must carry the synthesized component-class GUIDs with `no-path` flags matching the genuine `0x0A/0xCA/0xE8/0xDE` shape. **Oracle:** P3 = live client no-fail on all spawn bunches; P4 = client enters world + renders pawn.

- **2026-08-18 (late) — PlayerState spawn emitter rewritten fully synthetic (Option 2, no captured bytes).** `PlayerStateV3BlockGenerator.Build` now emits the genuine PS ActorOpen topology derived from the raw capture (`replay_data.bin` pkt#22 PC-adjacent channel): Blk0 `[0][0]` stably-named (DefaultSceneRoot) · Blk2 `[0][0]` dynamic sub-object (class export #0) · Blk3 `[1][1]` EMPTY rep-layout root (must NOT terminate the walk) · Blk4 `[1][0]` dynamic sub-object WITH rep layout (class export #1) · Blk6 `[0][0]` dynamic sub-object (class export #2) · `[0][1]` 0-payload terminator. The two genuine `[0][1]` command-tree blocks (Blk1 127b, Blk5 82b) and the Blk7 tail artifact are omitted (Blk7 was a 35-bit desync artifact — a real `[0][0]` sub-object needs ≥261 bits). GUIDs are **minted** (never captured); the SNA is exactly 388 bits (3×128 GUIDs + 4 has-bits loc/rot/scale/vel all 0), with NO location and NO `WriteSpawnTailResidual` (the 127-bit captured residual is a PC-only artifact and is correctly absent for PS). The 3 dynamic sub-object **class** identities are hypothesized to mirror the PC's component classes (`/Script/GameSystemsPlugin.{ActionResponseComponent,LevelingComponent,IntrepidSocialComponent}`) — `AAoCPlayerState` (SDK) has ZERO component members, so the real class names are unknown and documented as a hypothesis to resolve via IDA (`PlayerState::ReplicateSubobjects`) or the live client. **Wired into the spawn path:** `PlayerPawnSplicer.Assemble` → `SpawnEmitters.BuildPlayerStateSpawn` (channel `PcChannel+2`). Oracle: `PlayerStateV3BlockGeneratorTests.Build_EmitsGenuinePsTopology_NoOverflow` — round-trips the synthetic payload through `FindV3Boundary` + `WalkV3`, asserts 5 content blocks + correct `[bHasRep][bIsActor]` types + no overflow. The emitter carries **zero captured bytes**. Known limitation (same as PC/PS): the per-sub-object class identity is modeled, not yet verified — the live P3/P4 run is the oracle.

- **2026-08-19 — PC/PS sub-object wire desync FIXED (client `ContentBlockFail` root cause, first-principles).** The sub-object references inside the V3 content blocks must be written as **SMALL SIP package-map export indices**, NOT full-128-bit `FIntrepidNetworkGUID`s. The export section (`PackageMapExporter.WriteExportSection`) assigns indices 0..N-1 in array order, and the genuine AOC wire has the client read `ReadSip()` first, expanding to a full 128-bit `FIntrepidNetworkGUID` only when the value exceeds 65535. The previous writer emitted full-128 GUIDs inline; the client then interpreted the trailing bits as `bHasPayload=1` + a bogus ~121-bit payload, desyncing `ReadContentBlockPayload` → `ContentBlockFail` (the live failure the 2026-08-18 a.m. analysis in the P0 entry narrowed to "client overruns payload and misreads the tail as a phantom sub-object"). Both generators were fixed to the same rule: `PcV3BlockGenerator.WriteSubObjectDynamic` (Blk2–Blk5, export indices 3–6) and `PlayerStateV3BlockGenerator.WriteSubObjectDynamic`/`WriteSubObjectStably` (Blk0 stably=export 2, Blk2 export 3, Blk4 export 4, Blk6 export 5) now emit `WriteBit(bHasRepLayout) + WriteBit(0 bIsActor) + WriteSip(exportIndex) + stable/dynamic/hasPayload` — no inline GUID. The inline export sections (`BuildPcExportEntries` / `BuildPlayerStateExportEntries`) carry the component instance GUIDs + paths + PS/PC outer so the client resolves each `cls=`/`sub=` ref from the same index. **No captured bytes** — indices and GUIDs are minted. Regression oracle: `PcV3BlockGenerator_BuiltSpawnsParseWithoutOverflow` (builds the synthetic PC spawn → skips header+SNA (no residual) → consensus V3 walk → asserts `!overflow`, `foundEndMarker`, `blockIndex >= 6`). The PC/PS test `WalkV3` decoders were updated to the SIP sub-ref rule (stable==1 reads NO payload field; full-128 only if value >65535). All substantive legs green (GameServer 237 passed / 5 skipped, 0 attributable failures).

  > **SUPERSEDED (2026-08-19 evening) by the entry below.** The "SMALL SIP export index" rule alone is *necessary but not sufficient*: the genuine sub-object refs are **global** package-map indices (they reach 4873 in the genuine capture), assigned at level load — NOT indices into this bunch's handful of exports. Our refs at 2–5 therefore pointed at the wrong objects in the client's global cache → `SubObj: Null` → `ContentBlockFail`. The corrected fix references each component by its **full 128-bit GUID value** (resolved from the global cache we populate via `NetGuidAssign`) and sets the component export `hasPath=0`.

- **2026-08-19 (p.m.) — GlobalGMCommands export UNHOOKED from the default PC spawn (gated on GM flag).** Root cause of the 2026-08-19 client disconnect (`InternalLoadObject: Unable to resolve object from path. Path: GlobalGMCommands, Outer: NULL` → `Bunch.IsError()` → `ReadContentBlockHeader` fails → `ContentBlockFail`): the PC export section shipped a `GlobalGMCommands` entry (ObjectId `485698175673737329`, bare path, outer = GmCommandOuter module GUID `158953490572197689`) with `noLoad: false`, so the client eagerly tried to instantiate it, failed (the module NetGUID is never assigned — we only `NetGuidAssign` the 3 actor GUIDs), and poisoned the bunch before any content block parsed. **Fix:** the GMCommands export is *kept* in `SpawnEmitters.BuildPcExportEntries` but is now **omitted by default** and only appended when `includeGmCommands: true`. The flag threads `ClientSession.IsGm` → `SpawnProfile.IsGm` (set in `NativeConnectSequencer.OnHandshakeComplete`) → `PlayerPawnSplicer.Assemble` → `PcV3BlockGenerator.Build(includeGmCommands)`. (The PC component V3 refs are now resolved by **GUID value**, so no per-bunch export index tracks the GM gating.) No captured bytes. Oracle: `PcSpawn_ExportsGlobalGmCommandsClassGuid` now asserts 2 entries (no GM) by default and 3 (with GM) only when requested. **Known limitation (GM path, NOT fixed here):** a GM-flagged account still cannot resolve the GMCommands export on the client, because the `GmCommandOuter` module NetGUID + `GlobalGMCommands` path are never `NetGuidAssign`-ed (only the 3 actor GUIDs are). To make the GM path actually work, `NativeConnectSequencer.AssignPlayerGuids` (or an equivalent) must also assign that module/object path — a follow-up, out of scope for the "unhook it" ask.

- **2026-08-19 (evening) — PC sub-object `ContentBlockFail` ROOT CAUSE RESOLVED (IDA-confirmed, first-principles).** The client disconnect at frame 538 (`ContentBlockHeaderObjFail | ContentBlockHeaderFail | ContentBlockFail`, cascade from `ReadContentBlockHeader` → `SerializeObject` returning `SubObj: Null`) is now fixed. **IDA evidence chain:** `UActorChannel::ReadContentBlockHeader` (sub_3F2C340) calls the package-map `SerializeObject` (vtable+832) for each sub-object; that reader reads the NetGUID via the standard `FNetworkGUID` wire format (`[1 bit exported][index if exported / full 128-bit GUID if not]`). The genuine capture's block table confirms it — `sub=63 → index 31` is exactly `exported=1 (bit0) + index 31` (`63>>1=31`); genuine refs reach `sub=4873 → index 2436`, i.e. they are **global** package-map indices assigned at level load, not indices into this bunch's ~6 exports. `UPackageMapClient::InternalLoadObject` (sub_42740F0) confirms bit0 of the export flag byte = `hasPath`: with `hasPath=0` the client resolves the GUID from the **global** package-map cache (sub_4288D60); the genuine PC exports carry `hasPath=0` (flags `0x0A/0xCA/0xE8/0xDE` all have bit0=0). **Why our emitter failed:** it set `hasPath=1` + `/Script/...` paths on the component exports AND referenced the components by local export indices 2–5 — but those indices resolve against the client's *global* cache (which in our emulator holds only the 3 actor GUIDs), so the ref landed on the wrong object / Null → `SubObj: Null`. **Three-part fix (all minted, no captured bytes):**
  1. `NativeConnectSequencer.AssignPlayerGuids` now `NetGuidAssign`s the 4 PC component instance GUIDs (minted via `SpawnEmitters.DeriveComponentObjId(pcObjId, salt)`) + their `/Script/GameSystemsPlugin.*` class paths to the client's **global** package-map cache during the spawn handshake — mirroring the genuine level-load assignment.
  2. `SpawnEmitters.BuildPcExportEntries` component entries now set `HasPath = false` (no path), matching the genuine `hasPath=0`; the client resolves them from the global cache populated in step 1.
  3. `PcV3BlockGenerator.WriteSubObjectDynamic` references each component by its **full 128-bit GUID value** via `EmitGuidHelper.EmitSubGuid` (the canonical SerializeObject "new GUID" form: `WriteSip(0x10000)` sentinel + full GUID). The client resolves it from the global cache by GUID value — the same `SerializeObject` path the SNA uses for the archetype/level full-GUID refs (which already resolve). This sidesteps the global-index ambiguity entirely. **Tests:** `WalkV3` / inline walkers in `PcV3BlockGeneratorTests` and `SpawnWireTailDecodeTests` were corrected to read the `WriteSip(0x10000)` sentinel + full GUID from the *current* position (not reset to before the sentinel, which previously mis-read the sentinel bytes as GUID). All substantive legs green (GameServer **237 passed / 5 skipped**, 0 attributable failures). **Oracle:** P3 = live client no-fail on all spawn bunches; P4 = client enters world + renders pawn. (Cannot run the live client here — the live P3/P4 re-test is the remaining gate.)

- **2026-08-19 (final) — PC/PS sub-object wire REVERTED to SMALL-SIP-with-packing, superseding the evening "full-128 GUID value" decision (entry above).**
  > **SUPERSEDED (2026-08-24, IDA):** the `(index<<1)|1` small-SIP conclusion below is
  > **wrong** — `sub_42740F0` reads an unconditional 128-bit IntrepidNetGuid; the
  > export flags byte exists only inside `ReceiveNetGUIDBunch`'s scope or for
  > ObjectId==1; SNA resolves raw-128 through the same vtable+832. The genuine-capture
  > "sub=63 → index 31" readings were reassembly-framing artifacts. See Resolved
  > 2026-08-24 and `evidence/2026-08-23_postSNA_trace.md`. The shipped emitter's
  > raw-128 encoding is correct. The evening full-128 decision was itself a misread: the genuine AOC content-block sub-object reference is a **SMALL SIP package-map export index**, and AOC folds the `isExported` flag into the **low bit of a single `SerializeIntPacked` value** — `[value = (exportIndex << 1) | 1]`. The original oracle evidence (`sub=63 → index 31` = `(31<<1)|1`; genuine subGuids 0/31/2436/24 far too small to be 128-bit GUIDs) is decisive; plain `WriteSip(index)` (low bit 0) makes the live client read `isExported=0` and treat the next bits as a full 128-bit GUID → desync. **Final wire format (`WriteSubObjectDynamic`):**
  - `[bHasRepLayout=0][bIsActor=0]` + `WriteSip((instanceExportIndex<<1)|1)` + `bStablyNamed=0` + `bIsDynamic=1` + `WriteSip((classExportIndex<<1)|1)` + `bHasPayload=0`.
  - The component **instance** export stays `HasPath=false` (resolved via the global NetGUID cache, matching genuine `hasPath=0`); the component **CLASS** export is now `HasPath=true` (with the `/Script/...` path, PC as outer) so the inline class SIP resolves through the local export section. `BuildPcExportEntries(pcGuid, compInstance, includeGmCommands)` appends both the 4 instance and 4 class exports after PC/Level/[GM].
  - `PlayerStateV3BlockGenerator.WriteSubObjectDynamic`/`WriteSubObjectStably` got the identical `(index<<1)|1` packing fix for the same reason (PC and PS share the content-block sub-object serialization). PS Blk4's `bHasRepLayout=1` sub-object structure is a *separate, documented* unverified assumption, not changed here.
  - **No captured bytes** — every GUID/export index is minted (Option-2 pure first-principles). Regression oracle: `PcV3BlockGenerator_BuiltSpawnsParseWithoutOverflow` (synthetic PC spawn → consensus V3 walk → `!overflow`, `foundEndMarker`, `blockIndex >= 6`) now GREEN; full GameServer suite **237 passed / 5 skipped**, 0 attributable failures. **Remaining gate:** live client P3 (no-fail on all spawn bunches) + P4 (enters world + renders pawn) re-test — cannot run here.

## Test status (single home for counts)

Verified on this box:

- **2026-09-06 (v3 trace pipeline):** full-sln — DocTests 9/9, Protocol 150/150, Tether 19/19,
  Services 35/35, Store 7/7, **`Aoc.GameServer.Tests` 306 passed / 4 skipped / 0 failed
  (310 total)** — two consecutive full runs green; Server 3/4 (sole failure is the known
  live-only `ClearTextGrpcTests`, needs live :5001, CI-excluded). Both 2026-09-01 documented
  failures are now FIXED: `PcRpcProbeTests.ParameterlessRpcBunch_UniqueCleanParse(handle: 1205)`
  (was: needs `AOC_CIC_MAXHANDLE=2048` env the probe never read → explicit `maxHandle`
  parameter) and `GameServerHostTests.HostServesSpawnBunchesAfterHandshake` (16 s timer test,
  flaked under xunit parallelism → assembly serialized + deadline drain). The 3
  `FramingTraceAlignmentTests` env failures from 2026-09-01 pass again (the v2 trace file
  returned to `ClientLogs/` on 2026-09-05). The 4 skips are the retired 608 B / 4126 / 4372
  topology assertions in `PcSpawnGroundTruthTest`.
- **2026-08-25 (night, post possession-hunt):** `Aoc.GameServer.Tests` **215 passed /
  3 failed / 4 skipped (222 total)** — the 3 failures are ALL pre-existing
  `FramingTraceAlignmentTests.*` (missing trace file). New tests:
  `PcRpcProbeTests` 3/3 (round-trip + unique-clean-parse),
  `PcV3BlockGeneratorTests.GeneratePc_RootBlock_IsGenuineFifteenBitShape`,
  `CaptureAckScan`, `ReplayPcRpcScan`, `ReplayPcPawnBitScan`, `ReplayPcPawnHandleFinder`.
  `Aoc.DocTests` **9/9**.
- **2026-08-24 (evening, post 40-bit-tail fix):** `Aoc.GameServer.Tests` **203 passed /
  3 failed / 4 skipped (210 total)** — the 3 failures are ALL
  `FramingTraceAlignmentTests.*` hard-requiring `ClientLogs/x64dbg_TraceExecLogger.txt`,
  which is no longer on disk (environment loss; the file was absent before the tail-fix
  commit). Includes the new `GenuinePostTransformProbe` (2 tests: post-transform window
  decode + all-opens tail sweep).
- **2026-08-24:** `Aoc.GameServer.Tests` **204 passed / 4 skipped / 0 failed (208 total)**;
  `Aoc.DocTests` **9/9**. Supersedes the 2026-08-19 totals below for GameServer
  (237/5/242 and the later "246/5/251" bullet were both stale — suites changed since).
- Full-sln run 2026-08-19 (other projects, not re-run since): Store 7/7, Protocol
  141/141, Tether 19/19, Services 35/35, Server 3/4. The only known failure is
  pre-existing and infra-only — `ClearTextGrpcTests` (needs live :5001, CI-excluded).
- The GameServer skips are the retired 608 B / 4126 / 4372 topology assertions in
  `PcSpawnGroundTruthTest` — superseded by the synthetic emitter;
  `PcV3BlockGeneratorTests.GeneratePc_*` is the current oracle.
- Deleted with the P2 pawn rework (2026-08-18): `PawnSpawnBitDiffTests`,
  `PawnSpawnFullBunchTests`, `PawnVariant646Tests` (capture-comparison gates,
  incompatible with the no-captured-bytes rule). Historical bullets about them
  below describe retired oracles.

- `FramingPhantomTests` (2026-08-16): 3/3 pass — the `BunchFramingWalker` off-by-one framing
  fix (shift-candidate {0, ±1, ±2} window search); closes the gate=1 RepLayout-export
  misdiagnosis. FullReplay re-measure on the fixed walker: 37,942 malformed / 373 channels
  (buggy walker: 28,614 / 208). See Resolved entry 2026-08-16.
- ~~`PawnSpawnBitDiffTests` (2026-08-15): 3/3~~ — **file deleted 2026-08-18 (P2)**; was the
  capture-parity pawn oracle (619 B = 619 B on ch78/94/111), retired with the no-captured-bytes rule.
- `PawnSpawnTopologyTests` (2026-08-15): anchors/deltas/stably-tail closures — file still present;
  capture-derived assertions retained as diagnostics only.
- M5 Prereq A content-block walk fix RETAINED (`V3PostV3Validator` break on
  `ActorRoot*`, §3.1 `ReplicationGrammar.md`); the circular 608 B BitDiff gate
  (`PcSpawnFullBunchTests`) is deleted; `PcV3BlockGeneratorTests.GeneratePc_*` is the current oracle.
- **RESOLVED 2026-08-17 (Prereq B — character-selection linkage):** the 1 remaining `Services` failure `XClientStoreTests.Play_Writes_Selection_And_Character_To_Store` is now GREEN (Services 35/35). Root cause was read-side: `CharacterStore.GetSelectionByToken` compared the raw `PlayReply.game_connection_token` literally, but `AddSelection` persists the `GuidToHex`-swapped form (matching the live handshake's `session.Token`). Fix: `GetSelectionByToken` now matches the supplied token OR its `NormalizeToken` swapped form, so both the direct PlayReply-token lookup and the live swapped handshake lookup hit. The silent-fallback warning and two-character token-hit tests were already present (`NativeConnectSequencer.ResolveCharacterName` + `SpawnNameResolutionTests`). See Resolved entry 2026-08-17.
- The 1 `Server` failure is `ClearTextGrpcTests` (needs a live :5001 server; CI-excluded).
- `PostV3ObjectRefTests` (2026-08-15): 2/2 pass — round-trip only; the former
  "byte-exact vs ch78 `PlayerState` ref" interpretation is superseded (misparse — see
  ReplicationGrammar Superseded).
- `AckBitDiffTests` (2026-08-16): 2/2 pass — M4 ACK first-principles BitDiff oracle
  (`GoodMove_AckBitDiff_Passed` + `Sulv_AckBitDiff_Passed`); proves the emitted GoodMove and
  SULV ACK bytes match the C++ RE reference (`wire/Ack_Wire_Format.md`).
- `CsGameplayBitDiffTests` (2026-08-17): **26/26 pass** — C→S gameplay grammar oracle. 11
  `Sulv_FullDatagram_BitDiff_Passed` (full-datagram `BitDiff startBit:0`, `Passed=true` /
  `FirstDiffBit=−1` on all 11 captured SULV fixtures: 6×964B + 5×130B) + 11
  `Sulv_ReaderRoundTrip_MatchesFixture` (reader vs the same fixtures: 9-bit `0x3` termination,
  per-cell flag@46 + 88-char path) + 4 `ServerMove_SelfConsistency_TimestampRoundTrip`
  (self-consistency only — the ServerMove wire layout is heuristic-derived and its `BitDiff`
  oracle is deferred pending a movement capture). Owner doc: `wire/CS_Gameplay_Wire_Format.md`.

## Env-var gates (single owner)

| Var | Default | Effect |
|-----|---------|--------|
| `AOC_SPAWN_MINIMAL` | unset | unset/default = 4 bunches {PC, Pawn, PlayerState, Possession}; `=0` adds NameUpdate (5) |
| `AOC_SPAWN_NPC` | unset | 6a proof-of-loop: spawn ONE NPC at the fixture ground-truth location |
| `AOC_SEND_ACK_GOODMOVE` | off | reply to client ServerMove acks (M4). Emit bytes first-principles BitDiff-verified 2026-08-16 (`AckBitDiffTests.GoodMove_AckBitDiff_Passed`) |
| `AOC_SEND_SULV_ACK` | off | ack level-visibility (SULV) changes (M4). Emit bytes first-principles BitDiff-verified 2026-08-16 (`AckBitDiffTests.Sulv_AckBitDiff_Passed`; SULV builder fixed: BDB `114+8N`, single sentinel) |
| `AOC_DUMP_CS` | off | dump first 30 post-handshake C→S packets to `Debugging/output/cs_capture_<ts>.log` |
| `AOC_SPAWN_V3_DUMP` / `AOC_SPAWN_V3_JSON` / `AOC_SPAWN_V3_DUMP_FILE` | off | V3 per-block dump pipeline (CSV/JSON) |
| `AOC_SPAWN_V3_VERBATIM` | **removed** | *Retired 2026-08-18* — the PC spawn no longer splices captured V3 bytes; `PcV3BlockGenerator.Build` is fully synthetic. The `SPAWN_REPLAY` command-line arg and `verbatimCapturePath` path are also removed. |
| `AOC_SPAWN_V3_DIFF_REPLAY` | off | offline re-gen of V3 dump from replay without a running server |
| `AOC_SPAWN_V3_REPLAY_FILE` / `AOC_SPAWN_V3_SPAWN_FILE` | default | fixture paths for the V3 dump pipeline |
| `AOC_SPAWN_REPLAY_MAX_PACKETS` | unset | cap packets in replay mode |
| `AOC_SPAWN_BUNCH_KINDS` / `AOC_SPAWN_BUNCH_KINDS_CPP_DECODED` | off | test-only bunch-kind histogram gates |
| `AOC_RPC_HUNT` | off | `=1`: dump every post-bootstrap C→S bunch (reliable + unreliable ch3) to `Debugging/output/live_rpc_hunt_<ts>.log` |
| `AOC_CIC_SWEEP` | off | `=start:count`: sweep parameterless ClientInitializeCharacter probes across handle range; auto-resume cursor survives reconnects |
| `AOC_CIC_HANDLE` | off | `=n`: single-shot probe at handle n (mutually exclusive with sweep; sweep takes priority) |
| `AOC_CIC_MAXHANDLE` | 512 | SerializeInt max for the handle field (raise to 1024/2048 for large candidates) |
| `AOC_CIC_ENVELOPE` | dsp | `dsp`=dispatcher native `[del0][SIP(h)][SIP(0)]`; `si`=fixed-width; `sip`=legacy no-del-bit (crashes, A/B only) |
| `AOC_CIC_WRAP` | root | `root`=wrap body as channel-actor block (safe); `raw`=bare body (INVALID — block walker reinterprets bits) |
| `AOC_CIC_PACE_MS` | 400 | minimum ms between sweep probes |

`AOC_SPAWN_SOURCE` is **retired** (2026-08-09): the generated path is the only spawn source;
captured-replay paths exist for diagnostics only.

## Verified-correct — do NOT touch

- Export section + `SerializeNewActor` + bunch bit-length framing (`payloadBits` /
  `bunchDataBits`). PME=1 on PC bunch.
- Wire-fidelity rules 1–13 in `AGENTS.md` / `src/Aoc.GameServer/DOX_AGENTS.md`
  (sentinel bit, jitter 1023, 48-bit custom field, bControl rules, fixture deployment…).

- **2026-09-01: Layer 1 read-only full-replay decoder shipped (Approach C, locked plan).**
  No emitters touched — pure read-only decode over the captured `replay_data.bin` fixture
  (29010 packets, 373 channels). The post-V3 property stream is now decoded for every bunch on
  every routed channel via `Aoc.GameServer.Replay.ActorPropertyReader.Decode(channel, bunchIdx,
  pktSeq, payload, schema)`. IDA-confirmed wire form (`sub_3F2DC60` + `sub_14F5CB0`): every
  property = `SerializeIntFull(handle, maxHandle)` + `WriteSip(payloadBits)` + carved
  sub-reader of `payloadBits` bits, terminated by `handle == maxHandle`. Per-type readers mirror
  `ActorBuilder.EmitProperty` exactly (Bool/Int*/UInt*/Float/Double/FString/FName/FVector/
  FRotator/FQuat/NetGUID/FGuid/ByteArray/CustomDelta/ObjectRef). `PropertyValueDecoder
  .DecodeRepLayout` rewritten to use the same `[SIP(payloadBits)] + carved sub-reader` shape
  for the actor-root block payload decode path (was previously no-SIP — the IDA ground truth is
  SIP-prefixed). `FullReplayReader.Run` post-pass captures every actor-channel bunch payload and
  runs `ActorPropertyReader` against it; `ReplayJsonEmitter` gains a `decoded_bunches` field per
  channel in `Debugging/output/replay_full_decoded.json`. **`SchemaRegistry.GetByClassPath`
  added** — keyword table moves from `FullReplayReader.ClassSchemaFactories` to the registry;
  inline list retained as a fallback for paths the registry doesn't yet cover.
  **Verified 2026-09-01:** 373 channels / 195 routed; ch3 = `AAoCPlayerController` with 100
  decoded properties across bunches (e.g. `bReplicates`, `Instigator`, `ReplicatedMovement`,
  `SummonCooldownTimer`, `CurrentSurveyingSearchResults` — all real PC properties from
  `PcSchema`); NPC family (Goblin/Node/Skeleton/Guard/Armor) decodes 20–190 properties per
  channel via `NpcSchema`. **Tests:** 270 total / 261 passed / 5 pre-existing env failures
  (`FramingTraceAlignmentTests` ×3 need `ClientLogs/x64dbg_TraceExecLogger.txt` not present;
  `PcRpcProbeTests.ParameterlessRpcBunch_UniqueCleanParse(handle: 1205)` needs
  `AOC_CIC_MAXHANDLE=2048` env; `GameServerHostTests.HostServesSpawnBunchesAfterHandshake` is
  slow at 16s — passes alone). New green: `ActorPropertyReaderTests` 9/9 (Int32/FString/FVector/
  FRotator/Bool round-trip + terminator + out-of-range stop); `FullReplayDecodeTests` 2/2
  (full-replay + ch3-specific). **Routing gaps** (pre-existing, NOT a Layer 1 regression):
  ch4/ch5 (player pawn + PS) and ch129 don't route because their export sections carry
  component paths, not the class CDO path — `ClassPathFromExports` keyword-match fails.
  Resolution path: derive SNA archetype class chain (`sub_4285F10`) to resolve class CDO
  path → class GUID mapping. Flagged as a follow-on (Layer 1.5 or rolled into M7 ActorUpdate
  work). Owner doc: `wire/ReplicationGrammar.md` §5 (extended).
