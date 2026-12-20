# ORD-4 RUNBOOK — reading the true per-race SharedAppearanceInfoId (r122g, 2026-12-10)

## Why

The morph block's **ord-4 = SharedAppearanceInfoId** is the base-body selector every character
currently rides as the captured constant `0x5429E4D51CE60000` (the B5 "prior data set": everyone
renders the first-captured pawn's body). Facts established this round:

- Wire form (`MorphBlockSynthesizer` chain A, bit-level verified): `[flag 0][sip(4)][u64 guid][sip(7)][struct][sip(0)]`.
- The genuine replay capture contains EXACTLY ONE valid Chain-A morph block:
  **guid = `0x5429E4D3D50D0000`** (×8 retransmits). The mapper constant `D51CE60000` is NOT in the
  fixture — it came from the v31 client-MEMORY dump (the captured account's pawn value). Two genuine
  values for two different pawns ⇒ ord-4 is per-character, not a constant.
- Id domain: design ids are **48-bit** in the client CacheDB.dbc (6-byte LE, `0x5429E4` prefix); the
  WIRE form = `id << 16` (explains the trailing `0000` on every sighting; r121's ability-record
  trailer `[TAG][99][0x43][guid@+26]` lives in the same space).
- The shipped client `CacheDB.dbc` has only 16 `Humanoid_*_SharedAppearanceInfo` NAMES in a key-only
  string chain — NO ids adjacent, and **no Vek row at all**. There is no static name→id table in the
  dbc; the client resolves ids through its runtime design provider (singleton accessor `sub_61D99C0`,
  100+ callers; the file's 369-section header table is at file+0x3C, 32B entries,
  `60+369*32 = 0x2E5C` = the declared header size).
- **The SDK makes the runtime readout trivial** (`SDK/GameSystemsPlugin_classes.hpp`):
  - `ACharacterCreatorActor::SharedAppearanceInfo` @ **0x460** — type `FAppearanceInfoId`
    = `FDesignDataObjectId { int64 Guid @0; int64 TypeId @8; FName Name @0x10 }` (Edit, BlueprintVisible).
    The CREATION/SELECT flow writes the chosen record here — the Name member literally prints it.
  - `UBaseModularAppearanceComponent::SharedAppearanceInfoId` @ **0x6E8** (Net, RepNotify) +
    `AppearanceIDs` TArray @0x6D8 — what the game wire delivered per pawn.
- dbc name chain (typo preserved!): `PlayerCharacter_SharedAappearanceInfo` (double-A) and
  `PlayerCharacter_SharedAappearanceInfo_CC` sit among the 16 — the "one record for all players"
  hypothesis is exactly what this readout settles.

## Procedure (no x64dbg needed — UE4SS is installed and signature-unblocked)

The mod `UE4SS/Mods/Ord4ReaderMod` (installed this round; `BPModLoaderMod/enabled.txt` also created)
logs every creator-actor + appearance-component id once seen (2 s cadence):

```
[ORD4] CREATOR actor=<...> Guid=0x5429E4________ TypeId=0x____________ Name=Humanoid_Vek_F_All_SharedAppearanceInfo
[ORD4] APPEARANCE comp=<...> owner=<pawn> Guid=0x... TypeId=0x... Name=...
```

1. Launch the client normally (UE4SS injects via the DLL proxy; check `UE4SS/UE4SS.log` for
   `[ORD4] Ord4ReaderMod loaded` — if absent, check `UE4SS.log` for signature errors; the three
   signature lua files (FName_ToString/GUObjectArray/StaticConstructObject) must pass; SCO =
   `0x1417740E0` per AGENTS.md).
2. **Character select/creation screen**: browse each existing character and CREATE a fresh Vek
   female (any class) — the CREATOR lines give the TRUE Guid per character. Stop after the new
   Mage shows its Guid+Name.
3. **Play FemalVekMage** (server: plain `--AOC_ARCHETYPE_DRIVE` run) — the APPEARANCE line for
   your pawn shows what our wire wrote (`D51CE60000` expected = the constant) — the confirmation
   that the component field IS the lever.
4. Copy all `[ORD4]` lines into `Debugging/output/ord4_readout.log` in this repo.

## What to do with the result (the fill)

Add to `src/Aoc.GameServer/Protocol/Emit/AppearanceStoreMapper.cs` `RaceGenderOrd4` (keys = SDK
enums: Kaelar=0, Vaelune=1, Vek=2, Renkai=3, Empyrean=4, Pyrai=5, Dunir=6, Nikua=7, Tulnar=8;
Male=0, Female=1):

```csharp
RaceGenderOrd4[(2, 1)] = 0x<the Vek-F Guid>;   // + the rest as observed
```

The wire uses the Guid EXACTLY as printed (the `<<16` form is what the client field holds —
cross-check with the printed Guid of the played pawn in step 3). No server rebuild needed for the
differential meanwhile: `--AOC_ORD4_OVERRIDE 0x<guid>` forces any value (the `[Sequencer] ORD4:`
line confirms which source won).

## B9 (r122i) - THE LIVE SCHEMA DUMP (reads the WALK ORDINALS, not the body id)

The B8 live run proved the PlayerInfo walk carries properties the SDK lacks (live handle 9 =
`CreatureOwnerName`, ZERO SDK hits - the stale-SDK trap). Ord4ReaderMod v4 now ALSO dumps the live
class property schema so the Race/Gender walk handles can be computed offline:

```
[ORD4] SCHEMA <PlayerInfo|CharacterInfo> <idx> <TypeClass> <Name> off=<hex> size=<n> flags=<hex>
[ORD4] SCHEMA <Struct>.<child> - <TypeClass> <Name> off=<hex> size=<n>     (struct recursion)
[ORD4] SCHEMA-ENUM <Class> <prop> names=<count> last=<name>                (enum width)
[ORD4] SCHEMA-DONE <path> count=<n>
```

Procedure (LOAD-ONLY, ~30 s, no server needed): launch the client to the character screen, quit, copy
every `[ORD4] SCHEMA` line from the live `UE4SS.log` (lowercase ue4ss dir's Game folder) into
`Debugging/output/ord4_schema_dump.log`. CPF_Net = 0x4000 in the flags column. I then simulate the
IntrepidNet walk (validate against the LIVE anchors CharacterName=8, CurrentBreathingTime=61) and
return `--AOC_BCI_RACE_ORD n --AOC_BCI_GENDER_ORD m` (zero server rebuild) for the B10 live run.

THIS UE4SS BUILD'S LUA API (learned the hard way, B9a): NO `UE` global - use the global
`StaticFindObject(path)` (lua-api.md:116); `ExecuteInGameThread(fn)` for object traversal;
`UStruct:ForEachProperty(cb)`; `StructProperty:GetStruct()`; property members are defensive pcalls
(`Offset_Internal`/`PropertyFlags`/`ElementSize`). Plugin classes may be unloaded at mod-start, so
the dump retries every 2 s until found.

## Fallback (if the creator actor carries no id on the select screen)

x64dbg on the client (user starts; re-read the module base — ASLR; SOFTWARE breakpoints only):
the chain driver that consumes our block = `sub_44E4A40` (per the v46 MorphBlockSynthesizer law),
and the design-provider accessor = `sub_61D99C0`. Log the u64 first argument of the provider's
vtable+48/64 calls around creation-UI time. This is the heavier path — try the Lua mod first.

## B11 (r122k, 2026-12-10) - THE ORD-4 RECORD UNIVERSE IS 5 (static dbc decode; the Lua path is MOOT)

The B10 run showed the UI race is fixed (BCI Race works) but the BODY stays a generic male with
purple skin — and the in-world pawn never resolves a MeshSet (the six MeshSet/clothing lines in the
B10 ClientLogs all sit at frame 137 = the SELECT-SCREEN preview; the preview builds its body locally
from the customization data, NOT from the appearance record). The body builder in-world is driven by
the ord-4 RECORD. Static decode of CacheDB.dbc (section table @0x3C, `[u64 typeHash][u64 strOff]
[u32 byteSize][u32 count][u32 crc]`, sections contiguous; mtime 2026-07-06 = shipped, never
rewritten):

- **Section 16 = SharedAppearanceInfo**: typeHash `0x030FB117541C5ABD` (= the B6 runtime TypeId),
  strOff 11688562, 4955 B, **23 records x 216 B**, each ending with the C1 keyed header
  `[u64 recHash][u64 0x23C75FB2DCB21FEE][u32 99]`. The records are **nameless** — the
  `Humanoid_*_SharedAppearanceInfo` string chain at 130.68 M belongs to the NPC
  `NPCAppearanceRecordBase` side (its payload = the NEXT string = the r52 framing artifact);
  there is no name -> id table anywhere and none is needed.
- **Only 5 records carry their own wire id (u64 at tail-32)** — the ENTIRE ord-4 universe:
  `0x5429E90A16B9004E` (rec0), `0x5429E4D3D50D0000` (rec1 = Hatemost/fixture), `0x5429E4D51CE60000`
  (rec2 = boonthug), `0x5429E4DE51B1008D` (rec3), `0x5429E5141B20156F` (rec4). The other 18 are
  stub entries (their tail-32 holds a u32 pool ref). Every record references the SAME three
  section-11 ids (`0x5429E5EEFD5A0000/6D0001/740002`) + a shared `0x5429E3C7D27D0000`; rec2 differs
  from rec1/3/4 only in its u32 sub-entry table distribution.
- The creator's "generic" `0x5429E86273BB0001` is NOT one of the five — it is a referenced SUB-record
  (E8-family = client-side pool; `E862738F0000` appears x3 in rec8) — which is exactly why B7's
  override rendered a race-less male base: it is not a body record.
- The 4 characters browsed/created on the capture account vs 2 genuine ids seen
  (Hatemost `D3D50D`, boonthug `D51CE6`) => the id is a per-BODY-PRESET handle among 5 shipped
  records, NOT minted per character and NOT a (race,gender) lookup.

**THE SWEEP (USER runs, TESTVEKMAGE, one knob per run, all other r122j flags unchanged):**

```
--AOC_ARCHETYPE_DRIVE --AOC_ORD4_OVERRIDE 0x5429E4D3D50D0000   # Hatemost's record
--AOC_ARCHETYPE_DRIVE --AOC_ORD4_OVERRIDE 0x5429E4DE51B1008D
--AOC_ARCHETYPE_DRIVE --AOC_ORD4_OVERRIDE 0x5429E5141B20156F
--AOC_ARCHETYPE_DRIVE --AOC_ORD4_OVERRIDE 0x5429E90A16B9004E
```

Record per run: body race/sex + skin (purple?) + any wire errors. If NONE of the five renders a
Vek-female body, the body race/gender is NOT carried by ord-4 alone and the consumer dig (who reads
SharedAppearanceInfoId -> MeshSet selection; candidates: the appearance component's
`BeginPlay`/`OnRep_SharedAppearanceInfoId` via IDA) becomes the next round.

### B11 RESULT (2026-12-10, USER runs) - NONE race-specific; race rides ANOTHER slot

All four unseen ids PARSED + RENDERED (zero wire errors - every section-16 id is live-valid); none
was Vek or female:
`D3D50D0000` male NORMAL color weapons-wrong legs-compressed; `DE51B1008D` head/torso/hands MISSING
floating ghost; `E5141B20156F` male weapons-wrong legs-EXTENDED slow walk; `E90A16B9004E` male
normal color NO armor weapons CORRECT anim GOOD. => ord-4 = proportions/sockets/materials preset,
NEVER race/gender (B7 law widened); the purple was ONLY the generic sub-record E86273BB0001
=> **policy default for no-record characters: E90A16B9004E**. The race/gender carrier hunt (offline,
ObjectDump): the pawn's live component class is `CharacterAppearanceComponent` (->CCAppearanceComponent)
which owns **`RaceGenderAppearanceId` @0x560** (design-id slot our wire NEVER writes), `Skeleton @0x160`,
`MergedMesh @0x258`, plus `CharacterCreatorSubsystem.BaseCharacterDataTable @0x50` (candidate race->
appearance row map) and the callable repaint `CCAppearanceComponent.ApplyCharacterCustomizationBP`.

### B12 (r122l, USER) - Ord4ReaderMod v5, READ-ONLY, two ~30 s runs

v5 prints (2 s cadence, deduped): `[ORD4] RACEGENDER owner=.. Guid=.. TypeId=..` (the 0x560 slot),
`[ORD4] BODY owner=.. Skeleton=.. MergedMesh=..` (the winning mesh - SK_Vek vs SK_Kaelar = race truth),
`[ORD4] PCINFO <obj> Race= Gender= Name=` (live PlayerInfo values) and `[ORD4] DTTABLE <table>
rows=.. names=..` (BaseCharacterDataTable row names - a name->record map if the map API cooperates).

1. **boonthug** (the correct Kaelar-male body): ~30 s in-world, quit. His RACEGENDER Guid = the
   genuine race-gender record for Kaelar/Male (opens the id domain); BODY Skeleton = his real mesh.
2. **TESTVEKMAGE** with `--AOC_ARCHETYPE_DRIVE 1 --AOC_BCI_IDENTITY 1 --AOC_ORD4_OVERRIDE
   0x5429E90A16B9004E`: ~30 s, quit. Expect RACEGENDER=0x0 (carrier never filled in-world -> the fix
   target: fill it or trigger the repaint after the Race RepNotify) vs filled-but-stale.

Paste every [ORD4] line (live log: ue4ss/Game/UE4SS.log, lines may be joined). No rebuild needed.

## W1 / D1.1 BASE BODY LAW (r123, 2026-12-11) - IDA static (Dec-9 .i64, session 6808e7f4), ZERO live runs

Every claim = function address in the shipping exe (IDA base = imagebase 0). The client's own error
strings name the chain: `CharacterAppearance: %s replicated undefined RaceGenderAppearanceMap record,
which is required for applying their customization, silhoutte, and Skeleton` (0xb7e7490) and
`failed to find RaceGenderAppearance record for their Race: %d and Gender: %d` (0xb7e75d0), plus
`RaceGenderCustomizationDef ... has a bad SkinMeshSet %llu` (0xb8126c0). Design record family:
`RaceGenderAppearanceMap -> RaceGenderAppearanceRecord(race,gender) -> RaceGenderCustomizationDef
-> {SkinMeshSet, SkinColorSet, DecalGroup, CosmeticMeshSlot, CustomizationPreset}`.

### Read-set (UCharacterAppearanceComponent, live offsets confirmed against UE4SS_ObjectDump law)

| Offset | Role | Evidence |
|---|---|---|
| +0x4E0 (1248) | SharedAppearanceInfoId - OUR ord-4 (wire-written) | read @0x5ffed23 in sub_5FFECF0 |
| +0x782 (1922) | Gender mirror byte (u8) | sole write 0x5ff8dcd; logged as Gender @0x5fff299 |
| +0x783 (1923) | Race mirror byte (u8) | sole write 0x5ffc97d; logged as Race @0x5fff292 |
| +0x550 (1360) | skin-asset stream handle | written by sub_5FF9160 (FStreamableHandle) |
| +0x690 (1680) | resolved RaceGenderAppearanceRecord stash | sub_642E650(a1+1680, rec) @0x5fe9c25 |
| +0xC8 (200) | Owner; sub_56F0EC0(owner,1) = owner-ready gate | every setter/init guard |
| +0x560 | RaceGenderAppearanceId - NEVER read by the init/OnRep chain -> creator-domain slot only (B11 suspect DEMOTED) | absence across sub_5FFECF0/5FF9160/5FE9BB0 bodies |

### The law

1. INIT GATE `sub_5FFECF0` = UCharacterAppearanceComponent::ShouldInitializeAppearances: reads id
   @0x4E0 -> design provider sub_61D99C0 -> record typeHash 0x030FB117541C5ABD (section 16); the
   RECORD EMBEDS THE RACEGENDERAPPEARANCEMAP REF (resolved pair at record-object +456/+464, cached
   +448, version +472 - NOT a component slot); lookup sub_61D8260(map, Gender@+0x782, Race@+0x783);
   any miss returns 0 with the named log lines above. Success -> sub_5FFE8A0 (apply).
2. TIMING (Q2 CLOSED - STALE SEED, not input gap): the Race/Gender MIRROR BYTES are seeded EXACTLY
   ONCE at component CONSTRUCTION: factory sub_5F1B890 (virtual, thunks 0x5f1b510/0x5f1b6e0) does
   StaticConstructObject (sub_17740E0 - the known SCO) of the appearance component + `MergedMesh_%s`
   and then SetRace(comp, [X+0x150]) + SetGender(comp, [X+0x151]) - the CharacterInfo Race/Gender
   bytes (0x5f1bca6/0x5f1bcbd; X via sub_5E93360 = GetCharacterInfo). After construction the ONLY
   writers are the twin setters sub_5FFC8F0 (Race) / sub_5FF8D40 (Gender), which drop-not-store when
   owner-unready and repaint via sub_5FE9BB0 on change. ALL static callers are creator flows:
   sub_5FF8C30 (plays `Audio.UI.CC.GenderChanged`), sub_5FF3030, sub_5FD8F00 (preview refresh from
   GetRace/GetGender-of-owner), sub_6036E20/sub_6037DD0 (under creator subsystem sub_5EA9460 /
   sub_60533A0), BP exec thunks sub_5980520/sub_6B61A30/sub_6C490C0, and sub_5FEC670 (component-init
   cluster). NO replication-driven re-push exists; the mirror bytes are NOT replicated properties
   (the setter writes its argument - an OnRep body would not).
3. REACHABLE WIRE REPAINTS (exist, but do NOT touch the mirror bytes): OnRep_CharacterCustomization
   sub_5FF7E70 (copies value -> +0x690, hash compare +0x530, rebuild list + full repaint via vtable
   slots 1664/1680); OnRep-shaped SharedAppearanceInfoId handler sub_5FF9160 (re-resolves
   record->map->(mirror bytes) and STREAMS the skin asset from record+184, handle -> +0x550). Both
   re-read the CURRENT mirror bytes - so a fix must change the BYTES, not just re-send the id.
4. MESH RESOLUTION: RaceGenderCustomizationDef.SkinMeshSet -> MeshSet design table = dbc SECTION
   277 (typeHash 0x0FAE7661DAE434A9, 3528 B = 21 records x 168 B); KaeM 0x625988E45679, VekF
   0x62BB11D156BD, RenM 0x62B1A0BF568E confirmed in it; the client logs each resolution via
   sub_5FD4F30 (the `DecalScale %f found for MeshSet` Warning - our free in-world sensor).
   dbc CORRECTION: section table = base 0x3C, STRIDE 32 (28B payload + 4 pad), count u32 @0x14 =
   369 - the r122k "stride 28 / count @0x10" note was wrong (validated: first strOff 0x2e5C =
   table end; section 16 typeHash sits at 0x3C + 16*32 = 0x23C).

### B12 CORRECTION (session boundary) - supersedes the "Vek_F cloth IN-WORLD" claim

The frames 521-536 block (18:05:59) containing KaeM + VekF + RenM MeshSet resolutions and the six
Vek_F clothing rebuilds is the CREATE/SELECT world (three roster previews build; the frame counter
is per-world: world entry restarts at f267 @18:06:18). IN-WORLD the TESTVEKMAGE session logged ONLY
KaeM resolutions and ZERO RaceGender/SharedAppearanceInfo errors. Meaning: the client resolved the
base body CLEANLY with default mirror bytes (0,0 = Kaelar male) - the wire never caused the
component's Race byte to change. The genuine game must have CharacterInfo Race/Gender applied
BEFORE the pawn appearance component is constructed (server-side possession ordering), so:

## W4 / D4.1-D4.2 GENUINE BODY INPUTS vs OUR EMISSION (r123, 2026-12-11, fixtures only - no runs)

Evidence: `Debugging/output/channel_lifecycle.json` (client-side event trace, 2026-07-31 capture:
bunch_create/set_channel_actor/create_replicator with frames), `v81b_walk_table_ch19_region.md`
(region 955 = the genuine PLAYER PAWN initial-state apply: root[487..837) 5 leaves, BCI #1
[837..1305) 6 leaves, CombatInfo #2 [1305..1534), then marker components), `v81b_walk_table.md`
(the 972-983 apply window), `pawn_locator.txt` + manifests (NPC windows: BCI always a sub-object
path INSIDE the actor's own 7-block initial window).

THE INPUT CHECKLIST (genuine world-entry pawn, Hatemost = Kaelar male):

| Input | Genuine carrier | Us | Verdict |
|---|---|---|---|
| SharedAppearanceInfoId (ord-4) | ch19 region 955 morph block, RAW u64 @bit9 (`D51CE60000`) | YES (AppearanceChainEmitter/morph) | OK |
| CharacterCustomization bulk | same block, 81..26950 | YES (MorphBlockSynthesizer r104) | OK |
| BaseCharacterInfo object + binding | pawn's OWN initial window: replicators created pawn -> BCI -> CombatInfo (ch19 seq 958, frame 788) - component-path registration, NO pointer property on the root block | YES (ch19 path entry, ComponentChainEmitter:289) | OK |
| Race / Gender VALUES | **ABSENT from the entire wire** - the fixture is DEFAULT race (Kaelar=0/Male=0); UE initial state skips CDO-default properties. Non-default races MUST ride the BCI walk chain (our B10 law: handles 10 (4b) / 11 (2b) parse there - UI-proven) | ONLY the ch3 spawn-route chain (r107p carrier, ~4.2 s early) - NEVER inside the pawn's ch19 BCI block | **THE GAP** |
| PrimaryClassId | REAL replicated property: **CombatInfo walk idx 23** (our ch19 block-2 constant rides it correctly) | YES (constant; per-class values = W3/D3.2) | OK-value-law-pending |
| Skin MeshSet / mirror bytes | never on the wire (client-local: record + mirror bytes) | n/a | client-side |

**D4.2 THE FIX TARGET (refines D1.2 - it is not mere ordering, it is the CARRIER OBJECT):** the
`Ch19WrapperEmitter` block-1 (BaseCharacterInfo, the BCI THE PAWN ACTUALLY BINDS) writes
`[flag0][SIP 3..6 guid][SIP 8 name][SIP 61 breathing][SIP 0]` - identity ordinals must be inserted
as `[SIP 10 race:4b][SIP 11 gender:2b]` between the name and 61 (grammar = our proven ch3-route
identity law), gated (default OFF = fixture byte-identity; the genuine fixture carries NEITHER since
its values are defaults - a byte-exact test must pin exactly that). The ch3-route writes land where
the UI reads but NOT inside the bound object's initial state, so the construction-time seed
(W1) saw defaults: matches B12 (in-world KaeM, zero errors) exactly. Timing: region-955 property
bunches apply BEFORE the window-final init burst (r22/r23 law) -> the seed reads the real race.
`sub_56F0EC0(owner,1)` = ENetRole liveness check (role 1/2 or 0-with-flag; sub_3B847B0) - roles are
set at channel actor-bind, so the seed is NOT role-dropped; binding (component path) + identity
in the SAME initial window is sufficient.

### D1.2 VERDICT - fix shape (b') ORDERING, not a new wire input

BCI already carries Race/Gender (B10 UI-proven). Preliminary shape said "apply identity BEFORE
component construction"; **W4 (below) refined it: the carrier itself is wrong - the identity must
ride the pawn's own ch19 initial-state BCI block** (see D4.2; the ch3 route never reaches the bound
object). W5 emits it behind a gate; W6's discriminator is now ONE log line -
`found for MeshSet: { Name: VekF ... }` appearing in-world (after world-entry frame) for TESTVEKMAGE.
Open sub-question for W2: does E90A16B9004E's embedded RaceGenderAppearanceMap contain the Vek
entries (if it is a Kaelar-only map we may ALSO need a per-race record default - the B12 in-world run
logged no lookup error because the lookup used the DEFAULT bytes, so this stays unproven offline
until the record grammar decodes the embedded map id).


## W7 / R123b - THE REAL RACE CARRIER (2026-12-11/12, W6-run readout + IDA session d087d6ec)

W6 BATCH RESULT (branch A, clean): run1 boonthug baseline + run2 TESTVEKMAGE
(--AOC_ARCHETYPE_DRIVE 1 --AOC_BCI_IDENTITY 1 --AOC_BCI_IDENTITY_WORLD 1). Wire clean in BOTH
runs (error profile BIT-IDENTICAL to baseline: the known BitsLeft 513/521/545 storage-pInit
residuals, ch19+ch3, 6x each). Zero RaceGender errors, zero parse faults - the W5 identity
ordinals rode the bound BCI and the client consumed them. Body: still KaeM. Server wiring audit
PASSED (single Build call-site, BciIdentityInWorld proven set by the marker the user pasted).

THE FULL CONSUMER LAW (all function-addressed, Dec-9 .i64):
1. MeshSet lookup sub_5FED380 (holds BOTH failure strings "failed to find a SharedAppearanceInfo
   record from Guid"/"failed to find a RaceGenderAppearance record"): reads comp+0x4E0
   (SharedAppearanceInfoId) -> design record 0x030FB117541C5ABD -> map (rec+456/464, cache +448)
   -> sub_61D8260(map, Gender=comp+0x782, Race=comp+0x783) -> 48B def cached comp+1376.
   Run2 resolved SUCCESS at mirror (0,0) -> KaeM. (W1 chain, byte-confirmed.)
2. Mirror writers (comp+0x782/783): ONLY (a) factory sub_5F1B890 (component build; seeds from
   record+0x150/151), (b) sub_5FD8F00 RESEED - reads pawn(comp+0xC8) -> +0x7C8
   = BaseCharacter::CharacterInformationComponent (SDK 0x7A8 + drift; = the UPlayerInfo:
   UCharacterInfo BCI - our handle-10/11 bytes @+0x150/151 ARE this field) via getters
   sub_6B41190(+0x151)/sub_6B44560(+0x150) - but it is a NATIVE virtual (vtable slot, NOT a
   UFunction) inside the UpdateHeldItemAppearances family - does NOT fire at world entry;
   (c) BaseCharacter::SetRace/SetGender sub_6B61A30/sub_6B60640 (writes CharacterInfo byte AND
   syncs appearance via vtbl+4072 GetAppearanceComponent) - code-caller-less (script/vtable only).
3. LIVE SCHEMA FACT (UE4SS_ObjectDump.txt Nov-24): UCharacterInfo has ONLY OnRep_ServerId -
   OnRep_Race/OnRep_Gender from the stale SDK DO NOT EXIST in the running build.
   The appearance classes have ZERO OnReps live. Replicated bytes have NO notify consumer.
4. THE GENUINE CARRIER = AppearanceIDs (UBaseModularAppearanceComponent, TArray<FAppearanceId>
   {RecordGuid i64, TypeId i64}, Net, initial-state - no OnRep needed). Genuine ch4 pawn route
   block #7 "Appearance" [77148..77944) = 796b carries FOUR 152-bit elements (v81b table;
   already decoded + re-emitted r96: ComponentChainEmitter.DefaultAppearanceIdRecords, key
   0x244FC238C1D3A8B5, records 0x5429E585 + 0x5429E50C x3 + FieldA/B0-B2 per slot). Client
   applies them at init; key = the design table the appearance resolver sub_5FD4F30 queries
   (0x244FC238C1D3A8B5 = "ItemAppearanceSet" family per the *_gen.cpp strings). FOUR records =
   the FOUR RaceGenderCustomizationDef members (SkinMeshSet/SkinColorSet/DecalGroup/
   CosmeticMeshSlot) - the 4<->4 law.
5. WE EMIT THE DEFAULT CHARACTER'S FOUR RECORDS FOR EVERYONE -> universal KaeM body; boonthug
   beard survives (morph = orthogonal channel, r122g-B7); creator preview shows Vek (local
   records). THIS IS THE ENTIRE r122/r123 body gap.

FIX (W8 plan): per-character GENERATIVE AppearanceIDs - race/gender (+ord-4 preset) -> E90A16
embedded RaceGenderAppearanceMap -> def{4 refs} -> four FAppearanceId records through the
EXISTING WriteAppearanceBlock geometry (gate AOC_APPEARANCE_IDS_RACE, default OFF; Bard/
default-row characters keep DefaultAppearanceIdRecords bit-identical). Offline prerequisites
(W2/W7b): (i) dbc section for typeHash 0x244FC238C1D3A8B5 - locate, enumerate, NAME the 4
default records (0x5429E585/0x5429E50C) to learn slot roles + the FieldA/B0-B2 grammar;
(ii) E90A16's map Vek-F entry -> the record ids to push. Batch W6b discriminator: post-entry
'found for MeshSet: { Name: VekF' + Vek body.

SECONDARY (optional same batch): equipment-change probe - if swapping held items flips the body
to Vek, sub_5FD8F00 reseed + our BCI bytes work too (belt-and-suspenders refresh).
NOTE: AOC_BCI_IDENTITY(_WORLD) stay as-is (harmless, UI-visible race; feeds the reseed when it
ever runs). W6 "branch A -> W2" prediction CONFIRMED with the consumer now NAMED.

## W7b - THE APPEARANCEIDs NAMING DIG (2026-12-12, offline dbc) - CORRECTION TO W7

Record layout CONFIRMED on-wire = [u64 RecordGuid = DesignId<<32 | FieldA][u64 TypeId =
0x244FC238C1D3A8B5][u8 x3] (our 152-bit element = FAppearanceId pair + 3 trailing bytes).
The DesignId u32 alone is NOT the lookup key - the FULL u64 is (e.g. 0x5429E585D93F0004).

dbc findings (CacheDB.dbc, python -I dbc_dump.py guid <full-u64>):
- The four defaults appear as GUID-VALUE OCCURRENCES only (never as record-name decimals):
  reference/index sites. A repeated 32B-prefixed index-entry form
  [key 0x6318738C9681C415][12 pad][9B const EC-A7-B8-4B-5E-FE-9A-3D-63][u64 guid][8 zero]
  [u64 ptr-or-id][...][u32 33][32B ASCII-GUID][u32 len][NAME] maps guids -> display names
  (10,568 entries; tool output saved: Debugging/output/dbc/appearance_index.json).
  NAMES: R1 0x5429E585D93F0004 = "Moonlight Bloom"; R2 0x5429E50C59040156 = "Adventurer's
  Pants" (raw-dump-verified inline); R4 0x5429E50C590A01A2 = "Wooden Chassis"; R3 = unnamed
  (entry adjacent to R2, +35B).
- A ~9-group cluster @101,673k-101,679k holds 8-13 [guid][TypeId] pairs per row (template-like
  lists; ALL groups share 59040156/5907017C/590A01A2 + 0x5429E44AA9AA0326 + a five-piece
  0x5429E92B_1AFA/1B17/1B2D/1B4C/1B6F set). Name coverage partial; ±1 alignment variance makes
  individual names UNRELIABLE beyond the raw-verified ones.

CORRECTION (honesty): the W7 phrase "AppearanceIDs = THE RACE CARRIER / the whole body gap" is
OVERSTATED. The named records are ITEM/COSMETIC appearance entries (pants/bloom/chassis), each
race/gender-resolved via sub_6202650 at table 0x244FC238C1D3A8B5 (the sub_5FD4F30 decal/scale
path). Pushing per-character records fixes GEAR fidelity (we replay the captured default
character's four - a real per-character bug), but it does NOT set the base body.
THE BASE BODY REMAINS the W1 chain: ord-4 SharedAppearanceInfoId (E90A16 default preset) ->
embedded RaceGenderAppearanceMap -> (mirror Gender comp+0x782, mirror Race comp+0x783) -> MeshSet.
W6 proves our BCI Race/Gender wire bytes land + are consumed yet the MIRROR never re-seeded ->
the open question is INSTANCE (did the write hit the pawn's bound CharacterInfoComponent at
pawn+0x7C8?) vs ORDERING (component constructed BEFORE the props applied?). The equipment-swap
probe discriminates live; IDA initial-state ordering is the offline route (W7d).
W6b discriminator UNCHANGED (VekF MeshSet line) + the swap probe promoted to PRIMARY.

## W7d - FACTORY/SEED CONTEXT + MAP GEOMETRY (2026-12-12, IDA d087d6ec)

- sub_61D8260(mapRecord, out, GENDER, RACE) = FIXED-SLOT switch, NOT a keyed map:
  gender 0 slots 67/68(deflt),71,75,79,83,87,91,95,99 (race 1..6..7..3..2..4..5..8? - slot
  order 1,6,7,3,2,4,5,8), gender 1 = +2 each (69/70 default), race-out-of-range -> default.
  Each slot = 2x OWORD (32B). THE MAP COVERS ALL RACES x GENDERS -> mirror (2,1) resolves the
  VekF def from the SAME default preset record. Mirror (0,0) -> race 0 -> DEFAULT slot = KaeM.
- dbc confirmation: records VekF -> /Game/Characters/PC/Base_Mesh/Female/VEK/
  SK_VEK_F_Decimated_A_0; KaeM (sec 277) -> AnimBP; RaceGenderAppearance_* chain records exist
  (string-chain form).
- Factory caller sub_5F0E550 (iterated design table 0xB93D5E4BADCBD1A at record+488 stride 32;
  per entry sub_5F1BD50(owner,0,rec+64) + sub_5F1B890(owner,entry); at end sets owner+1153=1 +
  vtbl+2112 when counters +1296==+1340) runs through 2 tiny exec thunks (sub_5F1B510/
  sub_5F1B6E0 pass (obj+24)) referenced ONLY from data blobs @0xb7dc6b8/@0xcd7c640/@0xde06844
  (exec-thunk tables, no names) = UFUNCTION/lifecycle entry, no direct code caller.
- THE FACTORY READS THE CHARACTERINFO'S OWN +0x150/151 (same offsets as UCharacterInfo) - i.e.
  it seeds mirror <- "the resolved CharacterInfo", replicated OR class-default. W6 shows the
  resolved instance had 0/0 at seed time despite our consumed wire bytes. OPEN: INSTANCE
  (design-iterator created its OWN CharacterInfo; pawn+0x7C8 != our block target) vs ORDERING.
- DISCRIMINATOR (live, ONE batch): after world entry, EQUIPMENT/HELD-ITEM SWAP -> runs the
  reseed virtual sub_5FD8F00 which re-reads pawn+0x7C8 -> +0x150/151 and repaints. Body flips
  to Vek = our write IS on the bound instance (pure ORDERING problem -> fix = beat construction).
  No flip = INSTANCE mismatch (fix = redirect the identity writes to the pawn's component-path
  object - compare our pInit registration with what sub_5F1BD50 resolves).

## W6b READOUT + W7e FACTORY LAW (2026-12-12, AOC.log + IDA 39315367)

W6b timeline (frames DON'T reset in this log format - use timestamps):
  :47:36 Title_Screen -> :48:10 Character_Lobby -> KaeM f52 / VekF f57 / RenM f58 @:48:12
  = LOBBY ROSTER PREVIEWS (B12 trap AGAIN - account has 3 chars, all races resolve fine there)
  -> :48:19 Browse game -> :48:20.113 Welcomed -> pawn PlayerPawn_C_2147478857 ch4 SerializeNewActor
  END :48:23.516; BCI (ObjectId 16777230, path ...PlayerPawn_C_2147478857.BaseCharacterInfo)
  REGISTER+LOAD+CreateReplicator :48:23.513-.517 (our identity writes = this window);
  "Character Appearance" RegisterNetGUID :48:27.822; FIRST IN-WORLD MeshSet RESOLVE = KaeM
  :48:28.181 (4.6 s AFTER the identity bytes were applied); appearance InternalLoadObject :48:28.530.
  => THE WIRE BYTES WERE PRESENT ON THE BOUND BCI PATH BEFORE THE BODY RESOLVED, YET KaeM.

W7e FACTORY sub_5F1B890 fully decompiled (session 39315367):
  - resolves DESIGN RECORD via cache slot a2={ptr0,key8/16,ver24}; sub_580D2F0 = design version,
    sub_5818460 = resolve; record+536 cached sub-record (ver @560); +72 = component class ref;
    sub_17740E0 = StaticConstructObject creates the appearance comp + a "MergedMesh_%s" comp
    (record+536+24 name), registers both (sub_3B706E0/3DF7430/3B703D0), sets comp+2108=1.
  - SEED: sub_5FFC8F0(comp, *(sub_5E93360(a2)+336)) @0x5f1bca6 and sub_5FF8D40(comp, +337)
    @0x5f1bcbd - sub_5E93360 = the SAME design-cache resolver -> THE MIRROR SEEDED FROM THE
    DESIGN-DATA CHARACTERINFO RECORD (a serialized UCharacterInfo: +0x150/151), NEVER from the
    replicated BCI instance. Iterator key = *(subsystem+16) -> table 0xB93D5E4BADCBD1A
    (section 76, 130 records; its data region holds design-id refs + [guid] bracket strings).
  - 22 code sites resolve table 0xB93D5E4BADCBD1A (0x59d8ee0...0x6ace4a2) - the archetype id is
    the shared currency; NOT PrimaryClassId-in-sec76 (0 hits - the 7 file hits are loot refs).
VERDICT: the in-world body = ARCHETYPE DESIGN RECORD (server-selected via the character data
that keys the definition subsystem), mirror = template bytes; our replicated identity bytes are
downstream-dead for the BODY (UI + held-item-reseed only). AppearanceIDs = gear (W7b).

W6c PROBE CONTRACT (R123BodyProbe mod SHIPPED to UE4SS/Mods 2026-12-12, enabled):
  run server 123 WITH the run-2 flags + TESTVEKMAGE; normal client launch (UE4SS injects).
  Read [R123BP] lines in the UE4SS log (and watch the view):
  Q1 D1 "BCI Race=.. Gender=.." -> expect 2/1 (proves bytes on the bound instance).
  Q2 CALL_SET_IDENTITY fires pawn:SetRace/SetGender(+70s after D1... = D1+~0s):
     BODY FLIPS / 'found for MeshSet: VekF' in AOC.log = mirror+mesh chain PROVEN working ->
     real fix = make the client re-seed after our wire (or ride the archetype record).
  Q3 D2 at +60s after manual EQUIP SWAP (swap now if prompt printed) - held-item reseed check.
  Error texts print once (ERR(key)). If client dies after "R123BP loaded": rename enabled.txt.

## W6c PROBE POST-MORTEM + W7f RPC LAW (2026-12-12)

W6c outcome: R123BodyProbe armed (SENTINEL appearance_comps=6 stable 1-5, RELEASED) but the GT
worker NEVER FIRED: HookEngineTick = 0 in UE4SS-settings.ini (line 233) - LoopInGameThreadWithDelay
is registered-but-dead without it. THE SETTING IS 0 BY HISTORY: R111K's GT worker AV'd the client
twice (UE4SS+0xB0C10E, deterministic, i3/i6) -> the setting was turned off and the probe program
abandoned. MOD DISABLED (enabled.txt.disabled-gt-av-risk, mods.txt : 0). NO FURTHER GT-LUA PROBES
ON THIS FORK - Lua reflection is a dead end for VALUES (GT = AV, async = property-error).

W7f NEW FACTS (IDA c871b12a + Nov-24 ObjectDump):
- Pawn slot LIVE-CONFIRMED: BaseCharacter:CharacterInformationComponent [o: 7C8] ObjectProperty.
  CharacterInfo live: Guid 0x118, CharacterType(Enum) 0x128, Name 0x130, CreatureOwnerName 0x140,
  Race 0x150, Gender 0x151 (all EnumProperty/Str). PlayerCharacter:bCharacterInfoDirty @0x2E10
  (un-traced; raw-displacement search inconclusive).
- THE GENUINE RACE-CHANGE FLOW EXISTS AS RPCs: strings SetRace @0xb229830, ServerSetRace
  @0xb6bfb18/@0xb6c0130, ServerSetGender @0xb702c78, ServerSetGender_Validate @0xb71b110.
  SetRace native = sub_6B61A30 (writes CharacterInfo byte + vtbl+4072 appearance sync), single
  code caller = its exec wrapper sub_6C490C0 (pushes pawn+7400 comp); the wrapper +
  ServerSet* are ProcessEvent-bound (data-only xrefs = UFunction registration blobs).
  => A genuine race change = server executes SetRace server-side: byte write AND a server-side
  appearance re-sync (vtbl+4072) whose replicated output (appearance-component state) is what
  the CLIENT consumes. BYTE-ONLY replication (us) is BY DESIGN insufficient - explains W6+W6b.
- Reseed virtual sub_5FD8F00: only code caller = wrapper sub_65BD340 (vtable-only, no static
  callers; role gate sub_56F0E70(owner): ENetRole 3 = AutonomousProxy passes for local player).
  The :29.157 EEquipSlotFRepHeldItemAppearanceMap consume did NOT re-resolve MeshSets -> that
  data path does not reach the reseed for body purposes.
- AoCRecordConstants:PlayerRaceGenderAppearanceDefaultId [o:890 StructProperty(FGuid)] LIVE -
  the client constant holding the default player appearance id (presumably E90A16B9004E).
- Sub-6642xxx pattern: design-archetype resolvers read a u64 key at OWNER+904 (0x388) ->
  sub_5F04740(=table 0xB93D5E4BADCBD1A lookup). Iterator thunk sub_5F1B510 = 'add rcx,18h; jmp'
  = this-adjust thunk (impl object at receiver+0x18).

W7g (NEXT, OFFLINE): ServerSetRace -> SetRace -> vtbl+4072 TARGET: enumerate WHICH replicated
appearance-component fields mutate in the server-side sync (SharedAppearanceInfoId? AppearanceIDs?
morph? decal list?) -> THAT replication = the wire-emittable body-change lever -> W8 emits it for
non-default races (gate; bard/default byte-identical). Fallback theory to falsify: race is
creator-only + world pawns get archetype from CharacterType/CDO (then TESTVEKMAGE body requires
the creation-time design record and the wire lever is the pInit/creation flow, not in-world).

## W7g - THE FULL BODY LAW (2026-12-12, IDA c871b12a; supersedes the W7f "re-sync" framing)

THE CLIENT BODY FUNCTION: repaint sub_5FE9BB0(comp) = keyBuilder sub_5FE6AC0 -> resolve
- keyBuilder: sharedRec = designResolve(0x30FB117541C5ABD [dbc SEC 16 - 23 records], comp+0x4E0
  SharedAppearanceInfoId [NET - our ord-4]); mapRec = sharedRec+456/464 (cached +448) [SEC 243 -
  28 records, typeHash 0x23C75FB2DCB21FEE]; rec = sub_61D8260(mapRec, comp+0x782 gender,
  comp+0x783 race) fixed slots. Miss logs "failed to find a SharedAppearanceInfo record from
  Guid: %lld" / "failed to find a RaceGenderAppearance record" (our W6b run = clean hits).
- RESULT REFERENCE stored at comp+1680 = 0x690 == CharacterAppearanceComponent:
  CharacterCustomization [o: 690 STRUCTPROPERTY, NET] (live dump). vtbl+1672 = its writer.
  repaint: resolve -> store(+1680) -> vtbl+1672 -> rebuild sub_5FF9160 with comp+0x4E0 block.

THE SERVER APPLIES THE BODY VIA THAT SAME SLOT: APlayerCharacter::LoadCharacter = sub_6C266A0
(pawn, PC) [a2 = PC; LoadedCharacterData live @0x1500 = a2+5376; NOT a UFunction (no FName)]
called ONLY from sub_5EE1970 = AAoCGameModeBase::AoCSpawnDefaultPawnAtTransform_Implementation
(server). It: BCI(+0x7C8) guid write (sub_6B5F3F0) + Race/Gender virtuals vtbl+3168/3176 from
bytes LoadedCharacterData+5520/5521 (= BCI +0x150/151 replicated, getters sub_6B44560/6B41190
READ EXACTLY those); CombatInfo(+0x7D0) +400/+456 class-record blocks from bytes +5522/5523 via
byte->56B TMap sub_642... (sub_6452890, subsystem+336) = PrimaryClassId [o:190=+400]/Secondary;
appearance comp pawn+7400 (0x1CE8): **vtbl+1672(LoadedCharacterData+0x130)** = the RESOLVED
RACEGENDERAPEARANCERECORD REFERENCE from the server's character blob -> stored into the NET
CharacterCustomization property = the replicated body lever. Fallback path in LoadCharacter
resolves PrimaryClassId in table 0x2B2122875FCEE9FA; miss/default = sub_5DA2C30 stamps
TypeId 0x2B2122875FCEE9FA (the "default appearance" type).

MIRROR FROZEN LOCALLY (why W6/W6b failed): setter gate sub_56F0EC0(owner,1) = role {1 Auth,
2 Sim, 0 None} REJECTS AutonomousProxy(3); reseed UpdateHeldItemAppearances sub_5FD8F00 does
push getters->SetGender/SetRace but the setter drops on role 3. Factory (sub_5F1B890 via
iterator sub_5F0E550, struct {flag,weakref@+4,archetypeKey@+0x10}) seeds the mirror at
role-0 construction from the ARCHETYPE design record (table 0xB93D5E4BADCBD1A = SEC 76, 130
recs, Race@+0x150 Gender@+0x151) keyed by the NATIVE slot pawn+0x388 - NO UPROPERTY at 0x300-
0x420 on BaseCharacter/PlayerCharacter (live dump) - class CDO default = KaeM for every pawn.
Spawn class = ONE BP PlayerPawn for everyone (SpawnEmitters; GameMode+936) - class lever DEAD.

THE WIRE LEVER = the record reference inside the replicated CharacterCustomization struct =
THE M1 FIRST-PRES SLOT (model: PresetGuid ord 6; genuine boonthug rode pres 0 = template
default - consistent!). Channel live-proven (r104d generative morph, beard). Bard/default
byte-identical: pres 0 preserved. AppearanceStoreMapper ALREADY reads json 'presetGuid'
(0-skip). RaceGenderAppearanceRecords = dbc SEC 244 (typeHash 0x4895EF6DE5B8ACEE, 22 recs;
each embeds a meshset id - KaeM 0x625988E45679 @+21715 area, VekF 0x62BB11D156BD @+19107);
ids are 48-bit LE, WIRE = id<<16. Presets (sec16) fixture 0x5429E4D3D50D / v31 0x5429E4D51CE6
BOTH FOUND in sec16 (+200/+416) alongside ~20 more (0x5429E4DE51B1 @+632...).

W8 (build): offline-join sec244 records -> (race,gender) (decode the ~1320B record: head id +
2 sub ids + embedded meshset id; join names via meshset KaeM/VekF anchors), then put the
Vek(+gender) record id (<<16) into TESTVEKMAGE store presetGuid; batch run W6d: expect
in-world "found for MeshSet: { Name: VekF }" + visible body change, error profile = baseline;
discriminator fallback (same session): ord-4 per (race,gender) via the ALREADY-WIRED
RaceGenderOrd4 table + ApplyOrd4Policy (OVERRIDE > table > constant).

### W8a MAP-TABLE DECODE (same session) - the fixture map's real slot values

Chain: sec16 preset (@+16 = its map id) -> sec243 map record (stride 384: 17 entries x 20B
at +27 = [u64 RGA-id48][u8 04][11B tail], trailer self-id @+367) -> sec242 RGA definitions
(typeHash 0x55A077F5C133D504, 45 recs stride 177; cross-linked) -> meshsets sec277.
Slot order (W7e sub_61D8260 offsets 67/69/71/73... = gender0 even / gender1 odd, races in
order [def(Kaelar0), 1 Vae, 6 Dun, 7 Nik, 3 Ren, 2 VEK, 4 Emp, 5 Pyr, 8 Tul]):
fixture map 0x61AF485F567A (boonthug preset 0x5429E4D3D50D @+16):
 e0 KaeM 62BB01475682 | e1 KaeF 62B1A6C956B1 | e2 VaeM 62BB10A856B5 | e3 VaeF 62B19EF25686
 e4 DunM 62BB06AA5691 | e5 DunF 62B1A8ED56BB | e6 NikM 62BB0DE656A9 | e7 NikF 62B1A23E5698
 e8 Ren? 5429E5A50AFD0007 (special!) | e9 Ren? 62386AD55678
 e10 VEK-M 62BB12A256C1  e11 VEK-F 62B1A4BF56A8   <-- W8 candidate ids (stored RAW - see W8b)
 e12 EmpM 62BB0947569B | e13 EmpF 62A9B57F5678 | e14 PyrM 62F611EF5679 | e15 PyrF 0
 e16 Tul 0.  v31-pawn map 0x636938AC5678 = ALL 17 slots = 636938B35679 (single-body map).
Wire-form law: same design-id domain as ord-4: 48-bit LE << 16. VekM = 0x62BB12A256C10000,
VekF = 0x62B1A4BF56A80000.
(CORRECTED BY W8b BELOW - the <<16 reading was an artifact of the 5429-family ids.)

### W8b BODY PRESET SLOT SHIPPED (2026-12-12, same day) - AOC_PRESET_OVERRIDE + THE SHIFT CORRECTION

1. THE WIDTH QUESTION (settled): FCharacterCustomizationSaveData member 0 (SDK GameSystemsPlugin
   _structs.hpp:11967) = `int64 PresetGuid; // 0x0008(0x0008)` - a 64-bit DESIGN ID (name lies;
   same family as EyeColor/EyeShape/HeadHair), NOT an FGuid. WritePresU64's 64-bit shape correct.
2. THE SHIFT CORRECTION (byte-level dbc read): sec243 map rec (fixture 0x61AF485F567A) trailer
   self-id stored = 0x000061AF485F567A and slot 11 = 0x000062B1A4BF56A8 - the map holds the FULL
   u64 RAW. The 5429-family preset id at 0xb25b38 is stored 0x5429E4D3D50D0000 = the low 16 bits
   are genuinely ZERO in that family, not a shift. THE RULE: the wire u64 = the stored u64
   ITSELF. EyeColor's live-verified struct value 0x627151A35678 (raw 0x62-family, pres 1) is the
   independent proof: presence-bit + 64b raw of the same family rides exactly this way.
   => VekF body value = 0x62B1A4BF56A8 (slot 11), VekM = 0x62BB12A256C1 (slot 10). NO <<16.
3. STORE FACT: TESTVEKMAGE (Characters.id 7) CustomizationJson = race "Vek", gender "Female",
   presetGuid "0" (ALL rows ride '0' = mapper 0-skip = pres 0 = byte-identical baseline today).
   nerdkiller = Nikua/Female, FemaleVekMage = Vek/Female - the override knob is GLOBAL per host
   boot (one boot = one character's confirmation run), not per-row.
4. SHIPPED (stamp r124): CLI knob AOC_PRESET_OVERRIDE (hex u64, CLI>env>default; assign-on-every-
   build reset) -> AppearanceChainEmitter.PresetOverride -> ApplyOrd4Policy now ALSO writes
   c.PresetGuid (OVERRIDE > store-json; applies to store AND json-less default models) + a
   [Sequencer] PRESET: ... truth line per spawn. Writer already rides WritePresU64 FIRST in the
   struct: header grows [pres 0] 1b -> [pres 1][u64] 65b (net +64), remainder bit-identical,
   round-trips through ReadStructValue (Ord4PolicyTests x4 new: baseline-pres0, override-beats-
   json, json-less-model, +64/rest-identical/round-trip). Gate unset = zero wire change.
5. W6d RUN (USER): `dotnet run --project src/Aoc.Server -- AOC_PRESET_OVERRIDE 62B1A4BF56A8`
   boot stamp r124, play TESTVEKMAGE. EXPECTED: in-world `found for MeshSet: { Name: VekF }` +
   visible Vek body; error profile = baseline. FAILURE MODES: (a) BunchIsError/Cmd=8 desync =
   the presence-form is rejected (r104 law risk) -> knob unset restores baseline, fall to ord-4
   bisect (AOC_ORD4_OVERRIDE over the other 20 sec16 presets); (b) clean wire but KaeM remains =
   the repaint reads the slot only at a trigger we do not cause -> note whether any 'failed to
   find a RaceGenderAppearance record' appears (it would PROVE the slot was read).

## W9 - THE REAL BODY LAW: @0x560 RaceGenderAppearanceId (2026-12-12, IDA 84bbc827 + v31 dump; SUPERSEDES the W7g/W8b "preset slot" reading)

W6d LIVE RESULT (r124): TESTVEKMAGE + AOC_PRESET_OVERRIDE 62B1A4BF56A8 -> the value LANDED
([Sequencer] PRESET line, AddPropertyCmd CharacterCustomization frame 673, error profile = baseline
18 lines, BitsLeft 513/521/545 = known residuals) but the body stayed KaeM - and the DECISIVE
TIMING: in-world MeshSet build at frame 670 (00:44:00.921, DecalScale KaeM), struct write consumed
frame 673 (00:44:01.296) = the r107o stale-paint pattern AGAIN. Baseline logs (AOC-run1/2, 12-11)
show the IDENTICAL build-before-write ordering => the channel is intact; the slot is the problem.

IDA (fresh session 84bbc827, Dec-9 build):
1. keyBuilder sub_5FE6AC0: reads ONLY comp+1248 (0x4E0 SharedAppearanceInfoId) -> sec16 record ->
   embedded map (+448 cached, +472 version) -> sub_61D8260(map, comp+1922 gender, comp+1923 race).
   NO @0x690 read, NO @0x560 read.
2. repaint sub_5FE9BB0: sub_5FE4580 (which = the SAME keyBuilder chain -> map slot) -> if record:
   sub_642E650(comp+1680) STORES it INTO @0x690 + vtbl+1672 (slot holds 0x5FF7E70, the
   apply-customization virtual) -> sub_5FF9160 rebuild. @0x690 is the OUTPUT. (W8b premise
   REFUTED: PresetGuid-in does nothing; the genuine v31 pawn's PresetGuid = 0 with a real body.)
3. THE REAL @0x560 CONSUMERS: the in-world 'found for MeshSet' producer sub_5FD4F30 (called by the
   build virtual vtbl+0x660 = sub_5FF9CF0) embeds 0x55A077F5C133D504 (SEC 242 = RGA defs) +
   sub_61D99C0/sub_580D810 design resolve; and the OnRep_AppearanceIDs handler (trampoline
   0x4FA5E20 -> body vtbl+0x570; v48/v49 live-proven RUNNING in our client, gate PASSES) calls
   vtbl+0x690 = sub_5FD3290 = FULL REFRESH: resolve sec242 BY [comp+0x560] -> skin set object ->
   5 fixed-part dispatches + mergeable-mesh loop (the BODY parts).
4. THE V31 GENUINE DUMP (Debugging/output/Appearance/Replay/Character Appearance Component.txt):
   @0x560 = {Guid = 0x62598D32567E, TypeId = 0x55A077F5C133D504} on the REAL server's pawn (the
   default-race character => likely the component CDO default; a Vek character's server would
   overwrite it per-character and the NEW value would replicate as initial state). @0x4E0 =
   0x5429E4D51CE60000 (= our constant = also the CDO default - explains why our late writes never
   changed anything: identical to defaults anyway).
5. ORDINAL 6 PINNED: the live-verified morph chain writes ord-4 (SharedAppearanceInfoId 0x4E0) and
   ord-7 (CharacterCustomization 0x690); the live dump shows EXACTLY two properties between them:
   CharacterCreatorSubsystem 0x528 (ord-5, always wire-skipped = null default) and
   RaceGenderAppearanceId 0x560 => ord-6. Wire form = same FDesignDataObjectRef serializer as
   ord-4: raw 64-bit guid (TypeId RepSkip).

SHIPPED (stamp r125, default OFF): model field AppearanceCustomization.RaceGenderAppearanceGuid ->
MorphBlockSynthesizer.Build emits [SIP 6][u64] between the ord-4 guid and ord-7; Parse consumes it
(case 6); CLI knob AOC_RGA_REF (hex) -> AppearanceChainEmitter.RgaOverride -> ApplyOrd4Policy
(+ [Sequencer] RGA truth line). VekF = 0x62B1A4BF56A8 (fixture map slot 11), VekM = 0x62BB12A256C1
(slot 10) - the map slot IS the sec242 record id. Unset = no ord-6 = byte-identical (arbiter tests
unmodified green).

W6e RUN (USER): boot `AOC_RGA_REF 62B1A4BF56A8` (stamp r125, REBUILD FIRST), play TESTVEKMAGE.
The ord-6 lands with the morph block (~frame 673, post-build); the CH19 TAIL equip delta
(AppearanceIDs write, chSeq 959-983) fires the OnRep_AppearanceIDs -> refresh -> sec242 resolve of
the NEW @0x560 -> body parts. PASS = a 'found for MeshSet: { Name: VekF' line AFTER the equip
delta (or a visible re-skin) + zero new errors. FAILURE SEMANTICS: (a) 'failed to get skin set for
adding skin appearance IDs' = @0x560 written but the id not in sec242 (wrong map/domain - offline
join fix); (b) BunchIsError = ord-6 width/framing wrong (offline: re-derive from the walker);
(c) clean, VekF log appears, no visual change = the late refresh repaints parts only - the next
offline question = the EARLY channel (ord-6 pre-build), NOT another blind run; (d) clean, no new
log at all = the equip delta did NOT fire the refresh - offline trigger-chain dig (v49 vs live).

## W10 - THE WIRE FIELD-SPACE IS EXHAUSTED; THE LEVERS ARE ONREP/REPINT (2026-12-13, r125/W6e post-mortem; IDA dba19ff0 + v45 field dump; SUPERSEDES the W9 "ord-6 pinned" §5)

W6e LIVE VERDICT (r125 run): `AOC_RGA_REF 62B1A4BF56A8` -> frame 639 trio
`ReceiveProperties_r: Failed to receive property, BunchIsError - Property=SharedAppearanceInfoId,
Parent=3, Cmd=7, ReadHandle=6` / `RepLayout->ReceiveProperties FAILED: CharacterAppearanceComponent`
/ `UActorChannel::ProcessBunch ... Closing connection` -> ConnectionLost. Gate OFF = baseline intact.

THE CORRECTED LIVE CMD TABLE (the W9 §5 sandwich was wrong - SharedAppearanceInfoId is a
THREE-MEMBER struct occupying THREE walk visits, so nothing sits between 4 and 7):
- visit 1 bReplicates (bool), 2 bIsActive (bool), 3 AppearanceIDs (fast-array parent),
- visit 4 = SAII.**Guid** (0x102 = raw u64 - THE LIVE-PROVEN ord-4, always was SAII),
- visit 5 = SAII.TypeId (0x102 u64), visit 6 = SAII.**Name** (0x107 = FName-typed, VARIABLE
  width - the r125 victim: a raw u64 there desynced the variable-width reader -> bunch error;
  the error's Property field named SAII because the walk was mid-SAII when the flag tripped),
- visit 7 = CharacterCustomization (0x202 struct-bulk = our morph), 8 = bForceHideHeldItems.
- **RaceGenderAppearanceId (@0x560) has NO wire cmd - it is NOT replicated** (SDK: no Net flag;
  the table has no room). The SaveData's Race/Gender/Class = **RepSkip** (the M1 tiling law
  already said "NEVER on the wire"). CCS @0x528 = ObjectProperty, not replicated either.
  => THE BODY IS NOT A PROPERTY WRITE. W9's CONSUMER half stands (@0x560/@0x4E0+mirror drive
  the build) - the INPUT must come from the client-side chain, via an OnRep.

THE ONREP CHAINS (located via the cooked [name|func] script-table pairs; IDA dba19ff0):
- OnRep_SharedAppearanceInfo = sub_474E330 -> vtbl+1376 = **sub_5FF2F10**: gate sub_56F0E70
  (roles {3 Autonomous, 0 None}) sets comp+0x200 flag; copies the 64-byte @0x4E0 struct;
  calls **sub_5FF9160** = THE REBUILD: gate sub_56F0EC0(owner, allowNone=0) = roles **{1,2}**
  (our live pawns log **Role:1 = PASSES**), design table 0x30FB117541C5ABD lookup by SAII guid
  -> record cache (map +448/472) -> **sub_61D8260(map, comp+0x782 gender, comp+0x783 race)** =
  THE MIRROR BYTES -> slot record meshset (+184) -> merge TMap + sub_5F54A00 appearance-asset
  build -> comp+1360. (Same mirror reads as keyBuilder; rebuild = a fresh paint from current
  inputs.)
- THE INITIAL-STATE LAW explains W6d/r124 inertness AND W6's KaeM: initial bunch property writes
  apply SILENTLY (no OnRep); every W-run wrote SAII = CDO-identical value in the initial stream
  = nothing fired. A DELTA with a CHANGED value DOES fire. The chSeq-983 equip delta (live-proven,
  v49 ran OnRep_AppearanceIDs end-to-end) is the existence proof that component DELTA notifications
  work in our sessions.
- SetRace (sub_5FFC8F0) mirror writer: gate sub_56F0EC0(owner, allowNone=**1**) = roles {1,2,0} -
  **our role-1 pawn PASSES**; the earlier "AutonomousProxy rejected" reading (W7g) was about
  role-3 semantics - the live sessions log Role:1, so the setter is NOT dead in our client.
- ServerSetRace = AAoCPlayerController UFUNCTION; exec wrapper sub_6C490C0 calls pawn-level
  sub_6B61A30 (BCI byte) + comp SetRace UNGATED. FIELD-CACHE HANDLE = **902** from the v45
  RUNTIME field dump (Debugging/output/v45_field_space_map.txt, node start=98 = the
  AAoCPlayerController segment; siblings ServerSetAppearancePreset=848, ServerSetGender=867;
  ABaseCharacter::ServerSetGender=180 node start=84). ECharacterRace: Kaelar=0, Vaelune=1,
  **Vek=2**, Renkai=3, Empyrean=4, Pyrai=5, Dunir=6, Nikua=7, Tulnar=8 (u8 underlying; RPC param
  = 8 raw bits).

SHIPPED r126 (rollback) + r127 (probes, both DEFAULT OFF; suite 796/0/5 + DocTests 9/9):
- DELETED: MorphBlockSynthesizer ord-6 record + AppearanceCustomization.RaceGenderAppearanceGuid
  + AppearanceChainEmitter.RgaOverride + AOC_RGA_REF; Parse now THROWS on ord 6 (W10 pins in
  Ord4PolicyTests). Baseline = pre-r125 bits.
- AOC_W10_SAI2_DELTA <hex>: ComponentChainEmitter.WriteAppearanceSai2Block appended to the ch19
  component window (220-bit block: header + [flag0][SIP4][u64][SIP0]) - a CHANGED SAII value =
  real delta = OnRep_SharedAppearanceInfo -> rebuild (mirror-driven). Doubles as the
  rebuild-chain PROOF: the rebuild re-logs 'found for MeshSet: {...}' (the W6 discriminator).
- AOC_W10_RACE_RPC <0..9>: one reliable ch3 bunch after the post-init windows carrying
  ServerSetRace (h902) via the canonical WriteRpcBlock envelope (r36 bit-sharing law;
  W10BodyProbeTests pins handle/value/tiling).

W6f RUN (USER, ONE batched run) - boot `AOC_W10_RACE_RPC 2 AOC_W10_SAI2_DELTA 5429E4D3D50D0000`
(stamp **r127** - REBUILD + host restart per the stale-host law), play TESTVEKMAGE.
PASS = post-sequence 'found for MeshSet: { Name: VekF }' (rebuild with a Vek slot) and/or a
visible Vek(-ish) repaint; the SAI2 block alone proves the OnRep->rebuild chain (log line repeats,
body KaeM = still a win for the trigger). FAILURE SEMANTICS (pre-declared):
(a) duplicate 'found for MeshSet: KaeM' after the trigger, no race RPC effects = SAI2 delta
    fires the rebuild but ServerSetRace was echoed/rejected (direction check) - next offline dig =
    the UHT stub direction branch; body input then = the resed-setter route or a Client*-family
    equivalent.
(b) connection close at the SAI2 bunch = the delta-bunch framing for the appearance component is
    wrong at this position (offline: re-derive from the 972-983 topology roles).
(c) connection close at the race-RPC bunch = h902 invalid in the ch3 space (re-pin from a v45-
    class run dump) or the [0][1] envelope rejects Server*-flagged functions.
(d) all clean, ZERO duplicate MeshSet lines = the OnRep never fired = the value wasn't treated as
    a delta (compare @0x4E0 after entry via the next dump opportunity) - NOT another blind run.

## S1 BODY-ASSEMBLY MAP (offline IDA session 2026-12-13, session 781f1035, live Dec-9 build)
1. MIRROR WRITERS (appearance comp bytes @0x783 race / @0x782 gender) — the COMPLETE set
   (immediate-scan +0x782/+0x783 across .text; the few foreign hits are reflection binders):
   - SetRace  sub_5FFC8F0: same-value=log; gate sub_56F0EC0(owner,1)=roles{1,2,0}; write +1923; repaint sub_5FE9BB0.
   - SetGender sub_5FF8D40: identical shape, +1922. (SetGender callers ∩ SetRace callers = 4 pair-sites:
     sub_5F1B890, sub_5FD8F00, sub_6036E20, sub_6037DD0.)
2. CONSTRUCTION SEED (the live proof of the base-body-seed law): async warmup sub_5F0E550
   (thunks sub_5F1B510/sub_5F1B6E0) -> provider(sub_61D99C0).FindRow(typeId=0xB93D5E4BADCBD1A=UCharacterInfo,
   key u64 = task+16) -> record race-slot arrays (32B entries +0x1E8; 536B-stride arrays @+0xC0/+0xD0)
   -> factory sub_5F1B890: SCO sub_17740E0 creates "MergedMesh_%s" + mesh comp; seeds
   SetRace(slot+0x150)/SetGender(slot+0x151); flags comp+2108=1; id block slot+64 handed to comp (sub_3EA9C00).
3. RUNTIME SYNC: sub_5FD8F00 (via net hook sub_65BD340: sync -> comp+2108 == sub_56F0E70(owner,0)? -> rebuild
   sub_65C6B20) reads owner+0x7C8 getters sub_6B41190(gender)/sub_6B44560(race) = *(u8*)(inst+0x150/0x151)
   and drives BOTH setters. owner+0x7C8 = BaseCharacter:CharacterInformationComponent (live dump name;
   ObjectProperty typed CharacterInfo, ExportObject/InstancedReference, NOT itself Net).
4. PROVIDER = two-level hash map typeHash -> {u64 key -> row} (sub_580D810 -> sub_580DDC0). Consumers read
   the key from context+0x388 (APawn+0x388 == PlayerState pointer! key domain = POINTER, not design-id).
5. LIVE-BUILD NEGATIVE: UCharacterInfo has NO OnRep_Race/OnRep_Gender functions (live dump: only
   OnRep_ServerId; PlayerInfo adds OnRep_SportFishingData). SDK's OnRep_Race/Gender = stale. Late wire
   writes to Race/Gender therefore have NO notify consumer; only construction reads the bytes.
6. UPlayerInfo final : public UCharacterInfo (SDK) - the BCI wire object IS a UCharacterInfo instance.
   Live layout: CharacterGuid@0x118 (4 leaf handles 3..6), CharacterType@0x128 (=handle 7), CharacterName@0x130
   (=8), CreatureOwnerName@0x140 (=9, B8-death-anchored), Race@0x150 (=10), Gender@0x151 (=11) - consecutive-
   scalar derivation holds; W6b SURVIVED writing 10/11 => both are VALID replicated handles in the live build.
7. GENUINE-STREAM FACTS (v45/v33 traces = real-server runs): the full real pawn manifest loads
   PlayerInfo(.BaseCharacterInfo), PlayerCombatInfo(.CombatInfo), Stats/Ability/Alignment/OwnerInfo,
   3x ItemStorage, CharacterAppearanceComponent(.Character), CharacterSecondaryInfo(.InteractInfo).
   Real KaeM stream writes ONLY {Guid,Guid,Guid,Guid,Name,Breathing} into BCI = SPARSE-DEFAULT semantics:
   race/gender ABSENT for KaeM != absent-for-all. NO character-design asset path ever appears on the
   genuine player path (NPC race assets DO ride paths: /Game/DesignAssets/Population/NPC/PCRaces/...).
8. PRIMARYCLASSID 0x62CEC20F5679 = 7 occurrences in CacheDB.dbc: x5 in SEC25 (typeHash
   0x7B15E94E64DC37E7, 25 flat pair-rows, maps id -> SEC44 (0x2B2122875FCEE9FA, 16 rows)); x1 sec10
   (6424 rows), x1 sec44. Sec25 = the 25-row archetype/class-display space; sec76 (type 0xB93D5E4BADCBD1A,
   130) is keyed-form with its OWN 9B marker 62-A4-1F-D0-C0-55-26-75-63 + 32-hex FGuids + 0x5429E5..
   (SAII-space) ids - correct keyed parse still OPEN (range semantics unclear: crafting strings bleed in).
REMAINING UNKNOWN (the only one): the producer of the warmup task's key + whether FindRow returns the
REPLICATED PlayerInfo instance (registered at net-bind, key = owner/PS pointer) or a dbc design row.
If instance -> W6b's values DID reach +0x150/151 and the failure was ORDER (warmup consumed before the
ch3-route write was bound) -> fix = write race/gender INSIDE the ch19 window ahead of component init.
If dbc row -> the lever is the row KEY itself and it must arrive on the wire somewhere (sec25/PrimaryClassId
family) -> enumerate sec25->sec44. ANSWERABLE with ONE instrumented log-BP session (x64dbg): entries
sub_5F0E550 (dump task+0/+4/+16 + resolved row), sub_5F1B890 (dump slot ptr + bytes 0x150/0x151),
sub_5FD8F00 (dump owner, *(owner+0x7C8), +0x150/151), and provider-Add (locate via xrefs of sub_580DDC0
sibling near +0x580D...).

## S2 REBUILD LAW (same IDA session, 2026-12-13)
sub_5FF2F10 (OnRep_SharedAppearanceInfo): gate E70(owner,1)=roles{3,0} sets comp+512 (cosmetic flag ONLY),
then ALWAYS calls rebuild sub_5FF9160(comp, copy64(comp+0x4E0)).
sub_5FF9160: gate EC0(owner,0)=roles{1,2} (passes at Role:1) -> provider.FindRow(type 0x30FB117541C5ABD
= SHARED-APPEARANCE PRESET TABLE, new SAII guid) -> row -> row+448 resolved slot-map ->
sub_61D8260(map, comp+0x782 gender, comp+0x783 race) = FIXED-SLOT SWITCH: gender 0/1 x race 1..8
(slot idx 67..101; race 0 or gender>1 -> default 67) -> slot+184 = MeshSet ref -> sub_5F54A00 asset
build -> comp+1360. THE SLOT COUNT IS 16+PER PRESET ROW.
=> LAW: a preset row contains mesh slots for ALL race x gender combos. THE PRESET GUID CANNOT SELECT
RACE - ONLY THE MIRROR BYTES (@0x782/0x783) PICK THE SLOT. This explains W6d/W6e/SAII-preset inertness
completely and independently of the initial-state law.
W6b SECOND ROOT CAUSE: sub_6B44560/sub_6B41190 read owner+0x7C8 = BaseCharacter:CharacterInformationComponent
(ExportObject pawn-ARCHETYPE member, NEVER net-loaded - absent from the v45 genuine InternalLoadObject
manifest). Our BCI writes land on the NET BaseCharacterInfo (UPlayerInfo) - a DIFFERENT object. No code
path ferries net-PlayerInfo bytes into the instanced CharacterInformationComponent (grep: pair-setters
only via warmup/sync/creator callers).
GATE SEMANTICS: sub_56F0E70(owner,allowNone)= role==3 || (allowNone && role==0); sub_56F0EC0 =
role==1||role==2 (CONFIRMED this session) via sub_3B847B0 (role getter).

CONFIRMED BY FULL DECOMPILE (same session, after the S1/S2 sections above were first drafted):
- sub_5F0E550 body: v4 = *(task+16) u64 -> FindRow(0xB93D5E4BADCBD1A, v4) (r8=key at sub_580D810);
  weak owner pair at task+4 (GUObjectArray index) / task+8 (serial); FACTORY section gated on *task (flag
  byte @+0); resolved owner object receives built meshes into its +1176 array (count +1184); the factory
  arg2 = the 32B record entry {q0 weak-obj, q1, q2, u32@+24}; record race arrays = +192/+200 and
  +208/+216 (536B stride), 32B entry array +488/+496.
- sub_5FD8F00 IS the UpdateHeldItemAppearances-path function (embeds that literal FName string). Tail:
  v9 = *(comp+0xC8) (OWNER); gate sub_56F0E70(v9,1) -> vtbl+1680 + sub_5FD2F10; then SetGender(comp,
  sub_6B41190(v9)) and SetRace(comp, sub_6B44560(v9)). Getters CONFIRMED:
  sub_6B44560(a1) = *(u8*)(*(a1+0x7C8)+0x150); sub_6B41190(a1) = *(u8*)(*(a1+0x7C8)+0x151).
- NEW race-only writer sub_5FF3030(a1,a2): clears a1+5992/6004 actor array, writes byte a1+6027=a2,
  SetRace(*(a1+4704)+1176, a2), sub_5FEDE70(a1), sub_4F58910(a1+7072, a2). Field layout 4704/5992/6004/
  6027/7072 != appearance comp - creator/preview-style propagation, NOT on the net path.

## S3 SEC76 PARGE PARTIAL (2026-12-13) - THE "9B CONSTANT" IS AN ARTIFACT
sec76 = file off 0xF1B98E size 115690 count 130 (the section table itself: base 0x5C, 368 stride-32
entries [typeHash u64][off u64][size u64][count u32] - locatable by scanning for the UCharacterInfo
hash 0xB93D5E4BADCBD1A, unique hit at 0x9BC). FINDING: the "9B constant 62-A4-1F-D0-C0-55-26-75-63"
is NOT a constant - bytes 0..7 are the u64 0x752655C0D01FA462 (an id in the 0x62/0x75 design space,
neighbor typeHash in the section table) and the trailing 63 is the low byte of the NEXT field. The
id-junction 29 54 62 A4 occurs 4337x in sec76 = the section is a DENSE REFERENCE GRAPH (archetype
records containing id arrays), not 130 flat [id][payload] records; 59x 20-byte compact entries at the
head then payloads 192..10462 B. The "Humanoid_*" name family is NOT stored here (r52 law: no plain
ids/names). Blind grammar-fitting ABANDONED: the authoritative parser = the client dbc->provider
loader; the key domain question is answered directly by the S1D run instead. Warmup task producer
hunt CLOSED-STATIC-DEAD: thunks sub_5F1B510 (add rcx,18h; jmp sub_5F0E550) and sub_5F1B6E0 are
referenced ONLY via data table 0xB7DC6B8/6C0 (no code xrefs, no immediates) -> task construction goes
through an indirect async-task table; do not spend more IDA time before S1D results.
Tool: Debugging/dbc_sec76_parse.py (stats/dump/match <u64hex>; writes output/dbc/characterinfo_rows.json).

## S1D RUN CARD (SHIPPED 2026-12-13) - the ONE zero-keypress discriminator
Instrument: Debugging/x64_bp_setup_r128_bodykey.dd64 (9 log-BPs, all auto-`run`; addresses = module RVAs,
IDB base 0x0). Questions it decides on OUR stream (no gates, default r127 tree):
  Q1 the warmup FindRow key VALUE/domain (task+16)  - WARM + UCFIND lines
  Q2 who performs UCharacterInfo lookups            - UCFIND ret= (caller RVA)
  Q3 do the mirror/CI bytes ever move + does the delta path fire - SEEDRACE/SEEDG/SYNC*/REBUILD/ONREP

Setup (same drill as r111/r107n):
1. Default build = STAMP r128, NO env gates, NO CLI args (baseline: race/gender NOT emitted - KaeM
   defaults expected). REBUILD + RESTART THE HOST first (stale-host law; stamp line must read r128).
2. Start emulator + client as usual; attach x64dbg; at the entry breakpoint import the .dd64
   (Breakpoints tab -> right-click -> Import breakpoints). Verify all 9 enabled, module
   aocclient-win64-shipping.exe.
3. Run. Steam auto-login does the rest - ZERO keypresses needed. Play until the pawn is in-world and
   standing (world entry = all Q1-Q3 events must have fired by then; ~10s after camera).
4. x64dbg Log view -> save ALL lines as S1D-run.txt (TraceExecLogger). Quit client.
4b. RIDE-ALONG (S4, free with this run): AOC.log must show ZERO "Corrupt partial bunch" and ZERO
   "Received corrupted packet data" lines, and the storage trio must show the new 0-bit heads
   ("It only contained NetGUIDs ... NumBits Total: 0") still ending in "Completed Partial Bunch"
   (13338/15652/18694) + InternalLoadObject loaded ItemStorageComponent. If heads appear but chains
   never Complete, that falsifies 0-bit-initial acceptance -> revert to ceil8-declared heads with
   the 7-bit content shift (record which and why).

Expected baseline signature (KaeM/Male/Bard stream):
  S1D UCFIND  ret=0x5F0E... (warmup) + ret=0x5F04740-family (HUD) lines, keys = ?
  S1D WARM    key=<the value that decides everything>
  S1D SEEDRACE race=0 / S1D SEEDG gender=0  (mirror seeded from record defaults)
  S1D REBUILD comp=<ptr> guid=<our emitted SAII u64> g=0 r=0 (fires >=1x during appearance init)
  S1D ONREP   0..N lines (N>0 = the delta path DOES fire on our stream)

DECISION TABLE for the WARM/UCFIND key value:
  key == a heap pointer (~0x1_xxxxxxxx, matches SYNC comp/owner/ci-class addresses)
      -> key domain = POINTER (local registration). The record is fetched by object identity at
         net-bind; race selection = WHICH record/row the bind picks -> trace the bind site next.
  key == one of our emitted stream u64s (BCI CharacterGuid parts 0xD8B2FE19/0x95FB4DF9/0x9B1E3958/
         0x6C2B2BD4, PrimaryClassId 0x62CEC20F5679, SAII 0x5429E4D3..., instance ids 10341540-ish,
         pawn/PS archetype ids)
      -> carrier FOUND and WE control it -> swap in a VekF-space UCharacterInfo row id = body flips.
  key == a sec76-space id (0x5429E539xxxx family, 130 records) not present in our stream
      -> client derived it locally (save/creation data) -> the missing wire field IS that id;
         enumerate its legitimate carrier (character-select -> play path).
  WARM never fires but REBUILD does
      -> our pawn's body never went through warmup-at-all; construction came from the creator/preview
         cache -> look at sub_5FF3030 / sub_6036E20 / sub_6037DD0 pair-sites.
FAILURE SEMANTICS: 0 WARM + 0 UCFIND lines at all = import failed or wrong base (verify addresses
resolve in Disassembler as the same sub_ names); client crash within seconds of a log line = the BP
expression dereferenced a null [rcx+C8] chain (harmless but abort + report which line was last).

## S4 CHRONIC BITSLEFT ERROR - ROOT-CAUSED + FIXED (r128, 2026-12-13, offline)
THE LAW (decoded from the client binary): the partial-bunch assembler is sub_3F32E00 (the ONLY ref
to the format-string block @0xA8A2A20; strings live in pointer tables {ANSI,wide,lineNo} - xref the
TABLE not the string). Bunch object fields: +144 data ptr, +160 EndBit, +168 StartBit, +192 PacketId,
+216 ChIndex, +228 ChSequence, +232 flags (bit4=bIsPartial, bit5=bPartialInitial, bit6=bPartialFinal,
bit7/sign=bHasPackageMapExports), +233 (bit1 = a misc exemption). Rules:
  INITIAL (bit5): pending is ALLOCATED AND STORED FIRST (0x3f3316b), then if sign<0 || bits<=0 ->
  "It only contained NetGUIDs" path (accepted, NO bits appended, NO alignment check); else bits%8
  != 0 -> "Corrupt partial bunch. Initial ... BitsLeft = EndBit-StartBit" + FlagSetter + DROP bits
  (the chain survives on the empty pending - that is why r28b's "sacrificial head" worked).
  CONTINUATION (bit4, !bit5, !bit6): alignment required UNLESS sign(exports) - "Non-final partial
  bunches are expected to be byte-aligned" (that is where the exports EXCEPTION lives, not initial).
OUR BUG (every session since r28b): the 6 storage windows (ch3 trio 999/1002/1007 + ch19 trio
959/962/967) emitted their head with bitsOverride = 513/521/545 (odd, no pme) -> 6 warnings + 6
"Received corrupted packet data" (the packet dies WITH the flagged bunch) - while the 513/521/545
head bits were WriteZeros anyway (BuildWindowFrom). The ch19 WRAPPER heads (chSeq 9, all channels)
already used the correct form: pme=1 and/or 0 bits -> "It only contained NetGUIDs ... NumBits Total:
0" -> accepted silently. Live log proof of the whole mechanism: frames 550-562 (head warning ->
Merging 7616 -> Completed 13338 -> InternalLoadObject loaded ItemStorageComponent).
FIX (r128, no gate - pure defect fix, zero content change): StoragePayloadEmitter.BuildWindows +
AppearanceChainEmitter storage-window loop emit head s==0 (multi-frag chains only) as a 0-bit
initial; offset skips the sacrificial split[0] span; Split tables keep the captured geometry for
the buffer/walk tests. Suite 796 green (re-pin: Ch19StorageWindowsTests.BuildChain_GenerativeTail_
WindowLaws head expectation). Capture walk tests (Captured_Containers_Follow_The_Grid_Law) untouched
- they read the oracle, not the wire.
VERIFICATION (rides the S1D run, zero extra cost): client log must show ZERO "Corrupt partial bunch"
and ZERO "Received corrupted packet data"; storage trio = "It only contained NetGUIDs NumBits Total:
0" heads + Completed 13338/15652/18694 + the same InternalLoadObject lines as before.

## S1D RUN VERDICT (2026-12-13, run x64dbg_TraceExecLogger_r128_bodykey.txt + AOC.log r128)
S4: VERIFIED. 0 'Corrupt partial bunch', 0 'Received corrupted packet data', 17x 'It only contained
NetGUIDs' (6 = the new 0-bit storage heads), trio Completed 13338/15652/18694 + 9x InternalLoadObject
ItemStorageComponent. The head fix is production-correct.

CENSUS (note: the UCFIND breakCondition rdx==0xB93D5E4BADCBD1A FAILED OPEN - x64dbg cannot evaluate
the >2^63 hex literal; the 39,896 UCFIND lines are ALL provider tables. Use rdx<0x80000000 masks or
conditional-by-caller patterns next time; or log rdx and filter offline - which is what we did).
Module base this run = 0x7FF6912D0000 (derived by cross-anchoring 5 caller rets against the
sub_580D810 xref table; ret->RVA: rva = va - base - 5).

EVENTS: WARM 0 / SEEDRACE 0 / SEEDG 0 / SYNC 7 (2 with valid owner chain) / SYNCG 2 / SYNCR 2 /
REBUILD 15 / ONREP 0.
=> (1) THE WARMUP-AT-CONSTRUCTION PATH (sub_5F0E550 -> factory sub_5F1B890 'MergedMesh_%s' ->
   SetRace/SetGender seed) NEVER RUNS for the player pawn. It is the creator/preview or population
   machinery. The S1 'construction seed' chain is NOT the player body path.
   (2) THE PLAYER BODY = the rebuild path only: REBUILD x15 all carry guid=5429E4D51CE60000 = OUR
   emitted SAII; the top callers (sub_5FECD20 23x, sub_5FED380 23x, sub_602BE50 15x) query the SAII
   PRESET TABLE 0x30FB117541C5ABD with key = *(comp+0x4E0) (our SAII struct Guid - sub_5FECD20 miss
   branch logs 'Appearance: %s has no appearance info in...'), and sub_602BE50 then calls
   sub_61D8260(presetRow+..., byte[r13+F2h], byte[r13+F3h]) = the S2 slot selector on the MIRROR PAIR.
   ONREP 0 x REBUILD 15 = init calls rebuild directly (not via OnRep_SharedAppearanceInfo).
   (3) Mirror bytes: sync (UpdateHeldItemAppearances path, sub_5FD8F00) read CI = owner->+0x7C8 ->
   +150/151 = 0/0 and pushed 0/0 into the setters (SYNCG/SYNCR). So in a real session the ONLY
   runtime mirror writer observed = the sync FROM THE CI. The CI instance EXISTS (comp#1 ci=ptr) but
   is never net-fed by our stream -> class-default KaeM.
   (4) Wire-value consumers found: PrimaryClassId 0x62CEC20F5679 -> FindRow(0x2B2122875FCEE9FA =
   SEC44 CLASS TABLE) via sub_6C17A90/6C17B70, key = *(ctx+0x7D0 -> +190), returns byte row+64.
   KaeM MeshSet 0x625988E45679 + the whole 0x62..567x family queried by sub_5F609B0 (5801x hot).
   Our AlignmentRecord key 5429E51308810000 -> FindRow(0x5658480119C3516F) x198/195/96 (sub_6B3D6F0,
   sub_6B3B530) - alignment design lookups of OUR emitted ids (we are readable to their tables!).
   sec161 appearance index 0x244FC238C1D3A8B5 queried by the creator apply (sub_6036E20 gear array).
   (5) sub_6036E20 (pair-setter + gear-apply) callers = sub_5EA9460 (vtable-registered UFunction-ish,
   data xrefs only) + sub_5EBE300 (name-keyed lookup over a 960-byte-record array = SAVED
   APPEARANCES / creator cache). NOT a net path. Its record layout: +0x68 gender, +0x69 race,
   +0x6A byte->comp+1392, +0x108 -> comp vtbl+1672, +704 gear array (stride 176: [type][designKey u64])
   -> sec161 name resolve -> comp vtbl+1400.

## THE CI LEVER HYPOTHESIS (r129 candidate - NEXT, offline-arbitrated before any run)
Remote-pawn completeness says race rides the wire as VALUES. The runtime proves the client-side
consumer chain EXISTS and is ALIVE: sync(UpdateHeldItemAppearances) reads owner+0x7C8 (the pawn's
instanced CharacterInformationComponent, class UCharacterInfo) bytes +0x150/0x151 and drives
SetRace/SetGender on the appearance comp (gate EC0 roles{1,2} PASSES at Role:1; the setters repaint
via sub_5FE9BB0). Our stream never binds the CI -> defaults 0/0 -> KaeM.
LEVER: register the CI as a net sub-object (pInit export entry ('CharacterInformationComponent',
path, NoLoad, outer=pawn) - exact precedent: the minted storage trio r32-40) and write its Race
(wire ordinal 10)/Gender (11) - CPF_Net CONFIRMED LIVE by W6b's survival of BCI h10/11 (same
UCharacterInfo field-space prefix). Any later sync pass then copies CI -> mirror -> setters ->
REPAINT with zero RPCs. Predicted pass signature: next SYNC line race=2 gender=1 (Vek=2 TBD from
sub_61D8260 case map - pin offline), SYNCG/SYNCR log the new values, repaint/rebuild follows, body
flips. FAILURE SEMANTICS: if sync never re-fires after init, force one via the held-item trigger
property (identify offline first); if attach/anim break again (r127 law), the stream must be
VekF-COMPLETE first (morph block per-character already ships - audit the rest before running).

## T1/T2/T3 CONCLUSIONS + r129 RUN CARD (2026-12-13, offline; IDA session 4b6bc575) - THE CI LEVER RESOLVED TO A GATE RUN

### T1 - THE SLOT SELECTOR, PINNED AT THE REBUILD CALL SITE
sub_5FF9160 (the REBUILD fn, BP'd) sets the slot selector's args directly:
  mov r9d,[rbx+783] (RACE) -> a4; mov r8d,[rbx+782] (GENDER) -> a3; rcx = preset row [rdi+1C0h].
sub_61D8260(presetRow, out32b, GENDER, RACE): a3 branches {0 -> even set, 1 -> odd set, else default};
a4 switches {1..8, default=race 0=Kaelar}. OWORD-slot map: gender0: race1->71, 2->87, 3->83, 4->91,
5->95, 6->75, 7->79, 8->99, default->67; gender1: 1->73, 2->89, 3->85, 4->93, 5->97, 6->77, 7->81,
8->101, default->69. NO argument swap anywhere (CI getter order 0x150=Race/0x151=Gender vs mirror
0x782=Gender/0x783=Race - the swap is INSIDE the sync setters, handled). TESTVEKMAGE target:
mirror race=2, gender=1 -> slot 89. (The old S2 note's numbers confirmed.)

### T2 - THE SYNC IS NOT GATED OUT; IT FIRES IN THE INIT BURST AFTER REGION-955 PROPS
- THE W7g "MIRROR FROZEN LOCALLY (setter rejects AutonomousProxy 3)" CLAIM IS **RETRACTED**:
  sub_3B847B0 is a WORLD/net-mode-flavored dispatch (sub_3B82890(a1)=world, owner+0x1F0 compares a
  singleton (sub_1505900 0x11A), returns via GameInstance vtbl+1200: (byte_D5E1742?2:1) : 3) -
  NOT AActor:Role (0x1F8 per live dump). sub_56F0EC0(owner,a2) = (v==1 || v==2 || (a2 && v==0));
  sub_56F0E70(owner,a2) = (v==3 || (a2 && v==0)). EMPIRICAL PROOF the client value is in {1,2}:
  the r128 REBUILD entry gate calls EC0(owner, 0) and 15 rebuilds RAN - with a2=0 the ==0 clause
  is dead, so v was 1 or 2, and the setters' broader gate EC0(owner,1) PASSES unconditionally there.
- TIMING (r128 trace): pattern REBUILD -> SYNC(+SYNCG,SYNCR) per component, inside the init burst;
  sync reads the pawn's CI (owner+0x7C8) ONCE there. Region-955 (ch19 wrapper) props apply BEFORE
  the window-final init burst (r22/r23 law) -> the wrapper BCI writes are read by that sync.
- THE CI IS OUR BCI: live CDO dump line: PlayerInfo Default__PlayerCharacter:BaseCharacterInfo -
  the PlayerCharacter's OWN instanced subobject is named "BaseCharacterInfo", class PlayerInfo
  (: CharacterInfo, Race @0x150/Gender @0x151) - exactly the name our NoLoad path export carries and
  the object the r107p name write provably landed in (nametag 'boonthug'). No new export is needed.
- THE WRITES ARE SHIPPED: AOC_BCI_IDENTITY (ch3 route, PawnV3BlockGenerator.WriteBciNameBlock) and
  AOC_BCI_IDENTITY_WORLD (ch19 region-955 wrapper block 1: [SIP8 name][SIP10 race 4b][SIP11 gender
  2b][SIP61 breathing], ascending, Ch19WrapperEmitter.Build bciRace/bciGender). BOTH default OFF;
  the WORLD carrier has NEVER been run live (W6b was ch3-route-only - "bytes reached +0x150/151"
  was never proven; the W6c probe that would have been killed by the GT-AV law).
  r129 = RUN THEM.

### T3 - VEKF-COMPLETE INVENTORY (what is KaeM-hardcoded vs what is neutral)
1. SAII ord-4 0x5429E4D51CE60000: RACE-NEUTRAL by the keyBuilder law (preset row -> sec243/244 map
   -> fixed slot per (gender,race); all 18 slots live in ONE preset - r128: same SAII resolved
   CLEAN for every component). STAYS CONSTANT. (The W10 "RaceGenderOrd4" table stays empty = dead.)
2. Morph interior: Gender ord38 / Race ord39 per character from CustomizationJson (r104d, DEFAULT
   ON) - TESTVEKMAGE already rides 2/1 today while the body paints KaeM -> confirms the morph is
   NOT a mirror writer; after r129 the two agree.
3. BCI identity [10][11]: the shipped gates (above) - THE lever.
4. AlignmentInstanceMap DefaultAlignmentRecords (4x 0x5429E4/5xx keys + 1 instance guid): captured
   default-character account design data (r90 epistemic status) - design debt, NOT body. Watch item.
5. CombatInfo PrimaryClassId 0x000062CEC20F5679 (wrapper block 2, visit 23) = the BARD/boonthug
   constant. Gameplay debt (r122 archetype track) AND appearance-adjacent: W7g says the server's
   LoadCharacter stamps "default appearance" TypeId 0x2B2122875FCEE9FA via sub_5DA2C30 on a class
   MISS - if a class->appearance fallback re-stamps AFTER our flip, body could revert. Pre-declared
   failure mode; discriminator BP = sub_5DA2C30 entry (log-only).
6. SNA root Role=4/RemoteRole=1: capture form; the mirror gates read NETMODE not actor Role ->
   no bearing on the lever (r127's "pawn Role:1 + OnRep gate {3,0}" was the SAI2 OnRep path, which
   r129 does not use).
7. Gear/AppearanceIDs: fresh character rides NONE (sparse) -> Vek skeleton attach sockets untested
   but unexercised. Nametag = BCI CharacterName (rides chain, ON). M4 untouched.

### r129 RUN CARD (ONE batched run, no keypress requirements beyond normal play)
SETUP:
  1. Rebuild + restart the host; FIRST console line must read BUILD STAMP: r129 (stale-host law).
  2. Server args: AOC_BCI_IDENTITY=1 AOC_BCI_IDENTITY_WORLD=1  (everything else default; do NOT set
     AOC_W10_* probes - both stay OFF; morph/store gates stay default ON).
  3. Play TESTVEKMAGE (store row CustomizationJson race=Vek gender=Female class=Mage).
  4. OPTIONAL but recommended: load Debugging/x64_bp_setup_r128_bodykey.dd64 unchanged (its SYNC/
     SYNCG/SYNCR/REBUILD lines are exactly the readout; WARM/UCFIND lines stay harmless).
CONSOLE PRE-CHECKS (host, before entering world):
  - ">> BCI IDENTITY ON: 'TESTVEKMAGE' writes Race=2 (SIP 10, 4b) + Gender=1 (SIP 11, 2b) ...
     + WORLD CARRIER (ch19 region-955 bound BCI, r123 W5) ON" - if the WORLD suffix is missing,
     STOP: the gate arm failed (json keys or AOC_BCI_NAME=0), nothing to learn.
  - "ch19 region-955 wrapper emitted ... WORLD IDENTITY Race=2 Gender=1 on the bound BCI".
DECISION TABLE (the dd64 SYNC lines are the answer key; trace lines chronological):
  A PASS: "S1D SYNC ... race=2 gender=1" (or without the trace: in-world body visibly VekF +
    "found for MeshSet" resolves VekF-named in AOC.log) -> the seed law is CONFIRMED -> next round
    FLIP AOC_BCI_IDENTITY_WORLD default ON + per-archetype class debt (r122 track).
  B SYNC still race=0 gender=0: the [10][11] entries did NOT reach +0x150/151 of the bound BCI ->
    ordinal or object-binding wrong (the W6b paradox was real) -> offline next: x64dbg BP pair on
    sub_6B44560/sub_6B41190 (the sync getters) logging *(CI+0x150/151) + BP on sub_5FFC8F0/SetRace
    ENTRY (args) - then decide by values, no speculative wire edits.
  C SYNC race=2 gender=1 but body KaeM: setter/repaint dead end -> BP sub_5FFC8F0 entry +
    sub_5FE9BB0 (repaint) + sub_5DA2C30 (PCId default-appearance stamp) - log-only, one run.
  D body flips THEN reverts, or attach/anim breaks (r127 class): suspect PrimaryClassId fallback
    (inventory item 5) -> BP sub_5DA2C30; do NOT touch SAII (the r127 SAI2 breakage law).
  E BunchIsError/ConnectionLost around the ch19 wrapper: block-1 chain malformed -> offline re-walk
    (the wrapper has its own walk tests - extend with identity entries; the r122h ch3 chain grammar
    was live-proven error-free, so suspect the 955 wrapper interaction first).
ERROR PROFILE (all cases): must equal the r128 baseline - ZERO LogNetPartialBunch/corrupted-packet
lines (the S4 law), BitsLeft residual unchanged, storage Completed lines intact.

## r129 LIVE RESULT (2026-12-14, NO TRACE) - WIRE LAW CONFIRMED, BODY LEG OPEN -> r129b TRACE RUN
RAN: stamp r129 + AOC_BCI_IDENTITY=1 AOC_BCI_IDENTITY_WORLD=1, TESTVEKMAGE, no x64dbg. Console armed
lines PRESENT (identity 2/1 + WORLD CARRIER ON + wrapper "WORLD IDENTITY Race=2 Gender=1").
OBSERVED: pawn body = default (KaeM) BUT stats header = "Vek Bard" - and since the store row says
class=Mage while the wire carries bard constants, "Vek" CANNOT come from the roster json: the UI read
RACE=2 from the REPLICATED BCI. The [10][11] writes LANDED on the object the game reads.
Log: wrapper ch19 669 = 29302b Completed CLEAN; storage windows 672/676/680 = 13338/15652/18694 CLEAN
(S4 law re-verified); "Vek Bard" mixed source = race(wire-BCI) + class(wire-bard-constants, r122 debt).
IN-WORLD "Vek_F_Hair_*" clothing actors RECREATED (17:56:55.84, frames 507/508) = race-aware
morph/gear resolution saw VekF. In-world MeshSet decal lines: KaeM ONLY (55.213 frame 490 - BEFORE
the replicated "Character Appearance" existed (CreateReplicator 55.534) - and 57:59 frame 903).
Error census = baseline (2 tether-noise, 5 NodeAudio, 1 PVP-record; ZERO net/resolver errors).
STATIC CLOSED CHAIN (re-verified offline, sessions 5f71ba35): SetRace/SetGender = same-value ? log :
(gate EC0(owner,1) -> write mirror -> repaint sub_5FE9BB0); repaint = keyBuilder(SAII@0x4E0, mirror)
-> store @0x690 -> vtbl+1672 -> REBUILD sub_5FF9160 UNCONDITIONALLY. NO early-return anywhere.
=> IF the once-per-init sync had read 2/1, the body HAD to flip. It didn't, so exactly one of:
(1) the sync fired BEFORE the writes applied (order - the ch3-route write was ~50.34, the replicated
appearance component materialized 55.5; when did ITS reseed run?), (2) the visible pawn's +0x7C8 is a
different PlayerInfo than the one carrying our bytes at sync time, or (3) the sync never ran for the
visible component. All three are ONE trace apart.
### r129b RUN CARD (trace run; same server flags)
LOAD Debugging/x64_bp_setup_r129_bodysync.dd64 (7 log-BPs: THUNK caller attribution / SYNC raw CI
bytes / SETR+SETG EVERY call site (val vs current mirror + caller) / REPAINT entry / REBUILD (mirror
raw + caller) / SLOT resolved design-id pair at 0x5FF921A). Decode {d} as 8 BYTES: race = rawr & 0xFF,
gender = rawg & 0xFF; mirror: g = rawm & 0xFF (byte 0x782), r = (rawm>>8) & 0xFF (byte 0x783).
Normal entry + ~60s idle + one character switch if easy; send trace + AOC.log.
DECISION TABLE:
 A SYNC rawr&0xFF=2 rawg&0xFF=1 + SETR/SETG val!=mirror + REPAINT + SLOT q* = VekF design-id + body
   flipped -> CLOSED, flip gates default ON.
 B SYNC raw*=0 -> ORDER/OBJECT: THUNK caller lines enumerate EVERY reseed moment vs our two write
   windows (ch3 ~50.34, wrapper 55.53) - if none AFTER, the next lever = a late reseed trigger
   (decide offline from the caller map; candidate: a SECOND BCI block or a late held-item-map push).
 C SYNC 2/1 but no REPAINT -> setter gate contradiction: SETR mirror/caller lines + owner check.
 D REPAINT fired but SLOT q* = KaeM ids -> the selector got 0/0 despite SYNC 2/1 = two components
   (map comp pointers: SYNC comp vs SLOT comp vs REBUILD comp) -> component-identity problem.
 E SLOT q* = VekF but body KaeM -> meshset apply/load leg failed -> AOC.log VekF load lines.
SLOT DESIGN-IDS (dbc sec244 anchors): KaeM meshset 0x625988E45679, VekF 0x62BB11D156BD (48-bit ids;
wire/records id<<16 - match the HIGH bits, tolerate the shift form).

## r129b TRACE VERDICT (2026-12-14, x64dbg_TraceExecLogger_r129_bodysync.txt, base 0x7FF61CFB0000)
RUNTIME-PROVEN (decision table landed on case C, and C resolves fully):
 1. SYNC comp=2683F730 rawr&0xFF=2 rawg&0xFF=1  -> OUR WIRE LANDS: the bound BCI carries Vek/Female
    at 0x150/151 and the reseed sync READS it. The wire law (T2 ordinals 10/11) is DONE, keep ON.
 2. SETR val=2 mirror=0 / SETG val=1 mirror=0 fired, but REPAINT = 0 hits and every REBUILD rawm
    shows mirror STILL 0/0 -> the setter CHANGE-branch never executed -> EC0(owner,1) = FALSE.
 3. THE GATE LAW, FINAL: sub_3B847B0 = net-mode classifier: {1,2} = SERVER-family (via GameInstance
    vtbl+1200 true), 3 = PURE CLIENT (vtbl+1200 false branch), 0 = none. sub_56F0EC0(owner,a2) =
    "SERVER-SIDE mutator" gate (on a pure client v==3 -> EC0 is FALSE for any a2). sub_56F0E70(owner,a2) = (v==3||(a2&&0)) = CLIENT predicate.
    => SetRace/SetGender/repaint/REBUILD are SERVER-ONLY. On a genuine game the SERVER runs them
    (its LoadCharacter, W7g) and REPLICATES the result; the client NEVER mutates its own mirror.
 4. The thunk's SECOND leg is the client-side one: if comp+2108 == E70(owner,0) -> sub_65C6B20
    (0x1ec0 client re-apply, 4 selector calls). For our pawns comp+2108=0 vs E70=1 -> SKIPPED.
 5. r128's "empirical gate-pass" is VOID: the REBUILD BP sits at function ENTRY, BEFORE the EC0
    check - 15 entries proved nothing. My T2 "mirror-frozen RETRACTED" claim is RE-RETRACTED:
    W7g's behavior claim (frozen on client) is CORRECT (its ENetRole reading was still wrong).
 6. REBUILD callers this run: rva 0x5FF2D41 (OnRep chain, 1x) + 0x5FF331E (sub_5FF3030-neighborhood
    writer, bulk) - all entered, none passed the gate. SLOT BP (0x5FF921A) never hit: the selector
    is UNREACHABLE on the client via rebuild.
=> THE LEVER IS W7g's W8 AFTER ALL (now the ONLY candidate): the client base body = what the
init-time consumer reads from the REPLICATED CharacterCustomization (@0x690, our morph ord-7 block);
the server stamps the RESOLVED RaceGenderAppearance record ref there (LoadCharacter vtbl+1672).
The wire form = THE M1 FIRST-PRES SLOT (store presetGuid; currently pres 0 = template default = KaeM;
W6d proved the write is ACCEPTED error-free, and "nothing re-resolved" because init consumed the
CDO default BEFORE our 55.53 wrapper + pres was 0 in the store anyway).
OPEN OFFLINE Qs (no run needed): Q1 WHAT IS comp+2108 (0x83C) - who writes it on a CLIENT pawn, is
it a replicated property (if yes it is a wire field we can carry)? Q2 the exact first-pres-slot
semantics + the VekF sec244 record id (join the 22 records via meshset anchors KaeM 0x625988E45679 /
VekF 0x62BB11D156BD - record @+19107). Q3 the consumer that built the Vek_F clothing actors from our
received struct (proves a client-side consumer of @0x690 RUNS - find it + its pres-slot read).
Q4 ORDER: what consumes @0x690 at init, and can our ord-7 land before it (the 55.213 KaeM decal
pre-dates the 55.533 wrapper completion!).

## r130 OFFLINE - THE CLIENT INIT RESOLVER + THE ROW-MAP JOIN (2026-12-14, IDA 1a8d173a + dbc scripts)

### THE ASYNCINIT LAW (sub_5FFECF0 = UBaseModularAppearanceComponent::AsyncInitSharedAppearanceInfo, self-named)
The CLIENT-LEGAL body resolver at pawn init (gate sub_56F0E70(owner,1) = pure-client TRUE):
  FindRow(0x30FB117541C5ABD /*SharedAppearanceInfo*/, comp+0x4E0 SAII)   <- the ord-4 wire value
  -> miss: log "replicated invalid SharedAppearanceInfo" (ctx ShouldInitializeAppearances)
  -> row+448 map (version +472); missing: log "replicated undefined RaceGenderAppearanceMap record,
     which is required for applying their customization, silhoutte, and Skeleton"
  -> sub_61D8260(map, out, comp+0x782 GENDER, comp+0x783 RACE)  <- THE MIRROR READS HERE
  -> miss: log "...failed to find RaceGenderAppearance record for their Race: %d and Gender: %d"
  -> success: sub_5FFE8A0(comp) applies.
r129 AOC.log has ZERO miss logs => resolution SILENTLY took the row default (mirror 0/0 -> KaeM).
The rebuild path (sub_5FF9160, vtbl+1384) is SERVER-ONLY and cannot reach the selector on a client
(SLOT 0 hits - r129b §6); AsyncInit is the ONLY client-legal resolver and it reads ONLY:
the SAII id (@0x4E0, replicated - we control it), the dbc row contents (fixed), and the mirror bytes
(NOT replicated, no client writer). Mirror @0x782/783 are NOT UPROPERTYs (live dump: appearance comp
has exactly 4 reflected props; no wire handle exists) - r107p-era finding, re-verified.

### TRACE RE-DECODE (rawm = 8 bytes at comp+0x782, {d}=8B law)
  rawm=0x00080000 -> gender=0 race=0 (flag byte3=0x08); player-pawn later 0xD8A0000000080000 ->
  mirror STILL 0/0 (upper D8A0 = adjacent field, uninit). CONFIRMS r129b §2 byte-exactly.

### THE ROW-MAP JOIN (Debugging/dbc_prescan_r130.py + dbc_appearance_join_r130.py, sec242 sweep)
sec242 (th 0x23C75FB2DCB21FEE, 28 records, stride 0x180, record id at base+0x171) holds the
RaceGenderAppearanceMap records; entries at stride 0x14: 20B [id48][type 0x55A077F5C133D504][u32];
keyed entries carry a u16 key at entry start (mixed plain+keyed entries - framing partially decoded,
see k221xx artifacts = upper id bytes bleeding into the key read for plain entries).
OUR ROW (SAII 0x5429E4D51CE60000, map 0x61AF485F) = THE RACE-NEUTRAL 16-SLOT TABLE: plain slots
  [0]=0x62598D32567E (KaeM family) ... [11]=0x62B1A4BF56A8 (= the historic VekF guess id, reproduces
  "fixture map slot 11 RAW" EXACTLY) ... 16 entries total + one keyed k7=0x5429E5A50AFD + 1 zero slot.
Row 0 (SAII 0x5429E4D3D50D0000 = r127's delta target, map 0x62A0F34A) = MIXED: plain [0]=0x62A0F364567C
  + keyed k0=0x5429E744ADEF k1=...AE18 k4=...B3E6 k5=...B49E k6=...B513.
Row 2 (map 0x636938AC) = degenerate: all 18 slots = 0x636938B35679 (test row).
VERDICTS: (a) the VekF body record ALREADY RIDES our wire inside our row's map - swapping the ord-4
row value is pointless for OUR row (it is already the all-races table; the selector is the dead
mirror); (b) NO SAII row exists whose (0,0)-default is a VekF record among rows 0-18 with resolvable
framing - the row-swap lever is DEAD; (c) remaining client-legal stamping candidate = the replicated
@0x690 CharacterCustomization struct - OPEN Q: does any INIT-TIME consumer read its first-pres slot
(Q3/Q4 discriminator - IDA on sub_5FFE8A0/sub_5FD4F30/vtbl+1672, in flight).
NOTE: appearance record NAMES are runtime FName only (sec161 = items/lore, AssetRegistry = no hits) -
race attribution above is via id-FAMILY + slot-position anchors (KaeM meshset 0x625988E45679, VekF
0x62BB11D156BD = the r129 preview-resolved Guids; the map entries are RGA records, one indirection
above MeshSet ids).

### SELECTOR + CHAIN FULLY CRACKED (IDA 1a8d173a + r128 UCFIND trace + dbc join scripts)
- sub_61D8260(mapArray,out,GENDER=a3,RACE=a4): FIXED SWITCH, cell pair (OWORD) per combo:
  g0: r1->71/72 r2->87/88 r3->83/84 r4->91/92 r5->95/96 r6->75/76 r7->79/80 r8->99/100 default->67/68
  g1: r1->73/74 r2->89/90 r3->85/86 r4->93/94 r5->97/98 r6->77/78 r7->81/82 r8->101/102 default->69/70
  CELL INDEX = (pair-67)/2: c0=KaeM-default c1=KaeF-default c11=VekF c10=VekM. MIRROR 0/0 ALWAYS c0.
- CHAIN: map cell -> sec241 (th 0x55A077F5C133D504) record -> EMBEDS FDesignDataObjectPtr at own-id+0x18
  (type 0x4895EF6DE5B8ACEE) -> sec243 record (blocks framed by qword-bytes 60-2C-CC-3F-F6-51-33-0A +
  u32 0x63 + [meshset id + 0FAE7661DAE434A9] + 3 part refs 0x2DCF49CC6F97E9) -> MESHSET. Runtime-PROVEN
  (r128 UCFIND): our row cell0 62598D32567E -> 62A0F22F5678 both queried back-to-back.
- VekF RUNTIME RECORD = 0x637CE6C95679 (sec241; embeds VekF-meshset owner 62BB108556B4). Its ONLY map
  positions: cell-pos 2 of maps 62A0F34A (row0 SAII 5429E4D3D50D0000), 5429E6EC557E (row5),
  5429E92094C7 (row18). NO map has a VekF-chain record at cell0 -> **ROW-SWAP LEVER DEAD** (mirror 0/0
  reaches only cell0). Rows 3/6-17 = sparse keyed stubs (u32 fields = heap refs 0xB8xxxx - NOT cell
  indices; trailing-99 = empty-slot residue). Scripts: dbc_cell_race_join_r130.py, dbc_prescan_r130.py.
- @0x690 (THE ONLY replicated appearance-component property): write chain lands (r129 W-chain) but
  vtbl+1672 notify = Tint recompute (sub_602BE50 family); NO race re-resolution. **@0x690 LEVER DEAD.**
- THE CUSTOMIZATION STRUCT CARRIES RACE/GENDER: ACCSwatchMaker::InitializeFromCustomization (sub_6037DD0,
  self-named) reads blob race@+9/gender@+10 -> resolves base model via design-table 0xA3351F63FCC2C60
  nested race->gender TMaps -> SetRace/SetGender + vtbl+1656(resolvedId) + vtbl+1672(struct) + decal
  re-init (sub_38BEBC0 comp+552). DISPATCH: vtable (0xDE11ED8) + sub_60533A0 (itself vtable/table-only,
  0xB2177A8) = UI/creator machinery - NO net-receive caller found. Setters inside are SAME-GATED anyway.
- CREATOR LAW (coherent at last): creator world net-mode passes the mutator gate -> SetRace(2)/SetGender(1)
  LANDS on the preview comp (r129 trace 1777-1779: SYNC from CI 2/1 -> SETG val=1 SETR val=2) -> AsyncInit
  cell11 -> VekF preview ✓. World pawn: same SYNC fires, setters CALLED, gate rejects -> mirror 0/0 ->
  cell0 -> KaeM ✓. World pawns never reach sub_65C6B20 (comp+0x83C=0, factory-only writer, server).
=> CLIENT LEVER SPACE EXHAUSTED (row/cell dead, mirror gate, @0x560/@0x83C non-replicated, @0x690 inert).
   The ONE unverified premise: which SAII row the VekF PREVIEW queries. If it is NOT 5429E4D51CE60000
   (i.e., character-data-driven, not recipe-driven), THE GENUINE SERVER'S PER-CHARACTER ROW ID IS VISIBLE
   CLIENT-SIDE FOR FREE and becomes our ord-4 value. r130 RUN resolves it.

## r130 RUN CARD (TRACE-ONLY, SERVER UNCHANGED, zero keypresses beyond normal flow)
Probe file: x64_bp_setup_r130_rowsaii.dd64 (6 log-BPs; rebase BPs to the session's ASLR base as usual).
Flow: load BPs -> launch client -> login -> CHARACTER SCREEN (let all three previews resolve, linger ~5s)
-> select TESTVEKMAGE -> world entry -> idle 10s -> quit. Attach TraceExecLogger as usual.
PRE-DECLARED READOUTS / SIGNATURES:
 R1 (DECISIVE) FROW lines with type=030FB117541C5ABD during previews: the saii key used by the VekF
    preview pawn. (a) key = 5429E4D51CE60000 -> row-swap formally DEAD for good (preview rides mirror,
    not row) -> remaining plan = client-tooling route (UE4SS-side write is out of scope; accept KaeM
    body, keep identity wire) OR ask for a genuine VekF capture. (b) key = ANYTHING ELSE -> that row id
    IS the ord-4 value the genuine server would send for TESTVEKMAGE -> server fix = AOC_SAII_OVERRIDE
    emitting that u64 in the ord-4 block -> offline-arbitrated pass signature: world DecalScale line
    prints a VekF-family MeshSet name + AsyncInit saii = the new key + error profile = baseline.
 R2 DECAL lines: runtime table rga560 -> race NAME (next DecalScale line) = the naming oracle the
    offline dig could not produce; validates/overturns the sec243 attribution heuristic.
 R3 world-entry ASYNC: expect saii=5429E4D51CE60000 rawm=0x80000-ish (regression sanity).
 R4 BUILD/SWATCH on the world pawn: expect 0 hits (creator-only law); a hit reopens its gate.
 R5 SLOT: expect 0 (rebuild gate law re-check).

## r130 RUN VERDICT (2026-12-15, x64dbg_TraceExecLogger_r130_rowsaii.txt + AOC.log)
R1 = (a)+(partial-b): the sec15 census (357 FROW hits) queried EXACTLY TWO rows all session:
  row 1 5429E4D51CE60000 x307 = ALL CHARACTERS (all three previews + world pawn) - the VekF PREVIEW
       rides OUR ROW with mirror (g1,r2) LANDED (creator world passes the gate) -> rga@0x560 =
       0x62BB12A256C1 -> DecalScale MeshSet=VekF. RenM preview: mirror (g0,r3) -> rga 0x62B1A23E5698 ->
       RenM. KaeM/0-0 -> 0x62598D32567E -> KaeM. THE RUNTIME SELECTOR + THE POSITIONAL CELL MODEL ARE
       VALIDATED 3/3 (pos0/pos11/pos8 == runtime names) - the historic 62B1A4BF56A8 was OLD-DBC off-by-one,
       and my sec241->sec243->meshset hop heuristic was WRONG (runtime wins; framing mud, abandoned).
  row 8 5429E86273BB0001 x50 = the FIRST pawn (lobby/menu character, mirror 0/0) - its runtime cell0 =
       the SAME KaeM record 62598D32567E (=> my prescan row->map attribution for row8 was wrong; keyed
       stub rows probably all default to this built-in KaeM template).
R2 = rga560->NAME table (runtime oracle): 62598D32567E=KaeM, 62BB12A256C1=VekF, 62B1A23E5698=RenM.
R3 = world pawn comp A8B4F730: saii=row1, rawm=0x00080000 (mirror 0/0 frozen - gate law stands), 3
     natural AsyncInit re-inits per session (re-init hook IS available for future set-value probes).
R4 = BUILD/SWATCH 0 hits on world pawns (creator-only law stands). R5 = SLOT 0 hits (gate law stands).
=> THE VekF BODY IS ONE MIRROR-WRITE AWAY INSIDE OUR OWN ROW. The per-character row lever is only alive
   if some NON-queried row has a non-KaeM cell0. Rows worth testing = ONLY the two maps with distinctive
   POSITIONAL content: row 0 (5429E4D3D50D0000, pos0=62A0F364567C - the genuine Chain-A morph value) and
   row 2 (5429E4DE51B1008D, uniform pos=636938B35679). Keyed-stub rows (9/10/12/...) ~= row8 default KaeM.

## r131 RUN CARD - ORD-4 ROW CENSUS (SERVER-ONLY, NO x64dbg, NO REBUILD - CLI per boot)
Each boot = restart host with the normal args + AOC_ORD4_OVERRIDE <row>, normal client, world entry, quit.
READOUT per boot (AOC.log): "DecalScale %f found for MeshSet: { Name: ..." lines + DECAL rga via the
optional r130 dd64 (same file; the DECAL/ASYNC BPs also give rga@0x560 directly).
  Boot 1: AOC_ORD4_OVERRIDE 5429E4D3D50D0000   (row 0; pos0 candidate 62A0F364567C)
  Boot 2: AOC_ORD4_OVERRIDE 5429E4DE51B1008D   (row 2; uniform record 636938B35679)
PASS SIGNATURE (any boot): world DecalScale prints a name != KaeM (ideally VekF) AND the pawn still
enters cleanly (error profile = baseline) => that row IS the per-character body carrier; wire fix =
RaceGenderOrd4[(2,1)] = that row (the consumer chain is ALREADY WIRED, table fill + restart, no rebuild).
FAIL SIGNATURE: name stays KaeM both boots => NO row carries a non-default cell0 => the DATA lever is
formally CLOSED: world bodies are locked to cell0=KaeM on pure clients (the genuine remote-race mechanism,
if any, is beyond this build's shipped design data) - pivot to the documented alternatives instead.
PARTIAL-RISK NOTE: a row whose cell0 record lacks loaded parts may log "failed to initialize modular
appearance" (sub_5FFE8A0 asset check) - that is informative (row0 candidates DO have embeds), not fatal.

## r131 RUN VERDICT (2026-12-15, AOC_5429E4D3D50D0000.log + AOC_5429E4DE51B1008D.log) - FAIL -> CLOSED
Both boots: "[Sequencer] ORD4: ... (AOC_ORD4_OVERRIDE)" printed the override row -> knob confirmed live.
 BOOT 1 (row 0 = 5429E4D3D50D0000): WORLD DecalScale (frame 360) = { Name: KaeM, Guid: 108136688277113 }
   -> cell0 of row0 renders the STANDARD KAEALR MALE body (user visual), with a WONKY walking anim
   (row0 is the genuine fixture's Chain-A morph value - a KAELAR character - so its cell0 is KaeM by
   nature; the anim wonk = the KaeM body assembled under our synth morph struct's Vek-flavored sections,
   the r127 one-site-inconsistency law, NOT a new lever).
 BOOT 2 (row 2 = 5429E4DE51B1008D): base still logs DecalScale KaeM (frame 506) but NO BODY MATERIALIZES
   - only underwear/hair/gear clothing re-attach; user sees floating armor + ghost anim (the uniform
   record 636938B35679 is a degenerate body record - row2 exists but carries no real body). NO wire
   errors: 0 corrupted-packet / 0 BitsLeft / 0 BunchIsError / 0 "failed to initialize modular appearance"
   - the failure is purely appearance-data-level, as predicted.
 Both boots: creator previews resolved KaeM/VekF/RenM normally (previews ride their own client-local
   customization - override-insensitive, matching the r130 row-agnostic-creator law).
 NEW OBSERVATION (label, not lever): the stats-header race label FLIPPED with the row - baseline row1
   (r129) read 'Vek Bard'; row0/row2 override boots read 'Kaelar Bard'. The UI RACE LABEL is
   row-derived (the sec15 row's own design identity/name), independent of the body cell and the mirror.
   Default row1 keeps the 'Vek' label for free; the persistent 'Bard' is the known class-constant debt
   (Mage), NOT race. (This SUPERSEDES the r129 attribution 'header race comes from the REPLICATED BCI':
   the BCI identity wire was UNCHANGED in both override boots and the label flipped anyway -> the race
   LABEL rides the ord-4 row's own design identity. Rows are per-race templates with race-name labels;
   cell0 of every row is still the built-in KaeM body because the mirror is frozen.)
=> PRE-DECLARED FAIL BRANCH EXECUTED: no sec15 row carries a non-KaeM cell0 (row1 KaeM runtime-proven,
   row8 KaeM runtime-proven, row0 KaeM EMPIRICAL, row2 degenerate EMPIRICAL, keyed stubs default to the
   KaeM template). **THE DATA (ROW-SWAP) LEVER IS FORMALLY CLOSED.** The row governs body PARAMETRICS
   (which parts/quality/validity) but every shipped row's cell0 is KaeM or broken.
=> CLIENT BODY LAW FINAL: a pure-client world body = AsyncInit(ord-4 row, mirror cell); mirror (g1,r2)
   -> VekF exists ONLY at cell11 of row1 and the mirror has NO client-side writer (server-family gate
   sub_56F0EC0, final since r129b). NON-KAELAR-MALE WORLD BODIES ARE UNREACHABLE FROM SERVER-EMITTED
   DATA ON THIS BUILD. Remaining paths are OUT OF PROGRAM SCOPE: client-side memory modding, or a
   netmode where the gate passes (listen/standalone - the client decides at launch, not the wire).
=> PIVOT (accepted reality): ship non-Bard characters with correct IDENTITY + GAMEPLAY (race/gender/class
   on the identity + design-data wires, Mage class display, archetype abilities) riding the KaeM body;
   keep TESTVEKMAGE playable-by-identity. RaceGenderOrd4 stays EMPTY (table+knob remain wired for a
   future build where rows differ); default path stays CapturedSharedAppearanceInfoGuid row1.
   Banked non-goal: "correct in-world body for non-Kaelar races" - documented IMPOSSIBLE client-side.

## r132 PARAMETERIZATION AUDIT (2026-12-15, offline; every char-dependent emit site mapped)
GROUP A - ALREADY PARAMETERIZED (store/knob-driven; NO code change needed):
 A1 BCI identity Race/Gender = CustomizationJson via AppearanceStoreMapper.FromJson
    (NativeConnectSequencer.cs:315-318; ordinals 10/11 at :300-301; carriers PawnV3BlockGenerator:222-223
    + AppearanceChainEmitter:275). TESTVEKMAGE writes 2/1 live (r129b trace).
 A2 Morph struct = fully generative per character from CustomizationJson (sections incl. racialGroup;
    gear = AppearanceIDs records; r104d DEFAULT ON).
 A3 GAMEPLAY PROFILE = ArchetypeProfile.Current; the three former Bard-hardcode consumers all read
    Current: ComponentChainEmitter (KnownAbilities/groups; compat views :492/:508 are doc-only),
    ActionbarSlotTable.cs:66 (slots ??= Current.BarSlots), PlayerConfigEmitter.cs:180 (Progression).
    Profile-at-spawn re-resolves from the SELECTED store row's ArchetypeId behind AOC_ARCHETYPE_DRIVE
    (NativeConnectSequencer.cs:247-260; ClassKeyForArchetype; FORCE_CLASSKEY overrides).
 A4 XClient identity overrides: GameServerHost.cs:435-437 TrySetResponseArchetype +
    XClientEmulator.cs:927-986 PatchResponseCreationClass (record archetype + creation-payload "class").
 A5 Cooldowns: GameplayCooldownReplyEmitter.cs:103 8.0s DEFAULT is the CHARACTER GlobalCoolDown (r121 D2),
    CLI knob + per-ability catalog resolution seam exist. Character-level constant = correct, not debt.
GROUP B - INTENTIONAL FROZEN CONSTANTS (keep - these are the ARBITERS):
 B1 ArchetypeProfile.Bard (bar 5 / progression 16 / known 57 / groups 57 / QuickWit 0x5429E58601CD0000) =
    the wire-proven byte-identity baseline. NEVER parameterize away.
 B2 ord-4 SAII row = AppearanceStoreMapper.CapturedSharedAppearanceInfoGuid row1 (:44, used :98,
    AppearanceChainEmitter:154). r131 CLOSED the row lever; row1 is the 'Vek'-labeled row; RaceGenderOrd4
    stays EMPTY (knob+table wired for a future build). DECISION: stands.
 B3 Non-Bard catalog profiles' BAR CONTENT = fabricated default (r122 C3 GUESSED flag stands). Tier-3.
GROUP C - THE OPEN ITEM IS NOT A CONSTANT:
 C1 Header CLASS label 'Bard': carrier is CLIENT-LOCAL (r122f IDENTITY LAW - game wire never carries it
    (RepSkip, r104 M1); proto archetype field FALSIFIED run B3; creation-payload JSON class text
    FALSIFIED run B4). There is NO server site to parameterize. The only path = the CLIENT'S OWN
    creation flow writes the state (user-confirmed once: a client-UI-created Mage rendered fine).
    DECISIVE BATCHED EXPERIMENT = RERUN B5: create Mage in client UI + boot AOC_ARCHETYPE_DRIVE 1 (no
    FORCE knob) -> expect PROFILE-AT-SPAWN class=Mage + Mage display + unfiltered ability filter.
 C2 Header RACE label = ROW-derived (r131 A/B: row1='Vek', row0/2='Kaelar'); row1 gives 'Vek' FREE; the
    r129 'race from BCI' attribution is superseded (BCI write stays - it lands - but the label never rode it).
    [SUPERSEDED 2026-12-20 by the r139 CLASS-DISPLAY LAW below: the A/B was CONFOUNDED - the label DOES ride
    the replicated BCI; row1 + identity OFF rendered 'Kaelar'.]
AUDIT VERDICT: zero unknown-emitted data; the r122 B/C architecture already absorbed the parameterization
work. r132 = (1) RERUN B5 batched confirmation, (2) on pass, flip decision for AOC_ARCHETYPE_DRIVE default.
[C1's 'client-local' reading SUPERSEDED 2026-12-20 by the r139 CLASS-DISPLAY LAW below: the class label IS
wire-carried - by the CombatInfo PrimaryClassId row we already emit. RERUN B5 ran and falsified C1.]

## r139 CLASS-DISPLAY LAW (2026-12-20, D3.2 ANSWERED - offline dbc dig + the first TRUE-B5 live boot)

LIVE TRIGGER: the first TRUE-B5 boot (user created RenKaiMage in the CLIENT UI; server args
AOC_ARCHETYPE_DRIVE + AOC_DUMP_CS + AOC_RPC_HUNT - WITHOUT AOC_BCI_IDENTITY, the boot recipe omitted it).
The boot was HEALTHY end-to-end (r138b windowed pacer live - the single '!! ack-paced' line led the ack by
17 > window 16 once and continued as designed; one STORAGE-REPLY; arrival probes all acked) and
PROFILE-AT-SPAWN class=Mage (bar=5 known=98 groups=98 blockBits=24583 - the Mage profile exercised
in-world for the first time). The player window nevertheless read 'Male Kaelar Bard'. All three wrong
labels resolve to TWO wire carriers:

1. RACE/GENDER HEADER LABELS ride the REPLICATED BCI writes (AOC_BCI_IDENTITY, walk handles 10/11).
   Gate OFF this boot = class-defaults rendered: Kaelar(0)/Male(0). THE r132-C2 READING IS FALSIFIED:
   the r131 A/B was CONFOUNDED (row1 was observed WITH identity ON at r129 = 'Vek'; rows 0/2 with
   identity OFF = 'Kaelar'). This boot rode the row1 CAPTURED-CONSTANT (log 'ORD4: ... 0x5429E4D51CE60000
   (CAPTURED-CONSTANT)') + identity OFF and rendered 'Kaelar', NOT 'Vek'. The morph SaveData ALSO rode
   3/1 (the M1 struct from the store json - 'morph block synthesized ... race=3 gender=1 class=8') and
   the header STILL read Kaelar/Male - the label rides NEITHER the ord-4 row NOR the morph struct: ONLY
   the replicated UCharacterInfo Race/Gender. The r129 attribution ('race from the REPLICATED BCI') is
   restored as THE LAW. => the identity gate is MANDATORY in the B5 recipe.
2. CLASS LABEL = the replicated CombatInfo PrimaryClassId (ch19 wrapper block 2, walk handle 23, i64).
   THE r132-C1 READING IS FALSIFIED: a client-UI-created Mage rendered 'Bard' while our constant rode
   the bard row - a client-local state would have rendered Mage. B3/B4 only falsified the ICS proto /
   creation-json paths; this wire value was never A/B'd until now (r129's 'Vek Bard' already pointed
   here - 'the known bard-constant debt'). THE CONSTANT IS THE CARRIER and it is parameterizable.
3. THE TABLE (offline: Debugging/r139_class_sections.py + Debugging/r139_class_verify_counts.py): the
   i64 is a DESIGN ROW KEY into the CacheDB.dbc CLASS table = section idx 43, typeHash 0x2B2122875FCEE9FA
   (the r128-pinned runtime consumer chain: FindRow(0x2B2122875FCEE9FA) key=PrimaryClassId -> byte row+64).
   The 16 rows = 8 class-display rows (localization strings Ranger/Bard/Cleric/Fighter/Rogue/Summoner/
   Tank/Mage) + 8 *Stage rows (5429-family ids, no strings = the enum 13..20 space). The row KEY rides the
   row's TAIL as a 6-byte LE design id, climbing ...5678 -> ...567F in ECharacterClass order 1..8. Each
   key sits EXACTLY ONCE in the class section and 5-6 times in the pair table (idx 24, typeHash
   0x7B15E94E64DC37E7 - the '25-row archetype/class-display space'); the two intercalated off-pattern ids
   0x62FF9F5E5679 / 0x620E5A965678 are INNER row refs (zero pair-table hits - they do not key anything).
   THE ROWS: Ranger 0x000062CEC1ED5678 / Bard 0x000062CEC20F5679 (LIVE ANCHOR - what the genuine capture
   rode for the Bard boonthug) / Cleric 0x000062CEC23A567A / Fighter 0x000062CEC256567B /
   Rogue 0x000062CEC312567C / Summoner 0x000062CEC3A3567D / Tank 0x000062CEC4A1567E /
   Mage 0x000062CEC52C567F. (The LEADING-id reading misaligns: 8 blocks x 8 keys + the extras = 17 rows
   vs cnt=16, and it makes the live anchor the Cleric row - both impossible; the TRAILING reading tiles
   16/16 and fits the enum order.)
SHIP (r139, NO new gate - profile selection IS the gate): ArchetypeProfile.PrimaryClassDesignId (init
property, DEFAULT = the Bard row = the captured constant = byte-identical) + PrimaryClassRowFor classKey
table; FromCatalog sets it per classKey; Ch19WrapperEmitter.Build(..., ulong? primaryClassId = null)
writes primaryClassId ?? PrimaryClassId at visit 23; AppearanceChainEmitter passes
ArchetypeProfile.Current.PrimaryClassDesignId (ARCHETYPE_DRIVE OFF => Current IS Bard => constant =>
BIT-IDENTICAL emission). Truth line: 'CLASS-ROW 0x... (ClassKey)' on the wrapper emit line. Pinned by
PrimaryClassDisplayTests (17: the table, the anchor, the catalog plumbing, default byte-identity, and a
swap test proving EXACTLY the 64 value bits move).
RERUN-B5 VERDICT CARD (next user boot): args AOC_ARCHETYPE_DRIVE TRUE AOC_BCI_IDENTITY TRUE
AOC_DUMP_CS TRUE AOC_RPC_HUNT TRUE -> expect 'PROFILE-AT-SPAWN class=Mage' + 'CLASS-ROW 0x000062CEC52C567F
(Mage)' + 'BCI IDENTITY ON: writes Race=3 (SIP 10, 4b) + Gender=1 (SIP 11, 2b)' -> the window should read
FEMALE RENKAI MAGE. The 3D BODY stays KaeM (the r131 body closure STANDS - no body claims ride this fix);
the held-item/appearance sync law (mirror seed) is untouched.

NAMED WATCH-ITEM (this boot's log, new only because it covers the CREATION moment): the client logs x2
'FCharacterReadonlyDescriptor::Validate, Invalid CharacterRecordRevision' (characterRecordRevision:0,
LogAoC_Character Warning, CreateCharacterReplyCallback, frame 870). Our reply protos never stamp a
revision (no Revision field exists in any ported ics_*.proto) and archived pre-r139 logs simply never
covered a creation. NOT the label carrier (TESTVEKMAGE rode the same invalid descriptor yet B10/r129
header read 'Vek' from the replicated BCI) - but if the RERUN-B5 class label still reads Bard despite
the Mage CLASS-ROW line, THIS is suspect #1 (dig: which wire field becomes CharacterRecordRevision).

RERUN-B5 LIVE RESULT 2026-12-20 (stamp r139): **PASS** - RenKaiMage replayed, window lists race and class
correctly; the user's eyes are the verdict, the audit agrees (zero wire-error tokens, one Welcomed, ~100 s
in-world). Both r139 laws CONFIRMED LIVE. The watch-item stayed quiet (creation-callback-only, as predicted -
no creation that session). FLIP EXECUTED (r140, 2026-12-20, user word): AOC_ARCHETYPE_DRIVE and
AOC_BCI_IDENTITY now DEFAULT ON - gate-OFF on a non-Bard row would emit a WRONG identity by design (Bard
class row + Kaelar/Male label defaults), while a Bard row resolves to the captured constants and stays
byte-identical; =0 restores the old shape per gate. WORLD carrier stays OFF (body chase closed at r131).
