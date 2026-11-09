# Plan: Generative Emission Conversion (the de-splice program)

> **Status:** ACTIVE (2026-11-08) · **Owner:** the captured-bytes → 100% generative conversion program
> **Mandate:** the server emits ZERO captured payload bytes on the default live path.
> **Enforcement:** `ConversionLedger` + `ConversionLedgerTests` (the ratchet), `EmissionProvenance` v2 (per-region scoreboard).
> **Supersedes for execution purposes:** `docs/GRAMMAR_PARITY_PLAN.md` Phase E-C/E-D (same program, extended to the r53-r62 regions; the parity plan keeps the grammar facts and links here).

## Context

The live default path shipped ≈0.54 Mbit/session of captured fixture bytes (measured 2026-11-08:
**536,875 bits** pre-conversion), adapted in place via guid remaps, name rewrites and — at r62b —
a bit-exact truncation of the captured ch77 closer at bit 4805. The directive (standing since
2026-08, reaffirmed 2026-10-20 and 2026-10-21) is 100% generative emission. The drift mechanism was
structural, not accidental:

1. **The DoD oracle rewarded splicing.** BitDiff-vs-capture parity is fastest satisfied by embedding the capture.
2. **Gate polarity was inverted.** Splices shipped default-ON ("live-proven"); generative alternatives default-OFF ("experiment").
3. **The metric had holes.** `Ch77ReplyEmitter` and the login-response value constants shipped gate-ON without tagging; the single aggregate ratio line hid them (fixed by provenance v2 + the completeness scan).

**The r63 calibration run (2026-11-08) is the empirical proof the adaptation path is dead.** r62b's
4805 truncation framing WORKED (the ch77 window completed; `StatInt32InstRep [25/0]` 9 new +
`StatFloatArrayInstRep [3/0]` 1 new applied live — the spell-effect records landed), and the run
still FATAL'd: the closer's blocks reference the CAPTURED components 594/596/598 under their CAPTURED
checksums; the client recomputes checksums over its fresh `Default__PlayerPawn_C` components →
`GetObjectFromNetGUID: Network checksum mismatch ... InteractInfo, 3806965137, 3257521646` →
`NetChecksumMismatch` → connection close. Same numbers as the 2026-08-25 law — a captured checksum
hashes the capture's runtime object identity. Every adapted layer reveals the next unowned state:
archetype (r59) → class registration (r61) → map resize-gate (r62) → component checksums (r63).
`AOC_SEND_ABILITY_REPLY` default flipped **OFF** at r63; G2 replaces the replay.

## The grammar-vs-state boundary (what may stay a constant)

- **Grammar constants — allowed**, with a named constant + source citation: fixed wire encodings proven by
  IDA or by the capture's INVARIANT structure (the 113-bit SNA residual, the AoC sentinel bit, the 73-bit
  design-map type prefixes once proven type-invariant, RPC handles, enum ids).
- **Captured state — forbidden** on the default path: any per-session/per-character payload that encodes
  what the GENUINE server's world contained (component state blobs, storage contents, design maps' values,
  checksums of runtime objects).

## Governance (enforced, not aspirational)

- **The ratchet:** `ConversionLedger.BaselineDefaultPathDebtBits` may only shrink;
  `ConversionLedgerTests` fails the build on growth, on undeclared capture arrays in
  `Protocol/Emit/*.cs`, on stale ledger entries, and on probe-copying files that don't tag
  `EmissionProvenance`. A new splice can therefore only land as a declared swap.
- **Flip policy:** a generative replacement ships gate-OFF → live-verified → default-ON → the probe,
  the replay path, the remap layer and the ledger entry are deleted IN THE SAME commit.
- **Conversion oracle (replaces BitDiff-vs-capture for state-carrying emission):**
  1. the emitted stream walks CLEAN through our own readers with EXACT consumption (template:
     `ChainWindowWalkTests`), reproducing the genuine block/entry topology;
  2. a no-captured-guid scan: zero 128-bit patterns from the fixture survive in the output;
  3. live parity per `docs/RUNBOOK-live-client.md` (no `ReceivedBunch`/`ObjectReplicatorReceivedBunchFail`;
     the region's observable behavior matches the splice's);
  4. `BitDiff` vs capture remains valid ONLY for framing/codec self-consistency (same input state → parity).
- **Capture stays legal as:** the reader-side test oracle (walk-the-capture → re-emit-with-our-writers is
  the canonical conversion pattern), the `SPAWN_REPLAY` diagnostic mode (quarantined), and the fixture-replay
  localization run (the r22 method).

## The debt ledger (measured 2026-11-08; the code-mirror is `src/Aoc.GameServer/Protocol/Emit/ConversionLedger.cs`)

| Region | Bits | Source | Phase | State |
|---|---:|---|---|---|
| ch6-gamestate | 127,314 | GameStateChainRegionProbe | G4 | Splicing |
| ch3-postinit | 168,668 | PcPostInitWindowProbe | G4 | Splicing |
| ch3-config | 50,113 | PlayerConfigWindowProbe | G4 | Splicing |
| ch19-appearance-region | 29,350 | AppearanceChainRegionProbe | G3 | Splicing |
| ch19-appearance-tail | 151,108 | AppearanceChainTailProbe | G3 | Splicing |
| ch19-pawn-delta | 6,725 | PawnPostInitDeltaProbe | **G4 (re-timed r63)** | Splicing |
| ch3-login-constants | 3,467 | PcPostOpenPropertyEmitter (h69 3,449 + camera 18) | G1b/G4 | Splicing |
| ch77-ability-reply | 7,598/press | Ch77ReplyProbe | G2 | **DEAD** (default OFF at r63) |
| pawn-template-doc-blobs | 2,546 | PawnSpawnTemplate | G1a | DeadPendingDeletion (test-only) |
| **Default-path total** | **536,745** | baseline constant | | −130 at r63 (SetTime) |

**Deleted at r63 G1a:** StatArrayWriteEmitter+Probe (1,298, gate-off since r36b; stats land via ch77),
AppearanceGenuinePayloadProbe (7,442, v31/v32 trace route), NameUpdateBunch V1+KPrefix (128, the r50-law
fatal form), enum entries `AOC_SEND_STAT_ARRAY`/`AOC_STAT_HANDLE`/`AOC_SEND_APPEARANCE_GENUINE`.

**G1c re-timed at r63 (evidence-based):** the probe's own structure shows 985 (5,150b) = a
`ClientReceiveStoragePayload` RPC record (inventory) and 986 (1,508b) = a not-yet-decoded record set;
only 984 (67b, NetDormancy movement) is trivially generative. Converting 985/986 requires the same
storage/item-value model as the G4 windows → moved to G4. No half-decoded "conversion" was shipped.

## Phases

### G2 — generative ch77 (the active frontier; next session)

Replace the dead replay. The calibration left a gift: it PROVED our ch77 headers/SNA/registration path
work end-to-end on the real client (window completed at 4805, exports registered, the stat FastArrays
PARSED + APPLIED). G2 reuses that machinery and swaps the content:

1. **New shared primitive — the design-map entry writer** `[guid64][73-bit group type-prefix][0/16/32-bit value]`
   (r53 decode; the two group prefixes = grammar constants extracted from the ch3-996 decode — reuse
   verbatim; `walk_996_records.py` + `Debugging/output/ch3window_996.bin` are the inputs). Values come from
   per-archetype tables (see G4 skill-id extraction), NOT from the capture.
   **DONE (2026-11-08, G2.1; geometry refined G4 the same day):** `src/Aoc.GameServer/Protocol/Emit/MapEntryWriter.cs`
   (+ `MapEntryWriterTests` — the reader-direction oracle: walk the fixture, rebuild the region with our
   writer, bit-exact over all 2,448 chain bits; `Debugging/extract_map_prefixes_g2.py` re-derived the r53-C
   chain and the extraction is now PINNED). The full 73-bit constants: group A (16-bit-rank entries, width
   153) low64 = `0x04224F3ACCDD26A6`, group B (key-only/32-bit, widths 137/169) low64 = `0x434767EE0D8559EC`;
   the top 9 bits are `0x001` in BOTH groups (form = `[TypeId low64][1-bit flag=1][8 zero bits]`), zero
   variance 16/16. Geometry (G4 walk, corrected): in the canonical BIT-CONTIGUOUS window the chain rides bits
   **8751-11199** — FLUSH with the host block's payload end (r53's 8758/11238 were byte-boundary artifacts —
   the 1,449-bit 993 pInit pads 7 bits; the earlier 11231 end was the pre-region-law read swallowing the next
   block's header — see the boundary fix below).
   Bard table pinned in the test (entry 0 = Quick Wit `0x5429E4BFDB512A84` rank 1; five B32 values 2/3/4/5/6
   ride the gathering SurveyPylon rows = purchased-rank counts). Head/count framing + the map-node ordinal
   remain the live-probe blockers (item 4).
   **BOUNDARY FIX (G4, 2026-11-08):** the earlier read reported entry 16 (`Destiny_Novice_Gathering_01`) as
   a 32-bit B value `41366136` — that was the `ReadChain` region-end bug: with no region bound the width
   disambiguator read 169 bits at the payload edge, and the 32 "value" bits `41366136 = 10341534 << 2` are
   literally the NEXT block's header (the QuestConsumerComponent DynamicSubObject: its 2 type bits + sub-guid
   low30). Entry 16 is KEY-ONLY; the true chain is 6 A + 5 B32 + 5 key-only = 2,448 bits ending flush at
   11199. `MapEntryWriter.ReadChain` now takes the region end and applies the REGION-END LAW (a trailing
   key-only entry is not swallowed); `PlayerConfigWindowWalkTests` + `TmpWindowBGeometry` pin it.
   **DONE (2026-11-08, G2.2 — semantics cracked):** the 73-bit prefix low64 IS the design-data TABLE type id,
   CONFIRMED from the CacheDB inline reference form `$#<typeId>:<objectId>$` — `297887639323616934` =
   `0x04224F3ACCDD26A6` = the **Skill** table, `4847957796014348780` = `0x434767EE0D8559EC` = the **SkillRank**
   table (seen verbatim in every `GetSkillPurchased` guard expression). An entry =
   `FDesignDataObjectId{ObjectId, TypeId}` + the map value; the `[1][8 zero bits]` = the FName tail (name =
   none on the wire — the client resolves by id). Group A = `SkillPointFastMap` (skill id → points invested),
   group B = `SkillTreePurchasesFastMap` (tree-node id → per-node value; key-only = the purchased flag).
   ALL 16 bard rows named from the design-data cache (`src/Aoc.GameServer/World/LevelingDesignMaps.cs` +
   `LevelingDesignMapsTests`
   3/3, model→wire bit-exact): A = Quick Wit 1, Mining 1, Herbalism 1, Lumberjacking 1, Hunting 3, Fishing 3;
   B = Mining_SurveyPylon 3, Herbalism_SurveyPylon 4, Lumberjacking_SurveyPylon 5, Hunting/Fishing_SurveyPylon
   key-only, Destiny_Novice_Gathering_01 41366136, + 4 unnamed Weapon-tree binary nodes (no name record
   exists in the cache; values preserved opaquely). The B32-value meaning stays OPEN (server state carries it
   verbatim). NOTE the fixture rows mix archetype grant (Quick Wit) with character progression (the gathering
   ranks) — our server store owns what to seed; the G2 live run reproduces the fixture set for behavior parity.
> **TOPOLOGY DECODED (2026-11-08, G2.3 — `Debugging/g23_ch77_topology.py` + `TmpCh77CloserDecode`):** the
> genuine ch77 window (Initial 2793 || Final 6905 = 9698 bits, ONE content-block stream the client walks
> across the fragment cut) is a **design-actor channel**: owner actor **586** + a **component set** —
> creations **594, 596, 598, 600, 602** (each header references outer 586) then the terminal **958
> `ULevelingComponent`** (class guid `0x4487050C8BBC876F`, outer bit=1=the channel actor, payload SIP=1823
> ending EXACTLY at 9698 = EOF, independently bit-verified) + a **DELETE-958** marker mid-window. All ids are
> `ServerId 60 / Randomizer 0x6EE87EE4` (the genuine session → OUR mints in the generative path). The **602
> stat-component** delta (payload SIP=1563, `6035..7598`) is the block whose FastArrays applied live at r62b
> (StatInt32 InstRep NumChanged 9). **Two decisive facts for the re-split:** (1) a bit-scan of the WHOLE window
> finds **ZERO** `[designId][A/B prefix]` MapEntryWriter-form entries — the ch77 LevelingComponent map is a
> DIFFERENT representation from the window-B root-blob maps, so `MapEntryWriter` serves **G4** (window B), not
> G2. (2) The component **class guids ride as SIP INDICES** into the export section (the client's
> `SerializeObject` known-object form), NOT 128-bit values — this is exactly why the `forceUnconditionalGuid`
> walk desyncs on the INITIAL creations (the fixed-128 skip misaligns); the two tail blocks re-align because
> their payload SIPs self-describe. **G2 therefore splits into:** **2b** the world-entry OPEN (SNA 586 + the
> component creations + initial state — the per-component payload interior = property changelist + FFMap
> sizing = the r62 `sub_1498120` resize-gate IDA dig, shared with G4's map-node ordinal blocker) and **2c** the
> per-press REPLY as a SEPARATE delta bunch on ch77 carrying the r53-F effect records
> `[pre32 consecutive index][stat design id 64][float 32]` (that record form is capture-decoded already; the
> open window's 602 carries only the baseline).
>
> **CORRECTION (G2.4, 2026-11-08): 2c is NOT self-contained — it was wrong to call it shippable-first.** A bit-scan
> of the window found only FIVE ±1.0f floats, four of them at a **stride of 128 bits** (6921/7049/7177/7305, the
> 5th at 7835) — i.e. the effect records are **FastArray delta ELEMENTS (128-bit `[u32 key][u64 obj][u32 val]`)
> inside component 602's property-group payload**, keyed by the consecutive index (element keys 22/23/24/25 =
> r53-F's "pre32 consecutive index"). Two consequences: (a) a per-press stat write is a DELTA ONTO 602, so it
> only resolves on an ALREADY-OPEN ch77 channel — 2c structurally **depends on 2b** (without the open the delta
> targets an unregistered object → the exact NOT_IN_CACHE/ContentBlockFail class that killed the replay); (b)
> 602's payload container itself starts with a `[0]` bit (NOT the r62 `[1]` property-group form) and my walk
> desynced on it — the SAME undecoded-container blocker as 2b. There is no clean offline 2c emitter; the
> property-group container (r62 `sub_44E6570`/`sub_44E4A40`/`sub_44E0900`) must be decoded first. Re-sequenced:
> **2b is the next unit** (its stat-only sub-piece — open + 602 + one stat-array write — then makes 2c a
> one-element delta), gated on that IDA/live-probe container decode, NOT a build-this-now task.

2. **Open the ch77 design channel at world entry** (not on press): generated actor via `NetGuidAllocator`,
   export section via `PackageMapExporter` (r56: FNAME-indexed paths — resolve via `FNameResolver`; the 18-entry
   list = OUR registration set), SNA via `ActorBuilder.WriteSerializeNewActor` (archetype =
   `SpawnEmitters.PawnArchetypeObj`, minted guids), then the `ULevelingComponent` **initial state** written
   in the form a FRESH component ingests — the 996-proven root-blob/FFMap initial-write form (NOT a delta:
   the r62 resize-gate law = deltas need pre-sized TArrays; an initial write doesn't). The node-chain form
   rides the `PcV3BlockGenerator.WriteV3Blocks` walk-chain grammar (prelude [magic=0][SIP ord]...[0]).
   Component set = only components WE registered (no 594/596/598 references = no checksum class of failure).
3. **Per-press reply** = a FastArray stat delta **onto component 602** (the stat component the 2b open registers)
   carrying the ±1.0f effect elements (128-bit `[u32 key][u64 obj][u32 val]`, key = the consecutive stat index).
   **Depends on 2b** (G2.4 correction above) — it is not a standalone bunch. Fire on the `ServerTriggerAbility`
   detector (existing wiring at `Net/GameServer.cs`; predicted-guid law kept). Build AFTER the 2b container decode.
4. Open blockers: **ANSWERED** the exact ch77 component registration set (G2.3: 586 owner + 594/596/598/600/602
   + terminal 958 `ULevelingComponent`, class `0x4487050C8BBC876F`). **THE single remaining blocker for BOTH 2b and
   2c** (G2.4): the per-component **property-group container** (602's payload starts with a `[0]`, not the r62
   `[1]` form; the walk desyncs) + the FFMap initial-write resize-gate form = the r62
   `sub_44E6570`/`sub_44E4A40`/`sub_44E0900` IDA path (live bytes). This is an IDA/live-probe task, not offline
   buildable. The map-node ordinal (~102-106, G4-shared) is a separate blocker for the MAP write only.
5. Exit: `AOC_CH77_GENERATIVE` default-ON after the live gate; `Ch77ReplyProbe`+`Ch77ReplyEmitter`+
   `LastBlockStartBit`+`AOC_CH77_FULL_CLOSER` deleted same commit; ledger entry removed.

### G3 — appearance: rung-3 + the ch19 wrapper

1. **G3a (one IDA/x64dbg job):** the `FCharacterCustomizationSaveData` ord-7 struct INTERIOR serializer
   (the 26,861b slice; entry point: the FStructProperty vtable serializer; use LIVE client bytes — the
   on-disk IDBs predate this build; validate against the three refuted framings' scratch walks
   `TmpNativeStructWalk`/`TmpStructChainWalk`/`TmpStructMaskWalk` — the correct framing must walk the slice
   to exactly its end).
2. **G3b:** wire the EXISTING per-member writers in `MorphBlockSynthesizer` (WriteDecals/WriteBlends/
   WriteFaceMorphs/WriteSections) from `AppearanceCustomization`; flip `AOC_SYNTH_MORPH` +
   `AOC_APPEARANCE_FROM_STORE` default-ON; DELETE `ExtractGenuineStructBits` (rung-2 is a splice wearing
   a synth label); resolve the mapper TODOs (helmet/cape bools; FName numbers; the per-race
   SharedAppearanceInfoGuid dig).
3. **G3c:** generative ch19 region + tail block-by-block (SNA/actor-root/BaseCharInfo/CombatInfo via the
   E-B walk chains; the 5 marker blocks trivial; the 972 component-state window; the 983 equip delta;
   the 985×4/986 re-push). The Ability 13,891b / Stats 57,551b flag-1 payloads = open decode (may stay
   ledger-listed with a named dig). Exit: `AppearanceChainRegionProbe`/`TailProbe`/`ApplyGuidRemaps` +
   `AppearanceMorphTable` (P2-v1 legacy, test-only since r63) deleted.

### G4 — the ch3 windows + ch6 gamestate (the big byte counts)

1. Add the missing window-walk tests (template: `ChainWindowWalkTests`) for ch3 config + post-init + ch6.
   **DONE for ch3 config windows A+B (2026-11-08, G4):** `PlayerConfigWindowWalkTests` — both windows
   reassembled bit-contiguous, the pInit inline export section parsed (ANSI paths), the content-block stream
   walked EXACTLY to the last bit with `ContentBlockReader` (window A = 3 blocks/26,842b; window B = 3
   blocks/23,271b). Post-init + ch6 window-walk tests remain.
2. Storage (ch3-postinit + ch19 tail pushes + the ch19-pawn-delta RPCs): `FItemStorageNode` element sweep
   (head + per-container MaximumItems 140/166/200/48 already pinned) + a minimal server-side inventory
   model (kickoff decision; recommended default: semantically-decoded bard gear as a C# table + generative
   empty containers until an item DB lands).
3. Config window A: the trace-verified FastArray grammar (NarrativeQuestInstance + 32-entry ObjectiveMarkerItem).
   **TOPOLOGY DECODED (2026-11-08, G4, `TmpWindowAGeometry` + `PlayerConfigWindowWalkTests`):** a 3-block stream
   on the PC channel — `[pInit exports 0..1009 (2 entries)][ActorRootRepLayout PC root 1009..1850 (head
   [0][SIP(ord=51)])][DynamicSubObject QuestConsumerComponent=10341534 1850..26366 (payload 24,361b = the
   objective array, head [0][SIP(ord=12380)])][StablyNamedSubObject sub=10341536 26366..26842]`. The
   QuestConsumer is the SAME object window B registers (windows A+B are two pushes of overlapping
   component state). **UNIFIED BLOCKER:** window A's objective array AND window B's skill-map chain are BOTH
   walk-chain `[0][SIP(ord)]…` payloads whose array/map value widths need the FFMap/`SerializeItem` framing —
   the SAME r47 Phase-A walker head decode (`sub_44E6570`/`sub_44E4A40`/`sub_44E6B90` + the FFMap
   initial-write) that gates G2-2b. So G4 window A + window B + G2 ch77-2b are ONE IDA task, not three.
   (An empty-quest window A would be the fresh-character generative form — once the head framing is known.)
   **IDA HEAD DIG (2026-11-08, `AOCClient…exe.i64`, hexrays; addresses INTACT = the IDB matches this build):**
   the "ONE generic container to crack" hypothesis is FALSE, and this RE-DIRECTS (cheaper) the work. Findings:
   (1) `sub_44E6B90` (size 0xe74) + `sub_44E0900` are the RepLayout **apply/mirror** path — `memcpy`/virtual
   `CopyValueComplete` (vtable+240) + a **dirty-mark** `sub_1498120`; NOT bitstream readers. (2) The wire value
   width is a **virtual `FProperty::SerializeItem` = vtable+200** (each FProperty class supplies its own), so
   there is NO single dispatch table of widths to lift. (3) `sub_1498120` = a `Set::AddUnique` (find-or-append
   `*a2`, grow via `sub_131EC90`) — the server-side dirty/notify list; it is **not** the FFMap wire terminator
   (corrects the r61 "resize-gate" attribution). (4) `sub_44E6B90`'s type-byte switch enumerates the DELTA
   compare widths: 6/0x15=byte, 4=float, 5/9=int32, 7/0x14=int64, 8/0x19=object-ref (`GetObject` vtable+512),
   0xA/B/D/10/11/12=FVector (3 doubles), 0xC/0xE/0xF/0x13=custom (FName/FGuid/FStr/TWeak), 2/3/0x16/0x18=
   struct/array/map (`CompareValue` vtable+184). CONSEQUENCE: generative head emission is an **SDK-grounded
   authoring task**, not an opaque-container IDA task — per object, walk the Dumper-7 flattened property order
   (r53-D: the chain order = the ordinal source; SkillPoint/SkillTreePurchases ords ~102–106 in the [98..1025)
   gap) and emit each value with the serializer we ALREADY have (scalars, 128-bit objref, FVector, FastArray
   106/106, `MapEntryWriter`). Arbitrated OFFLINE by exact-consumption against our capture, then ONE live run
   to confirm the genuine visit set (which ordinals the real write includes). NOT a live-probe blocker for the
   encoding itself anymore — only for the exact per-instance visit list.
   Window B: the map ENTRY form + the bard semantic state are DONE (G2.1/G2.2 — `MapEntryWriter` +
   `src/Aoc.GameServer/World/LevelingDesignMaps.cs`); the window-level TOPOLOGY is now DECODED
   (**G4, 2026-11-08**, `TmpWindowBGeometry` + `PlayerConfigWindowWalkTests`): a 3-block stream on the PC
   channel — `[pInit exports 0..1449: CollisionCylinder(pawn)/XPTracker/QuestConsumerComponent][ActorRootRepLayout
   PC root 1449..3001][DynamicSubObject XPTracker=10341578 3001..11199 — the ULevelingComponent instance whose
   payload 3148..11199 ENDS with the design-map chain 8751..11199 flush][DynamicSubObject
   QuestConsumerComponent=10341534 11199..23271]`. The design maps ride the component's OWN object channel
   block (its instance name "XPTracker" is exported in the pInit), NOT a ch3 root-blob node — so this is the
   SAME delivery surface as the G2 ch77 closer, a cleaner initial-write (component creation + full FFMap state
   in one block) than the r53 "root blob" model assumed. The boundary fix (see G2.1 note) corrected the chain
   end to 11199. What remains for the window-B rebuild: the XPTracker walk-chain head (the
   `[0][SIP ord]...` prelude r47 pinned, ~5,603b before the map — the map-node visit ordinal + the FFMap
   initial-write framing = the shared G2 item-4 live-probe/IDA blocker), and the per-archetype progression
   rows for the other classes (the gathering-skill ids came from the `Metalworking` record's binary rows +
   `SkillRank_*` name records — the same extraction generalizes; the class-grant skills = the per-class
   `GetSkillPurchased` guards, corpus ready: `Debugging/output/dbc/records.tsv`, 93 expressions).
4. Ch6 gamestate: blocks = FastArray deltas over the changelist grammar (decode, don't ship the 127k blob).
5. Login leftovers: h69 = decode the `ClientUpdateMultipleLevelsStreamingStatusCompressed(const TArray<uint8>&)`
   codec (r63 signature pin; client handler = entry point) → emit from OUR ch14/ch114 streaming state, or
   retire behind an A/B live run. Camera FName 18b: decode the packed form (candidate index 1331 unresolved;
   compare the `sub_1637EE0` FName read).

### G5 — certification

Zero capture arrays in non-test sources (ratchet asserts the empty ledger), provenance summary reads
GENERATED 100%, no-captured-guid scan green on a live session, multi-character/multi-archetype live
smoke (the state model finally allows it — the splices could only ever serve the bard), docs closed.

## Verification

- Per conversion: the 4-step conversion oracle above; targeted tests; `dotnet test src/Aoc.DocTests`.
- Program scoreboard: `[Provenance]` per-region lines + `ConversionLedger.DefaultPathDebtBits()` — both
  must move down, every round.
- Live runs are expensive (user-driven): each run gets ONE discriminating question (r63 lesson: the
  calibration run paid for itself by killing the adaptation path with certainty).
