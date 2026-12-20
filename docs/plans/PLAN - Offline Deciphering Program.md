# r123 — OFFLINE DECIPHERING PROGRAM (the appearance saga's endgame + the constants ledger)

> **Status:** ACTIVE (2026-12-16) — offline-first pivot held: the W-board is ANSWERED and the body lever is CLOSED with a NEGATIVE result (r130 client body law + the r131 `AOC_ORD4_OVERRIDE` row census: non-Kaelar-male bodies are unreachable from server-emitted data on this build). The W6f/W6e/W6d batches below are SUPERSEDED (sec 7) and must NOT be run; the one confirmation this program still owes is **RERUN B5**, which now belongs to `plans/PLAN - Archetype-Driven Emission.md` sec 9. Constants: the r132 parameterization audit certifies ZERO unknown-emitted data (sec 5).
Owner doc. Opened 2026-12-11 by user directive: *"we should regroup … we are having to cycle through
manual testing / capturing too much … focus on deciphering."* Live runs become **batched
confirmations only** (pre-declared question lists, USER executes, on their word). All discovery is
offline from here.

## 0. State this program starts from (certified)

- **Emitted capture bits = 0 %** since r105b; production holds zero capture arrays / decoder blobs
  (`CaptureCertificationTests` pins it; re-verified by grep 2026-12-11). The residual capture-era
  debt is NOT data — it is (a) a finite inventory of constants whose provenance is "first capture"
  and (b) open SEMANTICS.
- **BCI identity law (r122j/k):** Race = walk handle 10 (4b), Gender = 11 (2b) on the ch3
  BaseCharacterInfo chain — LIVE-PROVEN (B10: UI shows VEK, zero wire errors).
- **ord-4 law (B7/B11, widened):** morph-block ord-4 (SharedAppearanceInfoId) = body PRESET
  (proportions / sockets / materials), NEVER race/gender. The universe = 5 shipped section-16
  records (`E90A16B9004E` clean base / `D3D50D0000` Hatemost / `D51CE60000` boonthug /
  `DE51B1008D` ghost-fragment / `E5141B20156F`); purple = ONLY the generic sub-record
  `E86273BB0001`; queued default = `E90A16B9004E`.
- **B12 finding, CORRECTED by W1 (2026-12-11):** the VekF resolution + six Vek_F clothing rebuilds
  (frames 521–536) belong to the **create/select world** (three roster previews; frame counters are
  per-world). IN-WORLD (TESTVEKMAGE + `E90A16B9004E`, entry f267) the client logged ONLY `KaeM`
  MeshSet resolutions and ZERO RaceGender/SharedAppearanceInfo errors — it resolved the base body
  cleanly with DEFAULT race bytes. The race/gender data reached CharacterInfo (B10 UI) but NEVER
  reached the appearance component's mirror bytes.
- **W1 CLOSED — BASE BODY LAW (r123, full evidence in `Debugging/ord4_reader_runbook.md`
  "W1 / D1.1"):** in-world base body = `CharacterAppearanceComponent` mirror bytes (Gender +0x782,
  Race +0x783), seeded ONCE at component construction from CharacterInfo +0x150/+0x151
  (`sub_5F1B890` → `SetRace`/`SetGender`); no replication path ever re-pushes them (every static
  setter caller is a creator flow). The ord-4 record carries the embedded `RaceGenderAppearanceMap`
  ref; lookups key on the mirror bytes. ~~D1.2 verdict: ORDERING fix (b')~~ — **SUPERSEDED by W7g
  (2026-12-12): ordering never mattered — the mirror setters REJECT role 3 (AutonomousProxy)
  outright (gate `sub_56F0EC0` = {1 Authority, 2 Simulated, 0 None}), so no BCI byte, at any time,
  can move the local pawn's mirror. The body input is the record-ref slot (below).**
- **W7g CLOSED 2026-12-12 — THE FINAL BODY LAW + W8a/W8b (runbook "W7g"/"W8a"/"W8b"):** the client
  repaint `sub_5FE9BB0` reads the NET `CharacterCustomization` @0x690 **record-ref** FIRST — the
  server's `LoadCharacter` (`sub_6C266A0`, caller = GameMode `AoCSpawnDefaultPawnAtTransform`)
  writes the resolved RaceGenderAppearanceRecord id there via appearance-comp `vtbl+1672`
  (source `FCharacterData+0x130` = the customization's **int64 `PresetGuid` member 0**, SDK-verified;
  despite the name a design id of the EyeColor family). THE MAP: fixture map `0x61AF485F567A`
  (sec243) slot 10 VekM `0x62BB12A256C1` / slot 11 VekF `0x62B1A4BF56A8`, stored u64s **RAW** —
  the r122g "wire = id<<16" was a 5429-family artifact (their stored low-16 are genuinely zero).
  **W8b SHIPPED the lever: `AOC_PRESET_OVERRIDE` (hex u64, gate-OFF, stamp r124)** writes that
  first presence slot (OVERRIDE > store-json, both models, `[Sequencer] PRESET` truth line);
  unset = byte-identical. Confirmation spec = §7 (rewritten).
- **The hex-decoded MeshSet ids (new lead, 2026-12-11):**
  `KaeM=0x0000625988E45679`, `VekF=0x000062BB11D156BD`, `RenM=0x000062B1A0BF568E`,
  MeshSet typeHash `0x0FAE7661DAE434A9`. Same 0x62-family as our ch19-wrapper constant
  `PrimaryClassId=0x000062CEC20F5679` — and it **shares low-16 0x5679 with KaeM exactly**.
  The "bard display" suspect and the MeshSet family are the SAME design space.
  **W3 probe landed (2026-12-11): the MeshSet table = dbc SECTION 277** (typeHash `0x0FAE7661DAE434A9`,
  3528 B = 21 records × 168 B, all three race ids in it); a second table (section 244) holds
  `[guid][typeHash]` MeshSet references; `PrimaryClassId` itself sits in sections 10 / 25 (×5) / 44.
  **dbc section-table geometry CORRECTED: base 0x3C, stride 32 (28B + 4 pad), count u32 at 0x14**
  (the r122k "stride 28 / count at 0x10" note was wrong — validated against the table-end token).

## 1. The CONTRACT for this program (binding)

1. **No exploratory live runs.** A run happens only as the W6 batch, with the question list frozen
   in §7 beforehand, executed by the USER, on their word. If a question cannot be answered
   offline, it goes on the batch list — it does NOT trigger an ad-hoc run.
2. Evidence hierarchy: IDA on the **Dec-9 `.i64` = the running build** (session `6808e7f4`;
   note: the worker self-exits on idle TTL — reopen via `idb_open`, the open call may time out
   while the worker spins up),
   READ-ONLY discipline: no renames that mutate the db unless a finding requires it — annotate
   locally) > `UE4SS_ObjectDump.txt` (Nov-24 live schema, offsets only) > `CacheDB.dbc` +
   `Debugging/dbc_dump.py` > fixtures (Debugging/output captures incl. the v81b walk table) > ClientLogs.
3. **Stale-SDK law**: `D:\DEV\AOC\SDK` is historical evidence ONLY (2 confirmed traps).
   **ASLR law**: ObjectDump `[f: …]` function pointers are from a DIFFERENT session base — NEVER
   rebase blindly; locate functions in IDA by FName/strings/xrefs, then cross-check semantics.
4. Wire changes ship the standard way: gate-OFF + exact-consumption/bit-identity tests → the W6
   batch confirms → default-ON flips + commits (feat/docs split) ONLY on the user's word.
   CLI-only knobs (`GetCommandLineArg`, CLI>env>default). Build stamp bump per ship round.
5. NO verbatim replay / no splicing (standing). Python with `-I`; STATUS.md edits are byte-surgery
   (assert exactly 2 NULs); DocTests gate stays green (no backticked slash-tokens that don't resolve).

## 2. Question board (the whole program in one view)

| Q | Question | Answered by |
|---|----------|-------------|
| Q1 | Who selects the BASE body mesh in-world, and from which inputs (ord-4 record? the RaceGenderAppearanceId @0x560 slot? CharacterInfo Race/Gender? something else)? | W1 — **ANSWERED (r130)**: the world-pawn body = `AsyncInit(ord-4 record, mirror cell)` behind a FIXED switch; the mirror bytes @0x782/0x783 have NO client writer, so the ord-4 row selects and nothing else is consumable |
| Q2 | WHEN does base selection run (actor-creation bind vs OnRep repaint)? Is the male torso a STALE BIND (r107p pattern) or a genuine input gap? | W1 — **ANSWERED (r130/r128)**: construction-time bind; no repaint path is reachable from our wire (the W6d inertness root cause), so a late write can never re-seed the body |
| Q3 | What is the section-16 record struct? Which fields produced the B11 per-preset differences (leg scale, sockets, ghost)? | W2 — **ANSWERED (r131 + the sec15/sec16 join)**: the records are body PRESETS (proportions / sockets / materials) and NEVER carry race; every shipped row's cell 0 renders KaeM-or-broken |
| Q4 | What are the `0x62…`-family MeshSet ids (dbc search + typeHash `0x0FAE7661DAE434A9` section)? Is `PrimaryClassId 0x62CEC20F5679` a MeshSet-family record (= why everyone reads as bard/KaeM-ish)? | W3 — **ANSWERED** (MeshSet = dbc section 277 + the r130 row-map join): the 0x62-family are design-table record ids; the bard/KaeM-ish read is the row-1 DEFAULT, not a MeshSet property |
| Q5 | Did the genuine server send ANY input for the base body / race body that we drop or never modeled (fixture re-walk vs the W1 read-set)? | W4 — ANSWERED: the genuine wire carries NO Race/Gender for the default-race fixture (UE skips CDO defaults); our gap is the CARRIER - identity never rides the pawn's bound ch19 BCI block (D4.2) |
| Q6 | What does `RaceGenderAppearanceId` actually hold on a genuine pawn, and who writes it (creator-only, or wire-driven)? | W1 + W4 — **ANSWERED (W10 law)**: NOT replicated at all (the live cmd table has no slot for it; the SaveData's Race/Gender/Class are RepSkip) — creator-local only |
| Q7 | Final constants ledger: every remaining magic value with its provenance and a law or a parked reason. | W5 — **CLOSED (r132)**: sec 5 + the r132 PARAMETERIZATION AUDIT in `Debugging/ord4_reader_runbook.md` (Group A parameterized / Group B frozen arbiters / Group C client-local) - zero unknown-emitted data |

## 3. Workstreams

### W1 — BASE-BODY SELECTION CHAIN (IDA) — the critical path — **DONE 2026-12-11 (D1.1 + D1.2 shipped to the runbook)**
Q1/Q2/Q6 ANSWERED (see the §0 W1 summary + the runbook law): record-driven map + construction-time
mirror-byte seed; `RaceGenderAppearanceId @0x560` demoted (never read in-world); Q2 = STALE SEED
(ordering), D1.2 = ORDERING fix feeding W5. One open sub-question folded into W2: does
`E90A16B9004E`'s embedded `RaceGenderAppearanceMap` contain the Vek entries (decode the map id from
the record grammar).
Original questions (kept for the record): Q1, Q2, Q6.
Method:
1. `find_regex` the exe for `DecalScale` / `found for MeshSet` (the LogAoC_Character logger that
   printed the B10/B12 lines) → the MeshSet-resolution function → its callers up to the component
   build path.
2. Locate `CharacterAppearanceComponent` / `CCAppearanceComponent` methods via FNames
   (`RaceGenderAppearanceId`, `SharedAppearanceInfoId`, `CharacterCustomization`,
   `ApplyCharacterCustomizationBP`); decompile the OnRep handlers (`OnRep_SharedAppearanceInfoId`,
   `OnRep_CharacterCustomization`) and the `UCharacterInfo` Race/Gender RepNotify handlers.
3. Read-set extraction (exact struct offsets — ObjectDump live values as the map):
   BaseModularAppearanceComponent: Skeleton 0x160, AppearanceIDs 0x4D0, SharedAppearanceInfoId
   0x4E0; CharacterAppearanceComponent: RaceGenderAppearanceId 0x560, CharacterCustomization 0x690;
   CharacterInfo: Race 0x150, Gender 0x151.
4. Timing determination: does the base-mesh selection execute at component Initialize/BeginPlay
   (pre-BCI-arrival = stale-bind shape) or inside a repaint reachable post-entry? Who WRITES
   RaceGenderAppearanceId (creator flow only? a subsystem? the RepNotify?).
Deliverables:
- **D1.1** "BASE BODY LAW" section in `Debugging/ord4_reader_runbook.md` (inputs × timing × writer).
- **D1.2** Verdict + fix shape: (a) wire must carry a new input (→ W5 code work), (b) repaint
  timing fix, or (c) client-local, appearance-complete-with-cloth (torso = the record's preset,
  race only via MeshSet/cloth = accepted model).
Gate: none live — a written, evidence-cited law (every claim = function address + decompile note).

### W2 — SECTION-16 RECORD GRAMMAR (IDA + dbc, scoped by W1) [~1 session]
Questions: Q3.
Method: IDA the design-data reader for SharedAppearanceInfo (provider singleton `sub_61D99C0`,
28B envelope reader `sub_58188D0`, section kind = typeHash `0x030FB117541C5ABD`, keyed tail
`[u64 hash][u64 typeGuid 23C75FB2DCB21FEE][u32 99]`); map the 216-byte layout (own id at tail-32 in
the 5 content records, the u32 sub-ref tables 0x197B65-family → which referenced blob records hold
scale/socket/material data); decode the 18 stub records and the E8-family sub-record space.
Cross-check against the B11 visual differences (leg scale, weapon sockets, missing parts = named
struct fields).
Deliverables:
- **D2.1** Full section-16 schema (runbook) — the "record→name grammar" subproject r122g banked, CLOSED.
- **D2.2** Preset semantics table: the 5 ids × fields × the B11 observed body effects (offline
  confirmation of the entire sweep).
- **D2.3** If any record field encodes race/gender (expected: none): emission implication; else the
  ord-4 law text is finalized with the struct as proof.

### W3 — THE 0x62-FAMILY + CLASS DISPLAY (dbc + IDA) [~half session]
Questions: Q4 (feeds Q1).
Method: search the dbc (6-byte LE) for `0x625988E45679` / `0x62BB11D156BD` / `0x62B1A0BF568E` /
`0x62CEC20F5679`; locate the section whose typeHash = `0x0FAE7661DAE434A9` (MeshSet) in the 369-entry
table; read the records (names? mesh paths?); IDA where the client consumes `PrimaryClassId` in the
ch19-wrapper block and what display it drives.
Deliverables:
- **D3.1** MeshSet family map (ids ↔ race/gender ↔ where they live in dbc) — the FIRST named
  race-keyed table this program gets.
- **D3.2** CLASS-DISPLAY LAW: is the bard label driven by our `PrimaryClassId` constant (and what
  value per archetype — possibly directly from the MeshSet-family map), or purely client-local.
  Fix shape if wire-carried: per-store-row class id. — **ANSWERED (r139, 2026-12-20): WIRE-CARRIED.**
  The first TRUE-B5 boot (client-UI-created Mage) rendered 'Bard' while the profile rode Mage — a
  client-local state would have rendered Mage (the r132 C1 reading FALSIFIED). The i64 is the design
  row key of the dbc CLASS table (section idx 43, typeHash 0x2B2122875FCEE9FA; 16 rows, keys at the
  row tails climbing ...5678->...567F in ECharacterClass order; Bard = 0x000062CEC20F5679 = the
  captured anchor, Mage = 0x000062CEC52C567F). SHIPPED r139: `ArchetypeProfile.PrimaryClassDesignId`
  per profile -> wrapper block 2 (default = the constant = byte-identical). Full law + dig:
  `Debugging/ord4_reader_runbook.md` 'r139 CLASS-DISPLAY LAW'. The race/gender LABELS meanwhile ride
  the REPLICATED BCI (the identity gate) — the r132 C2 row-derived reading falsified in the same run.

### W4 — FIXTURE RE-WALK AGAINST THE MODEL (fixtures only) — **DONE 2026-12-11 (D4.1 + D4.2 in the runbook)**
**Result: the genuine world-entry wire carries NO Race/Gender writes at all for the default-race
fixture pawn (UE skips CDO-default initial state) — and `PrimaryClassId` is confirmed REAL as
CombatInfo walk idx 23. THE GAP (D4.2): our identity ordinals ride ONLY the ch3 spawn-route chain;
the pawn's OWN ch19 initial-state BCI block (`Ch19WrapperEmitter` block 1 - the object the pawn
binds) never carries them, so the W1 construction-time seed saw defaults (B12: in-world KaeM,
zero errors - fully consistent). Fix = insert `[SIP 10 race:4b][SIP 11 gender:2b]` into the ch19
block-1 walk chain (grammar = the proven ch3-route law), gated; region-955 properties apply before
the window-final init burst (r22/r23 law) so the seed then reads the real race. Hatemost stays
male-human-consistent (defaults) - Bard byte-identity preserved with gate OFF.**
Original: Questions: Q5, Q6.
Method: with the W1 read-set + W2 schema + W3 map in hand, re-walk the genuine capture (the pawn's
blocks, the BCI block, ch19 wrapper) and the v81b walk table: every input the genuine client had for
the body, marked emitting / sparse / never-on-wire(client-local). Also settle Hatemost's actual
race (was the fixture pawn male-human? does D3D50D-vs-D51CE6 still imply "per-preset"?). **W1-new
(DECISIVE): pin the genuine ORDERING — where the BCI Race/Gender property writes sit relative to
the pawn actor's component-construction point (per D1.2 the mirror bytes are seeded at construction;
the genuine client must see identity applied first). Compare with our spawn-route emission order.**
Deliverables:
- **D4.1** "GENUINE BODY INPUTS" checklist vs our emission — the definitive gap list.
- **D4.2** Any dropped genuine input = a concrete emitter task (feeds W5).

### W5 — IMPLEMENTATION ROUND (code, gate-OFF) — **DONE 2026-12-11: `AOC_BCI_IDENTITY_WORLD` SHIPPED, default OFF, stamp r123**
Shipped: the sequencer arms `SpawnProfile.BciIdentityInWorld` (needs `AOC_BCI_IDENTITY` on + resolved
values) and `Ch19WrapperEmitter.Build` inserts `[SIP raceOrdinal 4b][SIP genderOrdinal 2b]` into block 1
between name and breathing (ascending sparse; the AOC_BCI_RACE_ORD and AOC_BCI_GENDER_ORD knobs flow through).
Verification: gate-OFF = probe bit-identity (`Ch19WrapperEmitterTests.W1` green UNMODIFIED) + new
`WorldBciIdentityTests` x5 (chain-walk ordinal sequences 10/11 + race-only sparse + ordinal A/B + exact
delta + untouched post-block suffix + 10-block exact walk under gate ON). Suites: GameServer 786 passed /
5 skipped; solution total 1024 green (one pre-existing `ClearTextGrpcTests` env test needs a live host on
:5001 - documented, unrelated).
Deliverables:
- **D5.1** Emission fix(es) behind CLI gates (PRIMARY after W4: **insert the identity ordinals
  `[SIP 10 race:4b][SIP 11 gender:2b]` into `Ch19WrapperEmitter` block 1 (BaseCharacterInfo, the
  bound object) — gate OFF = fixture byte-identity, the genuine fixture carries neither ordinal**;
  plus the `E90A16B9004E` default policy for no-record characters; a per-row ord-4/class table in
  `AppearanceStoreMapper`; `RaceGenderAppearanceId`-style writes RULED OUT (never read in-world);
  ch3-route-only identity RULED OUT as insufficient (W4)).
- **D5.2** Tests: exact-consumption walker over every new chain/window form + gate-OFF byte-identity.
- **D5.3** Build stamp r123; STATUS/PLAN/INDEX/memory reconciliation.

### W6 — THE BATCHED CONFIRMATION RUN (USER, once, on their word) — frozen spec in §7

## 4. Recommended order + why

```
W1 (critical path: it defines WHICH semantics matter)
 ├─ W3 can interleave at any point (independent, cheap, feeds W1 with the MeshSet map)
 └─ W2 (scoped BY W1's field reads — doing it earlier would decode fields nobody consumes)
      └─ W4 (needs W1+W2+W3 to ask the fixture the right questions)
           └─ W5 (code, only what the evidence demands)
                └─ W6 (one run closes the whole board)
```
Rationale: B-series pain came from asking live what static could say; W1 converts the appearance
problem from "which knob next?" into a closed read-set + timing model; everything after is
consequence, not exploration. Rough total: 3-4 offline sessions + ONE user run.

## 5. Constants ledger (starting inventory — W5/W7 keeps it current)

| Constant | Where | Status |
|---|---|---|
| ord-4 default (now D51CE60000) | AppearanceChainEmitter policy | **DECIDED (r131/r132): row-1 STANDS as the arbiter** - the E90A16B9004E switch is NOT taken (the row lever is closed, `RaceGenderOrd4` stays EMPTY) |
| PrimaryClassId 0x000062CEC20F5679 | ch19 wrapper block-2 | UNEXPLAINED → W3/D3.2 |
| MeshSet type 0x0FAE7661DAE434A9 + KaeM/VekF/RenM ids | dbc section 277 (21x168B) - FOUND (W3 probe) | record decode pending (D3.1) |
| GCD 8.0 s | character GlobalCoolDown (r121 D2) | law: character-level; per-class value parked |
| ability/stat design ids (~hundreds) | emitters + tables | dbc-derived via the C1 keyed-header law (re-derivable, not magic) |
| RPC handle 213, walk anchors (Name 8 / 10 / 11 / 61) | emitters | LIVE-proven anchors, documented laws |
| mirror bytes @0x782/0x783 (race/gender) | the client's appearance component | **SERVER-UNREACHABLE (r130)** - server-family-only fields with no client writer: the body lever is closed on this build, nothing to emit |

## 6. Risks / traps (pre-armed)

- **ObjectDump `[f:]` pointers**: different ASLR bases per session; locate in IDA by FName/strings.
- **IDA db**: shared 2.4 GB artifact — read-only; save never unless a rename set must persist (then idb_save explicitly + note here).
- **Stale SDK**: only live-offsets (ObjectDump) + IDA disasm count.
- **Lua mod**: v5.3 is NOT safe at menu — PROVEN 2026-12-11 W6 attempt-1: its LOAD+30s TIME gate
  opened in the pre-login menu (`GATE OPEN` printed 22 ms before `crash_2026_12_11_20_49_13.dmp`,
  twice: dump = load+30 s); the R111K safety record was only ever WORLD-post-entry. Both
  Ord4ReaderMod and R111KCooldownProbe are now DISABLED for the batch (`enabled.txt` renamed to
  `enabled.txt.disabled-for-w6` — note UE4SS starts any mod dir with enabled.txt EVEN when mods.txt
  lists it as 0). Law: any FindAllOf loop gate must key on WORLD ENTRY, not on elapsed time.
  The W6 batch needs no mod (discriminators are native client log lines).
- **dbc scan cache**: `Debugging/output/dbc/scan_cache.pkl` — delete if the file set changes.
- ClientLogs rotate per launch — every batch captures its own copy into `Debugging/output/`.

## 7. W6f batch spec (SUPERSEDED 2026-12-16 — kept as history; it must NOT be run)

**Why superseded:** the r130 CLIENT BODY LAW (`AsyncInit(ord-4 record, mirror cell)`, a fixed switch, no client writer for
the mirror bytes) plus the r131 two-boot `AOC_ORD4_OVERRIDE` row census CLOSED this question with a NEGATIVE result -
non-Kaelar-male bodies cannot be reached from server-emitted data on this build. The probes this batch drove
(`AOC_PRESET_OVERRIDE`, `AOC_W10_RACE_RPC`, `AOC_W10_SAI2_DELTA`) are therefore documented **DEAD** in `STATUS.md` with a
deletion code round owed. The only confirmation this program still owes is **RERUN B5** (a client-UI-created Mage +
`AOC_ARCHETYPE_DRIVE 1`, no force knob), whose frozen spec lives in `plans/PLAN - Archetype-Driven Emission.md` sec 9 -
identity + gameplay, NOT the body.

**W10 LAW (2026-12-13, r125 post-mortem; IDA dba19ff0 + v45 field dump):** the appearance
component's LIVE cmd table has NO slot for `RaceGenderAppearanceId` — it is **not replicated**
(visits 4/5/6 = SharedAppearanceInfoId's three members {Guid 64b = the live-proven ord-4, TypeId,
Name = FName variable-width}, 7 = the customization bulk, 8 = force-hide; the SaveData's
Race/Gender/Class are RepSkip). The W6e [SIP6][u64] hit the FName leaf = fatal, exactly as the
log said (`Property=SharedAppearanceInfoId … ReadHandle=6`). The r126 rollback DELETED the ord-6
path; Parse rejects ord 6. **The component's wire field-space is EXHAUSTED for the body** — the
reachable inputs are the **SAII preset (visit 4)** + the **mirror bytes @0x782/0x783** via the
OnRep chains (initial writes never notify — the W6d inertness root cause; the rebuild
`sub_5FF9160` reads table `0x30FB117541C5ABD` → map slot by the mirror; gate roles {1,2} and our
pawns log **Role:1**). SHIPPED PROBES (r127, default OFF = pre-r125 bits): `AOC_W10_RACE_RPC
<enum byte>` = ServerSetRace (field-cache **h902**, v45 map, AAoCPlayerController segment) as a
reliable ch3 bunch after the post-init windows; `AOC_W10_SAI2_DELTA <hex>` = a 220-bit SAII
trigger block appended to the ch19 component window (changed value = real delta =
OnRep_SharedAppearanceInfo → rebuild; rebuild RE-LOGS `found for MeshSet` = the free sensor).

**W6f RUN (USER, one boot):** rebuild + host restart first (stamp must read **r127**), boot
`AOC_W10_RACE_RPC 2 AOC_W10_SAI2_DELTA 5429E4D3D50D0000` (Vek=2; the fixture preset — differs
from the emitted default so the write IS a delta), play TESTVEKMAGE. Console truth lines:
`W10 RACE RPC ACTIVE`, `W10 SAI2 TRIGGER ACTIVE`, `[Sequencer] W10 SAI2: repaint trigger block
appended …`, `>> W10 ServerSetRace(h902, value=2) bunch …`. PASS (tiered): (1) a DUPLICATE
`found for MeshSet: { … }` after the trigger = the OnRep→rebuild chain runs in our client (a win
regardless of the slot value); (2) with `VekF` in that line / visible repaint = the full body win.
Failure semantics (a)–(d) + next-steps: runbook W10. Arbiter boot (no knobs): everything = baseline
(proves both gates OFF = zero byte change).

---
(archived) W6e batch spec (r125; FAILED LIVE — the ord-6 handle premise refuted, see runbook W10).
**W9 LAW (2026-12-12, IDA 84bbc827 + v31 genuine dump):** the client paint chain reads ONLY
`@0x4E0` + mirror bytes; the net `@0x690 CharacterCustomization` (the r124 preset slot) is the
repaint's OUTPUT — W6d proved a landed write there is inert (frame 673 vs build 670, baseline
profile). The REAL body input is **`@0x560 RaceGenderAppearanceId`** (net `FDesignDataObjectRef`
`{Guid, sec242}`): both the in-world `found for MeshSet` producer (build-virtual `vtbl+0x660`) and
the live-proven `OnRep_AppearanceIDs` refresh (`vtbl+0x690`, v49) resolve the **sec242** table
keyed by it. Lever SHIPPED = morph-window **ord-6** record + `AOC_RGA_REF` knob (stamp r125,
default OFF). The W6d run below stays as historical record; its semantics (a)/(b) carry over.

**W6e RUN (USER, one boot):** rebuild first (stamp must read r125), boot
`AOC_RGA_REF 62B1A4BF56A8` (VekF = fixture map slot 11 RAW), play TESTVEKMAGE. Console:
`RGA REF ACTIVE` + `[Sequencer] RGA: 'TESTVEKMAGE' -> RaceGenderAppearanceId=0x000062B1A4BF56A8`.
PASS = a `found for MeshSet: { Name: VekF ... }` line AFTER the ch19 equip delta (late refresh)
and/or a visible Vek re-skin; error profile = baseline. Failure semantics (a)–(d) + next-steps:
runbook W9. Arbiter boot (no knobs, any character): everything = baseline (proves unset = no
ord-6 byte change).

---
(archived) W6d batch spec (REWRITTEN 2026-12-12 after W7g/W8b — supersedes the r123 W6 spec above)

Prereq: stamp r124, all gates OFF except the one knob below (ALL MET). The old W6 spec's
`AOC_BCI_IDENTITY_WORLD` discriminator is DEAD (W7g: role-3 setter rejection) — do NOT run it as
the body test; the knobs themselves stay shipped/harmless.

1. SEGMENT A — THE DECIDER: TESTVEKMAGE with `AOC_PRESET_OVERRIDE 62B1A4BF56A8` (VekF RGA id,
   the RAW stored map-slot u64). Server console must print `PRESET OVERRIDE ACTIVE` and
   `[Sequencer] PRESET: 'TESTVEKMAGE' -> PresetGuid=0x000062B1A4BF56A8 (AOC_PRESET_OVERRIDE)`.
   THE DISCRIMINATOR: a `found for MeshSet: { Name: VekF ... }` LogAoC_Character line AFTER the
   world-entry frame (creator previews print KaeM+VekF+RenM pre-entry — only the post-entry block
   counts) + visible Vek-female body + error profile = baseline.
   FAILURE SEMANTICS (pre-declared, no extra probe runs):
   (a) `failed to find a RaceGenderAppearance record` = THE SLOT IS READ, the id domain/width is
       wrong — offline retry variants (<<16 form, sec242 self-id); NOT another run blind.
   (b) BunchIsError / Cmd=8 desync = the presence-form is rejected (r104 law) — the unset knob IS
       the baseline; fallback program = ord-4 bisect of the other sec16 presets (wired knob).
   (c) clean wire, no new error lines, still KaeM and NO RGA log line at all = the repaint does
       not consume this slot from the initial-state push — the trigger question goes offline
       (IDA: who calls the repaint on CharacterCustomization OnRep), not a second run.
2. SEGMENT B — THE ARBITER: boonthug, NO overrides (fresh boot): body, bar, and error profile
   identical to the r122f baseline — proves the unset path byte-identical LIVE, not just in tests.
Captures (both segments): full ClientLogs/AOC.log copy (per-world frame reset = session boundary
evidence), UE4SS.log copy, server console. Success = body lever live-proven (then flip policy =
user's word) or exactly one failure semantic recorded for the offline round.

## 8. Out of scope (parked, user's word needed to promote)

Flips + commit of r122..r123 (feat/docs split); M4 ClientAdjustPosition + position-validation;
per-archetype leveling seed; authentic per-class action bar; the Quick Wit reply-grammar work.
