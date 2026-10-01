# V3 Spawn Wire Format — Consolidated Reference

> **Status:** PARTIALLY SUPERSEDED (2026-08-24) — the §1 "current framing" (2-block
> @4126/4140, `captured_pc_spawn_reassembled.bin`), the 16-block Appendix E model, and
> the 6-block trailing note are mutually contradictory AND all predate the 2026-08-18
> phantom-fixture retirement and the 2026-08-24 post-SNA trace. Current grammar owner:
> `wire/ReplicationGrammar.md` §2–§3 (+ `evidence/2026-08-23_postSNA_trace.md`); code
> constants now: `SpawnHeaderReader.ContentBlockStart = 4013`, `SpawnTailResidualBits = 0`.
> Full in-file consolidation into `## Superseded` is pending the emitter-fix landing (P5b).
> **Evidence:** IDA decompiles (`sub_3F2C340` / `sub_3F2DA40` — dumps in `docs/ida/`);
> code `src/Aoc.GameServer/Replay/SpawnHeaderReader.cs` (offset constants),
> `src/Aoc.GameServer/Protocol/Emit/PcV3BlockGenerator.cs`; live x64dbg parse
> 2026-08-03 (15,685/15,685 batches).
> **Scope:** Deep V3 reference for the PC ActorOpen: block map, per-block formats,
> SIP encodings, actor-root + post-V3 grammar, generator history. The grammar
> owner (one owner per fact) is `wire/ReplicationGrammar.md`; this doc is the
> deep reference it points to.

> **Current framing (dual offsets, Phase A 2026-08-12):** client-exact
> `ContentBlockStart = 4140` (after the 127-bit `SpawnTailResidualBits`; code
> constant `SpawnHeaderReader.ContentBlockStart`); **4126** is the fixture-walker
> anchor in the reassembled capture (113-bit `FixtureResidualBits` = 4140 − 14).
> The PC ActorOpen content region is **exactly 2 blocks** — block 0 = destroy
> `[0][0]` (140 b, no payload SIP), block 1 = actor-root `[0][1]` + SIP(88)
> (106 b) — closing at bit **4372** in the fixture frame. **`SIP(NumPayloadBits)`
> is read by the caller for every normal `[0x]` block** (2026-08-03 live parse,
> 15,685/15,685 batches); the no-SIP paths are the IDA `*a3==1` dynamic-creation
> branch (dead in practice) and the `bObjectDeleted` destroy path (block 0).
> Overturned 11-block / no-SIP claims: see `## Superseded` below.

## Superseded

- **"No block-level SIP after `[0][0]` blocks" / "No block-level SIP exists in
  ANY verified block (0–10)"** (2026-07-30 bit-walk) — wrong. 2026-08-03 live
  x64dbg parse (15,685/15,685 content-block batches closed exactly to the bit):
  every `[0x]` block — both `[0][0]` and `[0][1]` — reads `SIP(NumPayloadBits)` at
  the caller (`ReadContentBlockPayload` @0x3F2DC35) then carves a payload
  sub-reader (`ApplyContentBlock.total == NumPayloadBits` on every block;
  `ReadFieldHeaderAndPayload` consumes pos 0→total). The 13-bit stub walk
  misaccounts the caller-level SIP (see
  `Debugging/analysis_v3_blocks.md` §Runtime Verification). No-SIP exceptions:
  the IDA `*a3==1` dynamic-creation branch (dead in practice — `*a3` is set 0 at
  entry and never written) and the `bObjectDeleted` destroy path (T2.5,
  2026-08-07). Generator `WriteSip(payloadBits)` emission is correct as-is.
- **"V3 @4011" 11-block table** (blocks 0–10, clean parse ends @4372;
  2026-07-30) — misparse of the 197-bit `SerializeNewActor` spawn-info tail
  (3929..4125): 4011 is inside the tail, not at the first block. Retired by T2.5
  (2026-08-07, IDA bit-walk → exactly 2 blocks) and Phase A (2026-08-12, dual
  offsets 4140/4126). The region is block 0 destroy `[0][0]` (140 b) + block 1
  actor-root `[0][1]` SIP(88) (106 b), closing @4372 in the fixture frame.
- **"`PcV3BlockGenerator.cs` does not compile"** (pre-2026-08-01) — stale;
  resolved 2026-08-01 (`WriteSubobjDynamicWithFullGuid` defined; `WriteSubobjDynamic`
  emits no trailing block SIP).

> ## ✅ VERIFIED (2026-08-11)
>
> V3ContentBlockVerifier_CapturedPcSpawn_Parses4126To4835 test passes:
> - Content block region anchored at bit 4126 (fixture residual 113) with SpawnTailResidualBits 127
> - Block 0 @4126: `[0][0]` destroy, 128-bit NetGUID, bStablyNamed=0, bDeleted=1, CloseReason=0xEE (8-bit ReadByte, NOT 1-bit)
> - Block 1 @4266: `[0][1]` actor-root, SIP(88) = 0xB1 0x00 (continuation-bit-first encoding: ((88 &0x7F)<<1)|1 = 0xB1, terminator 0x00), payload bytes `00-00-00-04-EE-9E-04-03-00-00-80`
> - SIP continuation-bit-first encoding confirmed: WriteSipByte now emits ((value &0x7F)<<1)|1 + 0x00 pad, matching fixture
> - Reader uses Ue5BitReader.Overflowed (IsError removed)

---



## Table of Contents

1. [§1 Verified V3 Block Topology](#1-verified-v3-block-topology)
2. [§2 ReadContentBlockHeader/Payload — IDA-Confirmed Sub-Object Path Grammar](#2-readcontentblockheaderpayload--ida-confirmed-sub-object-path-grammar)
3. [§3 Per-Block Payload Reference](#3-per-block-payload-reference)
4. [§4 Actor-Root Format ([0][1])](#4-actor-root-format-01)
5. [§5 Post-V3 RepLayout Format](#5-post-v3-replayout-format)
6. [§6 Client-Side Function Map](#6-client-side-function-map)
7. [§7 Generator Divergence](#7-generator-divergence)
8. [§8 RPC Format](#8-rpc-format)
9. [§9 Appendices](#9-appendices)

---

## §1 Verified V3 Block Topology

> ## ⚠️ T2.5 CORRECTION (2026-08-07, IDA-grounded bit-walk — 2-block topology)
>
> Supersedes the 2026-07-30 "V3 @4011" table below and the 2026-08-03 live-client note's
> residual 13-bit-stub interpretation. IDA of the shipping binary (`ReadContentBlockHeader`
> `sub_3F2C340` / `ReadContentBlockPayload` `sub_3F2DA40`) re-derived the region: **it
> contains exactly TWO blocks**. Offsets are dual (Phase A, 2026-08-12): the block table
> below is in the **fixture frame** (4126-anchored reassembly); the **client-exact** start
> is **4140** (after the 127-bit `SpawnTailResidualBits` — code constant
> `SpawnHeaderReader.ContentBlockStart`); 4126 = 4140 − 14 (the 14-bit byte-granular SIP
> offset for the SubObjNetGUID, verified 2026-08-10):
>
> - **Block 0 @4126 (140 b)**: `[0][0]` dynamic sub-object **DESTROY** — 2-bit header + 128-bit
>   full IntrepidNetGuid (Obj=169435597217 Srv=983040 Rnd=532217856; the SIP peek misreads as
>   311888 > 0xFFFF → rewind + full-GUID read) + `bStablyNamed=0` + `bDeleted=1` +
>   `CloseReason=0xEE`. No class/outer GUID, **no payload SIP** — `bObjectDeleted` is the ONLY
>   no-SIP case (IDA-verified).
> - **Block 1 @4266 (106 b)**: `[0][1]` actor-root + `SIP(88)` (`0xB1 0x00`) + 88-bit payload
>   `00 00 00 04 EE 9E 04 03 00 00 80` — closes exactly on 4372.
>
> The old "13-bit stubs from 4011" walk was a misparse: bit 4011 is **inside** the 197-bit
> spawn-info tail (3929..4125) of the `SerializeNewActor` header, not at the first block.
> Under the IDA grammar the smallest legal block is 20 bits, so nine stubs cannot fit the
> 115 bits 4011..4126 — that profile is arithmetically impossible. It only summed to the
> same endpoint because its block 9 (`bNew=1` + class SIP `0xEE→119`) has the same 140-bit
> width as the real destroy path.
>
> Full walk + prologue accounting + uniqueness proof:
> `docs/evidence/T2.5_content_block_region.md`.

> ## ✅ V3 CONTENT-BLOCK START & SIP OFFSET VERIFIED (2026-08-10; re-framed 2026-08-12)
>
> The fixture-frame content region is anchored at bit **4126** (confirmed by `SpawnHeaderTests`
> and the walker of `captured_pc_spawn_reassembled.bin`); the **client-exact** stream anchors
> at **4140** — code constant `SpawnHeaderReader.ContentBlockStart = 4140` (Phase A,
> 2026-08-12). The 14-bit offset between the walker-assumed GUID start (4128 in the fixture
> frame) and the capture-log GUID at 4142 (4128 + 14) is the byte-granular SIP encoding for
> SubObjNetGUID. Bits 4142..4269 decode to `ObjectId=10341528 ServerId=60 Randomizer=1860730596`,
> matching `AOC.LogNetPackageMap.log` after `SerializeNewActor END`. SIP for content blocks
> remains byte-granular LSB continuation; `PcV3BlockGenerator.WriteSipByte` is byte-faithful.

> ## ✅ SPAWN-INFO TAIL RESOLVED (2026-08-08, IDA — vtable `off_A8A13A8`, slot 69 `sub_14E8CA0`)
>
> The 197-bit spawn-info tail (3929..4125) that the 4011 misparse fell inside is **stock
> UE5.6 SerializeNewActor** — the "AoC forks SerializeNewActor" hypothesis is RETIRED. The
> FInBunch vtable is `off_A8A13A8` (ctor `sub_3F176F0`); slot 69 = `sub_14E8CA0`, a
> **0-wire-bit** in-memory custom-version cache lookup (the old "mystery width V" was a
> phantom); slot 9 = `sub_3F20F00` custom-version lookup (NOT GetBitsLeft — the SMALL/MAIN
> branch is **EngineNetworkVersion-gated**: `version<23 || ==26` → SMALL, else MAIN;
> `version<13` + `bunch[0x28]&1` forces quantize).
>
> Tail grammar (per vector `has(1)+quantize(1)+[slot69=0 bits]+SMALL(5+3(N+3))|MAIN`,
> interleaved rotation `has+value`; 3×128-bit GUIDs precede at 3545/3673/3801). Full layout:
> `docs/evidence/T2.5_content_block_region.md` §4; reader: `SpawnHeaderReader`
> (`src/Aoc.GameServer/Replay/`, Phase 1 of the spawn plan).

### Verified Block Map (bit-walk of `captured_pc_spawn_reassembled.bin`, fixture frame @4126 / client-exact @4140 — T2.5)

| Block | Start Bit (fixture) | Shape | Bits | Notes |
|-------|-----------|-------|------|-------|
| 0 | 4126 | `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bDeleted=1 + CloseReason `0xEE` | **140** | Dynamic sub-object **DESTROY** — full-GUID path, no class/outer GUID, **no payload SIP** |
| 1 | 4266 | `[0][1]` + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload `00 00 00 04 EE 9E 04 03 00 00 80` @4284..4372 | **106** | Actor-root with payload — closes exactly on 4372 (fixture frame; +14 = client-exact) |

The legacy 11-block "V3 @4011" profile is a MISPARSE of the 197-bit spawn-info tail
(3929..4125) — 4011 lands inside the `SerializeNewActor` spawn-info section, not at the
first block (see the T2.5 callout above).

> **Verified correction 2026-08-10 — SIP offset.** The fixture-frame content region is
> anchored at bit 4126 (confirmed by `SpawnHeaderTests` and the walker); the client-exact
> stream is anchored at **4140** (code constant `SpawnHeaderReader.ContentBlockStart`,
> Phase A 2026-08-12). The 14-bit offset between the walker-assumed GUID start (4128) and
> the capture-log GUID at 4142 is the byte-granular SIP encoding for SubObjNetGUID. Bits
> 4142..4269 decode to `ObjectId=10341528 ServerId=60 Randomizer=1860730596`, matching
> `AOC.LogNetPackageMap.log`. SIP for content blocks remains byte-granular LSB continuation.

### Superseded Claims (historical context)

| Old Claim (WRONG) | Verified Fact |
|-------------------|---------------|
| Block 8 = `[0][1]` actor-root 8-bit `0x08` bTearOff | Block 8 = `[0][0]` SIP(33) stably=0 bNew=0 hasPayload=0 (13b) |
| Block 9 = `[1][0]` subGuid=4873 | Block 9 = `[0][0]` + 128-bit GUID + stably=0 + bNew=1 + byte `0xEE` (140b) |
| Block 10 = `[1][1]` RepLayout 110-bit | Block 10 = `[0][1]` actor-root SIP(88) + 88-bit payload (106b) |
| Block 11 = `[1][1]` bool init 1 bit | Block 11 = `[1][0]` GUID junk (capture garbage) |
| Block 14 = `[0][1]` SIP(96) with `DD 93 60...` | Block 14 = `[0][0]` stub; 12-byte payload exists in **zero** fixtures |
| Block 16 = GlobalGMCommands `[0][0]` 524-bit | Block 16 = `[0][0]` stub in clean parse; 524-bit sub-object only in truncated-tail interpretation (HYPOTHESIS) |
| Block 17 = `[1][1]` SIP(14180) | Bogus, exceeds capture |
| "SIP(payloadBits) always read after every block" (unconditional) | `SIP(NumPayloadBits)` IS read by the caller for every normal `[0x]` block (2026-08-03 live parse, 15,685/15,685); the exceptions are the IDA `*a3==1` dynamic-creation branch (dead in practice) and the `bObjectDeleted` destroy path (block 0) |
| "payloadBits = 4428 (ends exactly at block 15)" | Clean parse ends at 4372 (block 10 end); 4428 was artifact of misaligned walker |
| 11-block profile from bit 4011 (13-bit stubs, "V3 @4011") | Region is 4126..4372 in the fixture frame (client-exact start 4140, Phase A 2026-08-12) with exactly 2 blocks; 4011 is inside the 197-bit spawn-info tail (T2.5, 2026-08-07) |

### General Block Header Format

Every V3 content block starts with a 2-bit header:

```
[1 bit: isChannelActor]  (Bit 0)
[1 bit: hasRep]          (Bit 1)
```

**Bit order confirmed** by IDA assembly at `ReadContentBlockHeader` (`0x3F2C340`):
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

**Critical**: The `*a3` (hasRep output parameter) is set to 0 at function entry and **never written again**.
ReadContentBlockPayload's `if (v22)` check is a dead branch — always false.

### Block Type Summary

| Wire bits [isChan][hasRep] | Generator comment | Meaning |
|---|---|---|
| `[0][0]` | `[0][0]` | Dynamic sub-object stub (read sub-path + SIP + payload) |
| `[1][0]` | `[0][1]` | Stably-named sub-object (no payload) |
| `[0][1]` | `[1][0]` | Actor-root block (SIP + payload decoded via actor-root handler) |
| `[1][1]` | `[1][1]` | Actor RepLayout block (SIP + payload decoded with root replicator) |

> **Note**: The generator comments `[hasRep][isChannelActor]` use the opposite ordering.
> The comments are reversed relative to the wire order.

### Block Type Dispatch (ReadContentBlockPayload behavior)

| Block type | ReadContentBlockPayload | Sub-reader has bits? | Processed by |
|-----------|------------------------|----------------------|--------------|
| `[0][1]` actor-root | Returns 0-bit sub-reader | No (caller reads from parent) | `sub_3F2F820` `a4=1` → `sub_44E4A40` → `sub_44E55B0` |
| `[1][1]` sub-object | Reads SIP(NumPayloadBits) | Yes, NumPayloadBits-wide | `sub_3F2F820` with `a4=0` |
| `[1][0]` stably-named | No payload | No | Not processed |
| `[0][0]` dynamic | Reads SIP(NumPayloadBits) | Yes | Not processed (header-only in capture) |

---

## §2 ReadContentBlockHeader/Payload — IDA-Confirmed Sub-Object Path Grammar

### Source

Complete decompilation of `ReadContentBlockHeader` (`sub_3F2C340`, 5873B / 916 lines) and
`ReadContentBlockPayload` (`sub_3F2DA40`, 530B — complete) from
`AOCClient-Win64-Shipping.exe`. Obtained via IDA MCP on 2026-07-30.

### ReadContentBlockHeader Sub-Object Path Format

When `hasRep=0`, `vtable[832]` is called with the bunch reader and creates a sub-object replicator.
The sub-object path data is consumed from the reader:

#### Step 1: Read sub-object NetGUID

```c
v21 = vtable[832](channel_obj, reader, guidPool, &v117, &v127);
// v117 = NetGUID data array (resolved from stream)
// v127 = ObjectId extracted from NetGUID
```

#### Step 2: Read bStablyNamed

```c
v45 = read_bit(reader);    // 1 bit from stream
```

#### Step 3a: If bStablyNamed == 1 (stably-named)

```c
if (v45) {
    if (!v117) return 0;    // sub-object not found → error
    return v117;            // sub-object found → return it
}
// No more stream reads. Sub-path is complete.
```

**[CONFIRMED]:** For stably=1, the sub-object path is: `NetGUID + bStablyNamed(1)`. No additional
fields are read. The block's subsequent `SIP(payloadBits)` (read by ReadContentBlockPayload) is
the actor-root / property payload size.

#### Step 3b: If bStablyNamed == 0 (dynamic sub-object)

**Read bNew + classGuid (bit-budget dependent):**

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

**If bNew == 1 (new sub-object is created):**

```c
if (v50) {    // v50 = bNew
    // ... cleanup existing sub-object from channel's array ...
    *(_BYTE *)v115 = 1;    // set *a3 = 1 (dynamic created flag)
    return 0;
}
```

**[CONFIRMED]:** When bNew=1, the sub-object is created and `*a3` is set to 1.
This means `ReadContentBlockPayload` will create a 0-bit sub-reader.

**If bNew == 1 (new sub-object):**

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

### ReadContentBlockPayload Behavior (sub_3F2DA40)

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

**[CONFIRMED]:** When `v21` (`*a3` out param from ReadContentBlockHeader) is 1, the payload
reader creates a **0-bit sub-reader** and returns immediately. **No SIP(payloadBits) is read
from the stream.**

**[CONFIRMED]:** When `v21` is 0, the payload reader reads `SIP(payloadBits)` via `vtable[408]`
and creates a sub-reader with that many bits.

**[CONFIRMED]:** `v21` (`*a3`) is set to 1 only in the dynamic sub-object creation path
(stably=0, bNew=1, object successfully created). It is initialized to 0 at function entry and
is NEVER set to 1 in the stably-named path or the early-return path.

### Complete Wire Format for Each Sub-Object Path

**For stably=1 (stably-named sub-object):**
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 1]                  ← no more sub-path reads
[SIP: payloadBits]                         ← read by ReadContentBlockPayload
[payloadBits: payload data]                ← decoded by ApplyContentBlock
```

**For stably=0, bNew=0 (existing dynamic sub-object):**
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 0]
[1 bit: bNew = 0]                          ← *a3 set to 1 → 0-bit sub-reader
// NO SIP(payloadBits) — ReadContentBlockPayload creates 0-bit reader
// NO payload data
```

**For stably=0, bNew=1, hasPayload=0 (new sub-object, no payload):**
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 0]
[1 bit or NetGUID: bNew + classGuid]       ← class validation
[1 bit: hasPayload = 0]
[SIP: payloadBits]                         ← read by ReadContentBlockPayload
// payloadBits should be 0 (no payload data)
```

**For stably=0, bNew=1, hasPayload=1 (new sub-object with payload):**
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

### Root Cause of ContentBlockFail at Block 9 (Historical — Now Fixed)

The generator's `WriteStablyNamedSubobj` for block 9 (stably=false) previously wrote:
```
header [1][0] (2 bits)
SIP(4873)          ← sub-object index
stably=0 (1 bit)
SIP(0)             ← ERRONEOUS: this is the block-level SIP
```

The client's `ReadContentBlockHeader` for this block read:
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
and does NOT read SIP(payloadBits). The 6 orphaned bits from the partial SIP(0) became the
start of block 10's header, shifting all subsequent blocks by 6 bits.

### Required Fixes for WriteStablyNamedSubobj (Verified Topology)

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

### [HYPOTHESIS] vtable[832] Reads SIP-Encoded Index, Not Full NetGUID

The generator uses `SIP(subIdx)` for the sub-object identifier. The decompile shows
`vtable[832]` reading into a `_QWORD**` (NetGUID data array) and `__int64*` (ObjectId).
In the IntrepidNet plugin, this function likely reads an SIP-encoded index and resolves it
through the GUID pool. The exact encoding (SIP vs full 128-bit NetGUID) depends on the
channel's compression state and whether the GUID was previously assigned.

For spawn bunches where all GUIDs are freshly exported, the server may use SIP-encoded
indices. This is consistent with the generator's existing `SIP(subIdx)` approach working
for blocks 0-7.

---

## §3 Per-Block Payload Reference

> **Note:** Block type dispatch (when `[isChannelActor][hasRep]` maps to which handler)
> is defined in §1 — see [Block Type Dispatch](#block-type-dispatch-readcontentblockpayload-behavior).
> The per-block tables below use the same `[isChannelActor][hasRep]` notation for the Header row.

### Block 0
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Emitting subIdx=0, stably=false, bNew=false, hasPayload=false |

### Block 1
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Same as block 0 |

### Block 2
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Same as block 0 |

### Block 3
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 63 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~15 bits |
| **Maps to** | Dynamic sub-object, subGuid=63, stable=0, dyn=0 |
| **Generator** | ✅ Emitting subIdx=63 |

### Block 4
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 1 (SIP) |
| bStablyNamed | 1 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | 11 bits |
| **Maps to** | Stably-named sub-object, subGuid=1 |
| **Generator** | ✅ Emitting subIdx=1, stably=true |

### Block 5
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Same as block 0 |

### Block 6
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Same as block 0 |

### Block 7
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Same as block 0 |

### Block 8
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 33 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | 13 bits |
| **Maps to** | Dynamic sub-object, subGuid=33 |
| **Generator** | ✅ Emitting subIdx=33 |

### Block 9 — Full-GUID Dynamic Sub-Object
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| NetGUID | Obj=169435597217, Srv=983040, Rnd=532217856 (128-bit full GUID) |
| bStablyNamed | 0 |
| bNew | 1 |
| classType | `0xEE` (byte, SIP(119)) |
| **Size** | 140 bits |
| **Maps to** | Dynamic sub-object with full NetGUID path (bits_left ≥ 30 branch) |
| **Generator** | ✅ `classType 119` consistent with byte `0xEE` (SIP(119) = `0xEE`) |

### Block 10 — Actor-Root [0][1]
| Field | Value |
|-------|-------|
| Header | `[0][1]` |
| SIP(payloadBits) | 88 (2-byte `0xB1 0x00`) |
| **Payload** | 88 bits @4284..4372 (bytes: `00 00 00 04 ee 9e 04 03 00 00 80`) |
| **Total Size** | 106 bits |
| **Maps to** | Actor-root with SIP command-tree payload |
| **Generator** | ✅ Emitting 88-bit payload |

### Blocks 11+ (Capture Garbage)
| Field | Value |
|-------|-------|
| Header | `[1][0]` GUID junk |
| **Status** | Capture-specific garbage/truncation — NOT authoritative |

---

## §4 Actor-Root Format ([0][1])

> ## ⚠️ SUPERSEDED
>
> This entire section was written based on **pre-correction (misaligned) walker data**.
> The following facts have changed since the verified bit-walk of `captured_pc_spawn_reassembled.bin`:
>
> - **Block 8 is now verified as `[0][0]`** (SIP(33) stably=0 bNew=0 hasPayload=0, 13 bits) —
>   **NOT** a `[0][1]` actor-root block. The "Flag=0 — Compact SerializeInt Format" section below
>   describes Block 8's *old interpretation* and is **NOT authoritative**.
> - **Block 10 is the only verified `[0][1]` actor-root block** (SIP(88) + 88-bit payload, 106 bits).
> - **Block 14 is a `[0][0]` stub** — the "Flag=1 — Full SIP Command-Tree Format" section describes
>   Block 14's *old interpretation* and is **NOT authoritative**.
> - The "Dual-Encoding Flag-Bit Selection" hypothesis (that `[0][1]` payloads have a 1-bit flag
>   selecting between two formats) was based on misaligned data and has **NOT been confirmed**.
> - The `sub_44E55B0` SIP command-tree decoder (actor-root handler) is the confirmed path for
>   `[0][1]` blocks, but the specific flag-bit encoding and Block 8/14 details are superceded.
>
> **What remains valid:** The actor-root dispatch description (§4 "Fast-Path", "sub_44E55B0 Main Loop",
> "Phase 2 Bug", "Known Unknowns") describes the *general* actor-root decoding path for `[0][1]` blocks
> and may still be applicable to Block 10's 88-bit payload. However, the specific block-level
> interpretations in this section are superseded by the verified topology in §1 and §3.

### Dual-Encoding Flag-Bit Selection (SUPERSEDED — Pre-Correction)

> **This subsection is superceded.** The hypothesis that `[0][1]` actor-root payloads have a
> 1-bit flag selecting between two encoding formats was based on misaligned walker data.
> See the SUPERSEDED banner above.
>
> **Key finding (2026-07-26, superseded):** The `[0][1]` actor-root payload was believed to
> have a 1-bit flag at position 0 that selects between two encoding formats:

### Flag=0 — Compact `SerializeInt` Format (Block 8) (SUPERSEDED)

> **SUPERSEDED.** Block 8 is verified as `[0][0]` SIP(33), not `[0][1]`.

```
[flag=0]
loop:
  handle = ReadSerializeInt(reader, MAX=37)    // 6-bit handle
  if handle == 0: break                         // terminator
  read value with type-determined size          // no SIP prefix
```

Block 8 (8 bits): flag=0, handle=4 (`bTearOff`), Bool=0. All 8 bits consumed.
No SIP value-size prefix — value sizes are determined by property type.

### Flag=1 — Full SIP Command-Tree Format (Block 14) (SUPERSEDED)

> **SUPERSEDED.** Block 14 is verified as `[0][0]` stub, not `[0][1]`.

```
[flag=1]
ReadIntPacked(terminator)                  // lower 16 bits = terminator counter
[optional: 4-byte raw int32 from byte buffer]
loop:
  cmdPlus1 = ReadIntPacked(reader)          // vtable[408] — SIP!
  if cmdPlus1 == 0: break                   // terminator
  valueBits = ReadIntPacked(reader)         // vtable[408] — SIP!
  read valueBits of value data              // recursive processing
```

Block 14 (96 bits): flag=1, SIP terminator=119, cmdPlus1=119 (cmdIndex=118),
valBits=50, 50 bits nested command data. cmdIndex > 35 indicates this is a
subobject/component in the class command table.

### Key Differences from [1][1] RepLayout Format

| Aspect | Actor-root `[0][1]` | RepLayout `[1][1]` |
|--------|--------------------|--------------------|
| Command selection | `SIP(cmdIndex+1)` (variable-length, terminator=0) | `SerializeInt(handle, MAX)` (fixed-width, sentinel=MAX) |
| Termination | `SIP(0)` sentinel (value 0) | Sentinel handle (handle == MAX) |
| Value bits | `SIP(valueBits)` prefix via vtable[408] | `SIP(NumPayloadBits)` prefix via vtable[408] |
| Recursive nesting | Yes (handles nested sub-commands) | No (flat property handles) |

### Fast-Path: sub_44E5420 vs Normal-Path: sub_44E4A40

The `[0][1]` dispatch goes through `sub_44E4A40` which checks a context bit:

```c
// sub_44E4A40 (ActorRootPreInit):
if (*(_BYTE *)(context + 240) & 1)  // context flag?
    return sub_44E5420(a1, context, ...);   // FAST PATH

// Normal path:
read_1_bit(reader);                      // flag bit
cmdCount = ReadIntPacked(reader);        // vtable[408] — SIP
if (flag_bit_set)
    read_32_raw_bits(reader);            // 4 bytes
// ... process via sub_44E6570
```

**Fast path** (`sub_44E5420`):
1. Read 1 flag bit from reader
2. Call `sub_44E55B0` which reads SIP command tree (as above)
3. No additional wrapper — the SIP command tree IS the payload

**Normal path** (`sub_44E4A40`): Contains a 1-bit flag + SIP count + optional 32 raw bits
before reaching `sub_44E55B0`. Used when the context flag is NOT set.

For the PC spawn blocks, the fast path is likely used (context flag set for standard actors).

### sub_44E55B0 Main Loop (IDA Confirmed — valueBits/buffer-inside-buffer grammar)

> **VERIFIED CORRECTION (2026-08-03):** The earlier loose description
> (`[SIP(cmd+1)][SIP(valueBits)][value]`) conflated two distinct reads. The 2nd wire
> SIP is **valueBits** (a bit count read from the wire reader), and `elementCount` is
> read separately **from inside the value buffer** that those bits are copied into. This
> is confirmed by `sub_1444E55B0.txt:223-248,329` and implemented correctly in
> `src/Aoc.Protocol/Replication/ActorRootReader.cs:Decode` (lines 251-266).

Wire-side reads (from the bunch reader), per IDA line numbers:

```c
while (true) {
    // --- WIRE READS (from the bunch/outer reader) ---
    cmdIndexPlus1 = ReadIntPacked(reader);      // line 179: vtable[408] — SIP
    if (cmdIndexPlus1 == 0) break;               // line 182: terminator
    cmdIndex = cmdIndexPlus1 - 1;                // line 187: 1-based → 0-based
    if (cmdIndex >= layout_property_count) break; // line 189: bounds check (a4+32)
    entry = properties + 40 * cmdIndex;          // line 201: 40-byte stride
    if (entry.typeHash == 0) continue;           // line 203: skip empty entries

    valueBits = ReadIntPacked(reader);           // line 225: vtable[408] — SIP (bit COUNT)
    sub_1414F3CC0(valueBuffer, reader, valueBits, 0); // line 248: copy valueBits from
                                                     //   wire into a 41-byte local buffer

    // --- BUFFER READS (from the valueBuffer sub-reader, NOT the wire) ---
    elementCount = ReadIntPacked(valueBuffer);   // line 329: sub_1414F5750 — SIP
    if (elementCount > 0xFFFF) goto error;       // line 353: guard

    if (elementCount == 0) {
        // Leaf property — remaining valueBuffer bytes are the raw value
        // (decoded by sub_1444E6B90 at line 574 using the property's type byte)
    } else {
        // Nested structure — element loop reads from valueBuffer:
        for (i = 0; i < elementCount; i++) {
            subCmdPlus1 = ReadIntPacked(valueBuffer);  // line 386: per-element sub-command
            sub_1444E55B0(valueBuffer, ...);           // line 448: RECURSIVE on buffer
        }
        // Stray-8-bit check (lines 486-518): if exactly 8 bits remain in valueBuffer,
        // consume them; any other remainder is an error.
    }
}
```

**Critical distinction:** `valueBits` is read from the **wire reader** and is a bit
count; `elementCount` is read from the **value buffer** (the bits that were just copied
off the wire). They are not interchangeable. The buffer-inside-buffer structure is what
makes the recursion work: each nested `sub_1444E55B0` call continues reading from the
same value buffer, not the outer wire stream.

**Schema-agnostic port:** `src/Aoc.Protocol/Replication/ActorRootReader.cs` implements this
exactly. The protocol layer emits `ActorRootEntry(CmdIndex, ElementCount, ValueBits,
RawValue, NestedEntries, BitsConsumed)` tuples; interpretation of `CmdIndex` against the
class command table (the FRepCmdType 0–25 semantics, sourced from `sub_1444CC290` per
`RE-COMPLETE-FRepCmdType.md`) is deferred to the `Aoc.GameServer` schema layer.

### Phase 2 Bug — ReadPackedUInt32 vs ReadSip Continuation Flag

`DecodeActorRootStream` used `ReadPackedUInt32` (MSB continuation at bit 7) for
vtable[408] calls, but UE5's `FBitReader::ReadIntPacked` uses **first-bit continuation**
(bit 0 in our LSB-bit-order reader — matching `ReadSip`). This caused two bugs:

1. **Wrong continuation check:** `ReadPackedUInt32` checks `byteValue & 0x80`
   (last-read bit). The first SIP byte (value 119) was read as `0xEE`, where
   bit 7 = 1 → continuation flag set → reader consumed more bytes → produced
   `cmdPlus1=9454` instead of `119`.
2. **Wrong data extraction:** `ReadPackedUInt32` extracts `byteValue & 0x7F`
   (bits 0-6 of reversed byte). `ReadSip` correctly extracts `(byteValue >> 1) & 0x7F`
   (bits 1-7 of reversed byte matching UE5's first-read-bit-as-MSB byte assembly).

**Fix:** Replace `ReadPackedUInt32` with `ReadSip` for all vtable[408] calls in
`DecodeActorRootStream`. This matches the `sub_44E55B0` IDA analysis.

### Known Unknowns (payload content)

1. **Block 8** — flag=0 compact format: handle 4 (`bTearOff`=false). Confirmed.
2. **Block 9** — ~0 payload bits, subGuid=4873. What component or subsystem?
3. **Block 11** — 1-bit payload. Trivial but load-bearing.
4. **Block 14** — flag=1 SIP format: cmdIndex=118. Maps to which subobject/component?
   Requires schema component definitions for index resolution.
5. **Fast-array per-element body** — `DecodeFastArrayDelta` is already ported
   (`ActorRootReader.cs`, `FastArrayDelta (sub_44D5530)` region) with `FadElement` records
   and `legacy` flag. Will exercise once the FRepLayout table exists (e.g., properties like
   `TreasureMapRenderActors_Key` in `PcSchema.cs`). Blocking dependency: FRepLayout table
   reconstruction (Track-2).

---

## §5 Post-V3 RepLayout Format

### SerializeInt(handle, MAX) Encoding

**Format** (confirmed by IDA `sub_3F2DC60` = `ReadPropertyChangeHeader`):
```
[SerializeInt(handle, MAX)] [SIP(NumPayloadBits)] [value]
— ALWAYS LEGACY format with SIP prefix between handle and value
```

### Handle Encoding (`FBitWriter::SerializeInt` at sub_14F55E0, vtable[0x190])

- LSB-first bit writing
- Number of bits VARIES: loop continues while `mask + writtenValue < max`
- For small values relative to max, fewer bits are written than `ceil(log2(max))`
- Example: handle=14 with max=193 → 8 bits (ceil(log2(193))=8). Bits: 0,1,1,1,0,0,0,0 (value 14 in 8-bit LSB). Loop: mask runs 1→2→4→8→16→32→64→128→256, stops because 256+14=270≥193.
- Example: handle=14 with max=37 → 5 bits. Loop: mask 1→2→4→8→16→32, stops because 32+14=46≥37.

```c
// sub_14F55E0 — FBitWriter::SerializeInt(reader, &value, max)
bits_needed = ceil(log2(max));  // max 37 → 6, max 193 → 8

// Write bits LSB-first, one at a time
for (mask = 1; mask + writtenValue < max; mask <<= 1) {
    if (mask & value) {
        buffer[pos >> 3] |= bitMask[pos & 7];  // OR bit into byte
        writtenValue += mask;
    }
    pos++;
}
```

**Key property:** The loop exits early when `mask + writtenValue >= max`. For **small values**,
fewer bits are written than `ceil(log2(max))`:
- Value 14 with max=37: writes only 5 bits (not 6) — bits for 2+4+8=14, mask=16, written=14, 16+14=30 < 37, continue; mask=32, 32+14=46 >= 37 → stop
- Value 36 with max=37: writes 6 bits (all used)

**Reader side** (`FNetBitReader::ReadInt` at vtable[0x190]) must use the same early-exit logic —
it cannot simply read `ceil(log2(max))` bits blindly. The reader reconstructs the value by
reading bits until `accumulated + next_mask_value >= max`.

### MAX Context — NOT a Constant 37, Depends on Chunk State

- `max = *chunk + 1 + chunk[10]` where `chunk[0]` = startHandle, `chunk[10]` = numHandles in this chunk
- First chunk for PC: startHandle=0, ~192 handles → max=193 → 8-bit encoding
- Standard UE5 path walks a linked list of chunks (`v8 = (_DWORD *)*((_QWORD *)v8 + 1)`),
  comparing `chunk.startHandle <= handle < chunk.startHandle + chunk.numHandles`
- AOC-custom path uses hash table lookup and max = `max(2, num_properties)` from the property count

Two code paths in `ReadPropertyChangeHeader`:

| Path | Condition | Handle encoding MAX | Lookup method |
|------|-----------|-------------------|---------------|
| AOC/GamePlugin | `(a1->72)->240 & 1` set | `ReadInt(reader, &handle, max(2, num_properties))` — max = max(2, property count) | Hash table `v28[v23 & (v8[50] - 1)]` |
| Standard UE5 | flag NOT set | `ReadInt(reader, &handle, *chunk + 1 + chunk[10])` where chunk[0]=startHandle, chunk[10]=numHandles | Linked-list chunk walk: compare `chunk.startHandle <= handle < chunk.startHandle + chunk.numHandles` |

Both paths converge at the same `SIP(NumPayloadBits)` read via vtable[0x198], then `sub_14F5CB0`
creates a sub-reader for the value.

**Terminator:** The property loop ends when `handle == MAX` (the sentinel value).

### Decoded from `captured_pc_replayout_tail.bin` (107 bytes / 856 bits)

| Handle | Property | Payload Bits | Notes |
|--------|----------|-------------|-------|
| 192 (0xC0) | `ClientOpenCraftingStationUI` | SIP-prefixed | First handle in the tail. An RPC, not a regular property. Encoded with max≈193 → 8-bit handle. |
| ...more handles... | (not yet decoded) | ... | The 107-byte tail contains multiple handle-value pairs |

### Generator Issues (Historical — Root Cause of ContentBlockHeaderObjFail)

**Generator emits:** ❌ **STRUCTURALLY WRONG** in TWO ways:
1. **Location**: Post-V3 data is wrapped inside a `[0][1]` V3 block (block 16) instead of sitting
   as raw tail after the V3 stream. The Post-V3 handle loop at `sub_3F2F820` never sees it.
2. **Content**: emits handle 14 (PlayerState NetGUID) hardcoded with `WriteSerializeInt(14, 37)`.
   The captured tail starts with handle 192 (`ClientOpenCraftingStationUI` RPC) encoded with max≠37.

**ROOT CAUSE of `ContentBlockHeaderObjFail`:** Because the Post-V3 data is inside a `[0][1]` block,
it's consumed by the actor-root parser (not the Post-V3 loop). The Post-V3 loop reads whatever
buffer padding follows the V3 end marker. The remnant bits mis-decode as handle 192,
`ReadFieldHeaderAndPayload` for `ClientOpenCraftingStationUI` fails on the garbled payload →
bunch error → next `ReadContentBlockHeader` detects error → `ContentBlockHeaderObjFail` (cascade).

### Error Chain Cascade — `ContentBlockHeaderObjFail` (Confirmed via IDA + AOC.log + x64dbg)

```
1. Post-V3 loop at BEDC60 calls ReadPropertyChangeHeader (sub_3F2DC60)
   └─ Reads handle via vtable[0x190] SerializeInt → handle = 192 (0xC0)
   └─ Reads SIP(NumPayloadBits) via vtable[0x198]
   └─ Reads handle payload via sub_14F5CB0

2. ReadFieldHeaderAndPayload fails:
   └─ "Error reading payload. Object: AoCPlayerControllerBP_C, OutField: ClientOpenCraftingStationUI"
   └─ The payload bits in our generated data don't match what the RPC schema expects
   └─ Bunch error flag set: a2[41] & 2

3. Next V3 block iteration in ProcessBunch:
   └─ Calls ReadContentBlockHeader (sub_3F2C340)
   └─ Detects bunch error flag at 0x3f2c3a6: test byte ptr [rsi+29h], 2
   └─ Takes error path at loc_3F2C3F8
   └─ Returns 0/early exit after logging error
```

### The True Sequence (Real Server)

The real server does NOT use a Post-V3 naked section. The captured data has V3 blocks 0-16
(block 16 is a `[0][0]` dynamic sub-object for GlobalGMCommands), followed by what appears
to be truncated data beyond the capture boundary. The LEGACY PlayerState handle (14) in the
Post-V3 section is the emulator's invention — it was extracted from the C++ reference's
`WritePostV3RepLayout` call, but that function may not be reached in production (gated by
conditions not yet triggered). The V3 stream terminates naturally when the bunch's declared
data is fully consumed, without requiring a `[0][1] SIP(0)` end marker.

### Fix (if Post-V3 data is needed)

**Wrap the Post-V3 LEGACY data in a proper V3 block header.** Replace:
```
blocks 0-15 | [0][1] SIP(0) | naked LEGACY SI(14,37) SIP(n) value
```
With:
```
blocks 0-15 | [0][1] SIP(legacyBits) [SI(14,37) SIP(n) value] | [0][1] SIP(0)
```

The `[0][1]` block header format (isChannelActor=0, second_bit=1) returns the actor replicator
without sub-object path reading, and the sub-reader contains only the LEGACY property stream
at correct alignment. `ReadPropertyChangeHeader` sees the complete `[SI(handle)][SIP(bits)][value]`
sequence without corrupted prefix bits.

### Block Type Validation

For this fix to work, the `connection+0xF0 & 1` flag must be set to 1 (LEGACY), which is
confirmed because block 10's captured data uses LEGACY handle encoding
(`[SI(9,37)][SIP(14)][empty ByteArray value]` + terminator `SI(0,37)`). If the flag were 0
(V3 flat command blocks), block 10 would also fail on the real client.

### LEGACY Format is Unconditional

**Key finding:** Both the stock UE5 path and the AOC-custom path in `ReadPropertyChangeHeader`
converge at the same `SIP(NumPayloadBits)` read via `vtable[408]`. The LEGACY format with
SIP length-prefix is **always used** — not gated by any `bUseLegacyFlags` flag:

```
[SerializeInt(handle, MAX)]    // MAX = total commands in class CmdTable
[SIP(NumPayloadBits)]          // bits consumed by the property value
[NumPayloadBits bits of value] // the actual value data
```

**Stock UE5 path:**
- MAX = `*a3 + 1 + a3[10]` where `a3` = CmdTable pointer; `*a3` = starting handle index; `a3[10]` = cmd count
- CmdTable lookup via linear search through parent class chain

**AOC-custom path:**
- MAX = `max(2, *(int*)(a4+32))` where `a4` = ChangelistData/ExtraInfo
- Handle checked against `*(int*)(a4+32)` (per-class count)
- CmdTable lookup via hash table (parameter `a3` = hash table)

**Terminator:** The property loop ends when `handle == MAX` (the sentinel value).

### Verified-Correct C# Format

Both `ActorRootReader.DecodeProperties` and `PcV3BlockGenerator.WriteRepLayoutBlock`
now match the IDA ground truth (`sub_143F2DC60`):

```
[WriteSerializeInt(handle, 37)]    // MAX = 37 (PC schema handles 1-35, sentinel 36)
[WriteSip(numPayloadBits)]         // SIP prefix matching vtable[408]
[numPayloadBits bits of value]     // value data
```

MAX = 37 confirmed from IDA: the sentinel is when `handle == MAX` (value 36 is the
terminator, handles are 1-35). This is NOT ~139 as earlier hypothesized.

---

## §6 Client-Side Function Map

### Target Functions (IDA Addresses, RVAs relative to PE image base 0x140000000)

| RVA | Size | Symbol | Purpose |
|-----|------|--------|---------|
| `0x3F2A2A0` | 3952B | `UActorChannel::ReceivedBunch` / `ProcessBunch` | Main bunch processing loop — drives V3 content block loop |
| `0x3F2C340` | 5873B | `UActorChannel::ReadContentBlockHeader` | Reads V3 block headers: `[bit:isChannelActor][bit:hasRep]` + NetGUID for sub-objects |
| `0x3F2DA40` | 530B | `ReadContentBlockPayload` | Orchestrates header read + SIP payload + sub-reader creation |
| `0x3F2DC60` | 1917B | `ReadPropertyChangeHeader` / `ReadFieldHeaderAndPayload` | **CONFIRMED.** Reads `[SerializeInt(handle,MAX)][SIP(NumPayloadBits)][value]` for each field in Post-V3 RepLayout |
| `0x3F2F820` | ~2000B | `ApplyContentBlock` / `ProcessContentBlock` | Dispatches content block processing — actor-root vs sub-object |
| `0x44E4620` | 1048B | `ReceiveRPC` | RPC function handler — dispatches sub-reader to function implementation |
| `0x44E4A40` | — | `ActorRootPreInit` | Reads 1 flag bit, forks to AOC or stock path |
| `0x44E5420` | — | `ActorRootAoc` | AOC-custom actor-root handler: reads 1 bit + SIP, calls sub_44E55B0 |
| `0x44E55B0` | — | `ActorRootProcess` | Recursive actor-root: `[SIP(cmdIndex+1)] [SIP(valueBits)] [value]` — terminator=0 |
| `0xBEDC60` | — | Function B | Post-V3 handle loop — calls `ReadPropertyChangeHeader` in a loop until sentinel handle |
| `0x4412750` | 1310B | `ClientRestart_Implementation` | ClientRestart RPC implementation — handles pawn possession |
| `0x3F33E80` | — | Apply Single Property Value | Decodes the value bits from the value sub-reader and applies to the actor |
| `0x3F226C0` | — | Find Channel for Replicator | Hash-map lookup: hash(replicator_ptr) → index into channel's hash table |
| `0x3F1F550` | — | Create Channel for Replicator | Creates a new FRepChangelistState for a replicator that doesn't have one yet |
| `0x3F24AD0` | — | Handle Table Lookup | Returns handle table (non-NULL for LEGACY, NULL for V3) |

### Vtable Dispatch (Verified in IDA)

The two content-block formats map to two different virtual functions:

| vtable offset | Index | Function | Signature | Used for |
|---|---|---|---|---|
| `0x188` (392) | 49 | `ReadSerializeBits` | `(this, data, numBits)` — bulk bit copy | Sub-reader creation |
| `0x190` (400) | 50 | **`SerializeInt`** | `(this, &value, max)` — bounded int, `ceil(log2(max))` bits | LEGACY handles (vtable[400]) |
| `0x198` (408) | 51 | **`ReadIntPacked` (SIP)** | `(this, &value)` — first-bit continuation | LEGACY payload sizes AND actor-root cmd/values (vtable[408]) |

`vtable[408]` is SIP (same as `ReadSip`/`WriteSip` in C#). `vtable[400]` is
`SerializeInt` (same as `ReadSerializeInt`/`WriteSerializeInt`). They are separate
virtual functions with different call signatures — not different encodings of the
same function.

### Sub-Reader Functions

#### sub_14F5CB0 (Create Sub-Reader)
```
a1: output sub-reader object (v106 or v94)
a2: source reader (bunch/channel reader)
a3: num_bits

- Sets total_bits = a3, current_pos = 0
- Internal buffer state allocated to ceil(a3/8) bytes
- Copies a3 bits from source reader to sub-reader's internal buffer
- Advances source reader by a3 bits
```

#### sub_161FEC0 (Init Sub-Reader from Buffer)
```
Initializes a sub-reader from an existing buffer:
- Sets data pointer = source buffer
- Sets total bits
- Current position = 0
```

### ReceivedBunch Loop (sub_3F2A2A0)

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

### ApplyContentBlock Detail (sub_3F2F820)

**Parameters:**
- a1: FRepChangelistState
- a2: sub-reader (V3 block payload bits)
- a3: flags
- a4: isNewActor (from isChannelActor bit)
- a5: output flags

**New Actor Initialization (a4 = true):**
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

**Field Reading Loop:**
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

### ReadFieldHeaderAndPayload (sub_3F2DC60) Detail

**Parameters:**
- a1: FRepLayout / connection state
- a2: replicator (used for debug name)
- a3: replication instance (v79 from `sub_1637400(v13+528, a1+72)`)
- a4: handle table (from `sub_3F24AD0`, NULL for non-LEGACY path)
- a5: sub-reader (the V3 block payload)
- a6: output = pointer to property handle
- a7: short-lived value sub-reader

**Branch at `*(a1+72+240) & 1` (actually `*(connection+0xF0) & 1`):**

**LEGACY (flag=1, a4 must be non-null):**
```
SerializeInt(handle, max=*(a4+32))       → vtable[400]
lookup: *(a4+24) + 40*handle → property entry → r8d = entry[20] (property index)
hash-table lookup through a3's hash chain for property FField
output handle → *a6
SIP(numValueBits)                         → vtable[408]
create value sub-reader: sub_14F5CB0(a7, a5, numValueBits)
return 1
```

**Non-LEGACY (flag=0):**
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

**Termination — NO special terminator value:**

The function does NOT use `SIP(0)` or any other sentinel value to signal end of fields.
The only termination condition is `handle >= MAX`:
- **LEGACY path**: max = `*(a4 + 32)` (handle table size). Read returns 0 when handle >= this size.
- **Non-LEGACY path**: max = `*a3 + 1 + a3[10]` (command block range). Read returns 0 when handle >= this range.

There is **no framing between consecutive field commands**. After processing one field's
`[value data]`, the next field's `SerializeInt(handle, MAX)` is read immediately from the next
bit in the sub-reader.

**Consequence for the emulator**: Writing `SIP(0)` (value 0) between fields causes the next
`ReadFieldHeaderAndPayload` iteration to read handle 0 via `SerializeInt(0, 4096)`. Since
0 < MAX, this is treated as a valid field lookup — it does NOT terminate the loop. The
resulting lookup finds no command block entry for handle 0, producing `"Invalid replicated field 0"`.

**Return values:**
- 1: successfully read one field (handle + value)
- 0: end of block (no more fields), or error

### The `connection+0xF0 & 1` Flag

This is NOT the "use V3" flag. It determines whether handle tables are used:
- **SET (1)**: LEGACY format with handle tables. `sub_3F24AD0` returns a valid handle table
  (because it checks this flag and returns non-NULL only when set). The field-reading uses
  `SerializeInt(handle, MAX)` where MAX comes from the handle table.
- **CLEAR (0)**: V3 format with flat command blocks. `sub_3F24AD0` returns NULL. The
  field-reading uses `SerializeInt(handle, MAX)` where MAX comes from the command block
  `|cmdStart + 1 + numCmds|` range.

The flag appears to be `Connection->bUseLegacyReplication` or similar. In UE5.6 shipping,
this is controlled by server capability negotiation. The real server likely sends this flag
cleared (0) to enable V3 format.

---

## §7 Generator Divergence

### Fixed Bugs (No Longer Divergent)

| Issue | Status |
|-------|--------|
| Block 10 LEGACY format missing SIP prefix | **Fixed** — `DecodeRepLayoutStream` now reads `[SI(handle,37)][SIP(bits)][value]` matching IDA `sub_3F2DC60` |
| Block 10 MAX was wrong | **Fixed** — MAX = 37 (not 139) |
| Block 14 actor-root reading incorrect SIP | **Fixed** — `DecodeActorRootStream` used `ReadPackedUInt32` (MSB continuation, wrong). Now uses `ReadSip` (first-bit continuation, matching vtable[408]) |
| WriteSip vs WritePackedUInt32 encoding | **Fixed** — all SIP fields use `WriteSip` (first-bit continuation, vtable[408]) |
| Block 8 actor-root 8-bit payload | **Resolved** — flag=0 compact SerializeInt format: handle 4 (`bTearOff`=false), all 8 bits consumed |
| PC V3 bit-length framing | **Partially fixed** — `PcV3BlockGenerator.Build` no longer appends synthetic V3 end marker, returns exact `out int payloadBits`. **Note:** The old claim "verified `payloadBits = 4428` (ends exactly at block 15)" is **superseded** by the 2026-07-30 bit-walk which shows clean parse ends at bit 4372 (block 10 end). 4428 was an artifact of the misaligned walker. |
| PC bunch `bHasPackageMapExports=1` | **Fixed** — `BuildBunch` now sets `ExplicitHasPme = true, HasPmeValue = true` |
| LEGACY format (`[1][1]`) | **Verified correct** — `DecodeRepLayoutStream` reads `ReadSerializeInt(handle, 37)` + `ReadSip(payloadBits)` matching IDA-discovered `sub_3F2DC60` |
| Actor-root format (`[0][1]`) | **Fixed** — `DecodeActorRootStream` now uses `ReadSip` (not `ReadPackedUInt32`) for vtable[408] `ReadIntPacked` calls |

### Remaining Divergence

| Block/Region | Generator emits | Capture has | Why |
|--------------|----------------|-------------|-----|
| 10 | Handle 9 (empty ByteArray) | Handles 9 + 16 (CustomDelta) | Content count mismatch, not format error |
| 14 | Hardcoded raw bytes (96 bits) | 96-bit actor-root command stream | cmdIndex=118 maps to a subobject/component not defined in `PcSchema.Components` (empty) |
| Post-V3 tail | Handle 14 (PlayerState, 128-bit GUID) | Multi-handle stream starting with handle 192 (`ClientOpenCraftingStationUI` RPC) | **Root cause of `ContentBlockHeaderObjFail`.** The Post-V3 handle loop decodes handle 192 from our bits → `ReadFieldHeaderAndPayload` fails → bunch error → cascade. |
| Block 16 | (not emitted) | `[0][0]` GlobalGMCommands dynamic sub-object, subGuid=48, classObjId=12928, 524-bit payload | Dropped as "not required," but may affect `ClientOpenCraftingStationUI` resolution. |

### Actionable Fixes

1. **`WriteSubobjDynamicWithFullGuid`** — DONE: full-GUID `[0][0]` path for block 9 implemented @line 173 of `PcV3BlockGenerator.cs` (called @line 123)
2. **Remove trailing block-SIP** from all `[0][0]` paths in `WriteSubobjDynamic` — DONE (verified: no trailing block SIP)
3. **Populate `PcSchema.Components`** with actual subobject definitions
4. **Map cmdIndex values** to component properties for full dynamic generation
5. **Or continue replaying block 14 verbatim** (works for spawn, but limits future expansion)

### Next Steps

1. Populate `PcSchema.Components` with actual subobject definitions
2. Map cmdIndex values to component properties for full dynamic generation
3. Or continue replaying block 14 verbatim (works for spawn, but limits future expansion)

### SIP vs SerializeIntPacked — Encoding Mismatch Analysis

**Problem:** `WritePackedUInt32` (MSB-first, continuation bit 0x80) was used in
`PcV3BlockGenerator.cs` to write `NumPayloadBits` fields, but the AoC client's
`SerializeIntPacked` uses **LSB-first** continuation (0x01) — the same encoding as
our `WriteSip` method.

**Byte comparison for value 8** (Block 8's payload size):
| Encoding | Bytes | Correct? |
|----------|-------|----------|
| Capture expects | `0x10` (00010000) | Yes |
| `WriteSip` (LSB) | `0x10` | Matches |
| `WritePackedUInt32` (MSB) | `0x80` | Wrong |

The MSB encoding reads as "more bytes follow" (continuation=1), causing the UE parser
to misread `NumPayloadBits`, which cascades into `Bunch.IsError()` and `ContentBlockFail`.

**Fix:** Replace `WritePackedUInt32` with `WriteSip` at all SIP-encoded field sites.

---

## §8 RPC Format

### ReceiveRPC Dispatch (sub_44E4620)

Called from `ApplyContentBlock` when the command block entry's LSB = 0 (function).
Processes the sub-reader created by `ReadFieldHeaderAndPayload` and dispatches
parameter data to the function implementation.

**Parameters:**
- a1: sender connection state
- a2: target actor
- a3: bunch reader state + output struct (contains sub-reader at `a3+8`)
- a4: function descriptor (`FField` / function pointer from command block entry)

**Behavior:**
```c
// Read one bit from the underlying bunch reader for tracking
*(a3 + 79) = ReadBit(a3 + 8);

v33 = 0;
if (*(a4 + 48) != 1) {
    // Multi-param function: read SIP(parameterIndex) from sub-reader
    ReadIntPacked(a3 + 8, &v33);               // vtable[408]
    if (v33 >= *(a4 + 48)) {
        // Error: parameter index >= parameter count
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

### ClientRestart RPC Confirmation

IDA decompilation confirms `ClientRestart` exists in AOC's PlayerController class
and is the correct RPC for pawn possession.

**Implementation Location:**
`sub_4412750` at RVA `0x4412750` is `ClientRestart_Implementation`. Confirmed by
the log format string at `loc_441279F`:
```
"ClientRestart_Implementation %s"
```
The `%s` is the NewPawn parameter's object name (resolved via `sub_150CFA0` from
the `UObject` pointer in a2).

**Implementation Behavior (assembly analysis):**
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

**Wire Handle:**
The possession bunch in the real captured tail uses wire handle 45 as the first
field command. This handle resolves through the PlayerController's command blocks
to a function entry (entry LSB = 0), which dispatches to `sub_44E4620` (ReceiveRPC)
and ultimately calls `ClientRestart_Implementation`. Handle 173 (CIC) and handle 13
(PlayerState link) also dispatch through the same RPC path.

**Sub-Reader Format for ClientRestart:**
`ClientRestart` has **1 parameter**: `FIntrepidNetworkGUID NewPawn` (128 bits).
Per `sub_44E4620`'s rule for single-param functions (`*(a4+48) == 1`):
```
[SI(45, 4096)] [SIP(128-bit sub-reader)] [128-bit GUID value]
```
- No SIP(parameterIndex) prefix — the parameter data starts at sub-reader offset 0
- No 1-bit advance between handle and SIP
- No SIP(0) terminator after the value — the field loop terminates when the
  sub-reader is fully consumed or the next handle >= MAX
- No 8-bit ExportFlags padding after the GUID

This differs from the emulator's current `BuildPossessionInner` which inserts:
`1-bit + SIP(1) + SIP(136) + 8-bit pad + SIP(0)` — all extra framing that
the client's `ReadFieldHeaderAndPayload` + `ReceiveRPC` do not expect.

### Standalone Possession Bunch

(SUPERSEDED 2026-09-29: the standalone-bunch possession model is RETIRED ? P6.2e deleted the
`PossessionBunch` class and the whole captured-tail family. The live-proven possession is PC.Pawn
PROPERTY REPLICATION: `PossessionEmitter.Build` emits the `PC.Pawn` property change
(wire handle 90, the pawn's 129-bit FIntrepidNetworkGUID = 1 export-control bit + bare 128-bit
GUID) on ch3 at `PcChSequence + 1`, wired into `PlayerPawnSplicer`'s assembly. The client's
OnNewPawn fires and it answers with the C->S `ServerAcknowledgePossession` RPC ? live-verified
2026-08-28 and again in the M6 run 5 (2026-09-29). The retired standalone bunch wrapped a
[1][1] actor-root block + [0][1][SIP(0)] end marker (HandleMax=4096, 13-bit handles) ? the
end-marker form itself is retired: the genuine stream never emits a [0][1] actor-root
terminator.)

### Key Nuances

#### HandleMax=4096 Confirmed

The captured possession data uses 13-bit handles (SerializeInt with MAX=4096). The C#
(Retired 2026-09-29 ? the standalone possession bunch is deleted; the current possession emitter is PossessionEmitter) ? the retired bunch used HandleMax=4096, matching
the captured fixture. The earlier 8-bit (MAX=256) approach was incorrect.

#### The AOC-Intrepid Field-Loop Format

Each field command inside a possession sub-object uses:
```
SI(handle, 4096)   — 13-bit handle
1-bit advance       — consumed by dispatcher
SIP(field_idx)     — 1-based field index (always 1 for single-param RPCs)
SIP(sub_size)      — sub-reader bit count
raw value bits     — the actual parameter data (128-bit GUID + pad, or bare 128-bit GUID)
SIP(0)             — field-loop terminator
```

(The retired standalone-bunch format is deleted 2026-09-29; the live possession is the PC.Pawn property change ? PossessionEmitter.)

---

## §9 Appendices

### A. EmitProperty Wire-Format Table

> **PENDING.** This section is reserved for the EmitProperty wire-format table.
> The `[0][1]` actor-root payload starts with a 1-bit flag selecting the encoding:

| Flag | Format | Used by |
|------|--------|---------|
| 0 | Compact `SerializeInt(37)` handles, type-determined values | Block 8 (8 bits) |
| 1 | Full SIP command tree `[ReadSip(cmdPlus1)][ReadSip(valBits)][value]` | Block 14 (96 bits) |

Block 14's cmdIndex=118 references the class command table at index 118, which
corresponds to a subobject/component (not a root property — PC has only 35).
The command table size is not yet bounded from above.
**Note:** `captured_subobject_506.bin` was initially thought to be a subobject fixture but
was resolved (2026-08-02, B1 investigation) as the PackageMap export section (3 export chains).
"NetGUID 506" was an ObjectId inside an export entry, not a subobject reference.
This fixture does not provide a valid lower bound on command table size.

### B. SerializeInt Early-Exit Encoding

> **See also:** §5 "SerializeInt(handle, MAX) Encoding" and "MAX Context — NOT a Constant 37, Depends on Chunk State"
> for the authoritative SerializeInt wire-format details. The following content is preserved
> as a quick reference but §5 should be consulted for complete context.
>
> ```c
> // sub_14F55E0 — FBitWriter::SerializeInt(reader, &value, max)
> bits_needed = ceil(log2(max));  // max 37 → 6, max 193 → 8
>
> // Write bits LSB-first, one at a time
> for (mask = 1; mask + writtenValue < max; mask <<= 1) {
>     if (mask & value) {
>         buffer[pos >> 3] |= bitMask[pos & 7];  // OR bit into byte
>         writtenValue += mask;
>     }
>     pos++;
> }
> ```
>
> **Key property:** The loop exits early when `mask + writtenValue >= max`. For **small values**,
> fewer bits are written than `ceil(log2(max))`:
> - Value 14 with max=37: writes only 5 bits (not 6) — bits for 2+4+8=14, mask=16, written=14, 16+14=30 < 37, continue; mask=32, 32+14=46 >= 37 → stop
> - Value 36 with max=37: writes 6 bits (all used)

### C. SIP Encoding Rules

All SIP-encoded fields in V3 content blocks use **LSB-first** continuation (bit 0 = more bytes
follow, bit 7 = end). The C# method `Ue5BitWriter.WriteSip` implements this correctly.

**Do NOT use `WritePackedUInt32`** (MSB-first, continuation bit 0x80) for SIP fields — this
was the root cause of the `ContentBlockFail` bug. `WritePackedUInt32` is only appropriate for
UE5's `SerializeIntPacked` fields that explicitly use MSB-first encoding.

### D. Possession Wire Format

#### V3 Content Block Header Format

Every V3 content block starts with a 2-bit header:
```
[bHasRepLayout (1 bit)] [bIsChannelActor (1 bit)]
```

Where:
- `bHasRepLayout` = `bhr` in the code
- `bIsChannelActor` = `bca` (called `bica` in some tools)

#### Block Header Variants

| bhr | bca | Meaning | Size syntax |
|-----|-----|---------|-------------|
| 1 | 1 | **Actor-root block** — explicit-size payload interpreted as RepLayout or nested content blocks | `WriteSip(numPayloadBits)` (LSB-first SIP, continuation bit 0x01) |
| 1 | 0 | **Stably-named sub-object** — known class, referenced by GUID | `WriteSip(subGuid)` + `WriteSip(numPayloadBits)` + payload (if stable=1) |
| 0 | 1 | **Actor-root / end marker** — SIP(0) terminates block stream | `WriteSip(numPayloadBits)`; `WriteSip(0)`=terminator |
| 0 | 0 | **Dynamic sub-object** — carries class info (if dyn=1) or anonymous (if dyn=0) | `WriteSip(subGuid)` + stable + dyn [+ `WriteSip(classObjId)`] + [hasPayload + `WriteSip(size)` + payload] |

#### Key Distinction for Possession

| Format | Headers seen | Produced by |
|--------|--------------|-------------|
| **Actor-root** (`bhr=1,bca=1`) | `[1][1][SIP(size)]` — explicit inner size | C++ `PropertyUpdateBunchBuilder`, C# `PcV3BlockGenerator` root block + `PawnV3BlockGenerator` A1, captured block 10 |
| **Null sub-object** (`bhr=0,bca=0`) | `[0][0][SIP(0)]` — implicit size, consumes remaining bits | Captured tail (standalone possession); also inner_block[4] inside block 10 |
| **Stably-named** (`bhr=1,bca=0`) | `[1][0][SIP(guid)][stable]` — sub-object reference | Captured block 9, some inner blocks |

#### HandleMax=4096 Confirmed

The captured possession data uses 13-bit handles (SerializeInt with MAX=4096). The C#
(Retired 2026-09-29 ? the standalone possession bunch is deleted; the current possession emitter is PossessionEmitter) ? the retired bunch used HandleMax=4096, matching
the captured fixture. The earlier 8-bit (MAX=256) approach was incorrect.

#### AOC-Intrepid Field-Loop Format

Each field command inside a possession sub-object uses:
```
SI(handle, 4096)   — 13-bit handle
1-bit advance       — consumed by dispatcher
SIP(field_idx)     — 1-based field index (always 1 for single-param RPCs)
SIP(sub_size)      — sub-reader bit count
raw value bits     — the actual parameter data (128-bit GUID + pad, or bare 128-bit GUID)
SIP(0)             — field-loop terminator
```

(The retired standalone-bunch format is deleted 2026-09-29; the live possession is the PC.Pawn property change ? PossessionEmitter.)

#### Block 10 Inner Structure (SUPERSEDED)

> **SUPERSEDED.** This inner structure was derived from the superseded `[1][1]` block type
> interpretation. The VERIFIED CORRECTION establishes block 10 as `[0][1]` actor-root with
> SIP(88) + 88-bit payload. The "6 nested sub-objects" breakdown is **not supported by the
> clean capture region**.

Block 10 is verified as `[0][1]` actor-root + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload
@4284..4372, total 106 bits. See §1 Verified Block Map for the authoritative data.

The old interpretation (block 10 = `[1][1]` with nested sub-objects 0–5 containing possession
commands at inner[4]) was based on misaligned walker data and has been superseded by the
bit-walk of `captured_pc_spawn_reassembled.bin`.

#### Possession Commands Inside Inner[4]

> **SUPERSEDED 2026-08-25 (raw-byte + bit-scan proofs; see memory pc-field-table-derived).**
> Three independent results retire this entire possession-command model and its handles
> (45 / 173 / 13 — all derived from the disowned phantom reassembly):
>
> 1. **Genuine root block is FIFTEEN bits.** A direct raw walk of the genuine ch3 open
>    (captured_pc_spawn_reassembled_ch3.bin, 1314 bits) parses: SNA 3×128 GUIDs → 84-bit
>    transform → 40 zero bits → ROOT `[1][1]` SIP(15) + payload `000100000010000` → three
>    ~275-bit sub-object blocks → EOF. There is no room for any RPC/property stream, and
>    no "519-bit root payload" exists.
> 2. **No pawn/PC/PS object-ref anywhere on the wire.** An encoding-agnostic bit-scan of all
>    29010 replay packets (ReplayPcPawnBitScan) found zero pawn/PC/PS GUIDs on ch3 in any form,
>    while bare cross-actor refs demonstrably occur elsewhere — so PC.Pawn possession is never
>    pushed S→C.
> 3. **Possession is a client-requested handshake.** SDK: AAoCPlayerController has
>    RequestInitializeCharacter (C→S) and ClientInitializeCharacter (S→C), both PARAMETERLESS.
>    .rdata function-link ordinals: CIC=181, RIC=941 (own array, 1935 fns); engine
>    ServerUpdateLevelVisibility=132 calibrates the wire-offset rule from live captures
>    (Debugging/scan_function_links.py + Debugging/analyze_rpc_hunt.py).

| Command | Handle | Field Index | Value | Maps to |
|---------|--------|-------------|-------|---------|
| ClientRestart | 45 | 1 | 128-bit Pawn GUID + 8-bit ExportFlags=0 | RPC to possess the pawn |
| CIC | 173 | 1 | zero-length (no params) | ClientInitializeCharacter |
| PlayerState-link | 13 | 1 | 128-bit PlayerState GUID | Links PC.PlayerState property |

### E. PC ActorOpen Structure (Captured Replay, pkt#22)

The captured PC actor-open payload (608 bytes) is split into:

- **Export section** (444 bytes) — 3 entries: PC archetype (Default__AoCPlayerControllerBP_C),
  PersistentLevel, and GlobalGMCommands class.
- **SerializeNewActor** (63 bytes) — 3×128-bit GUIDs (actor/archetype/level) + version-gated
  quantized transform (IDA-grounded: stock UE5.6, slot 69 = 0-bit version lookup; see the
  "SPAWN-INFO TAIL RESOLVED" callout in §1 and `T2.5_content_block_region.md` §4).
- **V3 content block stream** (16 blocks, ~115 bytes) — initial property values, sub-object
  creation, component initialization, and the embedded possession commands (ClientRestart RPC,
  CIC, PlayerState link) nested inside block 10 inner[4].

Block 16 (GlobalGMCommands) was dropped — it is a GM/debug subobject not required for pawn
possession and was truncated in the capture.

### F. Key Files Reference

#### Markdown docs
| File | What it covers |
|------|----------------|
| `docs/archive/INFO - GAME-PACKET-STRUCTURE.md` | Authoritative packet/frame structure (outer header, bunches, trailer) |
| `docs/archive/INFO - Possession Wire Format.md` | V3 header format, HandleMax=4096, AOC-intrepid field-loop encoding reference |
| `docs/evidence/T2.5_content_block_region.md` | Full walk of the V3 content-block region + spawn-info tail (T2.5) |

#### C# source files (Aoc.GameServer)
| File | Key contents |
|------|--------------|
| `Protocol/Emit/PcV3BlockGenerator.cs` | 16-block V3 content-block generator with correct headers (blocks 0–15) |
| `Protocol/Emit/ActorBuilder.cs` | V3 block writers, SIP/SI encoding, content-block helpers |
| `Protocol/Emit/SpawnEmitters.cs` | Per-class spawn builders (PC/Pawn/PlayerState export builders) |
| `Protocol/Emit/PlayerPawnSplicer.cs` | Session G sequence assembly (generated default) |
| (deleted 2026-09-29) PossessionBunch | Standalone possession bunch (AOC-intrepid field encoding) — the retired captured-tail model, removed in P6.2e; the live possession = PossessionEmitter |
| `Replication/PropertyEmitter.cs` | Delta bunch builder for Phase B (SIP handles + payloads) |
| (deleted 2026-09-29) V3BlockSplicer | Captured V3 extraction/GUID substitution — removed in P6.2e with the captured-tail splice family |
| `Protocol/Emit/NameUpdateBunch.cs` | Name update bunch builder |
| `Net/NativeConnectSequencer.cs` | Spawn dispatch on handshake, arrival probes |
| `Wire/IntrepidNetGuid.cs` | 128-bit FIntrepidNetworkGUID reader/writer |
| `Wire/NmtBuilder.cs` | NMT control bunch builders (NetGuidAssign, etc.) |
| `Wire/PackageMapExporter.cs` | Export section writer for PackageMap |

#### Binary fixtures (captured)
| File (short name) | Full path | Size | Description |
|-------------------|-----------|------|-------------|
| `captured_pc_spawn_reassembled.bin` | `src/protocol/tools/` | 608B | **Full PC ActorOpen** — export + SNA + 16 V3 blocks. THE authoritative reference |
| `captured_pc_tail_bytes.bin` | `src/protocol/tools/` | 106B | Last 2 V3 blocks extracted from the PC spawn (standalone possession tail) |

Test copies at `src/Aoc.GameServer.Tests/Resources/`. Server copies at `src/Aoc.Server/Resources/`.

#### Python decoder tools (AOC-ROTP)
| File | Purpose |
|------|---------|
| `src/protocol/tools/decode_pc_spawn_v3.py` | V3 block decoder — parse export, SNA, V3 block stream |
| `src/protocol/tools/phase1_parser.py` | Core parser library — bit-level reader, V3 block variants, SIP/SI readers |
| `src/protocol/tools/map_pc_v3_blocks.py` | Oracle decoder (PROVEN MIS-PARSE — self-consumption mismatches) |
| `src/protocol/tools/decode_tail_v3.py` | Captured tail decode |
| `src/protocol/tools/extract_pc_tail.py` | Extracts tail bytes from captured PC ActorOpen |
| `src/protocol/tools/substitute_pc_tail_guids.py` | Python GUID substitution for tail |
| `src/protocol/tools/walk_pkt22.py` | Packet 22 content walker (the PC spawn packet) |

#### Client logs
| File | What it shows |
|------|---------------|
| `ClientLogs/AOC.log` | Full client log — `SerializeNewActor` success, `ContentBlockFail`, channel teardown |
| `ClientLogs/aoc_spawn_dump.txt` | Raw bytes of all spawn bunches sent by our server |
| `ClientLogs/pcspawn_structdiff.txt` | Byte-level diff of built payload vs captured fixture (diverges at payload byte 516) |
| `ClientLogs/tail_v3_decode.txt` | Oracle V3 decode showing self-consumption mismatches |

#### C++ reference
| File | Purpose |
|------|---------|
| `AOC-ROTP/src/net/pc_emitter.cpp` | C++ possession emit (AOC-intrepid encoding reference) |
| `AOC-ROTP/src/protocol/emit/property_update_bunch_builder.cpp` | C++ V3 block builder |
| `UE 5.6 DataChannel.cpp` | **TARGET:** `ReadContentBlockHeader`, `ReadContentBlockPayload` |
| `UE 5.6 RepLayout.cpp` | **TARGET:** `ReceiveProperties`, `FNetFieldExportGroup` handle+payload |

#### Tests
| File | What it tests |
|------|---------------|
| `src/Aoc.GameServer.Tests/ActorBuilderTests.cs` | PC spawn, possession wiring, PlayerPawnSplicer assembly |
| `src/Aoc.GameServer.Tests/SpawnWireTailDecodeTests.cs` | Captured tail decode, V3 block parsing, GUID substitution |
| `src/Aoc.GameServer.Tests/ActorStateTests.cs` | Dirty flag tracking, enum/FGuid, serialization for delta updates |
| `src/Aoc.GameServer.Tests/WorldSimTests.cs` | World simulation events |

---

*End of consolidated reference. All content merged from 6 source files on 2026-07-31.*

## 2026-08-10 SIP Encoding & CloseReason Confirmation

> **VERIFIED (2026-08-10, Phase 6a MVP proof-of-loop)**
>
> * NumPayloadBits SIP is continuation-bit-first, LSB-first reader. Ue5BitReader.ReadSip implements: `byteValue = ReadBits(8); value |= ((ulong)(byteValue >> 1) & 0x7F) << shift; if ((byteValue & 1)==0) break;`
> * Continuation bit is LSB of the byte.
> * Fixture uses two-byte form for non-zero values: first byte = (value<<1)|1, second byte =0.
> * Example: value 88 → bytes 0xB1 0x00. WriteSipByte in PcV3BlockGenerator.cs changed to emit `((value &0x7F)<<1)|1` followed by 0x00 for non-zero values.
> * PcSpawnGroundTruthTest.CaptureAndGenerated_ActorRoot_SharedStructure now passes with Assert.Equal(0xB1, ...); Assert.Equal(0x00, ...); // SIP(88)
> * CloseReason is 8-bit, not 1-bit. ContentBlockReader and IDA show CloseReason = ReadUInt8. Walker deleted path uses b += 8 for close. Prior claim of 1-bit CloseReason via vtable[384] ReadBit is retracted.
> * ContentBlockStart = 4126 confirmed by SpawnHeaderTests and walker of captured_pc_spawn_reassembled.bin. The 14-bit offset between walker assumed GUID start 4128 and capture log GUID at 4142 is the byte-granular SIP encoding for SubObjNetGUID. Bits 4142..4269 decode to ObjectId=10341528 ServerId=60 Randomizer=1860730596, matching AOC.LogNetPackageMap.log after SerializeNewActor END.
> * V3 region 4126..~4835 contains 6 blocks: destroy 140b @4126, actor-root 106b @4266, StablyNamed 157b @4372, Dynamic 157b @4529, destroy 20b @4686, actor-root 129b @4706.
> * Two property grammars confirmed: actor-root [0][1] blocks use SIP command tree ReceiveProperties_r; non-actor-root blocks use handle-based ReadPropertyChangeHeader with SerializeInt(handle,max) + SIP(payloadBits) + payload.


