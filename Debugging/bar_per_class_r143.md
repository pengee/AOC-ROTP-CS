# r143 — Curated Per-Class Action Bars

**Date:** 2026-12-20 · **Scope:** the non-Bard `ClientReceiveActionbarSlotPayload` bar (ch3 law-form trailer).
**Task:** replace the r122 assumption-3 GUESS ("first class ability + 4 quick-slots") with a curated,
class-appropriate bar composed ONLY from authentic granted rows (r141 census §1: bar PRESETS are
DEAD-as-data — curate from grants). Bard stays byte-identical; wire FORMAT unchanged; no new gates.

**Evidence scripts:** `Debugging/r143_bar_sec24.py` (self-contained SEC24 re-dump + SEC43 type check;
rerun: `python -I -X utf8 Debugging\r143_bar_sec24.py` → `Debugging/output/r143_bar_sec24.txt`).
**Code:** `World/ActionbarSlotTable.cs` (the composition law + `ComposeClassBar`),
`World/ArchetypeProfile.cs` (bar area ONLY: assumption-3 ledger rewrite + the `FromCatalog` call),
`GameServerHost.cs` (one truth-line label: "r122 GUESSED-BAR" → "r143 CURATED per-class bar").

## 1. Fixture verification — the captured bar is 5 rows, NOT 57

The task brief's "captured 57-slot bar" conflates two numbers. VERIFIED against the capture oracle:

- The captured Bard bar RPC is **Num=5**: v81d narrated `[has][u16 5][5 x 495b][ReturnValue]`
  (`ActionbarRpcEmitter` header; `ActionbarLawFormTests` pins 2,493 value bits / 2,537 block bits
  BIT-EXACT vs `PcPostInitWindowProbe.PlainContent`). The **57** is the AbilityComponent
  `KnownAbilities` walk count (a different surface, untouched by r143).
- **Empty/absent slots have NO wire encoding.** The RPC enumerates only the rows the server sets
  (`[u16 Num][Num x 495]`); a slot the client never received is simply unset (client-side empty).
  There is no sentinel/gap row in the fixture. So "shaped to the fixture" = fixture ROW TOPOLOGY:
  one bank-0 design-form row + four bank-4 quick-slot rows — not a fixed row count. r143 emits
  more bank-0 rows (1..9); the count is u16-derived, the SIP width is computed (`BlockBitsFor`),
  the bunch budget holds (§4).

## 2. The shipped composition law (r143)

For a non-Bard catalog-derived profile (`ArchetypeProfile.FromCatalog`; Bard short-circuits to the
pinned fixture — `ComposeClassBar` never runs for it):

```
bank 0, slot i (i = 0..K-1)   K = min(9, grants)          use=2, SkillRankId 0, all other fields 0
  content: DISTINCTIVE granted abilities —
     1. the class's SEC24 class-template set in STORED ROW ORDER, kept only where the id is a
        member of the class's keyed catalog grants (Ranger 9, Mage 8; the other six SEC24 rows
        are byte-identical Mage COPIES -> NOT used for those classes);
     2. fill the remainder ascending by id from the class's keyed catalog grants,
        up to DistinctiveSlotCap = 9 (the SEC24 template width).
tail (rows K..K+3)            the four bank-4 quick-slot rows transcribed VERBATIM from the
                              captured Bard bar (class-independent display payloads; use=1/7,
                              all three ids sit in GenericActionCore -> granted for every class).
```

Properties (all pinned by `PerClassBarTests`):

- **CONTENT authentic:** every emitted `AbilityId` is a member of the profile's own
  `KnownAbilitiesIds` — keyed-header catalog grants that rode the wire in the r139/r142 boots
  (and the three quick-slot ids, wire-proven in the capture). SEC24 ids that are NOT granted are
  skipped, never fabricated onto the bar.
- **ORDER curated, never claimed.** The census verdict stands: slot order has NO ground truth
  (bars are user-dragged; no preset/slot table exists anywhere — 16 name patterns × 0 hits).
  SEC24 stored row order is used because it is the only ORDER-BEARING authentic artifact
  (the game's own row sequence inside the template), and the SEC24 row is demonstrably NOT a bar
  layout: the captured genuine Bard bar carries Quick Wit while the Bard SEC24 row is a Mage-set
  copy. Content authenticity is claimed; layout authenticity is not, anywhere.
- **Row form mirrors the live-ridden r122 form:** design form `use=2`, `SkillRankId 0`. The
  fixture law's rank-carrying row (e0 `SkillRankId 0x5429E58602DA0005`) is the captured Quick-Wit
  rank grant, which exists ONLY for Quick Wit — no client-resolvable rank id exists for any other
  ability offline, and the r122 rank-0 design form rode live clean (r122c/r139/r142). Verified
  against the code note "design form use=2, SkillRankId 0" (pre-r143 `FromCatalog`).

## 3. SEC24 re-dump (`r143_bar_sec24.py` G1/G2) + id domain

Anchor idx 24 (`typeHash 0x7B15E94E64DC37E7`, 25 rows) re-decoded from the dbc in this worktree
(no r141 intermediates needed). Row order of the ABILITY-typed refs per row, catalog cross-check:

- **Ranger row (seg 0x668–0x878), 9 ids** — all 9 present in `abilities.json` as keyed **Ranger**
  rows: AirStrike `0x6308DFAC567A`, Headshot `0x5429E4BFC8C40000`, HuntOfTheBear `0x5429E48C65600516`,
  Barrage `0x5429E4CAA9810030`, Disengage `0x5429E49DC1F3136B`, Snipe `0x5429E532674E0000`,
  ThunderingShot `0x5429E4D3C4260F8F`, EnhanceArmament_Weight `0x5429E4A8441887CF`,
  RainingDeath `0x5429E4DB7A9A0195`.
- **Mage template (segs 0x32c / 0x14d8 / 0x187c), 9 ids** — 8 present in the catalog as keyed
  **Mage** rows (ArcaneVolley, BallLightning, Fireball, Blizzard, Frostbolt, MagmaField,
  GlacialVortex, ChainLightning — that stored order); the ninth `0x5429E3D9148E0000` is
  **EXCLUDED**: unresolved in the catalog AND absent from the ABILITY design table's keyed set
  (census r141 open item #4). It never reaches a bar (pinned).
- **Tank / Fighter / Cleric / Bard / Summoner / Rogue rows are byte-identical copies of the Mage
  template** (G2: one distinct id-set across `Tank@878 Fighter@a88 Cleric@c98 Bard@ea8
  Summoner@10b8 Rogue@12c8` + the Mage rows; the Ranger set is the other distinct one). CONFIRMS
  census §2 — those six classes' SEC24 content is placeholder templating, NOT sourced.
- **Id domain:** the SEC24 u64s ride the bar VERBATIM (no ≪16 shift). Proof: they are byte-identical
  with the catalog's keyed-header `designGuid`s — the same id space already emitted in
  `KnownAbilitiesIds` (r139/r142 live) and in the bar-compatible foreign forms. Both forms occur
  (long `0x5429E4xx…` and short `0x60xx…5678`, like the bar fixture's own quick-slot ids), and the
  G3 control shows Fireball/Frostbolt sit as OBJECT ids inside the ABILITY table
  (header idx 0, typeHash `0x198CB7F1DD552CB7`, count 2,130 — the live provider's own num).
- NAMES in `abilities.json` are **sec161-lineage UNVERIFIED labels** (LIVE NAME LAW, r142). The
  ids' existence + class attribution (keyed-header law) are wire-proven; the labels are for the
  live card's eye-check only.

## 4. SEC43 trait-skill refs — TYPE-VERIFIED SKILL, EXCLUDED (G3)

The census §4 nine per-class trait refs were tested against both tables
(`r143_bar_sec24.py` G3): ALL nine appear as OBJECT ids inside the **Skill** table
(anchor[271], th `0x04224F3ACCDD26A6`, 80 rows) and NONE inside the **ABILITY** design table
(header 0, th `0x198CB7F1DD552CB7`, 2,130 rows); none is a keyed catalog `designGuid`. The bar's
AbilityId field is ABILITY-typed — the Quick Wit triple is the existence proof of the separate
domains: Skill `0x5429E4BFDB512A84` ≠ AbilityId `0x5429E58601CD0000` ≠ SkillRankId
`0x5429E58602DA0005`. **VERDICT: excluded from the bar** (usable later only through a proven
skill→ability map, which does not exist offline). Pinned: no SEC43 id ever appears on a bar.

**Single-bunch budget:** cap 9 + 4 quick-slots = 13 rows → value 6,453 bits, block 6,497 bits ≤
7,616 (the genuine capture's fragment ceiling — the SE_EMSGSIZE lesson; the trailer rides ONE
plain reliable bunch, so 9 was the honest cap; the max datagram stays smaller than proven-safe
storage-window fragments).

## 5. Per-class bars AS SHIPPED (real `SeedData/abilities.json` — ids authoritative, names =
sec161-lineage UNVERIFIED labels)

All seven non-Bard bars: 13 rows = 9 distinctive (bank 0) + 4 quick-slots (bank 4, verbatim:
`0x0000621F69885678`, `0x5429E658A60B0054`, `0x0000618D1B8C5678`, `0x0000618D1B8C5678` [use=7]).
Every id below is a real granted row (in the profile's KnownAbilitiesIds). Provenance:
**S24** = SEC24-named template · **CAT** = keyed catalog grant (ascending fill).

**Mage** (grants 42 — the marquee; SEC24 order):

| slot | AbilityId | label (UNVERIFIED) | prov |
|---|---|---|---|
| 0 | `0x5429E3D8FABC0004` | ArcaneVolley | S24 |
| 1 | `0x5429E3FCDFF70000` | BallLightning | S24 |
| 2 | `0x0000608AC39A5678` | Fireball | S24 |
| 3 | `0x5429E3D8F8DA0003` | Blizzard | S24 |
| 4 | `0x5429E3D7E44E0000` | Frostbolt | S24 |
| 5 | `0x5429E40078EB0000` | MagmaField | S24 |
| 6 | `0x5429E400BFD10000` | GlacialVortex | S24 |
| 7 | `0x5429E3D8EC3E0001` | ChainLightning | S24 |
| 8 | `0x000060894A3D5678` | Thundershock | CAT |

**Ranger** (grants 32 — full SEC24 row, exact stored order): slot 0 `0x00006308DFAC567A` AirStrike ·
1 `0x5429E4BFC8C40000` Headshot · 2 `0x5429E48C65600516` HuntOfTheBear · 3 `0x5429E4CAA9810030` Barrage ·
4 `0x5429E49DC1F3136B` Disengage · 5 `0x5429E532674E0000` Snipe · 6 `0x5429E4D3C4260F8F` ThunderingShot ·
7 `0x5429E4A8441887CF` EnhanceArmament_Weight · 8 `0x5429E4DB7A9A0195` RainingDeath — all S24.

**Cleric** (31, all CAT ascending): `0x6082EB725683` RadiantBurst · `0x608FE3A75678` Castigation ·
`0x6091CFA15679` Regeneration · `0x6092AFD15678` DivineLight · `0x6092B2385678` HallowedGround ·
`0x6092D22D5678` Devotion · `0x609527EE5678` Resurrection · `0x6095412A5678` DivineCensure ·
`0x63457BC05678` ChainsOfRestraint.

**Tank** (38, all CAT): `0x6083030C5678` ResoundingSmash · `0x608692385678` Shockwave ·
`0x60913BE65678` Onslaught · `0x6093CDBB5678` UltimateDefense · `0x6099594C5678` Javelin ·
`0x609A9BC05678` Bulwark · `0x60DDE74B567A` Lacerate · `0x60DEF2A25686` WeaponToss ·
`0x6255947B567F` Protect.

**Fighter** (19, all CAT): `0x620D17625679` Leapstrike · `0x620FBE255678` Cataclysm ·
`0x622A21CF5678` Whirlwind · `0x5429E4CCE0500000` BrutalCleave · `0x5429E4CD169C5BF5` Overpower ·
`0x5429E4D12DC559B4` LethalBlow · `0x5429E4D24D555B58` Maim · `0x5429E4D275D28F8D` CripplingBlow ·
`0x5429E4D36CCB0314` Blitz.

**Rogue** (20, all CAT): `0x60917CC75678` Lacerate · `0x5429E53CE4080604` Shadowstep ·
`0x5429E745D5253AA4` Stealth · `0x5429E745E9683B0E` Stab · `0x5429E74EFD8D2CAF` Kick ·
`0x5429E74F0D7130FF` Thump · `0x5429E750731E0345` Throw · `0x5429E75730AE03F3` Feint ·
`0x5429E75C3B030A0B` Sap.

**Summoner** (19, all CAT): `0x5429E7D4113E2C31` SpiritShred · `0x5429E7F007440A80` MortalBlast ·
`0x5429E7F55844B283` Disintegrate · `0x5429E807D0FE7591` Hex · `0x5429E81368687AD3` SuppressionRay ·
`0x5429E81B97529FA5` Shear · `0x5429E81CCC371E8C` Void · `0x5429E81CF0310000` Summon_SpiritGuardian ·
`0x5429E82B45D50DEA` ExtractVessel.

**Bard:** the captured 5-row fixture (Quick Wit + 4 quick-slots), UNTOUCHED.

Note the shape of the result: the six placeholder classes get genuinely class-flavored bars from
the keyed catalog (Cleric gets RadiantBurst/Resurrection, Tank gets Bulwark, Rogue gets
Shadowstep/Stealth) — the keyed-header class attribution is what carries the authenticity there,
and it is the wire-proven half (the NAMES remain unverified labels).

## 6. Bard byte-identity proof

- `FromCatalog` short-circuits "Bard" (any case) to the pinned `ArchetypeProfile.Bard` BEFORE any
  curation — `ComposeClassBar` is unreachable for Bard (pinned in `PerClassBarTests.Bard_never_passes_through_the_curation`).
- Gate `AOC_ARCHETYPE_DRIVE=0` (or an unresolvable classKey) ⇒ `Current` = Bard ⇒ the trailer
  emits the captured 5 rows: `ActionbarLawFormTests` (value region + whole block BIT-EXACT vs the
  `PlainContent` oracle, 2,493/2,537) and `ArchetypeProfileTests.Bard_bar_rows_are_the_five_transcribed_r102_rows`
  run **UNMODIFIED** and pass. `PcPostInitWindowEmitterTests` / `PcPostInitRegistryTwinTests`
  (bunch-size pins derived from `Current`) also pass unmodified.
- No emission CODE path changed: only `BarSlots` DATA for non-Bard profiles, produced strictly
  behind the existing selection (which is the gate).

## 7. Honest limits

- **No order ground truth** (census). The bar's slot assignment/order is curated as stated in §2.
  What IS claimed: every id is a real granted row the client's provider resolves.
- **The six placeholder classes' bars are catalog-derived curations**, not the game's starter bars
  (their SEC24 rows are Mage copies — inventing a distinctive set from that copy would be a lie;
  the ascending-keyed-grant rule is deterministic and honest).
- **Castability / icon fidelity** ride the same client-side resolution the r139/r142 boots proved
  for the KNOWN list; the bar visual itself is the live card's observation (§9).
- `0x5429E3D9148E0000` (unnamed Mage ninth) stays unresolved (census open item #4) — excluded.
- The generic 56-entry core stays in the **KnownAbilities walk only** — it never joins the bar:
  the captured bar has ZERO generic-core rows in bank 0 (only the bank-4 quick-slots, which carry
  three core ids and are transcribed verbatim), so mirroring the fixture means class abilities on
  bank 0. (The task brief's "distinctive then generic core on the bar" proposal was refined here
  ON PURPOSE — the fixture is the arbiter for structure.)

## 8. Test inventory + the one pin that changed

New `src/Aoc.GameServer.Tests/PerClassBarTests.cs` (26 cases): Mage/Ranger SEC24 lead (real
catalog, literal id pins) · the five placeholder classes ascending + Mage-copy disjointness
(theory) · every bar row ∈ KnownAbilitiesIds (theory ×7) · no SEC43 skill id on any bar (theory ×7)
· unnamed-ninth never emitted · single-bunch budget (6,453/6,497 ≤ 7,616) · Bard never curated ·
ungranted signature ids skipped · determinism + cap · value-region round-trip of a 13/7-row bar.

**LOUD — one existing pin changed:** `ArchetypeProfileTests.FromCatalog_mage_is_generic_core_plus_keyed_class_rows`
bar assertions (old: `5 rows, e0 = classIds[0]` — the r122 assumption-3 GUESS itself). The pin is
updated to the curated shape (2 granted synthetic ids -> 6 rows ascending + quick-slots) with a
CHANGE-LOUDLY comment. This pin IS the artifact r143 was tasked to replace; the KnownAbilities/
groups/progression assertions in the same test are UNTOUCHED. **No capture-oracle pin was
modified** (ActionbarLawFormTests, the ch19 82,444-bit window, ChainWindow walks, LevelingDesignMaps — all unmodified).

## 9. LIVE VERIFICATION CARD (merged r143, plain host run — user)

Boot the merged plain host (no flags needed: `AOC_ARCHETYPE_DRIVE` default ON, stamp reads r143).

1. **Play RenKaiMage.** Host line: `ARCHETYPE PROFILE - drive=ON class=Mage bar=13 known=98 groups=98`
   + `[Sequencer] >> PROFILE-AT-SPAWN ... class=Mage`. In-world the action bar's FIRST ROW of
   abilities reads (by design NAME — sec161-lineage labels, the client's render is the only name
   authority): **ArcaneVolley, BallLightning, Fireball, Blizzard, Frostbolt, MagmaField,
   GlacialVortex, ChainLightning**, then (8th zero-based slot) Thundershock — ids
   `0x5429E3D8FABC0004 / 0x5429E3FCDFF70000 / 0x608AC39A5678 / 0x5429E3D8F8DA0003 /
   0x5429E3D7E44E0000 / 0x5429E40078EB0000 / 0x5429E400BFD10000 / 0x5429E3D8EC3E0001 /
   0x60894A3D5678`. The rendered NAMES may differ (live name law) — the ids are the claim.
2. **Zero `Mismatch read` / `BunchIsError`** (also watch `bIncompatible` / `NetFaultState` /
   `USOCK_Closed`) around the ch3 trailer (its BunchDataBits is now 6,497 instead of 2,537).
3. **Swap check:** restart with `AOC_FORCE_CLASSKEY=Ranger` → bar leads AirStrike, Headshot,
   HuntOfTheBear, Barrage, Disengage, Snipe, ThunderingShot, EnhanceArmament_Weight, RainingDeath.
4. **Gate check:** `AOC_ARCHETYPE_DRIVE=0` → captured Bard bar byte-identical (Quick Wit first).

## 10. r144 CORRECTION - USE-TYPE ENUM MISREAD (this doc's "design form use=2" is WRONG)

The composition law above shipped bank-0 rows as `use=2, SkillRankId 0` calling it "the design-ability
form". `EActionbarUseType` (SDK `GameSystemsPlugin_structs.hpp:715-726`) says otherwise: 1=Ability,
2=Skill - use=2 is the SKILL form and only renders WITH a real rank grant (Quick Wit's captured row:
use=2 + rank 0x5429E58602DA0005 = the only bank-0 row EVER observed rendering: user cards r77/r102b/
r119). ABILITY-table ids under use=2 + rank 0 resolve to NOTHING = the common factor of every
zero-icon boot (full dig + genuine-vs-emulator log diff: `Debugging/hotbar_empty_r144.md`).
FIX-A (r144): `ComposeClassBar` emits use=1 (plain Ability - the captured quick-slots' own form);
re-pinned `PerClassBarTests` (bank-0 UseType) + `ArchetypeProfileTests.FromCatalog_mage`. Bard
captured rows UNTOUCHED. EVERY "use=2/DESIGN FORM" MENTION ABOVE STAYS AS HISTORY - r144 is the law.
TWO-BOOT VERDICT CARD: BOOT-1 plain + RenKaiMage -> hotbar slots 1-9 show ability icons (nine rows;
names UNVERIFIED per LIVE NAME LAW). BOOT-2 `AOC_ARCHETYPE_DRIVE=0` + Bard -> Quick Wit STILL visible
(positive control - if it stops rendering, FIX-A broke something). BOOT-1 empty + BOOT-2 Quick Wit
visible = FIX-A falsified -> trace run card `Debugging/hotbar_empty_r144.md` sec 7.

## 11. r144 LIVE VERDICT 2026-12-21 - BOTH BOOTS PASS (user-verified)

BOOT-1 (plain + RenKaiMage): hotbar slots 1-9 DISPLAY ABILITY ICONS - first non-captured ability set
ever rendered on this client. BOOT-2 (`AOC_ARCHETYPE_DRIVE=0` + Bard): Quick Wit still visible.
Fix-A CLOSED at first attempt; the use-type law is now live truth (1=Ability renders; 2=Skill renders
only with a real rank; 2+rank0+ability-id renders NOTHING). Audit: `ClientLogs/AOC-r144-boot1-2026-12-21.log`
clean (zero error tokens); the 4 uplinks persist = display-independent artifact, host-decoder
follow-up banked (hotbar doc sec 7.3). THE BAR PROGRAM IS CLOSED: authentic granted content, class-
correct, rendered.
