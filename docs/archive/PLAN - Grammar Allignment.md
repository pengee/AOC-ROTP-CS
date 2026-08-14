**Where we actually are**

* **V3 ContentBlock header / payload** – IDA-grounded. `ReadContentBlockHeader sub_3F2C340` and `ReadContentBlockPayload sub_3F2DA40` are understood. 2-bit header `[isChannelActor][hasRep]`, sub-object NetGUID path, `bStablyNamed`, `bNew`, `hasPayload`, `CloseReason` 8-bit, class GUID, `bOuterIsActor`, `NumPayloadBits = ReadSip()`. `ReadContentBlockPayload` creates a 0-bit sub-reader when `*a3 == 1`, otherwise reads `SIP(NumPayloadBits)`.
* **SerializeNewActor first principles** – ExportSection generation, Actor/Archetype/Level NetGUIDs, MAIN codec location `sub_1D30010`, 127-bit SNA tail `sub_4285F10`. Bunch framing is first-principles.
* **NetGUID minting** – `ObjectId/ServerId/Randomizer = RndFor` is understood.
* **Schema-agnostic readers** – `ContentBlockReader` for V3 blocks, `ActorRootReader` for `ReceiveProperties_r` command tree `SIP(cmd) / SIP(valueBits)` with buffer-inside-buffer recursion, `ReadPropertyChangeHeader` for LEGACY post-V3 `SerializeInt(handle,MAX) + SIP(NumPayloadBits)`.

**What is still fixture/manual driven and blocks 100%**

1. **V3 → post-V3 boundary is not formally specified**
   * Authoritative decoder shows PC ActorOpen is exactly 2 blocks: `@4126 [0][0] destroy 140b`, `@4266 [0][1] actor-root SIP(88) 106b`, ends @4372. No explicit `[isActor=1] && payload0` terminator exists in the real server capture.
   * Current emitters emit 6 blocks + explicit terminator + handle-based post-V3. Blocks 2-4 reference GUIDs `16777236/16777238/16777240` never NetGUIDAssigned → unresolvable. This desync produces `Invalid replicated field 0` → `ObjectReplicatorReceivedBunchFail`.
   * We do not have a proven rule for when the client stops V3 parsing and starts the root property substream. The transition is implicit after the actor-root block.

2. **Post-V3 root property substream grammar is incomplete**
   * We know LEGACY format `SerializeInt(handle,MAX) + SIP(NumPayloadBits) + value`. MAX is context dependent: AOC-custom `max(2,num_properties)` via hash table, or standard UE5 chunk `startHandle + numHandles`.
   * Handle maps for `AoCPlayerControllerBP_C`, `PlayerPawn_C`, `AoCPlayerStateBP` are not extracted from `Z_Construct_UClass_*`. Handles are hard-coded/placeholder. First post-V3 handle for PC is unknown without schema.
   * V3 uses byte-granular SIP continuation-bit-first; post-V3 uses bit-packed SIP. Exact alignment/padding at the transition is not proven.

3. **SpawnTailResidualBits / CloseReason / LocationMaxBits are capture-derived**
   * 127-bit SNA tail is claimed stock UE5.6 but derivation of `has(1)+quantize(1)+slot69(0 bits)+SMALL/MAIN` per vector is not fully verified for all actors.
   * `CloseReason 0xEE/0x1F`, `LocationMaxBits=24`, spawn location constants, randomizer seed semantics are fixture literals.

4. **NetGUID export interaction with V3 blocks is heuristic**
   * `ReadSubGuid` SIP-peek/rewind with `>65535` discriminator is retained for oracle comparison, not proven canonical. Client reads full 128-bit GUID unconditionally for sub-object path per IDA, yet emitters mix SIP index forms.

5. **Possession/NameUpdate first-principles missing**
   * RPC handles 45/142/13, NameUpdate `cmd_index=0x6A`, channel/sequence constants `PcChannel=3`, `PcChSequence=954`, `ServerId=60`, `ChNameENameIdx=102` are capture-derived. Bunch header flags assumed correct.

6. **Pawn / PlayerState unverified**
   * Only PC has verified two-block topology. Pawn/PlayerState emitters use placeholder GUIDs and synthetic payloads. Their V3 → post-V3 boundaries are unknown.

**Steps to reach 100% understanding with no fixture dependency**

**Phase A – Formal grammar specification**
* Build `docs/Consolidated/ReplicationGrammar.md` as single source of truth:
  * SerializeNewActor export + MAIN codec + SNA tail with IDA refs.
  * ContentBlockHeader/Payload bit layouts with `sub_3F2C340 / sub_3F2DA40` refs.
  * Actor-root `ReceiveProperties_r` command tree `sub_44E55B0`.
  * Post-V3 LEGACY `ReadPropertyChangeHeader sub_3F2DC60`.
  * SIP encodings: byte-granular V3 vs bit-packed post-V3, continuation-bit-first definition.
* Machine-readable grammar tables for parser generation.

**Phase B – Schema extraction**
* Automate extraction from `Z_Construct_UClass_AoCPlayerController`, `Z_Construct_UClass_APlayerPawn_C`, `Z_Construct_UClass_AoCPlayerState` → `PropPointers` order → handle maps.
* Generate `aoc_pc_properties.json`, `aoc_pawn_properties.json`, `aoc_ps_properties.json` and C# schemas. Validate against IDA `FRepLayout`.

**Phase C – IDA ground truth for post-V3 transition**
* Trace client `ObjectReplicator::ReceivedBunch` → `ReadContentBlockHeader` loop → `ApplyContentBlock` → transition to `ReceiveProperties_r`.
* Map exact bit offset where V3 parsing stops and root property substream starts for PC, Pawn, PlayerState.
* Document `SpawnTailResidualBits` derivation from `sub_4285F10`, `sub_1D30010`, slot 69, SMALL/MAIN gates.

**Phase D – Bit-level differential framework**
* Tool that ingests capture `.bin` and emitted `.bin`, parses with schema-agnostic readers, outputs per-bit diff with SIP decode, block boundaries, handle resolution.
* Use to prove emission can be generated without fixtures and parse identically to capture.

**Phase E – First-principles emission**
* Re-implement `PcV3BlockGenerator`, `PawnV3BlockGenerator`, `PlayerStateV3BlockGenerator` using schema-derived handles, IDA-grounded grammar, first-principles randomizer/location.
* For PC initial spawn emit only the 2-block V3 topology with actor-root payload derived from schema, and either empty post-V3 or schema-driven property stream. Remove explicit terminator and handle-based post-V3.

**Phase F – Possession/NameUpdate first-principles**
* Derive RPC handles from static `Z_Construct_UFunction_*` analysis.
* Verify bunch header flags, `SerializeInt(handle,MAX)+SIP(128)+GUID` encoding via IDA, confirm channel/sequence derivation without capture constants.

**Phase G – Validation**
* Schema-agnostic decode tests for PC/Pawn/PlayerState spawn asserting correct block count, payload sizes, post-V3 handle sequence without fixtures.
* Live M7 smoke test against real `AOCClient.exe` confirming no `ObjectReplicatorReceivedBunchFail`, no `Invalid replicated field 0`, connection stays open.

**Success criteria for 100%**
* Captured data can be read cleanly with schema-agnostic readers and no manual annotation.
* Emission replicates captured data without any captured payload bytes, GUIDs, CloseReason, or SpawnLocation constants.
* All handles, encodings, bit offsets derived from static analysis and IDA.
* Live client accepts spawn bunches for PC, Pawn, PlayerState, Possession, NameUpdate without desync.

This plan avoids another implementation cycle that leaves small parts unknown by first formalising the grammar, extracting schemas, and proving the V3 → post-V3 transition per actor type before changing emitters.

Comprehensive knowledge gap analysis and 100% grammar mastery plan – Player Spawn

**Where we are fundamentally**

The project has IDA-grounded V3 ContentBlock header grammar and a working schema-agnostic reader for V3 blocks and for the `ReceiveProperties_r` command tree. `WriteSerializeNewActor` export section + MAIN codec location + bunch framing is first-principles. NetGUID minting `ObjectId/ServerId/Randomizer = RndFor` is understood.

What is NOT first-principles and still fixture / manual driven:
* PC ActorOpen V3 topology is actually 2 blocks only – destroy sub-object + actor-root `SIP(88)` – then immediate post-block root property substream. No explicit `[isActor=1] && payload0` terminator exists in the real server capture. Our synthetic emitters emit 6 blocks + terminator + handle-based post-V3, which causes the desync and `Invalid replicated field 0`.
* The V3 → post-V3 boundary grammar is not formally specified. We know `ReadContentBlockPayload` reads `NumPayloadBits = ReadSip()` per block, and `ReceiveProperties_r` reads `SIP(cmd)` / `SIP(valueBits)` command tree. We do not have a proven rule for when the client stops parsing V3 blocks and starts parsing the root property substream. The authoritative decoder shows the client stops after the 2nd block at bit 4372 and treats the next bits as root property substream.
* Post-V3 property substream encoding is partially understood as schema-agnostic `ReceiveProperties_r` / `ReadPropertyChangeHeader`, but we lack the exact handle map for `AoCPlayerController`, `APlayerPawn_C`, `AoCPlayerState`. Handles are currently hard-coded / placeholder. We do not know the precise `MAX` for `SerializeIntFull`, nor the exact transition between byte-granular V3 SIP and bit-packed post-V3 SIP and any padding.
* SpawnTailResidualBits, CloseReason values, LocationMaxBits, Randomizer derivation semantics, and SpawnLocation constants are capture-derived. The 127-bit SNA tail is claimed stock UE5.6 but not fully verified per actor.
* NetGUIDAssign interaction with V3 blocks is heuristic: `ReadSubGuid` SIP-peek/rewind with `>65535` discriminator and `NetGuidExportTracker` index resolution is retained for oracle comparison, not proven canonical. The client reads full 128-bit GUID unconditionally for sub-object path per IDA, yet emitters mix SIP index forms.
* Possession/NameUpdate field encoding is capture-derived: RPC handles 45/142/13, NameUpdate `cmd_index=0x6A`, channel/sequence constants `PcChannel=3`, `PcChSequence=954`, `ServerId=60`, `ChNameENameIdx=102`. Bunch header flags are assumed correct.
* Pawn and PlayerState V3 content and post-V3 tails are unverified – only PC has verified two-block topology. Pawn/PlayerState emitters use placeholder GUIDs and synthetic payloads.
* SIP encoding differences: V3 block stream uses byte-granular SIP continuation-bit-first; post-V3 uses bit-packed SIP. Exact transition point and padding not formally proven.

Documentation coverage is strongest for V3 header grammar and IDA function mapping; weakest for post-V3 property substream grammar, handle maps, and first-principles derivation of spawn location/randomizer/CloseReason.

**What is missing to reach 100%**

1. Formal, IDA-grounded grammar specification for the entire SerializeNewActor → V3 blocks → root property substream pipeline, with unambiguous bit offsets.
2. Schema extraction from `Z_Construct_UClass_AoCPlayerController`, `Z_Construct_UClass_APlayerPawn_C`, `Z_Construct_UClass_AoCPlayerState` to generate handle maps and property types for `AoCPlayerControllerBP_C`, `PlayerPawn`, `AoCPlayerStateBP`. No hand-written handles.
3. Proven rule for V3 termination: implicit after actor-root block vs explicit terminator. Confirm for PC, Pawn, PlayerState separately.
4. Exact post-V3 root property substream grammar: which properties are sent on first spawn bunch, their handles, bit sizes, and whether the stream is empty for PC initial spawn.
5. First-principles derivation of SpawnTailResidualBits, CloseReason semantics, LocationMaxBits, randomizer seed, and SpawnLocation quantisation. No fixture literals.
6. NetGUID export wire format interaction with V3 blocks: when full 128-bit GUID is emitted vs SIP index, and how `NetGUIDAssign` ordering influences resolution.
7. Possession/NameUpdate first-principles: derive RPC handles from static analysis, verify bunch header framing, confirm `SerializeInt(handle,MAX)+SIP(128)+GUID` encoding without capture constants.
8. Bit-level differential framework that can compare any capture vs emission without manual annotation, with automatic SIP decode and offset mapping.

**Comprehensive plan to get to 100%**

Phase A – Formal grammar specification
* Build a single source of truth document `ReplicationGrammar.md` that defines:
  * SerializeNewActor export section bit layout, MAIN codec, SNA tail bits with IDA references.
  * ContentBlockHeader bits: `bHasRepLayout`, `bIsActor`, sub-object NetGUID read path, `bStablyNamed`, `bDeleted`, `CloseReason`, class GUID, `bOuterIsActor`, `NumPayloadBits = ReadSip()`.
  * ContentBlockPayload for actor-root: `SIP(cmd)`, `SIP(valueBits)`, value buffer, `SIP(elementCount)`.
  * V3 → post-V3 transition rule per actor type, with IDA function references `sub_3F2C340`, `sub_3F2DA40`, `sub_1444E55B0`, `sub_143F2DC60`.
  * SIP encodings: byte-granular for V3, bit-packed for post-V3, continuation-bit-first definition.
* Produce machine-readable grammar tables for parser generation.

Phase B – Schema extraction
* Automate extraction from `Z_Construct_UClass_*` to produce `aoc_pc_properties.json`, `aoc_pawn_properties.json`, `aoc_ps_properties.json` with `PropPointers` order → handle maps, property types, net flags.
* Validate handle maps against IDA `FRepLayout` for each class. No manual handles.

Phase C – IDA ground truth mapping for post-V3
* Trace client functions for PC ActorOpen first spawn bunch:
  * Locate `ObjectReplicator::ReceivedBunch` → `Invalid replicated field` log site.
  * Map `sub_3F2A2A0` subobject loop exit condition and transition to `ReceiveProperties_r`.
  * Capture exact bit offset where V3 parsing stops and root property substream starts for PC, Pawn, PlayerState.
* Document `SpawnTailResidualBits` derivation from `sub_4285F10`, `sub_1D30010` MAIN codec, slot 69, SMALL/MAIN gates.

Phase D – Bit-level differential framework
* Build a tool that ingests a capture `.bin` and an emitted `.bin`, parses both with schema-agnostic readers, and produces a per-bit diff with SIP decode, block boundaries, and handle resolution.
* Use this to verify that emission can be generated without fixtures and still parse identically to capture.

Phase E – First-principles emission
* Re-implement `PcV3BlockGenerator`, `PawnV3BlockGenerator`, `PlayerStateV3BlockGenerator` using only schema-derived handles, IDA-grounded grammar, and first-principles randomizer/location. Remove all fixture literals for payload bytes, CloseReason, GUIDs.
* For PC initial spawn, emit only the 2-block V3 topology with actor-root payload derived from schema, and either empty post-V3 or schema-driven property stream. No explicit terminator.

Phase F – Possession/NameUpdate first-principles
* Derive RPC handles from static `Z_Construct_UFunction_*` analysis.
* Verify bunch header flags, `SerializeInt(handle,MAX)+SIP(128)+GUID` encoding via IDA, confirm channel/sequence derivation.

Phase G – Validation and regression
* Schema-agnostic decode tests for PC/Pawn/PlayerState spawn that assert correct block count, payload sizes, and post-V3 handle sequence without fixtures.
* Live M7 smoke test with real AOCClient.exe confirming no `ObjectReplicatorReceivedBunchFail`, no `Invalid replicated field`.

**Success criteria for 100%**
* Captured data can be read cleanly with schema-agnostic readers and no manual annotation.
* Emission can replicate captured data without using any captured payload bytes, GUIDs, CloseReason, or SpawnLocation constants.
* All handles, encodings, and bit offsets derived from static analysis and IDA, not fixtures.
* Live client accepts spawn bunches for PC, Pawn, PlayerState, Possession, NameUpdate without desync.

Risks: Pawn/PlayerState may have different V3 topologies than PC; NetGUIDAssign ordering may affect GUID resolution; post-V3 property stream may be empty for first spawn and populated later, requiring multi-bunch analysis.