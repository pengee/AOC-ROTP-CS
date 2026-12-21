# r147 — Finishing the Renkai-Female body: offline forensics verdict

**Round:** r147 (opens from commit `14eccb4`, BodySync attempt-4 LIVE VERDICT PASS)
**Date:** 2026-12-21
**Mode:** OFFLINE FORENSICS ONLY — nothing shipped on the wire, no emission changes, no GameFiles touches.
Sole forensic input: `GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc`
(144,085,052 B, read-only) + the archived attempt-4 client log.
**Question:** attempt-4 left a PARTIAL RenF body (eyes: hair / upper-torso / pants correct; **head = male;
lower-torso, upper-legs, wrists missing**). Why, and what is the lever that finishes it?

**Evidence artifacts (all rerunnable with `python -I -X utf8 <script>`):**

| Script | Output | Covers |
|---|---|---|
| `r147_q1_map_framing.py` | `output/r147_q1_map_framing.txt` | Q1 map framing + key-law test |
| `r147_q2_record_autopsy.py` | `output/r147_q2_record_autopsy.txt` | Q2 def/record/meshset autopsy |
| `r147_q3_row_survey.py` | `output/r147_q3_row_survey.txt` | Q3 row×cell resolution survey |

Store anchors used throughout (identified by typeHash — sec-numbers drift between builds):

| Store | typeHash | file offset | len |
|---|---|---|---|
| sec241 RGA-defs | `0x55A077F5C133D504` | 96975549 | 7964 |
| sec242 race→def map | `0x23C75FB2DCB21FEE` | 96983513 | 10756 = 28×0x180 + 4 |
| sec243 RGA-records | `0x4895EF6DE5B8ACEE` | 96994269 | 26716 |
| sec276 MeshSets | `0x0FAE7661DAE434A9` | 101231073 | 3528 |

---

## VERDICT (one paragraph)

The keyed map entry is **not sparse and not misframed** — it is a fully-framed, complete-SHAPE record that
is a **KaeM-clone**: `0x5429E5A50AFD0007` → def(sec241@0x19AB, auxCount=0) → RGA record `0x5429E6ACC4DB011C`
whose 3 PART refs are byte-identical to the **KaeM runtime record's** part triplet (`6259A78E567B / 6259A71B5679 /
6259A75C567A`) and whose meshset `0x5429E6ED98BC0000` is a rebranded copy of the **KaeM meshset group with one
member swapped**. Meanwhile the **real female-Renkai chain exists, complete, in the same stores**
(record `0x5429E41084630004` → meshset `0x5429E5A513B40001` — exactly the RenF Guid the live client logs at f124
AND in-world at f216 — with its own 3 parts + 5 aux), embedded from def `0x0000637CE709567A`, which the shipped
game itself wires at sec242 **rec2/slot3 and rec12/slot3**. The client therefore renders from TWO sources:
the race/gender **meshset registry resolves correctly** (real RenF-rt guid), while the **cell-word def chain
delivers KaeM parts/materials** — that mismatch is the partial body. Fix = point the player row's RenF cell at
the real def word. Ranked fixes in §F.

---

## Q1 — Keyed-entry framing and the "key law"

### Framing (byte-solid, all 504 cells validate)

sec242 = 28 records × stride `0x180` (+4 trailing bytes). Per record:

```
+0x000  [7B]  inter-record trailer (heap-ptr tail of the PREVIOUS record; zeros only before rec0)
+0x007  18 slots × 20B:  [u64 def design-word][u64 type 0x55A077F5C133D504][u32 rt-ptr][u32 pad]
+0x16F  [u64] record self-id
```

Every slot's middle u64 is the sec241 typeHash (asserted for all 28×18 in `r147_q1_map_framing.py`),
which is what pins the frame — the "7-byte header" is not guaranteed zero. Empty cells carry word=0 with a
sentinel `0x00000063` in the rt-ptr column (not a pointer).

Runtime anchoring stands (attempt-4, 4/4): rec0 = all-template row (`636938B35679` everywhere);
rec1 = the player row — cell0 `62598D32567E` (KaeM default), cell8 `62B1A23E5698`, cell9 **keyed**
`5429E5A50AFD0007` (mirror write flipped rga to materialized `0x5429E5A50AFD0000`), cell11 `62BB12A256C1`.

### Corrections this round establishes

1. **W8a's "e8 special / misaligned RenF" was an artifact of reading the stride from +27 instead of +0x07.**
   With correct framing: `0x62386AD55678` is rec1 **slot10 (VekM)** and `0x62B1A4BF56A8` is slot12 (EmpM).
   There is **no plain-RenF entry being shadowed anywhere** — rec1's RenF cell IS the keyed word;
   all other rows leave slot9 zero.
2. **The "key law" (`low-u16 = race*2+gender`) is REFUTED as a law.** It holds at exactly ONE deployment of 24
   (the keyed RenF word: tail `7` = wire-race 3 ×2 + gender 1). The same scheme mis-places every sibling:
   `5429E744ADEF0000` (tail 0) sits in **DunM** cells of recs 2/17/21; `5429E744AE180001` (tail 1) in **DunF**;
   and whole families carry allocation-sequence tails outside [0,18) (`0x00FA`, `0x0168/0x0169`,
   `0x0443–0x0445`, `0x1572/0x1573`). rec15's self tail `0x0443` even differs from the cells it carries
   (`0x0444/0x0445`). **The tail is a record sub-id from the 5429 allocation block. Never derive or place a
   cell word by tail arithmetic — copy words verbatim from `output/r147_q1_map_framing.txt`.**

---

## Q2 — Autopsy of `0x5429E5A50AFD…`: what the keyed chain actually contains

### sec243 record framing (decoded this round)

Record marker `602ccc3ff651330a` appears 786× in sec243 (generic serialization tag) — a TRUE RGA record is
identified by the token at `marker+0x18` == meshset type `0x0FAE7661DAE434A9`. 22 true records found.
Header: own-id at `marker−0x24` (sometimes `−0x20`, header length varies); fields
`[u32 ver=0x63][u32 n=1][u64 meshset][u64 0FAE…][u32 ptr]`, then ref entries tagged by
`0x2DCF0D49CC6F97E9` = PART-ref and `0x091B45DFDD30B696` = AUX-ref (id = u64 preceding each token).
**Every body record has exactly 3 PART refs** — density is NOT the discriminator.

### sec241 def framing

`[u64 own][u64 0][u64 heap-ptr][u64 embRec→sec243][u64 4895…][ptrs…][u32 auxCount][aux refs…][optional body-build double arrays]`
(emb/TDEF pair may sit +4 further in some defs — scan, don't assume). RenM's def (row1 cell8) carries inline
scale/build doubles (`3FC999999999999A` = 0.2 …); the **keyed def has auxCount=0 and a zero tail**.

### The two RenF chains, side by side

```
KEYED (attempt-4, PARTIAL BODY)
  cell word  0x5429E5A50AFD0007            (rec1/slot9; unique in file: 1× sec241 + 1× sec242)
  def@0x19AB own=5429E5A50AFD0007  emb →   rec 0x5429E6ACC4DB011C   [def auxCount = 0]
  rec@0x5B5B meshset 0x5429E6ED98BC0000    PARTs = 6259A78E567B, 6259A71B5679, 6259A75C567A   <<< KaeM triplet
                                            AUX  = 19 (5429E5BA4D74..78 family + 5429E5C39EFD0000 + E6B0A8BA spacers)

REAL (complete; the game's own creator-family wiring)
  def        0x0000637CE709567A            (sec241@0x17B7; LIVE in map at rec2/slot3 AND rec12/slot3, rt-ptr 0xB83823)
  emb →      rec 0x5429E41084630004
  rec@0x557B meshset 0x5429E5A513B40001    PARTs = 5429E5A51A120002, 5429E7ECD89F0007, 5429E7ECD8820006 (new family)
                                            AUX  = 5  (5429E8026158, E7F65D21, E6BB11DB/06, E6BB127B/08)
```

Decisive comparisons (all from `output/r147_q2_record_autopsy.txt`):

* Record `0x5429E6ACC4DB011C`'s PART triplet **equals** the KaeM runtime record (`own=0x63693931567C`,
  marker@0x00C3, meshset `0x625988E45679` = the KaeM Guid from the log) — same 3 ids, 18-vs-19 aux that are
  the same 5429E5BA4D74..78 material family. It is a KaeM record wearing a RenF name-stamp.
* sec276 meshset groups: every race group = 7 member slots (5 filled + 2 structurally empty) + self-id entry
  (type=0). **g01** (self `625988E45679` = KaeM-rt) vs **g18** (self `5429E6ED98BC0000`, the keyed chain's
  meshset) differ in **exactly ONE member**: slot1 `0x62598DDC567F → 0x5429E6EC56460004`. g18 IS g01.
* **g16** (self `0x5429E5A513B40001`) = the REAL RenF-rt group: members `5429E5A50964/0D02/0966/0961/0970`
  (its own new-family set), same 5+2 shape as every other race — nothing about the real RenF data is "WIP-sparse"
  at meshset level.
* Client-log cross-check (`ClientLogs/AOC-bodysync-attempt4-VERDICTPASS-2026-12-21.log`):
  lines 1526/1527 (f124, lobby) **and 7016/7017 (f216, world +46s)**:
  `DecalScale ... MeshSet: { Name: RenF, Guid: 6064630870394011649 }` — 6064630870394011649 = **`0x5429E5A513B40001`**
  = g16. The keyed chain's `0x5429E6ED98BC0000` NEVER appears in any log.

### Reconciled model (explains the exact eye-report)

World body resolution is **two-source**: (a) the race/gender **meshset registry** resolves correctly to real
RenF-rt (hence hair/upper-torso/pants right, RenF guid logged), while (b) the **cell-word def chain** —
what the mirror write actually steers (`sub_5FFECF0` resolve-by-cell, runbook line ~591) — supplies the
**RGA parts + material aux**. For cell9 that chain is the KaeM clone with **auxCount=0 def**: male head part
substitution + parts that don't correspond to the real RenF record's part list → head=male,
lower-torso / upper-legs / wrists never get their part/material refs. (Slot→region semantics are not derivable
offline from the dbc; we do not claim more than the chain mismatch.)

---

## Q3 — Row survey: is there ANY row that ships a complete female Renkai?

`r147_q3_row_survey.py` resolves all 28×18 cells through the full def→record→meshset join. Result:

* **slot9 (RenF):** rec0 = template word (all 18 cells `636938B35679`); rec1 = keyed `5429E5A50AFD0007`
  (KaeM-clone); recs 2–27 = **zero** (client falls back to the builtin template body).
  **No row anywhere wires a real female-Renkai into the RenF cell → the row-swap idea is dead, reconfirmed.**
* The **real** RenF def word appears on the map exactly twice: **rec2/slot3 and rec12/slot3** — the same word,
  same rt-ptr (`0xB83823`), in rows whose other cells mix creator-family defs (`637CE2F95678`, `637CE6C95679`)
  with special rows (rec12/slot0 `5429E6EC55E00003` → real **RenM-rt** meshset). Interpretation: these are
  special-use rows (preview/population variants); the player row is rec1 and the selector never reads rec2/12
  for a (Renkai, Female) player.
* Caution for anyone reusing the display-order labels: rec1's cell CONTENTS are not race-labeled correctly
  beyond the 4 runtime-anchored cells (e.g. slot7 word → VekF-rt record, slot14 word → RenM-rt meshset).
  The slot INDEX (9 for Ren,F under the display order) is what the runtime selector uses; content labels drift.

---

## Q4 — The customization layer (ch19 morph block / CustomizationJson)

* Store truth (`src/Aoc.Server/data/emulator.db`, attempt-4 character id=8 `RenKaiMage`): `CustomizationJson`
  = 41 keys — `presetGuid:"0"`, `skinSet` (int), morph floats (`faceMorphWeightMaps`), proportions
  (`sectionsValues`), color/style guids (eye/hair/skin/decal), helmet/cape flags, plus **`race`/`gender` as
  strings only**. Across ALL 7 characters: zero keys carry body part/meshset/def ids. `presetGuid` is `"0"`
  for every character (the W8b seam; refuted as a lever at W9 and never re-opened; AOC_ARCHETYPE_DRIVE is the
  live identity channel since r140).
* `MorphBlockSynthesizer.WriteStructValue` rides exactly this payload (law M1 native struct). The morph block
  **deforms whatever body the chain delivered** — the r122g-B7 "beard survives a race flip" fact is the
  orthogonal-channel proof. It cannot ADD missing part/mesh wiring.
* **Therefore the attempt-4 commit hypothesis ("per-part completion = creator customization / preset seam")
  is superseded**: completion lives in the map cell → def → record chain (Q2). The replay dumps
  (`Debugging/output/Appearance/Replay/*.txt`) likewise show equipment rides the ItemAppearanceSet domain
  (Helmet/Chest/Legs/Feet RecordGuids), disjoint from body parts — wrist coverage comes from the body
  record's aux, not an equip slot.

---

## Q5 — Live corroboration card (for the orchestrator / next live round)

Nothing here is shipped; this is the experiment card the offline verdict produces. Mechanics unchanged:
store row identity via `AOC_ARCHETYPE_DRIVE`/`AOC_BCI_IDENTITY` (default ON), BodySync mirror bytes
(comp+0x782/0x783) via the v1.1.0 async worker, **no ScriptCall re-trigger** (banned, v2a law), natural
AsyncInit re-init lands ~+1 s after a mirror write; a short re-boot is allowed as re-init trigger.
Each entry = one cell-word patch to the **in-memory copy** of rec1/slot9 (never the dbc — GameFiles untouched).

| # | cell9 word | chain it selects | expected eyes-report | risk / honesty |
|---|---|---|---|---|
| 0 | `5429E5A50AFD0007` (current) | KaeM-clone rec + RenF-named meshset | partial body (baseline) | known |
| **1** | **`0x0000637CE709567A`** | rec `5429E41084630004` → real RenF-rt parts + 5 aux | female head; all four missing regions appear | record has only 5 aux vs KaeM 18 → some material variants may fall back to defaults |
| 2 | `5429E6EC55E00003` | rec `62B19E0F5682` → complete **RenM-rt** male | full adult male Renkai body | male — "complete Renkai" fallback, not female |
| 3 | `5429E41083370002` | shared builtin template rec `62A0F22F5678` | full (KaeM-flavored) body | obviously not Renkai |

Procedure per candidate (mirrors attempt-4's proven sequence):

1. Boot to world with the RenKaiMage row (race=Renkai, gender=Female). Baseline lines: rga cell0
   `0x62598D32567E`, `MeshSet { Name: RenF, Guid: 6064630870394011649 }` (lobby).
2. **Cell patch:** locate the loaded sec242 row in client memory by the unique pair anchor
   `{u64 0x000062598D32567E}` at X and `{u64 0x5429E5A50AFD0007}` at X+`0xB4` (9 slots × 0x14), with
   `0x55A077F5C133D504` type tokens between — then write the candidate word over slot9's u64.
   Anchor **verified in-file: exactly 1 hit** at file offset `0x5C7DB60` (rec1 base `0x5C7DB59`, `r147_q1_map_framing.py`
   pair-anchor block) — so the pattern is unambiguous. (First-step file/symbol:
   `ClientMods/BodySync/mod/scripts/main.lua` — new stage S2.5 CELL-PATCH after mirror-write; UE4SS
   `FindAll`/memory-scan per existing safe-primitives law, Lua thread only.)
3. Trigger re-init **naturally** (write mirror bytes idempotently or short re-boot; never ScriptCall).
   Falsifier: if no rga re-read within WATCH_S=240 s, the selector caches the word at boot — then the patch
   lands only after a short re-boot (the store re-resolves per-process; live re-read of a cell word within a
   session has NOT been directly observed — attempt-4 only proved re-read of the *cell index* via mirror bytes).
4. Read-out: log `DecalScale … MeshSet` lines (expect still Name: RenF, Guid `0x5429E5A513B40001`), rga flip
   line, then EYES on the four regions: head gender, lower-torso, upper-legs, wrists.

Interpretation guide: candidate 1 PASS = verdict confirmed + body finished. Candidate 1 renders female head but
material gaps = the 5-aux thinness — document as new-family data WIP, next lever = aux list completion (offline:
compare `E6BB11DB/E6BB127B` aux ids against KaeM's per-region aux families). Candidate 1 no-change = two-source
model wrong; re-open from the `sub_5FFECF0` resolve body (runbook ~line 591) with a fresh decompile pass.

---

## F — Ranked fixes (for whoever ships; nothing shipped this round)

1. **BodySync v1.2.0 cell-word patch** — rec1/slot9 := `0x0000637CE709567A` (game's own real-RenF def,
   live-deployed in shipped cells ⇒ lookup is proven-resolvable). First step: `ClientMods/BodySync/mod/scripts/main.lua`
   stage S2.5 per §Q5-2; keep mirror law v1.1.0 untouched; version in `VERSIONS.md`, run card in `README.md`.
2. **Same lane, fallback words** `5429E6EC55E00003` / `5429E41083370002` (complete male Renkai / builtin body)
   if candidate-1 material thinness is unacceptable — one-constant change.
3. **Server-side**: none required — the emitter/morph path is exonerated (Q4); do NOT add wire gates (r140).
4. **Dead lanes (documented, do not re-open):** row-swap (Q3), key-law word derivation (Q1 — disproven),
   customization/preset completion (Q4 — superseded; commit `14eccb4`'s hypothesis), dbc edits (read-only law),
   ScriptCall re-trigger (v2a ban).

## User expectations (honest)

* The data for a complete female Renkai **exists in the shipped client** — this is a wiring fix, not asset theft.
* Candidate 1 may still land with **material-level thinness** (real RenF record has 5 aux vs KaeM's 18): that
  residual would be genuinely WIP game data, and the visible result would already beat attempt-4.
* One live boot per candidate; verdict is eyes-on at first natural re-init (~+1 s after mirror write) or after a
  short re-boot.
