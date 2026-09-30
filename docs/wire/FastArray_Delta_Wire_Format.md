# FastArray Delta Wire Format

> **Status: TRACE-VERIFIED (Phase 6 P6.1a, 2026-09-28) — 163/164 per-delta groups locate and
> re-encode BIT-EXACT in the reassembled content.** The "alternate-shape family" (the §5
> residual) DISSOLVED: it was a joining artifact — the carve's fixtures are per-bunch chunks
> (`BunchFramingWalker`), but the deltas ride REASSEMBLED fragment groups; a carved chunk is a
> mid-stream slice (the same lesson as Phase 1's standalone-fragment misdecodes). Against the
> fragment-aware merged content (`GtContentPath.WalkReplay`, the 904/904-validated reassembly
> model) the §3 run layout locates for 163/164 per-delta keyed StatInt32InstRep groups and all
> 163 re-encode bit-exact (`FastArrayMergedResidualDiag.Diag_MergedPerDeltaGate_LocateAndReencode`).
> The 1 miss is NAMED (§5). Ground truth: `Debugging/output/fa_expected_model_deltas.json`
> (the per-delta distill, `Debugging/fa_distill.py` — each client `num_changed` event = one
> delta; the old (ch,seq,prop) grouping CONCATENATED multi-delta bunches). Owner:
> `plans/PLAN - Grammar Completion.md` item 5 / Phase 6. IDA sessions fa_leaf_1..6 + fa_elem_1
> on AOCClient-Win64-Shipping.exe (PE base 0x140000000; all addresses = RVAs).

## 1. Where the deltas live

FastArray replication deltas ride the actor channel's property stream (S→C bunches and
reassembled opens). The validation corpus: 389 bunch-content fixtures (10 array types)
carved by `src/Aoc.GameServer.Tests/FastArrayCarveDiag.cs` into
`Debugging/output/fastarray_delta/`, anchored by the client's own decode log
`Debugging/output/array_replication.json` — which carries the full semantic ground truth per
(channel, seq, property type): `num_changed`, `num_deletes`, the array's `element_count`, and
every changed element's **RepKey in wire order** (`new_element` events). The distilled table:
`Debugging/output/fa_expected_model.json` (980 groups; StatInt32InstRep = 269, of which 162
carry element-id sequences).

## 2. Receive architecture (IDA-mapped)

- **Prelude `sub_44E4A40`** — reads 1 bit (the walk-context gate byte), the initial next-key
  via vtable slot 51, then a conditional 4-byte read (default 0xAB8B4D1D) gated on that bit.
  **Two paths**: the object's +240 bit0 (custom-data flag) routes to `sub_44E5420` → the
  **changelist reader `sub_44E55B0`**; otherwise the **walker `sub_44E6570`** (also driven by
  `sub_44D5530`). In every capture workload the +240 gate is 0 — **the walker is the live path**.
- **Walker `sub_44E6570`** — walks the command tree (32-byte entries: +28 = property type
  code, +22 = command index u16, +10 = child-element stride u16, +8 = last-descendant u16),
  processing only nodes matching the bookmarked next-key (a1+144). Per internal node: u16
  handle (big-endian on the wire via `sub_14E7250`) → keyed apply `sub_44E0900` → slot-51
  next-key → child recursion. Per leaf: the compare/copy `sub_44E6B90` (no wire reads).
- **Changelist reader `sub_44E5420`→`sub_44E55B0`** (the +240-flag alternate, cold in the
  captures): `[SIP handle][SIP subLen][sub-reader over subLen bits]` pairs, handle 0 =
  terminator; internal nodes read `[SIP count][SIP elementIndex, 1-based, 0=end]` and recurse.
- **Read primitives**: the SIP = `sub_14F5750` — the exact inverse of the C#
  `Ue5BitWriter.WriteSip` (payload `(byte>>1)&0x7F` LSB-first, continuation = byte bit 0, max
  5 bytes); vtable slot 51 (+408) = its vtable wrapper; slot 48 (+384) = the generic read;
  slot 50 (+392) = the bulk "read N bits verbatim" primitive (also `sub_14F3CC0`'s tail).
- **`sub_44D5530`** (fully decompiled; the saved decompile dump (.ida-mcp/sub_44D5530.c)) = the FA delta driver with
  the same +240-bit0 two-mode gate: mode 1 = `sub_44EC2A0` per element; mode 2 = per
  field-command. `sub_44EC2A0` = the **variable-frame field reader** — per field
  `[SIP bit-count][bit-count raw bits]` via the slot-392 bulk read. Its sites are cold in the
  captures (an alternate path), but the frame format is IDA-confirmed.

## 3. Delta run layout — the located family (bit-exact)

Verified against 106 of 162 ground-truth-keyed StatInt32InstRep fixtures
(`fa_key_locator.py` + the bit-granularity scan; ch105_seq955 decodes end-to-end):

```
[u32 ArrayElementCount][u64 ZeroField][u32 NumChanged][ N x 128-bit element ]
element = [u32 RepKey][u64 ObjectId][u32 ValueRaw]
```

All fields LSB-first LE; the run is bit-aligned (any bit offset within the bunch content);
N = NumChanged; the RepKeys in wire order = the client log's `new_element` sequence. Values
decode as clean f32 in the capture (210.13, 433.688, 1.05, 3.0, -1.0). ObjectId = the owner
FIntrepidNetworkGUID's low 64 (the high 64 not serialized here; see
`object-ref-wire-format-verified` in memory). `ArrayElementCount` = the array's TOTAL size
(the client log's received count), not the delta size.

## 4. C# model, reader, writer

- `src/Aoc.Protocol/Replication/FastArrayDelta.cs` — the model (`FastArrayDelta`,
  `FastArrayDeltaElement`, `ZeroField` as a decoded residual) +
  `FastArrayDeltaReader.LocateAndDecode` (the ground-truth-keyed bit-granularity run locator
  + header validation) and `DecodeAt` (the known-offset production path).
- `src/Aoc.Protocol/Replication/FastArrayDeltaWriter.cs` — the exact inverse from the model
  (the Option-2 rule: every byte derived from the model).
- Oracle: `src/Aoc.Protocol.Tests/FastArrayDeltaWriterTests.cs` — the corpus gate
  (locate → decode → re-encode → bit-exact under the partial-tail mask), the ch105 known-good
  fixture test, the writer purity test, and the miss report.

## 5. What is still deferred

- **The former alternate-shape family (56 fixtures) — DISSOLVED (Phase 6 P6.1a, 2026-09-28).**
  The "bit-packed keys with per-element alignment drift" characterization was measured on the
  carve's PER-BUNCH-CHUNK fixtures; the deltas ride reassembled fragment groups, so a carved
  chunk is a mid-stream slice and the run is not contiguous in it. Against the merged content
  the §3 run layout locates for 163/164 per-delta keyed StatInt32InstRep groups and all 163
  re-encode bit-exact. Diagnostic record: `Debugging/output/fa_merged_residual.txt` (the
  merged-vs-plain join + the REASM2 dumps).
- **The 1 named miss: ch19_seq983's nc=335 delta** = 331 elements at the verified 128-bit
  shape + a 4-element tail at 192-bit stride (keys 668/390/669/670 at 61574/61766/61958/62150
  in the merged buffer — clean u32 keys, but the middle fields are not the clean
  [ObjectId][value] pattern). Candidate: the full-GUID element variant (the object-ref rules:
  refs absent from the export section serialize the full 128-bit GUID) — the exact field split
  of the 192-bit element is the named residual. Byte evidence: the REASM2 dump +
  `fa_merged_residual.txt`.
- **`ZeroField`** (the header's middle u64) = 0 in every located fixture; semantics unknown.
- **The 8 wire capture rounds' correlation lesson**: the client re-buffers every bunch into
  per-walk sub-readers whose bytes are never identical to the emulator's per-bunch log —
  wire-side byte maps are structurally unavailable; offline derivation is the route.
- The other 9 array types (the same run layout expected; unexercised) — the per-delta ground
  truth now covers them (`fa_expected_model_deltas.json`: int64FGuidToBoolWrapperMapElement
  547, uint16FInstancedFoliageStateMapElement 226, StatFloatArrayInstRep 271, …); their element
  strides are unverified.

## 6. Tooling and fixtures

- Carve producer: `FastArrayCarveDiag.cs` (anchors = the client log's Reading header events
  deduped by ch+seq; the hex = the whole bunch content `[ContentStartBit, +ContentBitCount)`).
- Analysis scripts: `fa_key_locator.py` (the ground-truth key-sequence locator),
  `fa_changelist_test*.py`, `fa_nested_parse.py`, `fa_start_scan.py`, `fa_delta_parse.py`,
  `fa_pos_test.py`, `fa_buf_match.py`, `fa_v11_correlate.py`, `fa_element_grammar.py`.
- The x64dbg capture series v9–v16 (the recipe + the results per set):
  `docs/ida/Capture Prep - Items 4 and 5.md`.

## 7. References

- `ReplicationGrammar.md` (the SIP §2.4; the post-V3 property substream §4)
- `Chat_Wire_Format.md` (the writer-gate pattern this doc follows)
- Memory: fa-changelist-grammar-ida-derived (the full IDA fact bank)
