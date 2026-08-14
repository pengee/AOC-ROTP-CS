### Directory Inventory: All Relevant Files

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The "Block 10/14 Payload Structure" and "Summary: Current Understanding" sections below
> contain **misaligned-walker decodes**. Verified block topology:
>
> | Block | Start | Shape | Bits |
> |-------|-------|-------|------|
> | 0–3 | 4011/4024/4037/4050 | `[0][0]` SIP(0) stubs (b3 = SIP(63)) | 13 each |
> | 4 | 4063 | `[0][0]` SIP(1) stably=1 — no block SIP | 11 |
> | 5–8 | 4074/4087/4100/4113 | `[0][0]` SIP(0) stubs (b8 = SIP(33)) | 13 each |
> | 9 | 4126 | `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` — no hasPayload, no block SIP | 140 |
> | 10 | 4266 | `[0][1]` + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload @4284..4372 | 106 |
> | 11+ | 4372 | capture-specific garbage/truncation — NOT authoritative | — |
>
> Specifically WRONG below: block 8 = `[0][1]` 8-bit actor-root (actually `[0][0]` SIP(33)
> stub); block 9 = `[1][0]` subGuid=4873 (actually `[0][0]` full-GUID bNew=1); block 10 =
> `[1][1]` MODERN handles 9+15 (actually `[0][1]` actor-root SIP(88)); block 14 96-bit
> `DD 93 60...` payload (exists in **zero** fixtures); GlobalGMCommands block 16 (not in the
> clean region — HYPOTHESIS). Clean V3 parse ends at bit **4372**.

#### ClientLogs (D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\)

| File | Path | Relevance |
|---|---|---|
| `tail_v3_decode.txt` | `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\tail_v3_decode.txt` | **Block-by-block V3 decode of the capture** -- 17 blocks, block 8/10/11/14 payloads decoded |
| `pc_capture_decode.txt` | `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\pc_capture_decode.txt` | Captured PC spawn reassembled decode (608B) |
| `pcspawn_structdiff.txt` | `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\pcspawn_structdiff.txt` | **Byte-level diff between generator output and fixture** -- first diff at byte 334 (offset 0x14E) |
| `verify_built_pc_spawn_v3.txt` | `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\verify_built_pc_spawn_v3.txt` | Generator output decoded -- 17 blocks, block 16 present |
| `realcapture_decode.txt` | `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\realcapture_decode.txt` | Ground-truth decode of the 608B capture |
| `replayout_handles_dump.txt` | `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\replayout_handles_dump.txt` | Alternative block walk with handle-4 found in block 10 |
| `aoc_spawn_dump.txt` | `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\aoc_spawn_dump.txt` | AOC live spawn dump -- 5 bunches sent at runtime |

#### IDA Analysis (D:\DEV\AOC\AOC-ROTP-CS\IDA\)

| File | Path | Relevance |
|---|---|---|
| `decode_block10_14.py` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\decode_block10_14.py` | **Correct bit-level decoder for block 10 (110-bit) and block 14 (96-bit)** -- tests MODERN/LEGACY/SIP formats |
| `pc_repindex_map.json` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\pc_repindex_map.json` | AAoCPlayerController repindex map (9 properties, rep_index 0-8) |
| `pc_v3_block_content.json` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\pc_v3_block_content.json` | V3 block topology from IDA: block 10 has 6 inner sub-blocks |
| `aoccharacter_repindex_map.json` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\aoccharacter_repindex_map.json` | AoCCharacter 205-property repindex |
| `aocplayerstate_repindex_map.json` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\aocplayerstate_repindex_map.json` | AoCPlayerState 210-property repindex |
| `ida_extract_aocpc_properties.py` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\ida_extract_aocpc_properties.py` | IDA script to extract AAoCPlayerController UPROPERTY table |
| `extract_props.py` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\extract_props.py` | Simple extractor for playerstate repindex |
| `ida_find_playerstate_handle.py` | `D:\DEV\AOC\AOC-ROTP-CS\IDA\ida_find_playerstate_handle.py` | IDA script to find PlayerState's wire handle via PropertyLink walk |

#### C# Implementation (D:\DEV\AOC\AOC-ROTP-CS\)

| File | Path | Relevance |
|---|---|---|
| `PcV3BlockGenerator.cs` | `D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer\Protocol\Emit\PcV3BlockGenerator.cs` | **The C# generator** -- builds V3 blocks 0-15 with correct SIP encoding |
| `PcSchema.cs` | `D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer\Protocol\Schema\PcSchema.cs` | **36-handle PC schema** (handles 1-35, matching ASM PropertyLinks) |
| `ActorBuilder.cs` | `D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer\Protocol\Emit\ActorBuilder.cs` | **EmitProperty for each type** (Bool, UInt8, UInt32, Float, FVector, NetGUID, ByteArray, CustomDelta...) |
| `V3PayloadDecoder.cs` | `D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer\Protocol\Emit\V3PayloadDecoder.cs` | Decoder for [1][1] RepLayout and [0][1] actor-root streams |
| `PcV3BlockGeneratorTests.cs` | `D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\PcV3BlockGeneratorTests.cs` | Tests: 16 V3 blocks correct structure + block 10 property decoding |
| `SpawnEmitters.cs` | `D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer\Protocol\Emit\SpawnEmitters.cs` | Builds export entries and RNG for GUIDs |

#### Python Oracle Scripts (D:\DEV\AOC\AOC-ROTP\src\protocol\tools\)

| File | Path | Relevance |
|---|---|---|
| `decode_pc_spawn_v3.py` | `D:\DEV\AOC\AOC-ROTP\src\protocol\tools\decode_pc_spawn_v3.py` | Track-2 ground-truth decoder -- hunts for 128-bit NetGUIDs, tries MODERN/LEGACY/SIP |
| `decode_tail_v3.py` | `D:\DEV\AOC\AOC-ROTP\src\protocol\tools\decode_tail_v3.py` | V3 block decoder for the captured tail bytes |
| `decode_pc_property_fixtures.py` | `D:\DEV\AOC\AOC-ROTP\src\protocol\tools\decode_pc_property_fixtures.py` | Scored handle sequence analysis across PC property update fixtures |
| `decode_pc_spawn.py` | `D:\DEV\AOC\AOC-ROTP\src\protocol\tools\decode_pc_spawn.py` | Original PC spawn decoder |
| `pc_spawn_property_stream.json` | `D:\DEV\AOC\AOC-ROTP\src\protocol\tools\pc_spawn_property_stream.json` | Failing heuristic decode output |
| `pc_replication_schema.json` | `D:\DEV\AOC\AOC-ROTP\src\protocol\tools\pc_replication_schema.json` | Class chain + predicted cmd_index order from IDA |
| `aocpc_net_properties.json` | `D:\DEV\AOC\AOC-ROTP\src\protocol\tools\aocpc_net_properties.json` | AAoCPlayerController's 18 specific Net properties (handles 18-35) |

#### Documentation (D:\DEV\AOC\AOC-ROTP\docs\)

| File | Path | Relevance |
|---|---|---|
| `pc-spawn-handle-catalog.md` | `D:\DEV\AOC\AOC-ROTP\docs\pc-spawn-handle-catalog.md` | **Authoritative handle catalog** -- 36-handle schema, V3 block topology, property encoding |
| `ue5-actor-replication-wire-format.md` | `D:\DEV\AOC\AOC-ROTP\docs\ue5-actor-replication-wire-format.md` | Complete UE5.6 wire format spec (938 lines) -- content blocks, RepLayout, field headers |
| `RE-V3-SUBOBJECT-TARGETING.md` | `D:\DEV\AOC\AOC-ROTP\docs\RE-V3-SUBOBJECT-TARGETING.md` | V3 subobject targeting format RE |
| `RE-FINDINGS-COMPLETE-PROPERTY-DISPATCH.md` | `D:\DEV\AOC\AOC-ROTP\docs\RE-FINDINGS-COMPLETE-PROPERTY-DISPATCH.md` | Complete property dispatch findings |

---

### Block 10/14 Payload Structure

#### Block 10 -- 110-bit [1][1] RepLayout Property Stream

Start bit: 4162 (byte 520, bit offset 2)

**Format: MODERN -- `SerializeInt(handle, MAX=37)` + type-known value (no NumBits prefix)**

The three candidate formats tested by `decode_block10_14.py`:

| Format | Handle encoding | Value encoding | Results |
|---|---|---|---|
| **MODERN** | `SerializeInt(handle, MAX=N)` | Type-known value bits directly | **Perfect fit on 2 properties with MAX=37**: handle=9 (AttachmentReplication, ByteArray=empty) then handle=15 (Pawn, NetGUID). Consumes 110 bits exactly at MAX=37. MAX=36 does NOT fit. |
| LEGACY | `SerializeInt(handle, MAX=N)` | SIP(NumBits) + value bits | No perfect fit at any MAX |
| SIP | SIP(handle) | SIP(NumBits) + value bits | 9 properties found, does not fit 110 bits |

**The captured capture shows:**

```
Block 10 payload (110 bits at bit 4162):
  hex (14B): 09 00 00 00 00 C0 03 00 00 40 EE 87 EE C6

MODERN MAX=37 produces 2 properties:
  [0] h=9  AttachmentReplication ByteArray  bits=?   v=B[0] []   (empty byte array)
  [1] h=15 Pawn                   NetGUID   bits=128 v=NetGUID(..., ServerId=60, ...)
  *** PERFECT FIT at MAX=37! ***
```

**Key details:**
- Handle 9 = `AttachmentReplication` (ByteArray) -- written as an empty byte array
- Handle 15 = `Pawn` (NetGUID) -- 128-bit FIntrepidNetworkGUID (4 x uint32)
- The C# `PcV3BlockGenerator.WriteRepLayoutBlock` emits BOTH handle 9 (empty ByteArray) AND handle 15 (Pawn NetGUID) using `WriteSerializeInt(handle, 37)` followed by `ActorBuilder.EmitProperty`

**`EmitProperty` code path for Block 10 properties:**

- **ByteArray** (handle 9): `writer.WriteSip((ulong)value.Bytes.Length)` then `writer.WriteUInt8(b)` for each byte. For empty array: `WriteSip(0)` = 0 bits consumed.
- **NetGUID** (handle 15): 128 bits total -- `WriteUInt32(objLo)` + `WriteUInt32(objHi)` + `WriteUInt32(NetGuidServerId)` + `WriteUInt32(NetGuidRandomizer)`.

#### Block 14 -- 96-bit [0][1] Actor-Root Content Block

Start bit: 4309 (byte 538, bit offset 5)

**Format: 32-bit raw handle + type-known value (no handle=0 terminator)**

```
Block 14 payload (96 bits at bit 4309):
  prop[0] handle=2192572416 remaining=32b raw=[68 91 20 00...]
```

The C# `PcV3BlockGenerator.WriteActorRootBlock` emits 12 pre-crafted payload bytes:
```
DD 93 60 00 00 00 B0 82 68 91 20 00
```

The captured payload bytes from `tail_v3_decode.txt` line 144 show:
```
prop[0] handle=2192572416 remaining=32b raw=[68 91 20 00...]
```

This handle value `2192572416` = `0x82B00000` -- this is NOT a small handle (it's > 35), so it's not a known schema handle. It appears to be a raw 32-bit cmd_index/NetFieldExportHandle rather than the handle-based encoding used in block 10. This block format uses [0][1] which means "no RepLayout" -- the payload is interpreted as raw actor-root property data (not RepLayout handle stream).

#### Block 8 -- 8-bit [0][1] Actor-Root

Start bit: 4115. Format: `SIP(8)` followed by 8 payload bits = `0x08`.

The 8 payload bits encode a single byte `0x08`. This block has "channel_actor_open_header_only" semantics -- it signals 8 bits of the actor-root content that the client expects. The C# generator emits `WriteActorRootBlock(w, payloadBits: 8)` with all-zero bits.

---

### Post-V3 RepLayout (After the V3 End Marker)

After V3 block 15 and the terminator `[0][1] SIP(0)`, there's a **raw RepLayout property stream** (no block wrapper). The C# `WritePostV3RepLayout` emits:
- Handle 14 (PlayerState, NetGUID) using `WriteSerializeInt(handle, 37)` + 128-bit NetGUID value

This matches the capture expectation: PlayerState NetGUID goes after the V3 block terminator.

---

### Differences Between Capture and Generator

From `pcspawn_structdiff.txt`:
- **Total size**: Built = 508B, Fixture = 608B (generator is 100 bytes shorter)
- **First diff**: Byte 334 (offset `0x14E`):
  - Built: `... 00 00 65 00 00 00 ...`
  - Fixture: `... E2 40 2D BA D5 17 ...`

The generator payload is correct up to byte 334, then diverges. The divergence happens in the **Block 14/Post-V3 payload region** where:
1. Block 14's 96-bit payload bytes differ
2. The Post-V3 property stream (PlayerState NetGUID) differs
3. The generator still emits Block 16 (GlobalGMCommands) -- 524-bit subobject

The `verify_built_pc_spawn_v3.txt` confirms: "Block 16 (GlobalGMCommands) IS PRESENT" in the generator but the capture truncates it.

**Latest fix (2026-07-22)**: SIP encoding was wrong (`WritePackedUInt32` MSB-first instead of `WriteSip` LSB-first). All 10 call sites were fixed. This resolved `ContentBlockFail` but the byte-level payload diff at offset 334+ remains.

---

### Handle Format Used in the Capture

**`SerializeInt(handle, MAX=37)`** -- 6 bits per handle (ceil(log2(37)) = 6).

- Handle 0 = terminator (end of stream)
- Valid handles: 1-36 (36-handle PC schema)
- MAX=37 fits exactly -- handle 37 would need 6 bits but MAX=37 means "values 0-36" = ceil(log2(37)) = 6

**For block 14 (actor-root raw):** 32-bit raw handles (not `SerializeInt`). These are raw `uint32` cmd_index values.

---

### Python Oracle/Test Decoded Property Values

From `decode_block10_14.py` output:
```
BLOCK 10 - 110-bit RepLayout Property Stream
  MODERN MAX=37:
    [0] h=9  AttachmentReplication   ByteArray   bits=?  v=B[0] []   (empty)
    [1] h=15 Pawn                    NetGUID     bits=?  v=(..., ServerId=60, ...)
    *** PERFECT FIT ***
```

From `replayout_handles_dump.txt` (alternative walk):
```
Block 10:
  prop[0] handle=4 valStart=4178 remaining=94b hex=[00] (probedSize=1b)
  terminator: handle=0 SIP at bit 4179 (8b)
  ** mismatch: consumed 25b of 110b **
```

This older decoder found handle=4 at the wrong bit alignment, proving that bit-level alignment is critical (block 10 starts at bit 4162, bit offset 2 within the byte).

---

### ActorBuilder.EmitProperty Code Path for Each Key Type

From `ActorBuilder.cs` lines 587-711:

| Type | Wire format | Bit cost |
|---|---|---|
| **Bool** | `writer.WriteBit(value.Bool ? 1 : 0)` | 1 bit |
| **UInt8** | `writer.WriteUInt8((byte)value.ULong)` | 8 bits |
| **UInt16** | `writer.WriteUInt16((ushort)value.ULong)` | 16 bits |
| **UInt32** | `writer.WriteUInt32((uint)value.ULong)` | 32 bits |
| **Float** | `BitConverter.SingleToUInt32Bits`, then `WriteUInt32` | 32 bits |
| **FVector** | 3 x `SingleToUInt32Bits` + `WriteUInt32` | 96 bits |
| **FRotator** | 1 bit (hasRot) + 3x (1 bit non-zero + 16 bits each) | 4-52 bits |
| **NetGUID** | 4 x `WriteUInt32`: objLo, objHi, serverId, randomizer | **128 bits** |
| **ByteArray** | `WriteSip(length)` then `WriteUInt8(b)` for each byte | SIP + 8*len |
| **CustomDelta** | `WriteUInt32(length)` then `WriteUInt8(b)` for each byte | 32 + 8*len |
| **FString** | `NmtBuilder.WriteFStringAnsi(writer, value)` | 32 + 8*(len+1) |
| **FName** | `writer.WriteSip(value.ULong)` | SIP |
| **FGuid** | 16 x `WriteUInt8(b)` | 128 bits |
| **Enum** | `writer.WriteUInt8(value.EnumValue)` | 8 bits |

---

### Summary: Current Understanding

**V3 Block Topology (16 blocks + terminator):**

```
Block  0-7:  [0][0] dynamic sub-object stubs (subIdx=0,63,1,0,0,0,0,0)
Block   8:   [0][1] actor-root, SIP(8) payload = 0x08
Block   9:   [1][0] stably-named subobj, subGuid=4873, bStablyNamed=0
Block  10:   [1][1] RepLayout, MODERN format, handles 9+15 (AttachmentReplication + Pawn)
Block  11:   [1][1] actor-root, SIP(1) single bit = 0
Block 12-13: [0][0] stubs (subIdx=8,9)
Block  14:   [0][1] actor-root, SIP(96) with 12 payload bytes
Block  15:   [0][0] stub (subIdx=10)
Terminator:  [0][1] SIP(0)
Post-V3:     WriteSerializeInt(handle=14, 37) + 128-bit NetGUID (PlayerState)
```

**Property encoding inside [1][1] blocks: MODERN format**
```
repeat:
    SerializeInt(handle, 37)   -- 6-bit handle (1-36 valid, 0=terminator)
    type-specific value bits   -- no NumBits prefix
```

**Key insight**: The critical byte-level divergence is at payload byte 334 (V3 block payload values, not format). The SIP encoding fix resolved `ContentBlockFail` but bit-exact property values for blocks 8/10/11/14/Post-V3 need ground-truth from UE5.6 `RepLayout.cpp` / `DataChannel.cpp`.