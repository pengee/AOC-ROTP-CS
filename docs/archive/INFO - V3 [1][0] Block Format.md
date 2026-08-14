# V3 [1][0] Block Format — IDA-Confirmed Sub-Object Path

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`)
>
> The capture's block 9 is **NOT** `[1][0]` subGuid=4873. Verified wire facts:
> - **Block 9 @4126** = `[0][0]` + 128-bit GUID (Obj=169435597217, Srv=983040, Rnd=532217856)
>   + stably=0 + bNew=1 + byte `0xEE` (= SIP(119)) — 140 bits, **no hasPayload, no block SIP**.
> - **No block-level SIP exists in ANY verified block** — including block 4 (`[0][0]` SIP(1)
>   stably=1, 11 bits) and block 9. The old "stably=1 → block SIP" and "always SIP" rules are
>   disproven by the capture.
> - Blocks 0–8 are all `[0][0]` stubs (13 bits each; block 4 = 11 bits).
> - Block 10 @4266 = `[0][1]` + SIP(88) (2-byte: `0xB1 0x00`) + 88-bit payload — 106 bits.
> - Block 11+ @4372 is capture-specific garbage/truncation — NOT authoritative for grammar.
> - `classType 119` in the generator call is consistent with the byte `0xEE` (SIP(119) = `0xEE`).
>
> The "Required fixes" section below is **superseded** by the verified topology — the real fix is
> `WriteSubobjDynamicWithFullGuid` (full-GUID `[0][0]` path, no block SIP) plus removal of the
> trailing block-SIP from all `[0][0]` paths in `WriteSubobjDynamic`.

## Source

Complete decompilation of `ReadContentBlockHeader` (`sub_3F2C340`, 5873B / 916 lines) from
`AOCClient-Win64-Shipping.exe`. Obtained via IDA MCP on 2026-07-30 (previous Python script
truncated at 150 lines, missing the critical sub-object path logic).

Also cross-referenced with `ReadContentBlockPayload` (`sub_3F2DA40`, 530B — complete).

## [CONFIRMED] ReadContentBlockPayload behavior for [1][0]

From the complete decompile of `sub_3F2DA40`:

```c
v21 = 0;
v6 = sub_3F2C340(a1, a2, &v21);    // a3 = &v21 (out param for "dynamic created" flag)
// ... error check ...
if (v21) {
    sub_14F5CB0(a3, a2, 0);        // create 0-bit sub-reader
    return 0;                       // done — NO SIP read
}
v16 = 0;
vtable[408](a2, &v16);             // ReadIntPacked → SIP(payloadBits)
sub_14F5CB0(a3, a2, v16);          // sub-reader with v16 bits
```

**[CONFIRMED]:** When `v21` (the `*a3` out param from ReadContentBlockHeader) is 1, the
payload reader creates a **0-bit sub-reader** and returns immediately. **No SIP(payloadBits) is
read from the stream.**

**[CONFIRMED]:** When `v21` is 0, the payload reader reads `SIP(payloadBits)` via `vtable[408]`
and creates a sub-reader with that many bits.

**[CONFIRMED]:** `v21` (`*a3`) is set to 1 only in the dynamic sub-object creation path
(stably=0, bNew=1, object successfully created). It is initialized to 0 at function entry and
is NEVER set to 1 in the stably-named path or the early-return path.

### Implication for [1][0] blocks

For [1][0] blocks (stably-named sub-objects), `ReadContentBlockHeader` returns through a path
that does NOT set `*a3 = 1`. Therefore `v21 = 0`, and `ReadContentBlockPayload` reads
`SIP(payloadBits)` from the stream.

**However**, the sub-object path data (SIP, stably, bNew, classGuid, hasPayload, payload) is
entirely consumed WITHIN `ReadContentBlockHeader` — by the time control returns to
`ReadContentBlockPayload`, all sub-path bits are already read. The `SIP(payloadBits)` that
`ReadContentBlockPayload` reads is the **block's payload size** (the data that goes into the
sub-reader for ApplyContentBlock), NOT part of the sub-object path.

## [CONFIRMED] ReadContentBlockHeader sub-object path format

Complete stream-reading sequence from the full decompile for blocks where `hasRep=0`
(triggers vtable[832] sub-object path):

### Step 1: Read sub-object NetGUID
```c
v21 = vtable[832](channel_obj, reader, guidPool, &v117, &v127);
// v117 = NetGUID data array (resolved from stream)
// v127 = ObjectId extracted from NetGUID
```

### Step 2: Read bStablyNamed
```c
v45 = read_bit(reader);    // 1 bit from stream
```

### Step 3a: If bStablyNamed == 1 (stably-named)
```c
if (v45) {
    if (!v117) return 0;    // sub-object not found → error
    return v117;            // sub-object found → return it
}
// No more stream reads. Sub-path is complete.
```

**[CONFIRMED]:** For stably=1, the sub-object path is: `NetGUID + bStablyNamed(1)`. No
additional fields are read. The block's subsequent `SIP(payloadBits)` (read by
ReadContentBlockPayload) is the actor-root / property payload size.

### Step 3b: If bStablyNamed == 0 (dynamic sub-object)

#### Read bNew + classGuid (bit-budget dependent)

```c
if (bits_left >= 30) {
    // Full NetGUID path
    v57 = vtable[832](channel_obj, reader, guidPool, &v135, &v132);
    v50 = (v132 == 0);    // bNew = true when ObjectId == 0
} else {
    // Compact path
    v53 = !read_bit(reader);    // inverted: bit=0 means "need more info"
    if (!v53) {
        v50 = 1;                // bNew = true
        v118 = 0;
        v113 = read_byte(reader);    // class type byte
    }
    v50 = 0;    // bNew = false (compact, existing object)
    v57 = vtable[832](channel_obj, reader, guidPool, &v135, &v132);
}
```

**[CONFIRMED]:** When stably=0, a `bNew` bit is always read. The exact encoding depends on
remaining bit budget (30-bit threshold).

#### If bNew == 0 (sub-object already exists)

```c
if (v50) {    // v50 = bNew
    // ... cleanup existing sub-object from channel's array ...
    *(_BYTE *)v115 = 1;    // set *a3 = 1 (dynamic created flag)
    return 0;
}
```

**[CONFIRMED]:** When bNew=0, the existing sub-object is cleaned up and `*a3` is set to 1.
This means `ReadContentBlockPayload` will create a 0-bit sub-reader.

#### If bNew == 1 (new sub-object)

```c
// Class validation (v55 != pool, v55 != outermost class)

// Read hasPayload
if (bits_left >= 18) {
    v97 = read_bit(reader);
} else {
    v97 = 0;    // not enough bits → no payload
}

if (!v97) {
    // No payload: create via ClassConstructor
    v107 = ClassConstructor(v138);    // create object
    // register in channel's sub-object array
    return v117;
}

// hasPayload: read payload pointer
vtable[352](reader, &v134);
// ... return logic ...
```

**[CONFIRMED]:** When stably=0 and bNew=1, a `hasPayload` bit is read. If hasPayload=1,
`vtable[352]` reads a payload pointer from the stream.

## [CONFIRMED] Complete [1][0] block wire format

### For stably=1 (stably-named sub-object):
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 1]                  ← no more sub-path reads
[SIP: payloadBits]                         ← read by ReadContentBlockPayload
[payloadBits: payload data]                ← decoded by ApplyContentBlock
```

### For stably=0, bNew=0 (existing dynamic sub-object):
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 0]
[1 bit: bNew = 0]                          ← *a3 set to 1 → 0-bit sub-reader
// NO SIP(payloadBits) — ReadContentBlockPayload creates 0-bit reader
// NO payload data
```

### For stably=0, bNew=1, hasPayload=0 (new sub-object, no payload):
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 0]
[1 bit or NetGUID: bNew + classGuid]       ← class validation
[1 bit: hasPayload = 0]
[SIP: payloadBits]                         ← read by ReadContentBlockPayload
// payloadBits should be 0 (no payload data)
```

### For stably=0, bNew=1, hasPayload=1 (new sub-object with payload):
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 0]
[1 bit or NetGUID: bNew + classGuid]       ← class validation
[1 bit: hasPayload = 1]
[SIP or ptr: payload]                      ← read by vtable[352] in header
[SIP: payloadBits]                         ← read by ReadContentBlockPayload
[payloadBits: payload data]
```

## [CONFIRMED] Root cause of ContentBlockFail at block 9

The generator's `WriteStablyNamedSubobj` for block 9 (stably=false) writes:
```
header [1][0] (2 bits)
SIP(4873)          ← sub-object index
stably=0 (1 bit)
SIP(0)             ← ERRONEOUS: this is the block-level SIP
```

The client's `ReadContentBlockHeader` for this block reads:
```
header (2 bits)
vtable[832]        ← reads sub-object identifier
bStablyNamed=0 (1 bit)
bNew (1 bit)       ← reads first bit of generator's SIP(0) = 0
hasPayload (1 bit) ← reads second bit of generator's SIP(0) = 0
```

The generator's `SIP(0)` is one byte (8 bits: `00000000`). The client reads 2 bits of it
as bNew=0 and hasPayload=0. The remaining **6 bits are left unconsumed** in the stream.

Because bNew=0, `*a3` is set to 1, so `ReadContentBlockPayload` creates a 0-bit sub-reader
and does NOT read SIP(payloadBits). The 6 orphaned bits from the partial SIP(0) become the
start of block 10's header, shifting all subsequent blocks by 6 bits.

## [HYPOTHESIS] vtable[832] reads SIP-encoded index, not full NetGUID

The generator uses `SIP(subIdx)` for the sub-object identifier. The decompile shows
`vtable[832]` reading into a `_QWORD**` (NetGUID data array) and `__int64*` (ObjectId).
In the IntrepidNet plugin, this function likely reads an SIP-encoded index and resolves it
through the GUID pool. The exact encoding (SIP vs full 128-bit NetGUID) depends on the
channel's compression state and whether the GUID was previously assigned.

For spawn bunches where all GUIDs are freshly exported, the server may use SIP-encoded
indices. This is consistent with the generator's existing `SIP(subIdx)` approach working
for blocks 0-7.

## Required fixes for WriteStablyNamedSubobj

The current implementation:
```csharp
w.WriteBit(1);       // isChannelActor=1
w.WriteBit(0);       // hasRep=0
w.WriteSip(subGuid); // sub-object index
w.WriteBit(stably);  // bStablyNamed
w.WriteSip(0);       // ← WRONG: block-level SIP
```

Must become:
```csharp
w.WriteBit(1);       // isChannelActor=1
w.WriteBit(0);       // hasRep=0
w.WriteSip(subGuid); // sub-object index
w.WriteBit(stably);  // bStablyNamed
if (!stably) {
    w.WriteBit(0);   // bNew=0 (existing sub-object)
    // *a3 set to 1 → ReadContentBlockPayload creates 0-bit reader
    // NO block-level SIP
}
// if stably=1: nothing more needed, ReadContentBlockPayload reads SIP(payloadBits)
if (stably) {
    w.WriteSip(0);   // block-level SIP for stably-named blocks
}
```

**Note:** The above assumes block 9's sub-object already exists (bNew=0). If bNew=1,
additional fields (classGuid, hasPayload) are needed.
