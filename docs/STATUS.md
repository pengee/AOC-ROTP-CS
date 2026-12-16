# STATUS — Current State

> **The one current-state page.** If a fact about "where we are" exists in AGENTS.md or a
> wire doc, this page is its owner. Every claim carries a date. When something changes,
> update this file (and the owning canonical doc) in the same commit — that's the
> keep-current contract.
>

> **Updated:** 2026-12-16 (repo/doc hygiene checkpoint; last game round r131 2026-12-15) — current state below; dated round history through r131 is VERBATIM in `archive/STATUS-round-log-r131.md`. Latest: r129 live partial pass (identity wire lands; body = client ord-4 record) -> r130 client body law CLOSED -> r131 ORD-4 row census CLOSED (every shipped sec15 row has a KaeM-or-broken cell0; non-Kaelar-male bodies are unreachable from server-emitted data on this build — pivot: identity + gameplay on the KaeM body; `AOC_BCI_IDENTITY` / `AOC_BCI_IDENTITY_WORLD` default OFF; `RaceGenderOrd4` stays EMPTY).

## End-to-end state

Current default-path picture (r107p, 2026-11-27 - supersedes the r106 framing;
the round log below carries the full arc):

- Full flow reaches in-game and STAYS there: launcher REST login (5000) -> tether UDP (19021) ->
  gRPC (5001) -> `GetWorlds`/`GetCharacters`/`Play` -> UDP handshake (7229) -> spawn route
  (PC ch3 + pawn ch4 + PS ch5 + possession, all synthetic) -> the ch19 chain + the ch3 windows +
  the ch6 GameState window -> in-world: correct model, live stats, the configured UI nametag,
  the action bar. EVERY region is generative on the default path and the EMITTED-captured total reads ZERO (r105b proved the ch19 region-955 wrapper live; G5/r106 DELETED every replay rollback - the production assembly holds NO captured bytes: the probes live only in src/Aoc.GameServer.Tests/Oracle/ as reader-side oracles): the ch6 GameState window flipped
  engine-head generative r99b; the ch3 post-init registry continuation ships as the sparse-omit
  + generative actionbar law-form trailer r102b; the pawn deltas sparse-omit r101b; the r108 world-state
  fidelity layer: the generative ch3 NODE summaries are DEFAULT ON since r108c (r108b LIVE PASS - the client
  registers the NodeSummary property-cmd tree, error profile = baseline; AOC_WORLD_STATE_FIDELITY=0 kills);
  the ch19 zero-war/zero-org records ride the CRACKED r110 record law ([0][1][SIP N][7-bit handle][SIP
  paramBits][params], N computed - the old artifact 17-bit headers were the r108 FATAL) and are DEFAULT ON
  since r110b (r110 VALIDATION LIVE PASSED 2026-11-29: world entry good, the client registers the
  WarDisplayData property-cmd tree, zero fatal lines; AOC_WORLD_STATE_FIDELITY_WAR=0 kills); the ch19
  972-983 component window closed all eleven regions r97b; the camera h50 law-form converted
  bit-identically r103. The ch19 morph block rides the generative M1 struct by DEFAULT (r104d;
  r104c LIVE PASSED 2026-11-20 - ch19 29,638b completed, zero errors; the SYNTH_MORPH gate and
  its rollback retired at G5 (r106)). THE 3D PAWN
  NAMETAG SHOWS THE CHARACTER NAME (r107p LIVE PASSED 2026-11-27: the r107n/r107o traces
  root-caused 'Player' as a STALE PAINT - the tag record IS the replicated BaseCharacterInfo
  (@pawn+0x7C8, display FString +0x130) and the nameplate paints at actor-creation binds, so the
  name now rides the ch3 spawn-route BCI block as a visit-8 walk chain, DEFAULT ON, kill-switch
  AOC_BCI_NAME=0; see the closed program row).
- Ability presses: the ch77/server reply = the GENERATIVE actionbar law-form (RPC handle 213,
  [has][u16 5][5x495b][ReturnValue]) live-proven castable and DEFAULT ON since r102b (the r63
  era's captured-reply DEFAULT OFF is retired).
- Characters persist across reloads (SQLite store); the per-character appearance rides the
  store's CustomizationJson through the rung-3 mapper + the M1 generative struct writer (DEFAULT ON since r104d; a json-less row falls back to the SPARSE generative default model = the client's own template face - the rung-2 genuine-bits slice retired at G5).
- The generated-vs-captured scoreboard prints per session: `[Provenance] <region>: ...` lines
  + the ratchet (`ConversionLedger.BaselineDefaultPathDebtBits` = ZERO since G5/r106 - the closed form: `CaptureCertificationTests` pins the production assembly to NO capture arrays and NO decoder blobs, forever).


**r122-r131 snapshot (2026-12-16):** the emission stack is archetype-parameterized behind
gates (`AOC_ARCHETYPE_DRIVE`, catalog-derived `ArchetypeProfile`; keyed-header ability catalog
extracted + one-shot import; `AOC_CH77_COOLDOWN_FROM_CATALOG` OFF — 8 s is the character
GlobalCoolDown), and the BCI identity carrier is implemented for ch3 (`AOC_BCI_IDENTITY`: race
4b/handle-10 + gender 2b/handle-11) and the pawn's ch19 wrapper block 1
(`AOC_BCI_IDENTITY_WORLD`), both default OFF. The r129-r131 body dig closed the offline lever:
the world-pawn body is `AsyncInit(ord-4 record, mirror cell)` with a fixed switch (the mirror
bytes @0x782/0x783 are server-family-only, no client writer); the two-boot `AOC_ORD4_OVERRIDE`
census returned KaeM on row 0 and degenerate on row 2 — non-Kaelar-male bodies are unreachable
from server-emitted data on this build. The realm-environment watermark is fixed server-side by
the release-shaped `RealmWorldId.Default` (`AOC_REALM_ENVIRONMENT` / `AOC_WORLD_ID_PROD_SHAPE`
deleted; store rows re-keyed on first start). Offline Deciphering Program remains ACTIVE (W1/W4
done, W5 shipped gate-OFF, W6 batched confirmation owed by user); Archetype-Driven Emission
remains ACTIVE (Mage rerun owed by user).

## Open items (dated)

| Item | Since | Owner doc | Status |
|------|-------|-----------|--------|
| Chat novel-message emission + live render gate (M3 follow-on): mapping `field0`/`field1`/`field2` + 3/11-bit gap + 26-bit `0x32` tail for an arbitrary message (vs the GameSystemsPlugin SDK header `FClientSendChatData`), and the real-client chat render gate | 2026-08-15 | `wire/Chat_Wire_Format.md` §7 | **DEFERRED** — M3 closed on byte-fidelity only; writer is reader-inverse (round-trips decoded capture values), not a from-scratch encoder |
| V3 → post-V3 boundary rule (no explicit terminator; hand-off after actor-root block) not formally proven for all actor types | 2026-08-12 | `wire/ReplicationGrammar.md` §3 | Open — IDA trace of `sub_3F2F820`→`ReceiveProperties_r` pending for Pawn/PlayerState |
| Post-V3 root property substream: handle maps for PC/Pawn/PlayerState not extracted from `Z_Construct_UClass_*` (symbols stripped; using SDK headers) | 2026-08-12 | `wire/ReplicationGrammar.md` §5, `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | Partial — **PC: handle map derived from the genuine capture decode and a working synthetic emit now exists** (`PcV3BlockGenerator.Build`, 2026-08-18): emits `NetDormancy(13)=114` + `bAlwaysRelevant(12)=True` via the OPEN no-SIP grammar; `SpawnLocation(17)` and NetGUID/struct root props (PlayerState/Pawn/CaravanLaunchNode 14/15/20) are deferred (partial root stream is valid). **Pawn derived** (`APlayerPawnSchema.cs` + `PhaseB_Schema_Extraction_APlayerPawn.md`, 2026-08-14, 31 root props base-first AActor→APawn→ACharacter→ABaseCharacter) — but note the pawn *spawn* carries no post-V3 stream (§3.3), so the root map is only testable against future delta captures; **PlayerState emitter RESOLVED 2026-08-18** (synthetic `PlayerStateV3BlockGenerator`, no captured bytes). The 2026-08-15 a.m. claim "72-bit ObjectRefCodec byte-exact vs ch78 PlayerState ref" is **superseded** (misparse; codec kept as round-trip unit only). **[H-FIX 2026-11-27] the PawnSpawnTemplate claim is SUPERSEDED**: P2 completed 2026-08-18 and the template moved to `src/Aoc.GameServer.Tests/Oracle/` at G5 (r106) - production embeds NO captured blobs (`CaptureCertificationTests` pins it). |
| Pawn post-V3 end-to-end validation (M2 follow-on): full **delta-bunch** BitDiff first-diff-bit = −1 + V3→post-V3 boundary proof via IDA trace `sub_3F2F820→ReceiveProperties_r` (actor-root decode on pawn/PS capture) | 2026-08-15 | `wire/ReplicationGrammar.md` §5/§7 | **RESCOPED 2026-08-15 p.m.** — the *spawn* side of this row is CLOSED: pawn spawn BitDiff `Passed=true` (FirstDiffBit −1, 619 B) on ch78+94+111 (`PawnSpawnBitDiffTests`) with GUID-remap + export-stripped frame alignment (preconditions (c)+(d) done). The earlier "72-bit ref / post-V3 stream" mechanism claim was a misparse (superseded in ReplicationGrammar). Remaining gated parts: (a) IDA session (0 open), (b) a **delta** capture byte file (none exists), (e) delta-bunch distinction. |
| `SpawnTailResidualBits` (127) / `CloseReason` / `LocationMaxBits` are capture-derived, not first-principles | 2026-08-09 | `wire/ReplicationGrammar.md` §1.2 | **Partial — the live synthetic PC path (`PcV3BlockGenerator.Build`) emits NO captured residual; since 2026-08-24 (evening) it writes the genuine-proven `PostTransformTailBits` (40 zero bits, PC-only) after the transform.** The shared `ActorBuilder.WriteSerializeNewActor` still calls `SpawnHeaderWriter.WriteSpawnTailResidual` (127 captured bits) on the **legacy captured-replay** paths only (`BuildPcSpawnFromCaptured` / `BuildPawnSpawnFromCaptured`); those are the byte-faithful replay mode, not the synthetic run path. **ELIGIBLE FOR RETIREMENT** now that P2 (2026-08-18 p.m.) landed the synthetic pawn — no captured-byte writer must survive on the run path; retirement is a cleanup step (low priority). |
| NetGUID export interaction with V3 blocks: SIP-peek/rewind discriminator retained as heuristic | 2026-08-04 | `wire/ReplicationGrammar.md` §4 (open items) | Open |
| Full-replay oracle parity: MALFORMED count + channel parity vs 362, `actor_class_path` resolution + named-property decode | Phase 3 | `wire/ReplicationGrammar.md` (full-replay section) | **RESOLVED 2026-08-27** — `actor_class_path` resolved for 48/373 channels (see 2026-08-25 entry). **NPC/PlayerState repindex extraction DONE 2026-08-27:** `NpcSchema.Build()` and `PcSchema.BuildPlayerState` (now delegating to `PlayerStateSchema.Build`) carry base-first handle maps built from `Debugging/aoccharacter_repindex_map.json` (205 leaf props, handles 32–236) and `Debugging/aocplayerstate_repindex_map.json` (210 leaf props, handles 25–234); the base chain is verified against `APlayerPawnSchema`/`Engine_classes.hpp` (NPC: AActor14+APawn3+ACharacter11+ABaseCharacter3 = 31 → leaf starts 32; PS: AActor14+AInfo0+APlayerState10 = 24 → leaf starts 25). **Result:** 30/47 NPC+PS channels now decode named properties (was 0 — pure command-tree); PC ch3 unchanged at 46 named; total named-prop coverage 2→31 channels. Base props decode correctly (e.g. `bHidden=0`); leaf component refs mapped to the fixed-width 128-bit `NetGUID`. **REMAINING GAP (type accuracy):** leaf-prop TYPES are name-derived — the SDK dump available here lacks the `AoCCharacter`/`AoCPlayerState` class headers, so leaf VALUE decode is partial/best-effort and the stream desyncs after the first mis-typed leaf prop. Full semantic leaf decode needs IDA `.rdata` `PropPointers` type recovery (scaffold: `Debugging/ida_recover_pc_repindex.py`). `numGuids > 4096` bound added earlier to `DecodeActorClassPath` kills a fatal infinite loop on mis-framed open bunches. |
| vtable[832] / GlobalGMCommands "SubObj: Null" root cause | 2026-08-03 | `ida/TRACE - ReadSubObject Registration.md` §7 | Untraced |
| Movement replication beyond spawn needs live-client `NetTraffic` iteration | 2026-08-09 | `wire/CS_Gameplay_Wire_Format.md` | Open — C→S **SULV** grammar now decoded + BitDiff-verified (2026-08-17); C→S **ServerMove** emitter added but its wire layout is heuristic-derived and its `BitDiff` oracle is deferred pending a movement capture (still needs a live-client `NetTraffic` iteration for the full movement stream) |
| **M4 live no-fail re-test (GoodMove + SULV ACK):** emit bytes first-principles BitDiff-verified 2026-08-16, but the real `AOCClient.exe` accepting the ack without fail is **unconfirmed** — needs a live run per `docs/RUNBOOK-live-client.md` (gated by `AOC_SEND_ACK_GOODMOVE` / `AOC_SEND_SULV_ACK`). GoodMove `funcId 0x0aa846e9` is UNVALIDATED vs the real server (C++ RE disclaims it). | 2026-08-16 | `wire/Ack_Wire_Format.md` | **r122 INSTRUMENTED** - one-shot [ACK] markers at the FIRST emission of each path (GoodMove + SULV, both drain sites); short gated segment (both ack gates =1) in the next live session: marker + ZERO client fail lines afterwards = ACCEPT -> flip decision. r122b: the 2026-12-09 marker silence is EXPLAINED - the scanner only knew the 230-bit standing form, walking moves were invisible; detection widened to the packed grammar LIVE-REJECTED 2026-12-09 (r122b run A, gates ON): the grammar detection WORKED (fired on the client's first ch19 ServerMovePacked RPC) and emitted - the client then parsed our raw 68-bit funcId bunch AS A PAWN CONTENT BLOCK: garbage NetGUID 5703416746055700922 -> ReadContentBlockHeader FAILED -> ContentBlockHeaderObjFail -> ConnectionLost (ClientLogs/AOC.log 20:18:24.902Z). The r50 bunch-content law strikes again: EVERY payload on an open actor channel must be a content-block stream. funcId 0x0aa846e9 + the raw-bunch form (Ack_Wire_Format.md's own UNVALIDATED warning) are DEAD. SDK truth: ACharacter::ClientAckGoodMove(float Timestamp) is a NET RPC. M4b RESOLVED 2026-12-09 (same session, after run A): the GENUINE ack stream IS in the fixture - 4,189 UNRELIABLE ch19 bunches of exactly 68 payload bits, world entry (17.2 s) to capture end (918 s), median gap 228 ms = NetworkMinTimeBetweenClientAckGoodMoves; missed for a year because no scan looked for that shape. FIELD LAW (offline brute-force of all samples + IDA sub_3F2DC60 ReadPropertyChangeHeader / sub_3F33E80 RPC dispatch): [0][1] bIsActor block (NO guid), SIP 58 NumPayloadBits, 8-bit bounded-SerializeInt handle 35 (first range-node Max=256 - the unique width that consumes the stream) = PlayerPawn_C flat netcache index 35 = ClientAckGoodMove(float), SIP 42 param bits, CONSTANT 10-bit param framing 0x285, then the raw f32 = the client's OWN move timestamp (seconds since (re)possession; the same bits ServerMovePacked carries at [59,91)). The "0x15508DD2 constant" first-pass reading = the [0][1]+SIP preamble misread as a u32; funcId 0x0aa846e9 exists NOWHERE in the exe (byte-scanned). Builder REWRITTEN to the genuine law + policy copy of the fixture: ONE ack per 228 ms window, latest move ts only, only after WorldBootstrapComplete. Pins: ClientAckGoodMoveTests.Reencodes_Genuine_Fixture_Sample_BitIdentically (2 real samples, byte-for-byte); AckBitDiffTests GoodMove case RETIRED (fixture pin supersedes the C++-RE self-diff; its "no S>C ACK capture exists" premise was wrong). RERUN C LIVE PASSED 2026-12-09 (user run, stamp r122b (M4b), gate ON, ~30 s walk): one [ACK] GOODMOVE marker, echoed ts=0.473 s, client stayed in-world, profile = baseline - the GENUINE ack law is CONFIRMED on the wire. Gate stays DEFAULT OFF until the user's flip word, keeping the position-authority path the user asked for (ClientAdjustPosition correction = same envelope, wider params - post-r122 item; SULV ack still unvalidated live). |
| **Stage 6 v3 client-trace re-capture** (user x64dbg session): produce an identity-bearing trace so the per-bunch join oracles (HdrTotal==DeclaredBDB, block-start seq delta, export-span, SNA-span, CheckSeq) are validated against a REAL trace — the pipeline is currently exercised on the sample fixture only | 2026-09-06 | `RUNBOOK-trace-capture.md`, `Debugging/x64_breakpoints.csv` | Open — procedure is fully prepared (14-BP set generated by `Tools/x64dbg/gen_bp_setup.py` → `scriptcmd 0 Debugging\x64_bp_setup_v3.txt`, module-relative, no rebase); v2 trace baseline (91.4% block-seq exact / 43.9% not observed) stays reproducible via the v2 fallback mode until the new trace lands |

## Test status (single home for counts)

Verified on this box:

- **2026-12-16 (checkpoint C1-C8, r121b-r131):** `Aoc.GameServer.Tests` **795 passed / 5 skipped / 0 failed** (800 total; TempVek scratch test removed) + `Aoc.Store.Tests` **11/11** + `Aoc.Services.Tests` **47/47** + `Aoc.Protocol.Tests` **154/154** + `Aoc.Tether.Tests` **19/19** + `Aoc.DocTests` **11/11** (the gate-ledger guard added). Known live-only: `Aoc.Server.Tests.ClearTextGrpcTests` (needs live :5001).
- **Per-round test counts (r63-r131)** are in `archive/STATUS-round-log-r131.md`.

## Env-var gates (single owner)

| Var | Default | Effect |
|-----|---------|--------|
| `AOC_SPAWN_MINIMAL` | unset | unset/default = the 4 proven bunches {PC, Pawn, PlayerState, Possession} (the live-accepted set); `=1` ADDS NameUpdate (the full 5-bunch sequence) ? doc/code inversion fixed 2026-09-28 |
| `AOC_SPAWN_NPC` | unset | 6a proof-of-loop: spawn ONE NPC at the fixture ground-truth location |
| `AOC_SEND_WORLD_STREAMING` | **on** (2026-10-01, S2) | after the spawn burst, open the world-streaming channel ch14 with the capture's pkt#62 open bunch (partial-initial actor-open, pme=1, EName[102]) carrying the 7-entry export section (Goblin CDO pair, map chain, `_Generated_` sub-level chain, 4 AoC components of actor 0x92610) - BitDiff byte-exact vs capture (`WorldStreamingEmitterTests`). THE streaming gate; `=0` disables |
| `AOC_SEND_ACK_GOODMOVE` | off | reply to client ServerMove acks (M4). REBUILT r122b-M4b to the GENUINE fixture law (ch19 unreliable, [0][1][SIP58][handle35][SIP42][const 0x285 10b][f32 echo of the client move ts]; ClientAckGoodMoveBuilder.WritePayload + bit-exact fixture pins) with fixture policy (one ack per 228 ms, latest ts, post-bootstrap). r122 [ACK] marker prints the echoed float. The old 0x0aa846e9 raw form is DEAD (run A live-rejection, 2026-12-09). RERUN C LIVE PASSED 2026-12-09 (echoed ts=0.473 s, ~30 s walk, client stays in-world); flipping default ON awaits the user's word |
| `AOC_SEND_SULV_ACK` | **off** (flipped 2026-09-30) | ack level-visibility (SULV) changes (M4). The C++-RE-derived bunch is NOT parseable by the live client on the PC's ch3 actor channel (first live delivery = instant disconnect); the July capture then showed the real server barely uses ch3-reliable during streaming. Set `=1` to experiment. BitDiff-verified 2026-08-16 (`AckBitDiffTests.Sulv_AckBitDiff_Passed`) |
| `AOC_ARCHETYPE_DRIVE` | **off** (r122) | select a catalog-derived ArchetypeProfile instead of the pinned Bard (KnownAbilities walk + guessed bar); OFF = byte-identical Bard baseline; unresolvable classKey keeps Bard + loud line (r122b known-count fix, r122c fragment-role fix, r122f profile-at-spawn; the r122g-r122l identity/body dig closed via `AOC_ORD4_OVERRIDE` + client-local identity - see STATUS r122g-l + `archive/PLAN - Archetype-Driven Emission.md`) |
| `AOC_ORD4_OVERRIDE` | unset (r122g) | hex u64; forces every morph block's ord-4 SharedAppearanceInfoId (base-body selector). Precedence OVERRIDE > RaceGenderOrd4 table > captured constant 0x5429E4D51CE60000 (unset = byte-identical r122f). [Sequencer] ORD4 line names the source. r131 census CLOSED the data lever (row0 = KaeM genuine KAELAR row, row2 = degenerate; RaceGenderOrd4 stays EMPTY - do NOT fill it). See `Debugging/ord4_reader_runbook.md` |
| `AOC_FORCE_CLASSKEY` | unset (r122) | test override for the profile classKey (Bard/Cleric/Fighter/Mage/Ranger/Rogue/Summoner/Tank); without it the XClient wire archetype id (17747 + enum) selects. r122d/e: with DRIVE ON it ALSO drives the GetCharacters RECORD responses - field-5 archetype AND the creation-payload embedded "class" text (r122e: the client's true identity carrier; response-only, store records untouched) |
| `AOC_CH77_COOLDOWN_FROM_CATALOG` | **off** (r121) | Generic Ability Catalog cooldown seam: per-cast sweep duration + extended bar-trigger set come from the catalog (precedence EXPLICIT `AOC_CH77_COOLDOWN_SECONDS` > catalog > 8 s default). The exported catalog ships cooldown bases NULL (r121 D2 + r122 attribution resolved: no per-ability seconds are claimed; 8 s = character GlobalCoolDown), so gate ON resolves to knob/default; off = byte-identical baseline |
| `AOC_DUMP_CS` | off | dump first 30 post-handshake C→S packets to `Debugging/output/cs_capture_<ts>.log` |
| `AOC_SPAWN_V3_DUMP` / `AOC_SPAWN_V3_JSON` / `AOC_SPAWN_V3_DUMP_FILE` | off | V3 per-block dump pipeline (CSV/JSON) |
| `AOC_SPAWN_V3_VERBATIM` | **removed** | *Retired 2026-08-18* — the PC spawn no longer splices captured V3 bytes; `PcV3BlockGenerator.Build` is fully synthetic. The `verbatimCapturePath` splice is gone too; the `SPAWN_REPLAY` ARG itself stays alive (its own row below) - it replays the whole captured stream instead of splicing V3 bytes into the synthetic path. |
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
| `AOC_SEND_PC_INIT_CHAIN` | **on** | the PC ch3 open-window init-chain follow-up bunches (rounds 32+36+42) |
| `AOC_SEND_PC_ROOT_STATE` | **on** | the ch3 open's actor-root block carries the synthetic 345-bit root state (Phase A) |
| `AOC_SEND_PC_LOGIN_RESPONSES` | **on** | the Phase-D login-response cluster: voice pair (h70/h27) + SetTime + Restart/Camera - ALL generative since G5 (the h69 blob DELETED at r106; camera FName law-form r103) |
| `AOC_SEND_GAMESTATE_CHAIN` | **on** | the ch6 GameState join window (the r23 begin-play fix) - generative engine-head walk chain since r99b (the captured window deleted at G5) |
| `AOC_SEND_PC_POSTINIT` | **on** | the ch3 post-init stream = generative storage trio + the r102 actionbar law-form trailer (the 168,668b replay + the registry continuation deleted at G5) |
| `AOC_SEND_PAWN_POSTINIT` | **on** | the ch19 984-986 pawn post-init deltas (round 29/33) the r101 SPARSE-OMIT law: ZERO bunches by default (985 was a byte-exact dup of the generative 971 push; the replay deleted at G5) |
| `AOC_SEND_PLAYER_CONFIG` | **on** | the two ch3 config windows (round 34), fully generative since r72b (the 50,113b replay deleted at G5) |
| `AOC_SEND_APPEARANCE_CHAIN` | **on** | the ch19 appearance chain (region 955 + tail 959-983) - generative end-to-end since r105b (region wrapper + component window + sparse-omit tail); all replays deleted at G5 |
| `AOC_SEND_ARCHETYPE_WARMUP` | **on** | the r46 exports-only ch3 warm-up bunch (the WARM-UP LAW: first eager static-asset reference rides a recoverable plain reliable) |
| `AOC_CH77_FULL_CLOSER` | off | =1 restores the verbatim 6,905-bit ch77 closer (r62 diagnostics; direct env read). OUT OF PRODUCTION since G5 - the replay lives only in the test oracle |
| `AOC_APPEARANCE_FROM_STORE` | **ON (r104d)** | FLIPPED DEFAULT ON (r104c live-proven): the selected character's store CustomizationJson drives the morph synthesis through the mapper (GenerativeStruct, FName number mapping, helmet/cape + presetGuid-0 skipped); rows without json fall back to the SPARSE generative default model (the rung-2 slice retired at G5) |
| `AOC_BCI_NAME` | **ON (r107p)** | the ch3 spawn-route BaseCharacterInfo block carries the CharacterName visit-8 walk chain (the stale-paint fix, live-proven 2026-11-27); `=0` restores the byte-identical SIP(0) empty-interior stream |
| `AOC_BCI_IDENTITY` | **off** (r122h) | extends the r107p ch3 BaseCharacterInfo chain with **Race (4b, handle 10) + Gender (2b, handle 11)** - UCharacterInfo's Net+RepNotify identity props (THE race carrier, r122h; ordinals derived r122j; B10 split r122k proved the 4b/2b consume zero-error). Handles re-targetable via AOC_BCI_RACE_ORD / AOC_BCI_GENDER_ORD; values from the store row's CustomizationJson; unresolved row = name-only; off = byte-identical r107p. Needs AOC_BCI_NAME (default ON) |
| `AOC_BCI_IDENTITY_WORLD` | **off** (r123) | W5 world carrier (requires AOC_BCI_IDENTITY armed + resolved values): the SAME `[SIP raceOrdinal + 4b][SIP genderOrdinal + 2b]` entries ALSO ride the pawn's bound ch19 region-955 BCI block (Ch19WrapperEmitter block 1 between name and breathing - the appearance-component construction-time seed reads them). Gate OFF = bit-identical (W1 capture-form probe test green); gate ON pinned by `WorldBciIdentityTests` x5 (chain walk + exact delta + untouched suffix + knob A/B + 10-block walk). W6 discriminator = a post-world-entry `found for MeshSet: VekF` log line (live owed, user) |
| `AOC_BCI_RACE_ORD` / `AOC_BCI_GENDER_ORD` | **10 / 11 (r122j)** | the two BaseCharacterInfo walk handles the identity entries ride (ascending, both > 8). DERIVED THREE WAYS: v81b Name=8 + B8 client-named handle 9 = CreatureOwnerName + ObjectDump zero-gap table 130->140->150->151. Knobs stay for future A/Bs; Identity_Ordinal_Knobs proves a retype changes only the two SIP fields |
| `AOC_FNAME_DICTIONARY` | auto | path to fname_dictionary.json (FName index<->name; exe dir -> docs/reference fallbacks) |
| `SPAWN_REPLAY` | off | arm the FULL captured-stream replay: loads `Resources/replay_data.bin` (the exe's Resources dir, then CWD) ONCE at host start, patches the handshake cookie with the captured `initial_seq` (StatelessConnect InReliableBase), and replays the whole S->C stream per session. The synthetic path stays the default; pairs with `AOC_DECODE_REPLAY` |
| `AOC_DECODE_REPLAY` | off | with `SPAWN_REPLAY` armed: decode the entire loaded replay into the resolved-name transcript `Debugging/output/replay_full.json` on a background task (~3.5 min, off the startup path) so live replay runs self-document |
| `AOC_SEND_TERRAIN` | **on** | the terrain / World-Partition streaming bunches the client's WP loader needs after world entry; `=0` = the A/B baseline |
| `AOC_SEND_NETGUID_ASSIGN` | off | send the standalone NetGuidAssign bunch instead of relying on the inline export entries (the default: the inline exports carry the component classes); experiment-only |
| `AOC_SEND_PAWN_APPEARANCE` | off | P2 (2026-10-05) experiment: append the stably-named appearance sub-objects to the PAWN spawn (the proven run-16 shape). SUPERSEDED by the ch19 appearance chain (`AOC_SEND_APPEARANCE_CHAIN`) |
| `AOC_SEND_PS_LINK` | off | the round-42 PC->PlayerState link entry (handle 13<<1 = 26) in the ch3 wB chain; stays OFF pending the root-blob proof (`PcPostOpenPropertyEmitter`) |
| `AOC_PS_NAME` / `AOC_PS_NAME_ORD` / `AOC_PS_NAME_ORD2` | off / 28 / 0 | r107 PS-name probe: the PS-open [1][1] root chain writing PlayerNamePrivate at visit 28 + the wB PC->PS ref entry at visit 19 (the `_ORD`/`_ORD2` knobs retarget the ordinals so ONE run discriminates the adjacent-FString slots 28/29). **A/B SETTLED (r107o/r107p): the write LANDS but the local nametag ignores it** - superseded by `AOC_BCI_NAME`; the knobs stay parked |
| `AOC_SESSION_STATE` | off | r107c/r107d ICS-side self-name experiment: the player_session_state form carried in the SessionReply/login surfaces (`off` / `raw` / `b64`), resolved AT CALL TIME; consumed in `src/Aoc.Server/Program.cs` + the Auth/Launcher/XClient emulators (the game server never reads it) |
| `AOC_WORLD_STATE_FIDELITY` | **ON** (r108c) | MASTER gate of the r108 world-state fidelity pushes (model B-MINIMAL; the r108b LIVE PASS 2026-11-27: the client registers the NodeSummary property-cmd tree, error profile = baseline); `=0` restores the byte-identical sparse continuation |
| `AOC_WORLD_STATE_FIDELITY_NODES` | **on** (under the master) | the ch3 node-summary bunches (AoCNodeSummary property-cmd registrations 0 -> 11 in the live log) |
| `AOC_WORLD_STATE_FIDELITY_WAR` | **on** (r110b) | the ch19 zero-war/zero-org record pair on the r110 record law (the WarDisplayData property-cmd family registering = the client CONSUMED our records); rides INSIDE the `AOC_SEND_PAWN_POSTINIT` route block, so that route OFF also drops it |
| `AOC_TRACE_WAR_CONTROL` / `AOC_TRACE_WAR_GEN` | unset / unset | r109 Bundle-A trace instruments (`docs/RUNBOOK-trace-bundle-A.md`): CONTROL=PATH rides the GENUINE pd986 record pair on ch19 BEFORE the generative pair so ONE x64dbg session logs a clean genuine read + our re-encode in the same pass (the diff IS the 17-bit header law). DIAGNOSTIC-ONLY replay - production embeds zero captured bytes. GEN=1 is the opt-in generator inside `WorldStateTraceControlTests` |
| `AOC_CH77_GENERATIVE` | **ON** (r120) | the generative ch77 design-actor identity window (open + our six minted component registrations + SNA + A1 + component blocks; ids minted, checksums 0, ZERO captured bits). G2-4 CLOSED r120 after the r119 live PASS; `=0` restores the no-ch77 baseline. (The enum comment still says DEFAULT FALSE - stale; the code default is true) |
| `AOC_CH77_STAT_PULSE` | off | r111g wire diagnostic: re-arm the per-cast stat-effect PULSE (the closer's h6 snapshot pair). RETIRED as a cast recipe in r111g (the pair is session-start stat state, not a cast answer) |
| `AOC_CH77_COOLDOWN_CLOCK` / `AOC_CH77_COOLDOWN_KEY` / `AOC_CH77_COOLDOWN_REMOVE` / `AOC_CH77_COOLDOWN_EPOCH_OFFSET` / `AOC_CH77_COOLDOWN_LADDER` | boot / design-guid / 1 / 0 / r115 table | the r114/r115 cooldown-differential family (CLI args, env fallback; `GameplayCooldownReplyEmitter`): CLOCK = the emission clock flavor (`boot` / `sync` / `epoch` / `filetime` / `epoch_ms` / `filetime_ms` / `filetime_ticks` / `bracket` / `ladder`); KEY=guid forces the runtime-guid CooldownInst key (default = the r113 design-AbilityId priority, live-confirmed by the r113 bracket pair); REMOVE=0 keeps the element resident for x64dbg HW reads; EPOCH_OFFSET = seconds subtracted from the emission clock (retired by r114d - explicit diagnostics only); LADDER = comma-separated backdates overriding the r115 bisect table (round 2 needs NO rebuild) |
| `AOC_SETTIME_PUSH_SECONDS` | off | r118 periodic ClientSetTime: seconds between ch3 h260 re-pushes after world entry (THE GENUINE PUSHES IT REPEATEDLY - the fixture's ch3 tally shows h260 x8; we pushed once at login since Phase D). Each push re-anchors the client's sync clock AND refreshes the bootwall model atomically |
| `AOC_ABILITY_CATALOG_PATH` | content-root `SeedData/abilities.json` | r121b: the extraction artifact for the ONE-SHOT `Aoc.Server import-abilities [path]` command (a positional arg beats it; the server boot NEVER imports - it reads the store's Abilities table and hints when empty). Generator: `Debugging/dbc_export_abilities.py`; absolute or relative (CWD, then AppContext.BaseDirectory) |
| `AOC_PRESET_OVERRIDE` | unset | **DEAD - retirement candidate (r124 W6d live + the W7g body law).** Forced morph-struct `PresetGuid` presence slot (hex u64): the value LANDED (frame 673, zero errors) but the paint ran at frame 670 from CDO defaults - IDA (session 84bbc827) shows the repaint reads ONLY @0x4E0 + the mirror bytes, so @0x690 is the repaint OUTPUT. Diagnostic slot kept inert; deletion ships in the code round the r132 audit parks |
| `AOC_W10_RACE_RPC` / `AOC_W10_SAI2_DELTA` | off / off | **DEAD - retirement candidate (the W10 law + the r130/r131 row census).** The r127 body-lever probes: deliver AAoCPlayerController::ServerSetRace (field-cache h902) as a reliable ch3 bunch post-entry / append the 220-bit SAII repaint-trigger block (walk visit 4 with a CHANGED guid = a real delta = OnRep_SharedAppearanceInfo -> rebuild). NEVER run live: the Server*-RPC receive direction is unresolved and the mirror bytes @0x782/0x783 have no client writer, so no server-emitted input can re-paint the body on this build; deletion ships with `AOC_PRESET_OVERRIDE` |
| `AOC_PLAYERNAME` | unset | r107g (RUN G, PARKED): `Aoc.Launcher` passes -PLAYERNAME=<name> to the client (direct env read) - the client-side self-name experiment, superseded by the r107p BCI name route |
| `AOC_SEND_ABILITY_REPLY` | **removed** | the r58-era captured ch77 ability reply: the PRODUCTION route is DELETED (G5/r106); the enum member survives for arg parsing and the only reader left is the test oracle `src/Aoc.GameServer.Tests/Oracle/Ch77ReplyEmitter.cs`. Never on the default path |
| ~~`AOC_SEND_STAT_ARRAY` / `AOC_STAT_HANDLE`~~ | — | **REMOVED r63 G1a** (the r36b-dead route; stats land via ch77) |
| ~~`AOC_SEND_APPEARANCE_GENUINE`~~ | — | **REMOVED r63 G1a** (v31/v32 trace probe route; AppearanceGenuinePayloadProbe deleted) |

**r129 (2026-12-14):** `AOC_REALM_ENVIRONMENT` and `AOC_WORLD_ID_PROD_SHAPE` were DELETED - the realm name itself is the setting (`RealmWorldId.Default` carries the case-sensitive `release` token; no env gates remain).

**G5 (r106, 2026-11-21): the entire conversion-era generative-gate family is REMOVED** (25
`CommandLineArgs` members - the `AOC_CH19_*_GENERATIVE` window swaps, `AOC_STORAGE_(CH19_)GENERATIVE`,
`AOC_WINDOW_B_GENERATIVE`, `AOC_PC_ROOTS_GENERATIVE`, `AOC_GAMESTATE_GENERATIVE`,
`AOC_PAWN_DELTAS_GENERATIVE`, `AOC_CH3_REGISTRY_GENERATIVE`, `AOC_CH19_WRAPPER_GENERATIVE`,
`AOC_SYNTH_MORPH`, `AOC_PATCH_CHAR_NAME`, `AOC_BIND_RESOURCE_STORAGE`, `AOC_RESOURCE_CLASS_GUID`,
`AOC_DROP_CH19_COMPONENTS`, `AOC_SEND_H69_STATUS`, `AOC_SEND_ABILITY_REPLY`): those paths are
unconditional-generative and the captured bytes they could roll back to now live only in
`src/Aoc.GameServer.Tests/Oracle/`. Everything listed above is a route kill-switch or a diagnostic.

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
