# AOC-ROTP-CS — Documentation Index

> **Single entry point for all documentation.** Replaces `_INDEX.md` (archived 2026-08-13).
> Every file under `docs/` is listed here — `Aoc.DocTests` fails if that stops being true.
>
> **Layout:**
> - `STATUS.md` — current state: what works, open items, env-var gates, test status. **Read first for "where are we".**
> - `DOX_AGENTS.md` — rules of the tree (naming, ownership, local contract, status-header format).
> - `wire/` — canonical wire-format references (one owner per topic)
> - `schema/` — net-property schema extractions
> - `ida/` — IDA function/offset reference + decompile dumps
> - `plans/` — active plans
> - `evidence/` — tool output and live captures that canonical docs cite
> - `reference/` — lookup tables
> - `archive/` — **read-only history.** Superseded as references. Do not add new findings here — update the canonical doc.

## Canonical docs (one owner per topic)

| Topic | Owner | Status |
|-------|-------|--------|
| SerializeNewActor → V3 content blocks → post-V3 property substream (the replication grammar) | `wire/ReplicationGrammar.md` | CONFIRMED (IDA-grounded) |
| Grammar parity plan L0-L7 (the L5 serializer gap, the phases, the gates) | `GRAMMAR_PARITY_PLAN.md` | LIVE (2026-10-13) — the stop-cycling scoping |
| Grammar coverage scoreboard — per-construct trace-verification status, the "100% no guessing" metric | `wire/GrammarCoverageMatrix.md` | LIVE (2026-09-12) — owned by `plans/PLAN - Grammar Completion.md` |
| V3 spawn deep reference (PC capture bit-map, block formats, emitter history) | `wire/V3_Spawn_Wire_Format.md` | CONFIRMED — the deep V3 reference |
| Outer packet framing, bunch headers, termination, NMT, struct layouts | `wire/Game_Packet_Wire_Format.md` | CONFIRMED |
| NetGUID export-table wire format (bHasPackageMapExports) | `wire/NetGUID_Exports_Wire_Format.md` | RESOLVED 2026-08-04 (15/15 oracle chains) |
| Chat message wire format (channel 3, read-side spec) | `wire/Chat_Wire_Format.md` | VERIFIED vs 9 live fixtures |
| FastArray delta wire format (the delta-run layout, the C# reader/writer, the gate) | `wire/FastArray_Delta_Wire_Format.md` | CONFIRMED — 106/106 located-corpus bit-exact; the 56-fixture residual named |
| ServerMove GoodMove ACK + SULV ACK wire format (M4) | `wire/Ack_Wire_Format.md` | RESOLVED 2026-08-16 (first-principles BitDiff oracle) |
| C→S gameplay requests — ServerUpdateLevelVisibility + ServerMove (inbound RPC grammar) | `wire/CS_Gameplay_Wire_Format.md` | SULV CONFIRMED 2026-08-17 (BitDiff over 11 captures); ServerMove PARTIAL (deferred) |
| Client-log ↔ fixture-decode correlation (NetGUID export case study) | `wire/Correlated_NetGUID_Export_Schema.md` | VERIFIED 2026-07-31 |
| `AAoCPlayerController` net-property schema (handle map source) | `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | CONFIRMED (SDK-header grounded) |
| `APlayerPawn` (player pawn) net-property schema (handle map source) | `schema/PhaseB_Schema_Extraction_APlayerPawn.md` | CONFIRMED (SDK-header grounded) |
| UE4SS signatures, global offsets, IDA function map | `ida/IDA_Functions_And_Offsets.md` | Re-synced 2026-08-01 |
| x64dbg trace spec for sub-object registration | `ida/TRACE - ReadSubObject Registration.md` | Live-validated 2026-08-03 |
| x64dbg trace spec for ch3 (PlayerController) command dispatch | `ida/TRACE - ch3 Command Dispatch.md` | RESOLVED (2026-09-22, offline — no live re-run): dispatch path fully mapped by IDA (the mode split by the legacy flag, the cmd-reader's 48-byte table, PreInit's paths, the RPC record); RPC FName names re-resolved through the authoritative dictionary (0xBF8E = ClientRestart — WAS dispatched); + the [0][1] no-rep actor-root block label correction (Phase 5 item 3: the property loop's grammar / the PreInit prelude) + the corpus sweep (`command_tree_sweep.txt`) + `CommandTreeDecodeTests` |
| Nested-payload reader chain (sub-object prelude, IDA-grounded) | `ida/TRACE - Nested Payload Reader Chain.md` | CONFIRMED (2026-09-18) — live IDA decompile of the `sub_44E55B0` chain (predicate, slot-51 reads, handle==0 terminator); ch8 blk5 anchor byte-exact (oracle 873/904) |
| Delta-bunch receive grammar (ProcessBunch hasInit gate + content loop) + post-V3 boundary rule | `ida/TRACE - Delta Bunch Grammar.md` | TRACE-VERIFIED / IDA-DERIVED (2026-09-19/20) — `sub_3F2A2A0` decompile (hasInit gate bunch+232 bit0, unconditional content loop); delta bunches ARE content-block streams; SNA gate fixed + validated (merged fails 348→143→188, all named); property-loop grammar fh-verified 904/904; boundary rule class-agnostic (2026-09-20, §8: no class gate in sub_3F2F820, per-class fh evidence PC 98/Pawn 89/PS 2/NPC-other 708 all agree + exhaustion-closed); PropertyValueDecoder + writer reconciled to the fh-verified variable-width form
| FNamePool dictionary dump (UE5.6, IDA-grounded) | `ida/FName_Pool_Dump.md` | COMPLETE (2026-08-27) — **851,279 unique FNames** in `ClientLogs/fname_dictionary.tsv`/`.json`; captured via per-block memory dumps + offline parser (x64dbg Python plugin NOT available in this install) |
| Genuine-capture channel naming + the client's own export/RPC accounting (S1a) | `Debugging/s1_log_channel_map.py` → `Debugging/output/s1-channel-inventory.md`, `s1-log-channel-map.tsv`, `s1-log-guidbunch-bitpos.tsv`, `s1-bunch-actors.tsv`, `s1-sent-rpc-histogram.md` | VERIFIED (2026-12-17): `ClientLogs/AOC_replay.log` is the same session as `replay_data.bin` (ch3 `chSeq 954` @ PacketId 14289); 359/364 channels named, 79 classes; ch3=`AoCPlayerControllerBP_C`, ch6=`AoCGameStateBP_C`, **ch19=`PlayerPawn_C` (the local pawn - proved via the possession ack resolving `ObjectId:10341538`)**, ch193=`AoCPlayerStateBP_C`; 2,796 export windows with client-reported bit lengths; 13,691 C→S calls / 18 RPCs. `AOC_replay.log` holds 4 spawn attempts and packet ids are 14-bit (wrap at 16384) |
| Our C→S stream vs genuine (framing/cadence parity, S1 side-result) | `Debugging/sent_rpc_compare.py` → `Debugging/output/s1-cs-parity.md` | VERIFIED (2026-12-17): bits/call identical on every shared RPC (`ServerAcknowledgePossession` 21.6, `ServerUpdateAccountCombatSettings` 79.8, `ServerUpdateLevelVisibility` 104.2, `ServerRequestStorageData` 21.4, `ServerRequestClientLoad` 3.5, node/siege 11.6) and the 49+49/session request cadence matches (independent confirmation of r108c); only `ServerMovePacked` differs (28.2 vs 37.2 b/call) |
| Byte-side export parse (S1b) | `src/Aoc.GameServer/Replay/GtContentPath.cs` (`exportSink`) + `src/Aoc.GameServer.Tests/S1bExportParityTests.cs` | VERIFIED (2026-12-17): **786/786 bunches bit-exact** vs the client's `ReceiveNetGUIDBunch end. BitPos` (2,162,754 bits identical) and **347/347 channels reproduce every client-logged export path (0 missing)**; side finding — `FullReplayReader.WalkBunchContent` never strips the export section, so it must not be used for S2 |
| Items-4/5 capture prep (ServerMove C→S send path + FFastArraySerializer receive path anchors) | `ida/Capture Prep - Items 4 and 5.md` | Prepared 2026-09-22 (IDA session 1680ff11), **updated 2026-09-23** (session 78cc4e96): **CallServerMovePacked = `sub_3DCD0E0`** — comp+0x990 = the embedded FBitWriter (buf/TotalBits/Pos = 0xA20/0xA30/0xA38), the payload memcpy at 0x3DCD23B; **`Debugging/x64_bp_setup_v5.dd64`** = the 5-BP ServerMove send set (item 4). The FFastArray anchors are ALL class ctors / the shared delta-state INIT (`sub_1D32650`) — construction-time; the item-5 wire capture uses the v4 receive set (correction 2026-09-23) |
| Phase 5 item 6 (capture-derived constant semantics) — pawn "residual" + 40-bit tail + Variant646 verdicts | `wire/GrammarCoverageMatrix.md` rows 38/39/84/85 + `wire/ReplicationGrammar.md` §1.2/§3.3/§7 | RESOLVED (2026-09-22, offline IDA + fixture decode) — the +40 reader UNATTRIBUTED (**the vtable+1000 suspect OVERTURNED**: the UActorChannel vtable base 0xA60DE80, slot 125 = `sub_3F1C7D0` = a flag-setter, zero bunch reads; `sub_4285F10` first full decompile — nothing reads the bunch after the velocity); the 40-bit PC tail = PADDING/REQUIRED (retirement NOT safe); the pawn "127-bit residual" OVERTURNED (the true V3 = 7 blocks A1 + 5×S + D from the transform end, walk exact — `ConstantSemanticsDiag`/`ConstantSemanticsTests`); the PS/ch80 tail runs = misparse artifacts; the emission rework = M6; the items-4/5 capture prep pulled |
| RPC-name→code recipe (FName-cache thunks vs pair tables), the `ClientInitializeCharacter` trigger topology, and the C→S reply gap | `Debugging/rpc-init-chain-2026-12-17.md` | VERIFIED (2026-12-17, IDA base0 + 108 client logs): `ClientInitializeCharacter` is processed only by `sub_5D19B90` (callers = `AAoCPlayerController::BeginPlay` `0x6A8D2C0` + the `RequestInitializeCharacter` helper `0x6AE6A30`, gate `sub_56F0E70(pc,0)` + latch `pc+5368`); the two `ClientReceiveStoragePayload` impls `0x6AA10A0` / `0x6C04120` require the target storage object to already be replicated; the init chain runs in our generative sessions too (supersedes the r27 count claim) |

## Active plans

| Plan | State |
|------|-------|
| `plans/PLAN - Roadmap.md` | **Milestone source-of-truth** — unified M0–M8 model, legacy-label mapping, dependency graph, DoD gate (milestone-governance rules in `DOX_AGENTS.md`) |
| `plans/PLAN - Grammar Completion.md` | ACTIVE (2026-09-12) — dynamic client-trace × replay-decode loop toward 100% grammar understanding; owns the two binding constraints (docs-current-as-discovered; no skipping/postponing) and the Grammar Coverage Matrix definition; Phases 0–6 |
| `plans/PLAN - Generic Ability Catalog.md` | **ACTIVE (r121, 2026-12-08) — M1–M4 SHIPPED GATE-OFF**: one design catalog for everything spell-shaped — `Debugging/dbc_export_abilities.py` extracts the client's CacheDB.dbc (THE section table DECODED: 369 descriptors, mid8 = the `$#type$` type ids, sec000 = ABILITY defs; the `$#dec:dec$` refs are RAW GUIDS IN DECIMAL; display/description = the FText blob shape; the guid law was SUPERSEDED r122 C1 by the keyed-header law) into `src/Aoc.Server/SeedData/abilities.json` (1,032 rows; 212 keyed-resolved after r122, schemaVersion 2; CHECKED-IN SeedData dir, NOT the git-ignored runtime data/) -> a ONE-SHOT `import-abilities` command upserts the SQLite `Abilities` table (r121b: the server boot NEVER imports; r37 lookup pattern; DetailJson carries the rest verbatim) -> `AbilityCatalog` snapshot feeds the seams: per-cast duration (PRECEDENCE EXPLICIT knob beats catalog beats 8 s default; gate `AOC_CH77_COOLDOWN_FROM_CATALOG` DEFAULT OFF), extended bar-trigger set, catalog-first names. M5 bank: the IDB property-schema dig (cooldown FIELD-ATTRIBUTION RESOLVED r122 by the D2 decisive negative + the export NULL-OUT: no per-ability seconds are claimed; 8 s = character GlobalCoolDown, knob authoritative), the expression evaluator. Live run DONE (r121b 2026-12-08: mechanism PASSED); per-archetype emission moved to `plans/PLAN - Archetype-Driven Emission.md` |
| `plans/PLAN - Archetype-Driven Emission.md` | **ACTIVE (2026-12-16)** - archetype-parameterized emission off the ability catalog (the keyed-header law, `ArchetypeProfile`, gates `AOC_ARCHETYPE_DRIVE` / `AOC_FORCE_CLASSKEY` DEFAULT OFF). The r122-r132 verdicts, the DEAD body levers and **RERUN B5** (the single live item) + the flip decision live in plan sec 9; the evidence trail in `Debugging/ord4_reader_runbook.md` |
| `plans/PLAN - Offline Post-Spawn Evidence Sweep.md` | **ACTIVE (2026-12-17) — S0 assessment DONE** — owns "which replicated state does the real server push that we don't, and by which provenance" (SERVER-PUSH / REQUEST→REPLY / CLIENT-LOCAL). S0: the client-init chain supersession, the missing request→reply leg, the `ClientReceiveStoragePayload` storage-object prerequisite, the per-character constant defects (`CharacterGuid`, `PrimaryClassId`) and the component emitted-vs-expected matrix. S1 = bind the 357 capture channels to actors; S2 = `ActorUpdate` change-list decoder validated on the v81b BCI anchors (hard gate); S3 = the provenance matrix; S4 = the ranked emission backlog |
| `plans/PLAN - Offline Deciphering Program.md` | **ACTIVE (2026-12-16)** - the offline-first appearance program: W-board Q1-Q7 ANSWERED, the body lever CLOSED with a NEGATIVE result (r130 body law + the r131 row census: server-emitted data cannot reach non-Kaelar-male bodies on this build), the W6 batch specs SUPERSEDED (sec 7 - must NOT run); the constants ledger is sec 5 + the r132 parameterization audit (zero unknown-emitted data) |
| Live-client proof-of-loop runbook | `docs/RUNBOOK-live-client.md` (consolidated 2026-08-14: SMOKE M7 + README TLS note + `STATUS.md` gates) |
| Client-trace re-capture runbook (Stage 6 v3) | `docs/RUNBOOK-trace-capture.md` (2026-09-06: 14-BP identity set from `Debugging/x64_breakpoints.csv`, `Tools/x64dbg/gen_bp_setup.py` → `scriptcmd`, per-bunch join oracles + verify steps) |
| r95 batch runbook (pInit-head A/B + v81 capture, one session) | `docs/RUNBOOK-batch-r95.md` (2026-11-15: stamp r95, ONE gate `AOC_CH19_PINIT_GENERATIVE 1`, x64dbg dd64 import + log save, verdict rules for the r95b flip + v81-fed increment 3c) |
| r97 batch runbook (the four window-closing block flips, one session) | `docs/RUNBOOK-batch-r97.md` (2026-11-15: stamp r97, gates `AOC_CH19_{OWNER,APPEARANCE,ABILITY,BASECHAR}_GENERATIVE 1` - all zero-bit-diff re-encodes, eleven-swap identity = window captured 18,462 -> 0 on pass; verdict rules + post-flip pointer to the ch6/ch3 debt program) |
| r98 batch runbook (ch6 GameState sparse twin) — **RUN FAILED** | `docs/RUNBOOK-batch-r98.md` (2026-11-16: stamp r98, gate `AOC_GAMESTATE_GENERATIVE 1` - sparse walk-chain; world entered BROKEN = entry rides CONTENT not completion; superseded by r99) |
| r99 batch runbook (ch6 engine-head twin) — **RUN PASSED, FLIPPED DEFAULT ON r99b** | `docs/RUNBOOK-batch-r99.md` (2026-11-17: stamp r99, gate `AOC_GAMESTATE_GENERATIVE 1` - the v81b-anchored engine head (wire ordinals 1..30) entered the world ALIVE, ch6 Completed 774 bits exact, zero Mismatch; gate flipped default ON at r99b - the ch6 window ships generative, emitted captured ~268,552 -> ~141,238) |
| P4b instrument runbook (v81c RPC pins) | `docs/RUNBOOK-trace-p4b.md` (RUN PASSED 2026-11-18: every registry archive decoded by name - siege summaries x38, node summaries x5, group/actionbar/storage pushes, EAC nudge, wars x2 = ALL per-session display state, omit-decision confirmed; camera FName pin = 759 "Default"; pd984 = ReliableClientMoveResponsePacked; table `Debugging/output/v81c_ch3_registry_tables.md`) |
| Property-narration runbook (v81d) — **RUN PASSED 2026-11-19** | `docs/RUNBOOK-trace-v81d.md` (stamp r101b, no flags: v81c set + four pins on the RPC param deserializer (ARRBEG 0x44E514A / SIMP 0x44E5223 / ARRCNT 0x44EF3CB / ELEM 0x44EF700) narrating per-field FProperty names + reader bitpos. RESULT: the actionbar TArray element is a FIXED-WIDTH 495-bit struct (all presence-bit/terminator models refuted), value = `[has][u16 Num=5][5x495][ReturnValue]`, handle 213 re-verified bit-exact; camera ClientSetCameraMode valueBits = 18 = `[has][17b FName]`; NO ELEM on ch19 walk chains = morph G3 IDA job unchanged. Parser `Debugging/v81d_parse_params.py` (re-encode BIT-EXACT gate); database `Debugging/x64_bp_setup_v81d_prop_narration.dd64`) |
| r100+r101 batch runbook (registry + pawn-deltas sparse-omit A/B) | `docs/RUNBOOK-batch-r100.md` (RUN 2026-11-18 = PARTIAL: pawn-deltas PASS -> flipped r101b; registry broke the spell bar - plain1 `ClientReceiveActionbarSlotPayload` handle 213 is LOAD-BEARING -> r102 law-form, gate stays default OFF; original plan 2026-11-18: stamp r101, TWO gates `AOC_CH3_REGISTRY_GENERATIVE=1` (omit the 105,145b registry continuation; storage trio only) + `AOC_PAWN_DELTAS_GENERATIVE=1` (omit 984/985/986 - 985 is the test-pinned byte-exact dup of the generative 971); benign display deltas expected; EAC + movement watch-items; flip = r100b+r101b, debt ~141,238 -> ~29,368) |
| r102 batch runbook (registry omit + generative actionbar law-form A/B) — **RUN PASSED, FLIPPED DEFAULT ON r102b** | `docs/RUNBOOK-batch-r102.md` (2026-11-19 RUN = PASS: stamp r102, gate `AOC_CH3_REGISTRY_GENERATIVE=1` - Quick Wit PRESENT + CASTABLE off the generative 2,537-bit law-form trailer, trio 13341/15655/18697, zero framing errors, profile = baseline, siege/node request loops volume 100 = expected benign; registry gate now DEFAULT ON, ch3 registry track CLOSED, debt ~134,513 -> ~29,368 = only morph 29,350 + camera 18 left; original plan: ONE gate - omit the 20 display pushes, ship the 105,145b continuation as ONE generative law-form trailer) |
| r104 batch runbook (generative M1 morph struct — the program's LAST live gate) — **r104c RERUN PASSED, FLIPPED DEFAULT ON r104d** | `docs/RUNBOOK-batch-r104.md` (r104 RUN 2026-11-20 FAILED at the morph struct (BunchIsError Cmd=8 - the fabricated helmet/cape present-form desynced the reader); r104c FIXED: helmet/cape never emitted + FName number mapping (json `_N` -> N+1, capitalized, 78/79 fixture-pairing exact) + presetGuid-0 skip; RERUN 2026-11-20 = PASS (ch19 chSeq 632 completed 29,638b, zero errors, "working as it was before") -> r104d flipped `AOC_SYNTH_MORPH` + `AOC_APPEARANCE_FROM_STORE` DEFAULT ON. CONTENT CONVERSION CLOSED: remaining emitted-captured ~2.3Kb = the ch19 region's structural wrapper (SNA + 8 small blocks, G3c) + probe deletions (G5)) |
| r107 batch runbook (PS-open PlayerNamePrivate A/B) — **RUN DONE 2026-11-24: write LANDS (ord 28, probe-verified), tag STILL 'Player' → PS hypothesis OUT** | `docs/RUNBOOK-batch-r107ab.md` (the [1][1] root-chain name write + wB PC→PS ref landed clean 3/3 dumps; the local tag reads neither replicated field — superseded by the r107c/d session-state program) |
| r107c/d/e batch runbook (the player_session_state cache A/B — raw|b64 in tags+data_map, ALL THREE session surfaces) — **RUN DONE 2026-11-25 (r107e, raw): client log proves `PlayerSessionState::ParseFromString success` + caches 4 mini-records, tag still 'Player' BUT the active character_id/world_id rode EMPTY** | `docs/RUNBOOK-batch-r107c.md` (superseded by `docs/RUNBOOK-batch-r107f.md`; r107c armed only the XClient surface + construction-time env read; r107d = call-time gate via `src/Aoc.Services/XClient/SessionStateGate.cs` + all three surfaces + receipts; r107e = args/env-agnostic gate + mode-stamped receipts — the r107d 'Player' verdicts were vacuous, the gate never armed) |
| r107f batch runbook (stamp the ACTIVE character_id/world_id into the armed session-state — the cache lookup key) — **RUN A DONE: tag STILL 'Player' → CACHE THEORY CLOSED; Run B (client-only probe-v9 TEXT HUNT) OWED** | `docs/RUNBOOK-batch-r107f.md` (r107f delivered the armed active id `f4d1...` — the client parsed+stored, tag unchanged; v8 proved the pawn's own PlayerInfo.CharacterName='boonthug' tick-time while EVERY FText read empty 1378/1378 with 'Player' visible -> the v9 hunt walks the full local nameplate widget tree + scans every TextBlock in the game with an engine-Conv-vs-wrapper read cross-check) |
| r107 PS property-narration trace (fixture replay + v81d BPs — pin the PlayerNamePrivate visit ordinal for the 3D nametag fix) | `docs/RUNBOOK-trace-r107-ps.md`
| r107n/r107o nameplate traces (live client, 9→7 log-only pins) — **ROOT CAUSE: STALE PAINT** | `docs/RUNBOOK-trace-r107n-nameplate.md` (the tag record = the replicated BaseCharacterInfo @pawn+0x7C8; 'Player' Num=7 baked at BOTH bind paints (29.742 ch3 + 33.965 ch19-receipt), 'boonthug' Num=9 lands 34.351 and never re-pushes (WPUSH=2); NAMESET setter zero-fires — replication-core in-place writes bypass it; `{w:}` operator DEAD in this x64dbg build, read FString via `{p:[x]}` + `{d:[x+8]}` Num/Max qword) |
| r107p batch runbook (the stale-paint FIX — CharacterName rides the ch3 spawn-route BCI block, visit-8 walk chain) — **LIVE PASSED 2026-11-27: TAG READS 'boonthug' AT WORLD ENTRY, error profile = baseline → r107 PROGRAM CLOSED** | `docs/RUNBOOK-batch-r107p.md` (DEFAULT ON (`WriteBciNameBlock`, stamped r107p, console marker 'BCI name chain ON'); kill-switch `AOC_BCI_NAME=0` restores the byte-identical SIP(0) stream; log ClientLogs/AOC-r107p-tag-fix.log) |
| r106 batch runbook (G5 — rollback machinery DELETED, stamp r106) — **CONFIRMING RUN OWED: one DEFAULT-PATH run, no flags** | `docs/RUNBOOK-batch-r106.md` (the emission logic is the flipped-on r105b path by construction - this run confirms the sequencer rewiring + the deleted-gate sweep; PASS = in-world per the r105 checklist, error profile = baseline)
| r105 batch runbook (G3c — the generative ch19 region wrapper, the last captured emission) — **LIVE A/B PASSED 2026-11-21, FLIPPED DEFAULT ON r105b: default-path emitted-captured = ZERO, G3 CLOSED** | `docs/RUNBOOK-batch-r105.md` (r105 shipped gate-OFF then run ON: `AOC_CH19_WRAPPER_GENERATIVE=1` = the region-955 content emitted end-to-end by `Ch19WrapperEmitter`, zero probe reads; law = the tile (`G3cRegionWrapperTriageTests`) + the region walk table re-parsed from the r96 v81b trace (`v81b_parse_ch19_region.py`) + the anchored-width solver (`G3cWrapperLawTests`); W1 capture-form swap BIT-IDENTICAL to the probe; r105b flip landed + stamp r105b; G5-i CaptureCertificationTests shipped in the same round) |
| r108/r108b batch runbook (WORLD-STATE FIDELITY F2 — node summaries + zero-war/org A/B) — **CLOSED COMPLETE: NODES DEFAULT ON (r108c); WAR law cracked r110 + LIVE PASS -> DEFAULT ON (r110b)** | `docs/RUNBOOK-batch-r108.md` (r108: stamp r108, master `AOC_WORLD_STATE_FIDELITY=1` DEFAULT OFF; nodes = ONE ch3 plain bunch after the actionbar trailer (3 x handle-232 429-bit empty summaries, Befallen Forge cluster ids pinned vs the v81c dispatch registers) — LIVE-GOOD: the client fired the full NodeSummary property-cmd family, zero ch3 errors; war/org = ONE ch19 plain bunch at the pd986 position (17-bit record headers, exports 107/106) — FATAL: ReadContentBlockPayload FAILED -> ConnectionLost; the replicated header doesn't frame our 17b empty windows, the crack = the banked LIVE-TRACE dig on `sub_4230D50` (HDR-ENUM 0x423189D). r108b nodes-only run LIVE PASSED 2026-11-28 (loops 49=49 REFUTED the silencing hypothesis; AddPropertyCmd 0->11; error profile = baseline) -> r108c flipped the master DEFAULT ON; the war record-header law later CRACKED at r110 and the law-form pair LIVE PASSED -> _WAR DEFAULT ON r110b, see the r109 trace row) |
| r111..r120 batch runbook (ch77 GAMEPLAY REPLY — **CLOSED r120 2026-12-08: G2-4 GENERATIVE DEFAULT ON after the r119 one-clock LIVE PASS (Quick Wit showed a true 2-minute cooldown); the full r111-r120 trail incl. the genuine-clock-domain excavation is on top of the file**; window **PERFECT**; r111c **ECHO LAW + identity**; r111d **CLIENT CRASH** = bare-C++-class net-spawn, triaged via new `Debugging/mp_triage.py`/`mp_stack.py`; r111e CONFIRMATION **PASSED 2026-11-30 = G2-2 CLOSED**; r111f pulse RAN: plumbing PASSED / SEMANTICS OVERTURNED = snapshot not recipe, §2.11) — **r111g RAN 2026-11-30: MECHANICS CHAIN PROVEN** (guid resolved + `CreateReplicator` + window consumed + REMOVE arrived + contained error; frozen via wrong array handle + wrong carrier — both CLOSED as laws, §2.11) — **r111h RAN 2026-11-30: HANDLE+CARRIER CONFIRMED** (`CooldownInst` consumed both carriers; residual = 8-byte bool -> `Mismatch read`, contained) — **r111j RAN: guid CONFIRMED + boot domain ELIMINATED** — **r111k COOLDOWN CLOCK+PROBE RUN OWED** (stamp r111k: cast QuickWit 3+ times spaced + ~10 s tail -> per cast `>> ch19 COOLDOWN ADD GENERATIVE r111i` + `>> ch77 COOLDOWN ADD GENERATIVE r111i`, two REMOVEs ~8 s later; NO `Mismatch read. Property: Cooldowns` lines; UX = the sweep RUNS and QuickWit is RECASTABLE after ~8 s; zero new error families; PASS -> G2-4 flip default ON) | `docs/RUNBOOK-batch-r111.md` (stamp r111k, gate `AOC_CH77_GENERATIVE=1` DEFAULT OFF: INIT = control+open+PME export section (six minted components, checksums 0) + CLOSER = partial-final SNA (pawn-CDO archetype) + 9-bit A1 + six component blocks, ch77 seqs from `NextReliableChSeq`; r111d delta: SNA archetype = `BaseCharacter` at our echo-registered id 0x51A9E2C701D0F102|0|0 (the INIT class-registration trio is now LOAD-BEARING) + ground coords (2 km mitigation retired); PASS = NO entity beside the avatar + `SerializeNewActor END` on Channel: 77 says `BaseCharacter_*` + zero `Unresolved Archetype`/`Failed to load path name`; PASS still = world entry + ZERO NetChecksumMismatch/ReadContentBlockPayload/BunchIsError/ConnectionLost + the server marker line, error profile = baseline; bisect order pinned in the runbook; NEVER `AOC_SEND_ABILITY_REPLY`); r111l section = FILETIME LADDER (env-only, no client tooling) |
| r109 trace runbook (BUNDLE A: the record-header law + NodeAudio guid dump) — **CLOSED r110: BOTH SESSIONS RUN; LAW CRACKED OFFLINE (unique tiling, no third trace)** | `docs/RUNBOOK-trace-bundle-A.md` (run 1: the CONTROL pair parsed CLEAN = bunch form PROVEN + the wsWar gate bug found+fixed; re-run r109c: both bunches on the wire, client died at the generative bunch as modeled, but the dd64 Pos/N/Err expressions printed ??? (x64dbg h-suffix/qword: style unsupported — future dd64s use the CSV-proven {d:...[reg+0x..]} forms only). The law landed offline: record = [0][1][SIP N][7-bit handle][SIP paramBits][params], N = 7+sipBytes(paramBits)*8+paramBits, anchors 656/816; shipped r110. VALIDATION RUN PASSED 2026-11-29 (ONLY _WAR=1: world entry good, WarDisplayData property-cmds registered, zero fatal lines) -> _WAR FLIPPED DEFAULT ON r110b; NodeAudio left a ch14 streaming-depth question (backlog)) |

## Evidence (cited by canonical docs / AGENTS.md)

| File | Cited by |
|------|----------|
| `evidence/T2.5_content_block_region.md` | AGENTS.md, `wire/V3_Spawn_Wire_Format.md` |
| `evidence/2026-08-23_postSNA_trace.md` | `wire/ReplicationGrammar.md` §3 (post-SNA grammar re-sync, P5b) |
| `evidence/replay_alignment_T2.md` | AGENTS.md (PacketId alignment) |
| `evidence/v3_block_dump.md` | AGENTS.md (V3 per-block dump findings) |
| `evidence/OnlineSession_Live.xml`, `evidence/PlayerController_Live.xml` | Live-capture exports (pre-replay-pipeline era) |
| `evidence/FIXTURES.md` | Manifest of the tracked `.bin` capture fixtures (56 files across 3 `Resources/` dirs) |
| `ida/sub_*.txt` | IDA decompile dumps (5 functions) |

## Reference

| File | Purpose |
|------|---------|
| `reference/client_log_categories.txt` | AOC.log NDJSON log category reference |
| `reference/fname_dictionary.json` | FNamePool dictionary — 851,279 unique FNames (flat `{index: name}`), bidirectional resolve table consumed by `Aoc.Protocol.Wire.FNameResolver` |

## Archive (read-only) — 35 files, byte-identical

Every file under `archive/`, with its disposition:

- `archive/INFO - V3 [1][0] Block Format.md` — historical IDA notes; **live grammar is
  owned by `wire/ReplicationGrammar.md`** (archive is read-only history and does not own
  current facts). Its vtable-slot numbering predates the 2026-08-24 byte-offset correction.
- `archive/Active_Plans.md` — former consolidated plans; §3 V3 spec content is superseded
  by `wire/ReplicationGrammar.md`; §6 x64dbg procedures still cited by
  `RUNBOOK-live-client.md`; open items live in `STATUS.md`.
- `archive/SMOKE - M7 Proof-of-Loop Runbook.md` — consolidated into
  `RUNBOOK-live-client.md` (2026-08-13).
- `archive/PLAN - Grammar Allignment.md` — Phases A–E; executed/superseded by
  `wire/ReplicationGrammar.md` + `STATUS.md`.
- `archive/PLAN - Payload Verification.md` — merged history (verification approach now in
  `wire/ReplicationGrammar.md`).
- `archive/PLAN - Client Message Ack Handling.md` — M5 ACK plan; merged history
  (implemented; gates in `STATUS.md`).
- `archive/Plan - Fix PC Spawn ContentBlock.md` — PC ContentBlock fix plan; merged history.
- `archive/pc-spawn-resolution-plan.md` — PC spawn resolution plan; merged history
  (state in `STATUS.md`).
- `archive/Phase1_Schema_Extraction.md`, `archive/Phase1_Schema_Extraction.json` — Phase 1
  schema extraction (notes + data); superseded by `schema/`.
- `archive/phase1_block_format_spec.md` — Phase 1 block-format spec; superseded by
  `wire/ReplicationGrammar.md` §2.
- `archive/Phase3_V3_ContentBlock_Grammar.md` — Phase 3 content-block grammar notes;
  findings in `wire/ReplicationGrammar.md` §2.
- `archive/PhaseA_V3_Start_Offset_Confirmed.md` — the 4140-offset confirmation (findings
  now in `wire/ReplicationGrammar.md` §3).
- `archive/PhaseB_NetProperties_Extraction.md` — 6a-era extraction; canonical schema is
  `schema/PhaseB_Schema_Extraction_AoCPlayerController.md`.
- `archive/IDA_PostV3_Transition.md` — IDA notes on the V3 → post-V3 transition boundary;
  pre-consolidation (findings in `wire/ReplicationGrammar.md` §3).
- `archive/v3_grammar_from_binary.md` — pre-consolidation IDA working notes on V3 content-block
  grammar (function table, block-type pseudocode, C# generator divergence); all findings
  absorbed into `wire/ReplicationGrammar.md` §2 and `wire/V3_Spawn_Wire_Format.md`.
- `archive/INFO - Offsets.md` — ASLR session-dependent VAs; only RVAs stable. Superseded
  by `ida/IDA_Functions_And_Offsets.md`.
- `archive/INFO - GAME-PACKET-STRUCTURE.md` — pre-consolidation outer packet structure
  notes (superseded by `wire/Game_Packet_Wire_Format.md`).
- `archive/INFO - Packet Structure Oracle.md` — pre-consolidation oracle/fixture notes
  (superseded by `wire/Game_Packet_Wire_Format.md`).
- `archive/INFO - Payload Content Divergence.md` — payload-divergence case notes
  (pre-consolidation; findings in `wire/ReplicationGrammar.md`).
- `archive/INFO - Player Spawning.md` — pre-V3 spawn analysis (superseded by
  `wire/V3_Spawn_Wire_Format.md` + `wire/ReplicationGrammar.md`).
- `archive/INFO - Spawn v3.md` — early V3 spawn analysis (superseded by
  `wire/V3_Spawn_Wire_Format.md`).
- `archive/INFO - Possession Wire Format.md` — pre-consolidation Possession/NameUpdate
  notes (grammar in `wire/ReplicationGrammar.md` §6).
- `archive/INFO - V3 Block Payload Reference.md` — V3 payload reference table
  (superseded by `wire/ReplicationGrammar.md` §2).
- `archive/INFO - Resources.md` — resource/inventory notes (outside spawn scope).
- `archive/INFO - pc_v3_blocks.json`, `archive/INFO - pc_v3_fields.json` — PC V3 capture
  data dumps accompanying the `INFO -` analyses.
- `archive/audit-2026-08.md` — pre-reorg doc-conflict audit (2026-08-13); findings resolved
  in the canonical docs (its C1–C3 regression guards are now enforced by `Aoc.DocTests`).
- `archive/_INDEX.md` — this file's predecessor (archived 2026-08-13).
- `archive/PLAN - Emit Character Appearance.md` — CLOSED-SUPERSEDED (2026-11-27): appearance emission shipped 100% generatively (component window r97b + store morph struct r104d + region-955 wrapper r105b); historical plan.
- `archive/PLAN - Generative Emission Conversion.md` — CLOSED (r106, 2026-11-21): the G0–G5 de-splice program shipped complete (default-path emitted-captured ZERO; rollback machinery DELETED; certified by `CaptureCertificationTests`).
- `archive/PLAN - Gameplay Reply ch77.md` — CLOSED (r120, 2026-12-08): G2-4 DONE, `AOC_CH77_GENERATIVE` default ON after the r119 live PASS.
- `archive/PLAN - World-State Fidelity.md` — COMPLETE (r110b, 2026-11-29): node summaries + zero-war/org answers both default ON.
- `archive/PLAN - Realm Environment Watermark Review.md` — CLOSED (r129, 2026-12-14): NDA watermark eliminated by the release-shaped `RealmWorldId.Default`; env-var gates deleted.
- `archive/STATUS-round-log-r131.md` — retired STATUS round log (archived 2026-12-16): dated Updated banners, round logs (2026-08-24 -> r131; r24–r111n), closed/resolved open-item rows, Resolved (recent), and pre-2026-12-16 Test status history, all verbatim; current state is owned by `STATUS.md`.

## Conventions (binding — enforced by `Aoc.DocTests`)

1. **Every canonical doc** starts with a status header:
   `> **Status:** CONFIRMED|RESOLVED (date) · **Evidence:** …`
2. **Supersession rule:** when a claim is overturned, the old claim moves to a
   `## Superseded` section **in the same file** with a one-line reason and date.
   No stacked correction banners across files.
3. **One owner per fact.** If two docs state the same fact, one is the owner and the
   other links to it. `STATUS.md` is the owner of "current state" (what works / what's open).
4. **Facts about the wire must match code.** The tie-break order is:
   code constants → latest dated evidence → IDA decompile → older walker output.
5. **Dangling references are a build failure** — DocTests resolves every backticked
   repo-relative path in docs.
