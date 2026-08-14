## Static IDA Analysis - Complete Call Chain (Read-Side)

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The read-side call chain below is IDA analysis of the client parser (still valid). But the
> capture's actual block stream differs from the old decode: blocks 0–8 are `[0][0]` stubs
> (13b each; block 4 = SIP(1) stably=1, 11b — **no block SIP anywhere**); block 9 @4126 =
> `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 +
> byte `0xEE` (140b); block 10 @4266 = `[0][1]` + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload
> (106b). Blocks 11+ @4372 are capture-specific garbage. "Block 16 GlobalGMCommands" and the
> Post-V3 claims below are HYPOTHESIS (beyond the clean region).

```
UActorChannel::ProcessBunch (sub_3F2A2A0) [0x3F2A2A0]
  loop:
    sub_3F2DA40 (ReadContentBlockPayload) → reads one V3 block
    ├── sub_3F2C340 (ReadSingleContentBlock)
    │     ├── bit[0]: bHasContent = *a4
    │     ├── bit[1]: bIsChannelActor — if true, returns early (inline data)
    │     ├── vtable[1200]: is_server/is_standalone check
    │     ├── vtable[832]: read sub-object identifier (path/index)
    │     ├── if bIsChannelActor: return export pointer directly
    │     └── if !bIsChannelActor: read sub-object reference
    │
    ├── if !bHasContent: vtable[408]-SIP(payloadBits) + sub_14F5CB0(sub-reader)
    └── if bIsChannelActor: 0-bit sub-reader (no payload size field)
    │
    └── sub_3F2F820 (ProcessContentBlock) [0x3F2F820] — THE DISPATCHER
          │
          ├── [a4=true: bIsChannelActor=1]
          │     → sub_44E4A40 (ActorRootPreInit)
          │         ├── bit: magic_number_flag
          │         ├── vtable[408]-SIP(command_count)
          │         ├── [if flag] vtable[384]-uint32(0xABADBE0D) magic
          │         └── sub_44E6570 (ActorRootMainLoop) — recursive
          │               ├── vtable[384]-uint16(handle)
          │               ├── sub_44E0900 resolve handle → object
          │               ├── vtable[408]-SIP(element_count)
          │               ├── [if flag] vtable[384]-uint32 magic
          │               ├── if element_count: recursive per-element
          │               └── vtable[408]-SIP(next_batch_size)
          │
          └── [a4=false: bIsChannelActor=0]
                → loop: sub_3F2DC60 (ReadPropertyChangeHeader)
                    ├── vtable[400]-SerializeInt(handle, MAX)
                    ├── vtable[408]-SIP(payloadBits)
                    └── sub_14F5CB0 create sub-reader → process value
```

### Per-Function Breakdown

**1. `sub_3F2DA40` (ReadContentBlockPayload)** — 0x212 bytes
- Calls `sub_3F2C340` to get bHasContent + bIsChannelActor
- bIsChannelActor=1: 0-bit sub-reader (actor root data is "inline" — already positioned)
- bIsChannelActor=0: reads SIP(payloadBits) + creates sub-reader via `sub_14F5CB0`
- Error/overflow detection: `a2[41] & 2`

**2. `sub_3F2C340` (ReadContentBlockHeader)** — 0x16F1 bytes, the largest function
- Entry path: `loc_3F2C3F8` after checking `a2[41] & 2` (bunch error flag) — if error flag set, jumps to error path immediately
- **Reads block format:**
  - bit 0: `bIsBlock` — if 0, following data is sub-object reference; if 1, content block
  - If `bIsBlock` = 0:
    - bit 1: `bHasSubObj` — if 1, returns channel actor (inline content block `[0][1]`)
    - if 0: calls vtable[832] (SerializeObject/ReadNetGUID) → reads dynamic sub-object NetGUID
  - If `bIsBlock` = 1: reads stably-named sub-object reference (FString path)
- **Return value:** object pointer/export reference (or null if error)
- **Output parameter `a4`:** bool `*a4` = bHasRepLayoutExport flag
- Key error states checked at `loc_3F2C3F8`: `test byte ptr [rsi+29h], 2` (bunch error flag at `a2[41] & 2`)
- Error code 0x90 (144) on ContentBlockHeader failure (final error exit path at `sub_14E84D0` call near `0x3F2D502`)

**3. `sub_3F2DC60` (ReadPropertyChangeHeader)** — 0x77D bytes
- **IDA decompiler orphan comment:** `ReadPropertyChangeHeader: [SerializeInt(handle, MAX)] [SIP(NumPayloadBits)] [value] — ALWAYS LEGACY format with SIP prefix between handle and value`
- **Two code paths** (determined by game plugin flag `a1->72->240 & 1`):
  - **GamePlugin path:** Read handle as bounded bits via vtable[400] (`SerializeInt`) with `max = max(2, num_properties)`, then hash-chain type lookup in linked list `v28[v23 & (v8[50] - 1)]`
  - **Standard path:** Read handle via vtable[400] with `max = *chunk + 1 + chunk[10]`, where `chunk[0]` = startHandle, `chunk[10]` = numHandles in chunk, then linked-list chunk walk compare `chunk.startHandle <= handle < chunk.startHandle + chunk.numHandles`
- **After finding property:** read SIP(payloadBits) via vtable[408] (`ReadIntPacked`), then call `sub_14F5CB0` to create sub-reader
- **Property entry format (40 bytes each):** `+0x00:ptr, +0x08:count, +0x0A:stride, +0x14:offset, +0x20:type_hash`
- **Chunk state structure** (standard path `a3` parameter):
  - `a3[0]` (offset 0x00) = startHandle
  - `a3[10]` (offset 0x28) = numHandles in this chunk
  - `a3[34]` (offset 0x88) = chunk hash code
  - `a3[45]` (offset 0xB4) = another hash
  - `a3[50]` (offset 0xC8) = hash table size
  - `a3 + 0xC0` = hash table (or `*v8[24]` = external hash table)
  - `v8[4]` = property entries array: `+0x00:checksum, +0x08:propertyFuncPtr, +0x10:nextHashChainIndex`
  - `v8[1]` = next chunk in linked list
- **COMPLETELY CONFIRMED:** `[SerializeInt(handle, MAX)] [ReadIntPacked(payloadBits)] [sub-payload]`

**4. `sub_44E55B0` (ActorRootProcess)** — 0xFB1 bytes
- **Recursive command tree decoder**
- **Format loop:**
  - vtable[408]-SIP(command_index): 0 = end-of-commands (return true); N = index into 40-byte entry table `*(v14+24) + 40*(N-1)`
  - Entry validation: `v55 = entry+0x20` (type hash). If 0, skip.
  - vtable[408]-SIP(element_count): if non-zero, enters array processing
  - If `entry+0x23` (byte) is set → already processed, call `sub_44E6B90` directly
  - If clear → resolve via index table `v67`, call `sub_14F3CC0` + `sub_44E0900` + recursive calls
- **For arrays:** read array element count from `entry+0x08`, recursively process each element with `sub_44E55B0`
- **Entry stride: 40 bytes. Field layout:** `+0x00:ptr, +0x08:uint16(max_elements), +0x0A:uint16(stride), +0x14:int32(offset1), +0x18:int32(offset2), +0x20:int32(type_hash), +0x23:byte(processed_flag)`

**5. `sub_44E4A40` (ActorRootPreInit)** — 0x2D5 bytes
- **Actor-root entry point**
- Delegates to `sub_44E5420` (ActorRootAoc) if `(a2->72)->240 & 1` (alternate game-plugin path)
- **Normal path:**
  - bit `v30`: controls magic number emission
  - `sub_44C9F00`: setup layout context
  - vtable[408]-SIP(command_count) → stored as uint16 at `v47`
  - If `v30`: read uint32(0xABADBE0D) via vtable[384] (alignment/version magic)
  - `sub_44E6570`: process command tree
  - Returns 1 on success, 0 on failure

**6. `sub_44E6570` (ActorRootMainLoop)** — 0x61C bytes
- **Recursive, called from PreInit AND from itself for nested arrays**
- **Command entry stride: 32 bytes. Layout:**
  - `+0x00`: pointer (name/type)
  - `+0x08`: uint16(max_elements/limit)
  - `+0x0A`: uint16(element_stride)
  - `+0x0C`: int32(data_offset)
  - `+0x10`: int32(source_offset)
  - `+0x16`: uint16(property_schema_index)
  - `+0x1C`: byte(processed_flag)
- **Per-command processing:**
  - Wait for batch counter to reach 0 → read next batch:
    - vtable[384]-uint16(handle) → `sub_44E0900` resolves to object
    - vtable[408]-SIP(element_count)
    - [if flag] vtable[384]-uint32(0xABADBE0D) magic
    - If element_count != 0: read array element count from entry, loop recursive self-calls
    - vtable[408]-SIP(next_batch_size) → stored in context
  - If `entry+0x1C` (processed): call `sub_44E6B90` directly (skip re-read)

### Key Format Corrections for the C# Emulator

1. **Block 0 (ActorRoot) format:**
   - bIsChannelActor=1 means **no payload size field** — the sub-reader has 0 bits
   - The actual data position is already correct within the parent reader
   - The format is: `[bit=1][bit=1][inline actor-root data]` — not `[SIP][bits]`

2. **Actor-root command tree:**
   - Each command: `[uint16 handle][SIP element_count][if flag: uint32 0xABADBE0D][SIP next_batch_size]`
   - Recursive structure, not flat property list

3. **Blocks 1-15 ([1][1] properties):**
   - bIsChannelActor=0: `[SIP(payloadBits)][property_data]` where property_data = loop of `[SerializeInt(handle, MAX)][SIP(sub_payloadBits)][sub_payload]`

4. **vtable[384]** reads raw bytes (1, 2, or 4 bytes at a time) — NOT SIP. Used for handle reads (uint16) and magic number reads (uint32).

5. **vtable[400]** (`SerializeInt`) uses bounded bits = `ceil(log2(MAX))` — NOT SIP. Used for property handles.

6. **vtable[408]** (`ReadIntPacked`) uses LSB SIP — used for payload sizes, command counts, element counts.

### Error Cascade — `ContentBlockHeaderObjFail` is NOT the root cause

**Finding (2026-07-29):** The `ContentBlockHeaderObjFail` error is a **secondary cascade** from an earlier failure in the Post-V3 handle loop (Function B at `BEDC60`):

```
Post-V3 loop calls ReadPropertyChangeHeader (sub_3F2DC60)
  └─ Reads handle via vtable[0x190] SerializeInt
  └─ Reads SIP(NumPayloadBits) via vtable[0x198]
  └─ Reads value via sub_14F5CB0
  └─ ReadFieldHeaderAndPayload FAILS → bunch error flag set at a2[41] & 2

Next V3 block iteration calls ReadContentBlockHeader (sub_3F2C340)
  └─ Detects error flag (test byte ptr [rsi+29h], 2)
  └─ ContentBlockHeaderObjFail (secondary, diagnosable symptom)
  └─ Channel teardown
```

**Root cause — structural, not content:** The Post-V3 RepLayout data must sit as RAW trailing bits AFTER the V3 block stream, accessible to the handle loop at `sub_3F2F820`. Our generator wraps it inside a `[0][1]` V3 block (block 16), so it's consumed by the actor-root parser instead. The Post-V3 loop reads buffer padding after the `[0][1]` end marker, producing garbage handles.

**Secondary issue:** Even if the data were in the right position, the handle encoding `MAX` must match the chunk state (`max = *chunk + 1 + chunk[10]` ≈ 193 for the first chunk). Our generator hardcodes `WriteSerializeInt(handle, 37)` which produces different bit patterns for the same handle value.

The captured Post-V3 tail (`captured_pc_replayout_tail.bin`, 107 bytes) starts with handle 192 (`ClientOpenCraftingStationUI`), encoded with max≈193 → 8-bit SerializeInt. Fix: (1) move Post-V3 data outside V3 blocks, (2) use correct MAX from the PC's actual chunk state, (3) re-add block 16 as `[0][0]` GlobalGMCommands dynamic sub-object.

### Implications for `V3PayloadDecoder.cs` `DecodeRepLayoutStream`

The current LEGACY format decoder needs to be reviewed against these findings:
- For [1][1] blocks: each property is `[handle via SerializeInt][SIP sub_bits][value]` 
- The handle read uses `ceil(log2(max))` bits, where `max` is the property count
- The outer payload size is SIP, the inner sub-payload sizes are also SIP
- The property entry table iteration matches a hash-chain lookup by type hash