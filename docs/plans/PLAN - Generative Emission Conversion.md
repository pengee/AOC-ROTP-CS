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
2. **Open the ch77 design channel at world entry** (not on press): generated actor via `NetGuidAllocator`,
   export section via `PackageMapExporter` (r56: FNAME-indexed paths — resolve via `FNameResolver`; the 18-entry
   list = OUR registration set), SNA via `ActorBuilder.WriteSerializeNewActor` (archetype =
   `SpawnEmitters.PawnArchetypeObj`, minted guids), then the `ULevelingComponent` **initial state** written
   in the form a FRESH component ingests — the 996-proven root-blob/FFMap initial-write form (NOT a delta:
   the r62 resize-gate law = deltas need pre-sized TArrays; an initial write doesn't). The node-chain form
   rides the `PcV3BlockGenerator.WriteV3Blocks` walk-chain grammar (prelude [magic=0][SIP ord]...[0]).
   Component set = only components WE registered (no 594/596/598 references = no checksum class of failure).
3. **Per-press reply** = property-group delta records in the r62-pinned block form
   `[1 prefix][SIP handle chain][per property raw16 + reads]` carrying the r53-F effect record
   `[pre32 consecutive index][stat design id 64][float 32]` (+ int record form c). Fire on the
   `ServerTriggerAbility` detector (existing wiring at `Net/GameServer.cs` — the r63 seq-registration
   fix landed; predicted-guid law kept).
4. Open blockers (one live probe each, r39-style): the root-blob record framing inside the initial write,
   the map-node ordinal (~102-106 hypothesis from r53-D), the exact ch77 component registration set.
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

1. Add the missing window-walk tests first (template: `ChainWindowWalkTests`) for ch3 config + post-init + ch6.
2. Storage (ch3-postinit + ch19 tail pushes + the ch19-pawn-delta RPCs): `FItemStorageNode` element sweep
   (head + per-container MaximumItems 140/166/200/48 already pinned) + a minimal server-side inventory
   model (kickoff decision; recommended default: semantically-decoded bard gear as a C# table + generative
   empty containers until an item DB lands).
3. Config window A: the trace-verified FastArray grammar (NarrativeQuestInstance + 32-entry ObjectiveMarkerItem).
   Window B: the G2 map writer + per-archetype skill ids = the dbc **369-section header dig** (corpus ready:
   `Debugging/output/dbc/records.tsv`, 93 GetSkillPurchased expressions, Quick Wit id present 13x; ranks =
   a product decision).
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
