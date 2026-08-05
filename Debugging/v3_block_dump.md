# V3 content-block dump + diff (emulator vs client)

Tooling to compare the emulator's generated V3 content-block stream against what the
real client parses, using the x64dbg capture in `ClientLogs/x64dbg_TraceExecLogger.txt`.

## What it does

1. **Emulator dump** — `V3BlockDump` (src/Aoc.GameServer/Replay/V3BlockDump.cs) walks
   each replayed content region with `ContentBlockReader` (capturePayload on) and writes
   one CSV record per block: global index, bunch seq, start bit, consumed bits, payload
   bits (SIP numBits), block type, payload hex.
2. **Client capture** — the trace logs one `=== RCP (entry) ===` line per content-block
   batch plus the following `=== Block payload === numBits=N pos=S` line (from the
   `ReadContentBlockPayload` breakpoints; see `Debugging/x64_breakpoints.csv`).
3. **Diff** — `Debugging/diff_v3_blocks.py` parses both, and either per-index diffs
   (when counts line up) or reports the structural divergence (current state).

## CSV schema

```
# V3 content-block dump <timestamp>
# Index,BunchSeq,StartBit,ConsumedBits,PayloadBits,Type,PayloadHex
0,14265,162,19,0,DynamicSubObject,
1,14265,181,27,0,StablyNamedSubObject,
...
```

- `StartBit` is absolute within the packet bytes (`regionStartBit` + block offset).
- `PayloadHex` is MSB-first, padded to a whole byte; empty when the block has no payload.
- A block tagged `Type:MALFORMED` means the SIP payload size exceeded the region's
  remaining bits (garbage) — the walker stopped the region there. The guard that
  prevents the giant allocation lives in `ContentBlockReader.ReadBitsToBytes`.

## Env gates

| Var | Effect |
|-----|--------|
| `AOC_SPAWN_V3_DUMP` | `1` enables dumping (server + offline generator) |
| `AOC_SPAWN_V3_DUMP_FILE` | override replay dump path (default `Debugging/output/aoc_v3_block_dump.csv`) |
| `AOC_SPAWN_V3_SPAWN_FILE` | override PC-spawn dump path (default `Debugging/output/aoc_v3_spawn_dump.csv`) |
| `AOC_SPAWN_V3_DIFF_REPLAY` | `1` runs the offline dump generator test |

Outputs land in `Debugging/output/` (repo-anchored by walking up to `AOC-ROTP-CS.sln`),
never in `%TEMP%`.

## How to generate the dump

While the emulator is live (replay path) — restart `Aoc.Server` with:

```
AOC_SPAWN_V3_DUMP=1 dotnet run --project src/Aoc.Server
```

Offline, without touching a running server — re-walk `replay_data.bin` through the same
production sink (`V3BlockDump.WriteReplay`):

```
AOC_SPAWN_V3_DIFF_REPLAY=1 dotnet test src/Aoc.GameServer.Tests/Aoc.GameServer.Tests.csproj \
    --filter DumpReplayContentBlocks
```

## How to diff

```
python Debugging/diff_v3_blocks.py [--trace ClientLogs/x64dbg_TraceExecLogger.txt]
                                   [--dump Debugging/output/aoc_v3_block_dump.csv]
                                   [--replay src/Aoc.Server/Resources/replay_data.bin]
```

## Client capture semantics (what the trace actually records)

- One `RCP (entry)` = one content-block batch; the following `Block payload` line gives
  `numBits` (SIP payload size) and `pos` (SIP start, `posAtSip`).
- Batches group into **content regions**: a new region starts when `pos == 0` or the
  reader/buffer changes; a region closes when the last batch's `posAtSip + numBits ==
  total`. Verified: **all 15,685 regions close exactly** (0 open).
- `consumed = posAtSip + numBits - start` (block length within the region);
  `payloadBits = numBits`.
- Header family is inferred structurally: gap `posAtSip - start == 2 + sipBits(numBits)`
  → actor-root `[01]`; larger gap → sub-object `[00]` (sub-fields precede the SIP).

Current capture: **18,221 blocks in 15,685 content regions**. The dominant block is
`(consumed=31, numBits=21)` ×13,247 — a single `[01]` actor-root block that fully spans
its 31-bit region.

## First-run finding (2026-08-03) — region extraction is the missing piece

The approved plan assumed each replay packet's `BunchBits` window IS a content region.
**That assumption is false**, validated at first run:

- Client regions: typical total **31 bits** (13,244 regions), one block each.
- Replay packets: typical `BunchBits` **~843 bits**; only 135/349 region totals match a
  packet `BunchBits`. A single packet carries many channel bunches (the trace shows
  `Seq=954` with 6 channels, each with its own content `Pos`), and each channel bunch
  yields one or more content regions.
- Walking the whole `BunchBits` window as one region therefore over-parses: the walker
  emits **182,136 records** (vs 18,221), 28,632 of them MALFORMED stops, and has
  coverage gaps in every packet window.

The block grammar itself is **correct** — the walker reproduces 55/294 client shapes
including 363× of the dominant `(31,21)` block, and `ContentBlockReader` on a 31-bit
region containing `[01] + SIP(21) + payload` produces exactly `consumed=31, payload=21`,
matching the client. What is missing is locating the content regions inside the packet
framing (channel-bunch header parse → content-region extraction). Until then the diff
reports structural divergence instead of per-index mismatches.

## Root cause found (2026-08-04) — the framing desync is now fully explained

The 0D/0E investigation (client trace oracle + layout recovery on 8 chains + IDA
decompile) pinned the desync to three concrete, now-proven causes:

1. **ChName gate is `reliable || open`** — the client reads the ChName field on **every**
   reliable or open bunch (Phase 0D, verified on 8 chains incl. ch5–ch8 and ch6 seq971).
   The walker's current gate `reliable && (!partial || partialInitial)` skips ChName on
   partial-continuation chunks, desyncing every partial chain by the ChName field size.
2. **Stream-start offset** — the captured `BunchStartBit` in the RPLY header is not the
   true bunch-stream start for non-header packets:
   `streamStart = bsb − (hpkt != 0 ? 0 : 1 + (hsrv != 0 ? 8 : 0))`.
   The 1 bit (and 8 more when a server frame is present) prefix belongs to the
   PacketInfo/header, not the bunch stream.
3. **Export sections are per-bunch** — each bunch's `BunchDataBits` begins with its own
   NetGUID export table (plain grammar, RESOLVED via IDA: gate(1) + count(int32) +
   entries; `consumed == bdb == BitPos` on all 15 oracle chains — see
   `docs/Consolidated/NetGUID_Exports_Wire_Format.md`). The client consumes it per
   bunch via `ReceiveNetGUIDBunch`; reassembly must strip it from each chunk's merged
   content (for the ch3 954→957 partial chain that leaves the 1314-bit region the
   client reports).

Phase 1 (in progress): fix `BunchFramingWalker.TryParseOneBunch` ChName gate + the
stream-start correction, and `PartialReassembler` exports-stripping, then regenerate
the dump and diff toward 15,685 regions / 18,221 blocks.

## Follow-up work (deferred)

1. **Channel-bunch → content-region extraction** — the framing grammar is now proven
   (ChName gate `reliable||open`; stream-start rule above; export sections per-bunch).
   Phase 1 applies it to the walker + reassembler; then re-run the dump + diff for
   per-index alignment.
2. **`[00]` trailing-block-SIP**: the fixture grammar reads no trailing block SIP on
   `[00]`, while the client caller reads `SIP(numBits)` on every `[0x]` block. Expected
   to surface as systematic `[00]` mismatches once regions align.
3. **Byte-level client capture**: a payload-byte breakpoint + re-capture would let the
   `PayloadHex` column be diffed byte-for-bit against the client.
