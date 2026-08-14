
# Packet Structure Oracle

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> The 16-block topology in §1.2 below is **superseded** — it came from misaligned walkers.
> Verified: blocks 0–8 are `[0][0]` stubs (13b each; block 4 = SIP(1) stably=1, 11b; block 3 =
> SIP(63); block 8 = SIP(33)); block 9 @4126 = `[0][0]` + 128-bit GUID (Obj=169435597217
> Srv=983040 Rnd=532217856) + stably=0 + bNew=1 + byte `0xEE` (140b); block 10 @4266 =
> `[0][1]` + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload (106b). Blocks 11+ @4372 are
> capture-specific garbage. Block 8 is NOT `[0][1]` 8-bit actor-root; block 9 is NOT `[1][0]`
> subGuid=4873; block 10 is NOT `[1][1]` 110-bit; "block 14" 96-bit payload `DD 93 60...`
> exists in zero fixtures; GlobalGMCommands "block 16" is HYPOTHESIS.

This is a comprehensive analysis against `INFO - V3 Block Payload Reference.md` & `INFO - Spawn v3.md`

## 1. WHAT IS CONFIRMED (Matches Existing Docs)

### 1.1 V3 Content Block Header (4 Combinations)
The 2-bit V3 header is confirmed, but the source documents **disagree** on whether `[0][1]` includes a NumPayloadBits field (see footnote).

| Header | Meaning | Confirmed By |
|--------|---------|-------------|
| `[0][0]` | Dynamic/null sub-object with SIP(subIdx) | V3 Ref, Spawn v3, AOC-WIRE-FORMAT-RE-KNOWLEDGE, ue5-actor-replication-wire-format |
| `[0][1]` | Actor-root (no RepLayout), SIP(NumPayloadBits) + payload † | AOC-WIRE-FORMAT-RE-KNOWLEDGE‡, PATH-X-IMPLEMENTATION§ |
| `[1][0]` | Stably-named sub-object, no payload | V3 Ref, Spawn v3, AOC-WIRE-FORMAT-RE-KNOWLEDGE |
| `[1][1]` | Actor-root with RepLayout, SIP(NumPayloadBits) prefix | V3 Ref, Spawn v3, AOC-WIRE-FORMAT-RE-KNOWLEDGE, PATH-X-IMPLEMENTATION |

† **Source contradiction**: `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` and `PATH-X-IMPLEMENTATION.md` say `[0][1]` DOES include `SIP(NumPayloadBits)`. `ue5-actor-replication-wire-format.md §5.1.1` claims `bHasRepLayout=0` means "no NumPayloadBits" (payload extends to end of bunch). The IDA-decompiled evidence (AOC-WIRE-FORMAT-RE-KNOWLEDGE) and capture analysis confirm the size field IS present.

‡ `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md:381`: `[0][1] — channel-actor root, no RepLayout (Sip(NumPayloadBits) + payload)`
§ `PATH-X-IMPLEMENTATION.md:66-70`: channel-actor block format includes `[SIP] NumPayloadBits`

### 1.2 PC Spawn V3 Block Topology (16 Blocks)
The 16-block structure (0-15) is confirmed across `pc-spawn-handle-catalog.md`, `native-bootstrap-sequence.md`, `aoc-wire-format-decoded.md`, and `first-100-minimal-ordered-subset.md`:

| Block | Header | Confirmed | Details |
|-------|--------|-----------|---------|
| 0-2 | `[0][0]` | Yes | Empty dynamic sub-objects, subIdx=0 |
| 3 | `[0][0]` | Yes | Empty, subIdx=63 |
| 4 | `[0][0]` | Yes | Empty, subIdx=1, stably=1 |
| 5-7 | `[0][0]` | Yes | Empty placeholders |
| 8 | `[0][1]` | Yes | Actor-root, 8-bit payload (flag=0 compact, bTearOff) |
| 9 | `[1][0]` | Yes | Stably-named subobj, subGuid=4873 |
| 10 | `[1][1]` | Yes | RepLayout with 110-bit payload, 6 nested inner sub-objects |
| 11 | `[1][1]` | Yes | 1-bit boolean init |
| 12-13 | `[0][0]` | Yes | Empty placeholders |
| 14 | `[0][1]` | Yes | Actor-root, 96-bit payload (flag=1 SIP cmd-tree, cmdIndex=118) |
| 15 | `[0][0]` | Yes | Empty placeholder |
| (16) | — | DROPPED | GlobalGMCommands — truncated in capture, not needed |

### 1.3 SIP Encoding — AoC LOW-BIT (Confirmed)
`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` is definitive:
- **AoC-SIP**: `byte = ((value & 0x7F) << 1) \| (has_more ? 1 : 0)` — **LOW-BIT continuation** (bit 0 = more)
- Stock UE5 uses HIGH-BIT continuation (bit 7 = more)
- This is confirmed by `IDA-BUNCH-PARSER-GUIDE.md` expected patterns (`test ..., 0x01` for AoC)

### 1.4 FIntrepidNetworkGUID (Confirmed)
All wire-format docs agree:
- 16 bytes = 4 × uint32 LE: `[ObjectId_Low] [ObjectId_High] [ServerId] [Randomizer]`
- Replaces stock UE5's FNetworkGUID (SerializeIntPacked64, variable-length)
- Confirmed by `aoc-wire-format-decoded.md`, `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`, `ue5-packagemap-internals.md`

### 1.5 Bunch Header Fields (Confirmed)
`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` and `ue5-actor-replication-wire-format.md` confirm:
- bControl, bCtrlOpen, bClose, CloseReason, bIsReplicationPaused, bReliable
- SIP ChIndex, bHasPackageMapExports, bHasMustBeMappedGUIDs, bPartial
- ChSequence (10/12 bits), PartialFlags, ChName, BDB (13 bits)
- AoC uses **3 partial bits** (p0 p1 p2) vs stock UE5's 2 bits (`world-bootstrap-findings.md`)

### 1.6 Export Section Format (Confirmed)
`aoc-wire-format-decoded.md` and `ue5-packagemap-internals.md`:
- `bHasPackageMapExports=1` → uint32 NumExports → 411-bit field mask → export entries
- Each export: 128-bit GUID + uint8 ExportFlags (3 bits) + optional recursive outer + FString path
- ExportFlags: bHasPath (bit 0), bNoLoad (bit 1), bHasNetworkChecksum (bit 2)
- NET_CHECKSUM is a no-op in shipping builds

### 1.7 SerializeNewActor Format (Confirmed)
`serialize_new_actor_analysis.md` and `world-bootstrap-findings.md`:
- 3×128-bit GUIDs (Actor, Archetype, Level) + 4 transform flags + optional packed vectors
- FRotator::NetSerialize: variable-length conditional short encoding (3-51 bits)
- FVector_NetQuantize10: adaptive SerializeInt (5 bits) + quantized components

### 1.8 36-Handle Schema for PlayerController (Confirmed)
`pc-spawn-handle-catalog.md` and `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`:
- Handles 1-13: AActor fields (AuthServerIDReplicated, bReplicateMovement, Instigator, Owner, bAlwaysRelevant, etc.)
- Handles 14-15: AController fields (PlayerState, Pawn)
- Handles 16-17: APlayerController fields (TargetViewRotation, SpawnLocation)
- Handles 18-35: AAoCPlayerController-specific fields (CaravanLaunchNode, SummonCooldownTimer, DefaultRespawnInfo, etc.)
- Handle 0 = terminator
- Handle width: ceil(log2(37)) = 6 bits

### 1.9 Actor-Root Flag-Bit Selection (Confirmed)
`Spawn v3.md` and `RE-FINDINGS-FOBJECTREPLICATOR.md`:
- Flag=0: Compact SerializeInt format (handle + type-determined value, no SIP prefix)
- Flag=1: Full SIP cmd-tree format (SIP(cmdPlus1) + SIP(valueBits) + value, terminator=0)
- Fast path (sub_44E5420) vs normal path (sub_44E4A40) via context flag at +240

### 1.10 Subobject Targeting Format (Confirmed)
`RE-V3-SUBOBJECT-TARGETING.md`:
```
[1 bit] bOutermostEnd = 0
[1 bit] bIsChannelActor = 0
[SIP] subobject_netguid
[SIP] NumPayloadBits
[inner property stream]
[1 bit] bOutermostEnd = 1
```

---

## 2. WHAT IS DISPROVEN / CORRECTED

### 2.1 CRITICAL: Property Encoding — SIP-Handle vs 32-bit cmd_index
This is the **most significant unresolved contradiction** across all docs:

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

### 2.2 NetGUID 7193 Was Wrongly Identified
`RE-AOC-BINARY-GROUND-TRUTH.md` (2026-04-26) corrects a major prior error:
- **Prior assumption**: NetGUID 7193 on ch=3 = APlayerState
- **Correction**: NetGUID 7193 = **UAoCStatsComponent** (11 replicated properties)
- APlayerState lives on a **separate channel** (not ch=3)

### 2.3 ChName EName Values Corrected
`RE-AOC-BINARY-GROUND-TRUTH.md` and `RE-V3-SUBOBJECT-TARGETING.md`:
- **Prior**: ch=3 uses EName=102
- **Correction**: ch=3 uses EName=**71** and **103**; EName=102 never appears

### 2.4 TArray Count Is uint16, Not int32 (Confirmed)
Confirmed by IDA decompile of `sub_145035420` (Function C — TArray element serializer):

- Wire format: **[uint16 count] + [element bodies]** (16 bits LSB-first, bit-contiguous)
- Max count = 0xFFFE (65534); count ≥ 0xFFFF treated as error
- Element bodies are back-to-back using the element type's own NetSerialize length (no per-element delimiter)
- On LOAD, if received count differs from current array length, the load path resizes the array

Sources:
- `aoc-wire-format-decoded.md:224-254`: Full decompile of Function C, cites `sub_145035420`
- `wire-format.md:407-469`: Same function with register-level detail: `v39 = *(_WORD *)(v4 + 8)` confirms 16-bit read
- `PROJECT-OVERVIEW.md:145`: `Function C / F-body — TArray element serializer, uint16 Num + per-elem dispatch`
- `ue5-actor-replication-wire-format.md:508-514`: Stock UE5 also uses `operator<<` uint16 for array count
- `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md:89-90`: `MustBeMappedGUIDs` count also uses uint16

### 2.5 0xDEADBEEF Terminator Absent from pkt#22 [UNCERTAIN]
`wire-format.md §16` describes `sub_14504F1A0` (Function G) as the top-level RepLayout iterator that emits `[cmd_index][body]*[0xDEADBEEF]` per phase. The sentinel is checked by the reader. However:

- The writer **conditionally emits** the terminator — gated on `!a2[26] || v31 != *(v7+160)` (archive position actually advanced, per `aoc-wire-format-decoded.md:358-374`)
- If no properties were written in a phase, the terminator is skipped
- An exhaustive bit-position scan of pkt#22's 853-bit tail finds **zero occurrences** of `DE AD BE EF`
- The `SIP(handle=0)` terminator used in `[1][1]` V3 RepLayout blocks is a **separate mechanism** from the Function G sentinel

**Uncertainty**: The Function G conditional guard is understood, but whether the condition was simply false for pkt#22 (explaining absence) vs. Function J having its own framing that the scanner can't recognize is unresolved. See `aoc-wire-format-decoded.md:358-374` for competing hypotheses.

### 2.6 CustomDelta Usage Is Narrower Than Previously Thought
`master-plan-multiplayer.md` (Update #1) corrects `session-save-2026-04-21.md`:
- **Prior**: "AoC uses CustomDelta heavily (80%+ of character state)"
- **Correction**: Only **FFastActorLocationArray** exists; identity fields are standard RepLayout
- CustomDelta IS used on StatsComponent/AbilityComponent/CombatInfo (per `re-apawn-playerpawn-c.md`)
- But per-property NetSerialize overrides do NOT exist

### 2.7 Partial Bunch Invariant
`phase-ii-postmortem.md` documents a critical failure mode:
- Mutating `bPartialInitial` fragments causes client to hang in loading loop
- The client validates total reassembled size — same-length patches work, length changes fail
- This is an AoC-specific invariant, not in stock UE5

### 2.8 Actor-Class Fingerprint Corrections
`world-bootstrap-findings.md` corrects prior actor identification:
- Wave 1: PC on ch=3, 3302 bits (confirmed)
- Wave 2: Character actors on ch=14/24/40/43/51/67, 4326 bits each (7 instances)
- Wave 3: NPC actors on ch=71/78/90/94/100/101/104/108/110/111/127/182, 5350 bits each (19 instances)
- Wave 5: Hardcoded respawn node on ch=40, 50 bits, repeats 24+ times

---

## 3. NEW INFORMATION NOT IN EXISTING DOCS

### 3.1 Complete FRepCmdType Enum (26 Types)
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
| 13-18 | FEnumProperty + various | TBD |
| 19 | Likely FFieldPathProperty | TBD |
| 20 | Likely FDoubleProperty | 64 bits |
| 21 | FBoolProperty native bool | 1 bit |
| 22 | FStructProperty + NetSerializer | variable |
| 23 | FStructProperty + special marker | variable |
| 24 | FByteProperty/uint8 | 8 bits |
| 25 | Likely FSubobjectProperty | variable |

### 3.2 FRepLayoutCmd and FRepParentCmd Structs
`RE-COMPLETE-FRepCmdType.md`:
- **FRepLayoutCmd** (32 bytes): Property*, FName, PropertyClassRepIdx, RelativeOffset, ParentIndex, Handle, CompatibleChecksum, Type, Flags, Reserved[2]
- **FRepParentCmd** (48 bytes): Property*, FName, ArrayIndex, RepIndex, RoleSwapIndex, Flags (0x10=conditional, 0x20=hasObject, 0x40=RepNotify, 0x400=DynamicArray)
- Handle assignment: walk UField, filter `(flags & 0x480) == 0x80`, add ArrayDim ParentCmd entries, sequential

### 3.3 FObjectReplicator Server-Side Layout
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

### 3.4 Complete AoC PlayerState Property Catalog (20 Properties)
`re-aocplayerstate.md`:
Handles 1-20 with types, OnRep addresses, and CPF flags. Key properties:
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

### 3.5 PlayerPawn_C: 6 Subobject Components
`re-apawn-playerpawn-c.md` — the most detailed Pawn analysis:

| Component | Properties |
|-----------|-----------|
| AlignmentComponent | Alignment (UInt32), CorruptionLevel (UInt32), CurrentCorruption (UInt32), FactionId (UInt32) |
| InteractInfo | bCanInteract (Bool), InteractType (UInt8), InteractRange (Float) |
| CharacterInformationComponent | CharacterName (FString), PrimaryArchetype (UInt32), CharacterRace (UInt32), CharacterGender (UInt32), CharacterCitizenNodeId (NetGUID), CharacterCustomization (ByteArray, 16-float), AppearanceIDs (ByteArray), CharacterTitle (FString), CharacterGuildName (FString) |
| CharacterCombatInformationComponent | CombatState (UInt8), InCombat (Bool), CurrentTarget (NetGUID), CombatSkills (CustomDelta), ActiveTargets (CustomDelta) |
| AbilityComponent | ActiveAbilities (CustomDelta), Cooldowns (CustomDelta), HotbarSlots (CustomDelta), ChannelingData (CustomDelta) |
| StatsComponent | HealthData (CustomDelta), ManaData (CustomDelta), StaminaData (CustomDelta), CurrentHealth/MaxHealth/CurrentMana/MaxMana/CurrentStamina/MaxStamina (Float) |

### 3.6 Wire Format Per Property (Complete)
`RE-FINDINGS-COMPLETE-PROPERTY-DISPATCH.md`:
```
[SerializeInt(max=NumProperties)]  cmd_handle    ~8 bits
[SerializeIntPacked]                NumBits       1-5 bytes
[NumBits bits]                      property data
```
- SerializeInt bit width: ceil(log2(NumProperties))
- SerializeIntPacked: AoC-SIP variable 1-5 bytes
- Bit-packed at non-byte-aligned positions (byte-level memcmp NEVER works for numeric properties)
- FString is the exception: Serialize(void*, int64) aligns to byte boundary

### 3.7 FastArraySerializer Wire Format
`re-deep-customdelta-db.md`:
```
BaseReplicationKey (int32)
ArrayReplicationKey (int32)
NumChanged (int32)
  loop: ReplicationID (int32) + NumBits (int32) + data
NumDeleted (int32)
  loop: ReplicationID (int32)
```

### 3.8 UFilteredActorTrackingRegistry (Multi-Client Broadcast)
`re-deep-customdelta-db.md` — 6 methods:
- GetActorLocationsToRequeryForInstigators
- CalculateRelevantTrackersForActorActorLocation
- IsLocationRelevantToTracker
- GetLocationUpdatesForServer
- GetAllActorLocations
- UpdateServerRelevancyTable

### 3.9 NMT Opcode Frequency Table (40+ Opcodes)
`bootstrap-2000-catalog.md`:
| Code | Opcode | Count |
|------|--------|-------|
| 0 | NMT_Hello | 2,733 |
| 1 | NMT_Welcome | 14 |
| 2 | NMT_Upgrade | 8 |
| 3 | NMT_Challenge | 2 |
| 4 | NMT_Netspeed | 4 |
| 7-253 | Unknown | 40+ distinct opcodes |

### 3.10 Per-Channel Subobject NetGUID Histogram
`RE-V3-SUBOBJECT-TARGETING.md` (from 29,010 packets):
| Channel | GUID | Updates | Size | Hypothesis |
|---------|------|---------|------|------------|
| ch=3 | 7193 | 6 | max 2,755 bits | UAoCStatsComponent |
| ch=4 | 64 | 6 | max 1,857 bits | Pawn? |
| ch=8 | 84, 81 | 15+14 | small | components |
| ch=9 | 72, 11934 | 15+1 | 256-1000 bits | mixed |
| ch=12 | 13523 | 4 | 2,486 bits | another big actor |
| ch=20 | 111 | 40 | 52 bits | small ticker |

### 3.11 AoC Opcode 3 — Post-Login Bunch
`native-bootstrap-sequence.md` and `re-aoc-opcode-3.md`:
- pkt#0: opcode byte `0x03` + FString `"50995344\0"` (9 chars, per-session)
- Not stock UE5 FNetControlMessage
- Runtime-generated per session (not hardcoded)
- Hypothesis: session ID, crypto seed, or build version
- `ENetCloseResult::ControlChannelMessageUnknown` at VA `0x149F5C100` has 1 reference

### 3.12 Traffic Shape Breakdown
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

### 3.13 Packet Outer Framing — Precise Bit Positions
`ue5-packet-format-analysis.md`:
- FPackedHeader: 32 bits (HistoryWordCount-1: 4 bits, AckedSeq: 14 bits, Seq: 14 bits)
- SequenceHistory: 32 × N bits (N = HistoryWordCount, 1-8)
- bHasPacketInfoPayload: 1 bit at bit 64 (EngineNetVer >= 14)
- JitterClockTimeMS: 10 bits at bits 65-74
- bHasServerFrameTime: 1 bit (server only)
- FrameTimeByte: 8 bits (server only)
- Termination bit: 1 bit (value = 1)

### 3.14 Actor-Root Function Map (IDA Confirmed)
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

### 3.15 Custom Delta Format (Movement Field)
`ue5-actor-replication-wire-format.md` Phase 3:
- Flags byte = 0x2C for player movement
- SIP(remaining_bits) → Location (WritePackedVector) → Rotation (3×uint8) → Velocity (WritePackedVector) → AoC game state
- 97.1% of Ch 19 payloads are Custom Delta, not RepLayout
- Movement field sizes: Timer/Heartbeat (58-212b), Movement (220-268b), Full State (460-726b)

### 3.16 Network Configuration (From AssetRegistry.json)
`option-d-analysis.md`:
- NetDriver: `/Script/IntrepidNet.IntrepidNetDriver` (custom!)
- ReplicationGraph: `/Script/GameSystemsPlugin.AoCReplicationGraph` (multithreaded!)
- MagicHeader: `8C591A2F0345788A8EE3AE2486379C52`
- IsPushModelEnabled: 1
- NetServerMaxTickRate: 30
- MaxPlayers: 500
- TotalNetBandwidth: 1,000,000,000 (1 Gbps!)

### 3.17 UActorChannel Struct Layout
`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`:
- 624 bytes to RepState root
- +48 Connection
- +50 ChannelFlags
- +80 State flags
- +136 PackageMap
- +144 ActorNetGUID
- +6176: OpenAcked bundle list

### 3.18 FInBunch Struct Layout
`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md`:
- +8: `{int* pos, int* end}` byte-iterator
- +168: bit-position save slot
- +228: PacketId
- +232: Flag byte A (bOpen/bClose/bReliable)
- +233: Flag byte B (bHasMustBeMappedGUIDs)

### 3.19 5-Phase Bootstrap Segmentation
`first-100-packets-inventory.md`:
| Phase | Packets | Bytes | Bits | Description |
|-------|---------|-------|------|-------------|
| 1 | 0-2 | 213 | 1,206 | AoC opcode 3, keepalive, NMT_Welcome |
| 2 | 3-21 | 399 | 19 | 19 trivial keepalives |
| 3 | 22-29 | 1,292 | 10,009 | PC ActorOpen + early NPC spawns |
| 4 | 30-45 | 15,645 | 122,624 | Bulk GUID exports (978B each) |
| 5 | 46-99 | 48,780 | 391,186 | Mixed property updates |

### 3.20 Archetype IDs (8 Confirmed)
`re-aocplayerstate.md` and `re-apawn-playerpawn-c.md`:
- 17747-17754: Bard, Mage, etc. (confirmed by CacheDB.dbc strings)
- 17748 = Cleric (captured character class)

---

## 4. REMAINING GAPS / OPEN QUESTIONS

### 4.1 Block 9 — subGuid=4873 (Unknown)
- What component/subsystem does subGuid=4873 reference?
- ~0 payload bits, stably-named sub-object [1][0]
- Not resolved by any doc

### 4.2 Block 11 — 1-bit Payload (Trivial but Load-Bearing)
- Single-bit boolean init
- Why present? What property does it set?
- Not resolved by any doc

### 4.3 Block 14 — cmdIndex=118 (Subobject/Component)
- Maps to which subobject/component in the class command table?
- PC has only 35 root properties; cmdIndex=118 is beyond that range
- Requires schema component definitions for index resolution

### 4.4 cmd_index vs SIP-Handle Encoding (Unresolved)
- The contradiction between 32-bit cmd_index (byte-aligned) and SIP-handle (variable-length) is never fully resolved
- All evidence points to two encoding layers, but the exact boundary is unclear
- **Action needed**: Direct IDA analysis of `sub_143F2DC60` (ReadPropertyChangeHeader) to confirm wire encoding

### 4.5 0xDEADBEEF Terminator (Conditional)
- `wire-format.md` says it terminates phases
- `aoc-wire-format-decoded.md` says it is absent from pkt#22
- Resolution unclear: conditional branch not taken vs. scanner limitation

### 4.6 AoC Opcode 3 Semantics (Unknown)
- Post-login reliable bunch with per-session FString payload
- Not stock UE5
- Not implemented in emulator
- Purpose unknown

### 4.7 PlayerState Channel (Not Identified)
- NetGUID 7193 = UAoCStatsComponent, NOT APlayerState
- APlayerState is on a separate channel (not ch=3)
- Which channel? Not identified in any doc

### 4.8 PlayerState NumProperties (Resolved)
`RE-PLAYERSTATE-REPLAYOUT.md` fully resolves this:

- **NumReplicated = 10** for both APlayerState and AAoCPlayerState (AAoCPlayerState adds 0 CPF_Net properties)
- Full handle-to-property mapping known (10 handles):
  - 1=Score(float), 2=PlayerId(int32), 3=bIsSpectator(bool), 4=bOnlySpectator(bool), 5=bIsABot(bool)
  - 6=bIsInactive(bool), 7=bFromPreviousLevel(bool), 8=StartTime(int32), 9=UniqueId(FUniqueNetIdRepl), 10=PlayerNamePrivate(FString)
- Handle field width = ceil(log2(10)) = 4 bits
- The earlier oracle entry ("beyond handle 10" and "only confirms 1-10") was inaccurate — `RE-PLAYERSTATE-REPLAYOUT.md` documents all 10

### 4.9 FastArray CustomDelta Wire Format (Partially Known)
- **Base envelope**: Fully RE'd — 4 int32 keys (BaseReplicationKey, ArrayReplicationKey, NumChanged, NumDeleted) + per-element ReplicationID/NumBits/body loops (`AOC-WIRE-FORMAT-RE-KNOWLEDGE.md:118-139`, `re-deep-customdelta-db.md:82-98`)
- **Per-element body encoding**: NOT decoded for any specific component type (StatRepInt32, StatRepFloatArray, ActiveAbilities, Cooldowns, CombatSkills, etc.)
- StatsComponent has 11 handles (mostly FastArrays: `StatRepInt32*`, `StatRepFloatArray*`) per `RE-AOC-CLASSES.md:700-714`
- AbilityComponent has 4 handles, all CustomDelta (`RE-AOC-CLASSES.md:916-925`)
- CombatInfo has 0 Replicated handles — pure CustomDelta (`RE-AOC-CLASSES.md:47-49`)
- `re-apawn-playerpawn-c.md` notes: "CustomDelta encoding for StatsComponent and AbilityComponent not yet determined"

### 4.10 Forward Reference Resolution (Unknown)
- PC.AcknowledgedPawn → AoCPawn (declared pkt#24-29, used pkt#22) — MEDIUM risk
- PC.PlayerState → AoCPlayerState (declared pkt#24-29, used pkt#22) — MEDIUM risk
- Does AoC client support lazy forward-reference resolution? Unknown

### 4.11 NMT Opcodes 7-253 (Unknown)
- 40+ distinct unknown NMT opcodes identified in bootstrap analysis
- Only opcodes 0-4 are understood
- No doc maps these to specific functionality

### 4.12 Packet #0 FString "50995344" (Per-Session, Unknown Purpose)
- Runtime-generated, not hardcoded
- 8-digit decimal string
- Could be session ID, crypto seed, or build version
- Not implemented in emulator

---

## 5. SUMMARY: What's Missing from Your Current Docs

| Gap | Severity | Source |
|-----|----------|--------|
| FRepCmdType enum (26 types) | HIGH | `RE-COMPLETE-FRepCmdType.md` |
| PlayerState 20-property catalog with OnRep addresses | HIGH | `re-aocplayerstate.md` |
| PlayerPawn 6-component subobject breakdown | HIGH | `re-apawn-playerpawn-c.md` |
| cmd_index vs SIP-handle contradiction | CRITICAL | `aoc-wire-format-decoded.md` vs `pc-spawn-handle-catalog.md` |
| UAoCStatsComponent correction (NetGUID 7193) | HIGH | `RE-AOC-BINARY-GROUND-TRUTH.md` |
| FastArraySerializer wire format (base envelope) | MEDIUM | `re-deep-customdelta-db.md` |
| FastArray per-element body encoding (StatsComponent, AbilityComponent, CombatInfo) | HIGH | `RE-AOC-CLASSES.md` — structure known, per-type payload not decoded |
| UActorChannel/FInBunch struct layouts | MEDIUM | `AOC-WIRE-FORMAT-RE-KNOWLEDGE.md` |
| NMT opcode frequency table (40+ opcodes) | LOW | `bootstrap-2000-catalog.md` |
| CustomDelta movement field format (flags 0x2C) | MEDIUM | `ue5-actor-replication-wire-format.md` |
| Per-channel subobject NetGUID histogram | MEDIUM | `RE-V3-SUBOBJECT-TARGETING.md` |
| Actor-root function map (8 functions with addresses) | MEDIUM | `Spawn v3.md` already has this |
| AoC Opcode 3 (unknown post-login bunch) | LOW | `native-bootstrap-sequence.md` |
| Partial bunch invariant (mutation failure mode) | HIGH | `phase-ii-postmortem.md` |
| Network config (IntrepidNetDriver, multithreaded RepGraph) | MEDIUM | `option-d-analysis.md` |
| Block 9 (subGuid=4873) — unknown component | MEDIUM | Not resolved |
| Block 11 (1-bit) — unknown property | LOW | Not resolved |
| Block 14 (cmdIndex=118) — unknown subobject | MEDIUM | Not resolved |
| PlayerState channel — not identified | HIGH | Not resolved |
| Forward reference resolution strategy | MEDIUM | `first-100-dependencies.md` |

The single most impactful addition would be documenting the **FRepCmdType enum table** and the **PlayerState/Pawn property catalogs** — these are the concrete type-to-wire-size mappings needed for any delta/emission work. The **cmd_index vs SIP-handle contradiction** is the most critical unresolved architectural question.