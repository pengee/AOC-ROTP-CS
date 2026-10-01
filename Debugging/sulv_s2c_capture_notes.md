# S2 — S>C world-visibility traffic in the July capture (2026-09-30, decode pass 2)

> Status: IN PROGRESS. Owner: this file (working notes); STATUS.md carries the current-state line.
> Tools: `Debugging/s2_extract_sulv_acks.py` (output `Debugging/output/s2_ack_candidates.txt`),
> `src/Aoc.GameServer.Tests/S2CaptureProbe.cs` (strict-parser probes, temporary).

## Capture framing (SOLVED — unblocks all future capture work)

`replay_data.bin` (7,774,313 B, Jul 9; identical copy at
`src/Aoc.GameServer.Tests/Resources/replay_data.bin`):

- file header 34 B: magic `0x52504C59` ('RPLY') + version(4) + count(4) + 22 more bytes.
- per record: `ts(4) size(2) seq(2) ack(2) bunch_start_bit(2) bunch_bits(2)
  has_pkt_info(1) has_srv_frame(1) frame_time(1) jitter(2) hist_count(1)` = 19 B, then the
  payload, then ONE trailing gap byte.
- **The payload = [ONE marker byte `0x01`][the true datagram]** — verified: all 29,010
  payloads start `01 96 76 0C 50` (first-2-byte value 0x0196 across the whole file). The
  datagram starts at payload byte 1 with the magic `0x96 0x76 0x0C 0x50` byte-aligned.
- `bunch_start_bit` (bsb) = the transport-prefix end **within the datagram**: 152/160/162 =
  prefix variants. `bunch_bits` (bb) = the bunch-region bit count ending at the termination.
- **Stripping the marker byte makes the VERIFIED bunch-header grammar parse everything**:
  98,116 clean bunches across 29,010 packets (the pass-1 survey without the strip found ~314
  and derailed — the 8-bit shift was the whole problem; `PacketParser` semantics confirmed
  against the current EXE are the right grammar, no version drift).

## Direction

The capture is the REAL SERVER's SEND stream. All packets are S>C-shaped; the client's C>S
requests are NOT in this file. The C>S SULV fixtures (`Tests/Resources/cs_sulv_pkt*`) came
from the x64dbg-trace capture era — zero byte/bit-phase matches against this file — and
`RUNBOOK-trace-capture.md` records that the 2026-09-07 x64dbg "capture" was a REPLAY session
whose S>C side is our own emulator. This July file is the only real-server source in the tree.

## The real server's S>C channel population (98,116 clean bunches)

| Channel | Population | What it is |
|---------|------------|------------|
| **ch6** | bdb=0 x14,781 | walk-continuation artifacts to re-audit (suspect misparses, not real bunches) |
| ch0 | 7,151 | NMT control |
| **ch19** | bdb=68 x4,189 | ClientAckGoodMove (already implemented, shape confirmed) |
| **ch88** | bdb 2145/6241 x~3,700 | big content flushes (asset paths: materials, Wwise events) |
| ch92/60/56/44/94 | bdb=62 x~1,000 each | more content/actor channels |
| **ch14** | 793 bunches | **THE sub-level / world-streaming channel** (see below) |
| **ch3** | 483 bunches | the PC channel: mostly unreliable deltas (bdb=253 x294, 1213 x41); only 59 reliable (bdb=174 x7, 7616 x5) |

## ch14 — the world-streaming channel (793 bunches)

- The ch14 **open** (pkt#62, the first `_Generated_`-carrying packet): `ch=14 rel=1 ctrl=1
  paused=0 pme=1 chSeq=954 name='EName[102]' bdb=7329` — an ACTOR-OPEN on ch14 with the
  export section (pme=1) carrying the sub-level actors' path chains. chSeq=954 = the
  SPAWN-era mirrored base (the same base the ch3/ch4/ch5 spawn opens used in the trace era:
  "CheckSeq 954-957") — so ch14 opens with the player spawn, not later.
- The export section (bdb=7329 b) = NetGUID path-chain registrations (each string =
  `[len32][ascii+NUL][num32]`, the path-as-FName-list form the client's
  `RegisterNetGUIDFromPath_Client` consumes):
  `/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/XXXXX` (num=0) ->
  `Verra_World_Master` (19 B, num=0) -> `PersistentLevel` (16 B, num=0) ->
  `StaticMeshActor_UAID_...` (num varies per actor) -> `StaticMeshComponent0` (num varies) -> ...
- Then 787 non-control bunches: mostly UNRELIABLE — bdb=62 x249, bdb=31 x168 (small property
  deltas = the actor updates!), bdb=2816 x220 (big flushes), bdb=384 x54; plus reliable
  bunches with chSeqs 19..827 (the ch14 reliable counter: open@954 -> 1023 -> wrap -> 0..827).
- This is NOT the C++RE `ClientAckUpdateLevelVisibility` shape (no dispatch byte 0x0E) and
  NOT the C>S request-cell shape (constant `0x30C2D1703186`: zero hits in the file).

## ch3 in the capture era — the SULV ack question, reopened

The real server sent only **59 ch3-reliable bunches in the whole session** (bdb=174 x7,
bdb=7616 x5, scattered others) while the world streamed via ch14. The 88-request SULV storm
in our live runs got ~0 real per-request acks in this capture. So the per-request SULV ack is
probably NOT the streaming gate; **the ch14 sub-level channel is**. (The 7x bdb=174
ch3-reliable bunches are the possession-style size — candidates to identify.)

## IDA: the path-chain consumer (sub_427EF30, 2026-09-30)

`sub_427EF30` (0x829 B) = the client's `RegisterNetGUIDFromPath_Client` validation (located
via the `off_A9EA770` log-table pointer chain — the strings have no direct code xrefs). It
takes `(packageMap a1, GUID a2, path FString a3, outerGUID a4, flags a5, a6, a7)` and
validates the incoming registration against the client's own cached entry (80-byte-per-slot
records; hash lookup `sub_3F4DBF0`, slot entry +16):

- The GUID layout on the wire matches our `FIntrepidNetworkGUID` exactly: `ObjectId` u64 @+0,
  `ServerId` u32 @+8, `Randomizer` u32 @+12 (the log formats print all three).
- The path arrives as an FString (joined) and is compared against the cached path
  (`sub_150CFA0` = FString access; length dword @+8); a divergence logs
  "Path mismatch. Path: %s, Expected: %s, NetGUID: %s" (and the Outer/Netguid variants).
- Match path -> register (`sub_42804D0`); mismatch -> the fault path
  (`sub_42651A0(..., 9, ...)` — fault code 9).

## Pass 3 (same day): the ch14 open's export section = OUR EXACT FORMAT

Decoding the ch14 open (pkt#62) with OUR `PackageMapExporter` entry format —
**`[GUID 128b][flags BYTE 8b (bHasPath/bNoLoad/bHasChecksum)][recursive outer chain,
deepest-first, each with its own path][path FStringAnsi][checksum u32]`** — decodes the
export section perfectly. (Pass-2's reads used 3-bit flags and outer-after-path: both wrong;
the 8-bit flags byte and outer-BEFORE-path are the fix, and outer recursion is deepest-first.)

Export section @213: `[bHasRepLayoutExport=0][count=7]`, entries:

- **entry 0** — the Goblin CDO pair (the sub-level actor's archetype!), with REAL PATHS:
  `0x6d5b8b6e7a3ddd97` (`Default__Goblin_LanguidGoblin_C`, ck=0x2cdc5b6) <- outer
  `0x80174ae97588a7f3` (`/Game/DesignAssets/Population/NPC/Humanoid/Goblin/Goblin_LanguidGoblin`)
  <- NULL.
- **entry 1** — the map chain: `0xe42f6afe6ac5e219` (PersistentLevel) <-
  `0xe66eea9dcf2327d1` (Verra_World_Master) <- `0xb359315214b240a7`
  (`/Game/Levels/Verra_World_Master/Verra_World_Master`) <- NULL. flags=0x07 each.
- **entry 2** — the sub-level actor chain (ends cleanly at bit 5710):
  `0xb696ff7adc050ccf` (StaticMeshComponent0, ck=0x4eb8f256) <- `0x5ffb31fca65eb43f`
  (StaticMeshActor_UAID_10FFE031F22CCF2E02_1133202162, ck=0xac6f1251) <- `0x7dc225815cc1bab1`
  (PersistentLevel) <- `0xf2cfd41aefdc5f4b` (Verra_World_Master) <- `0xd89a8330ddb3d3c3`
  (**`/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/8QBJMDQKE4BW37Y72ZP3JC8D6`**
  — the sub-level's REAL package path, outer=NULL) <- NULL. flags=0x07 each.

- count=7 with 3 entries fully decoded; the region [5710, 7542) holds more path data
  ("Component..." ASCII at ~6093) but the entry-3 GUID reads stay misaligned (0x92616,
  sid=61) — **the remaining entries/region are UNPINNED** (next decode).
- The chain end at 5710 vs bdb=7329 (region to 7542) also unexplained — possibly the export
  region holds entries 3-6 plus trailing data, or bdb covers export+content.

This also yields the capture-era Goblin archetype's real paths (P2-relevant) and confirms the
client accepts OUR entry form (run 6 registered all component exports through it).

## What this means for the emulator

The streaming gap in our live runs is that we never open/stream **ch14**. The rebuild:

1. Open ch14 with the spawn burst (partial-initial actor-open, chSeq = the mirrored base,
   pme=1, EName[102]) carrying the export section with the sub-level actors' path chains in
   OUR `WriteExportEntry` form (live-proven; the capture's entries match it).
2. Stream the sub-level actors' updates on ch14 (the unreliable delta forms: bdb=62/31...).
3. The C++RE SULV ack (`ClientAckUpdateLevelVisibilityBuilder`) stays DEFAULT-OFF — the
   capture shows the real server barely used ch3-reliable traffic during streaming.

## Remaining (next decode pass)

1. The export region [5710, 7542): entries 3-6 (count=7) — the entry-3 GUID reads stay
   misaligned; pin via IDA on the client's `ReceiveNetGUIDBunch` if the bit work stalls.
2. The bdb=62/31 ch14 delta forms (the actor updates).
3. The 7x bdb=174 ch3-reliable bunches (possession-era? SULV ack?).
4. Rebuild the emulator's ch14 emission and live-verify — that is the streaming gate.
