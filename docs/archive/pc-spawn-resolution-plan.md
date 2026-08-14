Now I have a complete picture. Here's the final plan:

---

## Revised Plan

### Current State Assessment

**Oracle decoders exist but are fragmented:**
- `PcSpawnDecoderTests.FullDecode` — full decoder (exports, SNA, V3 blocks, properties) but doesn't recursively decode inner blocks
- `V3BlockDecodeTests` — recursive block walker but uses **wrong SIP encoding** for payload sizes (`ReadPackedUInt32` MSB-first instead of `ReadSip` LSB-first)
- `V3PayloadDecoder.DecodeRepLayoutStream` — property decoder for `[1][1]` blocks (uses `ReadSerializeInt(37)` for handles)
- Python scripts — comprehensive block maps, but Python-based, not integrated with tests

**Critical structural difference:** Block 10 in the capture contains **nested V3 content blocks** (6 inner blocks per Python oracle + `V3BlockDecodeTests` inner-clause handling), but the generator writes a **flat property stream** (handle 9 ByteArray + handle 15 NetGUID). This is the most likely real cause of `ContentBlockFail`.

**Other known differences:**
- Generated has 16 blocks (dropped block 16 entirely)
- Generator adds a post-V3 RepLayout for handle 14 (PlayerState) — unclear if capture has this
- `BitDivergenceTests` compares wrong alignment (generated full payload vs capture V3-only)

---

### Phase 1: Fix the Oracle Decoder

**Goal:** Correctly decode the capture into a structured block tree.

**Tasks:**

1. **Fix `DecodeOneBlock` in `V3BlockDecodeTests.cs`** to use `ReadSip` (LSB-first) instead of `ReadPackedUInt32` (MSB-first) for payload size fields. This is the same fix that was applied to the generator on July 22 but was never applied to this test decoder.

2. **Extract a standalone `BlockDecodeResult` struct** from the test into `V3PayloadDecoder.cs` (or a new `V3BlockDecoder.cs`) representing the full decoded tree:
   ```
   DecodedBlock {
       HasRep, IsActor
       SubGuid, StablyNamed, BNew, ClassObjId, HasPayload, PayloadBits
       NestedBlocks: List<DecodedBlock>  // for [1][1] blocks whose payload contains inner V3 blocks
       Properties: List<(handle, PropType, SchemaValue)>  // decoded property stream
   }
   ```

3. **Run both against the capture** — the corrected oracle should decode block 10's payload as nested blocks (not property handles), matching the Python oracle's 6 inner blocks.

**Verify:** `V3BlockDecodeTests` output written to `v3_block_decode_output.txt` — review that block 10 shows correct inner block structure with no overflow.

---

### Phase 2: Structured Comparison Oracle

**Goal:** Compare generated vs capture block-by-block, not bit-by-bit.

**Tasks:**

1. **Fix `BitDivergenceTests.DetectBitDivergenceWithActorBuilder`:**
   - Use `FindV3Boundary` on both generated and capture payloads
   - Compare V3-to-V3, not full-to-V3

2. **Add block-level comparison:**
   - Decode both payloads using the corrected oracle from Phase 1
   - Compare per-block header, payload size, inner structure
   - Report the first structural difference (not the first bit difference)

**Verify:** Instead of "bit 4012 diverges", the test reports "Block 10: capture has 6 nested inner blocks, generated has flat property stream". This tells us exactly what to fix.

---

### Phase 3: Structural Alignment

**Goal:** Make the generated V3 block layout match the capture's block structure.

**Tasks:**

1. **Fix block 10** — The generated `[1][1]` block should contain nested V3 content blocks matching the capture's 6 inner blocks, not a flat property stream with handles 9 and 15.

2. **Add block 16 back** — The capture has 17 blocks (index 16 = GlobalGMCommands sub-object). The generator drops it. Add it back using the same dynamic sub-object pattern as blocks 0-7.

3. **Review post-V3 RepLayout** — The generator adds property handle 14 (PlayerState) after the V3 end marker. Determine if the capture has this or if PlayerState is handled via nested blocks in block 10.

**Verify:** `BitDivergenceTests` reports zero structural differences. Block count matches (17). Inner structure of block 10 matches.

---

### Phase 4: State-Driven Generator

**Goal:** Generate payloads from arbitrary game state, not hardcoded values.

**Tasks:**

1. **Parameterize block 10's inner content** based on game state:
   - Which sub-objects (components) exist for this actor class
   - Their property values (not just empty ByteArray + hardcoded NetGUID)

2. **Make the property emission schema-driven** — Use `PcSchema` to determine which properties to emit in each block, rather than hardcoded handle/type pairs.

3. **Add property value overrides** — Allow the caller to pass a dictionary of (handle → SchemaValue) for each block, defaulting to schema defaults.

**Verify:** `PlayerPawnSplicer.Assemble` accepts a game state object and produces a structurally valid payload without any hardcoded captured-tail data.

---

### Phase 5: End-to-End Verification

**Goal:** Client accepts generated spawns from different game states.

**Tasks:**

1. **Live client test** — Run `AOCClient.exe` against the emulator with the new generator, verify `ContentBlockFail` is resolved.

2. **Multiple game states** — Test with different character names, locations, property values.

3. **Regression:** All 134 tests pass.

---

**Estimated complexity:** Phase 1 is a small fix (SIP encoding). Phase 2 is new code (~150 lines for structured comparison). Phase 3 is the heaviest — understanding block 10's nested structure and matching it could require re-reading `map_pc_v3_blocks.py` + `V3BlockDecodeTests` output + possibly IDA analysis. Phase 4 builds on Phase 3.

**Does this align?** I'd start with Phase 1 (fix the decoder's SIP encoding — confirmed wrong vs the July 22 fix) since that's a quick win that unblocks everything else, then proceed to the structured comparison.