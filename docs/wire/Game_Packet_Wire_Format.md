# Game Packet Wire Format — Canonical Reference

> **Status:** CONFIRMED (2026-08-13 re-sync; framing rules live-verified against the real
> client, custom-field width verified against code `GamePacketConstants`).
> **Evidence:** `INFO - GAME-PACKET-STRUCTURE.md` + `INFO - Packet Structure Oracle.md`
> (merged 2026-07-30); code `src/Aoc.GameServer/Wire/GamePacket{Builder,Parser,Constants}.cs`;
> live x64dbg parse 2026-08-03.
> **Bit numbering:** LSB-first within each field; stream bit 0 = first bit of the first
> byte. Ranges are start-inclusive. All multi-bit integers are written LSB-first.
> **Scope:** outer framing, bunch headers, termination, NMT, struct layouts. The
> SNA → V3 → post-V3 grammar is owned by `wire/ReplicationGrammar.md`; V3 spawn deep
> reference: `wire/V3_Spawn_Wire_Format.md`.

---

## Superseded

- **V3 block topology** — this document's V3 sections predate the 2026-07-30 bit-walk and
  later re-derivations; the "verified 2-block PC topology (destroy 140b + actor-root
  106b, fixture-anchored @4126, client-exact start @4140)" referenced here is itself
  **superseded (2026-08-24)** — that fixture was a hand-stitched phantom and the offsets
  were phantom-residual artifacts. Owner: `wire/ReplicationGrammar.md` §2–§3
  (+ `evidence/2026-08-23_postSNA_trace.md`). The prior 16-block model came from
  misaligned walkers.
- **S>C custom field "zero-padded to 7 bytes"** (§3, corrected 2026-08-13) — the field is
  exactly 48 bits / 6 bytes in both directions (`GamePacketConstants.ScCustomFieldBits = 48`).
  The 7-byte value was a stale narrative, not a code state.
- **"Per-block SIP after `[0][0]` blocks does NOT exist"** (2026-07-30 claim) — superseded
  by the 2026-08-03 live x64dbg parse: 15,685/15,685 content-block batches read
  `SIP(NumPayloadBits)` then carve the payload sub-reader (one IDA exception: dynamic
  creation `*a3==1` → 0-bit sub-reader). Owner: `wire/ReplicationGrammar.md` §2.2.
- **`payloadBits = 4428`** — artifact of the misaligned walker; the clean parse ends at
  bit 4372 (fixture frame) with hand-off to the post-V3 substream.
- **ChName EName=102** — ch=3 uses EName=**71** and **103**; 102 never appears.
- **TArray uint16 count** — applies to the `MustBeMappedGUIDs` TArray count
  (`sub_145035420`), NOT the NetGUID export table (`sub_427E810` reads **int32**;
  see `wire/NetGUID_Exports_Wire_Format.md`).

---

## §1 Outer Header (38 bits, unencrypted)

Derived from the committed, client-verified C# wire code: `GamePacketBuilder.cs`, `GamePacketParser.cs`, `Ue5BitReader.cs`, and `phase1_parser.py` (`parse_bunch_header`). This is the layout the real `AOCClient.exe` accepts. It is **not encrypted** — the emulator implements no AES-GCM / NMT crypto.

| Field            | Bits  | Width | Notes |
|------------------|-------|-------|-------|
| Magic            | 0–31  | 32    | `0x500c7696` (`GamePacketBuilder.WriteOuterHeader`) |
| SessionId        | 32–33 | 2     | |
| ClientId         | 34–36 | 3     | |
| HandshakeBit     | 37    | 1     | 1 = StatelessConnect handshake packet; 0 = game data |

If `HandshakeBit == 1`, the rest of the packet is handshake framing (handled by the connect layer, not `GamePacketParser`). Game-data packets continue below.

**Precise bit positions** (from `ue5-packet-format-analysis.md`):
- FPackedHeader: 32 bits (HistoryWordCount-1: 4 bits, AckedSeq: 14 bits, Seq: 14 bits)
- SequenceHistory: 32 × N bits (N = HistoryWordCount, 1-8)
- bHasPacketInfoPayload: 1 bit at bit 64 (EngineNetVer >= 14)
- JitterClockTimeMS: 10 bits at bits 65-74
- bHasServerFrameTime: 1 bit (server only)
- FrameTimeByte: 8 bits (server only)
- Termination bit: 1 bit (value = 1)

---

## §2 FNetPacketNotify (32 + 32·H bits, unencrypted)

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

Followed by `HistoryWordCount` × 32-bit history words. Default (no history supplied) is a single all-ones word (`0xFFFFFFFF`).

---

## §3 AoC Custom Field (48 bits / 6 bytes)

Present **only when** `ClientSession.CustomFieldCaptured` is true (`GamePacketBuilder.WriteServerPrefix` gates it). Value is the client's captured `IntrepidExtRaw[0:6]` echoed verbatim.

**S→C only** — present only on server-to-client game data packets.

Width is **48 bits on both directions** — a 7-byte S→C field mis-aligns every bunch by 8 bits and breaks NMT (`AGENTS.md` game-packet gotcha #3). The C++ reference confirms: `game_server.h` `ClientState::CUSTOM_FIELD_BYTES = 6` and `write_sc_packet_prefix` writes exactly `CUSTOM_FIELD_BYTES` S→C bytes.

The custom field value is the captured client `IntrepidExt[0:6]` echoed verbatim — 6 bytes, no padding. (An earlier draft claimed the value was "zero-padded to 7 bytes"; that was wrong — see [Superseded](#superseded).) C→S stays 48 bits (6 bytes), parsed by `GamePacketParser.TryParse` with the default width.

**Critical**: `WriteServerPrefix` writes the S>C custom field only `if (cs.CustomFieldCaptured)`, and the value is the client's `IntrepidExtData[0:6]` — captured in `GameServer.HandleInitial` from `HandshakePacket.IntrepidExtRaw[0:6]` (NOT only in `HandleGameData`). Spawn packets are sent in `NativeConnectSequencer.OnHandshakeComplete` *before* any C→S game-data, so capturing only in `HandleGameData` would leave `CustomFieldCaptured=false` at spawn → client mis-aligns the bunch and drops the spawn.

Getting this wrong (7 bytes S>C) mis-aligns every S>C bunch by 8 bits → the client logs "Bunch header overflowed" on the NMT Challenge/Welcome → never sends Login → **stalls at `Hello`**. An earlier build used 7 bytes and regressed the client past NMT.

---

## §4 PacketInfo (12 bits)

| Field         | Width | Notes |
|---------------|-------|-------|
| hasPktInfo    | 1     | if 0, jitter is NOT present (read straight to hasFrameTime) |
| jitter        | 10    | present only if hasPktInfo=1; synthesized S→C uses 1023 (max) |
| hasFrameTime  | 1     | always present; S→C never writes the frame-time byte |

`hasServerFrameTime` is always read regardless of `hasPktInfo` (the C++ "key fix" in `phase1_parser.parse_packet`). S→C writes no frame-time byte after it.

**Critical**: `GamePacketParser` reads jitter ONLY `if (HasPktInfo)` (else 0). Reading it unconditionally mis-aligns all `hasPktInfo=0` packets by 10 bits.

---

## §5 Bunch Header Grammar (conditional bitstream)

One or more `FInBunch` streams concatenated. Each bunch header is decoded in the order below (matches `phase1_parser.parse_bunch_header` and the submitted UE `FInBunch` list):

```
bControl                (1)
  if bControl:
    bOpen               (1)
    bClose              (1)
    if bClose: CloseReason = ReadInt(15)   // EChannelCloseReason::MAX = 15
bIsReplicationPaused    (1)   // ALWAYS read, unconditional
bReliable               (1)
ChIndex                 = serialize_int_packed   // UNCONDITIONAL (IDA sub_4230D50; C# PacketParser.cs:178)
bHasPackageMapExports   (1)   // our field name: bHasExports
bHasMustBeMappedGUIDs   (1)   // our field name: bHasMustMap
bPartial                (1)
  if bReliable: ChSequence = serialize_int(1024)   // 10 bits, confirmed 2026-08-04
  if bPartial:
    bPartialInitial     (1)
    bPartialFinal       (1)
    bPartialHasCompExport (1)
if bReliable or bOpen:
    ChName              = FName (static_parse_name)
BunchDataBits           = serialize_int(MAX_PKT_BITS)   // up to 1024*8
... BunchDataBits of payload follows ...
```

**Bunch header fields confirmed** by `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` and `ue5-actor-replication-wire-format.md`:
- bControl, bCtrlOpen, bClose, CloseReason, bIsReplicationPaused, bReliable
- SIP ChIndex, bHasPackageMapExports, bHasMustBeMappedGUIDs, bPartial
- ChSequence (10 bits, `serialize_int(1024)` — confirmed 2026-08-04 on 8 chains, Phase 0D;
  the 12-bit variant was the emulator writer's guess), PartialFlags, ChName, BDB (13 bits)
- AoC uses **3 partial bits** (p0 p1 p2) vs stock UE5's 2 bits (`world-bootstrap-findings.md`)

**TArray count is uint16, NOT int32** — confirmed by IDA decompile of `sub_145035420` (Function C — TArray element serializer):
- Wire format: **[uint16 count] + [element bodies]** (16 bits LSB-first, bit-contiguous)
- Max count = 0xFFFE (65534); count ≥ 0xFFFF treated as error
- Element bodies are back-to-back using the element type's own NetSerialize length (no per-element delimiter)
- On LOAD, if received count differs from current array length, the load path resizes the array
- `MustBeMappedGUIDs` count also uses uint16

**Notes on bunch control flags**:
- Spawn (Session-G) bunches carry `bControl = 1` — correct, not a bug (`AGENTS.md` #8)
- NMT control-channel bunches (Challenge/Welcome) also `bControl = 1` but are distinct from actor-open bunches (#7)
- `CloseReason` uses `serialize_int(data, pos, 15)` = `ReadInt(MAX)` with MAX=15
- NMT control-channel bunches MUST have `bControl = 1`. `NmtBuilder.*` pass `control: true` to `WriteNmtBunchHeader` (the `open` flag is `ctx.OpensChannel`, not the control flag). Sending NMT `Challenge`/`Welcome` with `bControl = 0` makes the real client treat them as replication bunches, so it never opens the server→client control channel, never processes `NMT_Challenge`, and **stalls at `Hello`** (no Login sent).

**Critical: `bHasPackageMapExports` MUST match the payload.** If the actor-open payload begins with a package-map export table (`PackageMapExporter.WriteExportSection`), the header bit MUST be `1` so the client consumes it via `ReceiveNetGUIDBunch` BEFORE `SerializeNewActor`. Header=0 with an export table in the payload makes the client read the export bytes as the actor NetGUID → `UPackageMapClient::SerializeNewActor. Unresolved Archetype GUID` → the actor channel never spawns (and dependents queue on it forever). This was a real regression in `PcV3BlockGenerator.BuildBunch` (2026-07-20): the split-out header writer omitted `PackageMapExports`, so PME defaulted to 0 while the payload still carried the table.

**Partial bunch invariant** (`phase-ii-postmortem.md`):
- Mutating `bPartialInitial` fragments causes client to hang in loading loop
- The client validates total reassembled size — same-length patches work, length changes fail
- This is an AoC-specific invariant, not in stock UE5

---

## §6 Termination

- AoC writes a **sentinel `1` bit** immediately before the UE5 termination bit (`GamePacketBuilder.Finish` → `WriteBits(1,1)` then `AddTermination`). Missing the sentinel makes the client log "0's in last byte" and drop every game-data packet.
- UE5 termination: a single `1` bit followed by zero-padding to the byte boundary (`Ue5Primitives.StripTermination` reverses this on parse).

---

## §7 Packet Categories

An actor-channel bunch payload is composed of three categories. This maps onto the decoder functions and onto the V3 PC structure.

### A. Property replication (RepLayout)
- **NetGUIDs** — local pointer addresses translated to network identifiers, serialized as `SerializeIntPacked64` (our `IntrepidNetGuid`, 128-bit) or `serialize_int_packed64`
- **Property handle / index** — compact integer into the class's RepLayout cache, NOT the property name. This is the field the generator must ultimately emit per block
- **Serialized value** — raw bitstream (e.g. compressed vectors) for the changed variable

Mapped in code by `decode_content_block` / `map_pc_v3_blocks.py`. The per-block payloads whose handles are still UNKNOWN require live-client `NetTraffic` recovery.

### B. Remote Procedure Calls (RPC)
- **Function NetGUID / handle** — index into the class's network function cache
- **Parameters stream** — sequential bitstream of arguments

In the PC spawn tail this is the `ClientRestart` RPC: handle 45 + `ClientInitContext` 173 + PlayerState link handle 13 (block 13 in the V3 map). The possession tail is Category B.

### C. Content blocks (subobject replication)
When an actor has replicated components, the bunch uses Content Blocks:
- **Subobject header** — declares a specific internal component is writing data
- **Component payload** — property/RPC sub-stream targeted at that component

In AoC's V3 encoding these are `WriteV3SubObjectCreationDynamic` (blocks 0–8, 12, 15, 16) and `WriteV3SubObjectStablyNamed` (block 9) sub-object headers, plus actor-root blocks (10, 11, 14). **Blocks 0–8 are `[0][0]` stubs** of `AoCPlayerControllerBP` (`NativeComponents: 8` in `AssetRegistry.json`) — each is a Category-C component header with no payload, corroborating the UE subobject model. Block 10 is an actor-root block (`[0][1]`) with SIP(88) prefix + 88-bit payload.

### V3 Content Block Header (4 Combinations)

The 2-bit V3 header is confirmed, but the source documents **disagree** on whether `[0][1]` includes a NumPayloadBits field.

| Header | Meaning | Confirmed By |
|--------|---------|-------------|
| `[0][0]` | Dynamic/null sub-object with SIP(subIdx) | V3 Ref, Spawn v3, AOC-WIRE-FORMAT-RE-KNOWLEDGE, ue5-actor-replication-wire-format |
| `[0][1]` | Actor-root (no RepLayout), SIP(NumPayloadBits) + payload | AOC-WIRE-FORMAT-RE-KNOWLEDGE, PATH-X-IMPLEMENTATION |
| `[1][0]` | Stably-named sub-object, no payload | V3 Ref, Spawn v3, AOC-WIRE-FORMAT-RE-KNOWLEDGE |
| `[1][1]` | Actor-root with RepLayout, SIP(NumPayloadBits) prefix | V3 Ref, Spawn v3, AOC-WIRE-FORMAT-RE-KNOWLEDGE, PATH-X-IMPLEMENTATION |

**Source contradiction on `[0][1]`**: `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` and `PATH-X-IMPLEMENTATION.md` say `[0][1]` DOES include `SIP(NumPayloadBits)`. `ue5-actor-replication-wire-format.md §5.1.1` claims `bHasRepLayout=0` means "no NumPayloadBits" (payload extends to end of bunch). The IDA-decompiled evidence (AOC-WIRE-FORMAT-RE-KNOWLEDGE) and capture analysis confirm the size field IS present.

- `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md:381`: `[0][1] — channel-actor root, no RepLayout (Sip(NumPayloadBits) + payload)`
- `PATH-X-IMPLEMENTATION.md:66-70`: channel-actor block format includes `[SIP] NumPayloadBits`

### Subobject Targeting Format (Confirmed)
`RE-V3-SUBOBJECT-TARGETING.md`:
```
[1 bit] bOutermostEnd = 0
[1 bit] bIsChannelActor = 0
[SIP] subobject_netguid
[SIP] NumPayloadBits
[inner property stream]
[1 bit] bOutermostEnd = 1
```

### Actor-Root Flag-Bit Selection (Confirmed)
`Spawn v3.md` and `RE-FINDINGS-FOBJECTREPLICATOR.md`:
- Flag=0: Compact SerializeInt format (handle + type-determined value, no SIP prefix)
- Flag=1: Full SIP cmd-tree format (SIP(cmdPlus1) + SIP(valueBits) + value, terminator=0)
- Fast path (`sub_44E5420`) vs normal path (`sub_44E4A40`) via context flag at +240

### Actor-Root Function Map (IDA Confirmed)
`Spawn v3.md` and `RE-FINDINGS-FOBJECTREPLICATOR.md`:

| Address | Symbol | Role |
|---------|--------|------|
| 0x3F2A2A0 | UActorChannel::ProcessBunch | Main bunch processing loop |
| 0x3F2DA40 | ReadContentBlockPayload | Reads content block payload |
| 0x3F2C340 | ReadContentBlockHeader | 2-bit header + dispatches GUIDs |
| 0x3F2DC60 | ReadPropertyChangeHeader | [SI(handle,MAX)][SIP(bits)][value] |
| 0x3F2F820 | ProcessContentBlock | Loops calling ReadPropertyChangeHeader |
| 0x44E4A40 | ActorRootPreInit | Flag bit, forks to stock/AOC path |
| 0x44E5420 | ActorRootAoc | AOC path: reads 1 flag bit → sub_44E55B0 |
| 0x44E55B0 | ActorRootProcess | Recursive: [SIP(cmdPlus1)][SIP(bits)][value], term=0 |

**Two different vtable functions confirmed via IDA**:
- `vtable[400]` (offset 0x190) = `SerializeInt(this, &value, max)` — bounded bits, `ceil(log2(max))`. Used for LEGACY handles.
- `vtable[408]` (offset 0x198) = `ReadIntPacked(this, &value)` — LSB SIP bytes. Used for LEGACY payload sizes AND all actor-root reads.
The earlier "MSB-vs-LSB encoding" diagnosis was incomplete; those are genuinely separate virtual functions with different call signatures.

**Actor-root format (`[0][1]` blocks) — IMPLEMENTED (Phase 2)**: `ActorRootReader.Decode` (port of `sub_1444E55B0` / ReceiveProperties_r)
Uses `ReadIntPacked` (SIP/vtable[408]) for both command indices and value sizes: `[SIP(cmdIndex+1)] [SIP(valueBits)] [value]` with `SIP(0)` terminator. The legacy `DecodeActorRootStream`/`V3PayloadDecoder` were removed in Phase 2 (2e).

**LEGACY format (`[1][1]` RepLayout) — VERIFIED via IDA**: `sub_3F2DC60` (ReadPropertyChangeHeader) reads `[SerializeInt(handle, MAX=37)][SIP(payloadBits)][value]`. `ActorRootReader.DecodeProperties` and `WriteRepLayoutBlock` now match this format. 3 RepLayout decoder tests pass (block 10 fully consumed, capture structural comparison matches).

---

## §8 NMT Opcodes

### Known Opcodes

| Code | Opcode | Count |
|------|--------|-------|
| 0 | NMT_Hello | 2,733 |
| 1 | NMT_Welcome | 14 |
| 2 | NMT_Upgrade | 8 |
| 3 | NMT_Challenge | 2 |
| 4 | NMT_Netspeed | 4 |

### Unknown Opcodes (40+ distinct)

Codes 7–253: 40+ distinct unknown NMT opcodes identified in bootstrap analysis. Only opcodes 0-4 are understood. No doc maps these to specific functionality.

### AoC Opcode 3 — Post-Login Bunch (HYPOTHESIS)
`native-bootstrap-sequence.md` and `re-aoc-opcode-3.md`:
- pkt#0: opcode byte `0x03` + FString `"50995344\0"` (9 chars, per-session)
- Not stock UE5 FNetControlMessage
- Runtime-generated per session (not hardcoded)
- Hypothesis: session ID, crypto seed, or build version
- `ENetCloseResult::ControlChannelMessageUnknown` at VA `0x149F5C100` has 1 reference
- **Not implemented in emulator** — purpose unknown
- 8-digit decimal string, could be session ID, crypto seed, or build version

---

## §9 Traffic Shape

### Bunch Category Distribution
`world-bootstrap-findings.md` (from 130k lines, 29k packets, 72k parsed bunches):

| Category | Percentage |
|----------|-----------|
| ActorUpdate | 60% |
| GUIDExport | 23% |
| ActorClose | 16% |
| PartialCont | 1.5% |
| ActorOpen | 0.3% |
| Control | 0.2% |
| ActorReliable | 0.2% |

### 5-Phase Bootstrap Segmentation
`first-100-packets-inventory.md`:

| Phase | Packets | Bytes | Bits | Description |
|-------|---------|-------|------|-------------|
| 1 | 0-2 | 213 | 1,206 | AoC opcode 3, keepalive, NMT_Welcome |
| 2 | 3-21 | 399 | 19 | 19 trivial keepalives |
| 3 | 22-29 | 1,292 | 10,009 | PC ActorOpen + early NPC spawns |
| 4 | 30-45 | 15,645 | 122,624 | Bulk GUID exports (978B each) |
| 5 | 46-99 | 48,780 | 391,186 | Mixed property updates |

### Actor-Class Fingerprint Corrections
`world-bootstrap-findings.md` corrects prior actor identification:
- Wave 1: PC on ch=3, 3302 bits (confirmed)
- Wave 2: Character actors on ch=14/24/40/43/51/67, 4326 bits each (7 instances)
- Wave 3: NPC actors on ch=71/78/90/94/100/101/104/108/110/111/127/182, 5350 bits each (19 instances)
- Wave 5: Hardcoded respawn node on ch=40, 50 bits, repeats 24+ times

### Per-Channel Subobject NetGUID Histogram
`RE-V3-SUBOBJECT-TARGETING.md` (from 29,010 packets):

| Channel | GUID | Updates | Size | Hypothesis |
|---------|------|---------|------|------------|
| ch=3 | 7193 | 6 | max 2,755 bits | UAoCStatsComponent |
| ch=4 | 64 | 6 | max 1,857 bits | Pawn? |
| ch=8 | 84, 81 | 15+14 | small | components |
| ch=9 | 72, 11934 | 15+1 | 256-1000 bits | mixed |
| ch=12 | 13523 | 4 | 2,486 bits | another big actor |
| ch=20 | 111 | 40 | 52 bits | small ticker |

### Network Configuration (From AssetRegistry.json)
`option-d-analysis.md`:
- NetDriver: `/Script/IntrepidNet.IntrepidNetDriver` (custom!)
- ReplicationGraph: `/Script/GameSystemsPlugin.AoCReplicationGraph` (multithreaded!)
- MagicHeader: `8C591A2F0345788A8EE3AE2486379C52`
- IsPushModelEnabled: 1
- NetServerMaxTickRate: 30
- MaxPlayers: 500
- TotalNetBandwidth: 1,000,000,000 (1 Gbps!)

---

## §10 Struct Layouts

### 10.1 FObjectReplicator Server-Side Layout
`RE-FINDINGS-FOBJECTREPLICATOR.md`:
- +20: State flags (bit 2=bObjectDeleted, bit 3=bHasDirtyReplicators)
- +40: URepLayout* (RepLayout for target class)
- +56: TArray<FGuidReferences>*
- +72: UObject* (OwnerActor/ChannelActor)
- +80: TWeakObjectPtr<UObject> (target object)
- +88: UNetConnection*
- +96: FRepState* (shared delta state)
- +128/136/140: TArray<FDirty> (pending dirty list)
- +224: UObject* fallback

### 10.2 UActorChannel Struct Layout
`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`:
- 624 bytes to RepState root
- +48: Connection
- +50: ChannelFlags
- +80: State flags
- +136: PackageMap
- +144: ActorNetGUID
- +6176: OpenAcked bundle list

### 10.3 FInBunch Struct Layout
`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`:
- +8: `{int* pos, int* end}` byte-iterator
- +168: bit-position save slot
- +228: PacketId
- +232: Flag byte A (bOpen/bClose/bReliable)
- +233: Flag byte B (bHasMustBeMappedGUIDs)

### 10.4 FRepCmdType Enum (26 Types)
`RE-COMPLETE-FRepCmdType.md` — the definitive wire-format type table:

| Type | Property Class | Wire Size |
|------|---------------|-----------|
| 0 | DynamicArray header | variable |
| 1 | Return marker (terminator) | 0 bits |
| 2 | Generic fallback | ElementSize × 8 |
| 3 | FBoolProperty bitmask | 1 bit |
| 4 | FObjectProperty | SerializeIntPacked (1-5B) |
| 5 | FNameProperty | SerializeIntPacked (1-5B) |
| 6 | FString | 32 + N×8 (byte-aligned) |
| 7 | FIntProperty | 32 bits |
| 8 | FStructProperty | recurse children |
| 9 | FFloatProperty | 32 bits |
| 10-12 | FEnumProperty + Byte/Int16/Int32 | 8/16/32 bits |
| 13-18 | FStructProperty + various | TBD |
| 19 | Likely FFieldPathProperty | TBD |
| 20 | Likely FDoubleProperty | 64 bits |
| 21 | FBoolProperty native bool | 1 bit |
| 22 | FStructProperty + NetSerializer | variable |
| 23 | FStructProperty + special marker | variable |
| 24 | FByteProperty/uint8 | 8 bits |
| 25 | Likely FSubobjectProperty | variable |

### 10.5 FRepLayoutCmd (32 bytes)
`RE-COMPLETE-FRepCmdType.md`:
- Property*, FName, PropertyClassRepIdx, RelativeOffset, ParentIndex, Handle, CompatibleChecksum, Type, Flags, Reserved[2]

### 10.6 FRepParentCmd (48 bytes)
`RE-COMPLETE-FRepCmdType.md`:
- Property*, FName, ArrayIndex, RepIndex, RoleSwapIndex, Flags (0x10=conditional, 0x20=hasObject, 0x40=RepNotify, 0x400=DynamicArray)
- Handle assignment: walk UField, filter `(flags & 0x480) == 0x80`, add ArrayDim ParentCmd entries, sequential

### 10.7 FIntrepidNetworkGUID (Confirmed)
All wire-format docs agree:
- 16 bytes = 4 × uint32 LE: `[ObjectId_Low] [ObjectId_High] [ServerId] [Randomizer]`
- Replaces stock UE5's FNetworkGUID (SerializeIntPacked64, variable-length)
- Confirmed by `aoc-wire-format-decoded.md`, `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`, `ue5-packagemap-internals.md`

### 10.8 SIP Encoding — AoC LOW-BIT (Confirmed)
`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` is definitive:
- **AoC-SIP**: `byte = ((value & 0x7F) << 1) \| (has_more ? 1 : 0)` — **LOW-BIT continuation** (bit 0 = more)
- Stock UE5 uses HIGH-BIT continuation (bit 7 = more)
- This is confirmed by `IDA-BUNCH-PARSER-GUIDE.md` expected patterns (`test ..., 0x01` for AoC)

### 10.9 Wire Format Per Property (Complete)
`RE-FINDINGS-COMPLETE-PROPERTY-DISPATCH.md`:
```
[SerializeInt(max=NumProperties)]  cmd_handle    ~8 bits
[SerializeIntPacked]                NumBits       1-5 bytes
[NumBits bits]                      property data
```
- SerializeInt bit width: ceil(log2(NumProperties))
- SerializeIntPacked: AoC-SIP variable 1-5 bytes
- Bit-packed at non-byte-aligned positions (byte-level memcmp NEVER works for numeric properties)
- FString is the exception: `Serialize(void*, int64)` aligns to byte boundary

### 10.10 FastArraySerializer Wire Format
`re-deep-customdelta-db.md`:
```
BaseReplicationKey (int32)
ArrayReplicationKey (int32)
NumChanged (int32)
  loop: ReplicationID (int32) + NumBits (int32) + data
NumDeleted (int32)
  loop: ReplicationID (int32)
```

### 10.11 UFilteredActorTrackingRegistry (Multi-Client Broadcast)
`re-deep-customdelta-db.md` — 6 methods:
- GetActorLocationsToRequeryForInstigators
- CalculateRelevantTrackersForActorActorLocation
- IsLocationRelevantToTracker
- GetLocationUpdatesForServer
- GetAllActorLocations
- UpdateServerRelevancyTable

### 10.12 Custom Delta Format (Movement Field)
`ue5-actor-replication-wire-format.md` Phase 3:
- Flags byte = 0x2C for player movement
- SIP(remaining_bits) → Location (WritePackedVector) → Rotation (3×uint8) → Velocity (WritePackedVector) → AoC game state
- 97.1% of Ch 19 payloads are Custom Delta, not RepLayout
- Movement field sizes: Timer/Heartbeat (58-212b), Movement (220-268b), Full State (460-726b)

### 10.13 36-Handle Schema for PlayerController (Confirmed)
`pc-spawn-handle-catalog.md` and `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`:
- Handles 1-13: AActor fields (AuthServerIDReplicated, bReplicateMovement, Instigator, Owner, bAlwaysRelevant, etc.)
- Handles 14-15: AController fields (PlayerState, Pawn)
- Handles 16-17: APlayerController fields (TargetViewRotation, SpawnLocation)
- Handles 18-35: AAoCPlayerController-specific fields (CaravanLaunchNode, SummonCooldownTimer, DefaultRespawnInfo, etc.)
- Handle 0 = terminator
- Handle width: ceil(log2(37)) = 6 bits

### 10.14 Complete AoC PlayerState Property Catalog
`re-aocplayerstate.md`:
Handles 1-10 with types, OnRep addresses, and CPF flags. Key properties:
- Score (float, OnRep @ 0xaa472f8)
- PlayerId (int32)
- bIsSpectator/bOnlySpectator/bIsABot/bIsInactive/bFromPreviousLevel (bool)
- StartTime (int32)
- UniqueId (FUniqueNetIdRepl, variable)
- PlayerNamePrivate (FString, cmd_handle=10, OnRep @ 0xaa47218)
- CharacterGuid (16-byte ByteArray/FGuid, OnRep @ 0xb2006e0)
- CurrencyAmount (CustomDelta, OnRep @ 0xb2282e0)
- DeathInfo (ByteArray)
- CharacterInGameSettings (ByteArray)
- RealTimeCooldownExpiration (CustomDelta, PvP cooldowns)
- CharacterCitizenNodeId (NetGUID, OnRep @ 0xb7aa580)

**PlayerState NumReplicated = 10** for both APlayerState and AAoCPlayerState (AAoCPlayerState adds 0 CPF_Net properties). Full handle-to-property mapping known (10 handles):
- 1=Score(float), 2=PlayerId(int32), 3=bIsSpectator(bool), 4=bOnlySpectator(bool), 5=bIsABot(bool)
- 6=bIsInactive(bool), 7=bFromPreviousLevel(bool), 8=StartTime(int32), 9=UniqueId(FUniqueNetIdRepl), 10=PlayerNamePrivate(FString)
- Handle field width = ceil(log2(10)) = 4 bits

> **Note:** The source Oracle doc lists 20 properties (handles 1-20) but only 10 have
> confirmed handle-to-property mappings. Handles 11-20 are present in the class schema
> (CharacterGuid, CurrencyAmount, DeathInfo, CharacterInGameSettings,
> RealTimeCooldownExpiration, CharacterCitizenNodeId, and others) but their wire handles
> are not yet confirmed from captured traffic.

### 10.15 PlayerPawn_C: 6 Subobject Components
`re-apawn-playerpawn-c.md` — the most detailed Pawn analysis:

| Component | Properties |
|-----------|-----------|
| AlignmentComponent | Alignment (UInt32), CorruptionLevel (UInt32), CurrentCorruption (UInt32), FactionId (UInt32) |
| InteractInfo | bCanInteract (Bool), InteractType (UInt8), InteractRange (Float) |
| CharacterInformationComponent | CharacterName (FString), PrimaryArchetype (UInt32), CharacterRace (UInt32), CharacterGender (UInt32), CharacterCitizenNodeId (NetGUID), CharacterCustomization (ByteArray, 16-float), AppearanceIDs (ByteArray), CharacterTitle (FString), CharacterGuildName (FString) |
| CharacterCombatInformationComponent | CombatState (UInt8), InCombat (Bool), CurrentTarget (NetGUID), CombatSkills (CustomDelta), ActiveTargets (CustomDelta) |
| AbilityComponent | ActiveAbilities (CustomDelta), Cooldowns (CustomDelta), HotbarSlots (CustomDelta), ChannelingData (CustomDelta) |
| StatsComponent | HealthData (CustomDelta), ManaData (CustomDelta), StaminaData (CustomDelta), CurrentHealth/MaxHealth/CurrentMana/MaxMana/CurrentStamina/MaxStamina (Float) |

### 10.16 Archetype IDs (8 Confirmed)
`re-aocplayerstate.md` and `re-apawn-playerpawn-c.md`:
- 17747-17754: Bard, Mage, etc. (confirmed by CacheDB.dbc strings)
- 17748 = Cleric (captured character class)

---

## §11 Export Section

**Owner: `NetGUID_Exports_Wire_Format.md`** (this section is a summary for in-bunch context).

**RESOLVED 2026-08-04** — IDA decompile of `ReceiveNetGUIDBunch` (`sub_427E810`) +
`InternalLoadObject` (`sub_42740F0`) + bit-exact validation on all 15 oracle chains.
The wire is **plain, no shift**:

```
gate   = ReadBit()                  // bHasRepLayoutExport (0 in all captured bunches)
count  = ReadInt32LE()
per entry:
    guid  = ReadUInt128()           // ObjectId(64) | ServerId(32) | Randomizer(32), 4×uint32 LE
    if guid.ObjectId == 0: NULL entry — ends immediately (128 bits total)
    flags = ReadUInt8()             // bit0 bHasPath, bit1 bNoLoad, bit2 bHasNetworkChecksum
    if flags & 1:
        outer  = <recursive entry>
        path   = FString            // int32 len incl. NUL; +len ANSI, -len wide (byte-swapped)
        if flags & 4: checksum = ReadUInt32LE()
    // flags & 1 == 0 → entry ends after flags (bit2 ignored)
```

- NET_CHECKSUM is a no-op in shipping builds, but the checksum **is** on the wire
  (inside the hasPath branch only).
- 2026-08-24 (IDA): the InternalLoadObject flags byte is read only while
  `*(packagemap+336) = 1`; `sub_427E810` sets that around its entry loop and restores it
  after — content-block refs outside the export section are plain 128-bit GUIDs
  (`evidence/2026-08-23_postSNA_trace.md`).
- Full grammar, function map, null-GUID rule and validation evidence:
  `NetGUID_Exports_Wire_Format.md`.
- The old "uint32 NumExports → 411-bit field mask" model is **overturned** (no mask
  exists); the export count is **int32**, not uint16.

---

## §12 SerializeNewActor

**IDA-grounded grammar (2026-08-08, `sub_4285F10` + `sub_42618D0`, supersedes the stock
model below).** Stock UE5.6 — nothing forked. The 3×128-bit GUIDs (Actor, Archetype, Level)
are read via the ActorChannel vtable slot 104 (`*(*channel+832)`), then the transform:

```
per vector (loc/scale/vel) — sub_42618D0:
  bit has
  if !has: value = default (previous)
  bit quantize                        (skipped if bunch[0x28]&1 && version<13 → forced)
  if !quantize: 3 × 64-bit doubles (sub_141ED80)
  else:
    [slot 69 = sub_14E8CA0: 0 wire bits — in-memory custom-version cache lookup]
    if version < 23 || version == 26:   SMALL
      N = SerializeInt(5 bits); bias = 1<<(N+1); max = 1<<(N+2)
      3 × comp = SerializeInt(max); value = (comp - bias) * 0.1
    else:                                MAIN (sub_1D30010, 8-bit-prefix codec)
rotation:
  bit has  (bunch slot 49 = SerializeBits(1))
  if has: sub_1438940 (compressed short) or sub_141ED80 (full)
extra ObjectId (version-gated): read if (channel[43] && sub_4236CB0(channel[43], &key) >= 5)
                                  || (bunch[40] & 4)
```

`version` = custom-version value for the `{0xFF×4}` GUID key (bunch slot 9 `sub_3F20F00` →
`sub_4236CB0` → `sub_14F1C20`, uint@entry+16 or 0). The old FVector_NetQuantize10
"adaptive SerializeInt (5 bits) + quantized components" line below is the SMALL branch only;
the SMALL/MAIN decision and the force-quantize gate are **EngineNetworkVersion gates**, not
bits-left. Fixture: GUIDs at 3545/3673/3801, tail 3929..4126 (see
`docs/evidence/T2.5_content_block_region.md` §4; reader = `SpawnHeaderReader`, Phase 1
of the spawn plan).

Historical (stock reference, pre-IDA):
- 3×128-bit GUIDs (Actor, Archetype, Level) + 4 transform flags + optional packed vectors
- FRotator::NetSerialize: variable-length conditional short encoding (3-51 bits)
- FVector_NetQuantize10: adaptive SerializeInt (5 bits) + quantized components

---

## §13 Gap Severity Matrix (18 Ranked Gaps)

| Rank | Gap | Severity | Source |
|------|-----|----------|--------|
| 1 | cmd_index vs SIP-handle contradiction | CRITICAL | `aoc-wire-format-decoded.md` vs `pc-spawn-handle-catalog.md` |
| 2 | FRepCmdType enum (26 types) | HIGH | `RE-COMPLETE-FRepCmdType.md` |
| 3 | PlayerState 20-property catalog with OnRep addresses | HIGH | `re-aocplayerstate.md` |
| 4 | PlayerPawn 6-component subobject breakdown | HIGH | `re-apawn-playerpawn-c.md` |
| 5 | UAoCStatsComponent correction (NetGUID 7193) | HIGH | `RE-AOC-BINARY-GROUND-TRUTH.md` |
| 6 | FastArray per-element body encoding (StatsComponent, AbilityComponent, CombatInfo) | HIGH | `RE-AOC-CLASSES.md` — structure known, per-type payload not decoded |
| 7 | Partial bunch invariant (mutation failure mode) | HIGH | `phase-ii-postmortem.md` |
| 8 | PlayerState channel — not identified | HIGH | Not resolved |
| 9 | FastArraySerializer wire format (base envelope) | MEDIUM | `re-deep-customdelta-db.md` |
| 10 | UActorChannel/FInBunch struct layouts | MEDIUM | `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` |
| 11 | CustomDelta movement field format (flags 0x2C) | MEDIUM | `ue5-actor-replication-wire-format.md` |
| 12 | Per-channel subobject NetGUID histogram | MEDIUM | `RE-V3-SUBOBJECT-TARGETING.md` |
| 13 | Actor-root function map (8 functions with addresses) | MEDIUM | `Spawn v3.md` already has this |
| 14 | Network config (IntrepidNetDriver, multithreaded RepGraph) | MEDIUM | `option-d-analysis.md` |
| 15 | Block 9 (full-GUID Obj=169435597217) — component unknown | MEDIUM | Not resolved |
| 16 | Block 14 — superseded; was stub, no payload in capture | MEDIUM | Not resolved |
| 17 | Forward reference resolution strategy | MEDIUM | `first-100-dependencies.md` |
| 18 | NMT opcode frequency table (40+ opcodes) | LOW | `bootstrap-2000-catalog.md` |

The single most impactful addition would be documenting the **FRepCmdType enum table** and the **PlayerState/Pawn property catalogs** — these are the concrete type-to-wire-size mappings needed for any delta/emission work. The **cmd_index vs SIP-handle contradiction** is the most critical unresolved architectural question.

### Detailed Gap Descriptions

> **Note:** Detailed descriptions are consolidated in §14 (Cross-Document Contradictions).
> This section provides brief summaries with cross-references.

#### 13.1 Block 9 — full-GUID sub-object (Component Unknown)
- Block 9 is `[0][0]` + 128-bit GUID (Obj=169435597217, Srv=983040, Rnd=532217856) + bStablyNamed=0 + bNew=1 + byte `0xEE` (140b)
- It is a **dynamic full-GUID sub-object, NOT stably-named**
- Question: what component does GUID Obj=169435597217 reference?
- Not resolved by any doc

#### 13.2 Block 11 — 1-bit Payload (Trivial but Load-Bearing)
- Single-bit boolean init
- Why present? What property does it set?
- Not resolved by any doc

#### 13.3 Block 14 — Superseded (No Payload)
- **Superseded:** block 14 is a `[0][0]` stub; no 96-bit payload exists in any fixture
- The old interpretation (cmdIndex=118) was based on misaligned bit-walker data
- Requires schema component definitions for index resolution (if ever needed)

#### 13.4 cmd_index vs SIP-Handle Encoding (Unresolved)
- See §14.1 for full analysis.
- The contradiction between 32-bit cmd_index (byte-aligned) and SIP-handle (variable-length) is never fully resolved
- All evidence points to two encoding layers, but the exact boundary is unclear
- **Action needed**: Direct IDA analysis of `sub_143F2DC60` (ReadPropertyChangeHeader) to confirm wire encoding

#### 13.5 0xDEADBEEF Terminator (Conditional)
- See §14.4 for full analysis — conditional emit gate understood
- Absent from pkt#22: either condition was false or scanner limitation

#### 13.6 AoC Opcode 3 Semantics (Unknown)
- Post-login reliable bunch with per-session FString payload (`"50995344\0"`, 9 chars)
- Runtime-generated, not hardcoded; 8-digit decimal string
- Could be session ID, crypto seed, or build version
- Not stock UE5; not implemented in emulator
- Purpose unknown

#### 13.7 PlayerState Channel (Not Identified)
- NetGUID 7193 = UAoCStatsComponent, NOT APlayerState (see §14.2)
- APlayerState is on a separate channel (not ch=3)
- Which channel? Not identified in any doc

#### 13.8 PlayerState NumProperties (Resolved)
- **NumReplicated = 10** (see §10.14 above)
- Full handle-to-property mapping known (10 handles)
- Handle field width = ceil(log2(10)) = 4 bits

#### 13.9 FastArray CustomDelta Wire Format (Partially Known)
- See §14.5 for CustomDelta usage correction.
- **Base envelope**: Fully RE'd — 4 int32 keys (BaseReplicationKey, ArrayReplicationKey, NumChanged, NumDeleted) + per-element ReplicationID/NumBits/body loops (`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md:118-139`, `re-deep-customdelta-db.md:82-98`)
- **Per-element body encoding**: NOT decoded for any specific component type (StatRepInt32, StatRepFloatArray, ActiveAbilities, Cooldowns, CombatSkills, etc.)
- StatsComponent has 11 handles (mostly FastArrays) per `RE-AOC-CLASSES.md:700-714`
- AbilityComponent has 4 handles, all CustomDelta (`RE-AOC-CLASSES.md:916-925`)
- CombatInfo has 0 Replicated handles — pure CustomDelta (`RE-AOC-CLASSES.md:47-49`)
- **Falsified hypothesis (B1 investigation, 2026-08-02):** `captured_subobject_506.bin` was initially
  hypothesized to be a self-framing fast-array delta. Resolved as PackageMap export section +
  V3 content blocks + trailing garbage. Evidence against self-framing: (1) the per-element value
  reader (`sub_44E6570`) is a reflection/type-switch — element values require the FRepLayout
  property-type table; fast arrays are NOT self-framing at the element-value level; (2) probe runs
  over maxProps {16,32,64,89,128,256} and all known readers produced no grammar exact-fit

#### 13.10 Forward Reference Resolution (Unknown)
- PC.AcknowledgedPawn → AoCPawn (declared pkt#24-29, used pkt#22) — MEDIUM risk
- PC.PlayerState → AoCPlayerState (declared pkt#24-29, used pkt#22) — MEDIUM risk
- Does AoC client support lazy forward-reference resolution? Unknown

#### 13.11 NMT Opcodes 7-253 (Unknown)
- 40+ distinct unknown NMT opcodes identified in bootstrap analysis
- Only opcodes 0-4 are understood
- No doc maps these to specific functionality

---

## §14 Cross-Document Contradictions

### Resolved Contradictions

#### 14.1 Property Encoding — SIP-Handle vs 32-bit cmd_index
**Most significant unresolved contradiction** across all docs:

| Document | Encoding |
|----------|----------|
| `aoc-wire-format-decoded.md` | 32-bit cmd_index (byte-aligned) |
| `wire-format.md` §16 | 32-bit cmd_index + phase model (0xDEADBEEF terminator) |
| `pc-spawn-handle-catalog.md` | SIP-handle (UE5 RepLayout style) |
| `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` | SIP-handle |
| `Spawn v3.md` (your doc) | SIP-handle (vtable[400] for handles) |
| `RE-FINDINGS-COMPLETE-PROPERTY-DISPATCH.md` | SerializeInt(cmd_handle, max=N) — fixed-width, NOT SIP |

**Most likely resolution** (per `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` synthesis):
- **V3 block level** (outer): SIP-encoded handles within `[1][1]` RepLayout blocks
- **RepLayout dispatch level** (inner): 32-bit cmd_index used internally by Function G/Function J for phase iteration
- The SIP-handle is what the wire actually contains between V3 block boundaries; cmd_index is the server-side emitter's internal indexing before converting to SIP for the wire

#### 14.2 NetGUID 7193 Was Wrongly Identified
`RE-AOC-BINARY-GROUND-TRUTH.md` (2026-04-26) corrects a major prior error:
- **Prior assumption**: NetGUID 7193 on ch=3 = APlayerState
- **Correction**: NetGUID 7193 = **UAoCStatsComponent** (11 replicated properties)
- APlayerState lives on a **separate channel** (not ch=3)

#### 14.3 ChName EName Values Corrected
`RE-AOC-BINARY-GROUND-TRUTH.md` and `RE-V3-SUBOBJECT-TARGETING.md`:
- **Prior**: ch=3 uses EName=102
- **Correction**: ch=3 uses EName=**71** and **103**; EName=102 never appears

#### 14.4 0xDEADBEEF Terminator Absent from pkt#22 [UNCERTAIN]
`wire-format.md §16` describes `sub_14504F1A0` (Function G) as the top-level RepLayout iterator that emits `[cmd_index][body]*[0xDEADBEEF]` per phase. The sentinel is checked by the reader. However:
- The writer **conditionally emits** the terminator — gated on `!a2[26] || v31 != *(v7+160)` (archive position actually advanced, per `aoc-wire-format-decoded.md:358-374`)
- If no properties were written in a phase, the terminator is skipped
- An exhaustive bit-position scan of pkt#22's 853-bit tail finds **zero occurrences** of `DE AD BE EF`
- The `SIP(handle=0)` terminator used in `[1][1]` V3 RepLayout blocks is a **separate mechanism** from the Function G sentinel

**Uncertainty**: The Function G conditional guard is understood, but whether the condition was simply false for pkt#22 (explaining absence) vs. Function J having its own framing that the scanner can't recognize is unresolved. See `aoc-wire-format-decoded.md:358-374` for competing hypotheses.

#### 14.5 CustomDelta Usage Is Narrower Than Previously Thought
`master-plan-multiplayer.md` (Update #1) corrects `session-save-2026-04-21.md`:
- **Prior**: "AoC uses CustomDelta heavily (80%+ of character state)"
- **Correction**: Only **FFastActorLocationArray** exists; identity fields are standard RepLayout
- CustomDelta IS used on StatsComponent/AbilityComponent/CombatInfo (per `re-apawn-playerpawn-c.md`)
- But per-property NetSerialize overrides do NOT exist

### Remaining Contradictions

#### 14.6 V3 Block Topology — Superseded by 2026-07-30 Bit-Walk
The 16-block topology from the Oracle §1.2 is **superseded** — it came from misaligned walkers. See the VERIFIED CORRECTION banner at the top of this document for the corrected topology. The superseded claims are preserved below as historical context:

**SUPERSEDED — PC Spawn V3 Block Topology (16 Blocks)**:
The 16-block structure (0-15) was confirmed across `pc-spawn-handle-catalog.md`, `native-bootstrap-sequence.md`, `aoc-wire-format-decoded.md`, and `first-100-minimal-ordered-subset.md`:

| Block | Header | Confirmed | Details |
|-------|--------|-----------|---------|
| 0-2 | `[0][0]` | ~~Yes~~ | ~~Empty dynamic sub-objects, subIdx=0~~ |
| 3 | `[0][0]` | ~~Yes~~ | ~~Empty, subIdx=63~~ |
| 4 | `[0][0]` | ~~Yes~~ | ~~Empty, subIdx=1, stably=1~~ |
| 5-7 | `[0][0]` | ~~Yes~~ | ~~Empty placeholders~~ |
| 8 | `[0][1]` | ~~Yes~~ SUPERSEDED | ~~Actor-root, 8-bit payload (flag=0 compact, bTearOff)~~ |
| 9 | `[1][0]` | ~~Yes~~ SUPERSEDED | ~~Stably-named subobj, subGuid=4873~~ |
| 10 | `[1][1]` | ~~Yes~~ SUPERSEDED | ~~RepLayout with 110-bit payload, 6 nested inner sub-objects~~ |
| 11 | `[1][1]` | ~~Yes~~ SUPERSEDED | ~~1-bit boolean init~~ |
| 12-13 | `[0][0]` | ~~Yes~~ SUPERSEDED | ~~Empty placeholders~~ |
| 14 | `[0][1]` | ~~Yes~~ SUPERSEDED | ~~Actor-root, 96-bit payload (flag=1 SIP cmd-tree, cmdIndex=118)~~ |
| 15 | `[0][0]` | ~~Yes~~ SUPERSEDED | ~~Empty placeholder~~ |
| (16) | — | DROPPED | GlobalGMCommands — truncated in capture, not needed |

**Corrected topology** (from VERIFIED CORRECTION banner):
- Blocks 0–8 = `[0][0]` stubs (13b each; block 4 = SIP(1) stably=1, 11b; block 3 = SIP(63); block 8 = SIP(33))
- Block 9 @4126 = `[0][0]` + 128-bit GUID + stably=0 + bNew=1 + byte `0xEE` (140b) — dynamic full-GUID sub-object
- Block 10 @4266 = `[0][1]` + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload (106b) — actor-root
- Blocks 11+ @4372 = capture-specific garbage; clean parse ends at bit 4372

---

## §15 Confirmed-vs-Discarded

### External Claims vs AoC Reality

| Claim (external, discarded) | AoC reality (confirmed) |
|------------------------------|--------------------------|
| 11-bit unencrypted header, rest encrypted from bit 11 | 38-bit unencrypted header; **no encryption anywhere** |
| Header = 5 + 1(handshake@5) + 1(restart@6) + 4 bits | Header = magic(32)+session(2)+client(3)+handshake(1) = 38; handshake bit is bit 37 |
| Sequence = 12 bits | Sequence = **14 bits** (`0x3FFF`) |
| AckedSeq = 14 bits | AckedSeq = **14 bits** (matches) |
| Custom field inside "Packed Header Bunches" (variable) | Custom field = fixed **48 bits**, separate region after packet-notify history |
| Bunches directly after packed header | Bunches after PacketInfo (hasPktInfo+jitter+hasFrameTime) |

### What Is Verified-Correct, Do NOT Touch
- Export section + `SerializeNewActor` + bunch bit-length framing (`payloadBits` / `bunchDataBits`)
- PME=1 on PC bunch
- PC V3 bit-length framing — FIXED: `PcV3BlockGenerator.Build` no longer appends a synthetic V3 end marker and returns exact `out int payloadBits`; `BuildBunch` declares `bunchDataBits = (uint)payloadBits`
- PC bunch `bHasPackageMapExports=1` — FIXED: `BuildBunch` now sets `ExplicitHasPme = true, HasPmeValue = true` (PC always emits exports via `BuildPcExportEntries`)
- PC V3 block-frame SIP/payloadBits framing – FIXED (IDA confirmed): `ReadContentBlockPayload` (`sub_3F2DA40`) ALWAYS reads `SIP(payloadBits)` after the block header + sub-path for `[0][0]`/`[1][0]` blocks. The generator was missing this per-block SIP, causing the reader to consume the next block's header bits as the SIP value, misaligning all subsequent blocks and eventually reading past the bunch end → `ContentBlockFail`. Fixed: `WriteSubobjDynamic` and `WriteStablyNamedSubobj` now emit `w.WriteSip(payloadBits)` after sub-path data (always `SIP(0)` for blocks without payload). ~~IDA bit order confirmed: first read bit = isChannelActor, second bit = hasRep~~ — **corrected 2026-08-24 (`sub_3F2C340` decompile): bit0 is an out-flag consumed by the payload reader, bit1=1 returns the channel actor; owner `wire/ReplicationGrammar.md` §2.1.**
- `SerializeNewActor` succeeds — channel 3 opens. The client resolves `AoCPlayerControllerBP_C` (NetGUID 16777216, replicator created). PC channel 3 is open.

### What Is NOT Done / Out of Scope
- **AES-GCM / NMT channel encryption.** The original C++ emulator does not implement it either, so there is no reference behavior to port. The UE5 channel stays cleartext.
- **Full-replay parity (Phase 3).** The actor-root format is implemented (Phase 2: `ActorRootReader.Decode`, port of `sub_1444E55B0`), but full-replay parsing still diverges from the client: 34,295 blocks flagged MALFORMED (trailing-SIP grammar divergence), channel count 676 vs the schema's 362, and `actor_path` is null pending export-FString capture.
- **Legacy `udp_tether_server.h`** (single-packet `open_session`, no retransmit ring) — deliberately not ported; it makes the real client hang.
- **Persistent store migration / schema evolution.** `EmulatorDbContext` uses `EnsureCreated()` — no EF Core migrations. If the schema changes, delete the DB file (default: temp file). A production emulator would need real migrations.
- **XClient proxy-mode forwarding** (`proxy_forward`, `set_proxy_channel`, `set_relay_callback`) — emulator is emulation-only.
- **Actual game client launch** — operator responsibility. The emulator only serves the ICS services the client talks to.

### Spawn Debugging Status (Current)
> **`AOC_SPAWN_SOURCE` is retired.** The *generated* path is the **only** spawn source: `NativeConnectSequencer.OnHandshakeComplete` calls `PlayerPawnSplicer.Assemble` unconditionally. The captured-replay paths (`AssembleWithCapturedTail`, `PossessionBunch.BuildVerbatim`) are retained for diagnostics only. The one live spawn env var is **`AOC_SPAWN_MINIMAL`** (`NativeConnectSequencer.cs`): unset/default emits 4 bunches `{PC, Pawn, PlayerState, Possession}`; `AOC_SPAWN_MINIMAL=0` emits all 5 (adds NameUpdate).

- `PcV3BlockGenerator.cs` compiles and is the current PC spawn emitter (fully synthetic:
  SNA + the genuine-proven 40-zero-bit PC post-transform tail (`PostTransformTailBits`,
  2026-08-24) + 4 raw-128 component blocks, EOF — **no terminator block** (the former
  `[0][1]`+`bit(0)`+`SIP(0)` PreInit terminator was retired 2026-08-24: the genuine
  stream never emits one and the client's block loop exits on reader exhaustion; the old
  `WriteSubobjDynamicWithFullGuid` helper also no longer exists). Grammar owner:
  `wire/ReplicationGrammar.md` §2–§3 (the archive INFO doc is historical only).
- Pawn and PlayerState spawn bunches: Generated by `SpawnEmitters.BuildPawnSpawn` / `BuildPlayerStateSpawn` with correct export + SNA structure. The actor-root format is decoded now (Phase 2: `ActorRootReader.Decode`); a live-client re-test confirming the full spawn sequence is still pending.
- Phase B (delta updates): `ActorState` + `PropertyEmitter` implemented, per-channel flush policy active (reliable channels emit, unreliable discard). Not yet tested end-to-end.
- Channel-3 reliable ordering is load-bearing. `PlayerPawnSplicer.AllBunches` emits Possession (seq 955) BEFORE NameUpdate (seq 956) so the PC channel sequence is monotonic `954 → 955 → 956`. An out-of-order Possession (955 after 956) makes the client drop the channel.
- 5-second delay after `MapLoaded`. `NativeConnectSequencer` waits ~5s after the client reports map load before sending spawn bunches, to avoid racing the client's level-streaming. Timing was NOT the root cause of the earlier "no spawn" (that was the missing fixture), but the delay is kept.
- `IsControl` on spawn bunches is verified against the C++ source and must stay `true` — the only `bControl = 0` bunches in the spawn sequence are the NMT control-channel bunches; everything that opens an actor channel is `bControl = 1`.

### Verified Against the Real Client
- Full flow reaches in-game: launcher REST login (5000) → tether UDP (19021) → client REST+gRPC on 5001 → `GetWorlds`/`GetCharacters`/`SelectCharacter`/`Play` → UDP game handshake (7229) → Session-G spawn bunches → in-game.
- **Character create/get/select persists** across client reloads (and across server restarts by default) via the SQLite store (`Aoc.Store`). The default `EmulatorDb` is `data/emulator.db` under the server content root (gitignored); override with the `EmulatorDb` config key if needed.
- All 250 verified tests green (Aoc.Protocol.Tests 114 + Aoc.GameServer.Tests 136).

- Client-side receive chain (IDA AOCClient-Win64-Shipping, 2026-10-03 run 15): `sub_42453D0` = `UNetConnection::ReceivedPacket` -> `sub_1D4C9D0` = `FPacketHandler::ProcessPacket`. The path strips the 38-bit outer header and the termination bit, byte-aligns (ceil), and DISCARDS the whole packet when the remainder's last byte is 0 (failure 28, "Received packet with 0's in last byte of packet"); a keep-alive parse whose reader overruns logs failure 31 ("Failed to read extra PacketHeader information"). Measured against the genuine capture: all 28,930 genuine S>C packets with bunches carry EXACTLY a 2-bit gap between the last bunch's data end and the termination = [sentinel '1'][termination '1'] (proof + the client-side check mirrored as regression tests: `S1dGenuineChallengeParse` / `S1dChallengePacketDump` -> `Debugging/output/s1d_genuine_challenge_parse.txt`).
