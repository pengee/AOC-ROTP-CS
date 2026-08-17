# V3 Content Block Grammar (from UE5 binary analysis)

## Functions

| Address | Name | Role |
|---------|------|------|
| `0x3F2A2A0` | `UActorChannel::ProcessBunch` | Main bunch processor |
| `0x3F2DA40` | `ReadContentBlockPayload` | Reads one content block from bunch |
| `0x3F2C340` | `ReadContentBlockHeader` | Reads 2-bit header + dispatches |
| `0x14F5CB0` | `SubReader::SetBits` | Sets up temp reader with N bits from bunch |
| `vtable[104]` (0x340) | `FObjectReplicator::ReadSubObject` | Reads sub-object GUID/metadata from bunch |
| `vtable[107]` (0x358) | `FObjectReplicator::ReadFirstBlock` | Handles first (RepLayout) block |
| `sub_16B88E0` | `UObject::StaticClass` | Returns Outer for sub-object creation |
| `vtable[408]` (0x198) | `FBitReader::SerializeIntPacked` | Reads SIP-encoded integer |
| `vtable[384]` (0x180) | `FBitReader::SerializeBits` | Reads N bits/value from bunch |

## ProcessBunch flow

```
1. vtable[107](replicatorClass, bunch, channel, &output)  // First [11] block
   → if success: process first block
2. Loop:
   sub_161FEC0(tempReader, bunch->Data, 0, 0)     // Create temp reader
   ReadContentBlockPayload(channel, bunch, tempReader) // Read one block
   if bunch error: break
   if bHasRepLayout==0:
     process replicator via sub_3F2F820(tempReader, ...)
   sub_1620F20(tempReader)                        // Destroy temp reader
   if bunch at end: break
   continue loop
```

## ReadContentBlockHeader flow

```
1. ReadBit() → bHasRepLayout  (stored in *a4, returned to caller)
2. ReadBit() → bIsChannelActor

3. If bIsChannelActor == 1:
   Return channel->ActorReplicator (a1+0x88)
   // [x1] blocks: actor-root, caller handles payload

4. If bIsChannelActor == 0:
   // Sub-object block
   vtable[104](replicatorClass, bunch, UObject::StaticClass(), &obj, &objId)
   // Reads: IntrepidNetGuid (128-bit) OR compressed NetGUID from bunch
   // obj = created/resolved sub-object
   // objId = ObjectId (uint64)
   
   ReadBit() → bStablyNamed  (v45)
   
   If bStablyNamed == 1:   // [10]
     Return obj (sub-object replicator)
   
   // [00] Dynamic sub-object
   If remainingBunchBits < 30:
     vtable[104](replicatorClass, bunch, outer, &obj2, &objId2)  // Sub-reader path
   Else:
     ReadBit() → bNewSub  (v53)
     If bNewSub == 1:
       vtable[384](bunch, &byteVal, 1) OR read byte directly → classIdx
       // classIdx = sub-object class index (8 bits, NOT SIP)
   
   // Process sub-object...
   Return obj (or 0 for new objects that need special handling)
```

## ReadContentBlockPayload flow

```
1. ReadContentBlockHeader(channel, bunch, &bHasRepLayout)
   → returns replicator v7
   
2. If bunch error: return 0

3. If bHasRepLayout == 1:   // [1x]
   sub_14F5CB0(temp, bunch, 0)    // Setup empty temp reader (0 bits)
   return 0                        // Skip payload

4. If bHasRepLayout == 0:   // [0x]
   vtable[408](bunch, &numBits)   // Read NumPayloadBits (SIP encoding)
   If bunch error: return 0
   sub_14F5CB0(temp, bunch, numBits)  // Setup temp reader with numBits
   return v7                          // Return replicator
```

## Verified correction 2026-08-10 — byte-granular SIP & offset

* ContentBlockStart verified = 4126 (SpawnHeaderTests + walker).
* The 14-bit offset between walker assumed GUID start 4128 and capture log GUID at 4142 is the byte-granular SIP encoding for SubObjNetGUID.
* SIP for content blocks is byte-granular LSB continuation (`WriteSipByte`/`ReadSip`), not MSB packed.
* SpawnLocation MAIN codec `sub_1D30010` confirmed: prefix 88, `v7=1`, `numbits=24`, scale `>>6`, sign-extend, divide by 10.

## Correct V3 block grammar

### Block type overview

| Bits | Type | Payload source | Replicator |
|------|------|---------------|------------|
| [00] | Dynamic sub-object | ReadContentBlockPayload reads SIP(numBits) + skip | Sub-object replicator |
| [01] | Actor-root (no RepLayout) | ReadContentBlockPayload reads SIP(numBits) + skip | Channel replicator |
| [10] | Stably-named sub-object | Skipped (sub_14F5CB0 with 0 bits) | Sub-object replicator (discarded) |
| [11] | Actor-root (with RepLayout) | Skipped (or read by vtable[107] for first block) | Channel replicator (discarded) |

### [00] — Dynamic sub-object

```
WriteBit(0)                                     // bHasRepLayout
WriteBit(0)                                     // bIsChannelActor
IntrepidNetGuid.Write(guid, w)                  // 128 bits (via vtable[104])
WriteBit(0)                                     // bStablyNamed
WriteBit(bNewSub)                               // bNewSub
if bNewSub:
  WriteByte(classIdx)                           // class index, 8 bits (NOT SIP!)
WriteSip(numPayloadBits)                        // NumPayloadBits (read by ReadContentBlockPayload)
WriteBits(payload, numPayloadBits)               // Payload bits
```

### [01] — Actor-root (no RepLayout)

```
WriteBit(0)                                     // bHasRepLayout
WriteBit(1)                                     // bIsChannelActor
WriteSip(numPayloadBits)                         // NumPayloadBits
WriteBits(payload, numPayloadBits)               // Payload bits
```

### [10] — Stably-named sub-object

```
WriteBit(1)                                     // bHasRepLayout
WriteBit(0)                                     // bIsChannelActor
IntrepidNetGuid.Write(guid, w)                  // 128 bits (via vtable[104])
WriteBit(1)                                     // bStablyNamed
// No payload for [1x] blocks
```

### [11] — Actor-root with RepLayout

```
WriteBit(1)                                     // bHasRepLayout
WriteBit(1)                                     // bIsChannelActor
// The first [11] block is read by vtable[107], NOT by ReadContentBlockPayload
// Subsequent [11] blocks: skipped (no bits consumed after header)
// For MODERN RepLayout format: raw SerializeInt handles + type-known values
```

## Key differences from current C# generator

1. **Sub-object GUID**: Current writes `WriteSip(subIdx)`, should write `IntrepidNetGuid.Write()` (128 bits).
   The vtable[104] reads the GUID from the bunch, which for Intrepid's custom NetGUID is 4 × uint32.
   
2. **Class index**: Current writes `WriteSip(subType)`, should write `WriteByte(classIdx)` (8 bits).
   The UE5 binary reads a single byte (via inline byte read or vtable[384] with max=1).
   
3. **No `hasPayload` flag**: Current writes a `WriteBit(hasPayload)` before `WriteSip(payloadBits)`.
   The UE5 binary ALWAYS reads SIP(numBits) for [0x] blocks - there is no hasPayload flag.
   For zero-payload blocks: SIP(0) = 1 bit (value=0). This happens to be the same bit pattern
   as hasPayload=0 for small payloads, but differs for non-zero payloads.

## Why the structural comparison test was blind

The `CollectBlockStructures` method in `V3BlockDecodeTests.cs`:
1. Reads subIdx as `ReadSip()` → gets value > 65535 (from 128-bit GUID data)
2. Rewinds and reads as `IntrepidNetGuid` → sets subIdx = `ulong.MaxValue` marker
3. Both capture and generated produce the same marker value

The comparison only checks metadata fields, not raw bit positions. The generator's SIP-encoded (21-bit) GUID is silently converted to the same marker as the capture's 128-bit GUID, giving false structural equality.

To fix: `PcV3BlockGenerator` must write `IntrepidNetGuid` instead of `WriteSip(subIdx)`, and the decoder/structural comparison must verify actual bit counts, not just parsed metadata values.
