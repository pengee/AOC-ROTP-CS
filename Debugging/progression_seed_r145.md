# r145 — Leveling-progression seed: FFMap anatomy + anchor[295] curve extraction

Date: 2026-12-20 · Branch `r145/progression` · Plan: `docs/plans/PLAN - Archetype-Driven
Emission.md` assumption 4 (lines 127-130) + sec 10/12 · Question: can the authentic GLOBAL
leveling curves (CacheDB.dbc anchor[295]) seed non-Bard window-B progression?

## 0. VERDICT (banner)

**SHIPPED: zero wire change + offline extraction + closed-by-analysis.** Bard/gate-off
output is byte-identical (proven by test, §6). Non-Bard progression emission stays the
Bard placeholder — changing it from this dig would require guessing FFMap header semantics
or inventing a chain slot that has never existed on the wire (three independent walls, §4).
The extraction itself SUCCEEDED: 122 curve rows decoded, 15 pinned with provenance
(`src/Aoc.GameServer/World/LevelingCurves.cs`, generated). Next lever = the trace run
card §5 (pre-declared readouts; nothing owed server-side).

## 1. Inputs

| Item | Path | Note |
|---|---|---|
| dbc source | `D:/DEV/AOC/GameFiles/.../CacheDB.dbc` (144,085,052 B) | READ-ONLY |
| dig scripts | `Debugging/r145_prog_{frames,join,namejoin,namejoin2,shapes,rows,gcheck,gcheck2,gen}.py` | rerun: `python -I -X utf8 Debugging\<script>.py` (writes ONLY under this tree) |
| capture oracle | `src/Aoc.GameServer.Tests/Oracle/PlayerConfigWindowProbe.cs` (ch3 seq 993..996) | window B merge |
| prior ownership | `Debugging/README-v55-leveling-ordinal-capture.md` (ordinals + h5 records), `Debugging/per_class_ground_truth_census_r141.md` sec 6 (curve census) | not re-derived here |

## 2. FFMap delta-header anatomy (window B, bit-exact)

XPTracker property stream starts at window-B bit **3148**; three
`[SerializeInt(13) ordinal][16b SIP=P]` entries follow (v55 ordinals: 2=Experience,
5=Certifications, 6=SkillTreePurchasesFastMap):

| Entry | header bits | payload P | payload range | delta header (observed) | elements |
|---|---|---|---|---|---|
| h2 ord2 | 3148..3168 (4+16) | 129 | 3168..**3297** | `alloc=3, u64 0, changed=0, 1b=0` → **129 bits, no tail** | 0 |
| h5 ord5 | 3297..3316 (3+16) | 5255 | 3316..8571 | `89, 0, 44, 0, tail u32=1` → 161 bits | 22 records (internals: README-v55 owns) |
| h6 ord6 | 8571..8590 (3+16) | 2609 | 8590..**11199** | `25, 0, 12, 0, tail u32=1` → 161 bits | 16 chain entries = 2,448 b |

DeltaHeader law (byte-verified this round by walking the capture with our own readers —
pins in `ProgressionSeedTests.CaptureWindowB_XpTrackerDeltaHeaders_Anatomy`):

```
[u32 alloc][u64 0][u32 changed][1b 0]          = 129 bits   (h2 ENDS here - P consumed)
[u32 tail=1]                                    +32 = 161    (h5/h6 only)
elements…                                       up to P      (h6: first key u64 = 0x5429E4BFDB512A84)
```

Field-by-field status:

| Field | value(s) proven | semantics |
|---|---|---|
| ordinal + SIP P | 2/129, 5/5255, 6/2609 | PROVEN — P drives the parse (boundary-driven; the only self-consistent reading) |
| `alloc` u32 | 3 / 89 / 25 | OBSERVED-VALUE-ONLY. NEVER matches the element count (0/22/16) → not "count of elements". Candidate: pre-change allocated slot count — **undeciphered** |
| u64 gap | always 0 | observed |
| `changed` u32 | 0 / 44 / 12 | OBSERVED-VALUE-ONLY — likewise ≠ element count; **undeciphered** |
| `1b` | always 0 | observed |
| `tail` u32 | absent (h2) / 1 (h5,h6) | present exactly when elements>0 IN THESE THREE SAMPLES — 2 positives + 1 negative; not enough to call it a has-data gate |
| h6 chain | 16 entries, A-group `0x04224F3ACCDD26A6` / B-group `0x434767EE0D8559EC` | PROVEN grammar (`MapEntryWriter`), bit-exact reproduction shipped since r69 |

**Off-by-one law honored:** every offset/id/frame above cross-checked twice (reader walk +
bit-exact emitter comparison).

## 3. Extraction — anchor[295] CURVE table (CacheDB.dbc)

Anchor law + pins (asserted in `r145_prog_gen.py`): typeHash `0x61A95485CA13E0CE`,
section @101,683,428, 84,155 B, count 122 → **122 distinct row ids** (census F=115, G=3,
B=3, TAIL=1 — assertion, no unexplained bytes).

Row frame law:

```
[u64 id][u64 0][u32 text-pool ptr][variable pad] …
F: u16 0x0043 marker @+0x14..+0x2A, u16 count @+4, f32 1.0 @marker+0x0B,
   keyframes f32 stride 27 ([f32 value][22 pad][u16 tail] — tail meaning unknown)
G: no 0x0043 marker; [pool2 u32][u32 count] frame, SAME stride-27 key layout (gcheck2)
B: stub — FLT_MAX (0x7F7FFFFF) + duplicated external ptr 0x000E4132, NO inline keyframes
TAIL: 122nd row truncated at the section end (header-only)
```

**Name→id join — PROVEN NEGATIVE (strengthened).** The design names (`Adventuring_LevelUpCurve`,
`Adventuring_BaseXP_T1/T2/T3(_Novice)`, `Base_Kill_XP`, `Base_Quest_XP`, `Experience_LevelDiff_*`)
each occur EXACTLY ONCE file-wide, inside the `[u32 len][name+NUL]` chain-context runs at
141,890,129..141,892,500 — no payload, no pointer to row ids. The row `text-pool` ptrs point
INTO anchor[59] bracketed-GUID/localization strings (quest dialogue fragments — probe
`r145_prog_namejoin2.py` dumps), NOT display names. Meaning is joined ONLY through the
`EvalCurve($#7037248826340794574:<decId>$, x)` expression references — 447 sites, 99 distinct
objects, all 99 landing on this table (447 = 0x61A95485CA13E0CE decimal). Every shipped label
is therefore a USE-derived label with its call-site text quoted; none claims a census name as fact.

Named rows (full keyframes verbatim in `World/LevelingCurves.cs`; ids DEC↔HEX verified):

| Row (generated name) | id | keys | shape | first → last keyframe | use evidence |
|---|---|---|---|---|---|
| `XpBaseByTargetLevel` | `5429E56F4B0E001B` | 51 | F | 0 → 207,449,904 | `EvalCurve(id, TargetLevel)` as `const baseXpMult` (×21) |
| `XpPerLevel` | `5429E792514D000B` | 50 | F | 139 → 5,882 | `EvalCurve(id, 25.0/15.0/9.0)` as `const xp` (×16) |
| `XpLevelDecay` | `5429E7F54E460B11` | 26 | F | 1.0 → 0.5 | `EvalCurve(id, 15.0)` as `const xp` (×10) |
| `XpDebtFraction` | `5429E570535D020B` | 50 | F | 0.33126 → 0.67979 | `EvalCurve(id, 15.0) * curLevelXP + xpDebt` (×13) |
| `LevelDecayByDiff` | `5429E72ABD350034` | 11 | F | **1.0** → 0.0 | `EvalCurve(id, TargetLevel-PlayerLevel)` as `const levelDeltaMult` (×2) |
| `XpPerLevelDiff` | `5429E72CC7B20000` | 11 | F | 0 → 25 | `EvalCurve(id, Delta) * (grantXP/5)` (×1) |
| `XpPerQuest` | `5429E92578DF0001` | — | TAIL | header-only | `const XpPerQuest`, FTUE_XP_Easy (×4) |
| `LevelUpCurveSeriesA/B/C` | `5429E5CA7F940002` / `5429E65EFCA30005` / `5429E66C36B40001` | 12 | G | **0,10,316,700,1264,1984,2880,3712,4448,5840,7008,8409** (identical all three) | no EvalCurve site (design-map consumers); LevelUpCurve-trio candidates, UNPROVEN |
| `XpCurveExternal132` | `5429E792513A000A` | 0 | B stub | — | the MOST-referenced leveling curve (×132) — keyframes externalized |
| `XpCurveExternal10` | `5429E79251140009` | 0 | B stub | — | same XP formula family (×10) |
| `CurveExternalStub3` | `5429E75B07350153` | 0 | B stub | — | third stub, same shared ptr `0x000E4132` |
| `TotalStatsByLevel` | `5429E679A4650000` | 51 | F | 0 → 38.41 | CONTEXT row (level-scaled totals) |
| `StatScaleByLevelTrap` | `5429E526CDC40000` | 50 | F | 30 → 516 | CONTEXT row — the anchor[171] **curve-trap** family (level scaling, never starting values) |

Honesty ledger (round-brief expectations vs reality):

- "11 keyframes starting at 1.0" — **FOUND** = `LevelDecayByDiff` (1.0, 0.9, … 0.0).
- "12 keyframes 0,10,316,…" — **FOUND** = the three shape-G rows (identical series; trio
  candidacy plausible, unproven — labelled as candidates everywhere).
- "20 keyframes starting from 150" — **DOES NOT EXIST**: the full 122-row census contains
  NO 20-key row and NO row starting at 150 (`r145_prog_gcheck2.py` count scan). Do not
  invent one.
- The heavily-used XP curve (×132) is a **STUB** — the authentic per-level XP ladder the
  client actually evaluates is NOT inline in the dbc; it rides externalized DesignAssets
  (r141 census: the `/Game/DesignAssets/Artisanship/*LevelUpCurve` trio).
- **No per-class XP curves exist** (census-proved, unchanged): every named curve is global.
  Class differentiation of progression has no design-data basis — do not fabricate it.

## 4. Why zero wire change (the three walls)

1. **No slot.** Window-B h6 chain entries carry ONLY Skill (`0x04224F3ACCDD26A6`) and
   SkillRank (`0x434767EE0D8559EC`) design-table ids — the only two table prefixes EVER
   observed on the wire. Curve ids of typeHash `0x61A95485CA13E0CE` have never ridden the
   wire; injecting them would be grammar invention, not data change.
2. **No header semantics.** Shipping non-Bard values requires setting alloc/changed/tail
   for values the genuine client writes itself; their functional meaning is undeciphered
   from the single capture (25/12/1 vs 16 elements; zero-element h2 proves counts ≠ elements).
   A wrong-but-plausible header is worse than the placeholder.
3. **No failure to fix.** The Bard placeholder has ridden non-Bard boots since r139
   **live-healthy** (client evaluates it, no Mismatch/error). Closed-by-analysis is the
   honest verdict for the emission side; the data side shipped instead so a future round
   (or the trace below) can swap real curves with no plumbing work.

## 5. TRACE RUN CARD (r145-trace) — for the human, x64dbg; server UNCHANGED, zero keypresses

Purpose: resolve the two undecipherables WITHOUT guessing — (a) does the genuine client ever
evaluate the externalized XP stub, and with what runtime keyframes; (b) what delta headers does
a genuine SERVER send for a non-Bard at login (needs a genuine-server capture — out of scope
here, see STATUS runbook). Rig per `docs/RUNBOOK-trace-v81d.md`; pins discoverable via FName
(fill addresses in the human's IDA session — keep pin anchors in the SDK symbol names):

- `P1` `UCurveFloat`-style getter used by the design `EvalCurve` thunk (anchor: the ×132 stub
  object `0x5429E792513A000A` / DEC 6064632988845080586). **Pre-declared R1:** hit with
  `this` object = the stub id ⇒ dump 12-50 keyframes from object memory ⇒ THOSE are the real
  Adventuring ladder ⇒ future round ships them into `LevelingCurves.XpCurveExternal132`
  (generated file accepts them with no emission change). Zero hits ⇒ XP comes from a parent
  class/replicated field, not EvalCurve — extraction verdict stands, wall 1 confirmed.
- `P2` `ULevelingComponent` property writes at login (Experience/Level — find via the property
  accessors, NOT offsets). **Pre-declared R2:** fresh character = level 1, XP 0 — any nonzero
  write before our window-B arrives ⇒ the genuine server seeds values client-side (reopens
  assumption 4). Expect: no XP writes for our emulator boots (our stream sends no Experience
  delta — v55 h2 zero-element shape).
- `P3` (optional, cheap): BP the client's window-B h6 receipt (chain-reader already exists
  client-side) and log parsed (key, group, value) triples — validates our MapEntryWriter
  reading against the client parser at runtime.

Signatures to beat: none (no emission change shipped). This card is DISCOVERY, not validation.

## 6. LIVE VERIFICATION CARD (this branch, real AOCClient.exe)

Boot: `dotnet run --project src/Aoc.Server` (normal args, **no** `AOC_ARCHETYPE_DRIVE`);
client → login → CREATE/SELECT a FRESH character → world entry → idle 10 s → quit.

| Check | Expected | Why |
|---|---|---|
| Level display | **1, XP bar empty, unchanged vs main** | display invariant: fresh char = level 1 / zero XP; this round changed ZERO bits (proven: `EmittedXpTrackerMap_DefaultProfile_MatchesCaptureHeaderAndBits` + full suite) |
| Client `AOC.log` | **zero `Mismatch` reads, zero `BunchIsError`** | window-B geometry untouched (2628-bit block, 25/0/12/0/1 header) |
| Host log | **exactly one STORAGE-REPLY line** (storage-window law, r133-r135b2) | unrelated to progression but part of the standing boot verdict |
| World entry + HUD | boots to playable, no new error class | same baseline as r144 branch runs |

Verdict rule: any delta vs main on these four lines ⇒ DO NOT MERGE; the only permitted diff
this round is the level-1 character looking EXACTLY as it does on main.

## 7. Files + gates

- Shipped code: `src/Aoc.GameServer/World/LevelingCurves.cs` (GENERATED — rerun
  `python -I -X utf8 Debugging\r145_prog_gen.py`; asserts anchor geometry + site counts, fails
  loudly if the dbc moved), `src/Aoc.GameServer.Tests/ProgressionSeedTests.cs` (5 tests:
  capture anatomy, default-profile bit-exactness, kit byte-identity default/Bard/Mage/null
  paths, census geometry, named-row keyframe pins).
- Dig scripts (all rerunnable, worktree-relative): `r145_prog_frames/join/namejoin/namejoin2/
  shapes/rows/gcheck/gcheck2/gen.py`; JSON side-outputs under `Debugging/output/`.
- NOT touched: `docs/STATUS.md`, `Debugging/ord4_reader_runbook.md`, `docs/wire/*`, existing
  test pins, the BUILD STAMP, GameServer.cs STORAGE-REPLY label.
- Gates: see the round commit message / final report for suite counts.
