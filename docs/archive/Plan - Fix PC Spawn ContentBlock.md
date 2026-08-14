## Plan: Fix PC Spawn ContentBlockFail — Generate Real Property Values

### Root Cause Summary

The C++ `pc_emitter.cpp` never sets `root_values` for production spawns — it uses an 848-bit spliced tail (lines 291-292) containing captured property data. The C# `PcV3BlockGenerator` doesn't splice the tail; it generates blocks from scratch but writes **wrong encodings**:

| Block | Wrong | Should Be |
|-------|-------|-----------|
| 10 `[1][1]` | `WriteSip(handle)` for handles | `WriteSerializeInt(handle, MAX)` per MODERN format |
| 10 `[1][1]` | `WriteSip(block.PlayerState)` for NetGUID | 128-bit `WriteUInt32` × 4 (FIntrepidNetGUID) |
| 14 `[0][1]` | Zero-filled 96-bit payload | 32-bit handle + type-specific value |

### Three Distinct Problems

**Block 8 (8 bits)** — Placeholder, zero payload. Decoder reports "consumed 0 of 8" because 32-bit handle read exceeds 8 available bits. **Action: accept as known placeholder, decoder should skip when remaining < 32.**

**Block 10 (110 bits)** — The inner decoder tries to parse the RepLayout property stream as nested V3 blocks. The payload is a **flat property stream**: `SerializeInt(handle, MAX)` + type-known value bits. First byte `0x09` → bit `1,0,0,0,1,0` → reads `bhr=1, bica=0` (stably-named pattern) from raw property bits. **Action: replace inner V3 decoder with RepLayout property stream decoder.**

**Block 14 (96 bits)** — `DecodeActorRootProperties` reads 32-bit handles at misaligned bit offsets. `numPayloadBits=96` is byte-aligned (12 bytes), but the first 32-bit handle read starts at a non-byte-aligned position because the Sip-encoded `numPayloadBits` field consumed bits. **Action: ensure the actor-root decoder reads aligned 32-bit handles.**

### Execution Plan

#### Phase 1: Decode captured blocks 10 and 14 to extract ground-truth handle→value mappings

1. **Write a RepLayout property stream decoder** in `SpawnWireTailDecodeTests.cs`:
   - Reads handles via `ReadSerializeInt(handle, 36)` (PC has 36 handles)
   - Looks up property type from `PcSchema`
   - Extracts value bits per type (FVector = 3×32-bit, Bool = 1-bit, NetGUID = 128-bit, etc.)
   - Terminates on handle=0 or end of payload
   - Test against the 110-bit Block 10 payload hex: `09 00 00 00 00 C0 03 00 00 40 EE 87 EE C6 ...`

2. **Write an actor-root property decoder** for `[0][1]` blocks:
   - Reads 32-bit handles (LSB-first, bit-contiguous)
   - Looks up property type from `PcSchema`
   - Extracts value bits per type
   - Test against Block 14's 96-bit payload

3. **Dump decoded handle→value mappings** to temp file for analysis. This gives us the ground-truth properties that need real values.

#### Phase 2: Fix the generator encodings

4. **Fix `WriteRepLayoutBlock`** in `PcV3BlockGenerator.cs`:
   - Replace `inner.WriteSip(4)` → `inner.WriteSerializeInt(4, 36)` for handle encoding
   - Replace `inner.WriteSip(block.PlayerState)` → 128-bit NetGUID: `WriteUInt32(obj)` + `WriteUInt32(obj>>32)` + `WriteUInt32(serverId)` + `WriteUInt32(randomizer)`
   - Add handle=0 terminator via `WriteSerializeInt(0, 36)`
   - Use the decoded handle→value mappings from Phase 1 for all non-default properties

5. **Fix `WriteActorRootBlock`** for Block 14:
   - Replace zero-filled payload with real property data
   - Write: `WriteUInt32(handle)` + type-specific value bits
   - Use the same handle→value mappings from Phase 1

#### Phase 3: Fix the decoders for robustness

6. **Fix `DecodeActorRootProperties`** in `SpawnWireTailDecodeTests.cs`:
   - Handle bit-level alignment properly for 32-bit handle reads
   - Use schema-aware property decoding (handle → type → value size)
   - Add guard: skip when remaining bits < 32 (for Block 8 placeholder)

7. **Fix `DumpPayload` inner block decoder** for `[1][1]` blocks:
   - Add a `isRepLayout` flag to distinguish nested V3 blocks from flat property streams
   - For `[1][1]` blocks, use the RepLayout decoder (Phase 1) instead of recursive V3 decoder

#### Phase 4: Verify

8. **Run `dotnet test AOC-ROTP-CS.sln`** — all 134 tests must pass
9. **Compare built payload vs captured fixture** — diff at byte level, target: 0 differing bits in V3 block portion
10. **Update `VerifyBuiltPcSpawnV3Blocks` test** to assert payload size matches capture

### Files to Modify

| File | Change |
|------|--------|
| `SpawnWireTailDecodeTests.cs` | Add `DecodeRepLayoutStream()` and `DecodeActorRootStream()` methods; update `DumpPayload` for `[1][1]` blocks |
| `PcV3BlockGenerator.cs` | Fix `WriteRepLayoutBlock()` and `WriteActorRootBlock()` to use correct encodings and real property values |
| `PcV3BlockGeneratorTests.cs` | Add tests for the new encodings; update `DecodeCapturedBlock10Payload` to use RepLayout decoder |

### Risks & Unknowns

- **Block 10 inner payload structure**: The 110-bit payload may contain multiple properties (PlayerState GUID, Pawn GUID, SpawnLocation, etc.) — we need the decoder to tell us exactly which handles are present and in what order.
- **Block 14 96-bit payload**: Only 3 properties fit in 96 bits (32-bit handle + 64-bit value each). Need to identify which 3.
- **The C++ spliced tail is 848 bits** across ALL blocks 0-16. We're only targeting blocks 8, 10, 14. The other blocks (0-7, 9, 11-13, 15) are already matching the capture.
- **Handle numbering**: The PC schema has handles 1-36, but the actual wire handles in the capture may differ. The C++ `write_content_block` uses `prop.handle` directly, so our C# schema handles must match.

### Questions for User

1. Do you have the decoded output from running `SpawnWireTailDecodeTests.DecodeTailV3ContentBlocks`? That would show exactly what's in blocks 10 and 14 right now, which would inform the ground-truth mappings.
2. For Block 10, the C++ MODERN format comment says "NO NumBits prefix between handle and value" — should I assume MODERN format (no SIP NumBits) for the inner property stream, or should I test both?
3. The user mentioned "generate real properties from schema rather than spliced captured tail bits" as the preferred approach. For the initial property values (SpawnLocation, PlayerState GUID, etc.), should I use the server-minted values from `PlayerNetGuidBlock` and `SpawnProfile`, or should I extract them from the captured fixture?