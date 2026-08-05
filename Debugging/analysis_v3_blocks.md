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
| `[00]` | 0,0 | Sub-object replicator | SIP `NumPayloadBits` + advance — **same as `[01]`** (only the sub-object *fields* are read inside RCH) | Processed by `sub_3F2F820` |
| `[01]` | 0,1 | Channel replicator | `NumPayloadBits` SIP + advance | Processed by `sub_3F2F820` |
| `[10]` | 1,0 | 0 (error) | None (skipped) | Skipped by caller |
| `[11]` | 1,1 | 0 (error) | None (skipped) | Skipped by caller |

## Key Observations

- `ReadContentBlockHeader` only successfully returns for `[0x]` blocks. `[1x]` blocks cause it to return 0.
- For `[00]` blocks: the sub-object fields (subGuid, bStablyNamed, bIsDynamic, classObjId, bHasPayload) are read INSIDE the `vtable[832]` call — but the **payload is still read by the caller via SIP `NumPayloadBits` + `sub_14F5CB0`**, identical to `[01]`. Runtime-verified 2026-08-03 (the earlier "payload read inside vtable[832]" reading was falsified; see Runtime Verification below).
- For `[10]` blocks: bHasRepLayout=1 means `ReadContentBlockHeader` returns 0 immediately → the entire block is skipped as an error.
- The caller (`ProcessBunch`) has a loop that processes content blocks one by one. When a block returns 0, the loop skips to the next iteration.
- [11] blocks have payload that's read by a DIFFERENT code path (possibly the RepLayout reader, not the content block payload reader).

## Next Steps for Generator

Based on this analysis, our generator must produce:
- `[11]` blocks → these ARE valid blocks with payload (the ground truth confirms this). The content block parser SKIPS them, but they're read by the RepLayout system. We need to find the separate RepLayout reader path.
- `[01]` blocks → actor-root with SIP(numPayloadBits) + payload. This is the main property block.
- `[00]` blocks → dynamic sub-objects. The fields are read by vtable[832] (ClassConstructor).
- `[10]` blocks → stably-named sub-objects. These have `bHasRepLayout=1` so the content block parser skips them entirely.

## Runtime Verification (2026-08-03, live-client x64dbg trace)

Confirmed against the live `AOCClient-Win64-Shipping.exe` parser during a replay-mode capture
(6 log breakpoints, 15,685 batches, exact-to-the-bit closure):

- **Every `[0x]` block reads a SIP `NumPayloadBits` at `0x3F2DC35`, then carves a payload
  sub-reader (`sub_14F5CB0`)** — regardless of `[00]` vs `[01]`. `ApplyContentBlock` receives that
  sub-reader with `total == NumPayloadBits`, and `ReadFieldHeaderAndPayload` consumes `pos` from
  `0` to exactly `total`.
- **Header-size families** (RCP-entry → Block-payload pos delta):
  - `[01]` channel-actor — exactly `2` bits (block header) + `8`-bit SIP (numBits < 128) or
    `16`-bit SIP (numBits < 16384). Observed deltas: `10` and `18`.
  - `[00]` dynamic sub-object — `2` bits + variable sub-object fields (stable name / class id /
    flags) + the same `8`/`16`-bit SIP. Observed deltas: `139, 147, 269, 277`.
- **`numBits = 0` blocks** are empty `[01]` channel-actor updates (SIP(0)) — seen mid-batch and
  at batch ends.
- **Batch closure is exact**: `Σ (header + numBits)` per batch == batch `TotalBits` in all
  15,685 batches (e.g. a 7094-bit batch closes at exactly 7094).
- **No parse errors**: the FBitReader error byte (`+0x29`, bit 0x02) was never set across the
  whole capture.
- **`sub_3F2F820`'s `err` byte** logs `1` (bit 0 only) on every block — bit 0x02 never set.

### Open tension to resolve (relevant to `ContentBlockFail`)

The runtime proves every `[0x]` block has a trailing SIP `NumPayloadBits`. This conflicts with
`V3_Spawn_Wire_Format.md` §VERIFIED CORRECTION's claim that "No block-level SIP exists in ANY
verified block (0–10)". That offline fixture walk predates the live capture and its `[0][0]`
"13-bit stub" blocks need re-walking with this runtime grammar to determine whether they carry a
`SIP(0)` payload (which the live parser expects). See `V3_Spawn_Wire_Format.md` — the generator
was built to emit no trailing block SIP, so this bears directly on the live spawn failure.
