# V3 Content Block Parser Analysis

## Functions Found

### `sub_3F2C340` = `ReadContentBlockHeader` @ 0x3F2C340

Reads the 2-bit V3 content block header and dispatches:

1. **ReadBit → bHasRepLayout** (stored at `*a4` out param)
2. If `bHasRepLayout == 1`: Return 0 (error — this function only handles `[0x]` blocks)
3. **ReadBit → bIsChannelActor**
4. If `bIsChannelActor == 1`: Return `channel->RepKey` (replicator) — this is `[01]` branch
5. If `bIsChannelActor == 0`: Continue parsing sub-object (`[00]` or `[10]` branch):
   - Calls `vtable[832/0x340]` → `ClassConstructor`-like call to create sub-object
   - Returns the created sub-object replicator

### `sub_3F2DA40` = `ReadContentBlockPayload` @ 0x3F2DA40

Orchestrates full block reading:

1. Calls `ReadContentBlockHeader` → gets replicator + bHasRepLayout flag
2. If `bHasRepLayout == 1` (`[1x]`):
   - Calls `sub_14F5CB0(a3, bunch, 0)` → skip 0 payload bits (no-op)
   - Returns 0 (error / skip)
3. If `bHasRepLayout == 0` (`[0x]`):
   - Calls `vtable[408/0x198]` → read `NumPayloadBits` (SIP-encoded)
   - Calls `sub_14F5CB0(a3, bunch, numPayloadBits)` → advance reader by payload bits
   - Returns the replicator from `ReadContentBlockHeader`

## Block Type Handling Summary

| Block | Bits | `RCH` result | Payload read | Caller handling |
|-------|------|-------------|-------------|-----------------|
| `[00]` | 0,0 | Sub-object replicator | Via RCH (sub-object fields) | Processed by `sub_3F2F820` |
| `[01]` | 0,1 | Channel replicator | `NumPayloadBits` SIP + advance | Processed by `sub_3F2F820` |
| `[10]` | 1,0 | 0 (error) | None (skipped) | Skipped by caller |
| `[11]` | 1,1 | 0 (error) | None (skipped) | Skipped by caller |

## Key Observations

- `ReadContentBlockHeader` only successfully returns for `[0x]` blocks. `[1x]` blocks cause it to return 0.
- For `[00]` blocks: the sub-object fields (subGuid, bStablyNamed, bIsDynamic, classObjId, bHasPayload, payload) are read INSIDE the `vtable[832]` call, not by a separate reader.
- For `[10]` blocks: bHasRepLayout=1 means `ReadContentBlockHeader` returns 0 immediately → the entire block is skipped as an error.
- The caller (`ProcessBunch`) has a loop that processes content blocks one by one. When a block returns 0, the loop skips to the next iteration.
- [11] blocks have payload that's read by a DIFFERENT code path (possibly the RepLayout reader, not the content block payload reader).

## Next Steps for Generator

Based on this analysis, our generator must produce:
- `[11]` blocks → these ARE valid blocks with payload (the ground truth confirms this). The content block parser SKIPS them, but they're read by the RepLayout system. We need to find the separate RepLayout reader path.
- `[01]` blocks → actor-root with SIP(numPayloadBits) + payload. This is the main property block.
- `[00]` blocks → dynamic sub-objects. The fields are read by vtable[832] (ClassConstructor).
- `[10]` blocks → stably-named sub-objects. These have `bHasRepLayout=1` so the content block parser skips them entirely.
