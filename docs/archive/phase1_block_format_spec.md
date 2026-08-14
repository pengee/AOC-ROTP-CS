# Phase 1: V3 Content Block Format Specification

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The spec below describes the client's read path from IDA. The **capture's actual stream** verifies:
> - Blocks 0–8: `[0][0]` dynamic sub-object stubs — 13 bits each (2 hdr + SIP(0/63/1/33) +
>   stably + bNew + hasPayload), block 4 = SIP(1) stably=1 **11 bits**. **No block-level SIP
>   after any `[0][0]` block** — contradicts the "SIP(numPayloadBits) always read" claim below
>   for the `[0][0]` sub-object path.
> - Block 9 @4126: `[0][0]` + **128-bit full NetGUID** (Obj=169435597217 Srv=983040
>   Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` — 140 bits, **no hasPayload bit, no SIP**.
>   The full-NetGUID branch of vtable[832] is the one used here (bits_left ≥ 30 path).
> - Block 10 @4266: `[0][1]` actor-root + SIP(88) (2 bytes `0xB1 0x00`) + 88-bit payload —
>   106 bits.
> - Blocks 11+ @4372 are capture-specific garbage — do not use as grammar evidence.
> - "Post-V3 RepLayout" claims (handle 192 / `ClientOpenCraftingStationUI`) come from
>   `captured_pc_replayout_tail.bin`, which is beyond the clean V3 region — HYPOTHESIS.

## Source of Truth

IDA decompilation of `AOCClient-Win64-Shipping.exe` (UE5.6 shipping build). All
addresses are RVAs relative to the PE image base.

## Target Functions

| RVA | Size | Symbol | Purpose |
|-----|------|--------|---------|
| `0x3F2A2A0` | 3952B | `ReceivedBunch` | UActorChannel::ReceivedBunch — drives V3 content block loop |
| `0x3F2C340` | 5873B | `ReadContentBlockHeader` | Reads the 2-bit block header + sub-object path |
| `0x3F2DA40` | 530B | `ReadContentBlockPayload` | Orchestrates header read + SIP payload + sub-reader creation |
| `0x3F2DC60` | 1917B | `ReadFieldHeaderAndPayload` | Reads one LEGACY-format RepLayout field pair |
| `0x3F2F820` | ~2000B | `ApplyContentBlock` | Applies block payload through replicator |
| `0x44E4620` | 1048B | `ReceiveRPC` | RPC function handler — dispatches sub-reader to function implementation |
| `0x4412750` | 1310B | `ClientRestart_Implementation` | ClientRestart RPC implementation — handles pawn possession |

## V3 Content Block Wire Format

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

### Bit Order Confirmed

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

### Block Type Summary

| Wire bits [isChan][hasRep] | Generator comment | Meaning |
|---|---|---|
| `[0][0]` | `[0][0]` | Dynamic sub-object stub (read sub-path + SIP + payload) |
| `[1][0]` | `[0][1]` | Channel actor root block (SIP + payload) |
| `[0][1]` | `[1][0]` | Stably-named sub-object (read sub-path + SIP + payload) |
| `[1][1]` | `[1][1]` | Actor RepLayout block (SIP + payload decoded with root replicator) |

> Note: The generator comments `[hasRep][isChannelActor]` use the opposite
> ordering. The comments are reversed relative to the wire order.

## Sub-Object Path Format (ReadContentBlockHeader vtable[832])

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

## Actor Root Block Format

When `isChannelActor=1` and `hasRep=0`:

```
[2-bit header]
[SIP: numPayloadBits]   ← consumed by ReadContentBlockPayload
[payload: see below]
```

The payload format depends on the connection flag at `connection+0xF0 & 1`:

### LEGACY Path (flag = 1)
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

### Non-LEGACY Path (flag = 0)  
**V3 format** — uses flat command-block array.
```
ApplyContentBlock loop:
  ReadFieldHeaderAndPayload:
    [SerializeInt(handle, max=firstCmdIndex + 1 + numCmds)]
    [SIP: numValueBits]
    [numValueBits: value data]
```

## ReadFieldHeaderAndPayload (sub_3F2DC60) Detail

Parameters:
- a1: FRepLayout / connection state
- a2: replicator (used for debug name)
- a3: replication instance (v79 from `sub_1637400(v13+528, a1+72)`)
- a4: handle table (from `sub_3F24AD0`, NULL for non-LEGACY path)
- a5: sub-reader (the V3 block payload)
- a6: output = pointer to property handle
- a7: short-lived value sub-reader

Branch at `*(a1+72+240) & 1` (actually `*(connection+0xF0) & 1`):

### LEGACY (flag=1, a4 must be non-null):
```
SerializeInt(handle, max=*(a4+32))       → vtable[400]
lookup: *(a4+24) + 40*handle → property entry → r8d = entry[20] (property index)
hash-table lookup through a3's hash chain for property FField
output handle → *a6
SIP(numValueBits)                         → vtable[408]
create value sub-reader: sub_14F5CB0(a7, a5, numValueBits)
return 1
```

### Non-LEGACY (flag=0):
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

### Termination — NO special terminator value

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

### Return values:
- 1: successfully read one field (handle + value)
- 0: end of block (no more fields), or error

## The `connection+0xF0 & 1` Flag

This is NOT the "use V3" flag. It determines whether handle tables are used:

- **SET (1)**: LEGACY format with handle tables. `sub_3F24AD0` returns a valid
  handle table (because it checks this flag and returns non-NULL only when set).
  The field-reading uses `SerializeInt(handle, MAX)` where MAX comes from the
  handle table.

- **CLEAR (0)**: V3 format with flat command blocks. `sub_3F24AD0` returns NULL.
  The field-reading uses `SerializeInt(handle, MAX)` where MAX comes from the
  command block |cmdStart + 1 + numCmds| range.

The flag appears to be `Connection->bUseLegacyReplication` or similar. In UE5.6
shipping, this is controlled by server capability negotiation. The real server
likely sends this flag cleared (0) to enable V3 format.

## ReadContentBlockPayload Detail (sub_3F2DA40)

```
1. Call ReadContentBlockHeader(a1, a2, &hasRep, &isChannelActor)
   - hasRep (v22) is ALWAYS 0 (the *a3 output is set to 0 and never updated)
   - isChannelActor goes to *a4 (PerformanceCount.QuadPart)
   - Returns replicator pointer v8

2. Check reader error (a2[41] & 2) → if error, log and return 0

3. Dead branch: if hasRep (always false), create 0-bit sub-reader, return 0

4. Always taken path:
   v17 = 0;
   vtable[408](a2, &v17);     // ReadIntPacked → SIP(numPayloadBits)
   sub_14F5CB0(a3, a2, v17);  // create sub-reader with v17 bits from a2
   return v8;                  // return replicator
```

## ReceivedBunch Loop (sub_3F2A2A0)

```
while (bunch not done and channel valid) {
    sub_161FEC0(v106, bunch->buffer, 0, 0);   // fresh sub-reader at current pos
    replicator = ReadContentBlockPayload(a1, bunch, v106, &isNewActor);
    
    if (bunch->error) break;
    
    if (v106->remaining_bits > 0 && replicator && (replicator[1] & 0x40000000) == 0) {
        // Valid replicator with payload data
        channel = sub_3F226C0(a1, replicator);    // find FRepChangelistState
        if (!channel)
            channel = sub_3F1F550(a1, replicator, 1);  // create new
        
        ApplyContentBlock(channel, v106, &flags, isNewActor, &outFlags);
    }
    
    sub_1620F20(v106);  // cleanup sub-reader
    if (bunch->no_more_bits) break;
}
```

## ApplyContentBlock Detail (sub_3F2F820)

Parameters:
- a1: FRepChangelistState
- a2: sub-reader (V3 block payload bits)
- a3: flags
- a4: isNewActor (from isChannelActor bit)
- a5: output flags

### New Actor Initialization (a4 = true):
```
1. if (connection->hasServerRole()) return 0;  // server shouldn't see this
2. Mark channel initialized (a1[20] |= 8)
3. Call sub_44E4A40(a1+40, a1+96, a1+72, **a1+56, replicator, sub_reader, ...)
   - LEGACY path (flag=1): calls sub_44E5420
   - Non-LEGACY path (flag=0):
     - Read 1 bit from sub_reader (diff/CRC flag)
     - If bit=1: read 4 bytes from sub_reader (CRC32)
     - Init state comparison
```

### Field Reading Loop

```
v84 = sub_3F24AD0(connection, replicator);  // handle table (NULL if V3)
sub_161FEC0(v94, sub_reader[22], 0, 0);      // value-data sub-reader

v73 = NULL;  // command block entry pointer
while (ReadFieldHeaderAndPayload(connection, replicator, v79, v84, sub_reader, &v73, v94)) {
    if (v73[16] != 0) continue;  // already processed → skip
    
    // Dispatch on bit 0 of command block entry (v73[0] & 1).
    // This is the ENTRY's LSB, NOT the handle value's parity.
    if (v73[0] & 1) {
        // Entry LSB=1 → Property value follows
        // SIP bits already consumed into v94 by ReadFieldHeaderAndPayload
        rdi = *(uint64*)v73 & ~1ULL;        // pointer stored in entry, clear LSB
        if (rdi)
            sub_3F33E80(...);               // decode & apply value to actor
        if (out_new_value) *a5 = 1;
    } else {
        // Entry LSB=0 → RPC function
        rdi = *(uint64*)v73;                // pointer to function descriptor
        if (rdi && (rdi->vtable[4] & 0x100000)) {
            sub_44E4620(..., rdi);          // dispatch RPC handler
        }
    }
}
```

## Sub-Reader Functions

### sub_14F5CB0 (Create Sub-Reader)
```
a1: output sub-reader object (v106 or v94)
a2: source reader (bunch/channel reader)
a3: num_bits

- Sets total_bits = a3, current_pos = 0
- Internal buffer state allocated to ceil(a3/8) bytes
- Copies a3 bits from source reader to sub-reader's internal buffer
- Advances source reader by a3 bits
```

### sub_161FEC0 (Init Sub-Reader from Buffer)
```
Initializes a sub-reader from an existing buffer:
- Sets data pointer = source buffer
- Sets total bits
- Current position = 0
```

## RPC Handler Format (sub_44E4620 — ReceiveRPC)

Called from `ApplyContentBlock` when the command block entry's LSB = 0 (function).
Processes the sub-reader created by `ReadFieldHeaderAndPayload` and dispatches
parameter data to the function implementation.

### Parameters

- a1: sender connection state
- a2: target actor
- a3: bunch reader state + output struct (contains sub-reader at `a3+8`)
- a4: function descriptor (`FField` / function pointer from command block entry)

### Behavior

```c
// Read one bit from the underlying bunch reader for tracking
*(a3 + 79) = ReadBit(a3 + 8);

v33 = 0;
if (*(a4 + 48) != 1) {
    // Multi-param function: read SIP(parameterIndex) from sub-reader
    ReadIntPacked(a3 + 8, &v33);               // vtable[408]
    if (v33 >= *(a4 + 48)) {
        // Error: parameter index ≥ parameter count
        log_error("RPC param %d out of range", v33);
        return 0;
    }
} else {
    // Single-param function: NO SIP prefix
    // v33 stays 0 (parameter 0)
}

// Look up parameter descriptor
v15 = parameter_table + 48 * (v33 + *(uint16*)(a4 + 64));

if ((*(v15 + 44) & 8) == 0) {
    // Parameter not flagged as valid
    return 0;
}

// Set up state: store sub-reader offset from parameter descriptor
*(a3 + 48) = *(a3 + 88) + *(int32*)(v15 + 20); // sub-reader base + param offset

// Call parameter serializer via vtable
if (!serializer->vtable[11](serializer, a3))
    return 0;

// Reader must be fully consumed
if (reader_error || reader_has_remaining_bits)
    return 0;

// Post-processing if needed
if (*(v15 + 40) != -1)
    sub_44E29B0(a2, a3, a4, v33);  // post-RPC hook

return 1;
```

### Sub-Reader Content for RPC Functions

The sub-reader content depends on the function's parameter count:

**Single-parameter functions** (`*(a4 + 48) == 1`):
```
[parameter value data]     ← no prefix, directly contains the lone parameter's
                             serialized value at sub-reader offset 0
```
The parameter value is read starting at offset `*(v15 + 20)` from the
sub-reader's base. For the first (only) parameter, this offset is typically 0.

**Multi-parameter functions** (`*(a4 + 48) > 1`):
```
[SIP: parameterIndex]      ← which parameter to serialize (0, 1, ... N-1)
[parameter value data]     ← serialized value for that parameter
```
The `parameterIndex` determines which serialization descriptor to use.
After reading `SIP(parameterIndex)`, the function processes the parameter's
value from the current sub-reader position at offset `*(v15 + 20)`.

### Field Command Format Summary

For ALL field commands (function or property), the enclosing loop
(`ReadFieldHeaderAndPayload`) always reads the same wire format:

```
[SerializeInt(handle, MAX)]  → ReadFieldHeaderAndPayload step 1
[SIP: numValueBits]          → ReadFieldHeaderAndPayload step 2
[numValueBits: value data]   → copied into sub-reader
```

There is **no 1-bit advance** or other framing between the handle and the
SIP. The value data for a function field is the sub-reader content (described
above); for a property field it is the serialized property value.

## Key Functions Called from the Path

### sub_3F226C0 — Find Channel for Replicator
Hash-map lookup: hash(replicator_ptr) → index into channel's hash table.
Returns pointer to FRepChangelistState.

### sub_3F1F550 — Create Channel for Replicator
Creates a new FRepChangelistState for a replicator that doesn't have one yet.

### sub_44E4A40 — Initialize Changed State (new actor)
Reads 1 bit: if set and non-LEGACY path, reads 4 bytes CRC from sub-reader.
Compares with pre-existing state to determine what's changed.

### sub_3F33E80 — Apply Single Property Value
Decodes the value bits from the value sub-reader and applies to the actor
through the replicator's property serialization functions.

## Captured vs Generated Comparison

The test `Diagnostic_FullPayloadComparison` reads all 16 V3 blocks plus the
end marker via `WalkBlockAndRecord`, which implements the format:

```
[bit: HasRep] [bit: IsActor]
If IsActor=0:
  SIP(subGuid), bit(stably)
  if HasRep=1: done (no payload)
  else: bit(bNew), SIP(classGuid if bNew), bit(hasPayload), SIP(payload if hasPayload)
else:
  SIP(payloadBits), payload data
```

Note: The test's `HasRep`/`IsActor` naming is REVERSED relative to the IDA.
- Test `IsActor` = IDA bit 0 = isChannelActor
- Test `HasRep` = IDA bit 1 = hasRep

## Key Findings for ContentBlockFail Debugging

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

## Post-V3 RepLayout Root Cause Analysis (ContentBlockFail)

### Problem

The emulator's `PcV3BlockGenerator.WritePostV3RepLayout` writes LEGACY-format
property data (handle 14 = PlayerState NetGUID) directly after the V3 end marker
`[0][1] SIP(0)` at the tail of the bunch data. The `ReceivedBunch` V3 block loop
reads blocks until the bunch's declared data is fully consumed. Since the Post-V3
data is included in `payloadBits` (the bunch's declared bit count), the loop
encounters these bits after the end marker and tries to parse them as a V3 block.

### The Crash Sequence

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

### The True Sequence (Real Server)

The real server does NOT use a Post-V3 naked section. The captured data has V3
blocks 0-16 (block 16 is a `[0][0]` dynamic sub-object for GlobalGMCommands),
followed by what appears to be truncated data beyond the capture boundary. The
LEGACY PlayerState handle (14) in the Post-V3 section is the emulator's invention
— it was extracted from the C++ reference's `WritePostV3RepLayout` call, but that
function may not be reached in production (gated by conditions not yet triggered).
The V3 stream terminates naturally when the bunch's declared data is fully consumed,
without requiring a `[0][1] SIP(0)` end marker.

### Fix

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

### Block Type Validation

For this fix to work, the `connection+0xF0 & 1` flag must be set to 1 (LEGACY),
which is confirmed because block 10's captured data uses LEGACY handle encoding
(`[SI(9,37)][SIP(14)][empty ByteArray value]` + terminator `SI(0,37)`). If the
flag were 0 (V3 flat command blocks), block 10 would also fail on the real client.

## ClientRestart RPC Confirmation

IDA decompilation confirms `ClientRestart` exists in AOC's PlayerController class
and is the correct RPC for pawn possession.

### Implementation Location

`sub_4412750` at RVA `0x4412750` is `ClientRestart_Implementation`. Confirmed by
the log format string at `loc_441279F`:
```
"ClientRestart_Implementation %s"
```
The `%s` is the NewPawn parameter's object name (resolved via `sub_150CFA0` from
the `UObject` pointer in a2).

### Implementation Behavior (assembly analysis)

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

### Wire Handle

The possession bunch in the real captured tail uses wire handle 45 as the first
field command. This handle resolves through the PlayerController's command blocks
to a function entry (entry LSB = 0), which dispatches to `sub_44E4620` (ReceiveRPC)
and ultimately calls `ClientRestart_Implementation`. Handle 173 (CIC) and handle 13
(PlayerState link) also dispatch through the same RPC path.

### Sub-Reader Format for ClientRestart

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
