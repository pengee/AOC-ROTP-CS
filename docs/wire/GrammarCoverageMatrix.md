# Grammar Coverage Matrix — the "100%, no guessing" scoreboard

> **Status:** LIVE (2026-09-12) — this doc is the canonical scoreboard owned by
> `plans/PLAN - Grammar Completion.md` (Binding constraint 1: updated the moment a row's
> status changes, in the same change as the discovery). **Evidence:** per-row citations;
> trace numbers from `Debugging/output/client_trace_diff.txt` (2026-09-12 run over the
> 2026-09-07 capture).

One row per wire construct. **Status vocabulary:**

- **TRACE-VERIFIED** — the real client's parse of this construct was observed to agree
  with our decode (per-bunch/per-property trace evidence), plus an IDA reader and oracle.
- **CONFIRMED** — IDA reader + capture/live evidence solid; trace-level verification pending.
- **IDA-DERIVED** — derived from the decompile only; the capture does not exercise it.
  Acceptable end-state ONLY with the live capture named (Phase 5 items 4/5).
- **ASSUMPTION** — heuristic/name-derived/unverified. Forbidden end-state; every row here
  maps to a plan Phase 3–5 item.
- **UNKNOWN** — no derivation at all yet.

## Packet / bunch framing

| Construct | IDA reader | Capture instances | Trace evidence | Oracle | Status |
|---|---|---|---|---|---|
| Outer packet header / framing, NMT | `Game_Packet_Wire_Format.md` (owner) | all 29,010 packets | packet-id alignment T2 | replay↔client PacketId closed form | **TRACE-VERIFIED (2026-09-13, one correction)** — the ServerFrame bit (+frame byte) is read ONLY when PacketInfo is set; the old unconditional read shifted every hpi=0 packet's bunch stream +1/+9 bits (THE GT parse-loss root cause; 29,007 aborted packets → 0). Client packet reader = [38, TotalBits−1) verified on pkt22/23. |
| Bunch header grammar (ChIndex unconditional SIP, partial order Initial→CEF→Final, channel-creation gate, EName[102]) | `sub_4230D50` | all bunches | **2026-09-13: bit-exact hand-decode of pkt22/23 ch3 headers (954-959) matches the client's own reader positions** (BDB fields found at the exact encoded offsets; CheckSeq 414/416 cross-check; 0 windows w/o GT bunch) | `ClientTraceDiffTests` windows + CheckSeq cross-check | **TRACE-VERIFIED** |
| BunchDataBits (per-bunch declared size) | `sub_14F5CB0` (SetData → `[FInBunch+0xA0]`) | all bunches | **2026-09-12: PB entry Total + RCP entry Totals == GT BDB on every clean early pair** (24/863 windows; residual is the join, not the field) | `ClientTraceDiffTests` per-bunch BDB oracle (PB/RCP-sourced) | TRACE-VERIFIED (clean window) |
| Partial-bunch reassembly (Initial→CEF→Final accumulation) | **`sub_3F32E00`** (string-anchored: "Completed Partial Bunch." etc.; buffer at channel+128; append `sub_14EDD00` = TotalBits+=bits; cap `dword_D27920C`=65536 bytes) | client PB totals 25833/1965/123841 bits — **now derived**: accumulated span = Σ (fragment BDB − exportBits); export-only initials contribute 0 | **2026-09-13: BDB oracle 194/194 PB-bearing windows (100%); 1965 = 521-export-init + 1965-final pairs; 25833 = 7616×3+2985 with 1009-export init; merged decode: 298 open groups (SNA consumed) + 774 update groups (post-V3 streams — per-property layer decodes)** | `ClientTraceAligner` fragment grouping | **TRACE-VERIFIED** (44 residual windows individually named: init export-strip contributions + ch19/ch6 groups) |
| Reliable-sequence semantics (CheckSeq wire field vs per-channel counter; client Seq on unreliable bunches = stale frame value?) | `sub_4230D50` var_37C store; InOutSeq at conn+5232 advances per reliable wire bunch incl. fragments (`sub_3F32E00` prologue); reassembled seq = final fragment's CheckSeq | 614 GT bunches carry CheckSeq | **seq_xcheck 414/416 (99.5%) on the corrected parse (2026-09-13)** | CheckSeq cross-check | **TRACE-VERIFIED** |
| Client diagnostic F-byte (merge-point var_378): 0x01 ctrl, 0x08 reliable, 0x10 partial, 0x20 partial-initial, 0x40 partial-final, 0x80 package-map-exports; paused not represented; +233 bits TBD | `sub_4230D50` flag assembly + `sub_3F32E00` usage | all windows | 2026-09-13: bits 3–7 verified against the bit-exact wire decode of ch3 956/957/958/959 (F=184/88/8/8) | `ClientTraceDiffTests` windows | **TRACE-VERIFIED** (bits 3–7); +233 bits = **IDA-DERIVED (2026-09-28 — Phase 6 P6.1f)**: the flag bytes assemble sequentially in `sub_4230D50` — +232 bit2 = the wire bit after CloseReason(+234)/before bReliable = **bIsReplicationPaused**; +233 bit0 = the wire bit after the 0x80 package-map-exports bit = **bHasRepLayout** (= sub_3F2F820's a4); +233 bit1 = the wire bit between PartialInitial and PartialFinal = **PartialHasExports** (the repo's "CEF" bit — functionally the SetData re-scope gate: sub_3F32E00 gates the byte-alignment check on its CLEAR and re-scopes via sub_14F3CC0 on completion); the ctor sub_3F176F0 clears +233[0:3] per bunch (transient wire-derived) while bits 3–7 PERSIST across buffer reuse (persistent state, no setter in the receive path — named residual); +234 = CloseReason (u8, read when bClose) |
| Per-property read sequence (handle, payloadBits, pos per property) | `sub_3F2DC60` ReadPropertyChangeHeader — **IDA-confirmed 2026-09-14**: Mode B (legacy, the path traced): slot 50 `sub_14F5520` variable-width bounded handle (break `mask*2+value >= MAX`, **MAX = S+1+C per call** from range-list node start/next/count; handle value slot `[rbp+0x77]`) + slot 51 `sub_14F5750` chunked NumPayloadBits (7-bit chunks + LSB continuation flag, **no Max, 5-chunk cap**, value slot `[rbp-0x41]`). v4 BPs 0x3F2E0A6 (H+S+C) + 0x3F2E2D4 (P + resolved FProperty*) sit **on the Mode-B branch only** | 1,397 FieldHeader events in the v3 capture (pos/total only) + 363 FH-handle + 363 FH-payload events in the v4 capture (2026-09-13) + **1,829 FH-handle + 1,829 FH-payload events in the full-corpus capture (2026-09-16, H fixed + S/C ingested)** — Mode A (named) blocks and property-less blocks emit NO FH events; blocks can carry leading/trailing Mode A regions | **2026-09-19 (residual triage complete: pos-chain + gt-block-missing both resolved — oracle 100%): 904/904 agreement** (was 873/904 on 2026-09-18, 557/904 on 2026-09-17, 537/904 on 2026-09-16). Max resolution PREFERs the client's exact bounded-read Max (S+1+C, first range node); the wire-derived anchored bound is the fallback for pre-S/C traces and a cross-check — `max-mismatch` (derived < exact) fires on **0/904** windows → the S+1+C formula is corpus-validated. Runs: single-event=523 / multi-event=592. The NPB chunked grammar stays trace-verified per event; anchored tail entries agree EXACTLY on handle+P+positions on all 904 agreeing windows. Residuals, GT-side: NONE — 904/904 agree (`mirror-pos-missing` = 0, single=0 / multi=0). Three mechanisms resolved the residuals: (1) the ch8-family **nested-payload prelude** is anchored, not decoded: `preludeEnd = PosH − SerializeIntWidth(H, S+1+C)` (reader chain traced 2026-09-18, see PLAN change log); (2) **pos-chain** (was 30, ch8-family multi-run) = the client re-parses the accumulated partial buffer on EVERY fragment arrival (`=== ApplyContentBlock === pos=0` markers; the FH BPs fire again identically — pos=286/total=487 hit 5x consecutively, same prop pointer) and the oracle's tail-anchor chain read each restart as a break; FIXED 2026-09-19 by collapsing consecutive identical (H,P,PosH,VPos,Prop) events within a run before the chain check (in one monotonic pass PosH strictly increases, so identical consecutive PosH ⇒ reader restart); (3) **gt-block-missing** (was 1, ch126 ord26; the 1563-bit population before it was GT merged-walk SNA-gate contamination, FIXED 2026-09-17 via a per-bunch pre-walk actor snapshot) = the GT reassembly did not reset the buffer on a SECOND initial fragment (init=2): the client's model resets at a new partial bunch — the client's final buffer = frag3+frag4 content ONLY (7838 bits, 7 applied blocks, RCP spans sum to 7838), the first group's 7616-bit content was re-parsed at the last fragment's arrival and discarded; FIXED 2026-09-19 in `GtContentPath` (reset on second initial) — the merged walk now matches the client's 7 block starts AND payload totals exactly (7838, failCount=0). P2.1 positional baseline unchanged: 9874/10169 block-shape | `ReplayPerPropertyDiff` (P2.1 + P2.3 size-join/position-join oracle) | **TRACE-VERIFIED (anchored tails: handle + NPB + positions; entry0 MAX exact since 2026-09-16; 1563-bit merged-walk RESOLVED 2026-09-17; nested-payload prelude RESOLVED 2026-09-18; pos-chain + gt-block-missing RESOLVED 2026-09-19 — oracle 100% on the 2026-09-16 capture)** — re-grounded 2026-09-29 on the FRESH v4 re-capture (P6.3): **702/779 fh windows agree (90%), mirror-pos-missing = 0**, the residual = gt-block-missing=77 (ch3 ord16+ = the 1965-bit family's ordinal-join misses — NAMED); P2.1 = 4,587/4,904 (93.5%) after the property-less-block filter (P6.1e — the client's FH layer structurally cannot log property-less blocks, P6.1b) |
| Client's per-bunch BDB sources (which reader, which moment) | `sub_14F5CB0` + PB preBlock `0x3F2A975` | proven 2026-09-12 | PB/RCP totals match; HDR merge-point Total is channel-buffer state (0 matches, as sess_3e428573 predicted) | Phase 0.1 report | TRACE-VERIFIED |

## SerializeNewActor (actor opens)

| Construct | IDA reader | Capture instances | Trace evidence | Oracle | Status |
|---|---|---|---|---|---|
| SNA: 3 GUIDs (actor/archetype/level), MAIN vector codec sub_1D30010, transform order loc->rot->scale->vel; **+ the 1-GUID form (P6.1c 2026-09-29): sub_4285F10 asm gates the archetype/level/transform reads on the actor GUID ServerId+Randomizer qword != 0 with bit 0 clear — actors whose archetype is resolved from the exports-fragment path serialize ServerId=0/Randomizer=0 and the SNA reads ONE 128-bit GUID (trace: 114 SNA entries Total=209 -> 115 rets Pos=128; the client then applies ONE 71-bit ActorRootRepLayout block, 128+2+8+71=209)** | sub_4285F10 | ~150 opens + the 209-bit open family (110 merged groups, decoded by the 1-GUID branch) | ch3 ord0 SNA span 3545==3545; the 209-bit family trace-grounded (SNA ret Pos=128, Block payload numBits=71 pos=138, ApplyContentBlock total=71, zero-property FieldHeader) | SpawnHeaderTests, spawn emitters, ReplayM7RedecodeScan | **CONFIRMED (+ 1-GUID form TRACE-VERIFIED 2026-09-29)** |
| 40-bit PC-only post-transform all-zero tail | live x64dbg `0x6445→0x6485` (2026-08-24) + ConstantSemanticsTests (2026-09-22: walk from T+40 exact A1+D, from T garbage) | every PC open; pawn/PS/NPC = 0 (ch130 valid PS open re-verified — zero-run=0, exact 2-block walk; the sweep's ch125 3-bit and ch80 48-bit runs are misparse artifacts) | client consumes exactly those 40 bits | tail-shift histogram (+40 signature) | **PADDING — REQUIRED, retirement NOT safe** (wire-real; reader UNATTRIBUTED: the vtable+1000 suspect sub_3F1C7D0 = a flag-setter, zero bunch reads — OVERTURNED 2026-09-22; Phase 5 item 6) |
| 127-bit SpawnTailResidual (legacy captured paths) | ConstantSemanticsDiag/Tests (2026-09-22) | fixture walker only (emits nothing — `SpawnTailResidualBits = 0`) | n/a | verdicts in `PawnSpawnTemplate` + `PawnV3BlockGenerator` | **ARTIFACT — OVERTURNED (2026-09-22, Phase 5 item 6)**: the pawn "residual 127b/136b" = the V3's first A1 block (header + payload prefix); the true V3 = 7 blocks (A1 + 5×S + D) from the transform end (walk from 680 exact to contentBits; from T+127 garbage); the PC's 127-bit phantom = a phantom-reassembly artifact |

## V3 content blocks

| Construct | IDA reader | Capture instances | Trace evidence | Oracle | Status |
|---|---|---|---|---|---|
| Block header: SIP on every block except bObjectDeleted; block walk bounded by reader exhaustion | `sub_3F2C340` / `sub_3F2DA40` | 15,685/15,685 live batches close to the bit (2026-08-03) | v2 block-start 91.4% population-level | `FramingPhantomTests`, V3 walk tests | CONFIRMED |
| Sub-object refs = raw 128-bit `FIntrepidNetworkGUID` (control byte only for GUID==1 / export-flag set) | `sub_42740F0` | all sub-object blocks | — | live re-test #3–#5 (component chains bind) | CONFIRMED |
| Stably-named sub-object blocks (e.g. pawn "Character Appearance") | `sub_3F2C340` path | pawn opens | — | appearance plan (6a) | CONFIRMED (encoding) |
| [0][1] no-rep actor-root blocks (the "44-bit command-tree" label CORRECTED 2026-09-22: payloads are consumed by the property loop `sub_3F2DC60` — the mode = the legacy flag `(connection+240)&1`, Mode B = the fh-verified handle-based form; the command tree `sub_44E55B0` = the PreInit PRELUDE (a4=1/hasInit), not the [01] payload form) | `sub_3F2F820` + `sub_3F2DC60` + `sub_44E4A40` + `sub_44E4620` — full decompiles 2026-09-22 (session 78482e2a) | the corpus sweep: 9623 A0 hits (mostly walk misparses), 282 exact-consumption, the recurring templates (87-bit c53 etc.) — `Debugging/output/command_tree_sweep.txt` | the wire shape is ambiguous (SIP+SIP+value under both readings); the client's own fh trace (904/904) = the ground truth for the property-loop grammar | `CommandTreeDecodeTests` (the genuine 98CC05 + the 87-bit template, 3/3) | **IDA-DERIVED (2026-09-22 — Phase 5 item 3)** — label corrected; emission stays omitted (the per-class handle map = the runtime range table — the M6 emitter phase) |
| V3→post-V3 boundary rule (no explicit terminator; exhaustion hand-off) | `sub_3F2F820` — full decompile 2026-09-20: only clean exit = `sub_3F2DC60` returning 0 (exhaustion); NO class-conditional gate (dispatch keys on the range-table lookup + entry tags); ReceiveProperties_r `sub_44E55B0` reached via PreInit `sub_44E4A40`→`sub_44E5420` (xrefs: sub_3F2F820's only caller = ProcessBunch) | all opens | fh windows per class: PC 98/98, Pawn 89/89, PlayerState 2/2, NPC-other 708/708, no-arch 7/7 — all 100% agree + exhaustion-closed | fh oracle 904/904 + the per-class breakdown (`client_trace_per_property_diff.txt` Phase 5 item 2 section) + `ida/TRACE - Delta Bunch Grammar.md` §8 | **TRACE-VERIFIED (all classes, 2026-09-20 — Phase 5 item 2)**; coverage note: PlayerState thin (2 fh windows) |

## Property stream (post-V3 / deltas)

| Construct | IDA reader | Capture instances | Trace evidence | Oracle | Status |
|---|---|---|---|---|---|
| Property-change grammar: variable-width bounded `SerializeInt(handle, MAX)` (MAX = S+1+C per call, IDA-confirmed 2026-09-14 — the GT fixed-width `SerializeIntFull` form is a schema-bound convenience) + chunked NumPayloadBits (`sub_14F5750`, no Max, 5-chunk cap) + carved sub-reader; terminate on `handle >= MAX` (garbage guard) or reader exhaustion — no terminator handle (reconciled 2026-09-20, the earlier full-width terminator form superseded) | `sub_3F2DC60` | every delta bunch | fh oracle 904/904 (100%) full corpus (P2.3 final 2026-09-19/20; variable-width handle + unconditional SIP + exhaustion) | `ActorPropertyReaderTests` 9/9 + `PropertyValueDecoderTests` (2026-09-20) | **TRACE-VERIFIED** (fh oracle 904/904; reconciled 2026-09-20) |
| Handle maps: PC (46 named), Pawn (`APlayerPawnSchema` 31), PlayerState (210), NPC (205) | SDK headers + `Debugging/*_repindex_map.json` | routed channels decode | ch3 100 named props; NPC 20–190/ch | `FullReplayDecodeTests` | CONFIRMED (base chain) + leaf-prop TYPES **IDA-DERIVED 2026-09-19** (the compile-time FPropertyParamsBase type code at +0x18 per struct, pinned from the PC's 9 SDK-known types + cross-validated on 415 AoC structs by name correlation; 424/424 mapped, zero unmapped — `Debugging/pc_types_ida.json` + `aoccharacter_types_ida.json` + `aocplayerstate_types_ida.json`; folded into NpcSchema/PlayerStateSchema, 114+121 leaf props retyped) |
| Per-type value encodings (Bool/Int/Float/FString/FVector/FRotator/FQuat/NetGUID/FGuid/ByteArray/CustomDelta/ObjectRef) | `sub_3F2DC60` family | decoded bunches | FString/ObjectRef hardened 2026-08-28 | `PropertyValueDecoderTests` (per-type round-trips — previously a dangling citation, tests on disk 2026-09-20) | CONFIRMED (desync-safe) + round-trips unit-verified 2026-09-20 |
| Delta-bunch / ActorUpdate full grammar | `sub_3F2A2A0` (ProcessBunch) + `sub_3F2DA40`/`sub_3F2F820` | every merged fragment group | fh-verified property loop 904/904 (100%); SNA guard widened; **P6.1b (2026-09-28): the 75 accepted-group "fails" = the PayloadZero histogram flag on legitimate property-less DynamicSubObject blocks (block dumps all clean; the PC emitter emits that shape; the client's FH layer logs no property headers for property-less blocks — the P2.1 "extra 0-payload block" reading was never a divergence) → reclassified, accepted failing = 0, fully-clean 959/1072**; `ida/TRACE - Delta Bunch Grammar.md` | M7 gate | **TRACE-VERIFIED / IDA-DERIVED (2026-09-19; guard widened 2026-09-20; PayloadZero reclassified 2026-09-28)** — hasInit gate = bunch+232 bit0 (actor-missing branch only); delta bunches ARE content-block streams (the unconditional loop); SNA trial validates (archetype ∈ the surveyed set OR the level ∈ the level-set, + all GUIDs valid) + clears the Overflowed flag when walking raw; **P6.1c follow-on (2026-09-29): the 209-bit family DECODED by the 1-GUID SNA branch (SpawnHeaderReader) — merged fails 113 -> 1 (ch3 seq955, the confirm-block case: the SNA valid but the post-SNA first block is 0-payload non-actor-root — NAMED); accepted 626->742, fully-clean 959->1071/1072** |
| FastArray delta serialization (the delta-run layout: [cnt u32][u64 zero][nc u32][N x (u32 RepKey, u64 ObjectId, u32 Value)] bit-aligned) | prelude sub_44E4A40 / walker sub_44E6570 / leaf sub_44E6B90 / apply sub_44E0900 / changelist sub_44E55B0 / driver sub_44D5530 (all fully decompiled; SIP sub_14F5750 = the C# WriteSip inverse; u16 = BE on wire; driver element loop: the u32 RepKey read is COMMON to both modes, key order = the client log's new_element sequence) | the per-delta ground truth `fa_expected_model_deltas.json` (1605 Reading deltas, `Debugging/fa_distill.py`; StatInt32InstRep 273) joined to the REASSEMBLED content | **163/164 per-delta keyed StatInt32InstRep groups locate + 163/163 BIT-EXACT in the merged content (`FastArrayMergedResidualDiag.Diag_MergedPerDeltaGate_LocateAndReencode`, 2026-09-28)** — the "alternate-shape family" (56 carved fixtures) DISSOLVED as a per-bunch-chunk joining artifact (deltas ride reassembled fragment groups; a carved chunk = a mid-stream slice) | `FastArrayDeltaWriterTests` (the plain-chunk subset, 106/106) + the merged gate (FastArrayMergedResidualDiag) | **TRACE-VERIFIED (2026-09-28 — Phase 6 P6.1a)** — the 1 miss NAMED: ch19_seq983's nc=335 delta = 331×128-bit elements + a 4-element 192-bit-stride tail (full-GUID variant candidate, field split unresolved); ZeroField semantics + the other 9 array types' strides = residuals — owner doc FastArray_Delta_Wire_Format.md |

## NetGUID exports

| Construct | IDA reader | Capture instances | Trace evidence | Oracle | Status |
|---|---|---|---|---|---|
| Export section: gate(1) + count(int32), null-GUID terminator; all values 1-bit-shifted | `sub_427E810` | 15/15 oracle chains | export span 38/331 compared (join-limited) | `NetGUID_Exports_Wire_Format.md` oracles | CONFIRMED |
| gate=1 RepLayout-export branch | `sub_427E120` | **0 in capture** (misdiagnosis overturned 2026-08-16) | — | — | IDA-DERIVED (capture-absent) |

## C→S (client→server)

| Construct | IDA reader | Capture instances | Trace evidence | Oracle | Status |
|---|---|---|---|---|---|
| SULV (ServerUpdateLevelVisibility) 152b transport + 45b header + N×834b cells + 9b sentinel | client send path | 11 datagrams | client-sent bytes BitDiff 11/11 | `CsGameplayBitDiffTests` 26/26 | TRACE-VERIFIED |
| ServerMovePacked C→S layout | client send path | 629 bunches (ch19, 2026-09-24 hunt) + the 1664-chain v5 trace + the v6 SM-container trace | structured typed-model decode + bit-exact re-encode 627/628 (the 171-bit anomaly = the documented h=0 exception); the SIP length law (DataBits = BDB−18); the record grammar field-by-field (the records START at payload bit 59; the 41-bit header + per-record accel flags + the byte-gate f8); the f32 ts at [59,91); the DetectServerMove reconciliation 627/627 | `ServerMoveCaptureDecodeTests` 8/8 | **TRACE-VERIFIED (typed model)** — Phase 5 item 4 CLOSED (the move-record decode RESOLVED 2026-09-25; the 41-bit header's per-field attribution = named residual; the bunch-header fields = grammar-inherited) |
| Login bunch (ch0 payload 0x05) | `sub_4230D50` | capture | byte-exact vs client log | `BunchScanner` regression | CONFIRMED |
| Post-open RPC dispatch (custom Intrepid path; stock path unused) | FULLY MAPPED 2026-09-22: `sub_3F2F820` dispatch = the range-table lookup + the a4 branch → PreInit `sub_44E4A40` (the legacy flag `(connection+240)&1` → `sub_44E5420` = the ReceiveProperties_r chain; the non-legacy path = 1 bit + `vtable+408` SIP + 4B-if-bit-set + `sub_44E6570` lookup, SIP 0 = success) + the property loop (UNCONDITIONAL) + the resolved-entry bit0 → cmd-reader `sub_44E4620` (the 48-byte-stride table at *(a1+40): +8 = FName, +20 = size, +40 = -1 gate, +44 bit3 = valid, the bounds check handle >= entry+48, the rep-command index map 2*(entry+64+handle)) vs RPC `sub_3F33E80` (the 120-byte-stride RPC record at a1+128: +0 = *(entry+8), +4 = header, +8/+16/+20 = the payload, +24 = v97, +32 = driver+1464) | run-3 capture: 25 resolved RPC FName indices (wire truth); the names RE-RESOLVED through the authoritative dictionary (§8.4's names were stale — 6/6 mismatched) | the replay capture has NO FName-decodable RPC bunches (rpc_template_probe rpcHits=0, Sep 21); the RPC inventory = `Debugging/output/PC/full_chain.csv` (2183 distinct resolved FUNC names, 1172 dictionary gaps) | `TRACE - ch3 Command Dispatch.md` §8/§8.5 | **IDA-DERIVED + TRACE-VERIFIED (2026-09-22 — Phase 5 item 7)** — no live re-run needed; cmdtable.bin = the 48-byte table CONFIRMED (RemoteRole/Owner/Role resolve at 48B/+8), the AoC indices = dictionary gaps |
| Possession = PC.Pawn property replication (handle 90, 129-bit GUID) | property path | capture + live | live-verified (client answers ServerAcknowledgePossession) | `PossessionEmitterTests` | TRACE-VERIFIED |

## Emission side (synthetic emitters)

| Construct | Evidence | Status |
|---|---|---|
| PC / Pawn / PlayerState synthetic spawn (SNA + V3 blocks + exports, zero captured bytes) | live-accepted 2026-08-28 (channels 3/4/5 opened + possessed) | **P6.2 (2026-09-29): the pawn rewritten to the TRUE 7-block topology** (A1 [1][1] SIP(672) + 5 stably + D at the capture's exact positions and bit-lengths; the FULL 296-bit transform with real SpawnProfile values via ActorRuntime.Transform; interiors zero-filled at the capture lengths — the command-table interiors are uncracked, no captured bytes; content stream = 4950 bits, bit-length-identical to the capture; decode-back oracle green at the client-trace positions). CONFIRMED (live, PC/PS) + the pawn 7-block structure TRACE-VERIFIED (positions) — M6 render gate pending (the P6.4 session 1)
| Component class chains + global package-map resolution | live re-test #3–#5 | CONFIRMED (live) |
| Pawn component payload regions (B1–B9) emitted as zeros | ConstantSemanticsDiag/Tests (2026-09-22): TRUE post-SNA structure = 7 V3 blocks (A1 root + 5×S + D) from the transform end, walk exact; the current emission = the 2026-08-16 interpretation (residual + S0 + B1–B9) | **IDA-DERIVED (2026-09-22, Phase 5 item 6)** — the emission rework = the M6 emitter phase (the A1 root payload = the per-class handle map, not offline-derivable) |
| Variant646 family B3/B6 regions | ConstantSemanticsDiag/Tests (2026-09-22): the family's "residual 136b / B3 +18b / B6 post 289b" = old-walk artifacts; the true structure is the same 7-block stream for BOTH families (the real differences = the A1 payload 672 vs 681 + block[3] 241 vs 449); the dead record KEPT with verdicts in `PawnSpawnTemplate` | **IDA-DERIVED (2026-09-22, Phase 5 item 6)** |

## Summary (2026-09-28)

TRACE-VERIFIED 17 · CONFIRMED 9 · IDA-DERIVED 7 · ASSUMPTION 0 · PADDING 1 · ARTIFACT 1 ·
UNKNOWN 0 (row-level counts; 36 status-labeled rows; dual-label rows counted in both
classes). Phase 6 P6.1a/P6.1f (2026-09-28): the FastArray row → **TRACE-VERIFIED** (163/164
per-delta groups locate + 163/163 bit-exact in the REASSEMBLED content — the 56-fixture
"alternate-shape family" dissolved as a per-bunch-chunk joining artifact; the 1 miss named:
ch19_seq983's nc=335 delta tail); the +233-bits row → **IDA-DERIVED** (+232 bit2 =
bIsReplicationPaused; +233 bit0 = bHasRepLayout = sub_3F2F820's a4; +233 bit1 =
PartialHasExports = the SetData re-scope gate; +233[0:3] transient per bunch, bits 3–7
persistent — named residual). UNKNOWN count is now zero; every ASSUMPTION/UNKNOWN row maps to
a Phase 1–5 item in `plans/PLAN - Grammar Completion.md`.
2026-09-22 (Phase 5 item 6): rows 38/39/84/85 flipped — the 40-bit PC post-transform tail
row → **PADDING — REQUIRED, retirement NOT safe** (the reader UNATTRIBUTED: the vtable+1000
suspect sub_3F1C7D0 = a flag-setter, zero bunch reads — OVERTURNED; the UActorChannel
vtable base = 0xA60DE80, slot 112 = sub_3F30430 the bunch dispatcher; the pawn/PS/NPC = 0
re-verified with a valid ch130 PS open; the sweep's ch125 3-bit and ch80 48-bit runs =
misparse artifacts) + ConstantSemanticsDiag/Tests; the 127-bit SpawnTailResidual row →
**ARTIFACT — OVERTURNED** (the pawn "residual 127b/136b" = the V3's first A1 block —
header + payload prefix; the true V3 = 7 blocks (A1 + 5×S + D) from the transform end,
walk exact to contentBits; walks from T+127/T+136 land on garbage); the pawn-zeroed
regions and Variant646 B3/B6 rows → **IDA-DERIVED** (the TRUE structure = the 7-block
stream for BOTH families; the real family differences = the A1 payload 672 vs 681 +
block[3] 241 vs 449; the dead Variant646 record KEPT with verdicts in PawnSpawnTemplate;
the emission rework = the M6 emitter phase — the A1 root payload = the per-class handle
map, not offline-derivable).
2026-09-22 (Phase 5 items 3+7): the [0][1] no-rep actor-root row → **IDA-DERIVED** — the
"44-bit command-tree" label corrected (the payloads are consumed by the property loop
sub_3F2DC60; the command tree sub_44E55B0 = the PreInit prelude a4=1/hasInit; full
decompiles session 78482e2a) + the corpus sweep (9623 A0 hits, 282 exact-consumption,
the recurring templates) + `CommandTreeDecodeTests`; the post-open RPC dispatch row →
**IDA-DERIVED + TRACE-VERIFIED** — the dispatch path fully mapped (the cmd-reader's
48-byte-stride table, the RPC record layout, PreInit's paths), the RPC FName names
re-resolved through the authoritative dictionary (§8.4's names were stale), the RPC
inventory from full_chain.csv, and no live re-run needed.
2026-09-20 (PropertyValueDecoder reconcile + Phase 5 item 2): the V3→post-V3 boundary
row → **TRACE-VERIFIED (all classes)** — the per-class fh breakdown (PC 98/98, Pawn
89/89, PlayerState 2/2, NPC-other 708/708, no-arch 7/7 — all agree + all
exhaustion-closed, no terminator handle) + the decompile shows NO class-conditional
gate in sub_3F2F820 (ReceiveProperties_r sub_44E55B0 reached via PreInit; the
ActorRootReader header's caller direction corrected); the property-change grammar row →
**TRACE-VERIFIED** — reader (PropertyValueDecoder + ActorRootReader.DecodeProperties)
and writer (PostV3PropertyStream) reconciled to the fh-verified variable-width form,
fresh `PropertyValueDecoderTests` on disk.
2026-09-20 (SNA-false-positive fix): the SNA trial VALIDATES (archetype ∈ the surveyed
63-value set from actor_archetype_survey.tsv OR the level ∈ the surveyed level-set, +
all GUIDs valid) and clears the reader's Overflowed flag when walking raw; fh oracle
back to **904/904 (100%)**; merged fails 143→188; fully-clean merged bunches 929→884/1072.
2026-09-19 (later, Phase 5 item 1): Delta-bunch/ActorUpdate row → **TRACE-VERIFIED /
IDA-DERIVED** — `sub_3F2A2A0` (ProcessBunch) decompiled: hasInit gate = bunch+232 bit0
(actor-missing branch only); delta bunches ARE content-block streams (the unconditional
loop, refuting the raw-property-stream hypothesis); SNA gate fixed → merged fails
348→143, garbage blocks 6238→4134; owning doc `ida/TRACE - Delta Bunch Grammar.md`.
2026-09-19: per-property read sequence row → **oracle 100% (904/904)** — pos-chain +
gt-block-missing resolved; the client per-fragment re-parse and the reassembly
reset-on-second-initial are both modeled (see the per-property row for the three mechanisms).
2026-09-14: per-property read sequence + property-change grammar rows moved to
TRACE-VERIFIED (P2.3 handle-joined oracle 116/152, anchored tails exact; IDA-confirmed
NumPayloadBits `sub_14F5750` + bounded handle `sub_14F5520`, MAX = S+1+C per call).
Every ASSUMPTION/UNKNOWN row maps to a Phase 1–5 item in `plans/PLAN - Grammar Completion.md`.
