# Plan: Generative Emission Conversion (the de-splice program)

> **Status:** CLOSED (r106, 2026-11-21 - G5 shipped: production holds ZERO captured bytes, ratchet 0/0, rollback DELETED; `CaptureCertificationTests` is the permanent pin). Opened 2026-11-08; last refreshed 2026-11-15 at r97. · **Owner:** the captured-bytes → 100% generative conversion program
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

**Measured progression:** 536,745 (r63 baseline) → **528,547** (r70b, XPTracker generative) →
**~489,354** (r71 LIVE-PROVEN 2026-11-10: ch3-config 50,113 → kept 2,722 = the two PC-root walk-chains
2,393 + the FTUE payload 329). The table's State column reflects r63; per-round deltas live in the
phase narratives + `docs/STATUS.md`. Current region split: tail 151,108 + storage 168,668 + ch6
127,314 + ch19-region 29,350 + pawn-delta 6,725 + login 3,467 + config 2,722 = 489,354. ARC CONTINUES (r72b→r97): ~486,632 (r72b config region CLOSED) → ~483,183 (r74 P2 CLOSED) → ~419,660 (r77 P4a CLOSED) → ~350,996 (r85b P6-b CLOSED - the ch19 tail = the 972-983 component chunk ONLY) → ~293,290 (r90b Stats) → ~291,223 (r94b the increment-2 batch) → ~287,014 (r95b pInit head) → **~268,552** (r97b 2026-11-16: the r97 batch run PASSED - the last four window blocks flipped DEFAULT ON; THE ch19 COMPONENT WINDOW IS CLOSED, 0 captured bits) → **~141,238** (r99b 2026-11-17: the r99 batch run PASSED - the ch6 GameState window flipped DEFAULT ON on the engine-head walk chain, STATUS round 99b) → **~134,513** (r101b 2026-11-19: the r101 batch run PARTIAL - the pawn-deltas gate PASSED and flipped DEFAULT ON (6,725b off the default path); the registry gate HELD default-OFF - plain1's ClientReceiveActionbarSlotPayload (RPC 213) is load-bearing for the spell bar, r102 law-form owed, v81d instrument built) → **r102b 2026-11-19**: v81d run PASSED (framing CRACKED), generative law-form SHIPPED + live A/B PASSED (Quick Wit castable off the generative push) - registry gate FLIPPED DEFAULT ON, **ch3 registry track CLOSED**, debt **~29,368** = morph 29,350 + camera 18 → **~29,350 (r103 2026-11-19: the camera h50 LAW-FORM CONVERTED - v81d-narrated [has][17b compact-FName], BIT-IDENTICAL re-encode, no live run needed; THE MORPH REGION IS THE LAST LIVE-PATH CAPTURED REGION)** → **r104 2026-11-20: the morph ord-7 struct = M1 LAW DECODED + GENERATIVE WRITER SHIPPED (bit-exact vs the genuine payload offline, MorphStructLawTests); r104 FAILED (the fabricated helmet/cape present-form desynced the client reader - BunchIsError Cmd=8), r104c FIXED (helmet/cape never emitted + FName number mapping + presetGuid-0 skip), THE r104c RERUN LIVE PASSED 2026-11-20 (ch19 29,638b, zero errors) -> FLIPPED DEFAULT ON **r104d**: morph block 100% generated per character, emitted-captured ~29,350 -> ~2.3Kb = the ch19 region's structural wrapper ONLY (SNA + 8 small blocks, the G3c item). CONTENT CONVERSION CLOSED)** → **r105b 2026-11-21: THE G3c WRAPPER LIVE-PROVEN + FLIPPED DEFAULT ON - the default path now emits ZERO captured content bits; the probe bytes remain only as the gate-0 rollback replay + the oracles until the G5 deletions**. These are EMITTED-captured figures; the ratchet constant (536,745 → 536,727 at r103 - the SetCameraModeHex field deletion) measures PROBE bytes and only moves when probes/fields are deleted (G5). **r106 2026-11-21: G5 CLOSED - the rollback machinery DELETED (probes -> same-FQN reader-side oracles in src/Aoc.GameServer.Tests/Oracle/; 25 conversion gates removed; the h69 blob gone; ConversionLedger empty + ratchet 0/0; CaptureCertificationTests = the permanent closed-set pin). THE ARC IS DONE: the production assembly holds ZERO captured bytes.**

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
   **STATUS r97:** the 972-983 component window CLOSED offline - ALL ELEVEN regions (pInit head + root + eight blocks) have ZERO-bit-DIFF generative writers; 7 gates DEFAULT ON (Stats r90b; Combat/Resource/Root/Alignment r94b; pInit r95b), the last four (Owner/Appearance/Ability/BaseChar, 18,462b) FLIPPED DEFAULT ON at r97b (batch run PASSED 2026-11-16). The §G3 line "Ability 13,891b / Stats 57,551b = open decode" is WITHDRAWN (both decoded: Stats r90 on the true fast-array grammar; Ability r97 on the counted-walk ANCHOR METHOD). STILL OPEN on G3: the 29,350b region + G3a (ord-7 morph-interior IDA job) + G3b wiring; the probe deletions wait for G5.
   **G3 KICKOFF INVENTORY (2026-11-18, offline survey, pre-flip):** geometry `Debugging/output/p2_appearance_morphs.txt` + the v80 bracket: region = ch19 chSeq **955..958** (7616+7616+7616+6502, exact end 29,350), wire `tot=29,603` incl. headers - client-side geometry CONFIRMED, interiors never walked. Blocks: SNA 487b (actor 0x9DCCA2) + actor 332b + RandomChar 337b (0x9DCCA4) + 90b (0x9DCCA6) + 5 marker sub-objects (0x9DCCA8..B0, ~229b each) + **morph 0x9DCCB2 = 26,950b** (interior slice [81..26,942) = 26,861b; entry grammar PINNED `[u32 len][name+NUL][f32 0][f32 w2][1b]`, 84 entries; head `BA 16...`). **G3 KICKOFF RESULT (2026-11-19, `Debugging/g3_morph_tiler.py` on `Debugging/output/morph_fixture_payload.bin`): THE ENTRY ARRAY IS FULLY DECODED** - frame = `[u32 L (INCLUDES the NUL)][L bytes chars+NUL][i32 number][f32 weight][1b flag]` = 97+8L bits; 83 entries tile from bit 8204 with a CONSTANT 65-bit inter-entry gap; block = header 0..8204 + entries + 9-bit trailer (reads 0); weights are clean floats (-0.7/+0.74/+1.0/...); count anchor [i32 83] @bit 8171 (NOT byte-aligned). **V81C RETROSPECT: the WALK/CNTB pins DID narrate this block** (grep `tot=26950`): [0..9) 0x10-head+1b, [9..81) SharedAppearanceInfoId = RAW guid 0x5429E4D51CE60000 @bit9 (no tag), [81..26950) CharacterCustomization STRUCT-BULK (zero property tags/ASCII inside), terminator @26950 = v46 full-consumption CONFIRMED for ch19 too; decal[0] @1091 matches the E-B round-9 424b form VERBATIM (guid 0x5429E5CF58CC0008 - the predicted anchor; second plausible decal window @1516 = 1-bit off). OPEN SCOPE NARROWED: the scalar segments [81..1059)+[1515..8171) (bit-packed, mostly-default, NO raw 0x5429 ids, FF-mask-ish bytes ~8076, flag bits @1059/@1090), the 7-bit tail (SectionsValues-empty?/ForceHide?), the count-alignment quirk; store-witness diff FAILED (myhero/boonthug/nerdkiller are NOT the fixture character - id low-words ...0000-0002 vs the wire ...0008/00AD/000C). NEXT in cost order: second-capture diff > IDA `UScriptStruct::SerializeItem` for FCharacterCustomizationSaveData > v81e struct-member-cursor pin. Five interior framings REFUTED (flat native order / changelist / property-loop / wide-mask / 16-bit-mask; scratch `TmpNativeStructWalk`/`TmpStructChainWalk`/`TmpStructMaskWalk`) - the correct read is the struct's OWN SerializeItem via the FStructProperty vtable. The v81c set narrates this block at RECORD level only (no struct-INTERIOR pin): **v81d = v81c + FStructProperty-serializer pins** (locate the target from the vtable in IDA first; the region still rides captured in the r100/r101 batch run, so the pins can ride THAT session at zero extra cost). Already built for G3b: the four member writers (`MorphBlockSynthesizer`) + `AppearanceStoreMapper` (rung-3 source from CustomizationJson) behind `AOC_SYNTH_MORPH`/`AOC_APPEARANCE_FROM_STORE` (default OFF); open: helmet/cape bools, FName numbers, the per-race SharedAppearanceInfoGuid (ord-4, captured seed 0x5429E4D51CE60000).
   **G3a + G3b CLOSED OFFLINE (2026-11-20, round 104) - NO IDA JOB WAS NEEDED.** The second-capture search closed NEGATIVE (shift-aware whole-corpus scan, one FaceMorphWeight instance = the fixture's), and the decode landed on paper instead: fresh Dumper-7 member order + the v31 in-memory dump of the FIXTURE character = complete value oracle. THE M1 LAW: per scalar [1b presence][raw u64/f32/i32] (RandomSeed = 48 bits), presence = "OVERRIDES the client template default" (NOT non-zeroness - the fixture rides present-ZERO contrasts/lengths and skips default-valued hairs); arrays [1b][u32 count][per element [1b presence][native 424b/160b]] with the all-zero element skipped; helmet/cape pres bits @2135/2136; sections [pres][u32 30][30x([u8][3 f64])] ending @8170 exactly; morph map [pres][u32 83][83x([1b 0][u32 len][chars NUL][i32 number][f32 weight])] ending @26942 exactly; Gender/Race/Class = RepSkip (never on wire). Record `Debugging/output/G3-header-law-2026-11-19.txt`; solvers `Debugging/g3_header_walk.py`/`g3_header_dp.py`/`g3_header_tail.py`. SHIPPED: `MorphBlockSynthesizer.WriteStructValue`/`ReadStructValue` (the law's writer+reader, exact-consumption asserts; the REFUTED per-member ord scaffolding + draft writers DELETED), mapper maps racialHorns/racialHornsLength/bIsHelmetVisible/bIsCapeVisible and sets `GenerativeStruct`, provenance counts the whole synth payload generated on the store path. `MorphStructLawTests` 4/4: fixture window re-encodes BIT-IDENTICAL; decode = memory-dump oracle value-for-value; generative Build = the genuine 26,950b payload BIT-EXACT; sparse store shape walks. `ExtractGenuineStructBits` STAYS as the rung-2 fallback + test oracle (the G3b item's DELETE lands at G5 with the probes). THE PROGRAM'S LAST GATE WAS LIVE: r104 FAILED at the struct (the fabricated helmet/cape present-form desynced the client reader - BunchIsError Cmd=8; LAW: the genuine server writes a DIFF vs the client template, forms the fixture never showed must not be ridden); r104c fixed (helmet/cape never emitted + the FName `_N`->number N+1 capitalized mapping - fixture pairing 78/79 exact - + presetGuid-0 skip); THE r104c RERUN LIVE PASSED 2026-11-20 (ch19 29,638b completed, zero errors) -> FLIPPED DEFAULT ON **r104d**: the morph block's emitted struct value = 100% generated per character. The ch19 region's remaining default-path replay = its ~2.3Kb STRUCTURAL WRAPPER (SNA + the 8 small blocks - the G3c item); emitted-captured arc ~536,875 -> ... -> 29,350 (r103) -> ~2.3Kb. CONTENT CONVERSION CLOSED; G3c wrapper + G5 (probe deletions + certification) are the named remainders.

### G4 — the ch3 windows + ch6 gamestate (the big byte counts)

1. Add the missing window-walk tests (template: `ChainWindowWalkTests`) for ch3 config + post-init + ch6.
   **DONE for ch3 config windows A+B (2026-11-08, G4):** `PlayerConfigWindowWalkTests` — both windows
   reassembled bit-contiguous, the pInit inline export section parsed (ANSI paths), the content-block stream
   walked EXACTLY to the last bit with `ContentBlockReader` (window A = 3 blocks/26,842b; window B = 3
   blocks/23,271b). **ch6 CLOSED at r99b:** `GameStateCh6GenerativeTests` walks the generative window
   to the exact end + decodes the CAPTURE head through the documented wire map (anchor oracle). Post-init
   window-walk test remains.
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
   **HEAD-AUTHORING PROBE (2026-11-08, `TmpLevelingMapsScan`) — corrects the "reproduce the head" target:**
   a scan of the WHOLE XPTracker payload finds exactly 16 design-id-family keys, ALL in the 8751..11199
   Skill/SkillRank chain — **ZERO design-id keys in the 5,603-bit head**. The head (leading ordinal-SIP,
   1931/5603 set-bit density, no design keys) is the GENUINE CHARACTER's own Experience/Debt/Certification
   FFMap state, NOT progression data we must clone. So bit-exact-vs-capture is the WRONG validator for a
   fresh server-owned bard: like r47's OUR CHAIN (which SKIPPED visits 1/24/52 and still worked live), the
   generative XPTracker write = `[0][SIP(map-node ordinal)]<our SkillPoint+SkillRank chain>[SIP(0)]` — a
   SPARSE chain touching only the map node, no XP/cert. That shrinks the remaining work to TWO facts, not a
   whole-container decode: (a) the map-node walk ORDINAL (r53-D ~102–106, offline-derivable from the
   Dumper-7 flattened ULevelingComponent order), and (b) the FFMap-node `SerializeItem` framing that wraps
   the entry chain (the count/terminator immediately before 8751 — a single focused IDA lookup of the map
   property's vtable+200). Validator = OUR reader walks OUR emitted window-B cleanly + ONE live run (the
   visit-set confirmation), not a head byte-match.
   **FFMap IDA FOLLOW-UP + CAPTURE PRE-FRAME (2026-11-08, `TmpLevelingHeadClusters`, IDB reopened):** the
   five maps are reflection-typed `FFMap<…>` = **`TFastMap<FDesignDataObjectId, V>`** (elements
   `FDesignDataObjectId<uint16|FPurchasedSkillRanks|int64>MapElement`, `OnRep_*FastMap` in GameSystemsPlugin);
   the wire element = `[objectId u64][tableTypeId u64][value]` — EXACTLY `MapEntryWriter` (independently
   bit-exact over 2,448b, so the format needs no further IDA). New capture facts: the head is dominated by a
   **233-bit-stride record ×22 @3454..~8580** (one constant recurring at every offset mod 233) = the genuine
   character's XP/ledger block; and **there is NO count-SIP immediately before the chain** (bits 8720..8750
   all zero) — the entries chain contiguously, terminated by the BLOCK-PAYLOAD SIP flush at 11199 (why the
   r61/r62 fresh-map write hit "Array Property Improperly Terminated"). VERDICT: the encoding is fully known;
   the ONE remaining unknown for a live-valid XPTracker emit is the **map-node walk ordinal**, which is
   runtime `FRepLayout` data (the flattened parent-node index), NOT statically present. Fastest pin = a live
   BP on the walker's MATCH path (`sub_44E65EC`, the "WALK-MATCH" set r34) logging the wire ordinal as it
   routes a FastMap value — a single read, then the sparse emit is fully determined. (No emitter shipped:
   guessing the ordinal would break the clean state we just reached.)
   **CAPTURE SET AUTHORED (2026-11-09):** `Debugging/x64_bp_setup_v55_leveling_ordinal.dd64` +
   `Debugging/README-v55-leveling-ordinal-capture.md`. Runtime location = the field-space builder
   `sub_1637460` property-insert @`0x1637813` (`[rbx+8]` = assigned handle) + the wire read `sub_3F2DC60`:
   handle @`0x3F2E0A6`, payload+FProperty @`0x3F2E2D4`. The read is NAME-FREE — the handle whose payload
   spans the known 2,448-bit chain IS the map-node ordinal (the on-disk fname dict is a sparse subset).
   RVAs/oldbytes from the round-45 proven field-space dump; NOT the r34 WALK-MATCH `sub_44E65EC` (never
   fired — the `sub_3F2DC60` property stream is the working path). One world-entry capture pins it → emitter unblocked.
   **V55 CAPTURE VERDICT (2026-11-09, round 69) — BOTH FACTS ANSWERED, emitter UNBLOCKED.** Capture complete
   (`ClientLogs/x64dbg_TraceExecLogger_v55_leveling_ordinal.txt`, all 4 BPs fired, zero oldbytes rejections).
   The builder node pointer EQUALS the wire `head=` pointer per component (node identity proven, not inferred):
   (1) **XPTracker = ULevelingComponent, five replicated handles 2..6 = exactly its five Net `*FastMap`
   members in SDK declaration order** — Experience=2, SkillPoint=3, ExperienceDebt=4, LevelingCertifications=5,
   **SkillTreePurchases=6 ← THE map-node ordinal** (its wire write `P=2609` spans the 2,448-bit chain flush at
   the payload end — the name-free read from the README). (2) The DynamicSubObject payload IS the
   `PostV3PropertyStream` grammar — `[SerializeInt(handle, bound∈{11..13})][SIP(payloadBits)][payload]` × n,
   **no terminator, ends flush**; every captured width reproduces at bound 13 (2→4b, 3→4b, 4→4b, 5→3b, 6→3b).
   The capture character's XPTracker stream = h2:129 + h5:5255 + h6:2609. (3) **FFMap delta header framing
   (fact (b)) = `[u32 AllocCount][u64 0][u32 NumChanged][1b][u32]`** before the elements: h6 = `25/0/12/0/1`
   landing the cursor EXACTLY on chain @8751; h2 = `3/0/0` + `1b=1` (cleared empty map); h5 = `89/0/44` + `0`
   + 22×233b records — **the 233-stride "XP ledger" is IDENTIFIED as LevelingCertifications (h5)**, and the
   r67 head-decode ("head = the character's other FFMap state, zero design keys") is CONFIRMED as
   h2+h5 writes. (4) QuestConsumer (builder node == wire head too): 7 replicated handles 2..8; window A
   payload = [h2:5643][h3:11905][4:6753], window B = [h3:11905] flush (h3 = the objective array; the class is
   ABSENT from the on-disk SDK dump — runtime counts are the source). Durable: two new walk Facts in
   `PlayerConfigWindowWalkTests` assert the ordinals + header + flush (suite 517/5/522). The generative
   XPTracker write is now fully determined: `[SerializeInt(6,13)][SIP(len)][25/0/12/0/1 header + our named
   LevelingDesignMaps chain]` — sparse (fresh bard skips h2/h5; whether the client tolerates the skip is the
   live-run confirmation, per r47 sparse-precedent it does).
   **EMITTER SHIPPED OFFLINE (2026-11-09, round 69):** `src/Aoc.GameServer/Protocol/Emit/LevelingComponentEmitter.cs`
   (+ `LevelingComponentEmitterTests`, 3 green): the complete XPTracker DynamicSubObject block generator
   (`WriteXpTrackerBlock` — [0][0][raw-128][stably=1][SIP] header + sparse ord-6 stream), the FFMap delta-header
   writer, and the named-grant constants (alloc 25 / changed 12 / tail 1). Arbitrated offline three ways: parses
   back through the production `ContentBlockReader` with EXACT consumption (block = 147+2,628b; the h6 entry's
   2,628 == the capture's 3+16+2,609), the stream walks as one flush entry carrying ordinal 6, and for
   `BardFixtureState` the rendered map payload is **bit-exact vs the capture bits 8590..11199** (reader-side
   oracle = the canonical conversion pattern).
   **INTEGRATED GATE-OFF (2026-11-09, round 70):** `PlayerConfigEmitter.ReplaceWindowBWithGenerativeBlock`
   (gate `AOC_WINDOW_B_GENERATIVE`, default OFF = byte-identical replay) splices the generative block for the
   captured 8,198b at merged 3001..11199 and re-fragments window B to [1449 pInit+exports][7616][7616][1167
   final] (captured 993/994/996 flags per role, 7,616b cap; remap loop no-ops inside the generative region;
   provenance split 15,073 captured + 2,775 generative). The block references (10341578, srv60, rnd 0x6EE87EE4)
   = the id the window's OWN pInit export section registers (never remapped — reference the registration,
   do not re-derive). Integration arbitration offline (gate-path test): the swapped stream walks through the
   PRODUCTION readers exact to the last bit (17,848b: exports@1449 + PC root + [Dynamic 10341578 stably
   payload 2628] + QuestConsumer 11925), middle block re-reads as ONE flush entry at ordinal 6 + delta header
   + 16-row chain flush; head+tail bit-exact vs the capture. Suite 521/526, stamp r70.
   **LIVE-PROVEN + FLIPPED DEFAULT-ON (2026-11-09, r70b):** the user's run (ClientLogs/AOC.log 04:52–04:54)
   is a CLEAN PASS — the client registered the XPTracker path guid ("XPTracker has network checksum 58091985"),
   loaded the LevelingComponent under our PC, created its replicator, and **`FastArrayDeltaSerialize for
   FDesignDataObjectIdFPurchasedSkillRanksMapElement` consumed our sparse 25/0/12/0/1 + 16-entry chain** (the
   element-type name independently confirms the FFMap delta = FastArray-delta grammar). No termination/checksum
   errors; in-world stable; error profile identical to the pre-change baseline (the known BitsLeft=545 ch3
   residual unchanged). THE SPARSE SKIP (no Experience/Certification writes) is TOLERATED — the r47 precedent
   held. Flip executed (sequencer default true, stamp r70b); measured default-path captured debt
   536,745 → **528,547 (−8,198)** — the first reduction on the ch3-config region since the ratchet shipped.
   REMAINING for full G4 window-B closure: convert the still-spliced head (pInit exports + PC root 1,552b) and
   the QuestConsumer objective array (11,925b — ordinals 2/3/4 now known, h3 = the array; window A rides the
   same object), each further shrinking ledger entry G4.

   **FULL-WINDOW CONVERSION (2026-11-09, r71):** both remaining regions converted as far as the offline
   knowledge allows. (a) **QuestConsumer** — the client's own log names h3 ("FastArrayDeltaSerialize for
   ObjectiveMarkerItem"); fixture decode: `[u32 alloc=129][u32 num=64][u32 changed=64][1b=0][u32=1]` + 11,744b
   of VARIABLE-width elements (the captured character's 64 map markers; wA h2/h4 = quest-instance arrays,
   alloc 3/changed 2 and 7/2). A fresh character has zero quests → per the r47 sparse law, `QuestComponentEmitter`
   writes the registration block with an EMPTY payload (139b) in BOTH windows: the component instantiates
   (CreateReplicator) and keeps CDO-empty state. (b) **pInit exports** — decoded to the entry: `[guid][flags=7
   path+NoLoad+checksum][outer flags=6 no-path][ANSI path][class checksum]`; ALL FOUR checksums
   (CollisionCylinder 3094778671, XPTracker 58091985, QuestConsumer 11800912, FTUE 852285457) cross-verify against
   the client's own `has network checksum` log lines (build-pinned grammar constants; the r63 law makes a wrong
   one fatal); `PackageMapExporter.WriteExportSection` reproduces the captured table sizes bit-exact. Component
   ids now **minted** (`DeriveComponentObjId` salts 300–303 from the session pawn/PC; export entry == block
   header triple), so the captured ids 10341578/58/34/36 + randomizer 1860730596 are gone from the wire; the wB
   root's single CollisionCylinder reference @1651 is remapped in-swap. (c) **PC root** — proven NOT a
   length-framed stream (no bound 13..8192 tiles 1,534b; MAP-H never fires; the r47 walk-chain driver path),
   anchors `[flag0][SIP 9][pawn guid@1476]…[SIP 53][design-name FString@2873][SIP 0]` flush; the visit table is
   runtime-side → kept spliced (~2.4kb wA+wB) with the **v56 BP dig** set to close it
   (`Debugging/x64_bp_setup_v56_pcroot_chain.dd64` + README). Result: `ReplaceWindowsWithGenerativeBlock` —
   nine fragments become FOUR; wA 26,842b→2,465b, wB 23,271b→5,915b; ch3-config captured region
   50,113→2,722 (both root chains 2,393 + FTUE payload 329), measured debt ~528,547→~489,354; production-reader
   walks exact to the last bit both windows; BuildCh3-level test proves zero captured triples + the name
   rewrite on every bunch. Suite 527/5/532. NEW live obligations (same gate): minted-id path registration,
   empty-payload QC tolerance, FTUE header swap. LIVE-PROVEN 2026-11-10 (r71 run): minted ids registered with all four checksums matching, QC/FTUE loaded + bound, XPTracker chain applied, empty-payload QC tolerated, zero critical errors, in-world; BitsLeft residuals = the known unaligned pInit bunch pair (521/545).
4. Ch6 gamestate: blocks = FastArray deltas over the changelist grammar (decode, don't ship the 127k blob).
5. Login leftovers: h69 = decode the `ClientUpdateMultipleLevelsStreamingStatusCompressed(const TArray<uint8>&)`
   codec (r63 signature pin; client handler = entry point) → emit from OUR ch14/ch114 streaming state, or
   retire behind an A/B live run. Camera FName 18b: decode the packed form (candidate index 1331 unresolved;
   compare the `sub_1637EE0` FName read).

### G5 — certification **(CLOSED r106, 2026-11-21)**

Zero capture arrays in non-test sources (ratchet asserts the empty ledger), provenance summary reads
GENERATED 100%, no-captured-guid scan green on a live session, multi-character/multi-archetype live
smoke (the state model finally allows it — the splices could only ever serve the bard), docs closed.

**G5 DELETION PLAN (audited 2026-11-21, offline; the per-probe consumer classification):**

| Probe | Held content | Default-path reader after r105b | Disposition |
|---|---|---|---|
| `PcPostInitWindowProbe` | 168,668b (3 windows + plains + 2 wrapped) | NONE — windows generative r77, registry track r102b; the reads sit in the gate-OFF rollback branch | content → test-project oracle; splits stay as ledger constants |
| `GameStateChainRegionProbe` | 127,314b | NONE — ch6 CLOSED r99b (engine-head walk chain) | same |
| `PlayerConfigWindowProbe` | 50,113b fragments | NONE — config CLOSED r72b; production reads only `.Channel` (our own constant) | content → oracle; Channel → emitter constant |
| `AppearanceChainTailProbe` | 151,108b + the fragment FLAG table | flags: YES (the per-bunch reliable/partial/PI/final topology every generative window rides); content: NO (all tail windows generative r85b/r97b) | KEEP as a slim framing table (rename e.g. `Ch19TailTopology` — an adopted topology law, not captured content); content bytes → oracle |
| `PawnPostInitDeltaProbe` | 6,725b | NONE — 984/985/986 sparse-omit DEFAULT ON r101b | content → oracle; Bits stays with the gate-OFF/rollback branch until that branch deletes |
| `Ch77ReplyProbe` | 2 replies (7,598b/press) | NONE — `AOC_SEND_ABILITY_REPLY` default OFF, diagnostic-by-law ("MUST NOT become a default again") | whole replay (emitter + probe) out of the production assembly; arrays stay as the forensic oracle in tests |
| `AppearanceChainRegionProbe` | 29,350b | NONE post-r105b — the wrapper replaces the clone; the json-less RUNG-2 fallback RETIRES: `MorphStructLawTests` proves `MorphBlockSynthesizer.Build(DefaultCustomization)` is BIT-EXACT vs the genuine struct, so rung-2 ≡ the generative default (map json-less rows to `DefaultCustomization`, delete the fallback) | content → oracle (the W1 swap + law tests keep demanding bit-identity) |

Two further embedded sites the G5-i scan surfaced outside the probe classes: `PcPostOpenPropertyEmitter.StreamingStatusHex`
(3,449b, behind the retired-by-default `AOC_SEND_H69_STATUS` — G5 deletes blob + gate together per P2)
and `PlayerConfigEmitter.DesignDataNamePattern` (the r51 fixed-11 name-rewrite footprint — G5-iii
data-ifies it to the profile name's own length). `PawnSpawnTemplate` (11 hex tails, 2,546b) is ledger
`GateOffOrDead` — no live reader, deletes in the last batch.

Staging (rollback-obligation-gated): **G5-i (safe now)** — certification test in tests: source-scan
`src/Aoc.GameServer/**/*.cs` for `Convert.FromBase64String` + the probe classes, pin the inventory
(the probe classes / 536,727 probe bits) so NO new capture array can land; the ledger gains a
measured PROBE-bits view. **G5-ii (after the r105b live verdict + the user releasing the gate-OFF
rollback duty)** — batch-1 deletes: PcPostInit + GameState + PlayerConfig + PawnDelta content arrays
→ oracle, the dead gate-OFF replay branches go with them (the gates keep ON-only behavior; the
`AOC_SEND_*` kill switches stay). **G5-iii** — tail probe → framing table + the rung-2 retirement +
AppearanceChainRegionProbe delete. **G5-iv** — ch77 replay out of production. The ratchet 536,727 → 0
across the batches; final certification = the scan asserts the EMPTY capture set + provenance
GENERATED 100% + the no-captured-guid live-session scan + the multi-character/multi-archetype smoke.
Every moved array keeps its swap/regression tests in `Aoc.GameServer.Tests` (captures stay legal as
reader-side oracles).

**G5 EXECUTED + CLOSED (r106, 2026-11-21, after the user released the rollback obligation):** all four
batches shipped in one round. The probe content arrays moved to `src/Aoc.GameServer.Tests/Oracle/`
(same-FQN copies - production compiles with ZERO of them and the oracle/walk/swap tests compile
UNCHANGED); `Ch19TailTopology` adopted the tail FLAG table as OUR framing law (flags + sizes, no
bytes) with runtime asserts (storage spans + the 12/82,444 component-window geometry); the rung-2
genuine-struct fallback retired (`MorphStructLawTests` + the retargeted law-form tests cover the
reader/writer identity); the ch77 reply replay + probe left production (`GameServer.cs` logs + breaks
on the trigger); `PawnSpawnTemplate` moved to the oracle. The two outside-the-probe sites closed as
planned: `StreamingStatusHex`/`AOC_SEND_H69_STATUS` DELETED with the push (the voice pair remains) and
`DesignDataNamePattern` DELETED (the profile name rides the wrapper BCI FString + the wB root chain).
25 dead `CommandLineArgs` members removed; `ConversionLedger` lists EMPTY + baseline 0;
`CaptureCertificationTests` = the permanent empty-set pin (capture arrays, decoder blobs, ledger 0/0).
Suite GameServer.Tests 650/5/0 + DocTests 9/9; stamp r106. ONE default-path live confirming run is owed
(docs/RUNBOOK-batch-r106.md) - the emission logic is the flipped-on r105b path by construction.

## Remaining-program plan (2026-11-10, post-r71) — ordered path P1→P7

**The rule that organizes the remaining digs (r71, unifies every observation):** payload framing
follows the block header's `bHasRepLayout` — `[0][0]` Dynamic blocks carry LENGTH-FRAMED property
streams (`[SerializeInt(ord,bound)][SIP(bits)][payload]`, v55 MAP-H fires: XPTracker, QuestConsumer);
`bHasRepLayout=1` blocks (`[1][1]` actor roots AND `[1][0]` stably-named sub-objects) carry
WALK-CHAINS (`[flag0][SIP visit-ord][layout-sized value]…[SIP0]`, driver `sub_44E4A40`, MAP-H
silent: both PC roots AND the FTUE 329b payload — all three are MAP-H-silent in v55). One v56
capture therefore closes ALL config remainders, not just the roots.

- **P1 — v56 walk-chain capture → config 100% generative** (~2.7k bits; 1 capture + 1 code round).
  **CLOSED r72b (2026-11-10 — LIVE-PROVEN + FLIPPED DEFAULT-ON):** capture ran clean — the walker fires
  only at chain ENTRY (wB first Key = 9 ✓ fixture-confirmed), and the per-entry visit table proved
  UNOBTAINABLE offline (chain values are layout-sized `SerializeItem` outputs; the anchored size-DFS
  tiler proves no static model closes; WVAL/WNEXT never fire — r34 law). Shipped instead the
  MINIMAL-CHAIN strategy over the two FIXTURE-proven anchors (wB = `[flag0][SIP 9][session pawn][SIP 53]
  [FString name][SIP 0]`; wA + FTUE = 9b empty chains; r47 sparse precedent): gate
  `AOC_PC_ROOTS_GENERATIVE` shipped OFF, was LIVE-PROVEN the same day (the client completed wA/wB at
  exactly 1,315/4,638 all-generative bits and applied the XPTracker chain downstream in the same stream;
  zero errors; the two remaining 'Corrupt partial bunch' warnings belong to the storage windows' pInits
  — pre-existing, different region), FLIPPED DEFAULT-ON (r72b). **CONFIG REGION CLOSED: 50,113 → 0
  captured bits on the default path** — the first ledger region fully retired. Probe retained for the
  two gate-0 rollback paths + the walk-test oracle; entry+probe delete at G5.
  Run `Debugging/x64_bp_setup_v56_pcroot_chain.dd64` per its README against the r71 host. Deliverables:
  the PC-class visit table (ordinal → property + SerializeItem size — cross-name via the LogRep
  `AddPropertyCmd` build-order lines + SDK order + value shapes; anchors first-visit 9 = pawn ref,
  last 53 = design-name FString, wB 1,534b / wA 823b flush) and the FTUEComponent visit table.
  Emission: our own minimal chains (r47 sparse precedent) — wB root `[flag0][SIP 9][session pawn]
  [SIP cylVisit][minted cylinder]…[SIP 53][space-padded FString name][SIP 0]`, wA root = the needed
  subset, FTUE = sparse zero-write candidate (fresh character = CDO tutorial flags). `PlayerConfigWindowProbe`
  then drops off the default path entirely (rollback + test-oracle only). Optional SAME-round polish,
  own gate: byte-pad the pInit first fragments (1,009→1,016 / 1,449→1,456, content shifted across the
  split — the r39 law allows mid-block splits after the exports) to retire the BitsLeft=521/545
  warning pair; A/B it in its own run AFTER the visit tables are read (one variable per live cycle).
- **P2 — login leftovers — CLOSED (r74).** h69 3,449b streaming-status blob: r73 INSPECTION decoded its
  shape (shift-1-ASCII streaming-region path list of the captured world + state tables) — capture-session
  map state, not regenerable, codec decode not closed → RETIRE-GATE shipped (r73) then **LIVE-PROVEN +
  FLIPPED DEFAULT OFF (r74, A/B run 2026-11-10: config windows 306/3,189 identical, XPTracker map delta
  applied, storage windows + ch6 complete, environment activates WITHOUT the push, zero new error
  classes)** — login cluster captured 3,467 → **18**, debt ~483,183. The r41 'environment-activation
  candidate' label was correlation, not dependency. Camera h50 18b: packed FName, candidates 665/1331/2663
  all absent from the on-disk dictionary (sparse 851k) → stays declared debt pending the client FName
  unpacker (sub_1637EE0) — a named micro-dig, not a program step.
  **DIG STATE (2026-11-18, IDA session on the fresh .i64):** the r50 guesses are dead - `sub_1637EE0` is
  `FField::GetFName` (not a bunch reader) and the v81c RPCRET param read pins the APPLIED FName = **759
  "Default", number 0** vs the wire's 18 bits `67 0A 00` (0x0A67 = 2663). The r100-era decode shows it is
  NOT plain UE: the deserializer (`sub_44E4D20`) walks `FProperty::SerializeItem` (vtable+200) per param,
  and no standard split of the 18 bits (7b-SIP = 103/10, UE64-token = 679, fixed-32) yields 759 —
  IntrepidNet uses a custom compact FName codec. **CLOSED r103 (2026-11-19) at the law-form level:** v81d's SIMP
  line narrated the read (pos 1, tot 18 => value = [1b has][17b compact-FName field]); the captured 0x0A67
  decomposes exactly (has=1, field=1331) and ships as a decomposed BIT-IDENTICAL re-encode (mode constant
  Default = the v81c/v81d RPCRET p0=759 FName; SetCameraModeHex DELETED, ratchet -18, no live run for a
  zero-wire-diff conversion). BANKED sub-job, semantic-only: the 759 -> 1331 index composition via the
  FNameProperty::SerializeItem vtable finder in IDA - NOT a debt, the emitter no longer needs it.
- **P3 — pawn post-init deltas 984/985/986 (6,725b).** Gated on the P4 inventory model (985 = a
  `ClientReceiveStoragePayload` RPC record, 986 = the r39c record set with the UNPINNED 55-vs-57 handle
  base — the live-pin lever still applies). 984 (67b NetDormancy) is trivially generative whenever P3 lands.
- **P4 — ch3 post-init storage windows (168,668b; THE biggest single lever).** r75 RECON SWEEP
  (TmpStorageWindowSweep): window heads = packed-ref IDx2 form (2x10341546/48/50 + 2x0x6EE87EE4 rnd,
  the r54 bit-shift family); processed bodies: W1/W3 = EMPTY containers (huge zero bodies - sparse
  precedent applies), W2 = the dense equipped-gear records (action bar); the 17 PLAINS = a
  world/name-registry push (place names, ~200B records, FF-bitmask heads) NOT inventory - a
  separate decode track from the 3 windows; WRAP1/2 = dense records, no guids. Sweep: `FItemStorageNode`
  head + per-container MaximumItems (140/166/200/48 already pinned) + the item-value records. **r76: P4a SHIPPED** - the three windows generative behind AOC_STORAGE_GENERATIVE (default OFF, live A/B owed): envelope [0][1]+SIP+SerializeInt(237,1040)+SIP+[1][MINTED TargetStorage][grid f1@+64 / MaximumItems@+546 / zeros], minted block+20/22/24 + gate-aware registration + in-swap remaps of 10341546/48/50 through the ch19 bytes; fresh character = EMPTY containers (all-zero grid = the captured item-free shape). Remaining on this row: the 17 war/name-registry plains + 2 wrapped windows (105,145b - the registry track, separable). **r77: P4a CLOSED** - the r76c live run completed all three windows (13,341/29,906/18,697) on the generative bytes with the minted trio resolved and the spell bar back; AOC_STORAGE_GENERATIVE flipped DEFAULT ON (all three readers); r76b lesson banked (SeedReliableChSeq = LAST-USED semantics; one burned seq silently parks the channel - "Queuing bunch with unreceived dependency"). Debt ~483,183 -> ~419,660. Remaining on this row: the 17 war/name-registry plains + 2 wrapped windows (105,145b - the registry track, separable).
  **P4b KICKOFF (2026-11-18, user-chosen next milestone):** the Nov-15 v81b trace ALREADY brackets the whole track - `Debugging/v81b_parse_ch3.py` -> `Debugging/output/v81c_ch3_registry_tables.md` maps all 19 archives (17 plains + WRAP1 19013 + WRAP2 17597) + pawn deltas 67/5150/1508 in send order after the W3 law-completion anchor. Block grids recovered (plains = 1-5 RPC-call content blocks of ~1500b each = per-record pushes; wrapped = ONE dense block each; plain1 = 527+2537 with the ResourceStorage head block). NO walker lines inside (RPC params, not FRepLayout walks) - the client's AddPropertyCmd fallback events name the structs: WarDisplayData{WarRecordID i64, DeclaringOrgScore/TargetOrgScore u16}, SiegeParticipantDisplayData{CharacterCitizenNodeId i64}, SiegeParticipantJoinRequestCooldown, RelicRecordId/RelicInstance + NodeSummary families, ActionbarSlotUseData/ActionBarItemInfo = the war/siege/relic/actionbar DISPLAY registry. Decision = sparse-omit twin behind `AOC_CH3_REGISTRY_GENERATIVE` (r100). Instrument run `docs/RUNBOOK-trace-p4b.md` (v81c = v81b set + RPC/RPCRET BPs at 0x3F33EFE/0x3F34594, IDA-verified 2026-11-18) pins the per-arch function names + pawn-986 (55-vs-57) + the camera FName param.
- **P4b i1+i2 COMPLETE (v81c run PASSED 2026-11-18, all sanity gates + free r99b re-confirmation: `tot=774` read, `123841` zero):** every archive decoded BY NAME, exactly one RPC dispatch per content block — plain1 `ClientUpdateGroup` + `ClientReceiveActionbarSlotPayload`; plain2 `ClientReceiveStoragePayload`; plains 3-16 `ClientReceiveSiegeSummary` x38; plain16 tail block (28b) `RequestRegisterWithEACServer` (zero-param); plain17 `ClientReceiveNodeSummary` x3; WRAP1/WRAP2 `ClientReceiveNodeSummary` (ONE dense call each, ~2.3KB serialized); pd984 `ReliableClientMoveResponsePacked` (the NetDormancy guess OVERTURNED); pd985 `ClientReceiveStoragePayload`; pd986 `ClientReceiveRequestedActiveWars` + `ClientReceiveOrgWarStats` (the 55-vs-57 question resolved at the RPC level - the handle-base pin is moot for the omit decision). Classification: ALL 19 archives = per-session world-state display pushes (sieges/nodes/wars/group/actionbar/storage containers); ZERO engine-bootstrap content - sparse-omit confirmed as the i3 form. Pins: camera `ClientSetCameraMode` param FName = wire idx 759 = **Default** (the r50 0x0A67/665/1331/2663 guesses were wrong); login-cluster RPCs all named (`ClientRestart` x2, `ClientSetHUD`, `ClientEnableNetworkVoice`, `ClientVoiceHandshakeComplete`, `ClientSetTime`). Watch-item for the r100 A/B: omitting plain16 also drops the EAC registration nudge - if the client's EAC layer reacts, law-form it back standalone. Table regenerated with the function column: `Debugging/output/v81c_ch3_registry_tables.md`.
- **P4b i3+i4 + P3 SHIPPED (r100/r101, 2026-11-18, no run needed):** TWO sparse-omit gates, batched into ONE live A/B (`docs/RUNBOOK-batch-r100.md`). r100 = `AOC_CH3_REGISTRY_GENERATIVE` (Build(registryGenerative) skips the 17 plains + 2 wrapped; tests `PcPostInitRegistryTwinTests` x5: gate-OFF byte identity, gate-ON = the generative trio byte-for-byte, no registry fragment size on the wire, chSeq contiguity). r101 = `AOC_PAWN_DELTAS_GENERATIVE` - the pawn-delta fast-follow closed by a stronger finding: **985 is a BYTE-EXACT DUPLICATE of the ch19-tail 971 storage push** (zero byte diff vs `AppearanceChainTailProbe`, test-pinned; that content has been generative since r85 - the genuine simply pushed the same empty ResourceStorage payload twice), 984 = the move-response RPC (pre-r29 ran without), 986 = war display; so the Build(generative) twin ships ZERO delta bunches (tests x3). Suite 649 total 644+5/5 skipped/0 fail at r100, +3 at r101 (647 passed). PASS of the batch flips both defaults (r100b+r101b) and moves EMITTED-captured ~141,238 -> **~29,368**: only the morph region 29,350 + camera 18b remain, both with open decode tracks of their own.
  **KICKOFF DECISION (user):** server-side inventory model — RECOMMENDED DEFAULT: semantically-decoded
  bard gear as a C# table + generative EMPTY containers (no persistence pretence; the action bar
  consumes the Equipment payload — r24-29 live-critical, so the live obligations are heavy: bar
  populated + Quick Wit present + nothing dropped on the null-TargetStorage law). Unlocks P3 too.
- **P4b i5 + P3 batch LIVE VERDICT (run 2026-11-18, stamp r101) = PARTIAL.** Pawn deltas (`AOC_PAWN_DELTAS_GENERATIVE`):
  full PASS (world healthy, movement clean, no EAC reaction, error profile = baseline - the IsError/corrupted-seq pair
  proven genuine-session-side by the v81c trace) -> **FLIPPED DEFAULT ON at r101b**, debt ~141,238 -> **~134,513**.
  Registry (`AOC_CH3_REGISTRY_GENERATIVE`): ON killed the SPELL BAR - plain1's `ClientReceiveActionbarSlotPayload`
  (RPC handle 213) is LOAD-BEARING: the client's `ServerSetActionbarSlotUseData` uplinks wait for the server echo and
  the payload carries the authoritative 5-slot `TArray<FActionbarSlotRuntimeData>` (element 0 decoded offline:
  AbilityId `0x5429E58601CD0000` / SkillRankId `0x5429E58602DA0000` = Quick Wit). Elements 1-4 framing defeated every
  offline model -> **r102 LAW-FORM owed** (generative `WriteRpcBlock(213, ...)`), gate stays default OFF until then;
  the other 20 registry blocks stay sparse-omissible. The crack = the **v81d instrument** (four pins on the RPC param
  deserializer: ARRBEG/SIMP/ARRCNT/ELEM, `Debugging/x64_bp_setup_v81d_prop_narration.dd64`, runbook
  `docs/RUNBOOK-trace-v81d.md`) - one default-gate run gives per-field FProperty names + bit widths (and the camera
  FName width for free; the morph interior if it rides the same cache walk).
- **P4b r102/r102b — v81d RUN PASSED + THE ACTIONBAR LAW CRACKED + LAW-FORM SHIPPED + FLIPPED DEFAULT ON (2026-11-19, ch3 REGISTRY TRACK CLOSED).**
  The v81d narration run (stamp r101b, default gates) gave the widths FROM THE CLIENT'S OWN DESERIALIZER: value region =
  `[1b has][u16 Num=5][5 x 495-bit FActionbarSlotRuntimeData][1b ReturnValue]`; element fields FIXED-WIDTH (the presence-bit
  and terminator models are all refuted - the offline 480/512-bit guesses simply had the wrong element): Bank 32 | Slot 32 |
  Use 4 | Instigator 3 | AbilityId 64 | SkillRankId 64 | **PetCommandId 64 (wire-real, absent from the Dumper-7 dump)** |
  ItemRecordId 64 | FGuid 4x32 | Rarity 4 | Quality 32 | Combo 4 = 495. e0's rank id corrected to `0x5429E58602DA0005`
  (the `...0000` above was the mis-aligned read). ENVELOPE UNCHANGED: canonical `WriteRpcBlock` - the handle field is the
  fixed CeilLog2(1032)=11-bit `h<<1` carry (top bit 0); **v81c's 213 STANDS** (the "extra flag bit"/handle-725 detours were
  misreads; the 2+8+7+11+16+2493=2537 tiling against plain1's 3064 settled it). SHIPPED: `World/ActionbarSlotTable.cs`
  (the bard bar as design data, same standing as LevelingDesignMaps) + `Protocol/Emit/ActionbarRpcEmitter.cs` (delegates to
  the now-internal `WriteRpcBlock`) + the trailer bunch behind the SAME registry gate; `ActionbarLawFormTests` x3 pin the
  value region and the whole block BIT-EXACT vs the capture (replay-as-oracle). FREE: the camera `ClientSetCameraMode`
  valueBits pinned = 18 = `[has][17b FName]` (the h50 law-form is now a two-liner); the ELEM burst narrates ALL registry
  param paths (storage trio 13297/15611/18637 + wrapped 18953/17537 + sieges) for the future fidelity pass; NO ELEM on the
  ch19 walk-chain streams = **the morph G3 IDA job stands unchanged**. LIVE A/B 2026-11-19 (stamp r102,
  `docs/RUNBOOK-batch-r102.md`) = **PASS**: Quick Wit PRESENT + CASTABLE off the generative push, trio completions
  13341/15655/18697, zero framing errors, error profile = baseline, siege/node request loops (volume 100) = the
  expected benign omissions; the client's AddPropertyCmd fallback independently NAMES `ActionbarSlotUseData:PetCommandId`.
  **FLIPPED DEFAULT ON at r102b; P4b CLOSED** - debt ~134,513 → **~29,368** (morph 29,350 + camera 18).
- **P5 — ch6 GameState window (127,314b) — CLOSED r99b (2026-11-17).** The block model was re-corrected
  r98 (ONE ActorRootRepLayout walk chain, not the changelist tiling). r98's sparse twin LOST the live A/B
  (world entered broken = entry rides CONTENT); r99 added the ENGINE-STATE HEAD at the v81b-anchored wire
  ordinals 1..30 (AuthServerID/RemoteRole=1/Role=4/GameMode static ref/begunPlay=1/RWTSD = session clock/
  GameTimeScalar 6.0/night scalar 6.0; round-trip bit-exact through bit 360) and the live run PASSED
  (ch6 Completed 774 bits exact, world alive). FLIPPED DEFAULT ON at r99b; the registry/war/quest
  containers stay omitted (no-splice; CDO-default sparse precedent). The fidelity pass (seed OUR
  node/quest/war state — a gameplay milestone, would also clear the 3 NodeAudio + 1 PVP log deltas)
  is a SEPARATE kickoff, not a conversion one.
- **P6 TRIAGE DONE (r81):** tail 151,108b = STORAGE chunk 959-971 (68,664b = ~45%: PAWN Backpack/Equipment/QuestStorage ClientReceiveStoragePayload trio, targets 0x9DCCAA/AC/AE = 10341546/48/50, the SAME trio P4a generativized on ch3; + the 971 ResourceStorage/Reward push 5,150b) + COMPONENT chunk 972-983 (82,444b: Ability ~13.9k + Stats ~57.5k flag-1 deltas + 983 AppearanceIDs equip delta). The storage chunk is P4a-ADJACENT -> reuse StoragePayloadEmitter retargeted to the PAWN ch19 components (minted block+20/22/24 exist) = BEST first cut, LOW risk, NOT the morph IDA job. Region = SNA 487 + small blocks + the 26,950b morph block (AOC_SYNTH_MORPH partly owns it; ord-7 IDA job closes rung-3). NEXT = P6-a generative PAWN ch19 storage windows behind a gate.
- **P6-a SHIPPED GATE-OFF (r82):** the three ch19 storage windows (959/962/967 + conts/finals, 63,514 content bits = 13,851+30,424+19,239; the ch3 trio's total is 63,523, ch19 minus the 3-bit/window handle delta) GENERATIVE behind `AOC_STORAGE_CH19_GENERATIVE` (default OFF pending the live A/B): `StoragePayloadEmitter.Ch19Containers` (same trio + pins; ch19 splits) with pawn-space envelope `SerializeInt(108, 128)` — the interleaved read tiles 7 bits vs the PC h237's 10 (bound pinned [109,236] by the four pushes; the whole 3-bit/window delta), value grids bit-identical to ch3. `BuildChain(generativeCh19Storage)` swaps exactly the 12 window bunches (probe splits authoritative + asserted, probe flag pattern kept, heads zeroed + pme suppressed — registration rides `Ch19StorageExports`), chSeq allocation unchanged. 971 (the h108 push onto the r40 bind's 10341556 ResourceStorage — VERBATIM, load-bearing for Quick Wit's resource system, generativize/drop = follow-up) + the 972-983 chunk untouched. `Ch19StorageWindowsTests` x13 green (widths, grammar tiles-every-bit, ContentBlockReader to-exact-end, chain ON/OFF swap proof). **r83 LIVE A/B: W1/W3 parsed CLEAN (13,338/18,694, minted trio resolved) — machinery proven; W2 (Equipment) zero-fill -> `ReceivePropertiesForRPC Mismatch read` on BOTH channels (pawn new + PC pre-existing since r76b): the captured Equipment value region is CONTENT-shaped (1,563 nonzero runs of item records), so an empty grid under-consumes the declared valueBits -> Mismatch -> poisons the actor's ClientReceiveStoragePayload field cache (pawn's 971 push was skipped in the r82 run). INTERIM r83: gate swaps 959/967 only (33,090b), 962 verbatim. r84: gate FLIPPED DEFAULT-ON; r84b CONFIRMED LIVE no-flags (pawn 100% clean, completions 13,338/29,903/18,694 exact; PC shows only the known ch3-W2 footprint) - **P6-a interim CLOSED** (tail captured 151,108 -> 118,018, session debt ~386,570). P6-b (NEW, prerequisite for the full trio + the ch3 W2 repair): decode the FItemStorageData item/slot grid (FastArray-delta semantics, r69 header form) and emit an EMPTY-BUT-VALID Equipment; controls = the proven W1/W3 zero grids + the r82 client-log timeline.** Remaining tail debt after r83 flip: 118,018b (962 30,424 + 971 5,150 + 972-983 82,444).
- **P6-b SHIPPED (r85) - THE GRID LAW:** valueBits = **837 + 89 x SlotCount** (fixed 708-body + one 89-bit `FItemStorageNode` PER SLOT, empty node = zeros; triple-point capture-verified: Backpack 140 / Quest 200 / Resource 48 + SDK `FItemStorageData`/`FItemStorageNode`). Equipment's captured length carried 14,235b of item payload - zero-filling it is exactly what produced the r82 `Mismatch read` (the client consumes the law length). Also corrected the r75 artifact f1=41 -> f1==f2==SlotCount (Equipment 166/166). Default path now: law-length empty Equipment BOTH channels (ch3 W2 processed 15,655 / ch19 W2 15,652) + **generative 971** (5,150 single bunch, bind-contract id 10341556|60|1860730596). ch3 trio 12->11 bunches, ch19 tail 25->24 (contiguous, continues-from-last verified). r85b CONFIRMED LIVE (no flags): ZERO Mismatch/bIncompatible anywhere, ch3 W3 lands, all six law windows completed exactly. ERRATUM: replaced-CAPTURED = 35,574 (not emitted 20,802) - tail captured = 82,444 (the 972-983 component chunk is now the ONLY ch19 tail capture) and session debt ~350,996. The ch3 W2 known-defect note closes.
  - **P6 — G3 appearance (region 29,350 + tail 151,108 = 180,458b; the deepest dig).** FIRST a cheap
  offline TRIAGE of the tail probe (151,108b) into its block inventory + exact sizes (the ledger has
  never been decomposed past region level; the Ability 13.9kb / Stats 57.5kb flag-1 payloads are known
  occupants — confirm what the rest actually is before betting the round). Then the one IDA/x64dbg
  job: the `FCharacterCustomizationSaveData` (ord-7, 0x202) struct-interior serializer via the
  FStructProperty vtable (LIVE bytes — on-disk IDBs predate the build; validate against the three
  refuted-framing scratch walks) → wire the existing `MorphBlockSynthesizer` member writers → flip
  `AOC_SYNTH_MORPH` + `AOC_APPEARANCE_FROM_STORE` → then the ch19 wrapper block-by-block (SNA /
  actor-root / BaseCharInfo / CombatInfo chains; the 5 marker blocks trivial; the 972 component-state
  window + 983 equip delta + 985×4/986 re-push reuse P4's model). Policy allowance: any flag-1 payload
  whose decode doesn't close stays LEDGER-LISTED with a named dig rather than faked.
- **P6-c — THE 972-983 COMPONENT WINDOW: CLOSED + FLIPPED (r97 model; r97b batch run PASSED 2026-11-16 -> all four gates DEFAULT ON).** The arc: r86 triage gate (AOC_DROP_CH19_COMPONENTS) → r87 PROVED the chunk load-bearing (stats/equip/locomotion/ability) → r88 the 78,235b apply archive tiles at the v80 geometry → r89/r90b Stats on the TRUE fast-array delta grammar (the r89 161b header model was fiction; the client's own log proved [129b hdr][128b ops]) DEFAULT ON → r91-r94b the walk-chain batch (Combat 157 / Resource 291 / Root 495 / Alignment 1,124; ONE grouped run certified four gates) → r95/r95b the pInit export head (4,209b via PackageMapExporter) → r96 the v81b x64dbg instrument resolved ALL NINE blocks with property NAMES → r97 the last four blocks ZERO-bit-diff (Owner 613 / Appearance 796 / Ability 14,038 / BaseChar 3,015) + the ELEVEN-SWAP identity = the whole 82,444-bit window base64-identical to the remapped replay with every gate ON. Window captured 82,444 → 18,462 → **0** - the r97 batch run PASSED (Completed 78,235 bits exact, zero Mismatch/ConnectionLost) and the four flipped DEFAULT ON at r97b (docs/RUNBOOK-batch-r97.md). Method banked: THE ANCHOR METHOD (every CNT read ENDS at its logged pos; sip width by value-match; element data = the bits between boundaries) + THE NON-MINIMAL SIP LAW (0x03 0x00 = 1; 0x39 0x00 = 28 - minimal widths desync). OPEN residue on the tail row: none in this chunk - the TailProbe fields delete at G5 with the rollback obligation.
- **P7 — G5 certification. CLOSED r106 (2026-11-21).** Ratchet asserts the EMPTY capture set in non-test sources; `[Provenance]`
  reads GENERATED 100%; no-captured-guid scan green on a live session; multi-archetype smoke (first
  time possible — real state model); probes deleted per the flip-policy final step; docs closed.

**Parallel, NOT ledger debt (schedule by function, not by the ratchet):** the ch77 ability-reply
generation (G2 step 2a — the record grammar + per-press effect records; the replay route is DEAD since
r63 and default-OFF). The world currently runs without press effects; when parity matters, that's
G2's own track, independent of P1–P7.

**Sequencing rationale:** P1 closes the started front for one capture; P2 is the smallest independent
win; P4 (with P3 riding it) is the biggest byte lever and carries the only real design decision;
P5 is the best interleave when P4 stalls; P6 is deepest and benefits from everything the earlier
rounds teach about FastArray/walk-chain state models; P7 is the gate the ratchet already enforces.

## Verification

- Per conversion: the 4-step conversion oracle above; targeted tests; `dotnet test src/Aoc.DocTests`.
- Program scoreboard: `[Provenance]` per-region lines + `ConversionLedger.DefaultPathDebtBits()` — both
  must move down, every round.
- Live runs are expensive (user-driven): each run gets ONE discriminating question (r63 lesson: the
  calibration run paid for itself by killing the adaptation path with certainty).
