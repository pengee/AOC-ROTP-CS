# r143 — Per-class starting stats: CLOSED NEGATIVE (client cache) + the shipped swap point

**Round:** r143/stats (worktree, 2026-12-20).
**Question:** do authentic per-class starting-stat sixes (STR/DEX/CON/INT/WIS/MEN) exist in the
client's design cache (`CacheDB.dbc`, 144,085,052 B — the ONLY design DB in the dump, verified by
recursive glob) so starting stats can be threaded per-archetype like the r139 class row and the
r141 gear kits?
**Verdict:** **CLOSED NEGATIVE for the client cache.** The game's own `StartingStats` BASE/CLASS/RACE
table triple is located and fully decoded — it carries design ids and localized-string refs and
**zero numeric payloads** except the BASE row's six `10`s. The per-class sixes the live server sends
(the r60 Bard fixture 30/24/24/30/60/36 was captured from real traffic) are server-side constants,
not client design data. Nothing is fabricated: every catalog class rides the fixture (today's exact
behavior) through the shipped, tested swap point, and an authentic table drops into one function
(`StartingStatsKit.ForClassKey`) when a source exists.

**Bard byte-identity:** guaranteed offline — `WriteStatsBlock` renders 57,706 bits identical for
`null`/fixture/Bard kits (`PerClassStatsTests.NullAndFixtureAndBardKits_RenderTheByteIdenticalBlock`
+ the unmodified bit-exact suite).

---

## 1. The StartingStats tables — located, geometry nailed, payload empty

The census (`per_class_ground_truth_census_r141.md`) located the triple; r143 completed the decode
(digs `r143_stat_dump.py`→`output/r141_sections.json` [368 anchors], `r143_stat_probe.py`,
`r143_stat_rows11.py`, `r143_stat_pools13.py`, `r143_stat_bonus.py`):

| anchor | typeHash | file off | size | rows | name (record-store chain) |
|---|---|---|---|---|---|
| 289 | `0x135D2B042D06AC1F` | 101,679,133 | 48 | 1 | `StartingStats_106058590475896` |
| 290 | `0x7E8E3E7C3FF6A339` | 101,679,181 | 444 | 8 | `StartingStatsClass_*` |
| 291 | `0x479F50B7B04DE0D6` | 101,679,625 | 504 | 9 | `StartingStatsRace_*` |

Join is CONFIRMED (not inferred): the chain names' decimals ARE the row ids
(`106058590475896 = 0x6075B09C5678`, chain @141,888,610–141,889,507, census F1).

Row geometry (56 B stride, decoded from raw bytes, `output/r143_dump1.txt`/`r143_probe2.txt` +
`r143_stat_rows11.py` stdout):

```
[u64 row id] [u64 0] [u32 refA @id+16] [u32 0] [u32 refB @id+28]  + payload space
BASE @101679160: payload = SIX inline u32 `10` (bytes 0a 00 00 00 x6 @101679136..101679159)
CLASS 0x6075B0D15679..0x6075B1D25680 (8 rows), RACE 0x6075B2125681..0x6075B2D75689 (9 rows):
    payload = ALL ZEROS (every u32 between/around refs decodes 0 — rows11 table)
```

**The BASE row's six `10`s are the only numeric anywhere in the triple** — the base allotment. The
CLASS/RACE rows are id↔string bindings:

- refA targets (0xC489C6..0xC48C50) = length-prefixed **localized FText keys** — literal
  `"[70199B914E7E03A9706A1499CF20B1FD]"` + sibling 32-hex guid strings (windows9 W3).
- refB targets CLASS1–7 (0x140379..0x14051C) = raw guid string `"65010542435D062F14A8A984075DB07F"`,
  the string `"Power Transmutation"`, and at BASE's refB a run of u32 `0x43`=67 marker constants
  (pools13) — **no numerics**.

## 2. The 0x1CC pool (RACE/CLASS8 refB targets) — a shared template, not per-race values

The RACE-space numeric law is real — 24 B typed elements
`[u16 idx][6B obj-id][8B type-th][u32 99][u32 v]` — but the elements are a **generic bonus-ref
template identical across rows** (`r143_stat_bonus.py` S1):

```
BLOB @0x1cc693 (RACE1 refB) and repeats @0x1cc27a/0x1cc666/0x1cca82:
    idx=14 id=0x5429E8B081B7 th=BONUS(0x32F75D59D9DBA70D) val=2
    idx=15 id=0x5429E8B081D4 th=BONUS                   val=0
variants @0x1cce52 idx=5200 id=0x5429E8B17ABA; @0x1cd21e idx=5201 id=0x5429E8B17AD0
```

The four bonus ids each occur exactly ONCE file-wide (their anchor[1] def rows @0x39538c/0x3955cc/
0x39652c/0x396804, final15 P3) and those defs carry no stat ids either. No race is distinguished;
the `val` slots are framing artifacts of the element table (bonus row-index refs), and CLASS row 8
(tail `5680`, the known off-by-one anomaly) rides the same pool.

## 3. Every stat-id-bearing structure — all negatives, with the parameter trap named

Six-primary occurrences (7,141 file-wide, `r143_stat_sweep.py`; the typed law is
`[u64 id][th @+8][99 @+16][X @+20]` — an id+2-pad variant matches ZERO times):

| structure | what it is | why it is not the sixes |
|---|---|---|
| anchor[2] stat defs (732 rows, th `0x4A74AE5ED850DC97`) | stat vocabulary; names `Strength`/`Dexterity`/`Constitution` adjacent to 567C/567A/567B | tail params constant-per-pair: STR&INT `0x111`=273, DEX&WIS/CON&MEN `0x437`=1079, then `43`-runs (defs12 A) — same for all six, not per-stat values |
| anchor[133] | 29 typed refs chaining into anchor[2] | no value fields (secs7) |
| anchor[171] (3,679 rows, th `0x4204C583C898DFDF`) | **THE DOCUMENTED TRAP**: per-stat scaling curves | the all-six 64 B-spaced group @0x28cb4f0 = `[id][f32 min -10.0][f32 max -10.0]` range defs; siblings 100000.0/1000.0 (win10) — level scaling, not seeds |
| anchor[263] | stat-ref lists w/ 7×(pool ptr + f32) keyframe runs | curve payloads 63.0/54.0/50.0/268.0 etc. (W2); type census 269 Stat-th + 106 `0x2EDE5E9038C1BC65` (secs7) |
| anchor[302] (145 containers) | `…[u32 count 211] + [Stat-id][Stat-th][99][X]` display/flag tables | X identical across the six primaries (67 @0x611a4b4; 413 @0x611c7cc) — container parameter (final15 P2) |
| anchor[306] | mixed typed-ref chains | the all-six group @0x6149ad8 has X=273 for EVERY stat; other X = pool pointers into `0xC6xxxx`/`0xC7xxxx` (pool = guid strings) |
| SEC24 (ability display) | class ability sets | no per-class sixes; stamina refs + one DEX ref f32 200.0 (dig #6, `r143_sec24_6.txt`) |
| record store @141.9 M | `StartingStats*` name chain | name→next-name links, decimal row ids, no bodies (dig #5, `r143_recs5.txt`) |

## 4. File-wide value sweeps (the positive searches that would have found the sixes)

1. **Permutation runs of the fixture set** `{30,24,24,30,60,36}` in EVERY distinct ordering, as
   contiguous f32 (24 B), u32 (24 B) and f64 (48 B): **0 hits** (`r143_stat_values.py` V1 +
   `r143_stat_windows.py` W5). The client cache never stores the captured Bard six as a block.
2. **BONUS-law element sweep** (final15 P1): 3,208 elements `[idx][id][th][99][val≤1000]`; value
   histogram `0×2293, 1×201, 2×264, 3×113, 4×61, 5×45, 6×39, 7×20, 8×19, 9×14, 10×9, 11×7, 12×8,
   13×6, 14×4, 15×3, 16×2, 17×1, 18×1` + flags 99/256. **No magnitude ≥ 19** — no element carries a
   `+20`-class delta (fixture deltas over BASE-10: +20/+14/+14/+20/+50/+26) nor a 30/60 absolute.
3. **STAT-th valued-element sweep** (final15 P2): 189 primary-id elements with val≤500 — values are
   0 (curves/defs), 2/273 (def params), or the SIX-IDENTICAL 67/413/273 container flags. A
   per-stat-DIFFERENTIATED six-group occurs nowhere.
4. **Class-keyed bodies** (values4 V2): each CLASS design id (`0x62CEC…567x`) occurs exactly ONCE
   file-wide — no keyed record bodies of any kind exist in the dbc (consistent with the r122
   keyed-header reading: those ids resolve via the client's own tables, values server-side).

## 5. Pairing arbitration transcript — MOOT (and why we never trusted it anyway)

The enum-tail join (`…5678`=Ranger … `…567F`=Mage, proven for SEC44 display rows r139 and sec289
gear kits r141) was the candidate row→class law. It became moot the moment the rows decoded payload-
empty: even a proven pairing cannot extract values that are not stored. Standing caveats recorded
for the next digger: CLASS row 8's tail `5680` breaks the 5678–567F series (lands in RACE numeric
pool), and this dbc has THREE demonstrated off-by-one/off-pattern pathologies (sec161 name-family
shift, r142 LIVE NAME LAW) — any future join MUST be re-arbitrated against the fixture, not trusted.

**Race pairing** (open at round start): unresolved as documented; races additionally have no
numeric payloads (§2), so race deltas are equally server-side. Opportunity, not a blocker.

## 6. Shipped — the swap point (all classes ride the fixture until a table arrives)

| file | change |
|---|---|
| `src/Aoc.GameServer/World/StartingStats.cs` | NEW. `StartingStatsKit` record (six floats), the six H3 record-id consts, `ToValueBits`, `TryValueBits` (record-keyed, neighbours return false), `Fixture` (= captured Bard 30/24/24/30/60/36), `ForClassKey` → **always Fixture** (the closed negative pin, key-shaped for the r141 one-line-drop pattern) |
| `ArchetypeProfile.cs` | `StartingStats { get; init; } = StartingStatsKit.Fixture` (after `StarterGear`); `FromCatalog` sets `StartingStats = StartingStatsKit.ForClassKey(classKey)`; assumption-5 comment updated to point here |
| `StatsStreamEmitter.cs` | optional `World.StartingStatsKit?` param through `RenderStatWindow`/`WriteMember`/`WriteStatsPayload`/`WriteStatsBlock`; substitution ONLY of the six primary records' f32 bits; h10 (no f32) untouched; geometry constant |
| `AppearanceChainEmitter.cs:596` | production call passes `World.ArchetypeProfile.Current.StartingStats` |
| `src/Aoc.GameServer.Tests/PerClassStatsTests.cs` | NEW, 7 tests (§8) |

No new env gate (`AOC_ARCHETYPE_DRIVE` default ON remains the only selector). Future authentic
source: server-side constants (re-capture with a non-Bard test account — the real server sends the
real sixes), a future client data export, OR validated external curation arbitrated against the
fixture — all land in `ForClassKey` with zero emission change.

## 7. Live verification card (for the orchestrator's next boot window)

```
Boot:    default env (AOC_ARCHETYPE_DRIVE ON, no new knobs). Build = r143/stats worktree.
EXPECT:  stat panels IDENTICAL to pre-r143 for every class — the shipped kits are all fixture.
Card A (RenKaiMage boot): class=Mage spawn -> StatsComponent block byte-identical to baseline;
         stats read the fixture six 30/24/24/30/60/36 exactly as the pre-r143 Mage rode them.
Card B (Bard negative control): Bard spawn -> 57,706-bit Stats block bit-identical; ch19 window
         total unchanged (82,444 + profile deltas). Any stat-panel CHANGE in either card = BUG
         (the round promised zero wire change), not progress.
Offline arbiter already GREEN: PerClassStatsTests + full bit-exact suite (see §8).
```

## 8. Test inventory + gates

`PerClassStatsTests` (7, all pass): `FixtureSix_AreTheCapturedH3Head_WithPinnedWireBits` ·
`PrimaryRecords_RideOnlyTheH3HeadOps` · `TryValueBits_IgnoresTheStatFamilyNeighbours` ·
`NullAndFixtureAndBardKits_RenderTheByteIdenticalBlock` ·
`SwapKit_ChangesExactlyTheSixF32Slots_NothingElse` ·
`ForClassKey_RidesTheFixtureForEveryKey_TheClosedNegativePin` ·
`Profiles_DefaultAndCatalogBothRideTheFixtureKit`.

Gates: `dotnet build src/Aoc.GameServer` 0 errors; full `dotnet test src/Aoc.GameServer.Tests`
**882 passed / 5 skipped** (875 baseline + 7 new; 7m11s run 877 pass + the 5 capture-oracle tests
green on targeted re-run after the local fixtures below); `dotnet test src/Aoc.DocTests` **11
passed**. WORKTREE ENV NOTE (not a code issue): a fresh worktree lacks UNTRACKED local corpora -
`ClientLogs/` (junctioned to the main checkout), four `Debugging/output/` oracle artifacts
(`s1-log-guidbunch-bitpos.tsv`, `s1-log-channel-map.tsv`, `s2_pkt62.bin`, `s2_c2s_sulv_pkt.bin` -
copied from main), `Debugging/trace/` (junctioned; DocTests path guard) and an empty
`src/Aoc.Server/data/` dir (same guard). Without them 13 suite tests + 1 DocTest fail on
file-missing on ANY baseline commit in an isolated worktree; with them: fully green.

## 9. MERGE-NOTES — shared-file regions (parallel bars agent edits `ArchetypeProfile.cs`)

`ArchetypeProfile.cs` (3 additive regions, no reflow of existing lines):
1. assumptions comment block, bullet 5 (`//  5. STATS stay ...` — comment-only).
2. new init property `StartingStats` inserted directly AFTER `public StarterGearKit StarterGear ...`.
3. `FromCatalog` object initializer: new entry `StartingStats = StartingStatsKit.ForClassKey(classKey),`
   directly after the `StarterGear = ...` entry.

Other touched files: `StatsStreamEmitter.cs` (four signatures + substitution, all optional-param —
source-compatible), `AppearanceChainEmitter.cs` (line 596 call site ONLY — bars agent does not touch
this line). New files collide with nothing: `World/StartingStats.cs`,
`Tests/PerClassStatsTests.cs`, `Debugging/r143_stat_*.py`, this doc.
