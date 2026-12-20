# r141 — Per-class starter gear from CacheDB.dbc (sec 289)

Date: 2026-12-20. Round: worn Equipment rows + starting Backpack rows become per-class, driven by
the active `ArchetypeProfile`; Bard byte-identical; no new env gates.
Deliverables: `src/Aoc.GameServer/World/StarterGear.cs` (`GearRow` + `StarterGearKit`), threading
through `StoragePayloadEmitter` / `ArchetypeProfile` / the two production call sites,
`src/Aoc.GameServer.Tests/PerClassGearTests.cs` (45 tests).

Dig scripts (this folder, all `r141_gear_*`): `r141_gear_rows.py` (section locate + row parse),
`r141_gear_rowkeys.py` (key occurrence sweep), `r141_gear_join.py` (record-store class-join attempt),
`r141_gear_5tool.py` (unnamed-tool segment dump), `r141_gear_row0.py` (R0 key sweep),
`r141_gear_final.py` (headers + rid→slot + kit dump → `output/dbc/r141_kit_final.json`),
`r141_gear_hdr.py` (R2 40-byte header raw-confirm + curated-id names).
Machine output: `output/dbc/r141_sec289_rows.json`, `output/dbc/r141_sec161_guid_names.json`,
`output/dbc/r141_name_anchor.json`, `output/dbc/r141_kit_final.json`.

## 1. The source table

`GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc` — 369-section design
cache (u32 section count @20, 32-byte descriptors @56, mid8 = typeHash).

**Section idx 289** (typeHash `0x755EADF869DEF228`, file off 101674564, size 4,565, cnt 8) is the
game's OWN fresh-character starter-kit table. Row header (raw-verified per row, 40–44 B — the key
field's high u16 is stored 6 or 8 bytes wide depending on row):

```
[u32 pad][u48|u64 ROW KEY][u64 0][u32 ptrA3][u32 0][u64 ptrB][u32 entryCount]
```

followed by `entryCount` × 44-byte entries:

```
[u32 SLOT-DESC RID][pad][u64 item design id][u64 0x244FC238C1D3A8B5][u32 99][pad][u64 0x6A09120ECC5D368D][u32 99]
```

`0x6A09120ECC5D368D` = the FGuid mid8 of the item design family (the same provider typeHash the
2026-12-17 live-proven fixture item ids carry); `0x244FC238C1D3A8B5` = the sec161 name-index
typeHash. Item design ids resolve CLIENT-SIDE against this same file — that resolution is
live-proven (r135: worn fixture rows rendered with names/icons in-game), so emitting these ids
generates content the client can name without any server-side data fabrication.

## 2. Row inventory + the class law

Row keys and the r139 CLASS-DISPLAY LAW (`ArchetypeProfile.ClassDisplayRows`, sec 43): design-row
keys in this id-space carry the ECharacterClass ordinal in the low 16 bits (…5678 Ranger … 567F
Mage). Six of the eight kit rows follow it, and the fixture pins the law from the OUTSIDE:

| row | key (u48)        | tail | class (r139 law) | n | worn weapons (slot=id)                                             |
|-----|------------------|------|------------------|---|--------------------------------------------------------------------|
| R0  | *see anomaly*    | —    | **unassigned**   | 13| 17=Rusty Greatsword, 0x1cc117=Splintered Longbow, 15=Rusty Dagger, 16=Splintered Longbow |
| R1  | 0x630F78A65678   | 5678 | Ranger? (legacy) | 12| 15=Splint's Tools, 16=Splintered Shortbow, 17=Rusty Mace           |
| R2  | 0x6311E2B55678   | 5678 | **Ranger**       | 11| 17=Rusty Mace, 15=Brooksteel Hatchet                               |
| R3  | 0x6311E2CB5679   | 5679 | **Bard** (fixture)| 13| 17=Moon Key, 1=Moonlight Bloom, 15=Rusty Dagger, 16=Splintered Longbow |
| R4  | 0x6311E302567A   | 567A | **Cleric**       | 11| 17=Warped Wand, 15=Ruby Powder                                     |
| R5  | 0x6311E337567C   | 567C | **Rogue**        | 11| 17=Warped Wand, 15=Brooksteel Dagger                               |
| R6  | 0x6311E345567D   | 567D | **Summoner**     | 13| 17=Rusty Greatsword, 0x1cc117+Splintered Longbow, 15=Rusty Dagger, 16=Splintered Longbow |
| R7  | 0x6311E351567E   | 567E | **Tank**         | 12| 17=Moon Key, 15=Rusty Dagger, 16=Splintered Longbow                |

EVERY row carries the same nine common rows: Adventurer's Pants `0x5429E50C59040156`@2,
Adventurer's Boots `0x5429E50C5907017C`@5, Wooden Chassis `0x5429E50C590A01A2`@6, Novice Mining
Satchel `0x5429E44AA9AA0326`@23, and the five Crude gathering tools @26/29/33/35/38
(`0x5429E92B1B6F0143`*, `0x5429E92B1B4C0142` Pickaxe, `0x5429E92B1B170140` Hunting Bow,
`0x5429E92B1AFA013F` Sickle, `0x5429E92B1B2D0141` Axe). \* the @26 tool has **no name in the sec161
index** (its segment lookup hits a quest-text segment, `r141_gear_5tool.py`) — honest unknown, it
still rode the captured wire as a real record.

**R3 = the captured Bard set, 13/13 design-id identity** with `ItemStorageTable.StartingEquipment`
(pinned by `PerClassGearTests.BardKit_IsTheCapturedFixture_Verbatim` + the existing
ItemStorageLawTests transcription). That identity is also the external proof that the tail
low-16 = ECharacterClass ordinal transfers to this table (Bard = ordinal 2 = tail 5679).
Content cross-check: under the law, Cleric gets the wand+reagent kit, Rogue the dagger — the kits
read class-plausible.

**Anomalies (honest):**
- **R0** header straddles the section boundary; the only id near it is `0x5429E883AD1D` (a
  0x5429-family design id with NO class tail, unresolved in the sec161 name index,
  `r141_gear_row0.py` found only 6-byte occurrences at the boundary + after the section). It has
  no class ordinal → NOT assigned to any class. Its kit duplicates R6 exactly.
- **R1** shares the Ranger tail (5678) but sits in an older creation epoch (`0x630F78A6…` vs the
  coherent `0x6311E2B5…6311E351` series of R2..R7 that matches the class-ordinal order) — a legacy
  kit, not emitted.
- No row carries tail 567B (Fighter) or 567F (Mage) → those two classes are CURATED (§3).
- The class→row assignment could not be joined from data (the record-store `$#<typeId>:<objectId>$`
  sweep, `r141_gear_join.py`, returned zero refs to the row keys; the store's `Archetype.*` records
  are asset paths/formula strings, unrelated). The tail law + fixture anchor is the evidence.

## 3. Shipped mapping (discovered vs curated)

| class    | kit source          | worn (Equipment, 83 nodes)                                                                  | bag (Backpack, 70)                       |
|----------|---------------------|---------------------------------------------------------------------------------------------|------------------------------------------|
| Bard     | sec289 R3 (fixture) | the captured 13 rows verbatim — **byte-identity anchor**                                     | captured 3 rows verbatim                 |
| Ranger   | sec289 R2           | 11: common 9 + Rusty Mace@17 + Brooksteel Hatchet@15                                          | unnamed tool, Pickaxe, spare Mace         |
| Cleric   | sec289 R4           | 11: common 9 + Warped Wand@17 + Ruby Powder@15                                                | unnamed tool, Pickaxe, spare Wand         |
| Rogue    | sec289 R5           | 11: common 9 + Warped Wand@17 + Brooksteel Dagger@15                                          | unnamed tool, Pickaxe, spare Wand         |
| Summoner | sec289 R6           | 12: common 9 + Greatsword@17 + Longbow@16 + Dagger@15 (second Longbow → bag, §4)              | unnamed tool, Pickaxe, spare Longbow      |
| Tank     | sec289 R7           | 12: common 9 + Moon Key@17 + Longbow@16 + Dagger@15                                           | unnamed tool, Pickaxe, spare Longbow      |
| Fighter  | **CURATED**         | 12: the R0/R6 greatsword kit (greatsword@17, Longbow@16, Dagger@15) — table flavor, not a row | unnamed tool, Pickaxe, spare Longbow      |
| Mage     | **CURATED**         | 11: common 9 + Rusty Scepter@17 + Musty Spellbook@15 (sec161-anchored ids of the same family) | unnamed tool, Pickaxe, spare Scepter      |

Discovered/curated split: **6 of 8 kits fully discovered** (rows verbatim); Fighter + Mage ride
discovered/common rows plus curated weapon pairing; every emitted design id is a real CacheDB row.
Unknown/unresolvable class keys ride the Bard kit (the byte-identity baseline), same contract as
r139's `PrimaryClassRowFor`.

## 4. Slot anchoring (rid → wire slot)

The entry RID is a slot descriptor stable across rows, anchored from R3 against the capture:
`0x1cbf0d→1, 0x1cbf24→2, 0x1cbf50→5, 0x1cbf65→6, 0x1cc021→15, 0x1cc135→16, 0x1cc00a→17,
0x1cc039→23, 0x1cc0ae→26, 0x1cc0c6→29, 0x1cc0da→33, 0x42cd29→35, 0x42cf56→38`.

R0/R6 additionally carry rid `0x1cc117` — no captured window ever rode it, so its wire slot is
unknown. The row's content (a SECOND Splintered Longbow) is preserved as the bag SPARE at slot 2:
the captured Bard bag's row 3 is exactly that (design id `0x5429E57C5A600000` worn AND bagged), so
worn+spare is the fixture's own pattern; nothing rides an invented slot, nothing is dropped.

## 5. Field128 (interior +128 f32, semantics OPEN)

Captured values: weapons 11.0, Moon Key 12.0, props (Bloom, Satchel) 0.0, tools 38.0. Ids that
never rode the capture take their captured FAMILY value: weapons 11.0, non-weapon props (Ruby
Powder, Musty Spellbook) 0.0. Nothing outside the captured value set {0, 11, 12, 38} is emitted.
The field is free-form inside the fixed 1,095-bit interior — no geometry depends on it.

## 6. Name evidence + the live-card conflict

sec161 (string/name pool, `r141_sec161_guid_names.json`): 9-byte const `EC A7 B8 4B 5E FE 9A 3D
63` starts segments, guid at segment+12 (items) / +9 (older), names as `[u32 33][32-hex key][u32
len]NAME`. Anchor-verified (name→guid) on Pants/Boots/Pickaxe/Axe and the curated Scepter
(`0x5429E5E1E9FD0000`)/Spellbook(`0x5429E65DFDF50000`)/Dull Focus/Adventurer's Garb.

CONFLICT (documented, unresolved): the 2026-12-17 LIVE VERIFICATION card (r135 era) reported the
CAPTURED Bard fixture rows rendering as "Bard Hat / Adventurer's Garb / Rusty Scepter / Dull Focus
/ Musty Spellbook". Those names anchor to OTHER design ids, and "Bard Hat" has ZERO hits in the
dbc; the sec161 segments for the fixture ids say Moon Key / Moonlight Bloom / Rusty Dagger /
Splintered Longbow / Wooden Chassis / Novice Mining Satchel. The card is therefore partially human
paraphrase; the design-id→name index is taken as authoritative for the expected-names list below,
and the LIVE card's core oracle (arbitrary 0x5429 item ids resolve client-side to real names/icons
with zero wire errors) stands — it is what licenses emitting discovered ids at all.

## 7. Implementation + gate semantics

- `World/StarterGear.cs`: `GearRow(Slot, RecordId, Field128)` + `StarterGearKit(Name, Equipment,
  Backpack)`; `StarterGearKit.Bard` IS the `ItemStorageTable` fixture arrays (converted verbatim);
  `ForClassKey(classKey)` → kit, unknown/empty → Bard.
- `ArchetypeProfile.StarterGear` — `init` property, Bard-kit default (the r139 idiom): a profile
  built without it emits the captured rows unchanged. `FromCatalog` sets it alongside
  `PrimaryClassDesignId`, so `AOC_ARCHETYPE_DRIVE` (DEFAULT ON since r140) is the ONLY selector:
  gate ON + resolvable class → per-class kit; gate OFF / unresolvable → `Current = Bard` →
  byte-identical. NO new env gate.
- `StoragePayloadEmitter`: optional `StarterGearKit? gear = null` threaded through
  `ItemCountFor/ValueBitsFor/ItemsFor/SplitFor/Ch19WindowSplit/BuildWindow(s)/BuildWindowFrom/
  BuildProcessed/BuildCh19Window/MintItems`; null = the fixture arrays. Kit sizes are NOT pinned
  to 13+3 — the r133 law already derives all split geometry from the content ("geometry follows
  the content, never a captured byte count"); the 11/12-row kits just shrink the value region.
  The 971 ResourceStorage window (5,150 bits, pin) is untouched; instance GUIDs stay MINTED
  (`ItemStorageTable.Mint`) — verified per-character-stable / cross-character-distinct per kit.
- Production call sites (r139 read-`Current`-at-the-site idiom):
  `AppearanceChainEmitter` ch19 tail (BuildCh19Window + Ch19WindowSplit) and
  `PcPostInitWindowEmitter.Build` (ch3 trio) pass `ArchetypeProfile.Current.StarterGear`.
- The whole pre-existing bit-exact suite runs the production paths with `Current = Bard` → it IS
  the gate-off byte-identity proof (no existing test pin was touched).

## 8. Test pins (`PerClassGearTests`, 45)

1. `BardKit_IsTheCapturedFixture_Verbatim` — kit == fixture tuples.
2. `Ch19Windows_DefaultIsBardKit_ByteIdentical` / `Ch3Windows_...` — default args vs explicit Bard
   kit: identical bytes, splits, seq advance.
3. `EveryKit_TilesTheValueLaw_AndRidesItsRows` — every kit × {Backpack, Equipment}: geometry
   recomputation (837 + 178·nodes + 1095·rows), full StorageLawReader walk, split sums, minted
   guids non-null.
4. `Worn_Item_Rows_RoundTrip_Slot_RecordId_And_F128` — row-by-row wire round trip.
5. `Kits_CarryTheDiscoveredRows` — the §3 table: counts, 17/16/15 ids, bag spare, 9 common rows.
6. Profile plumbing — `FromCatalog` carries the kit, `ForClassKey` table incl. unknown→Bard,
   default-init == Bard kit.
7. `Minted_Rows_Remain_Per_Character_With_PerClass_Kits` — determinism preserved.

## 9. LIVE VERIFICATION CARD (for the operator — not run by the agent)

**Goal:** prove the client resolves the per-class kit ids and renders a Mage's starter gear, with
zero wire errors. Oracle basis: r135 design-id resolution (arbitrary real CacheDB item rows render
names/icons) + r139 class-label law.

**Setup:** plain `dotnet run --project src/Aoc.Server` (defaults: `AOC_ARCHETYPE_DRIVE` ON, no
`AOC_FORCE_CLASSKEY`). Client per `docs/RUNBOOK-live-client.md`.

**Action:** create/play a **Mage** character (XClient archetype Mage → profile Mage), enter the
world, open the character pane + inventory.

**Expected in-world:**
- Worn: Adventurer's Pants, Adventurer's Boots, Wooden Chassis, Novice Mining Satchel, **Rusty
  Scepter** (main hand), **Musty Spellbook** (off hand), five Crude gathering tools (Mining
  Pickaxe, Hunting Bow, Herbalism Sickle, Lumberjacking Axe + one unnamed slot — the row every
  class kit carries, §1).
- Bag: 2 of the Crude tools + a spare Rusty Scepter.
- Class label reads **Mage** (r139 D3.2 — the same profile already drives it since r140).
- `AOC.log`: ZERO `Mismatch read` / `BunchIsError` / `Corrupt partial` entries in the spawn region
  (the kit changes only the value-region content/length; the r133 law geometry self-derives).
- Re-login: the same items (instance guids are minted deterministically per character).

**Swap checks (optional):** `AOC_FORCE_CLASSKEY=Ranger` → main-hand Rusty Mace + Brooksteel
Hatchet, no ranged slot; `=Tank` → Moon Key worn (durability f128 12.0 shows like the captured
Bard's did); gate `AOC_ARCHETYPE_DRIVE=0` → the captured Bard gear for ANY character (byte path
= the 2026-12-17 capture).

**Negative tell to watch:** any item rendered as a null/missing icon AND a client error burst in
the storage window region would mean the id does not resolve — report with the ch3 959–967 / ch19
959–971 bunch sizes from the server log.

## 10. LIVE BOOT RESULT 2026-12-20 (stamp r141) + THE LIVE NAME LAW — SUPERSEDES secs 3/6/9 NAMES and the slot reading

**Verdict: MECHANISM PROVEN, NAMES CORRECTED (r142).** User booted RenKaiMage on r141. Wire audit
(`ClientLogs/AOC.log`, 16:43:55→16:48:23Z, 15,888 lines): ZERO `Mismatch read`/`BunchIsError`/
`bIncompatible`/`NetFaultState`/`USOCK_Closed`, one 'Welcomed by server', HUD init, all 271
CleanupWorld lines in the end-of-session teardown. The pane READ: "level 1 Ren'Kai Mage" (labels ✓)
and the client RESOLVED + WORE every emitted design id — the per-class kit + r135 resolution oracle
are fully validated. But the user-observed NAMES falsified the sec161 offline join:

| design id | this doc said (sec161) | CLIENT RENDERED (authority) |
|---|---|---|
| `0x5429E5E1E9FD0000` | Rusty Scepter | **Verdant Oath Scepter** (a real weapon) |
| `0x5429E65DFDF50000` | Musty Spellbook | **Torn Challenge Petition Piece** (quest junk, not a weapon) |
| `0x5429E50C590A01A2` | Wooden Chassis | **Adventurer's Garb** (also matches the 2026-12-17 card) |
| `0x5429E92B1B6F0143` | (no name found) | **Crude Mining Pickaxe** |
| `0x5429E92B1B4C0142` | Crude Mining Pickaxe | **Crude Lumberjacking Axe** |

**THE LIVE NAME LAW: the client's in-world render is the ONLY item-name authority.** The sec161 join
suffers an off-by-one family shift (the THIRD off-by-one pathology found in this dbc — cf. the r130
"old-DBC off-by-one" guid and the census SEC43 stage-skill correction). Every sec161-derived NAME in
secs 2/3/5 above is reclassified as an UNVERIFIED LABEL; the design IDS are unaffected (they are
verbatim sec289 rows) — the shipped kits stay valid data, only their name comments were wrong.

**THE WEAPON SLOT LAW (r142): wire slot 15 = MAIN HAND, slot 17 = OFF-hand.** Decisive proof from
one observation set: our Mage kit emitted slot 17 = `…5E1E9FD` and slot 15 = `…65DFDF5`, bag spare =
`…5E1E9FD`; the user saw OFF-hand "Verdant Oath Scepter" AND bag slot 3 "Verdant Oath Scepter" (same
id renders the same name — the ONLY self-consistent reading puts `…5E1E9FD` at 17 = off-hand, hence
15 = main, and `…65DFDF5` (petition) was the main-hand display). The bag slot numbering also pins:
display slot N = kit slot N−1 (bag 3/27/30 ↔ kit 2/26/29 ✓✓).

**r142 FIX (shipped):** Mage kit = the LIVE-confirmed Verdant Oath Scepter (`OathScepterId` =
`0x5429E5E1E9FD0000`) at slot 15 MAIN-hand ONLY (10 equipment rows) + same-id spare in the bag; the
petition piece (`ChallengePetitionId`) is dropped as quest junk. Constants renamed to their LIVE names;
`Kits_CarryTheDiscoveredRows` Mage row updated (slot-17 may now be absent). Bard kit UNTOUCHED
(fixture rows never carried either id — byte-identity pins unaffected).

**AMENDED r142 RE-VERIFY CARD (Mage):** plain host run (`BUILD STAMP: r142`), play RenKaiMage →
MAIN HAND WEAPON = **Verdant Oath Scepter**, off-hand EMPTY, equipment Garb/Pants/Boots, tools as
before, bag = 2 Crude tools + spare **Verdant Oath Scepter**, zero wire-error tokens. Any OTHER
off-hand item appearing = slot law revisit (report).

