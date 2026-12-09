# Plan: Generic Ability Catalog (store everything, consume generically)

> **Status:** **ACTIVE (r121 + r121b, 2026-12-08) — M1–M4 SHIPPED GATE-OFF.** The whole spell/ability
> pipeline behind ONE design catalog: dbc extraction -> `src/Aoc.Server/SeedData/abilities.json`
> (artifact, CHECKED-IN SeedData dir — NOT the git-ignored runtime `data/`) -> SQLite Abilities
> table (runtime store) -> `AbilityCatalog` snapshot (read path)
> -> the per-cast seams. Flip policy: the seam gate `AOC_CH77_COOLDOWN_FROM_CATALOG` ships
> DEFAULT OFF (baseline byte-identical); the USER live run arbitrates, then flip-on is owed.
> Kill-switch `AOC_CH77_COOLDOWN_FROM_CATALOG=0` restores the baseline; the explicit
> `AOC_CH77_COOLDOWN_SECONDS` knob BEATS the catalog (the r119 120 s discriminator stays
> available). Catalog presence itself is inert until the gate arms (the import is a pure store
> write). M5 bank (below): the IDB property-schema dig, per-archetype emission, the expression
> evaluator, tooltip consumption. **r121b (user decision): importing is a ONE-SHOT trigger, not
> boot behavior** — `dotnet run --project src/Aoc.Server -- import-abilities [path]` imports and
> exits before any port binds (exit 1 = artifact missing); the server boot NEVER imports, it only
> reads the store (+ prints a hint when the table is empty). Re-run the command after each
> artifact regeneration (idempotent upsert).

## 1. Why

The ch77 gameplay-reply program (CLOSED r120) resolved the cooldown MECHANISM but the DURATIONS
are one hardcoded 8 s for every spell (`GameplayCooldownReplyEmitter.DefaultCooldownSeconds` —
its own comment named this seam), `Abilities.BarCooldownAbilityIds` is a single Quick Wit row,
and the design facts (name/description/cooldown) lived nowhere in the emulator. The user's
observation 2026-12-08 settled where they live: the client tooltip shows description AND cooldown
with our server sending nothing — so the data SHIPS client-side. Program goal: extract the FULL
design catalog, store it generically, and make every spell fact a catalog query instead of a
constant (the grammar-vs-state boundary — the state finally has a home).

## 2. THE EXTRACTION LAWS (r121 research, all byte-verified against the shipped dbc)

Source: GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc (144,085,052
B, magic IDB 0x01 — deliberately un-backticked: DocTests resolves backticked slash-tokens only
inside this repo, and this path lives in the parent asset tree). Loaded by the client's
`CacheDesignDataProvider` per DesignDataSystem.ini. The AssetRegistry carries ZERO
DesignDataRecordContainer assets — ability records were NEVER uassets; this file is the only
home (the old "values not shipped" reading was wrong).

- **THE SECTION TABLE (was the "369-section header, undecoded" since r52): DECODED.** u32@20 =
  369; descriptor table at +56, stride 32: `[16B table FGuid][u32 0][u32 sectionSize][u32 0][u32
  entryCount]`; bodies concatenated from 11,864; sum of sizes ends at 129,008,505 = the record
  store start (both verified to the byte). **THE FGuid MIDDLE-8 BYTES = the `$#typeId:objectId$`
  type id**: sec000 mid8 = 0x198CB7F1DD552CB7 (ABILITY defs, 2,130 entries — the SAME constant
  the wire ch19 AbilityGroupTag carries), sec270 = SkillRank 0x434767EE0D8559EC (1,537), sec272
  = Skill 0x04224F3ACCDD26A6 (80), sec268 = 0x398B1C016570DFDB (1,430), sec273 =
  0x0F0BE778A830D7AC (1,335, the value table).
- **THE RECORD STORE (>= 129,008,505) is dominated by the r52-D STRING-CHAIN framing artifact:
  a chain entry's framed "payload" is frequently the NEXT string** (the r52-D note, confirmed at
  scale: 227,081 of 227,092 store "payloads" pass a printable test). Consequence: a name entry's
  payload counts as its EXPRESSION only when printable text WITH call syntax (`$#` or `(`);
  asset association is POSITIONAL (the store chain order) and labeled as such.
- **THE `$#dec:dec$` REFS ARE RAW GUIDS IN DECIMAL** (verified: the Quick Wit expression's first
  ref = 0x04224F3ACCDD26A6 : 0x5429E4BFDB512A84 — exactly our ch3 SkillRank16 Quick Wit map key,
  `World/LevelingDesignMaps.cs` row 0). The design space is cross-linked in plaintext.
- **THE FTEXT ENTRY SHAPE (display name + description): `[len]name[NUL] [namespace '[HEX32]']
  [key HEX32] [u32 blobLen][blob]`** where the blob is the multi-part tooltip text delimited by
  CR/LF (the 361-byte Quick Wit blob at 667,311). Descriptions are BLOBS, not chain strings.
- **THE ABILITY'S OWN DESIGN GUID IS THE FIRST FAMILY u64 (high16 0x5429/0x542A) AFTER THE
  DESCRIPTION** in the sec000 binary tail (Quick Wit: own 0x5429E58601CD0000 at 667,774; the
  later hits at 24-byte stride are the neighbourhood cross-ref tables). Record KEYS are still
  not stored plain (the r33 finding stands) — guid resolution is therefore CANDIDATE-BASED:
  named constants, then the offset-first window rule; every row carries `designGuidSource` +
  the full candidate list. Artifact stats: 1,032 rows, 202 guid-resolved, 242 display-matched
  (claim-once discipline at the FText-entry and guid level — the extractor pins uniqueness).
- **THE COOLDOWN IS AN EXPRESSION, NOT A FLOAT** — `FAoCAbilityRecordBase` (SDK, size 0x1000):
  `FAoCExpression Cooldown` @0x298, `SharedCooldownTag` @0x2E8, `CooldownCharges` @0x2F0,
  `AbilityName` @0x9F8, `AbilityDescription` @0xA10. Quick Wit's primary expression:
  `const upgraded = GetSkillPurchased(GetInstigator(), $#Skill:0x5429E4BFDB512A84$,
  $#0x398B1C016570DFDB:0x5429E594386B0002$); SelectFloat(upgraded, 2.0, 1.0)`. THE
  FIELD-ATTRIBUTION CAVEAT (M5): WHICH field each named expression feeds lives in the IDB
  property schema (not offline-resolvable yet) — a `SelectFloat` parse is a cooldown CANDIDATE,
  never a verified Cooldown. The hybrid resolution stores expr + parsed base (false-branch);
  the wire knob stays authoritative; the live run arbitrates VALUES, the M5 dig arbitrates LAW.

## 3. Architecture (the user decisions, verbatim intent)

extraction = JSON artifact -> host upsert -> SQLite = the ONLY runtime store -> no emission
path reads JSON or the dbc (the SQLite-over-JSON ruling governs runtime state; the JSON is the
checked-in, diffable hand-off); FULL catalog store + generic consumers; HYBRID cooldown
resolution (store expr + resolved base; simple forms only, evaluator later).

| Layer | File | Role |
|-------|------|------|
| Extractor | `Debugging/dbc_export_abilities.py` | Reads the dbc via the dbc_dump.py scan; emits the artifact; self-certifying pins (Quick Wit expr/refs/display/description/guid, rows >= 1000, determinism via a `--stable` double-run) |
| Artifact | `src/Aoc.Server/SeedData/abilities.json` | schemaVersion 1; sections (all 369 verified), constants (87 ini rows), localizableEntries (2,090), abilities (1,032), skillTablesShapeOnly. CHECKED-IN SeedData dir (.gitignore's `**/data/` would silently ignore a data/ artifact — diffability is the hand-off's whole point); csproj copies it to output for bin-runs |
| Store | `src/Aoc.Store/Ability.cs` | TEXT PK RecordName + unique nullable DesignGuid + typed hot fields + DetailJson (the CustomizationJson precedent); r37 lookup-table conventions, MigrateSchema CREATE TABLE for legacy DBs |
| Store API | `IEmulatorStore.UpsertAbilities` / `GetAbilities` | batch find-then-upsert; AsNoTracking reads |
| Import | `src/Aoc.GameServer/World/AbilityCatalogImport.cs` | JSON -> entity mapping lives C#-side (the Python never owns schema); guid-conflict downgrade (unique-index protection); missing artifact = non-fatal. r121b: ONE-SHOT command — `Aoc.Server import-abilities [path]` imports then EXITS (no ports bound); the boot never imports; path precedence positional > `AOC_ABILITY_CATALOG_PATH` > content-root default; `IsImportCommand`/`ImportPathFrom` are the tested surface Program branches on |
| Snapshot | `src/Aoc.GameServer/World/AbilityCatalog.cs` | immutable index by guid / recordName / classKey; `GetCooldownSeconds`; `ResolvedCooldownRows`; built once at host startup, exposed as `GameServerHost.Catalog` -> `GameServer.Catalog` |
| Seam: duration | `GameplayCooldownReplyEmitter.CooldownSecondsResolved` | PRECEDENCE LAW r121: EXPLICIT knob > catalog base (gate on) > 8 s default; pure core (testable without env) + CLI/env wrapper; source printed in the ADD marker line |
| Seam: triggers | `Abilities.BarTriggerSet` / `TryDetectBarTriggerAbilityId` catalog overload | statics UNION resolved-cooldown catalog rows under the gate; single-pass set scan when extended; baseline fast path keeps exact r112 semantics |
| Seam: names | `Abilities.GetDesignAbilityName` catalog overload | catalog DisplayName first (diagnostic only, ungated-safe) |

Truth lines: `[IMPORT] ABILITY CATALOG: N rows from path (X guid-resolved, Y cooldown-resolved,
Z conflicts downgraded) - server NOT started` (import mode only) + `[HOST] ABILITY CATALOG - N
rows, X guid-resolved, Y cooldown-resolved` (store-state, host ctor, every boot) + `[HOST]
ABILITY CATALOG: store EMPTY ...` hint (server mode, empty table) + `FROM_CATALOG=ON/off` on the
EFFECTIVE COOLDOWN line.

## 4. Verification (offline, all green at ship)

- Extractor: two `--stable` runs byte-identical (sha256 pair) + the built-in pins.
- `Store 9/9` (3 new: round-trip, update-in-place, unique-when-present) — see STATUS Test status.
- `src/Aoc.GameServer.Tests/AbilityCatalogTests.cs` (16): snapshot indexing, import mapping +
  DetailJson verbatim + conflict downgrade + missing-file tolerance, the PRECEDENCE matrix
  (gate off/on x knob x resolved/unresolved x null catalog), trigger-set extension, catalog-first
  naming, and the r121b import-command surface (token detection first-position/case + positional
  path precedence). No env mutation (pure-core design). The r121b command itself was SMOKE-VERIFIED
  offline: the built exe `import-abilities` imported 1032 rows / exit 0 / no port bound;
  `import-abilities ./nope.json` -> NOT FOUND / exit 1.
- Default path byte-identical: the gate defaults OFF; the existing 736-test suite covers the
  baseline emitters unchanged.

## 5. OWED: the live run (USER)

1. ONCE (no server running): `dotnet run --project src/Aoc.Server -- import-abilities` ->
   `[IMPORT] ABILITY CATALOG: 1032 rows ... - server NOT started`.
2. Plain boot -> stamp r121b + `[HOST] ABILITY CATALOG - 1032 rows, ...` (no import happens at
   boot; an EMPTY hint line means step 1 did not land on this DB).
3. ONE run with `AOC_CH77_COOLDOWN_FROM_CATALOG 1`: cast Quick Wit; the ADD line prints
   `src=catalog` and the bar sweep should equal the catalog base (1.0 s unpurchased / the
   SelectFloat branch reality — WATCH: 1 s is short; if the bar shows the client-native sweep
   instead, the client may be self-driving from its OWN dbc read, which is itself the finding).
Then flip-on decision on the user's word (feat/docs split).

### 5a. RUN DONE (2026-12-08, stamp r121b, `AOC_CH77_COOLDOWN_FROM_CATALOG 1`)

MECHANISM PASSED: import command + boot truth lines verified; both carriers (ch19 + ch77) consumed
the ADD (`src=catalog seconds=1.0`), the bar swept EXACTLY the pushed 1.0 s, expiry REMOVE landed,
client log clean (`FastArrayDeltaSerialize ... CooldownInst ... Reading`), profile = baseline.
Client authority confirmed once more: our push IS the bar sweep.

THE FINDING (attribution MISS): the sweep we should push is the client-native **8 s** — the
USER-MEASURED native Quick Wit sweep (r111; pinned in `GameplayCooldownReplyEmitter.cs:100-103`
"the user measured (8 s)"), yet no 8.0 exists anywhere near the QW record (float32-scanned the
store-record +/-4 KB and the FText window: only the expression's 1.0f @667686 / 2.0f @667819).
=> `SelectFloat(upgraded, 2.0, 1.0)` is NOT the Cooldown field (probably a duration/scale).
GATE STAYS DEFAULT OFF: pushing a mis-attributed value is worse than the knob default. The M5 dig
is now the CRITICAL PATH for correct durations, and the flip decision is parked behind it.

FOLLOW-UP DISCRIMINATORS (cheap -> heavy):
- D1 DONE 2026-12-08 (user read, gate OFF): the Quick Wit TOOLTIP shows **8 s**. => the true
  Cooldown evaluates to 8; our SelectFloat 2.0/1.0 is definitively NOT it. THE 8 IS NOT IN THE
  PLAINTEXT: '8.0' ASCII = 0 hits in all four QW-adjacent windows; no f64 8.0; no i32 8000 ms;
  the only f32-8.0s in sec000's nearby body sit 6-13 KB away (neighbor records). The QW record
  tail (raw dump 667,660..667,900) is a BINARY property stream: 24-byte [guid][typeId] cross-ref
  entries (mid8 = the ABILITY type id; QW's own guid at 667,774) + typed 67/99-byte chunks -
  schema-encoded, needs D2 (runtime read) or D3 (IDA) to decode. ALSO: no GCD/cooldown setting
  exists in ANY exported config (DefaultCombat/DefaultGame/etc.) - the 8 is design-data, not config.
  NOTE: our 8 s knob default now PROVABLY matches the true per-ability value for Quick Wit - the
  r120 baseline is correct-by-measurement for the one ability on the bar.
- D2 PARTIAL CLOSED STATICALLY (2026-12-08 night, IDA session 59cbc151 + SDK header + the user's
  FULL TOOLTIP read: Cost 5 Mana / Range 30m / Cooldown 8s / Cast 1.1s):
  (a) SCHEMA CORRECTED: `GlobalCoolDown` is a FLOAT at ABaseCharacter+0xBE8 (SDK classes header; the
      UE4SS object dump lists it as BaseCharacter:GlobalCoolDown FloatProperty) - NOT a component
      double; the earlier "+0xCE0 double" reading was the delegate REGISTRATION misread
      (sub_5CCE8C0 = the AoCAbilityComponent class/delegate registration, its 3296/8 args are NOT a
      member offset). Both failure types exist: EAbilityFailureType InCooldown=20, InGlobalCooldown=21.
      => Q1 ANSWERED: YES - per-ability Cooldown AND a character GlobalCoolDown co-exist by design.
  (b) LIVE-WRAPPER RETRACTED: the map-walk "record" REC (vptr = off_B09F1A0) is the script PARAMETER
      FRAME, not FAoCAbilityRecordBase - the thunk sub_5CD4120 literally builds it (v13[0] =
      off_B09F1A0). The zeroed +0x298 zone / "no 8.0 in record" reads were offset-space nonsense.
  (c) MECHANISM CRACKED: the UI thunk ends *a3 = (*(a1_vtable + 0x650))(component, v9) where v9 =
      the REAL record (extracted from the param frame); sibling thunk sub_5CD4250 -> sub_6BA59E0
      reads record+0x398 (= SDK bPersistCooldown, schema MATCHES live) and passes record+0x3A0
      (SuppressCooldownInUI expr) into the expression evaluator sub_6089080. Cooldown values are
      COMPUTED from FAoCExpression bytecode (SDK: Cooldown @0x298 is an FAoCExpression 0x50 bytes,
      CooldownCharges @0x2F0 likewise) - the constants live in compiled expression objects, never
      plain in the record. The r111 8-s measurement and the tooltip 8s are the same evaluation.
  (d) THE 8 IS NOT QW-ABILITY DATA (Rosetta-stone sweep with the four tooltip numbers): no f32/f64
      for 1.1 / 30.0 / 5.0 anywhere in the QW record window +/-30 KB (only f32 8.0s sit 6-13 KB away
      in NEIGHBOR records); Quick Wit has NO named cooldown expr while sibling abilities DO
      (Ranger_Headshot_CD, Summoner_DimensionalBolt_Cooldown - 921 Cooldown-named entries scanned);
      'GlobalCoolDown' appears 0 times in the dbc => NOT design data: it is the native/character-
      level default. LEADING ANSWER: Quick Wit carries NO per-ability cooldown override and the 8 s
      = the character GlobalCoolDown. Consequence: the exported QW row (cooldownSecondsBase 1.0,
      exprFieldAttribution unverified) is mis-attributed rank-scaling, and our knob default 8.0 is
      CORRECT-BY-MECHANISM (it is the GCD), not just by measurement.
  REMAINING LIVE (one hover, blink-short; client stopped 2026-12-08 evening - resume protocol):
  re-read base; BP (software) at base+0x5CD4120 (UI cooldown thunk, fires on tooltip); on hit:
  a1=component -> [a1+0x468]=OwningChar -> float at char+0xBE8 (GlobalCoolDown; expect 8.0); step
  over the [vtable+0x650] call -> xmm0 = the evaluated cooldown (expect 8.0); rdx=v9=the REAL
  record -> +0x2E8 SharedCooldownTag (expect NAME_None), +0x340 bOverrideInitialCooldownCharges,
  +0x2F0 CooldownCharges expr presence (Q2 closure: single activation). Delete BP, resume.
- D3 (offline, heavy): IDA `CacheDesignDataProvider` record-deserialization schema dig - NEW
  ANCHORS: the evaluator sub_6089080 + the field slot table (0x298/0x2F0/0x348/0x3A0 exprs) let the
  bytecode for the Cooldown slot be decoded from the sec000 binary property stream directly.

## 6. M5 bank (this program's follow-ons)

1. **IDB property-schema dig** (THE law unlock — now CRITICAL PATH per 5a; NIGHT UPDATE: the
   live-read target moved - read the record handed to the UI thunk (v9 at base+0x5CD4120), NOT the
   provider-map wrapper; field-attribution decoders: evaluator sub_6089080 + SDK expr slots
   0x298/0x2F0/0x348/0x3A0): decompile the client's
   `CacheDesignDataProvider` IDA-side (the idc symbol files at the parent root) to decode the
   record-key encoding + the field-name -> expression mapping. Closes `exprFieldAttribution: unverified`
   + resolves more guids than the window heuristic. SECOND-ORDER: if per-ability overrides really are
   the rare case (QW evidence), the server needs a CHARACTER-level GCD source (native default 8.0 =
   our knob) + per-ability override only where an expr exists - the emitter precedence already fits. DESIGN FACTS ALREADY ESTABLISHED offline
   (2026-12-08 name scan, 203,892 chain names parsed with the corrected [u32 len-INCLUDING-NUL]
   framing): the GCD concept EXISTS in design but prototype-only (`GCD_Prototype`,
   `oGCD_Prototype`, `Prototype_Assassin_oGCD`); Quick Wit has NO Charge/Recharge sub-records
   (contrast `Cleric_Mend_Recharge[_Apply|_UNUSED_ATM]` and the Mage's `Arcane Empowerment /
   Consuming Arcane Charges` localization) — QW is likely single-activation, but CooldownCharges
   is a typeless scalar in the dbc so only D2 reads it for certain. The bare `*_Cooldown` records
   (Ballista/Cleric_Mend/ANV_*/ED_*) are conditional/event-script records, NOT ability fields.
2. **Per-archetype emission**: generate `ActionbarSlotTable.DefaultBardBar`, the
   `LevelingDesignMaps.BardFixtureState` rows, and the `ComponentChainEmitter` KnownAbilities
   lists per archetype FROM the catalog (wire-risk: block geometry like AbilityBlockBits is
   capture-pinned for the 57-row bard list — re-derivation needed per list size).
3. **Expression evaluator** for `SelectFloat(GetSkillPurchased(...))` riding our own
   SkillTreePurchases state (the upgraded branch).
4. **Stat-delta rows** on real gameplay events keyed by catalog design ids.
5. **Tooltip consumption**: the artifact already carries description + icon; the UI-side use is
   the client's own (no wire work) — keep the fields for parity + diagnostics.
6. **More guid resolution** as the sec000-window law refines (ambiguity list per row today).

## 7. Kill-switch / gate ledger

| Gate | Default | Effect |
|------|---------|--------|
| `AOC_CH77_COOLDOWN_FROM_CATALOG` | OFF | per-cast duration + extended trigger set from the catalog; =0 byte-identical baseline |
| `AOC_CH77_COOLDOWN_SECONDS` | unset (8 s) | EXPLICIT beats the catalog always (the r119 discriminator) |
| `AOC_ABILITY_CATALOG_PATH` | SeedData/abilities.json | fallback path for the ONE-SHOT `import-abilities` command (a positional arg beats it); the boot never imports; missing = non-fatal |
| `import-abilities` (command, not a gate) | n/a | r121b: one-shot store seeding — `Aoc.Server import-abilities [path]` imports + exits before any bind; exit code 0/1 |
