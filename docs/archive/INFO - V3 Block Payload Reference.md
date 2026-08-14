## Complete V3 Block Payload Reference

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The following blocks were previously decoded from **misaligned walkers** and are now superseded:
>
> | Block | Verified (bit-walk) | Old claim (WRONG) |
> |-------|--------------------|-------------------|
> | 8 @4113 | `[0][0]` SIP(33) stably=0 bNew=0 hasPayload=0 (13b) | `[0][1]` actor-root 8-bit `0x08` bTearOff |
> | 9 @4126 | `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` (140b, no hasPayload, no block SIP) | `[1][0]` subGuid=4873 |
> | 10 @4266 | `[0][1]` + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload @4284..4372 (106b) | `[1][1]` RepLayout 110-bit |
> | 11 @4372 | `[1][0]` GUID junk, capture-specific garbage/truncation — NOT authoritative | `[1][1]` bool init 1 bit |
> | 12-14 @4505/4518/4531 | `[0][0]` stubs | 12-13 stubs, 14 = `[0][1]` SIP(96) |
> | 15 @4544 | `[0][1]` SIP(27) + 27-bit payload | — |
> | 16 @4581 | `[0][0]` stub | GlobalGMCommands `[0][0]` 524-bit |
> | 17 @4594 | `[1][1]` SIP(14180) — bogus, exceeds capture | — |
>
> **Key corrections:**
> - Block 10 is a `[0][1]` actor-root (NOT `[1][1]`). SIP(88) spans 16 bits (0xB1, 0x00);
>   payload = 88 bits @4284..4372 (bytes: `00 00 00 04 ee 9e 04 03 00 00 80`).
> - The "block 14" 96-bit payload `DD 93 60 00 00 00 B0 82 68 91 20 00` exists in **zero
>   capture fixtures** — it was fabricated from the old misaligned walker.
> - The "GlobalGMCommands block 16" claim is **not in the clean capture region** (block 16 is
>   a `[0][0]` stub in the bit walk; the 524-bit sub-object appears only in truncated tail
>   interpretation) — HYPOTHESIS, not confirmed.
> - No block-level SIP exists in any verified block (0–10), including stably=1 (block 4, 11b).
>
> Blocks 0–7 verified: `[0][0]` stubs (13b each; block 4 = SIP(1) stably=1, 11b). Block 3 subIdx=63.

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
| **Size** | ~14 bits |
| **Maps to** | Dynamic sub-object, subGuid=1, stable=1 (stably-named) |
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

### Block 8 — Actor-root [0][1]
| Field | Value |
|-------|-------|
| Header | `[0][1]` |
| payloadBits | 8 |
| **Raw bytes** | `0x08` |
| **Decode** | flag=0, handle=4 (`bTearOff`), Bool=0 |
| **Maps to** | `bTearOff=false` on the PlayerController |
| **Generator** | ✅ Emitting 8-bit payload `0x08` (verbatim from capture) |

### Block 9 — Stably-named sub-object [1][0]
| Field | Value |
|-------|-------|
| Header | `[1][0]` |
| subGuid | 4873 (SIP) |
| bStablyNamed | 0 |
| **Size** | ~24 bits |
| **Maps to** | Stably-named sub-object, subGuid=4873, stable=false. Component/subsystem reference. |
| **Generator** | ✅ Emitting subGuid=4873, stably=false |

### Block 10 — RepLayout [1][1]
| Field | Value |
|-------|-------|
| Header | `[1][1]` |
| payloadBits | 110 (capture) / 22 (generator) |
| **Capture decodes to:** | |
| └─ Handle 9 | `AttachmentReplication` = empty ByteArray |
| └─ Handle 16 | `TargetViewRotation` = CustomDelta (88 bits of data) |
| **Generator decodes to:** | |
| └─ Handle 9 | `AttachmentReplication` = empty ByteArray |
| └─ *(no handle 16)* | *(missing)* |
| **Maps to** | RepLayout with AttachmentReplication + TargetViewRotation (CustomDelta) |
| **Generator** | ⚠️ **DIVERGENCE** — missing handle 16 (`TargetViewRotation` CustomDelta). Generator emits 22 bits, capture has 110 bits. |

#### Block 10 Inner Structure (nested sub-objects within 110-bit payload)
| Nested Pos | Header | Description |
|------------|--------|-------------|
| 0 | `[1][0]` | Stably-named, subGuid=1, stable=0 |
| 1-2 | `[0][0]` | Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=0 |
| 3 | `[0][0]` | Dynamic, subGuid=64, stable=1, dyn=1, classObjId=0, hasPayload=0 |
| 4 | `[0][0]` | **Dynamic, subGuid=0, hasPayload=1** — possession carrier |
| 5 | `[0][0]` | Dynamic, subGuid=103731451, stable=0, dyn=0, hasPayload=0 |

#### Inner Block 4 — Possession field commands (AOC-intrepid format)
| Command | Handle | Field Index | Value | Maps to |
|---------|--------|-------------|-------|---------|
| ClientRestart | 45 | 1 | 128-bit Pawn GUID + 8-bit ExportFlags=0 | RPC to possess the pawn |
| CIC | 173 | 1 | zero-length (no params) | ClientInitializeCharacter |
| PlayerState-link | 13 | 1 | 128-bit PlayerState GUID | Links PC.PlayerState property |

### Block 11 — Boolean init [1][1]
| Field | Value |
|-------|-------|
| Header | `[1][1]` |
| payloadBits | 1 |
| **Value** | 0 (1 bit) |
| **Maps to** | Single-bit boolean init (load-bearing but trivial) |
| **Generator** | ✅ Emitting 1 bit = 0 |

### Block 12
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Emitting subIdx=0 |

### Block 13
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Emitting subIdx=0 |

### Block 14 — Actor-root [0][1]
| Field | Value |
|-------|-------|
| Header | `[0][1]` |
| payloadBits | 96 |
| **Raw bytes** | `DD 93 60 00 00 00 B0 82 68 91 20 00` |
| **Decode (flag=1, SIP cmd-tree):** | |
| └─ flag | 1 |
| └─ SIP terminator | 119 |
| └─ cmdPlus1 | 119 → cmdIndex=118 |
| └─ valBits | 50 |
| └─ 50 bits value data | nested command data |
| └─ SIP(0) | terminator |
| **Maps to** | cmdIndex=118 → subobject/component (not in root properties). Class command table extends to 506+ entries. |
| **Generator** | ⚠️ **DIVERGENCE** — emitting verbatim capture bytes. Should dynamically generate cmdIndex=118 with proper content. |

### Block 15
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subIdx | 0 (SIP) |
| bStablyNamed | 0 |
| bNew | 0 |
| hasPayload | 0 |
| **Size** | ~11 bits |
| **Maps to** | Empty dynamic sub-object placeholder |
| **Generator** | ✅ Emitting subIdx=0 |

### Block 16 — GlobalGMCommands (CAPTURE ONLY — generator incorrectly emits Post-V3 wrapping here)
| Field | Value |
|-------|-------|
| Header | `[0][0]` |
| subGuid | 48 (SIP) |
| bStablyNamed | 0 |
| bNew | 1 (isDynamic=1) |
| classObjId | 12928 (0x3280) |
| hasPayload | 1 |
| numPayloadBits | 524 |
| **Maps to** | `/Script/GameSystemsPlugin.GlobalGMCommands` dynamic sub-object |
| **Generator** | ❌ **WRONG STRUCTURE** — emits `[0][1]` actor-root wrapping Post-V3 RepLayout instead of the `[0][0]` dynamic sub-object. The 524-bit payload would contain the GlobalGMCommands replication data (including `ClientOpenCraftingStationUI` RPC). Additionally, Post-V3 tail data belongs AFTER the V3 stream, not inside a block. |

---

### Post-V3 RepLayout (after V3 block stream, NOT inside a V3 block)

**Format** (confirmed by IDA `sub_3F2DC60` = `ReadPropertyChangeHeader`):
```
[SerializeInt(handle, MAX)] [SIP(NumPayloadBits)] [value]
— ALWAYS LEGACY format with SIP prefix between handle and value
```

**Handle encoding** (`FBitWriter::SerializeInt` at sub_14F55E0, vtable[0x190]):
- LSB-first bit writing
- Number of bits VARIES: loop continues while `mask + writtenValue < max`
- For small values relative to max, fewer bits are written than `ceil(log2(max))`
- Example: handle=14 with max=193 → 8 bits (ceil(log2(193))=8). Bits: 0,1,1,1,0,0,0,0 (value 14 in 8-bit LSB). Loop: mask runs 1→2→4→8→16→32→64→128→256, stops because 256+14=270≥193.
- Example: handle=14 with max=37 → 5 bits. Loop: mask 1→2→4→8→16→32, stops because 32+14=46≥37.

**MAX context** — NOT a constant 37, depends on chunk state:
- `max = *chunk + 1 + chunk[10]` where `chunk[0]` = startHandle, `chunk[10]` = numHandles in this chunk
- First chunk for PC: startHandle=0, ~192 handles → max=193 → 8-bit encoding
- Standard UE5 path walks a linked list of chunks (`v8 = (_DWORD *)*((_QWORD *)v8 + 1)`), comparing `chunk.startHandle <= handle < chunk.startHandle + chunk.numHandles`
- AOC-custom path uses hash table lookup and max = `max(2, num_properties)` from the property count

Decoded from `captured_pc_replayout_tail.bin` (107 bytes / 856 bits):

| Handle | Property | Payload Bits | Notes |
|--------|----------|-------------|-------|
| 192 (0xC0) | `ClientOpenCraftingStationUI` | SIP-prefixed | First handle in the tail. An RPC, not a regular property. Encoded with max≈193 → 8-bit handle. |
| ...more handles... | (not yet decoded) | ... | The 107-byte tail contains multiple handle-value pairs |

**Generator emits:** ❌ **STRUCTURALLY WRONG** in TWO ways:
1. **Location**: Post-V3 data is wrapped inside a `[0][1]` V3 block (block 16) instead of sitting as raw tail after the V3 stream. The Post-V3 handle loop at `sub_3F2F820` never sees it.
2. **Content**: emits handle 14 (PlayerState NetGUID) hardcoded with `WriteSerializeInt(14, 37)`. The captured tail starts with handle 192 (`ClientOpenCraftingStationUI` RPC) encoded with max≠37.

**ROOT CAUSE of `ContentBlockHeaderObjFail`:** Because the Post-V3 data is inside a `[0][1]` block, it's consumed by the actor-root parser (not the Post-V3 loop). The Post-V3 loop reads whatever buffer padding follows the V3 end marker. The remnant bits mis-decode as handle 192, `ReadFieldHeaderAndPayload` for `ClientOpenCraftingStationUI` fails on the garbled payload → bunch error → next `ReadContentBlockHeader` detects error → `ContentBlockHeaderObjFail` (cascade).

---

## Summary of Divergences

| Block | Status | What's Missing |
|-------|--------|----------------|
| 10 | ⚠️ Handle 9 OK, missing handle 16 | `TargetViewRotation` (CustomDelta, 88 bits) |
| 14 | ⚠️ Hardcoded capture bytes | cmdIndex=118 should be dynamically generated from schema |
| Post-V3 tail | ❌ **WRONG** | Emits handle 14 (PlayerState) but captured tail starts with handle 192 (`ClientOpenCraftingStationUI`). Entire tail structure mismatched. |

## IDA-Confirmed Function Names

| Address | Symbol | Role |
|---------|--------|------|
| `0x3F2C340` | `UActorChannel::ReadContentBlockHeader` | Reads V3 block headers: `[bit:isBlock][bit:isChannelActor]` + NetGUID for sub-objects |
| `0x3F2DC60` | `ReadPropertyChangeHeader` | **CONFIRMED.** Reads `[SerializeInt(handle,MAX)][SIP(NumPayloadBits)][value]` for each field in Post-V3 RepLayout |
| `0x3F2F820` | `ProcessContentBlock` | Dispatches content block processing — actor-root vs sub-object |
| `0xBEDC60` | `Function B` — Post-V3 handle loop | Calls `ReadPropertyChangeHeader` in a loop until sentinel handle. Handle 192 decoded first in captured tail. |