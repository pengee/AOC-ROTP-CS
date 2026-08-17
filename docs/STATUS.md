# STATUS — Current State

> **The one current-state page.** If a fact about "where we are" exists in AGENTS.md or a
> wire doc, this page is its owner. Every claim carries a date. When something changes,
> update this file (and the owning canonical doc) in the same commit — that's the
> keep-current contract.
>
> Updated: 2026-08-17 (C→S gameplay grammar — `ServerUpdateLevelVisibility` decode + first-principles BitDiff over 11 captures; `ServerMove` C→S emitter added, closure deferred; owner doc `wire/CS_Gameplay_Wire_Format.md`)
>
> **Milestone/phase tracking** (current milestone, its Definition-of-Done, what blocks it) lives in
> `plans/PLAN - Roadmap.md`. This page stays the owner of *current state* only; the roadmap is the
> owner of *milestone/phase* (milestone-governance rules in `DOX_AGENTS.md`).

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
| Post-V3 root property substream: handle maps for PC/Pawn/PlayerState not extracted from `Z_Construct_UClass_*` (symbols stripped; using SDK headers) | 2026-08-12 | `wire/ReplicationGrammar.md` §5, `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | Partial — **PC derived** (`AoCPlayerControllerSchema.cs`, 2026-08-12); **Pawn derived** (`APlayerPawnSchema.cs` + `PhaseB_Schema_Extraction_APlayerPawn.md`, 2026-08-14, 31 root props base-first AActor→APawn→ACharacter→ABaseCharacter) — but note the pawn *spawn* carries no post-V3 stream (§3.3), so the root map is only testable against future delta captures; **PlayerState still placeholder**. The 2026-08-15 a.m. claim "72-bit ObjectRefCodec byte-exact vs ch78 PlayerState ref" is **superseded** (misparse; codec kept as round-trip unit only). |
| Pawn post-V3 end-to-end validation (M2 follow-on): full **delta-bunch** BitDiff first-diff-bit = −1 + V3→post-V3 boundary proof via IDA trace `sub_3F2F820→ReceiveProperties_r` (actor-root decode on pawn/PS capture) | 2026-08-15 | `wire/ReplicationGrammar.md` §5/§7 | **RESCOPED 2026-08-15 p.m.** — the *spawn* side of this row is CLOSED: pawn spawn BitDiff `Passed=true` (FirstDiffBit −1, 619 B) on ch78+94+111 (`PawnSpawnBitDiffTests`) with GUID-remap + export-stripped frame alignment (preconditions (c)+(d) done). The earlier "72-bit ref / post-V3 stream" mechanism claim was a misparse (superseded in ReplicationGrammar). Remaining gated parts: (a) IDA session (0 open), (b) a **delta** capture byte file (none exists), (e) delta-bunch distinction. |
| `SpawnTailResidualBits` (127) / `CloseReason` / `LocationMaxBits` are capture-derived, not first-principles | 2026-08-09 | `wire/ReplicationGrammar.md` §1.2 | Open |
| NetGUID export interaction with V3 blocks: SIP-peek/rewind discriminator retained as heuristic | 2026-08-04 | `wire/ReplicationGrammar.md` §4 (open items) | Open |
| Possession/NameUpdate RPC handles + channel/sequence constants are capture-derived | 2026-08-09 | `wire/ReplicationGrammar.md` §6 | Open |
| Pawn / PlayerState spawn V3 topology unverified (only PC has verified 2-block topology) | 2026-08-09 | `wire/ReplicationGrammar.md` §7 | **Pawn RESOLVED 2026-08-15** (§3.3: 9-GUID block topology, BitDiff-certified on 3 channels; PlayerState still open) |
| Character appearance emission (pawn channel, stably-named sub-object) | 6a | `plans/PLAN - Emit Character Appearance.md` | Active plan; prereq = PC ContentBlockFail fix |
| Full-replay oracle parity: MALFORMED count + channel parity vs 362, `actor_path` null pending export-FString | Phase 3 | `wire/ReplicationGrammar.md` (full-replay section) | Open — re-measured 2026-08-16 on the fixed `BunchFramingWalker`: 37,942 malformed / 373 channels (buggy walker: 28,614 / 208; the rise is more real content the analysis-only reader now receives, not a framing regression — see Resolved entry). `actor_path` still null pending export-FString. |
| vtable[832] / GlobalGMCommands "SubObj: Null" root cause | 2026-08-03 | `ida/TRACE - ReadSubObject Registration.md` §7 | Untraced |
| Movement replication beyond spawn needs live-client `NetTraffic` iteration | 2026-08-09 | `wire/CS_Gameplay_Wire_Format.md` | Open — C→S **SULV** grammar now decoded + BitDiff-verified (2026-08-17); C→S **ServerMove** emitter added but its wire layout is heuristic-derived and its `BitDiff` oracle is deferred pending a movement capture (still needs a live-client `NetTraffic` iteration for the full movement stream) |
| **M4 live no-fail re-test (GoodMove + SULV ACK):** emit bytes first-principles BitDiff-verified 2026-08-16, but the real `AOCClient.exe` accepting the ack without fail is **unconfirmed** — needs a live run per `docs/RUNBOOK-live-client.md` (gated by `AOC_SEND_ACK_GOODMOVE` / `AOC_SEND_SULV_ACK`). GoodMove `funcId 0x0aa846e9` is UNVALIDATED vs the real server (C++ RE disclaims it). | 2026-08-16 | `wire/Ack_Wire_Format.md` | **BLOCKING GATE** — next live session |

## Resolved (recent)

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

## Test status (single home for counts)

Verified green on this box (full-sln run 2026-08-16 p.m.):
DocTests 9/9, Store 7/7, Protocol 141/141, Tether 19/19, GameServer 224/224,
Services 34/35, Server 3/4. The only two failures are pre-existing and out of
Prereq-A scope (see bullets below).

- `FramingPhantomTests` (2026-08-16): 3/3 pass — the `BunchFramingWalker` off-by-one framing
  fix (shift-candidate {0, ±1, ±2} window search); closes the gate=1 RepLayout-export
  misdiagnosis. FullReplay re-measure on the fixed walker: 37,942 malformed / 373 channels
  (buggy walker: 28,614 / 208). See Resolved entry 2026-08-16.
- `PawnSpawnBitDiffTests` (2026-08-15): 3/3 pass — **pawn spawn BitDiff `Passed=true`,
  `FirstDiffBit=-1`, `TotalDiffBits=0`, 619 B = 619 B** on ch78 + siblings ch94/ch111
  (remapped capture vs by-construction emit).
- `PawnSpawnTopologyTests` (2026-08-15): 3/3 pass — anchors, deltas, stably-tail closures,
  cross-channel constancy, template dump.
- **M5 Prereq A RESOLVED (2026-08-16):** the previously-failing PC-spawn/V3 ground-truth
  walkthrough tests (`PcSpawnGroundTruthTest`, `PcV3BlockGeneratorTests`,
  `V3BlockDecodeTests`, `V3SipWalkTests`) are GREEN — the `V3PostV3Validator`
  actor-root bound fixed the content-block walk (§3.1 `ReplicationGrammar.md`).
  GameServer is now **224/224**. Gate: `BitDiff.Compare(startBit:0, v3StartBit:4126,
  maxHandle:31)` → `Passed=true`, `FirstDiffBit=−1`, `TotalDiffBits=0`, 608 B = 608 B
  (`PcSpawnFullBunchTests.FullBunch_RemappedVsEmit_Passes`).
- The 1 remaining `Services` failure is `XClientStoreTests.Play_Writes_Selection_And_Character_To_Store`
  (char-selection token-normalization in the XClient play flow — **Prereq B**, a separate
  slice owned by the char-selection linkage work; `CharacterStore.NormalizeToken` asymmetry
  vs the live `BuildPlayReplyFinal` token path). Untouched by Prereq A.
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
