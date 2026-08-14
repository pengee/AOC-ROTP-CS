# Correlated NetGUID Export Schema — Client Log ↔ Fixture Decode

> Status: VERIFIED (2026-07-30/31). Produced by `Debugging/correlate.py` joining the
> client NDJSON log (via `Debugging/log_analyzer.py` phase outputs) against the
> replay-decode output (regenerable from
> `src/Aoc.GameServer.Tests/Resources/replay_data.bin`).
> Machine-readable outputs: `Debugging/output/schema/*.json`.
>
> ## ⚠️ VERIFIED CORRECTION (2026-07-30) — SUPERSEDED (2026-08-03/07/12)
>
> This banner's "V3 @4011" bit-walk and its "no block-level SIP in any verified block"
> conclusion are superseded — see `## Superseded` below (owners: `wire/ReplicationGrammar.md`
> §2.2 and `wire/V3_Spawn_Wire_Format.md`). Still valid from that walk: LSB-first SIP
> continuation (bit 0 = more bytes), `WritePackedUInt32` (MSB-first) as the root cause of
> `ContentBlockFail`, and the `[0][1]` actor-root 1-bit encoding flag (compact
> `SerializeInt(37)` handles vs full SIP command tree
> `[ReadSip(cmdPlus1)][ReadSip(valBits)][value]`).
>
> The pre-correction block interpretations in §3.2 are preserved below for historical
> reference. They are marked as **SUPERSEDED**.

## Superseded

- **"No block-level SIP in any verified block (0–10)"** (2026-07-30 bit-walk, the banner
  above) — wrong. 2026-08-03 live x64dbg parse (15,685/15,685 content-block batches): every
  normal `[0x]` block reads `SIP(NumPayloadBits)` at the caller
  (`ReadContentBlockPayload` @0x3F2DC35); the no-SIP paths are the IDA `*a3==1`
  dynamic-creation branch (dead in practice) and the `bObjectDeleted` destroy path. Owner of
  record: `wire/ReplicationGrammar.md` §2.2.
- **"V3 @4011" 11-block table** (blocks 0–10, clean parse ends @4372; the banner above) —
  misparse of the 197-bit `SerializeNewActor` spawn-info tail (3929..4125): bit 4011 is inside
  the tail, not at the first block. The region is exactly 2 blocks: destroy `[0][0]` (140 b)
  + actor-root `[0][1]` SIP(88) (106 b), closing @4372 in the fixture frame. Owners of
  record: `wire/V3_Spawn_Wire_Format.md` and `wire/ReplicationGrammar.md` §3.1.

## 1. Objective

Provide a **binary-log-verified schema** of the Server→Client NetGUID export path for the
live-replay capture, so the synthetic spawn path (`PcV3BlockGenerator`) can be compared
byte-for-byte against what the real client accepted. This is the schema-only phase;
the byte-diff verifier is deferred until this schema is reviewed.

**User directive governing this work:** no guessing, no manual structure-fitting. If the
data is missing, stop and gather it (more logging or analysis). Every field below comes
from client log evidence (LogNetPackageMap / LogNetSubObject / LogIntrepidNet) joined to
fixture bytes on an exact key — not from packet inspection heuristics.

## 2. Method

### 2.1 Sources

| Source | Path | Role |
|--------|------|------|
| Client log | `ClientLogs/AOC.log` (22,120,595 B, NDJSON, frames 0-999) | Ground truth for what the client actually processed |
| Log analyzer | `Debugging/log_analyzer.py` (15 phases) | Parses AOC.log into `Debugging/output/*.json` |
| Fixture decode | replay-decode output (29,010 packets, regenerable) | Server-side packet bytes as decoded by the replay-decode pipeline (input: `src/Aoc.GameServer.Tests/Resources/replay_data.bin`) |
| Correlator | `Debugging/correlate.py` | Joins the above on **(ChIndex, ChSeq)** and emits schemas |

### 2.2 Join key

The join key is **(ChIndex, ChSeq)**. **PacketId is NOT a join key** — the client's
PacketId and the fixture packet seq are offset by a measured **drift of +2** for the PC
channel (client PacketId 14289 vs fixture seq 14287; client 14864 vs fixture 14862 at
chSeq 999). Drift is emitted as a diagnostic only.

> **⚠️ VERIFIED 2026-08-07 (provenance T2, x64dbg trace × T0 fixture):** the drift is now
> resolved to a closed-form formula — `clientPacketId = InitialSeq(14265) + 4 (NMT
> Challenge/Welcome/2 keepalives) + nonKeepaliveIndex(pkt)`. The "+2" above is only the
> asymptotic value for later packets; the real offset is +4 at pkt#0 (14269), +3 at pkt#2
> (14270), and +2 thereafter. Verified anchors (exact): pkt#0→14269 ch0/954, pkt#2→14270
> ch0/955, pkt#22→14289 ch3 seq 954–957 (4 bunches), pkt#81→14348 ch19/957. Fixture oseq
> is NOT a valid alignment key (3,494 packets span only 2,141 oseq values — oseqs repeat
> and gap). Client PacketId = emulator OutSeq (compressed: keepalives with bunch_bits==0
> do NOT advance it). Also confirmed: the client **consumes PacketIds for packets whose
> content it drops** (pkt#4–21 → 14271–14288 logged zero "Received" lines) — a missing
> client log line is NOT evidence the packet was absent. Detail:
> `docs/evidence/replay_alignment_T2.md`.

The fixture decoder's channel labels are unreliable for export sections (it reads the
export count as a channel index, producing e.g. `ch=85` for what the client counts as
ChIndex 4). ChSeq is the reliable discriminator on both sides.

> **⚠️ VERIFIED 2026-08-07 (provenance T2, x64dbg trace):** the client's `Received:
> Channel[%d]` prints the **LOCAL remapped channel index**, not the wire channel — the
> client keeps a name-keyed wire→local hash table (IDA `a1+6656`, "Adding channel
> mapping %d to %d" @0xA9D16C8). Confirmed in the trace: wire ch85→local ch4, wire
> ch15753→local ch19. A `(ChIndex, ChSeq)` join against the client log is therefore a
> join on (local channel, per-channel seq), and cross-checking wire-vs-local index
> requires the name-keyed remap populated on ActorOpen bunches.

### 2.3 Outputs

`Debugging/output/schema/`:

| File | Contents |
|------|----------|
| `netguid_export_schema.json` (1,718,980 B) | Per-channel export sections; per-entry object_id / path / outer_guid / load_result |
| `bunch_schema.json` (1,589,215 B) | Per-channel bunch lifecycle: receive / merge / complete events with bits, CRC, bytesLeft |
| `subobject_schema.json` (42,466 B) | Per-channel sub-object instantiations (class, outer, chSeq, packet_id) |
| `serialization_schema.json` (2,273,827 B) | Per-channel serialize_object NULL/path events, serialize_new_actor, network_checksums |
| `channel_open_schema.json` (2,073,981 B) | Per-channel actor class + fixture bunch listing |
| `_summary.json` (12,070,468 B) | Aggregate counts |

Correlation coverage: **362 channels** (359 with an actor, 359 with export sections,
51 with sub-objects, 88 with fixture joins), 1,018 export sections, 4,915 export entries,
1,598 NULL / 4,754 path serialize-object events.

## 3. Verified PC open (channel 3) — the anchor case

Re-derived from the schema and asserted by `Debugging/verify_schema.py` (12/12 PASS).

### 3.1 The 4 fixture bunches

Fixture Packet #22 (seq 14287, raw 784 B, bunch_start_bit 162, bunch_bits 6104) carries
the entire PC actor open as **4 bunches**:

| bunch | kind | bits | chSeq |
|-------|------|------|-------|
| 0 | ActorOpen (1I-, partial) | 3545 | 954 |
| 1 | PartialCont | 1314 | 955 |
| 2 | GUIDExport | 873 | 956 |
| 3 | PartialCont | 173 | 957 |

First payload bits of the packet region after the bunch header: gate bit `0`, then the
plain int32 export-table count **3** for chSeq 954 (the byte-aligned `06 00 00 00` seen
in dumps is the gate-bit artifact `3<<1` — the count is not shifted; see
`NetGUID_Exports_Wire_Format.md`). Matches the `ReceiveNetGUIDBunch 3 NetGUIDs` count
below.

### 3.2 Client-side export sections (frame 786, PacketId 14289)

**chSeq 954** — `ReceiveNetGUIDBunch 3 NetGUIDs` header, then 13 entries. Path
registrations in verbatim client order:

| # | Path | ObjectId |
|---|------|----------|
| 1 | `/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP` | 4074085207143396457 |
| 2 | `Default__AoCPlayerControllerBP_C` (outer 4074085207143396457) | 3503756484819958835 |
| 3 | `/Game/Levels/Verra_World_Master/Verra_World_Master` | 12923414834320654503 |
| 4 | `Verra_World_Master` | 16604466839667550161 |
| 5 | `PersistentLevel` | 16442478405498561049 |
| 6 | `/Script/GameSystemsPlugin` | 158953490572197689 |
| 7 | `GlobalGMCommands` | 485698175673737329 |

The remaining entries in this section are `loaded NULL` probes (failed
`InternalLoadObject` — expected for path-only registrations).

**chSeq 955** — `SetChannelActor (ChIndex: 3)`: NetGUID `ObjectId: 10341530 | ServerId: 60
| Randomizer: 1860730596`. `SerializeNewActor START` → `END` for
`AoCPlayerControllerBP_C_2147478917`. Then
`ReadContentBlockHeader: Instantiating sub-object. Class: GlobalGMCommands` (outer = PC).
Three serialize-object NULL probes: obj 10341530, 10341528, 10341532 (all ServerId 60).

**chSeq 956** — `ReceiveNetGUIDBunch 1 NetGUID` → `/Game/UI/Widgets/BP_AOCHUD`
(7805116325763694055) and `BP_AOCHUD_C` (8463636446363390223).

**chSeq 957** — completion of the 173-bit bunch (CRC 0x29010439, bytesLeft 22).

### 3.3 Bunch lifecycle from `bunch_schema.json`

| event | chSeq | bits | netguids_only | CRC | bytesLeft |
|-------|-------|------|---------------|-----|-----------|
| receive | 954 | — | true | — | — |
| merge | 954 | 1314 | — | — | — |
| complete | 955 | 1314 | — | 0xEC55E9FC | 165 |
| receive | 956 | — | true | — | — |
| merge | 956 | 173 | — | — | — |
| complete | 957 | 173 | — | 0x29010439 | 22 |

Later content bunches on ch3 follow a 7616-bit merge pattern; chSeq 964 completes at
25,833 bits (CRC 0xE72A78D5), then steady 1,965-bit completes.

### 3.4 Network checksums (ch3, from `serialization_schema.json`)

| Path | checksum |
|------|----------|
| `/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP` | 0 |
| `Default__AoCPlayerControllerBP_C` | 1801619740 |
| `/Game/Levels/Verra_World_Master/Verra_World_Master` | 0 |
| `Verra_World_Master` | 0 |
| `PersistentLevel` | 0 |
| `/Script/GameSystemsPlugin` | 0 |
| `GlobalGMCommands` | 3400199742 |
| `/Game/UI/Widgets/BP_AOCHUD` | 0 |
| `BP_AOCHUD_C` | 2892960337 |

Only CDO/archetype paths carry non-zero checksums — consistent with UE5
`PackageMapExporter` (archetype checksum registry).

### 3.5 Corrected V3 Block Topology (supersedes §3.2 old interpretations)

The verified block stream from `captured_pc_spawn_reassembled.bin` (608 B, pkt#22):

| Block | Start Bit | Shape | Bits | Verified Content |
|-------|-----------|-------|------|-----------------|
| 0–3 | 4011/4024/4037/4050 | `[0][0]` stubs | 13 each | No payload, no block SIP |
| 4 | 4063 | `[0][0]` SIP(1) stably=1 | 11 | No block SIP |
| 5–7 | 4076/4089/4102 | `[0][0]` stubs | 13 each | No payload, no block SIP |
| 8 | 4115 | `[0][0]` SIP(33) | 13 | Stub — NOT `[0][1]` 8-bit actor-root |
| 9 | 4126 | `[0][0]` + 128-bit GUID | 140 | Obj=169435597217, Srv=983040, Rnd=532217856; stably=0, bNew=1, byte `0xEE` |
| 10 | 4266 | `[0][1]` + SIP(88) | 106 | 88-bit actor-root payload @4284..4372 — NOT `[1][1]` RepLayout |
| 11+ | 4372 | — | — | Capture garbage/truncation |

**SIP encoding fix (2026-07-22):** All SIP fields use **LSB-first** continuation
(bit 0 = more bytes follow). The C# `Ue5BitWriter.WriteSip` implements this correctly.
`WritePackedUInt32` (MSB-first, continuation bit 0x80) was the root cause of
`ContentBlockFail` — do NOT use it for SIP fields.

**Actor-root dual-format:** The `[0][1]` actor-root payload starts with a 1-bit flag:
- Flag 0: Compact `SerializeInt(37)` handles, type-determined values (Block 8)
- Flag 1: Full SIP command tree `[ReadSip(cmdPlus1)][ReadSip(valBits)][value]` (Block 14)

**Handle format:** `SerializeInt(handle, MAX=37)` — 6 bits per handle (ceil(log2(37))=6).
Handle 0 = terminator. Valid handles: 1–36.

### 3.6 Post-V3 RepLayout Root Cause (ContentBlockHeaderObjFail)

The `ContentBlockHeaderObjFail` error is a **secondary cascade** from an earlier failure:

```
Post-V3 loop calls ReadPropertyChangeHeader (sub_3F2DC60)
  └─ Reads handle via vtable[0x190] SerializeInt
  └─ Reads SIP(NumPayloadBits) via vtable[0x198]
  └─ Reads value via sub_14F5CB0
  └─ ReadFieldHeaderAndPayload FAILS → bunch error flag at a2[41] & 2

Next V3 block iteration calls ReadContentBlockHeader (sub_3F2C340)
  └─ Detects error flag
  └─ ContentBlockHeaderObjFail (secondary, diagnosable symptom)
  └─ Channel teardown
```

**Root cause — structural:** The Post-V3 RepLayout data must sit as **RAW trailing bits
AFTER the V3 block stream**, accessible to the handle loop at `sub_3F2F820`. The generator
wraps it inside a `[0][1]` V3 block (block 16), so it's consumed by the actor-root parser.

**Secondary issue:** The handle encoding `MAX` must match the chunk state (`max = *chunk + 1 + chunk[10]` ≈ 193 for the first chunk). The generator hardcodes `WriteSerializeInt(handle, 37)` which produces different bit patterns for the same handle value.

**Fix:** (1) Move Post-V3 data outside V3 blocks, (2) use correct MAX from the PC's actual chunk state, (3) block 16 in the clean capture is a `[0][0]` stub — the 524-bit GlobalGMCommands sub-object only appears in truncated-tail interpretation (**HYPOTHESIS**).

### 3.7 Block 10 Inner Structure (from `pc_v3_blocks.json`)

> **⚠️ SUPERSEDED (2026-08-01):** This subsection came from the old misaligned walker.
> The verified topology in **§3.5** establishes block 10 @4266 as a **`[0][1]` actor-root
> + SIP(88) + 88-bit payload (106b)** — NOT a `[1][1]` nested group carrying 6 sub-objects.
> The "inner blocks" table below is stale and should not be used for the grammar.

Block 10 carries 6 nested inner blocks (sub-objects):

| Inner | Header | Description |
|-------|--------|-------------|
| 0 | `[1][0]` | Stably-named, subGuid=1, stable=0 |
| 1 | `[0][0]` | Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=0 |
| 2 | `[0][0]` | Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=0 |
| 3 | `[0][0]` | Dynamic, subGuid=64, stable=1, dyn=1, classObjId=0, hasPayload=0 |
| 4 | `[0][0]` | **Dynamic, subGuid=0, stable=0, dyn=0, hasPayload=1** — possession payload carrier |
| 5 | `[0][0]` | Dynamic, subGuid=103731451, stable=0, dyn=0, hasPayload=0 |

Inner block 4 is the possession data carrier: a null dynamic sub-object whose payload is
the AOC-intrepid field commands (ClientRestart handle 45, CIC handle 173, PlayerState link handle 13).

### 3.8 JSON Schema Metadata (from `pc_v3_blocks.json`, `pc_v3_fields.json`)

The machine-readable schemas (`docs/archive/INFO - pc_v3_blocks.json`,
`docs/archive/INFO - pc_v3_fields.json`) provide additional block metadata:

- **block_kind**: `property_stream` for blocks 0–7, 9; `actor_channel_open` for block 8
- **leading_handle**: null for all verified blocks (0–10)
- **interpretation_status**: `HYPOTHESIS` for blocks 0–7, 9; `UNKNOWN` for block 8
- **handle_candidates** (block 16): max 256/1024/4096 (uncertain)
- **guids** (block 16): CAPTURED_SESSION_GUID, GM_COMMAND_LEAF

## 4. What this confirms for the `SubObj: Null` question

> **Note:** The block interpretations in §3.2 (chSeq 954–957) are based on pre-correction
> analysis. The verified topology (§3.5) supersedes those block-level descriptions. The
> export section analysis (chSeq 954) and bunch lifecycle (chSeq 955–957) remain valid.

- [CONFIRMED] GlobalGMCommands **is pre-registered in the package map** (chSeq 954 export
  section, path `GlobalGMCommands`, ObjectId 485698175673737329) **before** the content
  block that instantiates it (chSeq 955). Registration precedes instantiation by exactly
  one chSeq.
- [CONFIRMED] `SerializeObject NULL` events (1,598 across the capture) are **normal** for
  the actor's own NetGUID: the client resolves it via `RegisterNetGUID_Client` at
  `SerializeNewActor END`. This is NOT the `SubObj: Null` signature.
- [CONFIRMED] The `SubObj: Null` failure lives in the **content-block instantiation path**
  (`ReadContentBlockHeader → SerializeObject`), which neither `LogNetSubObject` (28 lines,
  add/remove only) nor PackageMap "loaded NULL" lines expose directly.
- [HYPOTHESIS, now testable] The synthetic generator's sub-object NetGUIDs (allocated via
  `NetGuidAllocator` stride-2 player blocks) are not pre-registered in the client's package
  map, so `SerializeObject` returns NULL. The schema above gives the exact export-table
  shape (chSeq 954: count + path entries; chSeq 955: instantiation) the synthetic path
  must reproduce.

## 5. Known limitation: fixture-join coverage (88/362 channels)

The fixture decoder emits **721 distinct channel labels** vs the client's **362**; only 88
channels align on `(ch, chSeq)` exactly. The decoder's channel index is misread for most
actor-open/export packets (e.g. Node_Villager's export section labeled `ch=85` instead of
ChIndex 4), so fixture bytes cannot be joined for those channels from the
replay-decode output alone.

Resolution paths (not yet chosen):
1. Fix/extend the replay-decode pipeline to recover the channel index reliably
   (needs binary confirmation of the export-section header layout).
2. Read `src/Aoc.GameServer.Tests/Resources/replay_data.bin` directly in the deferred byte-diff verifier (full
   bytes, no preview truncation) — the fixture decode's hex previews are truncated to
   ~64-100 bytes per bunch, insufficient for byte-level comparison.
3. x64dbg trace per `TRACE - ReadSubObject Registration.md` if byte-join remains ambiguous.

## 6. Related artifacts

| Artifact | Path |
|----------|------|
| Correlator (schema-only) | `Debugging/correlate.py` |
| Verification assertions | `Debugging/verify_schema.py` (12/12 PASS) |
| Join-gap investigation | `Debugging/investigate_join_gap.py`, `Debugging/fixture_ch_survey.py` |
| Analyzer outputs | `Debugging/output/*.json` |
| Schema outputs | `Debugging/output/schema/*.json` |
| Prior wire-format analysis | `wire/V3_Spawn_Wire_Format.md`, `wire/Game_Packet_Wire_Format.md` |
| Binary-side trace spec | `TRACE - ReadSubObject Registration.md` |
| IDA function map | `IDA_Functions_And_Offsets.md` |
| Synthesis side (to compare) | `src/Aoc.GameServer/Protocol/Emit/PcV3BlockGenerator.cs`, `Net/NetGuidAllocator.cs` |

## 7. Status

> **PROVENANCE TIERS** (mirrored in `FramingTraceAlignmentTests.cs`): **T0** = fixture
> `replay_data.bin` (partial/error-prone capture); **T1** = reference replay-decode output
> (regenerable; not regenerated this session); **T2** = live x64dbg client trace
> (`ClientLogs/x64dbg_TraceExecLogger.txt`, a different run than T0); **T2.5** = IDA-anchored
> client-decompiler rules; **T3** = the C# emulator's own writer (a guide, not ground truth).
> A claim tagged T2/T2.5 rests on the shipping binary; T1 on the C++ decoder; T0 on the fixture
> (weakest). Standing guidance: "C++ is a guide, not gospel"; the T0 capture may have been
> stopped early / contain dropped packets.

- [x] Correlator written and run (362 channels, 4,915 export entries, 88 fixture joins)
- [x] ch3 PC open re-derived from schema; 12/12 assertions PASS
- [x] Drift diagnostic measured (client PacketId − fixture seq = +2, ch3)
- [x] Drift resolved to closed-form formula (2026-08-07, T2): clientPacketId = InitialSeq + 4 + nonKeepaliveIndex; see §2.2
- [x] Wire→local channel remap confirmed (2026-08-07, T2): ch85→local 4, ch15753→local 19; §2.2 caveat added
- [x] Join-gap root cause identified (fixture decoder channel-label misread)
- [x] **Phase 3 block/bunch grammar divergences characterized (2026-08-07, T2/T2.5):** B1 export-strip rework collapses channels 676→528 (MALFORMED stays 34,393 — owned by B5, not B1); B3 channel inflation diagnosed as open-detection/ChName misparse (`EName[102]` for ch3 vs schema `AoCPlayerControllerBP_C`; opened_channels=125 vs schema 359); B4 `actor_path` now captured for 100/528 channels (wire FString, expected divergence from log-resolved schema paths); B5 MALFORMED root cause confirmed via `diff_v3_blocks.py` (client reads `SIP(numBits)` on every `[0x]` block → emulator over-fragments 290 vs 116 blocks/region, 77,364 MALFORMED in dump). See `docs/STATUS.md` (B1–B5 status).
- [ ] Cross-channel review (extend verification to ch4 Node_Villager, ch5+, etc.)
- [ ] Byte-diff verifier against `replay_data.bin` (deferred pending schema review)
- [ ] `PcV3BlockGenerator` / `PackageMapExporter` comparison against this schema (B5 SIP reconciliation; gated on IDA Step 0)
