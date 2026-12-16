# Grammar Parity Plan — closing the server↔client protocol gap systematically

> Status: proposed 2026-10-13 (round 42). Owner: this page until accepted, then STATUS.md
> carries the round-by-round progress and this page carries the plan.

## Why this page exists

Through round 41 every wire layer we *decoded* was finished quickly and held up live — but
each round kept discovering a new *missing* piece (possession → HUD RPC → partial windows →
export split → root initial state → PlayerState ref). That is not bad luck: we have been
hand-synthesizing individual wire shapes while one whole **layer** of the protocol was never
decoded — the per-property serializer layer. This plan inventories what is done, what is
missing, and the bounded program to finish the grammar so the remaining work becomes
content generation, not protocol reverse-engineering.

## The layer inventory

| Layer | Contents | State |
|---|---|---|
| L0 Transport | UDP tether, packet framing, acks, MTU/fragment caps | **DONE** — live-proven, both directions |
| L1 Bunches | bunch headers, partial windows, reliable ordering, BDB caps | **DONE** — live-proven (r38b export-split law) |
| L2 NetGUID map | export sections, per-bunch export reads, guid registration | **DONE** — byte-faithful, both directions |
| L3 Content blocks | block headers, sub-object create/delete, root/delta dispatch | **DONE** — reader is client-exact |
| L4 Actor streams | SNA, delta-block field grammar `[handle][len][value]`, RPC dispatch, PreInit prelude | **DONE** — r36/r41-pinned, live-proven |
| L5 Property serializers | the per-type leaf wire forms behind vtable+200 (bool/byte/int/float/qword/object/name/string/delegate/struct + AoC quantized customs) | **MISSING** — r41 proved this is what the root initial-state blob is |
| L6 Class schemas | RepLayouts: which properties, which order, segment-table handle→property mapping | **PARTIAL** — SDK-derived schemas exist (PcSchema 93 props, PlayerStateSchema 235, NpcSchema 237, PawnSchema 48) but the segment-table numbering is only proven for h45/h53 |
| L7 Semantic flows | what the server must *do*: initial states, RPC responses (phase-in, storage), world content | **OPEN** — the live log now shows the client calling `ServerRequestStorageData` and `ServerClientIsReadyToPhaseIn` with no server answer |

The cycling diagnosis: rounds 24–42 were all instances of L5/L6 discovered one at a time
through live failures. Finishing L5+L6 once removes the whole class.

## Definition of done — the oracle gates

Parity is measurable; we already own the oracles:

- **G1 (read parity):** every S→C bunch in the genuine capture decodes to **zero
  unconsumed bits and zero malformed** under the full reader stack (block walker + PreInit
  + field grammar + property serializers). Today the root-blob residual (~494 bits on the
  PC open, similar on every other actor open) counts against this; when the serializer layer
  is complete, every actor open decodes to its property values.
- **G2 (write parity):** BitDiff byte-exact for every shape we emit vs the genuine
  (already the norm per-bunch; becomes per-property).
- **G3 (live):** the client's BeginPlay → IntrepidInitialize chain fires and the pawn/HUD
  render — the end-to-end gate.

## The program

### Phase A — the leaf serializer layer (L5)

**STATUS (2026-10-15, r47): the load-bearing core is DONE — see the Phase A supersession
note at the end of this section.** The original full-sweep scope below remains open for the
residual types.

One focused IDA sweep over the property-type serializers (the vtable slot-200 family for
the ~20 type bytes in `sub_44E6B90`'s compare switch — the same enum
`ActorRootReader.Ue5PropertyType` already documents). Deliverable: a `PropertySerializer`
reader+writer pair per type in C#, each pinned by decoding the corresponding genuine-blob
bits (the PC root blob's 62 pre-guid bits + 320 post-guid bits are the first fixtures).

**Exit:** the PC root blob decodes fully (all 519 bits, zero residual) and G1 improves
from "root residual" to zero for the PC class.

**SUPERSESSION (2026-10-15, Phase A / r47):** the IDA sweep resolved the CONSUMER, not a
per-type table: the root blob is a WALK CHAIN — `[flag][ordinal: the visit-count of the
first parent entry to process]` then per processed entry `[value via the entry's FProperty
vtable+200][status SIP: the next entry's visit-count]`, status 0 ends (sub_44E4A40 /
sub_44E6570 / sub_44E6B90). The object serializer = a RAW 128-bit `FIntrepidNetworkGUID`
(no flag bit); FVector = 3 raw doubles. The genuine 519-bit blob decodes as a SPARSE chain
(`TmpPcRootChainDecode`; anchors bit-asserted): visit 19 = `AController.PlayerState`
(128-bit guid), visit 22 = `APlayerController.SpawnLocation` (3 doubles = the exact
fixture spawn coords), plus two default-able entries (24: u64 zero, 52: a float) and one
54-bit visit-1 value left undecoded (13 candidate sub-chains — documented, skipped). The
EMITTER LANDED: our root = `[0][Sip(19)][PS guid][Sip(22)][SpawnLocation][Sip(0)]` = 345
bits (gate `AOC_SEND_PC_ROOT_STATE`, default ON). Remaining Phase-A residual: the visit-1
54-bit value and the per-type serializer widths for types not yet exercised (bool/enum/
string/name) — needed only if a future chain step requires them.

### Phase B — the schema/segment layer (L6)

Cross-check the SDK-derived schemas against the live segment tables: one `.dd64` dump (or
the live UE object reader) capturing the PC/PS/pawn replicators' segment lists — handles →
FProperty/UFunction + names. This turns the schema's *ordinal* numbering into the
client's *handle* numbering, which every delta-block write needs. The r42 PlayerState-link
bunch (h14) is the first live probe of this mapping; the v39-style FOUND breakpoint
logging at `0x3F2E174` confirms resolution on the next run.

**Exit:** handle→property mapping pinned for the four gameplay classes; the schema files
carry the handle numbers the client actually uses.

### Phase C — the generative spine

Rebuild the emission spine (currently stubs: `ActorBuilder.BuildDelta` returns 0,
`PropertyEmitter` is dead code) on top of A+B: initial states and property deltas generated
from schema + values instead of hand-stitched per shape. The r42 PS-link bunch is the
template — it becomes `WriteProperty(PC, "PlayerState", psGuid)`.

**Exit:** new content = schema rows + values, zero new wire-format code.

### Phase D — the semantic flows (L7)

The client's own RPC vocabulary is the checklist (from the live log):
`ServerAcknowledgePossession`, `ServerRequestStorageData`,
`ServerClientIsReadyToPhaseIn`, plus the C→S streams already decoded. The genuine capture
contains the server's actual responses — decode each flow's S→C follow-up and implement
the handler. This is the phase where "visible player" actually lands: the client told us
it is waiting at the phase-in gate.

**Scope note:** L7 is unbounded in principle (it is the game), but the login-session slice
— one player fully in-world with HUD — is bounded and fully present in the capture.

## Sizing

- Phase A: the largest single chunk — one IDA pass (~20 serializer functions) + the C#
  ports + fixture-pinned tests. Bounded, offline.
- Phase B: small — schemas mostly exist; one live dump + cross-check.
- Phase C: medium — mechanical once A+B land.
- Phase D: sized by the capture's login slice; each flow is small once C exists.

## What we deliberately do NOT chase

- Mode-A (named) property paths — our connection is Mode B (proven live); decode only if
  a flow ever needs it.
- Full world content (NPCs, quests, items beyond the visible-player slice) — later, on the
  spine.
- 100% of every class's RepLayout — the four gameplay classes first; others on demand.

### Phase E — the synthetic appearance/storage chain (the de-splicing program)

> **EXECUTION MOVED (2026-11-08):** the de-splicing program continues under
> `archive/PLAN - Generative Emission Conversion.md` (G0–G5), which extends this phase to the
> r53-r62 regions (ch77 reply, login-response values, config windows) and adds the enforced
> ratchet (`ConversionLedger` + `ConversionLedgerTests`). The E-A/E-B grammar facts below
> remain canonical inputs to that program; E-C/E-D are executed there as G3/G4.

**STATUS (2026-10-15): E-A in flight.** The ch19 chain (the 955 open + the chSeq 959-983
tail) is currently VERBATIM capture bytes + guid remaps — the splicing this project
forbids. Phase E replaces all of it (AppearanceChainRegionProbe, AppearanceChainTailProbe,
ApplyGuidRemaps) with synthetic emitters: our minted guids + structures built from the
decoded grammars. The structural map landed (TmpTailStructuralDecode ->
Debugging/output/tail_structural_decode.txt):

- 959/962/967/971 = one [0][1] h108 entry each:
  `ClientReceiveStoragePayload([1][TargetStorage guid][FItemStorageData])` — the bodies
  are the SDK-documented struct (ContainerName, MaximumWeight, TArray<FItemStorageNode>).
- 972 = the component-tree push: the 477b pawn root chain (self/PS/PC) + stably-named
  state blocks — BaseCharacterInfo(2868b), CombatInfo(18b), OwnerInfo(466b), Character
  Appearance(649b), ResourceStorage(22b, its creation block) + THREE uncatalogued
  components 0x9DCCB8(977b)/0x9DCCBC(13891b)/0x9DCCBE(57551b dynamic) — TWELVE total.
- 983 (beyond the login window, pkt>200) = the equip delta (the AppearanceIDs).

**E-A — the complete inventory.** (1) The 955 open's SNA-aware block decode (the naive
walk misparses the SNA). (2) The chSeq-983 region hunt across the whole capture.
(3) The probe-fragment ↔ capture-region map (what the 25 emitted fragments actually
contain). (4) The component identification: B8/BC/BE's names from the SDK's pawn
component declarations.

**E-B — the payload grammars.** (1) The FItemStorageData body sweep vs the SDK field
order (the four storage payloads). (2) Per-component field-space solves on the 972 state
blocks (the r36 Max-solver per component; the handles resolve through the v45 map) —
these yield the per-component schemas. (3) The 26,950b morph block (the 83 named morphs).
(4) The 983 equip delta (TypeId + the 4 RecordGuids).

**E-C — the synthetic emitters.** `AppearanceOpenEmitter` (the SNA + the export section
+ the open blocks, all ours) + `AppearanceTailEmitter` (the storage pushes with OUR
inventories, the component state push, the equip delta). Delete the probes + the remap
layer. The sequencer rewires to the emitters.

**E-B progress (2026-10-16, IDA-grounded — see ReplicationGrammar.md §2.7/§2.8).** The
component-state grammar is decoded from IDA end-to-end: the driver/walker chain model
(visit-counts, bare SerializeItem values, the status-0 law), the property changelist
([ordinal][len][bits] until AtEnd, handles = ordinals — proven from the writer side
sub_44ECCC0/sub_44EC2A0), the serializer widths (bool/i32/f32/i64/FVector/objref/FGuid/
FString/packed-enums), the command index law (+1 components / +6 actors), and the morph
block's 83 FaceMorphWeightMaps pairs with the full pair grammar and clean float weights.
Remaining before E-C: the compressed int64/float primitives (the vtable+200 SerializeItem
implementations — the ~34/48-bit patterns), the GRC position, and the changelog entry
interiors. The synthetic emitters then have every structural element IDA-grounded.

**E-D — the parity gates.** Structural oracles: the synthetic output walks cleanly under
the client grammar (ContentBlockReader + the field/root readers), reproduces the genuine
block/entry topology per window, and carries only OUR guids (the no-captured-guid scan
becomes the emitter's own test). Exit: no verbatim bytes, no remaps; the live run is the
final gate.
