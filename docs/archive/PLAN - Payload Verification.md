## Phase 1 — Complete ReadContentBlockPayload Analysis (IDA)

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The plan below predates the verified topology. Step 4.2's "block 10 = nested V3 group with
> 6 inner sub-object descriptors" is disproven — block 10 is `[0][1]` actor-root + SIP(88)
> (2-byte `0xB1 0x00`) + 88-bit payload (106b). Verified: blocks 0–8 = `[0][0]` stubs (block 4 =
> SIP(1) stably=1, 11b; block 8 = SIP(33)); block 9 @4126 = `[0][0]` + 128-bit GUID
> (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` (140b, no block
> SIP); clean parse ends at bit 4372; blocks 11+ are capture garbage. See
> `INFO - V3 [1][0] Block Format.md` for the verified topology.

**Goal**: Map every block type handler in the client's V3 parser — no guessing.

| Step | Method | Deliverable |
|------|--------|-------------|
| 1.1 | Decompile `ReadContentBlockPayload` (the function that fails) in IDA | Complete decompiled function |
| 1.2 | Trace the block dispatch loop: how `[hasRep][bIsActor]` bit pairs select handler | Dispatch table mapping: `[0][0]`, `[0][1]`, `[1][0]`, `[1][1]` → sub-function |
| 1.3 | For each dispatch target, decompile the handler and identify: what it reads next (SIP, SerializeInt, bits), what data structures it populates, and for `[1][1]` blocks, whether it dispatches to **RepLayout reader** or **nested V3 group reader** | Per-block-type format spec |
| 1.4 | Identify the sub-object descriptor format: how are NetGUIDs/stably-named flags/dynamic flags encoded within `[0][0]` blocks | Sub-object descriptor format |
| 1.5 | Map the post-V3 RepLayout section format (handles 14/15/16+) — does it use the same `[handle][SIP(bits)][value]` as LEGACY? | Post-V3 format spec |

## Phase 2 — Dynamic Verification (x64dbg)

**Goal**: Confirm our payload is consumed bit-for-bit as the client expects.

| Step | Method | Deliverable |
|------|--------|-------------|
| 2.1 | Set breakpoint at the ReadContentBlockPayload entry. Dump the FBitReader state (buffer pointer, bit position, total bits). | Confirmed bit reader state at entry |
| 2.2 | Set breakpoints at each block dispatch handler (after the `[hasRep][bIsActor]` read). Log block index and header bits at each hit. | Sequence of blocks the client actually sees |
| 2.3 | For each block, log the raw payload bytes consumed. Compare against our generator output side-by-side. | Per-block payload comparison |
| 2.4 | Run twice: once with `UseCapturedBlock10=true`, once with `UseCapturedBlock10=false`. Note which block causes the first divergence in the sequence. | Regression point identification |
| 2.5 | If block boundaries diverge, trace backward byte-by-byte to find where the bit counts first differ. | Root cause bit position |

## Phase 3 — Schema Validation

**Goal**: Ensure every handle and property value is correct for AoCPlayerControllerBP_C.

| Step | Method | Deliverable |
|------|--------|-------------|
| 3.1 | Locate `AAoCPlayerController` replication property table in `.rdata` via IDA (array of FProperty pointers with rep_index ordering). Dump all property names, types, and rep indices. | Ground-truth PC property schema |
| 3.2 | Cross-reference rep_index → handle mapping (is handle = rep_index + 1, or different?) using IDA xrefs to the read path. | Handle assignment rule |
| 3.3 | For each handle in the schema, determine the correct default/init value for a newly-spawned PC using IDA cross-references to the CDO (Class Default Object) initialization. | Per-handle initial value table |
| 3.4 | Compare against `PcSchema.cs`. Fix any mismatches. | Updated PcSchema.cs |

## Phase 4 — Rewrite V3 Block Generator

**Goal**: Produce each block with correct format and content — no captured data spliced in.

| Step | Method | Deliverable |
|------|--------|-------------|
| 4.1 | Implement each block type as a typed builder based on the Phase 1 dispatch table. Emit the correct header bits, payload format, and sub-object descriptors. | Typed block builders (RepLayoutBlock, SubobjectDescriptorBlock, BoolInitBlock, NestedV3GroupBlock, etc.) |
| 4.2 | For block 10 specifically: implement nested V3 group format with 6 inner sub-object descriptors matching the capture's structure (each with correct GUIDs and stably-named flags derived from the schema). | Correct block 10 |
| 4.3 | For blocks 14/15 and post-V3 section: implement using the post-V3 format spec from Phase 1.5. | Correct post-V3 section |
| 4.4 | Remove `UseCapturedBlock10` toggle and all captured-data paths. | Clean generator |

## Phase 5 — Test-Driven Verification

**Goal**: Every block round-trips through the decoder identically. No manual comparison needed.

| Step | Method | Deliverable |
|------|--------|-------------|
| 5.1 | Write a test that generates the full payload, then decodes each block programmatically through `V3PayloadDecoder` and asserts structure matches expected schema. | Structural round-trip test |
| 5.2 | Write a test that compares the generated payload against the capture and asserts bit-for-bit equality. If divergences exist, the test fails with the exact block index and offset. | Regression guard test |
| 5.3 | Run `dotnet test` end-to-end — all 134+ tests green. | Green CI |

## Phase 6 — Live-Client Validation

| Step | Method | Deliverable |
|------|--------|-------------|
| 6.1 | Run server with corrected generator. Attach x64dbg. Verify the block header at line 436 now shows properly-decoded SIP values, not garbled hex. | Clean block header read |
| 6.2 | Confirm no ContentBlockFail. Client progresses past frame 950 to Pawn/PlayerState spawn processing. | Extended client log (frames 950+) |

---

**Unknwons**

- Block 10 - 110 bits of sub-object descriptors - are those descriptors correct for our PC (NetGUID 16777216, ServerId 60) since the capture came from a different server session with different GUIDs.
- Phase 1.3/1.4 should determine whether the sub-object descriptor values are GUID-based or static.
- If static - we use them directly. If they're GUID-dependent, we compute them from our NetGUID allocation.