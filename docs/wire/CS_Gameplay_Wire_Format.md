# C→S Gameplay Wire Format — ServerUpdateLevelVisibility + ServerMove

> **Status:** SULV **CONFIRMED** (2026-08-17, first-principles `BitDiff` over 11 captures) ·
> ServerMove **PARTIAL** (heuristic-derived, **not** capture-verified, closure deferred).
> **Evidence:** raw captured datagrams in `src/Aoc.GameServer.Tests/Resources/cs_sulv_pkt*.bin`
> plus the pre-existing `BunchScanner` detection heuristics (below). **Owner:** this doc is the
> canonical wire reference for the **client→server** gameplay RPC *requests* — the inbound side of
> the M4 ACK subsystem. See `STATUS.md` for current state and the deferred ServerMove gate.
>
> **Back-link:** the **server→client** replies (ClientAckGoodMove + the SULV ACK) are documented in
> `wire/Ack_Wire_Format.md`. This doc is the reverse direction — the client's requests that the ACK
> doc replies to.

## Scope

Two C→S gameplay bunches the client sends to the server over the game-data channel:

- **`ServerUpdateLevelVisibility` (SULV)** — reliable, channel 3. The client reports which
  world / streaming sub-levels it currently sees (a list of `_Generated_` sub-level paths).
  **Fully reverse-engineered and byte-verified** against 11 captured datagrams (6×964B + 5×130B).
- **`ServerMove`** — unreliable, channel 3 (assumed). The client's movement tick (a 36-bit
  timestamp + position/velocity). **Only the timestamp is ground-truthed** via the
  `BunchScanner.DetectServerMove` heuristic; the rest of the payload is a structural assumption.
  **No movement capture exists in the repo**, so its `BitDiff` oracle is deferred.

Both ride the same game-data transport header and the same C→S bunch-header grammar as every
other C→S game-data bunch. The S→C side uses a *different* bunch header (it has an `IsPaused`
bit); the C→S header here does **not**.

## Method and tautology guard

Per the governing method: **first-principles only, exact bit match** — no captured bytes are baked
into the emitter at runtime; the *topology* (field widths, order) is modeled from the capture and
the *content* (path ids, flags, sequence counters) is derived per fixture. The `.bin` fixtures are
the **real captured bytes** (ground truth), independent of the emitter. `BitDiff.Compare(fixture,
emit, …, startBit:0)` re-encodes the model and asserts `Passed` / `FirstDiffBit == -1` /
`TotalDiffBits == 0` over the **full** datagram, so a single wrong bit anywhere fails. This is not
a tautology: the fixture bytes were never produced by the emitter.

## Transport header (152 bits, pktinfo=0)

Identical to the game-data transport documented in `wire/Game_Packet_Wire_Format.md`. `pktinfo=0`
(jitter off) for these packets. Written LSB-first.

| Field | Bits | Value (constant across the capture window) |
|-------|------|--------------------------------------------|
| magic | 32 | `0x500C7696` |
| sessionId | 2 | `0` |
| clientId | 3 | `7` |
| handshake | 1 | `0` (game data, not a handshake packet) |
| packed (FNetPacketNotify) | 32 | `(seq & 0x3FFF) << 18 \| (acked & 0x3FFF) << 4 \| (histCount - 1) & 0x0F`, `histCount = 1` |
| history (×1) | 32 | `0x03FFFFFF` (`FNetChannelHistory`, 26 low bits set) |
| AoC custom | 48 | `0x93E2ABDE6B7` (6 bytes, each LSB-first) |
| hasPktInfo | 1 | `0` |
| hasFrameTime | 1 | `0` |

Total: 32+2+3+1+32+32+48+1+1 = **152 bits**. The `acked` transport sequence is constant **14290**
across the whole 11-packet window. The `seq` transport sequence increments per packet (6080…6090
in the capture).

## C→S bunch header (45 bits, 152→197; no IsPaused)

| Field | Bits | Value |
|-------|------|-------|
| bControl | 1 | `0` |
| bReliable | 1 | `1` (SULV is reliable) |
| ChIndex | SIP | `3` (8 bits: 7-bit group + stop bit) |
| bHasPackageMapExports | 1 | `0` |
| bHasMustBeInitializedGuids | 1 | `0` |
| bPartial | 1 | `0` |
| ChSequence | `SerializeInt(1024)` | 10 bits — the reliable channel-3 check sequence |
| ChName.bIsHardcoded | 1 | `1` |
| ChName.EName | SIP | `102` (8 bits; `EName[102]` = `Actor`) |
| BunchDataBits | `SerializeInt(8192)` | 13 bits = `N * 834` |

Total: 1+1+8+1+1+1+10+1+8+13 = **45 bits**. `DataStartBit` = 152 + 45 = **197** for both the 964B
and the 130B packets.

Unlike the S→C bunch header, there is **no `IsPaused` bit** in this direction, and the reliable
check sequence is written *after* the three one-bit flags (exports/guids/partial) rather than
where it appears on the S→C side. The `EName[102] = Actor` channel-name index matches the
IDA-confirmed `FInBunch` grammar (see `wire/ReplicationGrammar.md`).

## SULV payload — N cells × 834 bits

The payload is **N** visibility cells back-to-back, each exactly **834 bits**, with **no explicit
count field**: `N = BunchDataBits / 834`. In the capture, `N = 9` for the 964B packets (7506
payload bits) and `N = 1` for the 130B packets (834 payload bits).

Each 834-bit cell:

| Field | Bits | Value |
|-------|------|-------|
| cell header | 49 | `0x30C2D1703186` when flag=0, or `(1 << 46) \| 0x30C2D1703186` = `0x70C2D1703186` when flag=1 |
| path length | 32 | `89` (88 chars + 1 trailing NUL) |
| path | 89 × 8 | 88 ASCII chars + 1 NUL |
| footer | 41 | `0` (all zero in every captured cell) |

Cell total: 49 + 32 + 712 + 41 = **834 bits**.

The **only** varying bit in the 49-bit header is **bit 46** (mask `0x400000000000`). The remaining
48 bits (`0x30C2D1703186` masked out at bit 46) are constant across every cell of every captured
packet.

### The 88-char path

`88` = a **63-char constant prefix** + a **25-char uppercase-alphanumeric id**:

```
/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/XXXXXXXXXXXXXXXXXXXXXXXXX
|---- 63-char constant prefix -----------------|------------------ 25-char id -------------|
```

The prefix is always `/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/` (the
`12`-byte `_Generated_` marker is what `BunchScanner.DetectServerUpdateLevelVisibility` keys on).
The id is a `25`-char uppercase A–Z / 0–9 string, one per streaming sub-level. The 89th byte is a
NUL terminator; the wire length field is therefore `89` (= 88 + 1).

### Per-cell flag@46 — observed pattern (semantic inferred, **not** IDA-confirmed)

The flag bit 46 is a per-cell 0/1. Observed in the capture:

- **964B packet #19**: `[0, 0, 0, 0, 0, 1, 1, 1, 1]` (first five cells clear, last five set).
- **964B packets #21/23/25/27/29**: all nine cells set → `[1, 1, …, 1]`.
- **130B packets** (single cell): `[1]`.

A reasonable reading is *0 = newly visible / changed, 1 = re-affirmed (still visible)*, so packet
#19 reflects a state change that later stabilizes to all-set. **This semantic is inferred from the
transition, not confirmed by IDA**; the wire facts (bit position, the two header values, the
per-cell pattern) are capture-verified.

## Termination (both sizes)

After the last cell: an AoC sentinel `1` bit, then the UE5 `AddTermination` (`1` bit + zero-pad to
byte boundary). The reader sees **9 trailing bits** with value `0x3` (`0b000000011` = the two
meaningful `1` bits + 7 pad bits) for both the 964B and 130B packets.

## Per-packet sequence table (the 11-fixture capture window)

`transport seq − check seq = 5134` is constant across all 11 packets.

| Packet | Size | transport seq | check seq | cells |
|--------|------|---------------|-----------|-------|
| #19 | 964 | 6080 | 946 | 9 |
| #20 | 130 | 6081 | 947 | 1 |
| #21 | 964 | 6082 | 948 | 9 |
| #22 | 130 | 6083 | 949 | 1 |
| #23 | 964 | 6084 | 950 | 9 |
| #24 | 130 | 6085 | 951 | 1 |
| #25 | 964 | 6086 | 952 | 9 |
| #26 | 130 | 6087 | 953 | 1 |
| #27 | 964 | 6088 | 954 | 9 |
| #28 | 130 | 6089 | 955 | 1 |
| #29 | 964 | 6090 | 956 | 9 |

The two sizes alternate every packet; each carries a different set of sub-level ids. All 11 decode
to `BitDiff.Passed` (see oracle below).

## ServerMove request (heuristic-derived, **DoD deferred**)

`ServerMove` is the client's per-tick movement message. **No movement datagram was captured**, so
only the parts pinned by the `BunchScanner.DetectServerMove` heuristic are ground truth; the rest is
a structural assumption and its `BitDiff` oracle is deferred until a movement capture exists.

Ground-truthed (via the heuristic):

- **unreliable, non-control** bunch (bReliable=0, bControl=0) with **BunchDataBits = 230**.
- A **36-bit timestamp** in the payload: `ts_lo` = 32 bits (payload bytes 7–10, little-endian),
  `ts_hi` = 4 bits (payload byte 11 & `0x0F`) — i.e. payload bits `[56, 92)` LSB-first,
  `ts = ts_lo | (ts_hi << 32)`.

The emitter (`ClientServerMoveEmitter`) assumes, **not** verified against a capture:

- channel index `3`, `EName[102] = Actor`, reliable bit `0`, and the same 152-bit transport header
  (all inherited from the C→S game-data grammar above).
- the timestamp sits at payload bit offset `56` with the remaining `194` payload bits (the position
  / rotation / velocity fields) zeroed. The real field layout of those 194 bits is unknown.

The emitter/reader pair is self-consistent (round-trips the timestamp, magic, channel, and
BunchDataBits), which the test suite asserts; that proves internal consistency only, **not** wire
correctness.

## Detection heuristics (ground truth, unchanged)

`BunchScanner` in `src/Aoc.GameServer/Wire/BunchScanner.cs` is the runtime detector for both RPCs.
These heuristics are the **pre-existing ground truth** this doc documents — they are **not**
superseded; the emitter/reader below are the independent re-encoders they validate against.

- **`DetectServerUpdateLevelVisibility`** — a payload of at least 32 bytes containing the 12-byte
  ASCII marker `_Generated_`; the sub-level name is the printable run from that marker up to the
  first non-printable byte. This is the key that distinguishes a SULV bunch from any other
  reliable channel-3 traffic.
- **`DetectServerMove`** — an unreliable, non-control bunch with `BunchDataBits == 230`, from which
  it extracts the 36-bit timestamp exactly as described above.

## Emitter / reader / oracle

- **Emit side:** `ClientSulvEmitter.Build` (`src/Aoc.GameServer/Wire/ClientSulvEmitter.cs`) and
  `ClientServerMoveEmitter.Build` (`src/Aoc.GameServer/Wire/ClientServerMoveEmitter.cs`).
- **Read side:** `ClientSulvReader` (returns the per-cell flag + path) and `ClientServerMoveReader`
  (recovers the 36-bit timestamp). Both live in `src/Aoc.GameServer/Wire/`.
- **Oracle:** `CsGameplayBitDiffTests` in `src/Aoc.GameServer.Tests/` —
  `Sulv_FullDatagram_BitDiff_Passed` is parameterized over all 11 fixtures and asserts
  `BitDiff.Compare(fixture, emit, …, startBit:0).Passed` with `FirstDiffBit == -1` over the full
  datagram; `Sulv_ReaderRoundTrip_MatchesFixture` checks the reader against the same fixtures; the
  ServerMove tests are self-consistency only (deferred, no capture).

## Fixtures and capture provenance

- **Fixtures:** `src/Aoc.GameServer.Tests/Resources/cs_sulv_pkt{19,21,23,25,27,29}_964.bin`
  (6×964B) and `cs_sulv_pkt{20,22,24,26,28}_130.bin` (5×130B) — the raw `hex=` bytes of packets
  `#19…#29` from the live C→S capture log under `Debugging/output/` (regenerable, gitignored).
- **Semantic models:** `CsSulvFixtureModels` holds the per-fixture sequence counters, cell flags,
  and 25-char ids (the constant 63-char prefix is factored out) — the *content* the emitter
  re-encodes. No byte-level capture data is stored there.
