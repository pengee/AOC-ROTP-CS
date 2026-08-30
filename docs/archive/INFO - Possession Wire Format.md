# PC Possession Wire Format

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The capture's V3 stream is NOT "16 blocks + block 10 inner[4] possession carrier" as the old
> decode claimed. Verified: blocks 0–8 = `[0][0]` stubs (13b each; block 4 = SIP(1) stably=1,
> 11b; block 8 = SIP(33)); block 9 @4126 = `[0][0]` + 128-bit GUID (Obj=169435597217 Srv=983040
> Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` (140b); block 10 @4266 = `[0][1]` + SIP(88)
> (2-byte `0xB1 0x00`) + 88-bit payload @4284..4372 (106b). Blocks 11+ are capture-specific
> garbage. The "embedded possession commands inside block 10 inner[4]" and "GlobalGMCommands
> block 16" claims are **not supported by the clean capture region** — HYPOTHESIS. Clean V3
> parse ends at bit 4372.

> ## 🔒 SUPERSEDED (2026-08-28) — possession mechanism resolved elsewhere
>
> This archive predates the 2026-08-28 finding that **possession is PC.Pawn property replication**, not
> the `ClientRestart` RPC / embedded-command model sketched below. The authoritative wire spec is now
> `wire/ReplicationGrammar.md` §6: the PC's `Pawn` property (wire **handle 90**) is set to the pawn's
> 129-bit `FIntrepidNetworkGUID` on ch3 (confirmed from `ClientLogs/AOC.log` frame 575 + the capture
> re-scan in `Debugging/output/pc_pawn_handle_confirm.txt`). The `captured_pc_spawn_reassembled.bin`
> fixture referenced above is a PHANTOM (never present in the raw capture). Do not derive possession from
> this file.

## What this document covers

V3 content block headers, field encoding, and the AOC-intrepid field-loop format used in
possession commands. This is a wire-format reference for the structures that must remain
byte-faithful.

---

## 1. PC ActorOpen structure (captured replay, pkt#22)

The captured PC actor-open payload (608 bytes) is split into:

- **Export section** (444 bytes) — 3 entries: PC archetype (Default__AoCPlayerControllerBP_C),
  PersistentLevel, and GlobalGMCommands class.
- **SerializeNewActor** (63 bytes) — actor GUID + archetype GUID + level GUID + quantized location.
- **V3 content block stream** (16 blocks, ~115 bytes) — initial property values, sub-object
  creation, component initialization, and the embedded possession commands (ClientRestart RPC,
  CIC, PlayerState link) nested inside block 10 inner[4].

Block 16 (GlobalGMCommands) was dropped — it is a GM/debug subobject not required for pawn
possession and was truncated in the capture.

---

## 2. V3 Content Block Header Format

Every V3 content block starts with a 2-bit header:

```
[bHasRepLayout (1 bit)] [bIsChannelActor (1 bit)]
```

Where:
- `bHasRepLayout` = `bhr` in the code
- `bIsChannelActor` = `bca` (called `bica` in some tools)

### Block header variants

| bhr | bca | Meaning | Size syntax |
|-----|-----|---------|-------------|
| 1 | 1 | **Actor-root block** — explicit-size payload interpreted as RepLayout or nested content blocks | `WriteSip(numPayloadBits)` (LSB-first SIP, continuation bit 0x01) |
| 1 | 0 | **Stably-named sub-object** — known class, referenced by GUID | `WriteSip(subGuid)` + `WriteSip(numPayloadBits)` + payload (if stable=1) |
| 0 | 1 | **Actor-root / end marker** — SIP(0) terminates block stream | `WriteSip(numPayloadBits)`; `WriteSip(0)`=terminator |
| 0 | 0 | **Dynamic sub-object** — carries class info (if dyn=1) or anonymous (if dyn=0) | `WriteSip(subGuid)` + stable + dyn [+ `WriteSip(classObjId)`] + [hasPayload + `WriteSip(size)` + payload] |

> **Encoding note (2026-07-22 fix):** All SIP-encoded fields in V3 content blocks use
> **LSB-first** continuation (bit 0 = more bytes follow, bit 7 = end). The C# method
> `Ue5BitWriter.WriteSip` implements this correctly. Do NOT use `WritePackedUInt32`
> (MSB-first, continuation bit 0x80) for SIP fields — this was the root cause of the
> `ContentBlockFail` bug. `WritePackedUInt32` is only appropriate for UE5's
> `SerializeIntPacked` fields that explicitly use MSB-first encoding.

### Key distinction for possession

| Format | Headers seen | Produced by |
|--------|--------------|-------------|
| **Actor-root** (`bhr=1,bca=1`) | `[1][1][SIP(size)]` — explicit inner size | C++ `PropertyUpdateBunchBuilder`, C# `PossessionBunch.Build()`, captured block 10 |
| **Null sub-object** (`bhr=0,bca=0`) | `[0][0][SIP(0)]` — implicit size, consumes remaining bits | Captured tail (standalone possession); also inner_block[4] inside block 10 |
| **Stably-named** (`bhr=1,bca=0`) | `[1][0][SIP(guid)][stable]` — sub-object reference | Captured block 9, some inner blocks |

---

## 3. Block 10 Inner Structure (6 nested sub-objects, 110 bits total)

Block 10 carries the possession commands nested inside a hierarchy of sub-object blocks:

| Inner | Header | Description |
|-------|--------|-------------|
| 0 | `[1][0]` | Stably-named, subGuid=1, stable=0 (no payload) |
| 1 | `[0][0]` | Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=0 |
| 2 | `[0][0]` | Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=0 |
| 3 | `[0][0]` | Dynamic, subGuid=64, stable=1, dyn=1, classObjId=0 (null), hasPayload=0 |
| 4 | `[0][0]` | **Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=1** — possession payload carrier |
| 5 | `[0][0]` | Dynamic, subGuid=103731451, stable=0, dyn=0, hasPayload=0 |

Inner block 4 is the actual possession data carrier: a null dynamic sub-object
(`[bhr=0][bca=0][SIP(0)][stable=0][dyn=0][hasPayload=1]`) whose payload is the
AOC-intrepid field commands (ClientRestart handle 45, CIC handle 173, PlayerState
link handle 13).

---

## 4. Standalone Possession Bunch

`PossessionBunch.Build()` constructs a standalone possession bunch using the AOC-intrepid
field-loop format. Wraps in `[1][1]` actor-root block + `[0][1][SIP(0)]` end marker.

```
Bunch: [1][1][SIP(inner)] + SI(45,4096) + ... + SI(13,4096) + ... + [0][1][SIP(0)]
```

Wire format matches the captured server's possession data (HandleMax=4096, 13-bit handles).
Verified by unit tests.

The captured tail (`captured_pc_tail_bytes.bin`, 106 B) can also be replayed verbatim via
`PossessionBunch.BuildVerbatim()` or with GUID substitution via `BuildFromCaptured()`.

---

## 5. Key Nuances

### 5.1 Block 10 is `[1][1]` with nested sub-objects

The `[bhr=1][bca=1]` header with SIP(110) means "actor-root with explicit layout size."
The inner 110 bits are parsed as NESTED content blocks (6 sub-object blocks), NOT as
RepLayout property data. The possession field commands are at the innermost level
(inner_block[4]'s payload).

### 5.2 The possession sub-object is `[0][0]` null dynamic, not `[1][0]` stably-named

Inner_block[4] uses `[bhr=0][bca=0][SIP(0)][stable=0][dyn=0][hasPayload=1]`:
- `bhr=0, bca=0` → dynamic sub-object (no RepLayout, just a container)
- subGuid=0 → null GUID (no real sub-object)
- stable=0, dyn=0 → anonymous sub-object (no class, not dynamic)
- hasPayload=1 → followed by SIP(payloadSize) + payload

This is different from a `[1][0]` stably-named sub-object which requires a valid GUID
and carries RepLayout semantics.

### 5.3 HandleMax=4096 confirmed

The captured possession data uses 13-bit handles (SerializeInt with MAX=4096). The C#
`BuildPossessionInner` and `PossessionBunch.Build()` both use HandleMax=4096, matching
the captured fixture. The earlier 8-bit (MAX=256) approach was incorrect.

### 5.4 The AOC-intrepid field-loop format is the correct encoding

Each field command inside a possession sub-object uses:
```
SI(handle, 4096)   — 13-bit handle
1-bit advance       — consumed by dispatcher
SIP(field_idx)     — 1-based field index (always 1 for single-param RPCs)
SIP(sub_size)      — sub-reader bit count
raw value bits     — the actual parameter data (128-bit GUID + pad, or bare 128-bit GUID)
SIP(0)             — field-loop terminator
```

This format is correctly implemented in `PossessionBunch.BuildPossessionInner`.

---

## 6. File Reference

| File | Purpose |
|------|---------|
| `src/Aoc.GameServer/Protocol/Emit/PossessionBunch.cs` | Standalone possession bunch (Build with AOC-intrepid encoding) |
| `src/Aoc.GameServer/Protocol/Emit/PcV3BlockGenerator.cs` | 16-block V3 content-block generator (headers correct, payloads diverge — **SIP encoding fixed 2026-07-22**) |
| `src/Aoc.GameServer/Protocol/Emit/ActorBuilder.cs` | V3 block writers, SIP/SI encoding helpers |
| `src/Aoc.GameServer/Protocol/Emit/SpawnEmitters.cs` | Per-class spawn builders (PC/Pawn/PlayerState) |
| `src/Aoc.Protocol/Wire/Ue5BitWriter.cs` | `WriteSip` (LSB-first SIP) and `WritePackedUInt32` (MSB-first packed uint) — use `WriteSip` for SIP fields |
| `AOC-ROTP/src/net/pc_emitter.cpp` | C++ possession emit (reference implementation) |
| `AOC-ROTP/src/protocol/emit/property_update_bunch_builder.cpp` | C++ V3 block builder |
| `AOC-ROTP/src/protocol/tools/captured_pc_spawn_reassembled.bin` | Full 608-byte captured PC ActorOpen |
| `AOC-ROTP/src/protocol/tools/captured_pc_tail_bytes.bin` | Raw 106-byte captured tail |
| `UE 5.6 DataChannel.cpp` | **TARGET:** `ReadContentBlockHeader`, `ReadContentBlockPayload` |
| `UE 5.6 RepLayout.cpp` | **TARGET:** `ReceiveProperties`, `FNetFieldExportGroup` handle+payload |
