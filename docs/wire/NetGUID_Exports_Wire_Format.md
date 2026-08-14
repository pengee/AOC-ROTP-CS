# NetGUID Export Section Wire Format (RESOLVED)

> **Source**: IDA decompile of `AOCClient-Win64-Shipping.exe` (2026-08-04) + bit-exact
> validation against the captured replay (`replay_data.bin`) and the client trace
> (`ClientLogs/x64dbg_TraceExecLogger.txt`).
> **Status**: DEFINITIVE — the prior "`<<1` bit-shift" theory and the "411-bit field mask"
> model are **overturned** (see [Overturned claims](#overturned-claims)). All 15 oracle
> chains validate: `consumed == BunchDataBits == trace BitPos` for every export bunch.

When an S→C bunch header carries `bHasPackageMapExports = 1` (field `bHasExports` in this
codebase), the bunch payload begins with a package-map export table that the client
consumes via `UPackageMapClient::ReceiveNetGUIDBunch` **before** any replication content.
The section is the FIRST thing in the payload (`BunchDataBits` window), and for
exports-only bunches it IS the whole payload.

## Wire layout (plain, LSB-first, no shift)

```
gate   = ReadBit()                  // bHasRepLayoutExport — 0 in all captured bunches
count  = ReadInt32LE()              // 4 bytes through the bit reader (NOT uint16, NOT shifted)

for i in 0..count-1:                // one export entry
    guid  = ReadUInt128()           // 4 × uint32 LE (sub_141E960), plain
    if guid.ObjectId (low 64 bits) == 0:
        → NULL entry — entry ends IMMEDIATELY. Consumes exactly 128 bits,
          no flags byte, no path, no checksum. (terminates an outer chain)
    flags = ReadUInt8()             // 8 bits:
                                    //   bit0 bHasPath
                                    //   bit1 bNoLoad      (→ no-load registration path)
                                    //   bit2 bHasNetworkChecksum
    if flags & 1:                   // has path → the object is registered by path
        outer   = <recursive entry, same grammar>   // usually a NULL entry (chain end)
        path    = FString           // see FString rule below
        if flags & 4: checksum = ReadUInt32LE()
    // flags & 1 == 0 → NO path, NO checksum: the entry ends after the flags byte.
    //   (bit2 is IGNORED in the no-path branch — confirmed in IDA, see below)
```

**GUID layout**: `ObjectId(64) | ServerId(32) | Randomizer(32)`, read as 4 consecutive
uint32 LE words — the `IntrepidNetGuid`. Example: `ObjectId=0x6c5157f1ebbf3de7 |
ServerId=0 | Randomizer=0` for `/Game/UI/Widgets/BP_AOCHUD`.

**FString rule** (`sub_1340770`): `int32 Length` where the length **includes the trailing
NUL**;
- `Length > 0` → `Length` ANSI 1-byte chars;
- `Length < 0` → `-Length` 16-bit chars, each char stored as 2 bytes with the byte order
  swapped (ROR2). No wide strings appear in the captured 15 chains.
- `Length == 0` → empty path.

## Why the checksum is inside the hasPath branch (IDA evidence)

`sub_42740F0` (`UPackageMapClient::InternalLoadObject`, per-entry parse):
1. reads the 128-bit GUID (`sub_141E960`);
2. `if (guid.Low64 == 0)` → log + return — **no flags read** (null-GUID rule);
3. reads the flags byte (8 bits; all captured entries land byte-aligned because the
   GUID is 16 bytes, so the client's byte fast-path always reads the full byte);
4. `if (flags & 1) == 0` → the no-path branch: register/resolve the object
   (`sub_4288D60`) and **return without reading anything else** — no checksum read
   regardless of `flags & 4`;
5. `if (flags & 1) != 0` → recurse (outer entry) → `sub_1340770` (FString) → then
   `if (flags & 4)` read 4 bytes (checksum).

This is the rule that made all 15 oracle chains close exactly (the 12 chains with
server-60 component entries like `AlignmentComponent` carry a `flags=0x06` outer whose
bit2 would otherwise misalign the reader by 32 bits).

## IDA function map

| Address | Symbol (recovered) | Role |
|---------|--------------------|------|
| `sub_427E810` | `UPackageMapClient::ReceiveNetGUIDBunch` | gate bit → rep-layout branch (`sub_427E120`) or count + entry loop; logs `%d NetGUIDs` and `end. BitPos: %lld` |
| `sub_42740F0` | `UPackageMapClient::InternalLoadObject` | per-entry parse (guid, flags, outer recursion, FString, checksum) |
| `sub_141E960` | 128-bit GUID reader | 4 × uint32 LE |
| `sub_1340770` | FString reader | signed int32 length; ANSI / wide-with-byte-swap |
| `sub_427E120` | rep-layout export path | separate branch (never observed in the captured bunches — gate=0) |
| `sub_145035420` | TArray element serializer | **unrelated** — uint16 counts for `MustBeMappedGUIDs`, NOT the export table |

## Validation evidence (2026-08-04)

- **Manual bit-exact**: ch3 seq956 (packet orig 14287) — `gate=0, count=1`, entry
  `BP_AOCHUD_C` (0x7574e081758a110f) flags=0x05, outer `BP_AOCHUD` (0x6c5157f1ebbf3de7)
  flags=0x05 → NULL outer → path `/Game/UI/Widgets/BP_AOCHUD` → checksum 0 →
  path `BP_AOCHUD_C` → checksum 2892960337. Consumed **873 bits == BunchDataBits ==
  trace BitPos**.
- **`Debugging/output/probe_exports12.py`** — parses all 15 oracle chains
  `(channel, chSeq) → (count, BitPos)` from the RPLY fixture and asserts
  `count == trace count` AND `consumed == bdb == BitPos`. **15/15 PASSED**
  (ch3×2, ch4, ch5, ch6, ch7–ch15; BitPos range 873–7329).
- **Checksums verified** against the correlated schema:
  `GlobalGMCommands`→3400199742, `BP_AOCHUD_C`→2892960337,
  `Default__AoCPlayerControllerBP_C`→1801619740, `Default__Node_Villager_F_C`→47039926.
- **Count values on the wire are plain int32**: `3, 1, 9, 8, 3, 8, 9, 9, 8, 8, 9, 8, 7,
  2, 8` across the 15 chains — every one matches the trace's `ReceiveNetGUIDBunch N
  NetGUIDs` line.

## Overturned claims

1. **"`<<1` bit-shift" theory** — the old `probe_exports8.py` read from payload bit 0
   instead of consuming the gate bit first, so every value appeared doubled
   (e.g. count 3 looked like `0x06`). The wire is **plain**. The path bytes are plain
   ASCII too — the `(ascii<<1)` pattern was the same one-bit-misaligned read.
2. **"uint32 NumExports → 411-bit field mask"** (old `Game_Packet_Wire_Format.md` §11) —
   does not exist. `ReceiveNetGUIDBunch` reads `gate(1) + count(int32)` then entries
   directly; the manual 873-bit ch3 seq956 walk leaves zero room for a mask.
3. **"export table counts are uint16"** (`Game_Packet_Wire_Format.md` line 24) — wrong
   for the export table: `sub_427E810` reads **int32**. The uint16 claim applies only
   to the separate `MustBeMappedGUIDs` TArray (`sub_145035420`).
4. **"`06 00 00 00` = count 6"** (`Correlated_NetGUID_Export_Schema.md` §3.2) — the
   byte-aligned artifact of `gate(0) + count(3)<<1`; the true count is **3**.

## Reassembly implication (Phase-1 work)

The client consumes the export section **per bunch** via `ReceiveNetGUIDBunch` before
merging partial content. When `PartialReassembler` merges the chunks of a partial
chain, each chunk's `BunchDataBits` includes its own leading export section — the merged
content must **strip that section** (its length = what the grammar above consumes,
starting at the chunk's content start) so the merged region contains only the
replication content the client's `UActorChannel::ProcessBunch` walks. For the
partial chain ch3 954→957 the export section lives on the initial chunk (seq 954,
3545 bits) — stripping it leaves the 1314-bit region the client reports for seq 955.
