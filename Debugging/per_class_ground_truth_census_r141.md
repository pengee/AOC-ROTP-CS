# r141 — Per-Class Ground-Truth Census (offline)

**Date:** 2026-12-19 · **Author:** r141 census passes 1–9 (offline only, no runtime/UE4SS)
**Question:** for each emission surface (action bar layout, per-class stats, GCD, progression/leveling),
does authentic per-class data exist in readable offline sources, so `ArchetypeProfile.cs` emission can
be swapped from fixtures to ground truth?
**Sources:** `CacheDB.dbc` (`D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc`,
144,085,052 B; section region 0–129,008,505, named record store from 129,008,505 — 294,627 named records),
asset dump (`Extracted/Exports/AOC/AssetRegistry.json`, 158,012 ObjectPath entries; `Config/`), and
`Config/DefaultAoCRecordConstants.json`.

**Numbering law used throughout:** *anchor idx = header idx − 1* (the anchor typeHash table skips the
ABILITY section). The task doc's “sec idx 43” = anchor[43]. All section references below are **anchor** indices.

## Scripts (rerunnable; `python -I -X utf8 Debugging\<name>.py` from `AOC-ROTP-CS/`)

| Script | Output | Did |
|---|---|---|
| `r141_census_sections.py` | `output/r141_census_pass1.txt`, `r141_sections.json`, `r141_sec_strhits.json`, `r141_namehits.json`, `r141_typeid_semantics.json` | both section tables (header: 369 u32@20, stride 32 @+56, mid-8 FGuid = typeId; anchor: QQQI [typeHash\|off\|size\|count] ×368 via 0xB93D5E4BADCBD1A); keyword census; `$#typeId:objectId$` semantic join |
| `r141_census_deep.py` | `output/r141_census_deep.txt` | bar/preset name sweeps, GCD sweep, SEC24/43/9 co-occurrence |
| `r141_census_decode.py` / `_decode2.py` | `output/r141_census_decode.txt` / `_decode2.txt` | SEC43 trailing-key row law; SEC24 windows; corrected co-occurrence; E5 StartingStats/curve chain window discovery |
| `r141_census_startstats.py` | `output/r141_census_startstats.txt` | F1 StartingStats chain decode + section attribution; F2 full SEC24 row decode with named abilities; F3/F4 stat+skill ref naming; F5 curve-table framing |
| `r141_census_stats_decode.py` | `output/r141_census_stats_decode.txt` | G1 full hex of anchors 289/290/291 (StartingStats BASE/CLASS/RACE); G2 row-ref target probes; G4 StartingEquipment occurrence census; G5 skill-id file hits |
| `r141_census_final.py` | `output/r141_census_final.txt` | H1 keyed-header test (negative), H2 mystery typeIds, H3 expr-name test (negative), H5 “Action Bar” tooltip texts |
| `r141_census_matrix.py` | `output/r141_census_matrix.txt` | anchor[171] identity: stat-curve statement table geometry (I1/I2); I3 grouping aborted (not verdict-relevant) |
| `r141_census_assets.py` | `output/r141_census_assets.txt` | AssetRegistry bucketed keyword classification |

## Verdict table

| Surface | Verdict | Ground truth that exists | What’s missing |
|---|---|---|---|
| **Action bar layout** | **DEAD** (as data) → **CURATABLE** | Per-class **ability grants** exist: SEC24 class rows w/ named ability sets; SEC43 trait-skill refs per class; wire bar-row form is proven (AbilityId/SkillRankId pairs) | No bar/preset/slot table exists anywhere (16 name patterns × 0 hits, dbc + assets). Slot→key mapping is client input (`IA_ActivateHotbarSlot1..N`). Bars are user-dragged per in-game tooltip. |
| **Per-class stats** | **AUTHENTIC — tables located; 90% decoded** → **SUPERSEDED 2026-12-21 (r143): CLOSED NEGATIVE** — the located tables carry NO per-class numerics (CLASS x8 / RACE x9 rows = design ids + localized-string refs, all-zero payloads; the fixture six occur nowhere in the file). The six values are SERVER-SIDE data; swap-point seam shipped (`World/StartingStatsKit`). Evidence: `Debugging/stats_per_class_r143.md` | `StartingStats` BASE(1 row)/CLASS(8)/RACE(9) tables = anchors **289/290/291**; all 18 design ids resolved by chain; stat row table anchor[2] (732 rows) names STR/DEX/CON/INT/WIS/MEN; stat-scaling curve table anchor[171] (3,679 rows) holds per-stat f32 keyframe runs | CLASS-row literal values still behind an undecoded pool-reference law (RACE-row refs decode to 24 B typed entries; CLASS-row refs point into a string pool — see Open items). Class↔CLASS-row pairing is order-inferred, not name-joined. |
| **GCD** | **DEAD** | Per-ability cooldowns exist as **compiled expressions** (11 `Get(Initial\|Remaining)AbilityCooldown` call-sites on ABILITY rows) | No global-cooldown data: `GlobalCool*`/`Global Cool`/`globalcooldown` = 0 hits file-wide; the 8 s GCD is a client CDO constant (`ABaseCharacter+0xBE8`). Nothing per-class to extract. |
| **Progression / leveling** | **CURATABLE — global curves AUTHENTIC** | Track-level curves exist with decoded framing: `Adventuring/Gathering/Crafting/Processing/Weapon_LevelUpCurve`, `Adventuring_HourPerLevelCurve`, `Adventuring_BaseXP_T1/T2/T3(_Novice)`, `Base_Kill_XP`, `Base_Quest_XP`, `Experience_LevelDiff_*` in curve table anchor[295] (th 0x61A95485CA13E0CE, 122 rows, `EvalCurve`×447); per-class **trait-unlock stages** in SEC43 | No **per-class** XP curve exists (curves are per-track, global). Per-class seed table = curation. |

## 1. Action bar — DEAD as data, curation inputs listed

**Negative census (whole-file, case-insensitive ASCII sweep — `r141_census_deep.txt` S1):**
`StarterAbilit, StartingAbilit, DefaultAbilit, DefaultBar, DefaultActionBar, StarterBar, InitialBar,
BarPreset, ActionBarPreset, ActionbarPreset, QuickbarPreset, DefaultHotbar, DefaultSlots, SlotPreset,
DefaultKeybind, StarterKit` → **all 0 hits**. Only survivors: `ActionbarSlotIndex` (a **BotConfig** field,
payload `ActiobarIndex` — headless-worker AI, not player data), `ArchetypeBar` ×4 (substring collision
inside `TUI_Icon_ArchetypeBard` — icons, not bars), `GCD_Prototype` (a test montage).

**Client-model proof (text, section region @102,947,464, `r141_census_final.txt` H5):**
> “…Skill Book. They define your combat role. **Drag to your Action Bar to equip.**”

Exactly 2 `Action ?Bar` strings exist in the whole dbc (the other is mount tooltip text); `hotbar`/`spell bar` = 0.

**Asset side (`r141_census_assets.txt`):** ActionBar 130 paths = 74 `/Game/Input/InputActions`
(`IA_ActivateHotbarSlot1..N`, `IA_ActionAttack1`, `IA_ActionGuard` — key bindings only) + 47 `/Game/UI/Widgets`
(presentation) + textures + `EnumST_ActionBarHudEditorNames` (display-enum string table). Hotbar 67 = all
InputActions. Quickbar/ClassStat/StartingStat/GlobalCooldown = 0. Loadout 16 = **vehicle** loadouts
(Caravan/Caravel/Skiff). Preset 42 = character-creator face presets + fog volumes. **No per-class bar
data asset exists.**

**Excluded red herring:** anchor[9] (th 0x18A787E74EF46378, 6,424 rows, 4 MB) carries all 8 class ids
595× — probed directly: contains **zero** ability/skill ids (bar-ability, Quick Wit, Fireball all absent),
zero printable strings, only repeating typed refs (`0x6330C26F1664`, `0x632B212287…` ≈ SEC43-type refs).
It is some generic class-tagged config table, **not** a bar/ability table.

**Curation recipe (bar):** compose bars from authentic *grants*, not a layout:
1. SEC24 (anchor[24] th 0x7B15E94E64DC37E7, 25 rows) per-class ability sets — see §2 for named sets.
2. SEC43 (anchor[43] th 0x2B2122875FCEE9FA, 16 rows) trait skill refs per class — see §4 pairing table.
3. Emit wire form already proven on the Bard bar (e0 AbilityId `0x5429E58601CD0000` / SkillRankId
   `0x5429E58602DA0005`); design id = dbc id ≪ 16.
4. Slot indices 0..N follow the input-action count; default fill order is a **design decision** (no ground truth), keybinds live client-side.

## 2. SEC24 = per-class template rows (named ability sets)

Full row decode, `r141_census_startstats.txt` F2. Section @12,102,675, 25 rows; class key ends each row
(trailing-key law); group order **Mage, Ranger, Tank, Fighter, Cleric, Bard, Summoner, Rogue**:

* **Ranger row** (seg 0x668–0x878): 9 distinct abilities — AirStrike `0x6308DFAC567A`, Headshot
  `0x5429E4BFC8C40000`, HuntOfTheBear `0x5429E48C65600516`, Barrage `0x5429E4CAA9810030`, Disengage
  `0x5429E49DC1F3136B`, Snipe `0x5429E532674E0000`, ThunderingShot `0x5429E4D3C4260F8F`,
  EnhanceArmament_Weight `0x5429E4A8441887CF`, RainingDeath `0x5429E4DB7A9A0195`.
* **Mage rows** (0x32c, 0x14d8, 0x187c): ArcaneVolley `0x5429E3D8FABC0004`, BallLightning
  `0x5429E3FCDFF70000`, Fireball `0x608AC39A5678`, Blizzard `0x5429E3D8F8DA0003`, Frostbolt
  `0x5429E3D7E44E0000`, MagmaField `0x5429E40078EB0000`, GlacialVortex `0x5429E400BFD10000`,
  ChainLightning `0x5429E3D8EC3E0001`, +`0x5429E3D9148E0000` (unnamed).
* **Tank/Fighter/Cleric/Bard/Summoner/Rogue rows**: byte-identical 528 B copies of the **Mage template
  set** → this build's rows for those classes are placeholder templated data (curation opportunity, not
  authentic per-class content).
* Every row carries stamina refs: `0x5429E4778C77030C` = “amount of stamina passively regenerated every
  second”, `0x5429E671574D01B4` = “maximum amount stamina” (F3, via anchor[2]); both wire-emitted at 100.0.

Names come from `src/Aoc.Server/SeedData/abilities.json` designGuid catalog.

## 3. Per-class stats — StartingStats tables (AUTHENTIC, geometry nailed)

**Tables (G1 full hex in `r141_census_stats_decode.txt`):**

| anchor | typeHash | rows | file off | size | meaning |
|---|---|---|---|---|---|
| 289 | `0x135D2B042D06AC1F` | 1 | 101,679,133 | 48 | `StartingStats` BASE |
| 290 | `0x7E8E3E7C3FF6A339` | 8 | 101,679,181 | 444 | `StartingStatsClass` |
| 291 | `0x479F50B7B04DE0D6` | 9 | 101,679,625 | 504 | `StartingStatsRace` |

Row layout: 56 B stride; 6 B design id + zero pad; u32 pool refs at +16 and +28. BASE row first 24 B =
seven u32 `10` values (`0a 00 00 00`×7 — base stat allotment candidates).

**Design-id join (F1, record-store chain @141,888,610–141,889,507):** the chain of names
`StartingStats_106058590475896 → StartingStatsClass_* ×8 → StartingStatsRace_* ×9` resolves every name to
the exact row id, e.g. `106058590475896 = 0x6075B09C5678` (BASE); CLASS rows `0x6075B0D1 5679 …
0x6075B1D2 5680`; RACE rows `0x6075B212 5681 … 0x6075B2D7 5689`. Section attribution: 18/18 ids found in
their expected anchors (full u64 and 6 B tail). After the last RACE chain entry sits the race display name
`Riverlands_Sanctus` (@141,889,507) — race names live adjacent (individually unpaired).

**Class↔CLASS-row pairing (INFERENCE, med-high confidence, flagged):** row-tag sequence is contiguous
across the three tables (BASE 5678, CLASS 5679–5680, RACE 5681–5689) mirroring the SEC43 class-key run
(Ranger `…5678` → Mage `…567F`); if rows were created in XClient enum order the CLASS rows are
Ranger,Bard,Cleric,Fighter,Rogue,Summoner,Tank,Mage. Verify by extracting row values and matching against
the boonthug Bard fixture (§ stats below), or via the pool refs once the law is pinned.

**Payload law status:** RACE-row refs decode: @0x1cc68d holds 24 B typed elements
`[u16 idx][6 B id e.g. 0x5429E8B081B7][8 B typeId 0x32F75D59D9DBA70D (anchor[1], 3,608 rows)][u16 0x0063][u32 small value 0–2]`
= per-race stat-bonus entries; RACE-row ref @0xc48b20 uses inline type `0x63244C80FFFAF093` (no table of
its own). CLASS-row refs (0xc489c6+, 0x140379+) land inside localized-string entries (“…Rock Elementals”,
“Power Transmutation”) → my +16/+28 pointer law is **unconfirmed for CLASS rows**; the literal per-class
six values (fixture: STR 30 / DEX 24 / CON 24 / INT 30 / WIS 60 / MEN 36, records `0x634D499C567C/7A/7B/
7F/7D/7E`) are therefore **not yet extracted offline**. One more geometry pass on anchor[290] + the
0x1C0000/0xC48000 pool spaces should close it (Open items #1).

**Stat vocabulary (AUTHENTIC):** anchor[2] th `0x4A74AE5ED850DC97`, 732 rows, `GetConsumedItemStat`×130 —
E3 paired wire keys ↔ descriptions (STR/DEX/CON/INT/WIS/MEN + Toughness/Stability/heat; labels may be
off-by-one-row). Level-scaling: anchor[171] th `0x4204C583C898DFDF`, 3,679 rows, 1.5 MB — per-statement
runs of stat-family ids (incl. all six wire stat ids + `0x634D49E35680`, `0x634D4A1D5686`,
`0x634D486D5679`) followed by duplicated f32 keyframes (10,10,12,12,…,30,30 / 1.0×n / 2…7); no
expression refs = pure data (identity by geometry).

**StartingEquipment:** 8 names (`Mage/Bard/…_StartingEquipment`) exist exactly once each, **only** in the
record-store name chain (all hits 0x8750c6a–0x8750d33; 0 in section region; keyed-header test negative) —
names without extractable item payloads offline → equipment lists are curation.

## 4. SEC43 trait-skill pairing (corrects pass-4 stage-window attribution)

Each SEC43 class display row (`<Class>_Name/_Subheader/_Trait_Name_N` texts) ends with class key
`0x62CEC1ED..C52C…5678..567F`. Its stage segments (ending in shared key `0x62D14D5B567A`) carry
**Skill-typed refs** (Skill table = anchor[271] th `0x04224F3ACCDD26A6`, 80 rows — matches
`dbc_export_abilities.py` law). Naming by text adjacency (each id has exactly 2 file-wide hits; F4) is
authoritative and **shifts one pass-4 guess**:

| Skill id | Trait text | Class |
|---|---|---|
| `0x5429E4BFDB512A84` | Ranger_Trait_Description_4 | Ranger (pass-4 had Bard — **corrected**) |
| `0x0000619281D956AD` | Bard_Trait_Description_4 | Bard (pass-4 had Cleric — **corrected**) |
| `0x5429E53CDF930126` | Fighter_Trait_Description_3 | Fighter (pass-4 had Rogue — **corrected**) |
| `0x5429E526AF120B24` | Rogue_Trait_Description_4 | Rogue (pass-4 had Summoner — **corrected**) |
| `0x00006192820256AE` | Summoner_Trait_Description_4 | Summoner (pass-4 had Tank — **corrected**) |
| `0x00006192747B5679` | Tank_Trait_Description_4 | Tank (pass-4 had Mage — **corrected**) |
| `0x0000620E5A965678` | Cleric_Trait_Description_3 | Cleric |
| `0x5429E45B7A3008DB` / `794608D8` | Mage_Trait_Description_2 | Mage |

(These are wire ids ≫16 — raw dbc values as stored.)

## 5. GCD — DEAD, census of the search

Patterns swept whole-file: `[Gg]lobal[Cc]ool` 0, `Global Cool` 0, `(?i)globalcooldown` 0 (deep S3).
`GCD` 24 hits, all test/dev content: `GCD_Prototype` montage ↔ `EComboButtons::BUTTON_Attack1` and
`Prototype_Assassin_Penumbra`; `/NPC/PCRaces/Bandits/BanditCaptain/GCDTest/…` montages
(`_NoGCD`, `_OnlyGCD`, `_GCD+FollowThrough`). Asset side: same GCDTest BPs + random-GUID folder collisions;
no data asset. Per-ability cooldowns are **compiled expressions** (11 `Get(Initial|Remaining)AbilityCooldown`
call-sites on ABILITY typeHash `0x198CB7F1DD552CB7` — e.g. Disengage, Frostbolt, Fireball objects), per the
r121 D2 expression law. The client's 8 s global cooldown is a CDO constant (`ABaseCharacter+0xBE8`) —
fixture territory; **no authentic per-class GCD exists**.

## 6. Progression — global curves authentic; per-class seed curatable

Curve table anchor[295] th `0x61A95485CA13E0CE`, 122 rows @101,683,428 (84 KB), referenced by
`EvalCurve`×447 expressions (semantic join). Chain window @141,890,129–141,892,500 names the tracks:
`Adventuring_LevelUpCurve`, `Adventuring_HourPerLevelCurve`, `Gathering/Crafting/Processing/Weapon_LevelUpCurve`,
`Adventuring_BaseXP_T1/T2/T3`, `Adventuring_BaseXP_T1_Novice`, `Base_Kill_XP`, `Base_Quest_XP`,
`Base_HPTarg`, `Experience_LevelDiff_*`, `Player_Base_Attrib_* ×6`, `Player_Base_MaxHealth/MaxMana`.
Row framing sample decoded (F5): curve id `0x5429E6F082140000` @secrel 0xeb8e with pool ptr
`0x00C49635`, count u32 7, then f32 keyframes (1.0, 1.5, 5.0 …) — keyframe extraction is a straightforward
follow-up. Asset counterparts confirm track-only design: `/Game/DesignAssets/Artisanship/{Crafting,
Gathering,Processing}LevelUpCurve` (3 assets; `XPCurve`/`BaseXP`/`LevelCurve` = 0). **No per-class XP curve
exists** — the Bard `LevelingDesignMaps` seed is and stays curation; the authentic global Adventuring curve
can replace it (single table, not per-class). Per-class unlock **stages** are authentic in SEC43 (§4).

## Recommended implementation sequence (future rounds — no code now)

1. **Stats** (closest to done): one geometry pass on anchor[290] CLASS rows + pool law (mirror the RACE
   24 B element law at the 0x1C0000-space refs); validate against the boonthug Bard six
   (STR30/DEX24/CON24/INT30/WIS60/MEN36); confirm/refute the enum-order pairing; then swap
   `BaseCharacterStatOps` fixture records to table-driven values keyed by class design id.
2. **Bar grants**: SEC24 Ranger/Mage named sets + SEC43 trait skills → per-class “known abilities” emission;
   curate slot fill order client-style (drag law = any layout is legal); keep wire form
   (AbilityId/SkillRankId, id = dbc≪16).
3. **Progression**: extract Adventuring_LevelUpCurve keyframes from anchor[295] (replace FFMap window-B
   Bard placeholder with the global authentic curve; per-class deltas stay curated).
4. **GCD**: keep client CDO constant (8 s) — nothing to swap.

## Surprises / corrections to prior assumptions

1. **Class attribution of SEC43 stage skill refs was off by one row** in pass 4; text-adjacency pairing (§4) corrects 6 of 8.
2. **SEC24 rows are templated placeholders** for 6 of 8 classes (Mage set copy) — only Ranger (and Mage
   itself) has differentiated abilities in this build. “Per-class ability bar content” is largely *not*
   authentic yet in the client data either.
3. **A dedicated StartingStats BASE/CLASS/RACE table triple exists** (anchors 289/290/291) — pass-2 had
   declared the trail cold at the chain names; the chain's decimal ids *are* the row ids (`0x6075…5678+`).
4. anchor[171] is a giant per-stat **curve statement** table — earlier f32-co-occurrence near stat ids is
   level-scaling, **not** starting values (guards against misreading 30/36/60 as seeds).
5. The GCD asset hits are literally the developers' own GCD experiment BPs (`NoGCD`/`OnlyGCD`) — mechanic
   is engine-side config, confirming DEAD.
6. `ArchetypeBar` “hits” were substring collisions inside `TUI_Icon_ArchetypeBard` — beware naive greps.

## Open items (verdict-independent follow-ups)

1. CLASS-row literal six values: pin the anchor[290] ref law (string-pool landing suggests the +16 field
   is a *name* ref for these rows; the numeric payload likely sits in the 0x1C0000-space like RACE).
2. RACE row ↔ race name pairing (display names adjacent in the chain window, e.g. `Riverlands_Sanctus`).
3. anchor[9] (4 MB, 6,424 rows) identity — excluded from bar/ability/stats evidence (no ability ids,
   no strings, class-id co-occurrence only); likely NPC/spawn config, unproven.
4. `0x5429E3D9148E0000` (9th Mage-template ability) unnamed in `abilities.json`.
