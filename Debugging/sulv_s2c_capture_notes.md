# S2 — S>C world-visibility traffic in the July capture (2026-09-30, decode pass 2; 2026-10-01 pass 4-5)

> Status: IN PROGRESS. Owner: this file (working notes); STATUS.md carries the current-state line.
> Tools: `Debugging/s2_extract_sulv_acks.py` (output `Debugging/output/s2_ack_candidates.txt`),
> `Debugging/s2_decode_export_full.py` (full export-section decode),
> `Debugging/s2_decode_deltas.py` (bunch walk + delta probes),
> `src/Aoc.GameServer.Tests/S2CaptureProbe.cs` (strict-parser probes, temporary).

## Capture framing (SOLVED pass 2; CORRECTED pass 4 — 2026-10-01)

`replay_data.bin` (7,774,313 B, Jul 9; identical copy at
`src/Aoc.GameServer.Tests/Resources/replay_data.bin`):

- file header 34 B: magic `0x52504C59` ('RPLY') + version(4) + count(4) + 22 more bytes.
- per record: `ts(4) size(2) seq(2) ack(2) bunch_start_bit(2) bunch_bits(2)
  has_pkt_info(1) has_srv_frame(1) frame_time(1) jitter(2) hist_count(1)` = 19 B, then
  **`[marker byte 0x01][the datagram, size bytes]`**. (Pass 2 read `[payload = size B]` +
  "one trailing gap byte" — WRONG SPLIT: the gap byte is the datagram's LAST byte; the
  record is 19 B + 1 marker + size datagram bytes. The EOF walk still validated because
  the total is the same.)
- **bit coordinates are DATAGRAM coords (marker EXCLUDED)**: `bunch_start_bit` (bsb) = the
  transport-prefix end = the bunch-stream start (pkt#62: bsb=162, header [162,213) = 51 bits).
- **bdb is EXACT**: bunch data = [dstart, dstart+bdb), and dstart+bdb lands exactly on the
  sentinel+termination (pkt#62: 213+7329 = 7542, then `11` = AoC sentinel + UE5 termination
  as the final 2 bits). The pass-3 "bdb over-counts ~6-7 bits" claim was an artifact of the
  missing last byte + marker offset compounding — RETIRED.
- Stripping the marker + starting the walk at bsb parses 456,819 clean bunches across the
  29,010 packets (4,950 packet-walk failures = desync/edge cases, ~1%).
- Verified `PacketParser` header grammar confirmed against the capture (ch14 open decodes
  field-perfect); `SerializeInt(v,1024)` = fixed 10 bits; SIP = 8-bit chunks LSB=cont.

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

## ch14 — the world-streaming channel (see pass 5 below for the corrected population)

- The ch14 **open** (pkt#62, the first `_Generated_`-carrying packet): `ch=14 rel=1 ctrl=1
  open=1 paused=0 pme=1 chSeq=954 name='EName[102]' bdb=7329` — an ACTOR-OPEN on ch14 with
  the export section (pme=1) carrying the sub-level actors' path chains. chSeq=954 = the
  SPAWN-era mirrored base (the same base the ch3/ch4/ch5 spawn opens used in the trace era:
  "CheckSeq 954-957") — so ch14 opens with the player spawn, not later.
- The export section = NetGUID path-chain registrations (each string =
  `[len32][ascii+NUL]`, the path form the client's `RegisterNetGUIDFromPath_Client`
  consumes): `/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/XXXXX` (num=0)
  -> `Verra_World_Master` (19 B, num=0) -> `PersistentLevel` (16 B, num=0) ->
  `StaticMeshActor_UAID_...` (num varies per actor) -> `StaticMeshComponent0` (num varies).
- Full corrected population: pass 5 below.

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

## Pass 4 (2026-10-01): the ch14 open's export section = OUR EXACT FORMAT, all 7 entries

Decoding the ch14 open (pkt#62) with OUR `PackageMapExporter` entry format —
**`[GUID 128b][flags BYTE 8b (bit0 bHasPath / bit1 bNoLoad / bit2 bHasChecksum)]
[recursive outer chain, deepest-first, each with its own path][path FStringAnsi][checksum u32]`**
— decodes ALL SEVEN entries; the section ends at exactly 213+7329 = 7542 (bdb-exact), the
final 2 bits = sentinel+termination. **IDA-CONFIRMED**: `sub_42740F0` =
`UPackageMapClient::InternalLoadObject` (located as the sole caller of
`RegisterNetGUIDFromPath_Client` = sub_427EF30) reads exactly this form: GUID 128b → flags
byte (read when ObjectId==1 or inside an export bunch, the `a1+336` gate) → if hasPath:
recursive outer FIRST, then path FString, then checksum u32 if bit2; ObjectId==0 = null
outer terminator (no flags byte); depth cap 16; checksum mismatch on a CDO = fault code 10.

Export section @213: `[bHasRepLayoutExport=0][count=7]`, entries (datagram bit coords):

- **entry 0** — the Goblin CDO pair (the sub-level actor's archetype!), with REAL PATHS:
  `0x6d5b8b6e7a3ddd97` sid=0 (`Default__Goblin_LanguidGoblin_C`, ck=0x2cdc5b6, flags=0x05)
  <- outer `0x80174ae97588a7f3`
  (`/Game/DesignAssets/Population/NPC/Humanoid/Goblin/Goblin_LanguidGoblin`, ck=0, 0x05)
  <- NULL.
- **entry 1** — the map chain: `0xe42f6afe6ac5e219` (PersistentLevel) <-
  `0xe66eea9dcf2327d1` (Verra_World_Master) <- `0xb359315214b240a7`
  (`/Game/Levels/Verra_World_Master/Verra_World_Master`) <- NULL. flags=0x07 each, ck=0.
- **entry 2** — the sub-level actor chain:
  `0xb696ff7adc050ccf` (StaticMeshComponent0, ck=0x4eb8f256) <- `0x5ffb31fca65eb43f`
  (StaticMeshActor_UAID_10FFE031F22CCF2E02_1133202162, ck=0xac6f1251) <- `0x7dc225815cc1bab1`
  (PersistentLevel) <- `0xf2cfd41aefdc5f4b` (Verra_World_Master) <- `0xd89a8330ddb3d3c3`
  (**`/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/8QBJMDQKE4BW37Y72ZP3JC8D6`**
  — the sub-level's REAL package path, outer=NULL) <- NULL. flags=0x07 each.
- **entries 3-6** — FOUR AoC COMPONENTS of actor `0x92610` (ObjectId 599568, **sid=61**,
  rnd=961225289), each `[GUID 128b][flags 0x07][outer 0x92610 flags=0x06 (bNoLoad, NO path,
  136 b)][path][checksum u32]`:
  - `0x92616` `AlignmentComponent` ck=0x3fbd829c
  - `0x92618` `InteractInfo` ck=0xe2e9ad91
  - `0x9261A` `BaseCharacterInfo` ck=0xcc5f18a9
  - `0x9261C` `CombatInfo` ck=0x38e78c41
  (0x92610 itself is NOT registered here — flags 0x06 = no path; it was registered earlier.)
- The ch14 open bunch is **export-ONLY**: the whole bdb is the export section; no content
  blocks, no SNA after it. Header (51 b): ctrl=1 open=1 paused=0 rel=1 SIP(14) pme=1 mbg=0
  partial=1(initial) SI(chSeq=954,1024) cef=0 final=0 name=hardcoded EName[102] SI(bdb,8224).

## Pass 5 (2026-10-01): the ch14 population, REWRITTEN by the corrected framing

Walking all 29,010 packets from bsb (datagram coords) with the verified header grammar
(456,819 clean bunches), the ch14 population is COMPLETELY different from the pass-1
misframed survey — the "bdb=62 x249 / 31 x168 / 2816 x220 / 384 x54 / reliable chSeq
19..827" table was an artifact. The REAL ch14 population:

| Form | Count | What |
|------|-------|------|
| open, rel, chSeq=954, partial-initial, bdb=7329 | 1 | export-ONLY actor-open (the 7 entries above) |
| partial-initial+FINAL (complete single-fragment chain), UNRELIABLE, bdb=4923 (pkt#128) | 1 | content fragment right after the open |
| partial-MIDDLE, rel, chSeq=827, bdb=2965 (pkt#341/718/1008) | 3 | the SAME middle fragment re-sent 3x — never acked, NO final fragment in the whole capture |
| unreliable bdb=31 | 6,227 | ~2 Hz periodic delta; content 31 b: `[SI(handle=85,1024)][SIP n=6 or 2][zero value]` (one bit toggles) — PARTIALLY decoded, grammar not pinned |
| unreliable bdb=152..228 (192/164/228/152/225/204/216/213) | ~159 | structured property deltas of the ch14 actor (long common prefixes across forms) |

## The 7x ch3-reliable bdb=174 bunches — CLASSIFIED (not the SULV ack)

All 7 decode cleanly as `[17-bit V3 property header 01100111000100000][handle=520
SI(2048)][SIP(130)][130-bit value]` = 173 bits + 1: a per-update PC property delta whose
value = `[export bit=1][128-bit freshly-minted FIntrepidNetworkGUID][1 trailing bit]`
(ObjectId ~0x41A4DAE6..., sid ~0xBE27F501, rnd ~0x82D974C1 — a NEW dynamic GUID each time;
chSeqs 68, 169, 170, 172, 177, 178, 181 across the session). Handle 520 on the PC layout is
unidentified. NOT `ClientAckUpdateLevelVisibility`, NOT possession (handle 90) — the real
server barely used ch3-reliable during streaming, as suspected.

## What this means for the emulator

The streaming gap in our live runs is that we never open/stream **ch14**. The rebuild:

1. Open ch14 with the spawn burst: actor-open (ctrl=1 open=1 rel=1 partial-INITIAL,
   pme=1, EName[102]) with chSeq from the S1 tracker, carrying the export section with the
   7 entries above in OUR `WriteExportEntry` form (live-proven; the capture's entries match
   it exactly; section = bdb-exact with sentinel+termination as the last 2 bits).
2. Follow with the pkt#128-style complete content fragment (partial-initial+final,
   unreliable, bdb=4923) — content TBD (see remaining).
3. The C++RE SULV ack (`ClientAckUpdateLevelVisibilityBuilder`) stays DEFAULT-OFF — the
   capture shows the real server barely used ch3-reliable traffic during streaming.
4. Live-test FIRST with just (1) (+ optionally 2): the client's log will name whatever is
   still missing before we decode the 31-bit/medium delta grammar against IDA.

## Remaining (next decode pass)

1. The pkt#128 bdb=4923 content fragment (the sub-level actor payload that follows the
   exports) — the main remaining decode for the emission rebuild.
2. The bdb=31 (~2 Hz) and bdb=152..228 delta grammar — IDA on the AoC ch14 receive handler
   (the 31-bit partial decode suggests `[SI(85,1024)][SIP n][zero value]`); NOT on the
   critical path for the first live gate.
3. Whether the chSeq=827 middle-fragment chain ever completed (3 re-sends, no final) —
   possibly the capture session itself had incomplete streaming.

## LIVE RUN 1 (2026-10-01, default flags): the ch14 open WORKED end-to-end

Client log evidence (ClientLogs/AOC.log):

- "Created channel 14 of type Actor" + "UPackageMapClient::ReceiveNetGUIDBunch end.
  BitPos: 7329" — the ENTIRE export section consumed bit-exactly.
- ALL 7 entries registered via RegisterNetGUIDFromPath_Client (Goblin CDO pair with real
  DesignAssets paths, map chain, `_Generated_/8QBJMDQKE4BW37Y72ZP3JC8D6` chain, the 4 AoC
  components of actor 0x92610). ZERO path-mismatch / checksum faults.
- +7 s: "Newly mapped outer ... `_Generated_/8QBJMDQKE4BW37Y72ZP3JC8D6` removing from
  pending" x4 — the sub-level package MAPPED client-side (first time ever).
- THE SULV STORM ENDED EXACTLY AT THE MAPPING (88th request 17:38:19.95 vs mapping
  19.4-19.5). The per-request SULV ack is DEAD as a gate concept — the ch14 export
  registration is what retires the requests.
- Remaining failure: the ch14 chain parked ("Received New partial bunch. It only contained
  NetGUIDs. Channel: 14 ... NumBits Total: 0. NumBytes Left: 0. Rel: 1") — the partial-FINAL
  fragment never arrives; at 17:38:42 the client's World Partition unloaded an unconfirmed
  streaming level (`NotifyStreamingLevelUnload` for a DIFFERENT `_Generated_/1EWSR...`).
- KEY: the capture's own open chain (chSeq=954) ALSO never completes — the final fragment is
  NOT in replay_data.bin (only 3 re-sent mbg partial-MIDDLE bunches chSeq=827). The
  completion is therefore FIRST-PRINCIPLES: `WorldStreamingEmitter.BuildCh14FinalBunch` =
  partial-FINAL carrying ONLY the SNA of actor 0x92610 (archetype = the Goblin CDO, level =
  PersistentLevel, no transform, no properties).

## Decode ground gained (pass 6, same day)

- The ch14 deltas = PLAIN PROPERTY-CHANGE streams via sub_3F2DC60 =
  ReadFieldHeaderAndPayload: `[handle SI(handle, Max)][NumPayloadBits chunked-varint
  (8-bit chunks, bit0=cont)][payload]`. The 6227x bdb=31 bunches decode as handle=85
  (SI 1024 -> 10 bits), NumPayloadBits=6/2 (the toggling bit), payload=6/0 — the ~2 Hz
  update of the channel actor. The medium bunches (152-228 b) = 2-3 property changes.
- pkt#128's 4923-bit paused+mbg complete bunch = the same property form with GUID-valued
  properties (must-be-mapped).
- IDA anchors: sub_3F2F820 = the actor-channel content loop (sub_3F2DC60 per property ->
  RPC sub_3F33E80 / command sub_44E4620); the "It only contained NetGUIDs" log lives in
  sub_3F32E00 (the partial reassembly, mapped 2026-09-13).

## Remaining

1. LIVE RUN 2: does the final fragment complete the chain and bind the Goblin actor?
   The client log names the class construction (or what it wanted instead).
2. If the Goblin binds: stream the property deltas (handle 85 SI-1024 form) to keep the
   actor alive — and check whether terrain now persists (the unload trigger).
3. The ch3-reliable chSeq gaps in the capture (954-999 then 3/53/57...) = channel-counter
   resets worth understanding (map travel? channel re-open?) — low priority.

## LIVE RUN 2 (2026-10-01, default flags): THE CHAIN COMPLETED — the Goblin BOUND

- "Merging Partial Bunch: 388 Bits" -> "Completed Partial Bunch. Channel: 14 ChSequence: 766"
  -> **"ReceivedNextBunch: Channel now fully open. ChIndex: 14"**.
- SerializeNewActor: actor 0x92610 (loaded NULL first — unmapped until RegisterNetGUID_Client
  binds it), archetype Goblin_LanguidGoblin_C LOADED FROM ITS REAL PATH, level PersistentLevel
  -> **"SerializeNewActor END: Finished Serializing. Actor: Goblin_LanguidGoblin_C_2147479012"**
  -> SetChannelActor(ChIndex 14) -> replicator created. The AoC character system ran against
  it ("Relationship between PlayerPawn_C... and Goblin_LanguidGoblin_C... is undefined").
  Lived ~45 s to a clean user exit.
- `_Generated_` packages mapped again (+7 s). QuotaLimit -> DisconnectCountdown (the
  RepIndex-error-rate quota at the possession/name bunch) -> Deescalate -> PersistentFault.
  Non-fatal.
- SOLE REMAINING BLOCKER: zero terrain — World Partition grants never arrive; the client
  unloads unconfirmed cell levels ~22 s after mapping them (NotifyStreamingLevelUnload for
  _Generated_/1EWSR..., a different sub-level than the one we register).

## NEXT (the grant decode)

`ClientAckUpdateLevelVisibility` as a REAL ch3 RPC:
- the dispatch table already names **0xBE97 = ClientAckUpdateLevelVisibility** (16-bit RPC
  identifiers; 0xBFFA=ClientSetHUD, 0xBFD0=ClientSetCameraMode, 0xBF8E=ClientRestart — see
  docs/ida/TRACE - ch3 Command Dispatch.md).
- the failed 2026-09-30 attempt sent the C++RE raw dispatch-byte form as bunch content
  (client parsed it as content blocks -> "ReadContentBlockPayload FAILED"); the missing
  piece is the RPC-CALL FRAMING: **sub_3F33E80 = ReceivedRPC** (3,355 B, 192 blocks,
  called from the content loop sub_3F2F820 when a content block has bit0=1) — decode how it
  identifies the function (0xBE97) and reads the ack's params (C++RE game_server.h params:
  package name + transactionId + visibility, possibly prefixed by the 0x0E message-type byte).
- then build the RPC-form ack, live run 3: the grant should stop the World Partition unloads
  and let terrain stream.
