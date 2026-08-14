# Active Plans — Consolidated

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The plans below were authored against earlier (misaligned) walkers. The following superseded claims are retained as historical context but are **marked SUPERSEDED**:
>
> - **Block 10 is `[0][1]` actor-root + SIP(88) + 88-bit payload (106b)** — NOT a nested V3 group with 6 inner sub-object descriptors as Phase 4.2 originally planned.
> - **Verified capture blocks: 0–10 only.** Block 9 @4126 = `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` (140b, no block SIP); block 10 @4266 = `[0][1]` + SIP(88) 2-byte `0xB1 0x00` + 88-bit payload, 106b; blocks 0–8 = `[0][0]` stubs, block 4 = SIP(1) stably=1, 11b; block 8 = SIP(33). Clean parse ends at **bit 4372**; blocks 11+ are capture garbage.
> - **"Block 16 (GlobalGMCommands) — RE-ADDED" is FALSE for the capture**: block 16 is a `[0][0]` stub; the 524-bit GlobalGMCommands sub-object only appears in truncated-tail interpretation ([HYPOTHESIS]).
> - **"payloadBits = 4428 (ends exactly at block 15)" is superseded**: the clean parse ends at 4372 (block 10 end). 4428 was an artifact of the misaligned walker.
> - **"Block 8 (8 bits) and block 14 (96 bits)" are wrong**: block 8 is `[0][0]` SIP(33) 13b; block 14 is a `[0][0]` stub.
> - **Block 10 is `[0][1]` not `[1][1]`** — the "block 10 fully consumed / DecodeRepLayoutStream" claim was based on `[1][1]` misalignment.
> - **Per-block SIP after `[0][0]` blocks does NOT exist in the capture** (stably=1 block 4 and bNew=1 block 9 have no block SIP) — contradicts the "SIP(payloadBits) always read" bullet.
>
> See `docs/archive/INFO - V3 [1][0] Block Format.md` for the verified topology. Phase 4.2 of the Payload Verification Plan is **SUPERSEDED** — the corrected block 10 format is documented above.
>
> **Scope**: This VERIFIED CORRECTION applies specifically to §1 (Payload Verification Plan) content. §2 (Client ACK Handling) and §3 (V3 Content Block Format Specification) are separate analyses.

---

## §1 Payload Verification Plan

### Phase 1 — Complete ReadContentBlockPayload Analysis (IDA)

**Goal**: Map every block type handler in the client's V3 parser — no guessing.

| Step | Method | Deliverable |
|------|--------|-------------|
| 1.1 | Decompile `ReadContentBlockPayload` (the function that fails) in IDA | Complete decompiled function [see §3] |
| 1.2 | Trace the block dispatch loop: how `[hasRep][bIsActor]` bit pairs select handler | Dispatch table mapping: `[0][0]`, `[0][1]`, `[1][0]`, `[1][1]` → sub-function [see §3.2] |
| 1.3 | For each dispatch target, decompile the handler and identify: what it reads next (SIP, SerializeInt, bits), what data structures it populates, and for `[1][1]` blocks, whether it dispatches to **RepLayout reader** or **nested V3 group reader** | Per-block-type format spec [see §3.4–§3.5] |
| 1.4 | Identify the sub-object descriptor format: how are NetGUIDs/stably-named flags/dynamic flags encoded within `[0][0]` blocks | Sub-object descriptor format [see §3.3] |
| 1.5 | Map the post-V3 RepLayout section format (handles 14/15/16+) — does it use the same `[handle][SIP(bits)][value]` as LEGACY? | Post-V3 format spec [see §3.7] |

**[CONFIRMED] LEGACY format (`[1][1]` RepLayout):** `sub_3F2DC60` (ReadPropertyChangeHeader) reads `[SerializeInt(handle, MAX=37)][SIP(payloadBits)][value]`. `ActorRootReader.DecodeProperties` and `WriteRepLayoutBlock` now match this format. 3 RepLayout decoder tests pass (block 10 fully consumed, capture structural comparison matches).

**[IMPLEMENTED (Phase 2)] Actor-root format (`[0][1]` blocks):** `ActorRootReader.Decode` (port of `sub_1444E55B0` / ReceiveProperties_r) — uses `ReadIntPacked` (SIP/vtable[408]) for both command indices and value sizes: `[SIP(cmdIndex+1)] [SIP(valueBits)] [value]` with `SIP(0)` terminator. The legacy `DecodeActorRootStream`/`V3PayloadDecoder` were removed in Phase 2 (2e).

**[CONFIRMED] Two different vtable functions:**
- `vtable[400]` (offset 0x190) = `SerializeInt(this, &value, max)` — bounded bits, `ceil(log2(max))`. Used for LEGACY handles.
- `vtable[408]` (offset 0x198) = `ReadIntPacked(this, &value)` — LSB SIP bytes. Used for LEGACY payload sizes AND all actor-root reads.
The earlier "MSB-vs-LSB encoding" diagnosis was incomplete; those are genuinely separate virtual functions with different call signatures.

---

### Phase 2 — Dynamic Verification (x64dbg)

**Goal**: Confirm our payload is consumed bit-for-bit as the client expects.

| Step | Method | Deliverable |
|------|--------|-------------|
| 2.1 | Set breakpoint at the ReadContentBlockPayload entry. Dump the FBitReader state (buffer pointer, bit position, total bits). | Confirmed bit reader state at entry |
| 2.2 | Set breakpoints at each block dispatch handler (after the `[hasRep][bIsActor]` read). Log block index and header bits at each hit. | Sequence of blocks the client actually sees |
| 2.3 | For each block, log the raw payload bytes consumed. Compare against our generator output side-by-side. | Per-block payload comparison |
| 2.4 | Run twice: once with `UseCapturedBlock10=true`, once with `UseCapturedBlock10=false`. Note which block causes the first divergence in the sequence. | Regression point identification |
| 2.5 | If block boundaries diverge, trace backward byte-by-byte to find where the bit counts first differ. | Root cause bit position |

---

### Phase 3 — Schema Validation

**Goal**: Ensure every handle and property value is correct for AoCPlayerControllerBP_C.

| Step | Method | Deliverable |
|------|--------|-------------|
| 3.1 | Locate `AAoCPlayerController` replication property table in `.rdata` via IDA (array of FProperty pointers with rep_index ordering). Dump all property names, types, and rep indices. | Ground-truth PC property schema |
| 3.2 | Cross-reference rep_index → handle mapping (is handle = rep_index + 1, or different?) using IDA xrefs to the read path. | Handle assignment rule |
| 3.3 | For each handle in the schema, determine the correct default/init value for a newly-spawned PC using IDA cross-references to the CDO (Class Default Object) initialization. | Per-handle initial value table |
| 3.4 | Compare against `PcSchema.cs`. Fix any mismatches. | Updated PcSchema.cs |

---

### Phase 4 — Rewrite V3 Block Generator

**Goal**: Produce each block with correct format and content — no captured data spliced in.

| Step | Method | Deliverable |
|------|--------|-------------|
| 4.1 | Implement each block type as a typed builder based on the Phase 1 dispatch table. Emit the correct header bits, payload format, and sub-object descriptors. | Typed block builders (RepLayoutBlock, SubobjectDescriptorBlock, BoolInitBlock, NestedV3GroupBlock, etc.) |
| 4.2 | **[SUPERSEDED — see top banner]** For block 10 specifically: implement nested V3 group format with 6 inner sub-object descriptors matching the capture's structure (each with correct GUIDs and stably-named flags derived from the schema). → Block 10 is `[0][1]` actor-root + SIP(88) + 88-bit payload, NOT a nested V3 group. | Correct block 10 |
| 4.3 | For blocks 14/15 and post-V3 section: implement using the post-V3 format spec from Phase 1.5. | Correct post-V3 section |
| 4.4 | Remove `UseCapturedBlock10` toggle and all captured-data paths. | Clean generator |

---

### Phase 5 — Test-Driven Verification

**Goal**: Every block round-trips through the decoder identically. No manual comparison needed.

| Step | Method | Deliverable |
|------|--------|-------------|
| 5.1 | Write a test that generates the full payload, then decodes each block programmatically through `ActorRootReader` and asserts structure matches expected schema. | Structural round-trip test |
| 5.2 | Write a test that compares the generated payload against the capture and asserts bit-for-bit equality. If divergences exist, the test fails with the exact block index and offset. | Regression guard test |
| 5.3 | Run `dotnet test` end-to-end — all 134+ tests green. | Green CI |

---

### Phase 6 — Live-Client Validation

| Step | Method | Deliverable |
|------|--------|-------------|
| 6.1 | Run server with corrected generator. Attach x64dbg. Verify the block header at line 436 now shows properly-decoded SIP values, not garbled hex. | Clean block header read |
| 6.2 | Confirm no ContentBlockFail. Client progresses past frame 950 to Pawn/PlayerState spawn processing. | Extended client log (frames 950+) |

---

### Unknowns

- **Block 10** — now verified as `[0][1]` actor-root with SIP(88) + 88-bit payload (106 bits). The old "110 bits of sub-object descriptors" interpretation was from a misaligned bit-walker.
- **Phase 1.3/1.4** — should determine whether the sub-object descriptor values are GUID-based or static. (Relevant for non-actor-root blocks.)

---

## §3 V3 Content Block Format Specification (Phase 1 Deep Dive)

> This section contains the detailed IDA analysis of V3 content block parsing functions.
> It supplements the high-level plans in §1 and §2 with concrete decompiled function analysis.

### 3.1 Target Functions

| RVA | Size | Symbol | Purpose |
|-----|------|--------|---------|
| `0x3F2A2A0` | 3952B | `ReceivedBunch` | UActorChannel::ReceivedBunch — drives V3 content block loop |
| `0x3F2C340` | 5873B | `ReadContentBlockHeader` | Reads the 2-bit block header + sub-object path |
| `0x3F2DA40` | 530B | `ReadContentBlockPayload` | Orchestrates header read + SIP payload + sub-reader creation |
| `0x3F2DC60` | 1917B | `ReadFieldHeaderAndPayload` | Reads one LEGACY-format RepLayout field pair |
| `0x3F2F820` | ~2000B | `ApplyContentBlock` | Applies block payload through replicator |
| `0x44E4620` | 1048B | `ReceiveRPC` | RPC function handler — dispatches sub-reader to function implementation |
| `0x4412750` | 1310B | `ClientRestart_Implementation` | ClientRestart RPC implementation — handles pawn possession |

### 3.2 V3 Content Block Wire Format

Every block in the stream has this structure:

```
[1 bit: isChannelActor]  (Bit 0)
[1 bit: hasRep]          (Bit 1)
[SIP: numPayloadBits]    (always present)
[numPayloadBits: payload data]
```

**Confirmed**: `hasRep` does NOT control whether `SIP(numPayloadBits)` is read.
ReadContentBlockPayload ALWAYS reads SIP(numPayloadBits) from the underlying
bunch reader via `vtable[408]` (ReadIntPacked), then creates a sub-reader over
those bits. The `hasRep` bit only determines which replicator is returned:
- `hasRep=0`: ReadContentBlockHeader calls `vtable[832]` to create a **sub-object
  replicator** by reading sub-object path info from the reader.
- `hasRep=1`: ReadContentBlockHeader immediately returns the **actor's root
  replicator** from `channel + 0x88` (`channel->Actor->Replicator`).

The `isChannelActor` bit is returned via `*a4` to the caller (ReceivedBunch),
which passes it as the `isNewActor` flag to `ApplyContentBlock`. It triggers
channel-initialization code (marking the channel as initialized, reading
a CRC-comparison bit + optional 4-byte CRC for the non-LEGACY path).

#### Bit Order Confirmed

IDA assembly at `ReadContentBlockHeader`:
```
0x3F2C36D: mov rdi, r9          ; rdi = a4 (4th param = isChannelActor output)
0x3F2C370: mov rbx, r8          ; rbx = a3 (3rd param = hasRep output, UNUSED)
0x3F2C39B: mov [rbx], r15b      ; *a3 = 0 (hasRep initialized to false, NEVER updated)
0x3F2C3F8: mov [rdi], bl        ; *a4 = first_bit → isChannelActor
... second bit read ...
0x3F2C592: test bl, bl           ; second_bit → hasRep
0x3F2C594: jz loc_3F2C5A2       ; 0 → create sub-object
0x3F2C596: mov rax, [r13+0x88]  ; 1 → return actor replicator immediately
```

**Critical**: The `*a3` (hasRep output parameter) is set to 0 at the function
entry and **never written again**. ReadContentBlockPayload's `if (v22)` check
is a dead branch — it's always false. This means:

- SIP(numPayloadBits) is **always** read after the 2-bit header
- The 0-bit sub-reader path for hasRep=1 blocks does NOT exist in practice
- ReadContentBlockPayload **always** returns the replicator from ReadContentBlockHeader
  (non-null for both hasRep=0 and hasRep=1 cases)

#### Block Type Summary

| Wire bits [isChan][hasRep] | Generator comment | Meaning |
|---|---|---|
| `[0][0]` | `[0][0]` | Dynamic sub-object stub (read sub-path + SIP + payload) |
| `[1][0]` | `[0][1]` | Channel actor root block (SIP + payload) |
| `[0][1]` | `[1][0]` | Stably-named sub-object (read sub-path + SIP + payload) |
| `[1][1]` | `[1][1]` | Actor RepLayout block (SIP + payload decoded with root replicator) |

> **Correction (2026-07-30 bit-walk):** The table above shows the general block type mapping.
> However, the verified PC spawn capture (block 10 @4266) uses `[0][1]` as an **actor-root**
> block (SIP(88) + 88-bit payload), NOT a stably-named sub-object. This is a documented
> exception — the `[0][1]` = stably-named rule applies to the general case, but block 10
> was misidentified by the old misaligned walker. See the VERIFIED CORRECTION banner at
> the top of this document (§1).

> Note: The generator comments `[hasRep][isChannelActor]` use the opposite
> ordering. The comments are reversed relative to the wire order.

### 3.3 Sub-Object Path Format (ReadContentBlockHeader vtable[832])

When `hasRep=0`, `vtable[832]` is called with the bunch reader and creates a
sub-object replicator. The sub-object path data is consumed from the reader:

```
[SIP: subObjectGuid]       → FIntrepidNetworkGUID (ObjectId, ServerId, Randomizer)
[1 bit: bStablyNamed]
```

If `bStablyNamed = 0` (dynamic sub-object), additional fields follow:
```
[1 bit: bNew]
if bNew: [SIP: classGuid]
[1 bit: hasPayload]
if hasPayload: [SIP: payloadBits] [payloadBits: payload data]
```

If `bStablyNamed = 1`:
```
(no additional fields before SIP(payloadBits) from ReadContentBlockPayload)
```

### 3.4 Actor Root Block Format

When `isChannelActor=1` and `hasRep=0`:

```
[2-bit header]
[SIP: numPayloadBits]   ← consumed by ReadContentBlockPayload
[payload: see below]
```

The payload format depends on the connection flag at `connection+0xF0 & 1`:

#### LEGACY Path (flag = 1)

Used via `vtable[400]` (SerializeInt handle read) + handle-table lookup.
```
ReadContentBlockHeader:
  → vtable[832] creates sub-object (reads sub-path from actor's properties)

ApplyContentBlock (sub_3F2F820) loop:
  ReadFieldHeaderAndPayload:
    [SerializeInt(handle, max=handleTableSize)]
    [SIP: numValueBits]
    [numValueBits: value data]
```

#### Non-LEGACY Path (flag = 0)

**V3 format** — uses flat command-block array.
```
ApplyContentBlock loop:
  ReadFieldHeaderAndPayload:
    [SerializeInt(handle, max=firstCmdIndex + 1 + numCmds)]
    [SIP: numValueBits]
    [numValueBits: value data]
```

### 3.5 ReadFieldHeaderAndPayload (sub_3F2DC60) Detail

Parameters:
- a1: FRepLayout / connection state
- a2: replicator (used for debug name)
- a3: replication instance (v79 from `sub_1637400(v13+528, a1+72)`)
- a4: handle table (from `sub_3F24AD0`, NULL for non-LEGACY path)
- a5: sub-reader (the V3 block payload)
- a6: output = pointer to property handle
- a7: short-lived value sub-reader

Branch at `*(a1+72+240) & 1` (actually `*(connection+0xF0) & 1`):

#### LEGACY (flag=1, a4 must be non-null):
```
SerializeInt(handle, max=*(a4+32))       → vtable[400]
lookup: *(a4+24) + 40*handle → property entry → r8d = entry[20] (property index)
hash-table lookup through a3's hash chain for property FField
output handle → *a6
SIP(numValueBits)                         → vtable[408]
create value sub-reader: sub_14F5CB0(a7, a5, numValueBits)
return 1
```

#### Non-LEGACY (flag=0):
```
SerializeInt(handle, max=*a3 + 1 + a3[10])  → vtable[400]
walk a3's command blocks to find the property:
  while (handle < block_start || handle >= block_start + block_count)
    next block
  property = block[4] + 24 * (handle - block_start)
output property → *a6
SIP(numValueBits)                             → vtable[408]
create value sub-reader: sub_14F5CB0(a7, a5, numValueBits)
return 1
```

#### Termination — NO special terminator value

The function does NOT use `SIP(0)` or any other sentinel value to signal end
of fields. The only termination condition is `handle >= MAX`:

- **LEGACY path**: max = `*(a4 + 32)` (handle table size). Read returns 0
  when handle ≥ this size.
- **Non-LEGACY path**: max = `*a3 + 1 + a3[10]` (command block range). Read
  returns 0 when handle ≥ this range.

There is **no framing between consecutive field commands**. After processing
one field's `[value data]`, the next field's `SerializeInt(handle, MAX)` is
read immediately from the next bit in the sub-reader.

**Consequence for the emulator**: Writing `SIP(0)` (value 0) between fields
causes the next `ReadFieldHeaderAndPayload` iteration to read handle 0 via
`SerializeInt(0, 4096)`. Since 0 < MAX, this is treated as a valid field
lookup — it does NOT terminate the loop. The resulting lookup finds no
command block entry for handle 0, producing `"Invalid replicated field 0"`.

#### Return values:
- 1: successfully read one field (handle + value)
- 0: end of block (no more fields), or error

### 3.6 Key Findings for ContentBlockFail Debugging

1. **`hasRep` does NOT skip SIP reading.** The `if (v22)` dead branch in
   ReadContentBlockPayload means ALL blocks have SIP(numPayloadBits) read from
   the bunch. The hasRep bit only affects which replicator is returned.

2. **Blocks `[11]` and `[10]` both read SIP+payload.** The payload for `[11]` blocks
   (actor RepLayout) is decoded through the actor's root replicator, while `[10]`
   blocks (actor root) go through the sub-object replicator.

3. **The `connection+0xF0 & 1` flag** controls whether LEGACY handle tables or
   V3 flat command blocks are used for decoding. If this flag is SET (LEGACY)
   but no handle table exists, ReadFieldHeaderAndPayload errors immediately.

4. **Channel initialization** for new actor blocks (`isChannelActor=1`) calls
   `sub_44E4A40` which reads a diff/CRC bit and possibly 4 bytes from the
   sub-reader. If the payload data at this position doesn't match expectations,
   this could cause state corruption.

5. **Post-V3 RepLayout** is a raw LEGACY-format property stream after the V3
   end marker. It has no block wrapper: just `[SerializeInt(handle)] [SIP(value)] [value bits]`.

### 3.7 Post-V3 RepLayout Root Cause Analysis (ContentBlockFail)

#### Problem

The emulator's `PcV3BlockGenerator.WritePostV3RepLayout` writes LEGACY-format
property data (handle 14 = PlayerState NetGUID) directly after the V3 end marker
`[0][1] SIP(0)` at the tail of the bunch data. The `ReceivedBunch` V3 block loop
reads blocks until the bunch's declared data is fully consumed. Since the Post-V3
data is included in `payloadBits` (the bunch's declared bit count), the loop
encounters these bits after the end marker and tries to parse them as a V3 block.

#### The Crash Sequence

1. Blocks 0-15 are consumed successfully (byte-identical with capture).

2. End marker `[0][1] SIP(0)` is read:
   - `ReadContentBlockHeader`: bit0=0 (isChannelActor=false), bit1=1 (second_bit=1)
     → returns actor replicator from `channel+0x88` immediately
   - `ReadContentBlockPayload`: reads SIP(0)=0 bits from bunch, creates 0-bit
     sub-reader
   - `ReceivedBunch`: sub-reader has 0 bits → skip application
   - Bunch check: still has 150 bits remaining → continue loop

3. **The Post-V3 data is read as a V3 block header.**
   The first 2 bits of `WriteSerializeInt(14, 37)` (which encodes handle 14 in
   6 bits LSB-first: bits `[0,1,1,1,0,0]`) form:
   ```
   bit0 = 0 → isChannelActor = false
   bit1 = 1 → second_bit = 1 → return actor replicator
   ```
   This produces wire pattern `[0][1]`.

4. `ReadContentBlockHeader` interprets this as an actor-root block and returns
   the actor replicator. `ReadContentBlockPayload` reads `SIP(numPayloadBits)`
   from the **remaining 4 bits** of the SerializeInt encoding, which merges into
   the beginning of the `SIP(valueSize)` encoding. The resulting numPayloadBits
   value is garbage.

5. A sub-reader is created with the garbage bit count. The sub-reader data starts
   at bit-position 2 within the SerializeInt — the first 2 of the 6-bit handle
   encoding were already consumed as the block header. The remaining data is
   truncated and misaligned.

6. `ApplyContentBlock` enters `ReadPropertyChangeHeader` loop (a4=false, no new-
   actor init). It reads `ReadSerializeInt(handle, MAX=37)` from the misaligned
   sub-reader. The first 4 bits are the remainder of the original SerializeInt
   (bits `[1,1,0,0]`) followed by the first 2 bits of the `SIP(valueSize)` byte.
   The resulting 6-bit value is a garbage handle that doesn't exist in the property
   table → read error → `Bunch.IsError() == TRUE` → `ContentBlockFail`.

#### The True Sequence (Real Server)

The real server does NOT use a Post-V3 naked section. The captured data has V3
blocks 0-16 (block 16 is a `[0][0]` dynamic sub-object for GlobalGMCommands),
followed by what appears to be truncated data beyond the capture boundary. The
LEGACY PlayerState handle (14) in the Post-V3 section is the emulator's invention
— it was extracted from the C++ reference's `WritePostV3RepLayout` call, but that
function may not be reached in production (gated by conditions not yet triggered).
The V3 stream terminates naturally when the bunch's declared data is fully consumed,
without requiring a `[0][1] SIP(0)` end marker.

#### Fix

**Wrap the Post-V3 LEGACY data in a proper V3 block header.** Replace:
```
blocks 0-15 | [0][1] SIP(0) | naked LEGACY SI(14,37) SIP(n) value
```
With:
```
blocks 0-15 | [0][1] SIP(legacyBits) [SI(14,37) SIP(n) value] | [0][1] SIP(0)
```

The `[0][1]` block header format (isChannelActor=0, second_bit=1) returns the
actor replicator without sub-object path reading, and the sub-reader contains
only the LEGACY property stream at correct alignment. `ReadPropertyChangeHeader`
sees the complete `[SI(handle)][SIP(bits)][value]` sequence without corrupted
prefix bits.

After the Post-V3 block, the `[0][1] SIP(0)` end marker cleanly terminates the
stream. The bunch is then fully consumed and the loop exits naturally.

#### Block Type Validation

For this fix to work, the `connection+0xF0 & 1` flag must be set to 1 (LEGACY),
which is confirmed because block 10's captured data uses LEGACY handle encoding
(`[SI(9,37)][SIP(14)][empty ByteArray value]` + terminator `SI(0,37)`). If the
flag were 0 (V3 flat command blocks), block 10 would also fail on the real client.

### 3.8 ClientRestart RPC Confirmation

IDA decompilation confirms `ClientRestart` exists in AOC's PlayerController class
and is the correct RPC for pawn possession.

#### Implementation Location

`sub_4412750` at RVA `0x4412750` is `ClientRestart_Implementation`. Confirmed by
the log format string at `loc_441279F`:
```
"ClientRestart_Implementation %s"
```
The `%s` is the NewPawn parameter's object name (resolved via `sub_150CFA0` from
the `UObject` pointer in a2).

#### Implementation Behavior (assembly analysis)

```
1. Pre-call vtable[296] → PreImplementation/setup
2. Set a1[133] = 0
3. Call vtable[274](a1, a2) → bind new Pawn (a2 = NewPawn NetGUID)
4. If old pawn has bTearOff flag: call sub_3EFA540
5. Call vtable[274](a1, NULL) → disown old pawn
6. Call vtable[502](a1, pawn) → set PC's pawn reference
7. Call sub_4345000(pawn, a1) → Possess/SetPawn
8. If state < 4: call vtable[267](a1, 0x140) → function index/state update
9. If local player: call vtable[514](a1, pawn) + vtable[532](a1) → post-process
```

#### Wire Handle

The possession bunch in the real captured tail uses wire handle 45 as the first
field command. This handle resolves through the PlayerController's command blocks
to a function entry (entry LSB = 0), which dispatches to `sub_44E4620` (ReceiveRPC)
and ultimately calls `ClientRestart_Implementation`. Handle 173 (CIC) and handle 13
(PlayerState link) also dispatch through the same RPC path.

#### Sub-Reader Format for ClientRestart

`ClientRestart` has **1 parameter**: `FIntrepidNetworkGUID NewPawn` (128 bits).
Per `sub_44E4620`'s rule for single-param functions (`*(a4+48) == 1`):

```
[SI(45, 4096)] [SIP(128-bit sub-reader)] [128-bit GUID value]
```

- No SIP(parameterIndex) prefix — the parameter data starts at sub-reader offset 0
- No 1-bit advance between handle and SIP
- No SIP(0) terminator after the value — the field loop terminates when the
  sub-reader is fully consumed or the next handle ≥ MAX
- No 8-bit ExportFlags padding after the GUID

This differs from the emulator's current `BuildPossessionInner` which inserts:
`1-bit + SIP(1) + SIP(136) + 8-bit pad + SIP(0)` — all extra framing that
the client's `ReadFieldHeaderAndPayload` + `ReceiveRPC` do not expect.

---

## §2 Client ACK Handling Plan

### Current State Assessment

| Component | C++ Status | C# Status | Gap |
|-----------|-----------|-----------|-----|
| NMT state machine (Hello→Join) | ✅ | ✅ | None |
| Sequence tracking (`InAckSeq`, `ClientAckOfServerSeq`) | ✅ | ✅ | None |
| Per-channel `LastOutgoingReliableChSeq` | ✅ | ✅ (exists but unused) | Wiring |
| `MapLoaded` detection | ✅ | ✅ | None |
| `CaptureMachineUniqueId` | ✅ | ✅ | None |
| **ClientAckGoodMove** | ⚠️ disabled | ❌ not implemented | Full |
| **ClientAckUpdateLevelVisibility (SULV ACK)** | ⚠️ disabled | ❌ not implemented | Full |
| **PendingSulvAck queue** | ✅ | ❌ not implemented | Full |
| **reactive ClientRestart** | ⚠️ disabled | ❌ not implemented | Full |
| **Outgoing chSeq scanner** | ✅ | ❌ not implemented | Full |

---

### Architecture Overview

The C++ reference uses a **multi-bunch parsing loop** inside `handle_game_data` → `try_parse_bunch` that:
1. Iterates all bunches in a single game-data packet
2. Extracts NMT opcodes, ServerMove timestamps, and SULV signatures
3. Collects per-bunch metadata for post-processing

The C# `GameServer.HandleGameData` currently:
1. Parses the packet with `GamePacketParser`
2. Creates a bunch reader at `BunchStartBit`
3. Uses `NmtDispatcher.Identify()` to identify the **first** NMT opcode
4. Dispatches to `ProcessNmt()` for state machine advancement

**Key gap:** C# only reads the first NMT opcode and discards the rest. It has no mechanism to scan for ServerMove or SULV bunches.

---

### Task 0 — Prerequisite: Add `GetBytesAt` to `Ue5BitReader`

**File:** `Aoc.Protocol/Wire/Ue5BitReader.cs` (modify)

**Purpose:** Provide a method to read bits at an arbitrary bit-offset without advancing the reader's position. BunchScanner needs this to extract payload bytes for ServerMove/SULV detection.

```csharp
/// <summary>
/// Read <paramref name="bitCount"/> bits starting at <paramref name="bitOffset"/>
/// and return them as a byte array (LSB-first within each byte). Does NOT advance
/// the reader's Position.
/// </summary>
public byte[] GetBytesAt(int bitOffset, int bitCount)
{
    var result = new byte[(bitCount + 7) / 8];
    for (int i = 0; i < bitCount; i++)
    {
        int byteIdx = (bitOffset + i) >> 3;
        int bitIdx = (bitOffset + i) & 7;
        if (byteIdx < Data.Length)
        {
            result[i >> 3] |= (byte)((Data[byteIdx] >> bitIdx) & 1);
        }
    }
    return result;
}
```

**Tests:** `Ue5BitReaderTests.cs` — round-trip, boundary offsets, bit-counts not aligned to byte.

---

### Task 1 — Bunch Scanner (Foundation)

**File:** `Aoc.GameServer/Wire/BunchScanner.cs` (new)

**Purpose:** Parse all bunches in a game-data packet and extract metadata without consuming the reader.

**What it does:**
```csharp
public sealed class BunchScanResult
{
    public List<NmtOpcode> NmtOpcodes { get; }
    public List<uint> ChIndexes { get; }
    public List<bool> IsReliable { get; }
    public List<int> BunchDataBitsList { get; }
    public List<ulong> ServerMoveTimestamps { get; }  // set if detected
    public List<(string PackageName, uint ChIndex)> SulvAcks { get; }  // set if detected
}

public static class BunchScanner
{
    // Returns scan result without consuming the reader
    public static BunchScanResult Scan(ReadOnlySpan<byte> bunchData, int dataBits);
}
```

**Bunch header parsing** — delegate to `NmtDispatcher.SkipHeader` (or `NmtBunchHeader.Parse`) which already implements the full header layout (control/open/close/paused/reliable/chIndex/exports/guids/partial/chSeq/ChName/BDB). Do NOT reimplement the header layout — BunchScanner should call the existing parser and use the returned `NmtBunchHeader`.

**ServerMove detection** (lines 4633-4651):
- Condition: `!bReliable && !bCtrl && bunchDataBits == 230 && payloadBytes.Length >= 12`
- Extract 36-bit timestamp:
  - `ts_lo = bytes[7] | (bytes[8] << 8) | (bytes[9] << 16) | (bytes[10] << 24)`
  - `ts_hi = bytes[11] & 0x0F`
  - `timestamp = ts_lo | ((ulong)ts_hi << 32)`

**SULV detection** (lines 4459-4469):
- Condition: `payloadBytes.Length >= 32`
- Scan for 12-byte ASCII signature: `_Generated_/`
- Extract package name: read forward until non-printable ASCII (null, <32, or >=127)

**Multi-bunch loop:**
```
while (bunchOff + 20 <= dataBits)
{
    uint prevOff = bunchOff;
    NmtBunchHeader? header = nmtDispatcher.ParseHeader(ref reader, bunchOff);
    if (header == null) break;

    // Extract payload bytes for ServerMove/SULV detection
    int payloadBits = header.BunchDataBits;
    byte[] payloadBytes = reader.GetBytesAt(bunchOff, payloadBits);

    // Collect NMT opcode (only the first one advances state in HandleGameData)
    if (header.Control && payloadBytes.Length > 0)
    {
        nmtOpcodes.Add((NmtOpcode)payloadBytes[0]);
    }

    // Check ServerMove
    if (!header.Reliable && !header.Control && payloadBits == 230 && payloadBytes.Length >= 12)
    {
        // extract 36-bit timestamp
    }

    // Check SULV
    if (payloadBytes.Length >= 32)
    {
        // scan for "_Generated_/"
    }

    bunchOff += header.BunchDataBits;
    if (bunchOff == prevOff) break; // safety
}
```

**Tests:** `BunchScannerTests.cs` — round-trip parse of captured bunches, ServerMove detection, SULV detection, multi-bunch packet.

---

### Task 1.5 — Extract `WriteReplicationBunchHeader` helper from NmtBuilder

**File:** `Aoc.GameServer/Wire/NmtBuilder.cs` (modify)

**Purpose:** Create a shared helper that writes the common replication bunch header (bControl, bIsRepPaused, bReliable, ChIndex, bExports, bGuids, bPartial, ChSeq, ChName, BDB) without NMT-specific ChName defaults. All three ACK builders (GoodMove, SULV, ClientRestart) should use this instead of 10+ lines of manual `WriteBits`. This also eliminates the risk of header drift between builders.

```csharp
/// <summary>
/// Write a replication-bunch header (non-NMT). Used by all replication ACK
/// builders. Writes bControl, bIsRepPaused, bReliable, ChIndex, bExports,
/// bGuids, bPartial, ChSeq (10 bits, only when reliable), ChName, and BDB.
/// Returns the bit position of the BDB field so the caller can back-fill.
/// </summary>
public static int WriteReplicationBunchHeader(
    Ue5BitWriter writer,
    bool control, bool open, bool close,
    bool reliable, uint chIndex,
    ushort? chSeq, bool chName,
    string? chNameValue = null)
{
    // bControl
    writer.WriteBit(control ? 1u : 0u);
    if (control)
    {
        writer.WriteBit(open ? 1u : 0u);
        writer.WriteBit(close ? 1u : 0u);
    }
    // bIsRepPaused
    writer.WriteBit(0);
    // bReliable
    writer.WriteBit(reliable ? 1u : 0u);
    // ChIndex via SIP
    writer.WriteSip(chIndex);
    // bExports, bGuids, bPartial
    writer.WriteBit(0);
    writer.WriteBit(0);
    writer.WriteBit(0);
    // ChSeq (10 bits, only for reliable bunches on non-control channels)
    if (reliable && chSeq.HasValue)
    {
        writer.WriteBits((uint)(chSeq.Value & 0x3FF), 10);
        // ChName — required after ChSeq on reliable bunches
        if (chName)
        {
            if (!string.IsNullOrEmpty(chNameValue))
            {
                writer.WriteBit(0); // bHardcoded=0 (soft)
                // FString path — caller writes this
            }
            else
            {
                writer.WriteBit(1); // bHardcoded=1
                writer.WriteUInt8(0xFF); // EName index high byte
                writer.WriteUInt8(0x02); // EName index low byte (NAME_Actor = 102)
            }
        }
    }
    // Reserve 13 bits for BunchDataBits
    int bdbBitPos = writer.BitPosition;
    writer.WriteBits(0u, 13);
    return bdbBitPos;
}
```

**Tests:** `NmtBuilderTests.cs` — verify header layout matches captured packets for ch=3 (reliable) and ch=19 (unreliable).

---

### Task 2 — ClientAckGoodMove (funcId encoding)

**File:** `Aoc.GameServer/Wire/ClientAckGoodMoveBuilder.cs` (new)

**Purpose:** Build the S>C `ClientAckGoodMove` packet.

**Encoding type:** 32-bit `funcId` (NOT a dispatch byte — this is an RPC-style funcId).

**Wire format** (from `send_client_ack_good_move` lines 7251-7306):

| Layer | Bits | Details |
|-------|------|---------|
| Packet prefix | variable | `GamePacketBuilder.WriteServerPrefix(session, false)` |
| PacketInfo | 12 | `hasPktInfo=1, jitter=1023, hasFrameTime=0` |
| bControl | 1 | `0` |
| bIsRepPaused | 1 | `0` |
| bReliable | 1 | `0` (unreliable) |
| ChIndex | 8 | `0x26` (ch=19, SIP-encoded: `(19<<1)|0`) |
| bExports | 1 | `0` |
| bGuids | 1 | `0` |
| bPartial | 1 | `0` |
| BunchDataBits | 13 | `68` |
| funcId | 32 | `0x0aa846e9` |
| ts_lo | 32 | low 32 bits of ServerMove timestamp |
| ts_hi | 4 | high 4 bits of ServerMove timestamp |
| sentinel | 1 | `1` |
| termination | variable | zero-pad to byte boundary |

**Implementation:**
```csharp
public static byte[] Build(ClientSession session, ulong serverMoveTimestamp)
{
    var builder = new GamePacketBuilder();
    builder.WriteServerPrefix(session, false);
    builder.WritePacketInfo(true, 1023, false);

    // Unreliable bunch on ch=19
    builder.Writer.WriteBits(0u, 1);  // bControl
    builder.Writer.WriteBits(0u, 1);  // bIsRepPaused
    builder.Writer.WriteBits(0u, 1);  // bReliable
    builder.Writer.WriteBits(0x26u, 8); // ChIndex=19
    builder.Writer.WriteBits(0u, 1);  // bExports
    builder.Writer.WriteBits(0u, 1);  // bGuids
    builder.Writer.WriteBits(0u, 1);  // bPartial
    builder.Writer.WriteBits(68u, 13); // BunchDataBits=68

    // Payload — funcId encoding (32-bit RPC-style, NOT dispatch byte)
    builder.Writer.WriteBits(0x0aa846e9u, 32); // funcId
    uint tsLo = (uint)(serverMoveTimestamp & 0xFFFFFFFFul);
    byte tsHi = (byte)((serverMoveTimestamp >> 32) & 0x0F);
    builder.Writer.WriteBits(tsLo, 32);
    builder.Writer.WriteBits(tsHi, 4);

    return builder.Finish();
}
```

**Integration point:** `GameServer.HandleGameData` — after processing all bunches, if `CollectedServerMoveTimestamps` list is non-empty and `nmtState >= 4`, send one ACK per timestamp.

**Gates:**
- `session.NmtState >= 4` (NMT handshake complete)
- `session.CustomFieldCaptured` (custom field must be captured for packet prefix)
- `Environment.GetEnvironmentVariable("AOC_SEND_ACK_GOODMOVE") == "1"` (opt-in)

**Tests:** `ClientAckGoodMoveTests.cs` — verify packet parses correctly, timestamp round-trip, ch=19 unreliable.

---

### Task 3 — PendingSulvAck Queue

**File:** `Aoc.GameServer/Net/PendingSulvAck.cs` (new)

**Purpose:** Queue SULV ACKs until world bootstrap is complete, then drain.

**Data structure:**
```csharp
public sealed class PendingSulvAck
{
    public string PackageName { get; }
    public uint TriggeringChIndex { get; }

    public PendingSulvAck(string packageName, uint triggeringChIndex)
    {
        PackageName = packageName;
        TriggeringChIndex = triggeringChIndex;
    }
}
```

**Integration in `ClientSession`:**
```csharp
// Add to ClientSession.cs
public readonly List<PendingSulvAck> PendingSulvAcks = new();
public readonly List<(string PackageName, uint ChIndex)> SulvAcksAfterBootstrap = new();
public bool WorldBootstrapComplete { get; set; }
```

**Queue lifecycle:**
1. **ENQUEUE** — When `BunchScanner` detects a SULV signature, the caller adds to `session.PendingSulvAcks`. Cap at 50 entries.
2. **DEFERRED DRAIN** — When `NativeConnectSequencer` (or equivalent) signals bootstrap completion, drain the queue.
3. **POST-BOOTSTRAP ENQUEUE** — If SULV detection happens after bootstrap (during level streaming), the SULV is added to `SulvAcksAfterBootstrap` which drains inline immediately in `HandleGameData` (not via `NativeConnectSequencer`).

**Tests:** `PendingSulvAckTests.cs` — enqueue, deferred drain, post-bootstrap drain, queue cap.

---

### Task 4 — ClientAckUpdateLevelVisibility (SULV ACK, dispatch encoding)

**File:** `Aoc.GameServer/Wire/ClientAckUpdateLevelVisibilityBuilder.cs` (new)

**Purpose:** Build the S>C `ClientAckUpdateLevelVisibility` packet.

**Encoding type:** 8-bit `dispatch` byte (NOT a 32-bit funcId). `dispatch = (wire_idx << 1) | 0`. For SULV ACK: wire_idx=7 → dispatch=0x0E.

**Wire format** (from `send_client_ack_update_level_visibility` lines 7349-7538):

| Layer | Bits | Details |
|-------|------|---------|
| Packet prefix | variable | `GamePacketBuilder.WriteServerPrefix(session, false)` |
| PacketInfo | 12 | `hasPktInfo=1, jitter=1023, hasFrameTime=0` |
| bControl | 1 | `0` |
| bIsRepPaused | 1 | `0` |
| bReliable | 1 | **`1`** (required) |
| ChIndex | 8 | `0x06` (ch=3, SIP-encoded: `(3<<1)|0`) |
| bExports | 1 | `0` |
| bGuids | 1 | `0` |
| bPartial | 1 | `0` |
| ChSequence | **10** | `lastOutgoingReliableChSeq[3] + 1`, masked `0x3FF` |
| ChName.bIsHardcoded | 1 | `1` |
| ChName.EName | SIP | `102` (NAME_Actor) |
| BunchDataBits | 13 | `115 + 8 * packageName.Length` ⚠️ **verify against capture** |
| dispatchByte | 8 | `0x0E` (wire_idx=7 = alphabetical pos 2 + 5 reserved) |
| Param1.bHardcoded | 1 | `0` (soft FName) |
| Param1.length | 32 | `packageName.Length + 1` (includes NUL) |
| Param1.name | 8N | ASCII bytes of package name |
| Param1.nul | 8 | `0` |
| Param1.number | 32 | `0` |
| Param2.transactionId | 32 | `0` (placeholder) |
| Param3.canMakeVisible | 1 | **`1`** (TRUE) |
| sentinel | 1 | `1` |
| termination | variable | zero-pad |

**BunchDataBits note:** Manual bit count of the SULV ACK payload gives 115 (not 114):
- dispatchByte: 8
- Param1 (soft FName): 1 + 32 + N*8 + 8 + 32 = 73 + N*8
- Param2 (transactionId): 32
- Param3 (canMakeVisible): 1
- sentinel: 1
- Total: 115 + N*8

**Verify this against a captured SULV ACK packet before implementation.** If the captured packet shows 114, the difference is a 1-bit field I'm missing (possibly the dispatch byte is counted differently).

**ChSeq determination** (critical — must be contiguous with last ch=3 bunch):
```csharp
// From session.LastOutgoingReliableChSeq
if (session.LastOutgoingReliableChSeq.TryGetValue(3, out ushort lastCh3))
{
    chSeq = (lastCh3 + 1) & 0x3FF;
    if (chSeq == 0) chSeq = 1;
    session.LastOutgoingReliableChSeq[3] = chSeq;
}
else
{
    // Fallback: use session.ReliableSeq (less accurate)
    chSeq = session.ReliableSeq & 0x3FF;
    if (chSeq == 0) chSeq = 1;
    session.ReliableSeq = (ushort)((session.ReliableSeq + 1) & 0x3FF);
}
```

**Param 1 (FName) soft form** — package names are dynamic, not in EName table:
```
bHardcoded=0 → [32-bit length][N ASCII bytes][8-bit NUL][32-bit Number]
```

**Tests:** `ClientAckUpdateLevelVisibilityTests.cs` — verify dispatch byte 0x0E, correct param layout, ChName hardcoded, reliable flag.
---

### Task 5 — Reactive ClientRestart (dispatch encoding)

**File:** `Aoc.GameServer/Wire/ClientRestartBuilder.cs` (new)

**Purpose:** Build the S>C `ClientRestart` RPC after spawn completion.

**Wire format** (from `send_client_restart_native` lines 2455+):

**Bunch header** (ch=3, reliable):
| Layer | Bits | Details |
|-------|------|---------|
| bControl | 1 | `0` |
| bIsRepPaused | 1 | `0` |
| bReliable | 1 | `1` |
| ChIndex | 8 | `0x06` (ch=3) |
| bExports | 1 | `0` |
| bGuids | 1 | `0` |
| bPartial | 1 | `0` |
| ChSequence | 10 | `lastOutgoingReliableChSeq[3] + 1` |
| ChName.bIsHardcoded | 1 | `1` |
| ChName.EName | SIP | `102` (NAME_Actor) |
| BunchDataBits | 13 | computed from payload |

**Content block** (actor-root format):
| Layer | Bits | Details |
|-------|------|---------|
| bHasRepLayout | 1 | `0` |
| bIsActor | 1 | `1` |
| SIP outerPayloadBits | variable | size of outer payload |
| header | 1 | `0` (skipped by ActorRootAoc) |
| SIP wire_handle | variable | handle index (fuzz candidates) |
| SIP fieldPayloadBits | variable | `128` (full NetGUID) |
| Pawn NetGUID | 128 | `{ObjectId, ServerId, Randomizer}` |
| SIP terminator | 8 | `0` |

**Trigger condition:**
1. `pkt78Emitted` — set when Pawn ActorOpen (pkt#78, 4725 bits) ships
2. `!reactiveClientRestartSent` — idempotency guard
3. `worldBootstrapComplete` — bootstrap finished

**Implementation:**
```csharp
public static byte[] Build(ClientSession session, ulong pawnObjectId,
                           uint pawnServerId, uint pawnRandomizer)
{
    var builder = new GamePacketBuilder();
    builder.WriteServerPrefix(session, false);
    builder.WritePacketInfo(true, 1023, false);

    // Reliable bunch on ch=3
    builder.Writer.WriteBits(0u, 1);  // bControl
    builder.Writer.WriteBits(0u, 1);  // bIsRepPaused
    builder.Writer.WriteBits(1u, 1);  // bReliable
    builder.Writer.WriteBits(0x06u, 8); // ChIndex=3
    builder.Writer.WriteBits(0u, 1);  // bExports
    builder.Writer.WriteBits(0u, 1);  // bGuids
    builder.Writer.WriteBits(0u, 1);  // bPartial

    // ChSeq from tracker
    ushort chSeq = GetNextCh3Seq(session);
    builder.Writer.WriteBits(chSeq, 10);

    // ChName
    builder.Writer.WriteBits(1u, 1);  // bHardcoded
    builder.Writer.WriteSip(102);     // NAME_Actor

    // Content block
    builder.Writer.WriteBits(0u, 1);  // bHasRepLayout=0
    builder.Writer.WriteBits(1u, 1);  // bIsActor=1

    // Outer payload: header(1) + handle(SIP) + fieldBits(SIP) + NetGUID(128) + term(SIP)
    // ... build payload ...

    return builder.Finish();
}
```

**Pawn NetGUID candidates** — the C++ fuzzes through 6 candidates. For C#, start with the most likely:
- ObjectId from captured pkt62 ch=14: `0xF47BBB2E0000000E`
- ServerId: `0xDAB716DC`
- Randomizer: `0`

**Validation procedure (required before shipping):**
1. Build the ClientRestart packet with the primary candidate
2. Emit it with `AOC_SEND_REACTIVE_CR=1`
3. Check `AOC.log` for `ContentBlockFail` or `SubObj: Null`
4. If present, fuzz through remaining candidates until one succeeds
5. Document the winning candidate and the expected success signature (no crash, client continues to load)

**Tests:** `ClientRestartBuilderTests.cs` — verify content block format, 128-bit NetGUID, reliable ch=3.

---

### Task 6 — Build-time chSeq tracking (replaces OutgoingChSeqScanner)

**Purpose:** Update `LastOutgoingReliableChSeq` per channel at packet-build time instead of scanning outgoing packets after sending.

**Why:** The previous plan proposed `OutgoingChSeqScanner` which double-parses every outgoing S>C packet after sending via `GamePacketParser.TryParse`. But the builders already know the chSeq and channel at build time — scanning is wasteful and redundant.

**Approach:** Each builder that emits a reliable bunch returns a small struct with `(uint chIndex, ushort chSeq)` metadata. The caller (HandleGameData or NativeConnectSequencer) updates `session.LastOutgoingReliableChSeq[chIndex] = chSeq` immediately after building.

```csharp
/// <summary>
/// Metadata returned by builders that emit reliable bunches.
/// Callers update session.LastOutgoingReliableChSeq with this data.
/// </summary>
public readonly struct ReliableBunchInfo
{
    public ReliableBunchInfo(uint chIndex, ushort chSeq)
    {
        ChIndex = chIndex;
        ChSeq = chSeq;
    }
    public uint ChIndex { get; }
    public ushort ChSeq { get; }
}
```

**Integration:**
- `ClientAckUpdateLevelVisibilityBuilder.Build` returns `(byte[] packet, ReliableBunchInfo? info)`
- `ClientRestartBuilder.Build` returns `(byte[] packet, ReliableBunchInfo? info)`
- `NmtBuilder` methods already return `Ue5BitWriter` — callers track chSeq from context

**Tests:** No separate test needed — covered by unit tests of the builders that verify the returned chSeq matches the built packet.

---

### Task 7 — Integrate into GameServer.HandleGameData

**File:** `Aoc.GameServer/Net/GameServer.cs` (modify)

**Changes:**

1. **Replace single-opcode NMT identification with BunchScanner, first-opcode-only advancement:**
```csharp
// OLD:
NmtOpcode? opcode = _nmt.Identify(ref bunchReader);

// NEW:
BunchScanResult scan = BunchScanner.Scan(parsed.Data, parsed.EffectiveBits);

// Process NMT opcodes — ONLY the FIRST advances state machine
// Subsequent NMT opcodes in the same packet are keep-alive/duplicates
// and must NOT be fed to ProcessNmt (state machine is strictly sequential)
if (scan.NmtOpcodes.Count > 0 && clientSession.NmtState < 4)
{
    ProcessNmt(clientSession, scan.NmtOpcodes[0]);
}
// Log additional NMT opcodes for diagnostics only
for (int i = 1; i < scan.NmtOpcodes.Count; i++)
{
    Console.Error.WriteLine($"[GameServer] << extra NMT opcode {scan.NmtOpcodes[i]} in packet (skipped)");
}

// Collect ServerMove timestamps
foreach (ulong ts in scan.ServerMoveTimestamps)
{
    clientSession.CollectedServerMoveTimestamps.Add(ts);
}

// Queue SULV ACKs
foreach (var sulv in scan.SulvAcks)
{
    if (clientSession.PendingSulvAcks.Count < 50)
    {
        clientSession.PendingSulvAcks.Add(new PendingSulvAck(sulv.PackageName, sulv.ChIndex));
    }
}

// Drain any SULV ACKs that arrived after bootstrap (level streaming)
if (clientSession.WorldBootstrapComplete && clientSession.SulvAcksAfterBootstrap.Count > 0)
{
    DrainSulvAcks(clientSession);
}
```

2. **Post-bunch-loop ACK emission** (after NMT processing):
```csharp
// Send ClientAckGoodMove for each ServerMove timestamp
// Gated by env var AOC_SEND_ACK_GOODMOVE=1 to avoid breaking spawn path
if (Environment.GetEnvironmentVariable("AOC_SEND_ACK_GOODMOVE") == "1"
    && clientSession.NmtState >= 4 && clientSession.CustomFieldCaptured)
{
    foreach (ulong ts in clientSession.CollectedServerMoveTimestamps)
    {
        byte[] ackPacket = ClientAckGoodMoveBuilder.Build(clientSession, ts);
        SendPacket?.Invoke(clientSession, ackPacket);
    }
}
clientSession.CollectedServerMoveTimestamps.Clear();
```

3. **Remove OutgoingChSeqScanner call** — chSeq tracking is now done at build-time (Task 6).

---

### Task 8 — NativeConnectSequencer Integration

**File:** `Aoc.GameServer/Net/NativeConnectSequencer.cs` (modify)

**Changes:**

1. **Add reactive ClientRestart trigger:**
```csharp
// After spawning the PC (pkt#78 equivalent):
session.Pkt78Emitted = true;

// In OnWorldBootstrapComplete:
if (session.Pkt78Emitted && !session.ReactiveClientRestartSent)
{
    session.ReactiveClientRestartSent = true;
    FireReactiveClientRestart(session);
    DrainSulvAcks(session);
}
```

2. **SULV drain on bootstrap complete:**
```csharp
private void DrainSulvAcks(ClientSession session)
{
    session.WorldBootstrapComplete = true;
    var queue = session.PendingSulvAcks.ToList();
    session.PendingSulvAcks.Clear();

    foreach (var ack in queue)
    {
        byte[] packet = ClientAckUpdateLevelVisibilityBuilder.Build(session, ack.PackageName);
        SendPacket?.Invoke(session, packet);
    }
}
```

3. **Reactive ClientRestart emission:**
```csharp
private void FireReactiveClientRestart(ClientSession session)
{
    // Gated by env var AOC_SEND_REACTIVE_CR=1
    if (Environment.GetEnvironmentVariable("AOC_SEND_REACTIVE_CR") != "1")
    {
        return;
    }

    // Use the most likely Pawn NetGUID from captured data
    // ObjectId = 0x0000000E00000058 (example — needs capture validation)
    // Fuzz through candidates if needed
    byte[] packet = ClientRestartBuilder.Build(session, pawnObjectId, pawnServerId, pawnRandomizer);
    SendPacket?.Invoke(session, packet);
}
```

4. **Handle SulvAcksAfterBootstrap** — during `HandleGameData`, if `WorldBootstrapComplete` is already true, add new SULV detections to `SulvAcksAfterBootstrap` instead of `PendingSulvAcks`. These drain immediately in the same `HandleGameData` call.

---

## File Summary

| File | Action | Purpose |
|------|--------|---------|
| `Aoc.Protocol/Wire/Ue5BitReader.cs` | **MODIFY** | Add `GetBytesAt(int, int)` method |
| `Aoc.GameServer/Wire/BunchScanner.cs` | **NEW** | Multi-bunch parser with ServerMove/SULV detection |
| `Aoc.GameServer/Wire/NmtBuilder.cs` | **MODIFY** | Add `WriteReplicationBunchHeader` helper |
| `Aoc.GameServer/Wire/ClientAckGoodMoveBuilder.cs` | **NEW** | Build ClientAckGoodMove ACK packet (funcId) |
| `Aoc.GameServer/Wire/ClientAckUpdateLevelVisibilityBuilder.cs` | **NEW** | Build SULV ACK packet (dispatch byte) |
| `Aoc.GameServer/Wire/ClientRestartBuilder.cs` | **NEW** | Build reactive ClientRestart RPC packet |
| `Aoc.GameServer/Net/PendingSulvAck.cs` | **NEW** | SULV ACK queue entry |
| `Aoc.GameServer/Net/ClientSession.cs` | **MODIFY** | Add `PendingSulvAcks`, `SulvAcksAfterBootstrap`, `WorldBootstrapComplete`, `Pkt78Emitted`, `ReactiveClientRestartSent`, `CollectedServerMoveTimestamps` fields |
| `Aoc.GameServer/Net/GameServer.cs` | **MODIFY** | Replace single-opcode NMT dispatch with BunchScanner; add ACK emission; first-opcode-only advancement; env var gates |
| `Aoc.GameServer/Net/NativeConnectSequencer.cs` | **MODIFY** | Add reactive ClientRestart trigger; add SULV drain; handle SulvAcksAfterBootstrap |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/Ue5BitReaderTests.cs` | **NEW** | Tests for GetBytesAt |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/BunchScannerTests.cs` | **NEW** | Tests for BunchScanner |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/NmtBuilderTests.cs` | **MODIFY** | Add tests for WriteReplicationBunchHeader |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/ClientAckGoodMoveTests.cs` | **NEW** | Tests for ClientAckGoodMoveBuilder |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/ClientAckUpdateLevelVisibilityTests.cs` | **NEW** | Tests for SULV ACK builder |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/ClientRestartBuilderTests.cs` | **NEW** | Tests for ClientRestart builder |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/PendingSulvAckTests.cs` | **NEW** | Tests for SULV queue |

---

## Implementation Order

### Phase 1 — Foundation
1. **Task 0** — Add `GetBytesAt` to `Ue5BitReader` (prerequisite for BunchScanner)
2. **Task 1.5** — Extract `WriteReplicationBunchHeader` from NmtBuilder (shared helper)
3. **Task 1** — BunchScanner (multi-bunch parser with ServerMove/SULV detection)

### Phase 2 — ACK Builders
4. **Task 2** — ClientAckGoodMoveBuilder (simplest ACK, validates detection→ACK pipeline)
5. **Task 3** — PendingSulvAck (data structure + queue logic)
6. **Task 4** — ClientAckUpdateLevelVisibilityBuilder (uses build-time chSeq tracking)
7. **Task 5** — ClientRestartBuilder (most complex, needs validation/fuzzing step)

### Phase 3 — Integration
8. **Task 6** — Build-time chSeq tracking (replaces OutgoingChSeqScanner)
9. **Task 7** — Integrate BunchScanner into HandleGameData (first-opcode-only NMT, env var gates, rename fields)
10. **Task 8** — Wire SULV drain and reactive CR into NativeConnectSequencer

### Phase 4 — Verification
11. Unit tests for each builder
12. Live client tests with env var toggles
13. Hex comparison against captured reference packets

---

## Key Wire-Format Gotchas (from C++ lessons)

1. **ChSequence is 10 bits** (not 12) for S>C reliable bunches on non-control channels. Using 12 bits causes 2-bit overshoot → ChName misparse → `CNSF` (BunchChannelNameFail).

2. **ChName is REQUIRED** on reliable bunches after ChSeq. Format: `bHardcoded=1` + SIP(EName=102). Missing this causes the client to read garbage as ChName.

3. **SULV ACK must be reliable** (`bReliable=1`). The C++ had this wrong initially (tried unreliable), which caused the client to silently drop the ACK.

4. **Dispatch byte, not funcId.** AOC uses a single-byte dispatch scheme: `dispatch = (wire_idx << 1) | 0`. For `ClientAckUpdateLevelVisibility`: wire_idx=7 → dispatch=0x0E. NOT a 32-bit funcId like `0x0aa846e9` (which is only used for ClientAckGoodMove).

5. **Param 3 of SULV ACK is 1 bit** (not 8). `FBoolProperty::NetSerializeItem` reads exactly 1 bit. Writing 8 bits (byte=1) adds 7 extra bits that corrupt the packet.

6. **BunchDataBits is dynamic** for SULV ACK: `115 + 8 * packageName.Length` ⚠️ **verify against captured packet** — manual count gives 115, not 114.

7. **Sentinel bit before termination.** Every S>C game packet needs `WriteBits(1, 1)` then `AddTermination()`. Missing it → "0's in last byte" → client drops the packet.

8. **Jitter=1023** (max) on all synthesized S>C packets. Jitter=0 deviates from client expectation.

9. **NMT state machine advances on first opcode only.** Multiple NMT opcodes in one packet: only the first advances state. Subsequent ones are keep-alive/duplicates.

---

## Verification Strategy

1. **Unit tests first** — each builder produces a parseable packet that round-trips through `GamePacketParser` + bunch header parser
2. **Hex comparison** — compare built packets against captured reference packets (if available) for ClientAckGoodMove and SULV ACK
3. **Live client test** — enable with env vars (`AOC_SEND_ACK_GOODMOVE=1`, `AOC_SEND_REACTIVE_CR=1`) to avoid breaking the spawn path
   (SULV ACKs are controlled by the `PendingSulvAck` queue and `WorldBootstrapComplete` flag, not by an env var)
4. **Monitor client logs** — look for `AOC.log` entries confirming ACK receipt (no `ContentBlockFail`, no `NMT_Close`)
5. **ClientRestart validation** — fuzz through NetGUID candidates, check for `ContentBlockFail` or `SubObj: Null` in logs, document the winning candidate
