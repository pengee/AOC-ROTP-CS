# AoC Game Packet Structure (authoritative)

> Derived from the committed, client-verified C# wire code: `GamePacketBuilder.cs`,
> `GamePacketParser.cs`, `Ue5BitReader.cs`, and `phase1_parser.py` (`parse_bunch_header`).
> This is the layout the real `AOCClient.exe` accepts. It is **not encrypted** — the
> emulator implements no AES-GCM / NMT crypto (see `AGENTS.md`).

Bit numbering: LSB-first within each field, stream bit 0 = first bit of the first byte.
Ranges below are start-inclusive. All multi-bit integers are written LSB-first.

## Overview

```
[ Outer Header       38 bits  ]  unencrypted, always present
[ FNetPacketNotify   32 + 32*historyWords bits ]  unencrypted
[ AoC Custom Field   48 bits (6 bytes) ]  S>C only, present only if captured
[ PacketInfo         12 bits ]  hasPktInfo(1) + jitter(10) + hasFrameTime(1)
[ Bunches            variable ]  one or more FInBunch streams
[ AoC Sentinel 1 bit ]  written BEFORE UE5 termination
[ UE5 Termination 1 bit ]  via StripTermination / AddTermination
```

The outer header, packet-notify, custom field, and PacketInfo are all **unencrypted**.
There is no 11-bit encrypted-header boundary. (A submitted external diagram claiming an
11-bit unencrypted header + 12-bit seq + encryption from bit 11 was reviewed and
discarded — it describes a different, encrypted UE5 setup and does not match AoC.)

## Section 1 — Outer Header (38 bits, unencrypted)

| Field            | Bits  | Width | Notes |
|------------------|-------|-------|-------|
| Magic            | 0–31  | 32    | `0x500c7696` (`GamePacketBuilder.WriteOuterHeader`) |
| SessionId        | 32–33 | 2     | |
| ClientId         | 34–36 | 3     | |
| HandshakeBit     | 37    | 1     | 1 = StatelessConnect handshake packet; 0 = game data |

If `HandshakeBit == 1`, the rest of the packet is handshake framing (handled by the
connect layer, not `GamePacketParser`). Game-data packets continue below.

## Section 2 — FNetPacketNotify (32 + 32·H bits, unencrypted)

Packed header word (32 bits):

```
packed = (seq & 0x3FFF) << 18
       | (ackedSeq & 0x3FFF) << 4
       | (historyWordCount - 1) & 0x0F
```

| Field            | Width | Notes |
|------------------|-------|-------|
| Seq              | 14    | outgoing sequence (`SeqMask = 0x3FFF`) |
| AckedSeq         | 14    | acknowledged incoming sequence |
| HistoryWordCount | 4     | value = (count − 1); count ∈ [1..16] |

Followed by `HistoryWordCount` × 32-bit history words. Default (no history supplied) is a
single all-ones word (`0xFFFFFFFF`).

## Section 3 — AoC Custom Field (48 bits / 6 bytes, S→C game data only)

Present **only when** `ClientSession.CustomFieldCaptured` is true (`GamePacketBuilder
.WriteServerPrefix` gates it). Value is the client's captured `IntrepidExtRaw[0:6]` echoed
verbatim. Width is **48 bits on both directions** — a 7-byte S→C field mis-aligns every
bunch by 8 bits and breaks NMT (`AGENTS.md` game-packet gotcha #3).

## Section 4 — PacketInfo (12 bits)

| Field         | Width | Notes |
|---------------|-------|-------|
| hasPktInfo    | 1     | if 0, jitter is NOT present (read straight to hasFrameTime) |
| jitter        | 10    | present only if hasPktInfo=1; synthesized S→C uses 1023 (max) |
| hasFrameTime  | 1     | always present; S→C never writes the frame-time byte |

`hasServerFrameTime` is always read regardless of `hasPktInfo` (the C++ "key fix" in
`phase1_parser.parse_packet`). S→C writes no frame-time byte after it.

## Section 5 — Bunches (variable)

One or more `FInBunch` streams concatenated. Each bunch header is decoded in the order
below (matches `phase1_parser.parse_bunch_header` and the submitted UE `FInBunch` list):

```
bControl                (1)
  if bControl:
    bOpen               (1)
    bClose              (1)
    if bClose: CloseReason = ReadInt(15)   // EChannelCloseReason::MAX = 15
bIsReplicationPaused    (1)   // ALWAYS read, unconditional
bReliable               (1)
ChIndex                 = serialize_int_packed   // only if bReliable or bOpen
bHasPackageMapExports   (1)   // our field name: bHasExports
bHasMustBeMappedGUIDs   (1)   // our field name: bHasMustMap
bPartial                (1)
  if bPartial:
    bPartialInitial     (1)
    bPartialHasCompExport (1)
    bPartialFinal       (1)
if bReliable or bOpen:
    ChName              = FName (static_parse_name)
BunchDataBits           = serialize_int(MAX_PKT_BITS)   // up to 1024*8
... BunchDataBits of payload follows ...
```

Notes:
- Spawn (Session-G) bunches carry `bControl = 1` — correct, not a bug (`AGENTS.md` #8).
- NMT control-channel bunches (Challenge/Welcome) also `bControl = 1` but are distinct
  from actor-open bunches (#7).
- `CloseReason` uses `serialize_int(data, pos, 15)` = `ReadInt(MAX)` with MAX=15.
- **`bHasPackageMapExports` MUST match the payload.** If the actor-open payload begins with
  a package-map export table (`PackageMapExporter.WriteExportSection`), the header bit MUST be
  `1` so the client consumes it via `ReceiveNetGUIDBunch` BEFORE `SerializeNewActor`. Header=0
  with an export table in the payload makes the client read the export bytes as the actor
  NetGUID → `UPackageMapClient::SerializeNewActor. Unresolved Archetype GUID` → the actor
  channel never spawns (and dependents queue on it forever). This was a real regression in
  `PcV3BlockGenerator.BuildBunch` (2026-07-20, see `AGENTS.md` → "PC bunch `bHasPackageMapExports`
  fix"): the split-out header writer omitted `PackageMapExports`, so PME defaulted to 0 while
  the payload still carried the table.

## Section 6 — Trailer

- AoC writes a **sentinel `1` bit** immediately before the UE5 termination bit
  (`GamePacketBuilder.Finish` → `WriteBits(1,1)` then `AddTermination`). Missing the
  sentinel makes the client log "0's in last byte" and drop every game-data packet.
- UE5 termination: a single `1` bit followed by zero-padding to the byte boundary
  (`Ue5Primitives.StripTermination` reverses this on parse).

## Section 7 — Actor-channel payload model (conceptual anchor)

> **STATUS (2026-07-22): The "17-block V3" model is a HEURISTIC APPROXIMATION, not UE's
> real content-block/RepLayout grammar.** The decoder it is derived from
> (`src/protocol/tools/map_pc_v3_blocks.py` / `decode_content_block`) fails to consume the capture
> cleanly — it reports self-consumption mismatches (`block[8]: consumed 0 of 8`, `block[14]: consumed
> 64 of 96`; see `ClientLogs/tail_v3_decode.txt`), and three separate decode artifacts disagree with
> each other. A generator built on this model produced content-block payloads that diverged from the
> real capture due to **SIP encoding mismatch** (`WritePackedUInt32` MSB-first vs `WriteSip` LSB-first).
> The SIP encoding was fixed on 2026-07-22. Payload bit-values for blocks 8/10/11/14 may still need
> ground-truth correction. See `AGENTS.md` → "Spawn debugging status" and
> `docs/HANDOFF-pc-spawn-v3-investigation.md` for the current plan.

An actor-channel bunch payload is composed of three categories. This maps onto our (approximate)
decoder functions and onto the 17-block V3 PC structure in `PC-V3-BLOCK-MAP.md`.

### A. Property replication (RepLayout)
- **NetGUIDs** — local pointer addresses translated to network identifiers, serialized as
  `SerializeIntPacked64` (our `IntrepidNetGuid`, 128-bit) or `serialize_int_packed64`.
- **Property handle / index** — compact integer into the class's RepLayout cache, NOT the
  property name. This is the field the generator must ultimately emit per block.
- **Serialized value** — raw bitstream (e.g. compressed vectors) for the changed variable.

Mapped in code by `decode_content_block` / `map_pc_v3_blocks.py`. The per-block payloads
whose handles are still UNKNOWN require live-client `NetTraffic` recovery.

### B. Remote Procedure Calls (RPC)
- **Function NetGUID / handle** — index into the class's network function cache.
- **Parameters stream** — sequential bitstream of arguments.

In the PC spawn tail this is the `ClientRestart` RPC: handle 45 + `ClientInitContext` 173
+ PlayerState link handle 13 (block 13 in the V3 map). The possession tail is Category B.

### C. Content blocks (subobject replication)
When an actor has replicated components, the bunch uses Content Blocks:
- **Subobject header** — declares a specific internal component is writing data.
- **Component payload** — property/RPC sub-stream targeted at that component.

In AoC's V3 encoding these are `WriteV3SubObjectCreationDynamic` (blocks 0–7, 12, 15, 16)
and `WriteV3SubObjectStablyNamed` (block 9) sub-object headers, plus actor-root blocks
(8, 10, 11, 14). **Blocks 0–7 are the 8 native component subobjects** of
`AoCPlayerControllerBP` (`NativeComponents: 8` in `AssetRegistry.json`) — each is a
Category-C component header with no payload, corroborating the UE subobject model. Block 10
is a nested V3 group (`[1][1]`) that itself contains 6 inner content blocks.

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The block roles above are superseded. Verified: blocks 0–8 = `[0][0]` stubs (13b each;
> block 4 = SIP(1) stably=1, 11b; block 3 = SIP(63); block 8 = SIP(33)); **block 9 @4126 =
> `[0][0]` + 128-bit GUID** (Obj=169435597217 Srv=983040 Rnd=532217856) + stably=0 + bNew=1 +
> byte `0xEE` (140b) — it is a **dynamic full-GUID sub-object, NOT stably-named**;
> **block 10 @4266 = `[0][1]` actor-root** + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload
> (106b) — NOT a `[1][1]` nested group. Blocks 11+ are capture-specific garbage; clean parse
> ends at bit 4372. The "block 13 possession tail" claim is HYPOTHESIS (beyond clean region).

## Section 8 — Confirmed-vs-discarded reference

| Claim (external, discarded) | AoC reality (confirmed) |
|------------------------------|--------------------------|
| 11-bit unencrypted header, rest encrypted from bit 11 | 38-bit unencrypted header; **no encryption anywhere** |
| Header = 5 + 1(handshake@5) + 1(restart@6) + 4 bits | Header = magic(32)+session(2)+client(3)+handshake(1) = 38; handshake bit is bit 37 |
| Sequence = 12 bits | Sequence = **14 bits** (`0x3FFF`) |
| AckedSeq = 14 bits | AckedSeq = **14 bits** (matches) |
| Custom field inside "Packed Header Bunches" (variable) | Custom field = fixed **48 bits**, separate region after packet-notify history |
| Bunches directly after packed header | Bunches after PacketInfo (hasPktInfo+jitter+hasFrameTime) |
