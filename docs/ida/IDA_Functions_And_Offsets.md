# IDA Functions & Offsets — Consolidated Reference

> **Status:** CONFIRMED (re-synced 2026-08-01; banner re-synced 2026-08-13).
> **Evidence:** IDA decompiles of `AOCClient-Win64-Shipping.exe` (dumps in this dir,
> `sub_*.txt`); x64dbg runtime traces (2026-08-03); UE4SS signature work
> (2026-08-07 — `StaticConstructObject_Internal` = `sub_17740E0`, see
> `docs/ida/sub_14F3CC0.txt` siblings and the parent `AOC/AGENTS.md` UE4SS section).
> **Scope:** UE4SS signature status, global offsets (RVA-stable; runtime VAs are
> ASLR session-dependent), client-side replication call chain, vtable functions,
> struct layouts. V3 content-block grammar claims are **not** owned here — they live in
> `wire/ReplicationGrammar.md` (grammar) and `wire/V3_Spawn_Wire_Format.md` (deep
> reference, incl. the `## Superseded` history).

## Superseded

- **The 2026-07-30 "VERIFIED CORRECTION" banner** (V3 block topology claims:
  11-block @4011 profile, "no block-level SIP after `[0][0]` blocks", payloadBits
  4428, etc.) — superseded; each claim's current state and one-line reason is in
  `wire/V3_Spawn_Wire_Format.md` `## Superseded` and `wire/ReplicationGrammar.md`
  `## Superseded` (owner docs). The `PcV3BlockGenerator` compile issue named there is
  resolved (2026-08-01).
- **`AOC_SPAWN_SOURCE`** (captured-replay spawn switch) — retired 2026-08-09; the
  generated path is the only spawn source. Env-var gates: `docs/STATUS.md`.

---

## §1 Global Variables

### UObject System Globals

| Symbol | RVA | Runtime VA | Notes |
|--------|-----|------------|-------|
| `GObjects` | `0xD6E2F70` | `0x7FF6BFD02F70` | Object array pointer array |
| `GNames` | `0xD5C5E10` | `0x7FF6BF985E10` | Name table |
| `GWorld` | `0xD868E98` | `0x7FF6C0628E98` | Current world pointer |
| `GUObjectArray` | `0xD6D20E0` | `0x7FF6683620E0` (session-dependent) | Object array manager |
| `FNamePool` | `0x0D5EDEC0` | session-dependent | **UE5.6 FName system pool** — `Blocks[]` at `pool+0x10`; `FNameEntry = Blocks[index>>16] + (index&0xFFFF)*2`. The reliable name-resolution path in this build (the UE4 `GNames` global reads zero here). See `ida/TRACE - ch3 Command Dispatch.md` §5. |
| `GNatives` | `0xD550A70` | `0x7FF668360A70` | Native class registry (from project AGENTS.md) |
| `ProcessEvent` | `0x1745670` | `0x7FF6B4505670` | From `docs/archive/INFO - Offsets.md` |
| `AppendString` | `0x1503A70` | `0x7FF6B42C3A70` | From `docs/archive/INFO - Offsets.md` |

> **IDA string anchors confirmed (session 83de1542 / d5ce5c94 / 7d24fb26):**
> * `AAoCPlayerController` string 0xb7013f8, GNames entry 0xb701210 (xref verified 2026-08-13)
> * `AoCPlayerController` string 0xb723350
> * `AAoCPlayerState` string 0xb149b50, GNames entry 0xb149b38
> * `AoCPlayerState` string 0xb150470
> * `CaravanRecoveryTransform` string 0xb3085d0, GNames entry 0xb308560

> **Note on `docs/archive/INFO - Offsets.md` (2026-08-01 re-sync):** that file carries two *session-dependent*
> ASLR address sets (a `0x7FF6BFD0..` set and an "UPDATED" `0x7FF6B3EE..`/`0x7FF6A7D1..` set).
> Only the **RVAs** above are stable; the runtime VAs change per launch (rebase by adding
> `new_base - old_base`). The "UPDATED" set additionally records `FSparseDelegateStorage`
> (`0x7FF6B3A15510`) and `GEngine` (`0x7FF6B407F4C8`) — session VAs only, no stable RVA recorded.

### UE4SS Signature Status

**Working signatures** (patternsleuth finds them):

| Symbol | Runtime Address |
|--------|----------------|
| `GMalloc` | `0x7FF668271E28` |
| `FName::ToString` | `0x7FF65C19CFA0` |
| `FName::FName(wchar_t*)` | `0x7FF65C18E830` |
| `FUObjectHashTables::Get` | `0x7FF65C40F900` |
| `GNatives` | `0x7FF668360A70` |
| `ConsoleManagerSingleton` | `0x7FF65C018510` |
| `GameEngineTick` | `0x7FF65EC74760` |

**StaticConstructObject_Internal — SOLVED (2026-08-07).** Located via IDA analysis: `sub_17740E0` (RVA `0x17740E0`, VA `0x1417740E0` with PE base `0x140000000`). 

Identification evidence:
- Takes a single `FStaticConstructObjectParameters*` (Class @+0, Outer @+8, Name @+16, SetFlags @+24, InternalSetFlags @+28, Template @+40).
- Tests `(*(_DWORD *)(*a1 + 244) & 0x10000080)` and `(v4 & 0x40000)` — the exact flag constants the old AOB search signature targeted.
- Calls `sub_17735B0` (= `StaticAllocateObject`), then invokes `ClassConstructor` via `*(ClassPtr + 208)`.

The earlier failures (patternsleuth 1/3/4, GWT prologue, UE5.7 community pattern, flag scan) are superseded — they scanned for prologue bytes the compiler did not emit for this function. The `"NewObject with empty name..."` debug string is **NOT stripped** — it is present in `sub_3F2C340` (`ReadContentBlockHeader`).

### GUObjectArray AOB Match Detail

- **GUObjectArray AOB match:** FO=`0x01776A96` (LEA RCX,[rip+GUObjectArray+0x10] + 3 calls + C6 05 pattern)
- **Containing function:** 99-byte helper at FO=`0x01776A68`, **not** SCO
- **SCO location confirmed:** `sub_17740E0` (RVA 0x17740E0). No further approaches needed; UE4SS can be unblocked by supplying `0x1417740E0` directly instead of AOB scan.

### GWT Prologue Candidates (All Analyzed — None Are SCO)

| Candidate | Instructions | Classification |
|-----------|-------------|----------------|
| `0x7FF68E4FFED0` | 824 | Subsystem initialization — calls ClassConstructor (vtable slot 0x340) 20+ times to create child objects |
| `0x7FF68F23AE00` | 668 | Hash table/array manager — bit ops (bsr, shl, sar), element count tracking |
| `0x7FF68C293DF0` | — | SIMD operations (movaps, cvtps2pd, movhlps) — math/transform function |
| `0x7FF68C69B770` | — | Initializes data structures (xorps, movups, xor eax) — general init function |

All 5 candidates share the same security cookie prologue. All 5 `sub eax,ecx; dec eax` pattern matches and all 5 `FF C8 3B D0 0F 8D` (FF7 Rebirth) pattern matches are in unrelated code (equality checks, clamping, FP subtraction, SIMD physics/constraint solver).

---

## §2 Key Functions

### UObject Property Processing

| Address (Runtime VA) | RVA | Description |
|----------------------|-----|-------------|
| `0x7FF6B750AA40` | `0x1750AA40` | 10,000+ line UObject property processing function (contains the AOB pattern at offset 0x3B within the function) |
| `0x7FF6B74F54B0` | `0x174F54B0` | UObject method with flag check at offset `0x1AB` — likely a UObject property serialization method |
| `0x7FF6B4505670` | `0x1745670` | `ProcessEvent` — entry point for UObject event dispatch |
| `0x7FF6B42C3A70` | `0x1503A70` | `AppendString` — string concatenation utility |

### AOB Pattern

- **Pattern address:** RVA `0xDA6AA7B`, runtime VA `0x7FF6B750AA7B` — inside the 10K-line function at `0x7FF6B750AA40`

### Flag Check Detail (`0x7FF6B74F54B0`)

- `[rcx+0x1AB]` with flag `0x40` — this is the UObject flag check
- **[CONFIRMED]** This function is a UObject property serialization method

### FName Functions

| Function | Runtime VA | Notes |
|----------|-----------|-------|
| `FName::ToString` | `0x7FF65C19CFA0` | Converts FName to string |
| `FName::FName(wchar_t*)` | `0x7FF65C18E830` | Constructor from wide string |

### x64dbg Runtime Debugging Findings

- **UE4SS TLS breakpoints interfere heavily:** UE4SS sets TLS callback breakpoints on every loaded DLL (uiautomationcore, gdi32full, shlwapi, dbghelp, etc.) via VEH. `bp_delete_all` removes software breakpoints but new ones appear dynamically as DLLs load.
- **Process hangs in ntdll early init:** When restarted fresh, the process stays in ntdll at breakpoints and doesn't reach the main entry code. DLL loading loop with TLS callbacks prevents forward progress.
- **GUObjectArray address confirmed:** At RVA 0xD6D20E0 in .data, but the process hasn't initialized UObject system when paused at startup, so the data at this address is uninitialized (small values, not valid pointers).
- **Function addresses are ASLR-dependent:** Previous session's function addresses (e.g., 0x7FF68E4FFED0) are still valid in new sessions because RVA is constant; just rebase by adding (new_base - old_base).

### UE4SS Initialization Behavior Difference

- **v3.0.1 (stable):** Continues past SCO=0, later hangs at "Locating KismetSystemLibrary CDO..."
- **experimental-latest:** Halts with fatal error "AOB scans could not be completed because of the following reasons: Was unable to find AOB for 'StaticConstructObject' via Lua script"

---

## §3 Client-Side Replication Call Chain

### Complete Call Tree (Read-Side)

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

**2. `sub_3F2C340` (ReadSingleContentBlock)** — 0x16F1 bytes, the largest function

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

3. **Blocks 1-15 ([0][1] properties):**
   - bIsChannelActor=0: `[SIP(payloadBits)][property_data]` where property_data = loop of `[SerializeInt(handle, MAX)][SIP(sub_payloadBits)][sub_payload]`

4. **vtable[384]** reads raw bytes (1, 2, or 4 bytes at a time) — NOT SIP. Used for handle reads (uint16) and magic number reads (uint32).

5. **vtable[400]** (`SerializeInt`) uses bounded bits = `ceil(log2(MAX))` — NOT SIP. Used for property handles.

6. **vtable[408]** (`ReadIntPacked`) uses LSB SIP — used for payload sizes, command counts, element counts.

---

## §4 Vtable Functions

### Three Distinct Vtable Functions (IDA Confirmed)

> **Source:** `INFO - V3 [1][0] Block Format.md` (vtable analysis) + `phase1_block_format_spec.md` (vtable[400]/[408] from IDA decompilation of `sub_3F2DC60`).

Two different vtable functions confirmed via IDA analysis — they are genuinely separate virtual functions with different call signatures:

| Vtable Entry | Function | Encoding | Usage |
|--------------|----------|----------|-------|
| `vtable[384]` | Raw byte reads | Fixed-width (1, 2, or 4 bytes) | Handle reads (uint16), magic number reads (uint32 0xABADBE0D) |
| `vtable[400]` | `SerializeInt(this, &value, max)` | Bounded bits = `ceil(log2(max))` | LEGACY property handles in ReadPropertyChangeHeader |
| `vtable[408]` | `ReadIntPacked(this, &value)` | LSB SIP (small integer packing) | Payload sizes, command counts, element counts; ALL actor-root reads |

> **Note on vtable numbering:** The phase1_block_format_spec.md references vtable entries by their decimal slot index (400, 408). These are vtable slot indices, not byte offsets. Each vtable entry is 8 bytes. The consolidated doc's parenthetical notation (e.g., `0x190 (400)`) was misleading — the numbers 400 and 408 are slot indices, and `0x190`/`0x198` are NOT their byte offsets (400 × 8 = 0x1900, not 0x190). The phase1 spec's notation `vtable[400]` with parenthetical `offset 0x190` appears to use a non-standard convention where the parenthetical value equals the slot index in hex (400 decimal = 0x190 hex). This is coincidental and should not be interpreted as a byte offset.

### Distinguishing Characteristics

- **vtable[384]** — Reads raw bytes directly from the bit stream. No encoding. Used when the exact byte width is known (uint16 handles in actor-root, uint32 magic numbers). The earlier "MSB-vs-LSB encoding" diagnosis was incomplete; this is genuinely a raw-byte reader.

- **vtable[400]** — `SerializeInt` with a `max` parameter. Encodes the value using `ceil(log2(max))` bits. Used exclusively for LEGACY property handles where the maximum handle value is known from the chunk state. This is NOT SIP encoding.

- **vtable[408]** — `ReadIntPacked` using LSB-first Small Integer Packing (SIP). Used for all variable-sized values: payload bit counts, command indices, element counts. This is the function used in ALL actor-root format reads (command_index, element_count, next_batch_size).

### Call Sites by Function

| Function | Uses vtable[384] | Uses vtable[400] | Uses vtable[408] |
|----------|------------------|------------------|------------------|
| `sub_3F2DC60` (ReadPropertyChangeHeader) | — | ✓ handle read | ✓ payloadBits |
| `sub_44E4A40` (ActorRootPreInit) | ✓ magic uint32 | — | ✓ command_count |
| `sub_44E55B0` (ActorRootProcess) | — | — | ✓ command_index, element_count |
| `sub_44E6570` (ActorRootMainLoop) | ✓ handle uint16, magic uint32 | — | ✓ element_count, next_batch_size |
| `sub_3F2DA40` (ReadContentBlockPayload) | — | — | ✓ payloadBits (when !bHasContent) |

---

## §5 Struct Layouts

### Chunk State Structure (Standard Path, `a3` Parameter)

Used by `sub_3F2DC60` (ReadPropertyChangeHeader) in the standard UE5 code path:

| Offset | Index | Field | Description |
|--------|-------|-------|-------------|
| `0x00` | `a3[0]` | startHandle | Starting handle value for this chunk |
| `0x28` | `a3[10]` | numHandles | Number of handles in this chunk |
| `0x88` | `a3[34]` | chunkHashCode | Hash code for this chunk |
| `0xB4` | `a3[45]` | secondaryHash | Another hash value |
| `0xC8` | `a3[50]` | hashTableSize | Size of the hash table |
| `0xC0` | — | hashTable | Hash table pointer (or `*v8[24]` = external hash table) |

### Property Entry Format (40-Byte Stride)

Each property entry is 40 bytes with this layout:

| Offset | Field | Description |
|--------|-------|-------------|
| `+0x00` | ptr | Pointer to property data |
| `+0x08` | count | Element count |
| `+0x0A` | stride | Element stride (uint16) |
| `+0x14` | offset | Data offset (int32) |
| `+0x20` | typeHash | Type hash (int32) — used for hash-chain lookup |

### Property Entries Array (`v8[4]`)

| Offset | Field | Description |
|--------|-------|-------------|
| `+0x00` | checksum | Entry checksum |
| `+0x08` | propertyFuncPtr | Pointer to property processing function |
| `+0x10` | nextHashChainIndex | Next entry in hash chain |

### Command Entry Format (32-Byte Stride)

Used by `sub_44E6570` (ActorRootMainLoop):

| Offset | Field | Description |
|--------|-------|-------------|
| `+0x00` | pointer | Name/type pointer |
| `+0x08` | maxElements | uint16 — maximum elements/limit |
| `+0x0A` | elementStride | uint16 — stride per element |
| `+0x0C` | dataOffset | int32 — data offset |
| `+0x10` | sourceOffset | int32 — source offset |
| `+0x16` | propertySchemaIndex | uint16 — property schema index |
| `+0x1C` | processedFlag | byte — whether already processed |

### ActorRoot Entry Format (40-Byte Stride)

Used by `sub_44E55B0` (ActorRootProcess):

| Offset | Field | Description |
|--------|-------|-------------|
| `+0x00` | ptr | Pointer |
| `+0x08` | maxElements | uint16 — maximum elements |
| `+0x0A` | stride | uint16 — element stride |
| `+0x14` | offset1 | int32 — first offset |
| `+0x18` | offset2 | int32 — second offset |
| `+0x20` | typeHash | int32 — type hash |
| `+0x23` | processedFlag | byte — already processed flag |

### Hash-Chain Lookup Mechanics

The property lookup uses a hash-chain mechanism:
1. Compute hash from type hash: `v23 & (v8[50] - 1)` — mask by hash table size
2. Look up in linked list: `v28[v23 & (v8[50] - 1)]`
3. Walk chain via `nextHashChainIndex` until matching type hash found
4. `v8[1]` = next chunk in linked list (for chunk walking in standard path)

---

## §6 Two-Codepath Dispatch

### ReadPropertyChangeHeader (`sub_3F2DC60`) — Dual Code Paths

The `ReadPropertyChangeHeader` function has **two distinct code paths** determined by the game plugin flag `a1->72->240 & 1`:

#### GamePlugin Path (AoC Custom)

- **Handle read:** Bounded bits via vtable[400] (`SerializeInt`) with `max = max(2, num_properties)`
- **Lookup:** Hash-chain type lookup in linked list `v28[v23 & (v8[50] - 1)]`
- **Rationale:** Optimized for AoC's property layout — uses hash table for O(1) lookup

#### Standard UE5 Path

- **Handle read:** Bounded bits via vtable[400] with `max = *chunk + 1 + chunk[10]`
  - `chunk[0]` = startHandle
  - `chunk[10]` = numHandles in chunk
- **Lookup:** Linked-list chunk walk — compare `chunk.startHandle <= handle < chunk.startHandle + chunk.numHandles`
- **Rationale:** Standard UE5 chunked property layout — linear scan through chunks

#### Shared Post-Lookup (Both Paths)

After finding the matching property:
1. Read SIP(payloadBits) via vtable[408] (`ReadIntPacked`)
2. Call `sub_14F5CB0` to create sub-reader
3. Process value data within sub-reader bounds

---

## §7 Error Cascade Analysis

### `ContentBlockHeaderObjFail` Is Secondary — Not Root Cause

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

### Root Cause — Structural, Not Content

The Post-V3 RepLayout data must sit as RAW trailing bits AFTER the V3 block stream, accessible to the handle loop at `sub_3F2F820`. Our generator wraps it inside a `[0][1]` V3 block (block 16), so it's consumed by the actor-root parser instead. The Post-V3 loop reads buffer padding after the `[0][1]` end marker, producing garbage handles.

### Secondary Issue — Handle Encoding MAX Mismatch

Even if the data were in the right position, the handle encoding `MAX` must match the chunk state (`max = *chunk + 1 + chunk[10]` ≈ 193 for the first chunk). Our generator hardcodes `WriteSerializeInt(handle, 37)` which produces different bit patterns for the same handle value.

### Fix Requirements

1. Move Post-V3 data outside V3 blocks
2. Use correct MAX from the PC's actual chunk state
3. Re-add block 16 as `[0][0]` GlobalGMCommands dynamic sub-object (HYPOTHESIS — not capture-verified)

### Captured Post-V3 Tail Reference

The captured Post-V3 tail (`captured_pc_replayout_tail.bin`, 107 bytes) starts with handle 192 (`ClientOpenCraftingStationUI`), encoded with max≈193 → 8-bit SerializeInt.

### Implications for the LEGACY format decoder (`ActorRootReader.DecodeProperties`)

The current LEGACY format decoder needs to be reviewed against these findings:
- For [0][1] blocks: each property is `[handle via SerializeInt][SIP sub_bits][value]`
- The handle read uses `ceil(log2(max))` bits, where `max` is the property count
- The outer payload size is SIP, the inner sub-payload sizes are also SIP
- The property entry table iteration matches a hash-chain lookup by type hash

---

## §8 Binary Facts

### PE Image Details (AOCClient-Win64-Shipping.exe)

| Property | Value | Notes |
|----------|-------|-------|
| Image base (PE) | `0x140000000` | Static PE image base |
| Image base (runtime) | `0x7FF65AC90000` | From UE4SS log; ASLR-shifted |
| Runtime VA (Offsets file session) | `0x7FF6B...` prefix | Different session — ASLR-dependent |
| `.text` section | VA=`0x1000`, FO=`0x600`, FS=`0x9D41800` | 157 MB — engine statically linked |
| `.data` section | VA=`0xD1F7000`, FO=`0xD1F5800`, VS=`0x8432B4` | Global variables |
| Image size | `0xE555000` | Total mapped size |

### Key Binary Characteristics

- **Engine statically linked:** No UE5 DLL imports; engine compiled directly into EXE
- **Shipping build:** All debug strings stripped — no `checkf`, `ensureMsgf`, or `UE_LOG` messages remain; all assertion-related strings absent
- **157 MB of `.text`:** Makes AOB pattern searching challenging; high false-positive rate for common patterns

### Game & Engine Context

- **Game:** Ashes of Creation (UE5.6, cooked build, shipping binary)
- **Target:** AOCClient-Win64-Shipping.exe (PE, base 0x140000000, 157MB .text, statically linked engine)
- **Tools available:** IDA Pro (with IDA Python), x64dbg, UE4SS (partial signatures working), Python for analysis
- **Networking:** UE5 replication system, custom NetDriver (IntrepidNet plugin), EOS integration
- **Emulator:** AOC-ROTP-CS — C# .NET 9 server emulator being built from binary analysis findings

## §9 V3 Sub-Object Path Format

> Source: `INFO - V3 [1][0] Block Format.md` — complete decompilation of `ReadContentBlockHeader`
> (`sub_3F2C340`) and `ReadContentBlockPayload` (`sub_3F2DA40`) from `AOCClient-Win64-Shipping.exe`.

### ReadContentBlockPayload — Complete Behavior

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

**Key behavior:**
- When `v21` (`*a3`) is **1**: creates a 0-bit sub-reader, returns immediately. **No SIP(payloadBits) read.**
- When `v21` is **0**: reads `SIP(payloadBits)` via `vtable[408]`, creates sub-reader with that many bits.
- `*a3` is set to 1 only in the dynamic sub-object creation path (stably=0, bNew=0, existing object cleaned up).
- `*a3` is NEVER set to 1 in the stably-named path or the early-return path.

### ReadContentBlockHeader — Sub-Object Path Format (Step-by-Step)

**Step 1: Read sub-object NetGUID**
```c
v21 = vtable[832](channel_obj, reader, guidPool, &v117, &v127);
// v117 = NetGUID data array (resolved from stream)
// v127 = ObjectId extracted from NetGUID
```

**Step 2: Read bStablyNamed (1 bit)**
```c
v45 = read_bit(reader);    // 1 bit from stream
```

**Step 3a: If bStablyNamed == 1 (stably-named)**
```c
if (v45) {
    if (!v117) return 0;    // sub-object not found → error
    return v117;            // sub-object found → return it
}
// No more stream reads. Sub-path is complete.
```
No additional fields read. `ReadContentBlockPayload` reads `SIP(payloadBits)` for the actor-root/property payload.

**Step 3b: If bStablyNamed == 0 (dynamic sub-object)**

*Read bNew + classGuid (bit-budget dependent, 30-bit threshold):*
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

*If bNew == 0 (sub-object already exists):*
```c
if (v50) {    // v50 = bNew
    // ... cleanup existing sub-object from channel's array ...
    *(_BYTE *)v115 = 1;    // set *a3 = 1 (dynamic created flag)
    return 0;
}
```
`*a3` is set to 1 → `ReadContentBlockPayload` creates a 0-bit sub-reader. **No SIP(payloadBits) read.**

*If bNew == 1 (new sub-object):*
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
    v107 = ClassConstructor(v138);
    // register in channel's sub-object array
    return v117;
}

// hasPayload: read payload pointer
vtable[352](reader, &v134);
```

### Complete Wire Format Diagrams

#### Variant 1: stably=1 (stably-named sub-object)
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 1]                  ← no more sub-path reads
[SIP: payloadBits]                         ← read by ReadContentBlockPayload
[payloadBits: payload data]                ← decoded by ApplyContentBlock
```

#### Variant 2: stably=0, bNew=0 (existing dynamic sub-object)
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 0]
[1 bit: bNew = 0]                          ← *a3 set to 1 → 0-bit sub-reader
// NO SIP(payloadBits) — ReadContentBlockPayload creates 0-bit reader
// NO payload data
```

#### Variant 3: stably=0, bNew=1, hasPayload=0 (new sub-object, no payload)
```
[2-bit header: hasRep=0, hasSubobjPath=0]
[SIP or NetGUID: sub-object identifier]    ← read by vtable[832] in header
[1 bit: bStablyNamed = 0]
[1 bit or NetGUID: bNew + classGuid]       ← class validation
[1 bit: hasPayload = 0]
[SIP: payloadBits]                         ← read by ReadContentBlockPayload
// payloadBits should be 0 (no payload data)
```

#### Variant 4: stably=0, bNew=1, hasPayload=1 (new sub-object with payload)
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

### Root Cause of ContentBlockFail at Block 9

The generator's `WriteStablyNamedSubobj` for block 9 (stably=false) writes:
```
header [1][0] (2 bits)
SIP(4873)          ← sub-object index
stably=0 (1 bit)
SIP(0)             ← ERRONEOUS: this is the block-level SIP
```

The client's `ReadContentBlockHeader` reads:
```
header (2 bits)
vtable[832]        ← reads sub-object identifier
bStablyNamed=0 (1 bit)
bNew (1 bit)       ← reads first bit of generator's SIP(0) = 0
hasPayload (1 bit) ← reads second bit of generator's SIP(0) = 0
```

The generator's `SIP(0)` is one byte (8 bits: `00000000`). The client reads 2 bits as bNew=0 and hasPayload=0. The remaining **6 bits are left unconsumed** in the stream.

Because bNew=0, `*a3` is set to 1, so `ReadContentBlockPayload` creates a 0-bit sub-reader and does NOT read SIP(payloadBits). The 6 orphaned bits from the partial SIP(0) become the start of block 10's header, shifting all subsequent blocks by 6 bits.

### vtable[832] Hypothesis (SIP-encoded Index)

The generator uses `SIP(subIdx)` for the sub-object identifier. The decompile shows `vtable[832]` reading into a `_QWORD**` (NetGUID data array) and `__int64*` (ObjectId). In the IntrepidNet plugin, this function likely reads an SIP-encoded index and resolves it through the GUID pool. The exact encoding (SIP vs full 128-bit NetGUID) depends on the channel's compression state and whether the GUID was previously assigned.

For spawn bunches where all GUIDs are freshly exported, the server may use SIP-encoded indices. This is consistent with the generator's existing `SIP(subIdx)` approach working for blocks 0-7.

### Required Fixes for WriteStablyNamedSubobj

Current implementation:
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

**Note:** The above assumes block 9's sub-object already exists (bNew=0). If bNew=1, additional fields (classGuid, hasPayload) are needed.

---

## §10 NetGUID Export Section (per-bunch gate dispatch)

> **Source:** IDA decompile, session 6b04c403 (2026-08-16). RVA-stable; runtime VAs are
> ASLR-dependent. This section owns the **export-section** read path (`ReceiveNetGUIDBunch`),
> which runs on each bunch *before* the content-block grammar in §3/§9. Wire-format owner doc:
> `wire/NetGUID_Exports_Wire_Format.md`.

### Function map

| RVA | Symbol | Size | Role |
|-----|--------|------|------|
| `0x427E810` | `sub_427E810` = `UPackageMapClient::ReceiveNetGUIDBunch` | `0x210` | **Export-section gate dispatcher.** Reads 1 gate bit; **bit=1 → `sub_427E120`** (name-registered table); **bit=0 → read `int32` count then `sub_42740F0` per entry** (simple path). Reached per bunch from the header path (`sub_4230D50` = `FInBunch` header; also `sub_3F34BA0`). |
| `0x427E120` | `sub_427E120` | `0x6ed` (445 insns, 21 callees) | **gate=1 branch** — the name-registered export table. Sole caller is `sub_427E810`. Reads `int32` count, then per entry: index (vtable[408]-SIP), optional `FString` name (`sub_1340770`), `int32` size, value-pair (`sub_42611E0`); registers into the package-map's SRW-protected hash tables. |
| `0x42740F0` | `UPackageMapClient::InternalLoadObject` | — | gate=0 per-entry parse (guid, flags, outer recursion, FString, checksum). |
| `0x14F6310` | `ReadPacketBit` | — | single-bit stream read (the gate bit + per-entry flag bits). |
| `0x14E84D0` | `FlagSetter` | — | failure path — sets the bunch error flag on a count/size/field over-cap. |

**`sub_427E810` callees (7):** `ReadPacketBit`, `sub_427E120` (bit=1), `sub_42740F0` (bit=0),
`sub_14E72C0`, `sub_1421C70` (log), `FlagSetter`, self.

**`sub_427E120` callees (21; key ones):** `sub_42611E0` (value-pair), `sub_1340770` (FString),
`ReadPacketBit`, `FlagSetter`, `sub_1421C70` (log), `sub_14E72C0`, `sub_6DFA830` (alloc), plus
table/hash helpers.

### Capture status — gate=1 never observed

`replay_data.bin` exercises **only the gate=0 branch** (`sub_42740F0` simple entries): every
real captured export section has gate bit `0` (see `wire/NetGUID_Exports_Wire_Format.md`). The
gate=1 branch `sub_427E120` is **never executed by the capture**; the grammar above is
IDA-derived only, with no byte-faithful oracle. The 2026-08-16 survey's "every NPC opens with
gate=1" reading was a `BunchFramingWalker` off-by-one framing artifact (fixed 2026-08-16) —
see `wire/NetGUID_Exports_Wire_Format.md` "Overturned claims" item 5.

> **Correction to a prior plan's IDA note:** an earlier draft listed `sub_425D910` (13-bit
> blob), `sub_168B8D0` (soft-object-path), and `sub_1505900` (SIP index<703) as `sub_427E120`
> callees. Verified against the live IDB (2026-08-16): **none of the three is a callee of
> `sub_427E120` or `sub_427E810`** — the real callee sets are as tabulated above
> (`sub_1505900` is a ~18-instruction utility with ~468 callers, unrelated to this path).



---

## §N ch3 Command Dispatch — live trace (2026-08-26)

Canonical owner of the live-trace findings and FName-resolution method: `ida/TRACE - ch3 Command Dispatch.md`.

| RVA | Symbol | Role |
|-----|--------|------|
| `0x34E4620` | `sub_34E4620` | ch3 command-dispatch function. **Property-replication command processor** (resolved command FNames are `StatRep*Proxy` / replicated-property names — see §6.1 of the TRACE doc). NOT the RPC dispatcher; `ClientRestart` (Possession) is on the separate RPC/ReceivedRPC path. |
| `0x34E47C0` | (array-init loop) | `mov [rdx+rax*4],0xFFFFFFFF` loop head — **NOT the command reader** (TRACE §9 ERRATA). Mid-instruction hazard at `0x34E47C2`. |
| `0x34E48C0` | (CMD loop head) | command-reader loop; `ecx` = command index; `r10 = [rbx] + ecx*24` (entry). Corrected CMD bp at `0x34E48CE`. |
| `0x34E48F7` | (hash-mix loop) | `mov eax,edx` inside the `0x9E3779B9` hash — `eax` is a **hash**, not a map id. Prior CMD bp here logged garbage (TRACE §9). |
| `0x150CFA0` | `FName::ToString` | FName → string (pool at RVA `0x0D5EDEC0`) |
| `0x3F33E80` | `sub_3F33E80` (`UActorChannel::ReceivedRPC`) | **RPC dispatcher** — reads RPC **FName** from bunch (`sub_1637EE0`), resolves `UFunction` via `sub_1741E70(Object, FName)`, invokes via `sub_44E4D20` (ProcessEvent). Called from `sub_3F2F820` (`ProcessContentBlock`) and `sub_3F444D0`. **This is where `ClientRestart` (Possession) is dispatched on ch3** (FName-based, not index-based). |
| `0x44E4D20` | `sub_44E4D20` | `ProcessEvent` (RPC/UFunction invocation) — called from `sub_3F33E80` |
| `0x1741E70` | `sub_1741E70` | `FindFunctionByName(Object, FName)` — RPC name→UFunction resolution in `sub_3F33E80` |
| `0x1637EE0` | `sub_1637EE0` | reads the RPC **FName** from the bunch into `v70` in `sub_3F33E80` |

Command-table entry stride **`0x18` (24 bytes)**; FName index candidate at `entry+0x00` (±`+0x08` — capture both); resolve offline via the `FNamePool` (`Blocks[]` at `pool+0x10`, `FNameEntry = Blocks[index>>16] + (index&0xFFFF)*2`). "map 0–6 + hit counts" from the prior mis-slotted run are unreliable (TRACE §4/§9). RPC path (`sub_3F33E80`) reads FName `v70` from `[rsp+0x48]` (corrected from `[rsp+0x50]`).
