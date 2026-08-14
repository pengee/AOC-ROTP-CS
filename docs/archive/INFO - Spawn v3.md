# PC Spawn V3 Content-Block Investigation

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> Prior block table (below) is partially wrong — it came from misaligned walkers. Verified:
>
> | Block | Start bit | Shape | Bits |
> |-------|-----------|-------|------|
> | 0–3 | 4011/4024/4037/4050 | `[0][0]` SIP(0) stubs (block 3 = SIP(63)) | 13 each |
> | 4 | 4063 | `[0][0]` SIP(1) stably=1 — no block SIP | 11 |
> | 5–8 | 4074/4087/4100/4113 | `[0][0]` SIP(0) stubs (block 8 = SIP(33)) | 13 each |
> | 9 | 4126 | `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` — no hasPayload, no block SIP | 140 |
> | 10 | 4266 | `[0][1]` + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload @4284..4372 | 106 |
> | 11+ | 4372 | capture-specific garbage/truncation — NOT authoritative | — |
>
> **Corrections:** block 8 is a `[0][0]` stub (NOT `[0][1]` 8-bit actor-root); block 9 is
> `[0][0]` full-GUID bNew=1 (NOT `[1][0]` subGuid=4873); block 10 is `[0][1]` actor-root
> SIP(88) (NOT `[1][1]` RepLayout 110-bit). The "GlobalGMCommands block 16" and
> "block 14 = 96-bit actor-root" claims have **no clean-capture support** — the 12-byte
> payload `DD 93 60...` exists in zero fixtures. Post-V3 tail analysis (below) refers to
> `captured_pc_replayout_tail.bin` — that tail is beyond the clean V3 parse (bit 4372) and
> remains HYPOTHESIS.

## Current State (2026-07-26)

The emulator's **generated** PC spawn path is the only active spawn source. It emits
16 V3 blocks (0–15), correct headers, correct bunch bit-length framing, and correct
`bHasPackageMapExports=1`. **`SerializeNewActor` succeeds** — channel 3 opens, the
client resolves `AoCPlayerControllerBP_C` (NetGUID 16777216, replicator created).

**LEGACY format (`[1][1]`) is verified correct.** `DecodeRepLayoutStream` reads
`ReadSerializeInt(handle, 37)` + `ReadSip(payloadBits)` matching the IDA-discovered
`sub_3F2DC60` (ReadPropertyChangeHeader). `WriteRepLayoutBlock` emits the same format.
MAX = 37 (PC schema handles 1–35, sentinel at 36, `ceil(log2(37)) = 6` bits). All 87/87
GameServer tests pass (actor-root decoder fixed, tests no longer expected to fail).

**Actor-root format (`[0][1]`) — FIXED.** `DecodeActorRootStream` now uses `ReadSip`
(not `ReadPackedUInt32`) for vtable[408] `ReadIntPacked` calls — see findings below.

### Key IDA finding — Two different virtual functions

| vtable offset | Index | Function | Signature |
|---|---|---|---|
| 0x188 (392) | 49 | `ReadSerializeBits` | `(this, data, numBits)` — bulk bit copy |
| 0x190 (400) | 50 | **`SerializeInt`** | `(this, &value, max)` — bounded int, `ceil(log2(max))` bits |
| 0x198 (408) | 51 | **`ReadIntPacked` (SIP)** | `(this, &value)` — first-bit continuation |

**LEGACY format** uses vtable[400] for handles and vtable[408] for payload sizes.
**Actor-root format** uses vtable[408] for both command indices and value sizes.

### Phase 2 bug — ReadPackedUInt32 vs ReadSip continuation flag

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

---

## V3 Content-Block Structure (from captured fixture)

The captured PC ActorOpen (`captured_pc_spawn_reassembled.bin`, 608 B) has **16 V3 content
blocks** (0–15) after SerializeNewActor. Block 16 (GlobalGMCommands, 524-bit payload,
truncated in the capture) was dropped — it is a GM/debug subobject not required for pawn
possession.

| # | Header | Bits | Content / Purpose |
|---|--------|------|-------------------|
| 0–2 | `[0][0]` | ~11 each | Empty dynamic sub-object, subGuid=0 |
| 3 | `[0][0]` | ~15 | Empty, subGuid=63, stable=0, dyn=0 |
| 4 | `[0][0]` | ~14 | Empty, subGuid=1, stable=1 |
| 5–7 | `[0][0]` | ~11 each | Empty placeholder |
| 8 | `[0][1]` | 18 | **Actor-root, 8 payload bits** — unknown content |
| 9 | `[1][0]` | ~24 | **Stably-named sub-object, subGuid=4873, stable=0** |
| 10 | `[1][1]` | 120 | **Actor-root WITH layout, 110-bit payload** — contains 6 nested inner sub-objects; possession field commands in inner[4] |
| 11 | `[1][1]` | 11 | Actor-root, 1-bit payload |
| 12–13 | `[0][0]` | ~11 each | Empty placeholder |
| 14 | `[0][1]` | 106 | **Actor-root, 96 payload bits** — unknown content |
| 15 | `[0][0]` | ~11 | Empty placeholder |

### Block 16 — GlobalGMCommands (CAPTURE ONLY)

In the captured PC spawn, block 16 is a `[0][0]` dynamic sub-object for GlobalGMCommands (`/Script/GameSystemsPlugin.GlobalGMCommands`):
| Field | Value |
|-------|-------|
| subGuid | 48 (SIP) |
| classObjId | 12928 (0x3280) |
| hasPayload | 1 |
| numPayloadBits | 524 |

Our generator drops block 16 entirely. If the client later errors on `ClientOpenCraftingStationUI`, GlobalGMCommands must be readded.

### Block 10 Inner Structure (6 nested blocks, 110 bits total)

| Pos | Header | Description |
|-----|--------|-------------|
| 0 | `[1][0]` | Stably-named, subGuid=1, stable=0 |
| 1–2 | `[0][0]` | Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=0 |
| 3 | `[0][0]` | Dynamic, subGuid=64, stable=1, dyn=1, classObjId=0, hasPayload=0 |
| 4 | `[0][0]` | **Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=1** — the possession carrier |
| 5 | `[0][0]` | Dynamic, subGuid=103731451, stable=0, dyn=0, hasPayload=0 |

Inner block 4 format:
```
[bhr=0][bca=0][SIP(0)][stable=0][dyn=0][hasPayload=1][SIP(payloadSize)][possession field commands...]
```

Possession commands inside inner[4] use the AOC-intrepid field-loop format:
```
SI(handle,4096) + 1bit + SIP(field_idx) + SIP(sub_size) + raw_value + SIP(0)
```
For handles 45 (ClientRestart), 173 (CIC), 13 (PlayerState link).

---

## Actor-root format — dual encoding (flag-bit selected)

**Key finding (2026-07-26):** The `[0][1]` actor-root payload uses a 1-bit flag at
position 0 to select between two encoding formats:

### Flag=0 — Compact format (block 8)

```
[flag=0][SerializeInt(handle, MAX=37)]×N [terminator=0]
```

No SIP value-size prefix — value sizes are determined by property type. Block 8
(8 bits) decodes as: flag=0, handle 4 (`bTearOff`=Bool), Bool value=0. All 8 bits
consumed.

### Flag=1 — Full SIP command-tree format (block 14)

```
[flag=1][ReadSip(terminator)] [optional 4-byte raw int32]
loop:
  [ReadSip(cmdPlus1)] [ReadSip(valueBits)] [value data]
  terminator when cmdPlus1 == 0
```

Block 14 (96 bits) decodes as: flag=1, cmdPlus1=119 (cmdIndex=118), valBits=50,
50 bits of value data, remainder consumed by terminator. cmdIndex=118 is a
subobject/component in the class command table (not a root property — PC has only
35 root properties; the runtime table extends to 506+ entries).

### Known Unknowns (payload content)

1. **Block 8** — flag=0 compact format: handle 4 (`bTearOff`=false). Confirmed.
2. **Block 9** — ~0 payload bits, subGuid=4873. What component or subsystem?
3. **Block 11** — 1-bit payload. Trivial but load-bearing.
4. **Block 14** — flag=1 SIP format: cmdIndex=118. Maps to which subobject/component?
   Requires schema component definitions for index resolution.

---

## Key files

### Markdown docs

| File | What it covers |
|------|----------------|
| `docs/AOC-GAME-PACKET-STRUCTURE.md` | Authoritative packet/frame structure (outer header, bunches, trailer) |
| `docs/INFO-pc-possession-wire-format.md` | V3 header format, HandleMax=4096, AOC-intrepid field-loop encoding reference |
| `docs/HANDOFF-pc-spawn-v3-investigation.md` | THIS FILE — V3 block structure and divergence investigation |

### C# source files (Aoc.GameServer)

| File | Key contents |
|------|--------------|
| `Protocol/Emit/PcV3BlockGenerator.cs` | 16-block V3 content-block generator with correct headers (blocks 0–15) |
| `Protocol/Emit/ActorBuilder.cs` | V3 block writers, SIP/SI encoding, content-block helpers |
| `Protocol/Emit/SpawnEmitters.cs` | Per-class spawn builders (PC/Pawn/PlayerState export builders) |
| `Protocol/Emit/PlayerPawnSplicer.cs` | Session G sequence assembly (generated default) |
| `Protocol/Emit/PossessionBunch.cs` | Standalone possession bunch (AOC-intrepid field encoding) |
| `Protocol/Emit/PropertyEmitter.cs` | Delta bunch builder for Phase B (SIP handles + payloads) |
| `Protocol/Emit/V3BlockSplicer.cs` | Captured V3 extraction/GUID substitution (retained for diagnostics) |
| `Protocol/Emit/NameUpdateBunch.cs` | Name update bunch builder |
| `Net/NativeConnectSequencer.cs` | Spawn dispatch on handshake, arrival probes |
| `Wire/IntrepidNetGuid.cs` | 128-bit FIntrepidNetworkGUID reader/writer |
| `Wire/NmtBuilder.cs` | NMT control bunch builders (NetGuidAssign, etc.) |
| `Wire/PackageMapExporter.cs` | Export section writer for PackageMap |

### Binary fixtures (captured)

| File (short name) | Full path | Size | Description |
|-------------------|-----------|------|-------------|
| `captured_pc_spawn_reassembled.bin` | `src/protocol/tools/` | 608B | **Full PC ActorOpen** — export + SNA + 16 V3 blocks. THE authoritative reference |
| `captured_pc_tail_bytes.bin` | `src/protocol/tools/` | 106B | Last 2 V3 blocks extracted from the PC spawn (standalone possession tail) |

Test copies at `src/Aoc.GameServer.Tests/Resources/`. Server copies at `src/Aoc.Server/Resources/`.

### Python decoder tools (AOC-ROTP)

| File | Purpose |
|------|---------|
| `src/protocol/tools/decode_pc_spawn_v3.py` | V3 block decoder — parse export, SNA, V3 block stream |
| `src/protocol/tools/phase1_parser.py` | Core parser library — bit-level reader, V3 block variants, SIP/SI readers |
| `src/protocol/tools/map_pc_v3_blocks.py` | Oracle decoder (PROVEN MIS-PARSE — self-consumption mismatches) |
| `src/protocol/tools/decode_tail_v3.py` | Captured tail decode |
| `src/protocol/tools/extract_pc_tail.py` | Extracts tail bytes from captured PC ActorOpen |
| `src/protocol/tools/substitute_pc_tail_guids.py` | Python GUID substitution for tail |
| `src/protocol/tools/walk_pkt22.py` | Packet 22 content walker (the PC spawn packet) |

### Client logs

| File | What it shows |
|------|---------------|
| `ClientLogs/AOC.log` | Full client log — `SerializeNewActor` success, `ContentBlockFail`, channel teardown |
| `ClientLogs/aoc_spawn_dump.txt` | Raw bytes of all spawn bunches sent by our server |
| `ClientLogs/pcspawn_structdiff.txt` | Byte-level diff of built payload vs captured fixture (diverges at payload byte 516) |
| `ClientLogs/tail_v3_decode.txt` | Oracle V3 decode showing self-consumption mismatches |

### C++ reference

| File | Purpose |
|------|---------|
| `AOC-ROTP/src/net/pc_emitter.cpp` | C++ possession emit (AOC-intrepid encoding reference) |
| `AOC-ROTP/src/protocol/emit/property_update_bunch_builder.cpp` | C++ V3 block builder |
| `UE 5.6 DataChannel.cpp` | **TARGET:** `ReadContentBlockHeader`, `ReadContentBlockPayload` |
| `UE 5.6 RepLayout.cpp` | **TARGET:** `ReceiveProperties`, `FNetFieldExportGroup` handle+payload framing |

### Tests

| File | What it tests |
|------|---------------|
| `src/Aoc.GameServer.Tests/ActorBuilderTests.cs` | PC spawn, PossessionBunch wiring, PlayerPawnSplicer assembly |
| `src/Aoc.GameServer.Tests/SpawnWireTailDecodeTests.cs` | Captured tail decode, V3 block parsing, GUID substitution |
| `src/Aoc.GameServer.Tests/ActorStateTests.cs` | Dirty flag tracking, enum/FGuid, serialization for delta updates |
| `src/Aoc.GameServer.Tests/WorldSimTests.cs` | World simulation events |

---

## Error Chain Cascade — `ContentBlockHeaderObjFail`

**Key finding (2026-07-29):** The `ContentBlockHeaderObjFail` error is a **secondary/cascade error**, NOT the root cause.

### Error chain (confirmed via IDA + AOC.log + x64dbg):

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

### What this means for the fix:

The Post-V3 tail (107 bytes in capture, starting immediately after the V3 block stream) contains handle-value pairs for the PC's legacy RepLayout. The captured tail begins with handle 192 (`ClientOpenCraftingStationUI`). Our generator writes handle 14 (`PlayerState`) in the wrong location (inside a `[0][1]` V3 block instead of as raw tail data after the V3 stream).

**Structural problems to fix:**

1. **Block 16**: capture has `[0][0]` GlobalGMCommands dynamic sub-object (classObjId=12928, subGuid=48, 524-bit payload, needs 4th export entry). Our generator emits `[0][1]` actor-root with Post-V3 data instead.

2. **Post-V3 tail location**: captured data has Post-V3 RepLayout as raw trailing bits AFTER the V3 block stream (107 bytes, starts at total offset 4521 bits). Our generator wraps the Post-V3 data inside a `[0][1]` V3 block (block 16), making it inaccessible to the Post-V3 handle loop at `sub_3F2F820`.

3. **Handle encoding MAX**: our generator hardcodes `WriteSerializeInt(handle, 37)` (6-bit max) but the actual handle encoding depends on the chunk state: `max = *chunk + 1 + chunk[10]`. For the first chunk with startHandle=0 and ~192 handles, max=193 → 8-bit encoding. Handle 14 with max=193 encodes to `01110000` (8 bits: value 14 = bits 1+2+4, mask runs to 128, 128+14=142<193, mask=256, 256+14=270>=193, stop). Handle 192 encodes to `00000011 1` (9 bits? depends on max and early-exit).

## `FBitWriter::SerializeInt` (sub_14F55E0) — Bit Encoding CONFIRMED (2026-07-29)

The handle encoding used by `SerializeInt` (vtable[0x190]) is **LSB-first, with early-exit**:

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

**Key property:** The loop exits early when `mask + writtenValue >= max`. For **small values**, fewer bits are written than `ceil(log2(max))`:
- Value 14 with max=37: writes only 5 bits (not 6) — bits for 2+4+8=14, mask=16, written=14, 16+14=30 < 37, continue; mask=32, 32+14=46 >= 37 → stop
- Value 36 with max=37: writes 6 bits (all used)

**Reader side** (`FNetBitReader::ReadInt` at vtable[0x190]) must use the same early-exit logic — it cannot simply read `ceil(log2(max))` bits blindly. The reader reconstructs the value by reading bits until `accumulated + next_mask_value >= max`.

## `ReadPropertyChangeHeader` (sub_3F2DC60) — Format CONFIRMED

IDA decompiler orphan comment:
```
ReadPropertyChangeHeader: [SerializeInt(handle, MAX)] [SIP(NumPayloadBits)] [value]
\--- ALWAYS LEGACY format with SIP prefix between handle and value
```

Two code paths:
| Path | Condition | Handle encoding MAX | Lookup method |
|------|-----------|-------------------|---------------|
| AOC/GamePlugin | `(a1->72)->240 & 1` set | `ReadInt(reader, &handle, max(2, num_properties))` — max = max(2, property count) | Hash table `v28[v23 & (v8[50] - 1)]` |
| Standard UE5 | flag NOT set | `ReadInt(reader, &handle, *chunk + 1 + chunk[10])` where chunk[0]=startHandle, chunk[10]=numHandles | Linked-list chunk walk: compare `chunk.startHandle <= handle < chunk.startHandle + chunk.numHandles` |

Both paths converge at the same `SIP(NumPayloadBits)` read via vtable[0x198], then `sub_14F5CB0` creates a sub-reader for the value.

**Implication:** The MAX for handle encoding is NOT a constant 37. It depends on the chunk state that is active for the current RepLayout. The linked list walk through chunks gives each chunk its own `*a3 + 1 + a3[10]` max. For the PC's first chunk with startHandle=0 and numHandles≈192, max=193 → 8-bit handle encoding (handle 192 = `0xC0`).

## SIP vs SerializeIntPacked — Encoding Mismatch Analysis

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

## Plan (POST-FIX)

1. **Live re-test** — verify no `ContentBlockFail`, Pawn/PlayerState dequeue, possession.
2. **If divergence persists** — read UE 5.6 `DataChannel.cpp` (`ReadContentBlockHeader`,
   `ReadContentBlockPayload`) + `RepLayout.cpp` (`ReceiveProperties`, `FNetFieldExportGroup`)
   for ground-truth grammar. Write a byte-faithful decoder that re-parses
   `captured_pc_spawn_reassembled.bin` with **zero** consume-mismatches.
3. **If byte-exact match achieved** — validate by diffing regenerated output against the
   capture (target: **0 differing bits** in 4011→block-15-end, with only intentional
   deltas being remapped Pawn/PlayerState GUIDs).

---

## What is NOT done yet

- **Pawn and PlayerState spawn bunches** — generated, but spawning is not exercised until PC
  `ContentBlockFail` is resolved. These use `SpawnEmitters.BuildPawnSpawn` /
  `BuildPlayerStateSpawn` with correct export + SNA structure.
- **Phase B (delta updates)** — `ActorState` + `PropertyEmitter` implemented, per-channel
  flush policy active (reliable channels emit, unreliable discard). Not yet tested end-to-end.

---

## IDA Property Parser Analysis (2026-07-25)

### Vtable dispatch (verified in IDA)

The two content-block formats map to two different virtual functions:

| vtable offset | Index | Function | Signature | Used for |
|---|---|---|---|---|
| `0x188` (392) | 49 | `ReadSerializeBits` | `(this, data, numBits)` — bulk bit copy | Sub-reader creation |
| `0x190` (400) | 50 | **`SerializeInt`** | `(this, &value, max)` — bounded int | LEGACY handles (vtable[400]) |
| `0x198` (408) | 51 | **`ReadIntPacked` (SIP)** | `(this, &value)` — first-bit continuation | LEGACY payload sizes AND actor-root cmd/values (vtable[408]) |

`vtable[408]` is SIP (same as `ReadSip`/`WriteSip` in C#). `vtable[400]` is
`SerializeInt` (same as `ReadSerializeInt`/`WriteSerializeInt`). They are separate
virtual functions with different call signatures — not different encodings of the
same function.

### Target functions

| Address | Symbol | Role |
|---------|--------|------|
| `0x3F2A2A0` | UActorChannel::ProcessBunch | Main bunch processing loop |
| `0x3F2DA40` | ReadContentBlockPayload | Reads content block payload: bIsChannelActor=1 → 0-bit sub-reader; =0 → SIP(NumPayloadBits) + sub-reader |
| `0x3F2C340` | ReadContentBlockHeader | Reads 2-bit header (bHasRepLayout, bIsChannelActor) + dispatches sub-object GUIDs |
| `0x3F2DC60` | ReadPropertyChangeHeader | Reads `[SI(handle,MAX)][SIP(NumPayloadBits)][value]` for one property |
| `0x3F2F820` | ProcessContentBlock | Creates sub-reader from parent data, loops calling ReadPropertyChangeHeader until done (or sub_44E4A40 for actor-root) |
| `0x44E4A40` | ActorRootPreInit | Actor-root pre-processor: reads 1 flag bit, forks to stock or AOC path |
| `0x44E5420` | ActorRootAoc | AOC-custom actor-root handler: reads 1 bit + SIP, calls sub_44E55B0 |
| `0x44E55B0` | ActorRootProcess | Recursive actor-root: `[SIP(cmdIndex+1)] [SIP(valueBits)] [value]` — terminator=0 |

### LEGACY format is unconditional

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

### Actor-root (`[0][1]`) format — dual encoding, flag-bit selected

**Key finding (2026-07-26):** The `[0][1]` actor-root payload has a 1-bit flag at position 0
that selects between two encoding formats:

1. **Flag=0 — Compact `SerializeInt` format (used by block 8):**
   ```
   [flag=0]
   loop:
     handle = ReadSerializeInt(reader, 37)    // 6-bit handle
     if handle == 0: break                     // terminator
     read value with type-determined size      // no SIP prefix
   ```
   Block 8 (8 bits): flag=0, handle=4 (`bTearOff`), Bool=0. All 8 bits consumed.

2. **Flag=1 — Full SIP command-tree format (used by block 14):**
   ```
   [flag=1]
   ReadIntPacked(terminator)                  // lower 16 bits = terminator counter
   [optional: 4-byte raw int32 from byte buffer]
   loop:
     cmdPlus1 = ReadIntPacked(reader)          // vtable[408]
     if cmdPlus1 == 0: break                   // terminator
     valueBits = ReadIntPacked(reader)         // vtable[408]
     read valueBits of value data              // recursive processing
   ```
   Block 14 (96 bits): flag=1, SIP terminator=119, cmdPlus1=119 (cmdIndex=118),
   valBits=50, 50 bits nested command data. cmdIndex > 35 indicates this is a
   subobject/component in the class command table.

The actor-root property stream is processed by `sub_44E55B0` (called via `sub_44E4A40`/`sub_44E5420`
in the `a4=1` branch of `sub_3F2F820`). Its format reads **vtable[408] (ReadIntPacked/SIP)** for both
command selection and value sizes:

```
// sub_44E55B0 main loop (IDA confirmed):
while (true) {
    cmdIndexPlus1 = ReadIntPacked(reader);      // vtable[408] — SIP!
    if (cmdIndexPlus1 == 0) break;               // terminator
    cmdIndex = cmdIndexPlus1 - 1;                // 0-based command index
    valueBits = ReadIntPacked(reader);           // vtable[408] — SIP!
    // sub_14F3CC0: create sub-reader spanning valueBits
    // process sub-commands recursively via sub_44E55B0
}
```

Key differences from `[1][1]` RepLayout format:
| Aspect | Actor-root `[0][1]` | RepLayout `[1][1]` |
|--------|--------------------|--------------------|
| Command selection | `SIP(cmdIndex+1)` (variable-length, terminator=0) | `SerializeInt(handle, MAX)` (fixed-width, sentinel=MAX) |
| Termination | `SIP(0)` sentinel (value 0) | Sentinel handle (handle == MAX) |
| Value bits | `SIP(valueBits)` prefix via vtable[408] | `SIP(NumPayloadBits)` prefix via vtable[408] |
| Recursive nesting | Yes (handles nested sub-commands) | No (flat property handles) |

### Fast-path: sub_44E5420 vs normal-path: sub_44E4A40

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

Functions:
| Address | Symbol | Role |
|---------|--------|------|
| `0x44E4A40` | ActorRootPreInit | Reads 1 flag bit, forks to AOC or stock path |
| `0x44E5420` | ActorRootAoc | AOC-custom path: reads 1 flag bit then calls sub_44E55B0 |
| `0x44E55B0` | ActorRootProcess | Recursive: `[SIP(cmdIndex+1)] [SIP(valueBits)] [value]`, terminator=0 |

### Block dispatch in ProcessBunch

```
while (reader.HasData && !reader.IsError)
{
    sub_161FEC0(subReaderBuf, reader.Data, 0, 0);  // init sub-reader
    bool hasPayload = false;                        // written to &PerformanceCount
    replicator = ReadContentBlockPayload(a1, reader, subReaderBuf, &hasPayload);
    
    if (reader.IsError) break;
    
    if (hasPayload)
    {
        // Process the sub-reader
        FReplicator rep = GetReplicator(replicator);
        ProcessContentBlock(rep, subReaderBuf, &flags, isActorRoot, &resultFlags);
    }
}
```

| Block type | ReadContentBlockPayload | Sub-reader has bits? | Processed by |
|-----------|------------------------|----------------------|--------------|
| `[0][1]` actor-root | Returns 0-bit sub-reader | No (caller reads from parent) | `sub_3F2F820` `a4=1` → `sub_44E4A40` → `sub_44E55B0` |
| `[1][1]` sub-object | Reads SIP(NumPayloadBits) | Yes, NumPayloadBits-wide | `sub_3F2F820` with `a4=0` |
| `[1][0]` stably-named | No payload | No | Not processed |
| `[0][0]` dynamic | Reads SIP(NumPayloadBits) | Yes | Not processed (header-only in capture) |

### How sub_3F2F820 processes properties

```
if (a4 == 1):  // actor-root [0][1]
    // Pre-process via sub_44E4A40 which reads:
    //   1 flag bit + delegates to sub_44E5420 (AOC) or stock path
    //   sub_44E55B0 reads SIP(cmdIndex+1) + SIP(valueBits) + value (terminator=0)
    sub_44E4A40(...)
    // After pre-processing, continues to property loop below

// Common path for both [0][1] and [1][1] blocks:
1. Initialize sub-reader v94 from input reader's backing data
2. Get CmdTable (hash table from RepLayout + class)
3. Get ChangelistData (extra replication info)
4. Loop:
   a. Call ReadPropertyChangeHeader(reader, CmdTable, ChangelistData, &cmdInfo, subReader)
   b. If returns 0 → no more properties → break
   c. If cmdInfo == 0 → read error → continue
   d. Parse cmdInfo:
      - bit 0 set → dynamic property → handle via sub_3F33E80
      - bit 0 clear → stably-named → handle via sub_44E4620
   e. If property was applied successfully, store in change list
5. Return
```

### Verified-correct C# format

Both `V3PayloadDecoder.DecodeRepLayoutStream` and `PcV3BlockGenerator.WriteRepLayoutBlock`
now match the IDA ground truth (`sub_3F2DC60`):

```
[WriteSerializeInt(handle, 37)]    // MAX = 37 (PC schema handles 1-35, sentinel 36)
[WriteSip(numPayloadBits)]         // SIP prefix matching vtable[408]
[numPayloadBits bits of value]     // value data
```

MAX = 37 confirmed from IDA: the sentinel is when `handle == MAX` (value 36 is the
terminator, handles are 1-35). This is NOT ~139 as earlier hypothesized.
