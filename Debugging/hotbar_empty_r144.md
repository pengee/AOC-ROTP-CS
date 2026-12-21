# r144 — The empty hotbar: offline root-cause dig (genuine-vs-emulator evidence)

**Date:** 2026-12-21 (offline round; no dotnet, no live boot, no debuggers)
**Question:** why does the client hotbar show ZERO ability icons in emulator boots while the genuine
real-server session displayed icons — when our `ClientReceiveActionbarSlotPayload` receipt fingerprint
is claimed clean?
**Tree:** main @ `a173204447c0549b33cebf5e5c70ce916e3f2be2` (verified; only NEW files were written:
this doc + `Debugging/r144_hotbar_*.py`; scratch in `Debugging/output/r144-*.md|tsv`).

---

## 0. Verdicts at a glance

| # | Mechanism | Verdict | One-line proof |
|---|-----------|---------|----------------|
| 1 | HUD binds a **replicated ActionBars component interior** we never fill | **ELIMINATED** (as a missing export/component) | No such replicated component exists in the SDK (client bar store = `AAoCPlayerController`-native, fed ONLY by RPC 213 + local setters); the genuine capture's whole ch3 registry contains exactly ONE bar push, RPC 213 (`v81c_ch3_registry_tables.md`); s1 component inventories of genuine ch3/ch19 contain no ActionBars component |
| 2 | **Client-side row resolution rejects the slots** (learned-set / row-form filter downstream of receipt) | **SUPPORTED — leading explanation.** Emitted non-Bard bank-0 rows are `UseType=2 (Skill)` with `SkillRankId=0`; the ONLY bank-0 row form ever observed rendering, in ANY era, is the captured `UseType=2 + REAL SkillRankId` row (Quick Wit) | SDK enum `EActionbarUseType{None=0,Ability=1,Skill=2,...}` (`GameSystemsPlugin_structs.hpp:715-726`); our row literal `new(0, i, 2, 0, id, 0, ...)` (`ActionbarSlotTable.cs:145`); captured row `new(0,0,2,0,0x5429E58601CD0000, 0x5429E58602DA0005,...)` (`ArchetypeProfile.cs:60`); visible-Quick-Wit cards: round-log-r131:3926, :5316, RUNBOOK-batch-r111.md:3-6 |
| 3 | **FTUE / visibility gate** | **ELIMINATED as the DIFFERENTIATOR** (NEEDS-RUNTIME for absolute closure — cooked-BP gating is not offline-inspectable) | The November boots that DID display the bar ran the same empty FTUE emission we run today (9-bit empty walk chain, `PlayerConfigEmitter.cs:183`); `UFTUEComponent`'s API has no HUD-visibility surface (`GameSystemsPlugin_classes.hpp:26796-26830`); genuine FTUE traffic diff (11,944 lines / 61 `Server_RemoveLocaleFTUEs` vs 6 / 0) is geographic tutorial content, not a bar gate |
| 4 | **Post-receipt client reset** — the 4 `ServerSetActionbarSlotUseData` echoes clear the bar | **ELIMINATED as the bank-0 explainer** / reclassified: the 4 uplinks are emulator-only client-init traffic (fixed count 4, fires even with NO payload); **their target bank/slot NEEDS-RUNTIME** (host-side decoder spec'd in §7.3) | Genuine C→S uplinks: **0 in 4 attempts** (census, §2); ours: exactly 4 × 67.8 B in EVERY session incl. r101 where NO payload existed at all (round-log-r131:5250-5252); r143 emitted 9 bank-0 rows yet produced no bank-0-correlated uplink count |
| — | Premise check: “VISIBLE icons were probably never observed in the emulator era” | **FALSE as written** | Three dated user-confirmed observations: r76c/r77 “SPELL BAR + Quick Wit BACK” (round-log-r131:3926), r102b “Quick Wit PRESENT on the spell bar and CASTABLE” (:5316), r119 “displayed a true 2-minute cooldown” (RUNBOOK-batch-r111.md:3-6). All three were **Bard-shaped captured rows**; every zero-icon report belongs to **rank-0 curated/guessed rows** (r122 B2-B4 “spellbar had no usable spells”, PLAN:262-278; r143 user verdict) |

**Single recommended next action:** ship FIX-A (§6): emit curated bank-0 rows as `UseType=1 (Ability)`
(the enum-correct design-ability form; one constant in `ActionbarSlotTable.ComposeClassBar`) and run the
one-boot card — with the Bard captured bar as the in-boot positive control. It converts the DISPLAY question
into a two-line falsifiable A/B without any new wire surface.

---

## 1. Sources, identities, and the verbosity trap

**Which client log is which** (verified via each log's `Browse`/`LoadMap` lines):

| log | era/kind | evidence |
|---|---|---|
| `ClientLogs/AOC_replay.log` | **THE GENUINE STREAM** — the session that produced `AOC-ROTP/fixtures/replay_data.bin` (`Debugging/s1_log_channel_map.py:4-7` “proven 2026-12-17”: fixture ch3 open = ch_seq 954 @ PacketId 14289 = the log's first package-map line). The client was fed the genuine capture through the local 127.0.0.1:7229 replay harness; 4 connection attempts, 6,283,462 lines; the stream carries the real registry window incl. plain1's bar RPC | v81c decode of plain1 block2 = `ClientReceiveActionbarSlotPayload` value region `2493 bits` (`RUNBOOK-trace-v81d.md`, `docs/archive/STATUS-round-log-r131.md:5271-5295`) |
| `ClientLogs/AOC-prev-r106.log` (11/23), `AOC-r107p-tag-fix.log` (11/27), `AOC_5429E4D3D50D0000.log` + `AOC_5429E4DE51B1008D.log` (12/15), `AOC-run1/2.log` (12/11) | **emulator**, Bard profile (ARCHETYPE_DRIVE off/absent) | connect `127.0.0.1:7229`, `GameServerHost` banners, receipt waves |
| `ClientLogs/AOC-r143-2026-12-21.log` (= `AOC.log`, byte-same) | **emulator**, r143 curated **Mage** bar (RenKaiMage), 57,391 lines | §2 sample timestamps; STATUS.md:9 “archived r143 log” |

**The verbosity trap (why a naive line-diff lies):**
- The genuine log has `LogRep` = **0 lines** (channel not enabled) — so `AddPropertyCmd` presence
  (the “receipt fingerprint wave”) is unmeasurable there (emu logs: 227 lines in r106, 249 in r131/r143).
  The genuine
  equivalent of the fingerprint exists but lives in the **v81c x64dbg trace table**, not the log:
  `Debugging/output/v81c_ch3_registry_tables.md` plain16 bracket lists
  `Int64Property.ActionbarSlotUseData:AbilityId / SkillRankId / PetCommandId + ActionBarItemInfo:ItemRecordId`
  — registered by the client while consuming the genuine window. Pattern-for-pattern that matches our receipt waves.
- `LogNetTraffic` “Sent RPC:” lines are ON in **both** corpora (genuine 13,691 / r143 12,948), so the
  **C→S RPC census is a clean cross-corpus comparison** — and it is where the 4-echo story breaks (§3).

Reproduce: `python -I -X utf8 Debugging\r144_hotbar_logdiff.py` (single pass/log; channel-availability
table included) and `python -I -X utf8 Debugging\r144_hotbar_rpc_census.py`.

---

## 2. THE line-presence diff table (core deliverable)

From `Debugging/output/r144-hotbar-logdiff.md` (counts are whole-log; genuine = 4 attempts ⇒ ÷4 per session;
zeros MUST be read against the channel-availability rows at the bottom):

| probe | GENUINE | EMU r106 (Bard) | EMU r131 (Bard) | EMU r143 (Mage curated) |
|---|---|---|---|---|
| bar: RPC-name `ActionbarSlot` anywhere | 0 | 10 | 10 | 10 |
| bar: **C→S `ServerSetActionbarSlotUseData`** | **0** | **4** | **4** | **4** |
| bar: any `ctionbar` line | 0 | 10 | 10 | 10 |
| bar: `Hotbar`/`HotBar` anywhere | 0 | 0 | 0 | 0 |
| bar: `AddPropertyCmd` Actionbar (LogRep-gated) | 0 *(channel OFF)* | 6 | 6 | 6 |
| hud: `BP_AOCHUD` | 24 (≈6/att) | 9 | 9 | 9 |
| hud: `IntrepidInitialize` / `RequestInitializeCharacter` / `InitializeHUDModeForInGame` | 4 / 4 / 4 | 1 / 1 / 1 | 1 / 1 / 1 | 1 / 1 / 1 |
| ftue: any `FTUE` line | **11,944** | 6 | 6 | 6 |
| ftue: **C→S `Server_RemoveLocaleFTUEs`** | **61** | **0** | **0** | **0** |
| ftue: `CompletedFTUEs` property (LogRep-gated) | 0 *(channel OFF)* | 1 | 1 | 1 |
| abil: `AbilityComponent` line | 57,104 (world NPC chatter dominates) | 22 | 18 | 18 |
| abil: `LogAoC_Ability` category | 100 | 1 | 0 | 0 |
| abil: `GetSkillPurchased` | 5 | 0 | 1 | **0** |
| abil: `TriggerAbility` | 0 | 7 | 1 | 1 |
| abil: `Ability Not Loaded` | 0 | 0 | 0 | 0 |
| wire: storage race `ClientReceiveStoragePayload` (“TargetStorage … yet!”) | 4 | 0 | 0 | 0 |
| **chan: LogRep lines (availability)** | **0** | 227 | 249 | 249 |
| chan: LogNetTraffic lines | 5,706,871 | 4,456 | 3,009 | 53,680 |

Readings:

1. **Every line that COULD prove receipt is either channel-gated in the genuine log (LogRep) or
   present only in our logs at all** — the genuine client never names the bar RPC in its own log
   because UE only names RPCs it SENDS at LogNetTraffic/Log. Receipt evidence for the genuine stream is
   therefore the **v81c trace table** (`v81c_ch3_registry_tables.md`: plain1 = `ClientUpdateGroup` +
   `ClientReceiveActionbarSlotPayload`, 3,064 bits, one dispatch, `AddPropertyCmd` wave of exactly the
   same four property types our waves register). The task premise “receipt fingerprint matches genuine
   pattern-for-pattern” is TRUE — but note it was measured against the **v81c trace of the replayed
   genuine blob**, and the “4 echoes” half of the fingerprint is NOT genuine (§3).
2. **The HUD init chain runs identically on both sides** (`IntrepidInitialize` →
   `RequestInitializeCharacter` → `InitializeHUDModeForInGame`, 4/4 genuine attempts, 1/1 ours; r143
   timestamps 00:18:52.652, log lines 2388-2390) — so “the HUD never initialized” is dead.
3. **The FTUE delta is real but orthogonal** (genuine FTUE = world locale actors +
   `Server_RemoveLocaleFTUEs`; we emit an empty FTUE component and zero locale content) — see §5.3.
4. `GetSkillPurchased` (the client's skill-purchase expression, Quick Wit-keyed) fires in genuine (5)
   and in our **Bard** r131 boot (1) but not in r143 (0) — weak corroboration that in r143 the client
   never even *evaluated* a slot's skill data (r143's bar has no Quick Wit at all; every r143 row is a
   rank-0 Skill row). Corroborating only; warning-verbosity sampling.

Sample receipt/echo block from r143 (`AOC-r143-2026-12-21.log`, all frame 669, 00:18:53.061):

```
LogRep        AddPropertyCmd ... ActionbarSlotUseData:AbilityId]
LogRep        AddPropertyCmd ... ActionbarSlotUseData:SkillRankId]
LogRep        AddPropertyCmd ... ActionbarSlotUseData:PetCommandId]
LogRep        AddPropertyCmd ... ActionBarItemInfo:ItemRecordId]
LogNetTraffic Sent RPC: AoCPlayerControllerBP_C ...::ServerSetActionbarSlotUseData [67.8 bytes]   (x4, same packet, +542 bits each: 1007→1549→2091→2633)
```

---

## 3. What the 4 `ServerSetActionbarSlotUseData` echoes mean (task item 4)

**Counts/sizes, cross-corpus** (`Debugging/output/r144-rpc-census.md` + `s1-sent-rpc-histogram.md`):

| session (per attempt where multi) | uplinks | payload |
|---|---|---|
| genuine replay harness, each of 4 attempts | **0** | — |
| real server, Nov-2026 user test | **0 known** (log not on disk; the genuine STREAM fixture is the surrogate and carries 0) | — |
| emulator r106 / r107p / run1 / r131 (Bard, captured-shape rows) | **4 each** | 67.8 B each |
| emulator r143 (Mage, 13 rows) | **4** | 67.8 B each |
| emulator r101 state (bar push OMITTED) | **4** (round-log-r131:5250-5252: the uplinks “wait for the server echo”) | — |

Conclusions:

- **The echoes are NOT a genuine fingerprint.** The r143 STATUS sentence “receipt fingerprint identical
  to the known-good Bard baseline … + the four client `ServerSetActionbarSlotUseData` echoes”
  (docs/STATUS.md:9) compares us against OUR OWN Bard-era sessions. The genuine client never sent one
  (0/4 attempts, both log corpora). Fix this attribution when the open item is next touched.
- **The echo count is payload-independent** (4 with 5 rows, 4 with 13 rows, 4 with NO payload at all).
  Therefore they are client-init machinery (HUD-time slot (re)registration for 4 slots — the fixed count
  matches the 4 bank-4 quick-slot rows we carry verbatim, but also matches a local-default set; the
  67.8 B size is consistent with the full `BankIndex+SlotIndex+FActionbarSlotUseData` param
  (SDK `AoCPlayerController_ServerSetActionbarSlotUseData`, `GameSystemsPlugin_parameters.hpp:29979-29991`:
  4+4+0x40 → ~542 bits on the wire = the observed delta)).
- **They cannot explain an EMPTY bank 0**: if they were clearing rows, the r101 state (no payload) would
  have shown the same bar behavior as r102b (it did not — r101 was DEAD, r102b was ALIVE, same 4 uplinks),
  and r143 would plausibly show 9-ish bank-0 uplinks rather than a constant 4.
- **What remains open (NEEDS-RUNTIME, cheap):** WHICH bank/slot the 4 uplinks name. If they name
  bank 0, mechanism 4 gets resurrected for specific slots; if bank 4 (expected), they are weapon-bar
  init noise and we should ALSO start answering them (real server persists them into
  `FCharacterData.ActionbarData`, `GameSystemsPlugin_structs.hpp:12642`). Decoder spec: §7.3.

---

## 4. The client-side render anatomy (static SDK — no IDA, no debugger)

The path from our RPC to an icon, named by the SDK (`D:\DEV\AOC\SDK\GameSystemsPlugin_*`):

1. `AAoCPlayerController::ClientReceiveActionbarSlotPayload(const TArray<FActionbarSlotRuntimeData>&)`
   — `classes.hpp:15033` — our RPC 213 writes the controller's LOCAL bar store.
2. Row shape: `FActionbarSlotRuntimeData { int32 BankIndex; int32 SlotIndex; FActionbarSlotUseData UseData }`
   — `structs.hpp:12368-12379` (0x48); `FActionbarSlotUseData { UseType, Instigator, AbilityId(i64),
   SkillRankId(i64), FActionBarItemInfo Item{ItemRecordId,Guid,Rarity,Quality}, ComboButton }`
   — `structs.hpp:12345-12364`.
3. **`EActionbarUseType : None=0, Ability=1, SKILL=2, Item=3, ComboInput=4, MeleeAttack=5, RangedAttack=6,
   SwapWeapons=7`** — `structs.hpp:715-726`. `EActionbarInstigator : Player=0` — `structs.hpp:704-711`.
4. Broadcast + widget: delegate `AAoCPlayerController::OnActionbarSlotUpdated` (`classes.hpp:14618`) →
   `UActionBar::HandleActionbarSlotUpdated(BankIndex, SlotIndex)` + `UpdateSlots()`
   (`classes.hpp:125-167`; `EActionBarType {Primary=0, Second=1, Third=2, Fourth=3, Weapon=4, Dodge=5,
   Crafting=6, ...}` `structs.hpp:1457-1469` — **Primary bank = 0 = the hotbar; Weapon bank = 4**),
   per-slot `UActionBarSlotBase` with `IconBorder`, `CachedIcons`, `HotkeyText`
   (`classes.hpp:950-1035`). Asset mirror: `/Game/UI/Widgets/HUD/ActionBars/WBP_ActionBar.WBP_ActionBar_C`,
   `WBP_ActionBarSlot` (AssetRegistry grep).
5. Icon resolution: `GetActionbarIconByUseData(const FActionbarSlotUseData&, FSoftObjectPath*)` and
   `GetActionbarSlotUseData(Bank,Slot)` / `CanEverUseActionbarSlot(Bank,Slot)`
   (`classes.hpp:14941, 15223, 15226`). **A `UseType=Skill` row resolves through `SkillRankId`** — the
   captured Quick-Wit row proves the pair semantics (SkillRankId `0x5429E58602DA0005` = the purchased
   rank row in our own `Progression` table, `ArchetypeProfile.cs:75`; the Skill-vs-Ability-vs-SkillRank
   domain triple is pinned in `bar_per_class_r143.md` §4).
6. A second feed exists but is purchase-time: `ClientUpdateSkillOnActionbar(SkillId, SkillTreeId, RankId,
   bIsRefunding, bUseHint)` (`classes.hpp:15113`) with design hints `FSkillRecordBase.HotbarBankHint/SlotHint`
   (`structs.hpp:46386-46395`) and `bAutoAddToHotbar` (`structs.hpp:53967`). The genuine capture contains
   NO dispatch of it (no purchase during capture — v81c table lists every ch3 content block).
7. Persistence truth on a real server: `FCharacterData.ActionbarData : TArray<FActionbarSlotRuntimeData>`
   (`structs.hpp:12642`) — the character save the real server round-trips; the client's `ServerSet…`
   uplinks exist to write it.

**Why bank 0 shows nothing while receipt is clean:** the only row shape in the entire evidence set that
is recorded RENDERING is `UseType=2 + non-zero SkillRankId` (captured Quick Wit — see §5.2 controls).
Every non-Bard row we have ever emitted since r122 is `UseType=2 + SkillRankId=0` — a *Skill* row with no
skill to resolve — a shape that exists NOWHERE in the capture (the four `use=1` rows are bank-4 only;
`use=2` occurs exactly once, with a real rank). The r143 code comments call `use=2` “the design-ability
form” (`ActionbarSlotTable.cs:56, 76`; `ArchetypeProfile.cs:56`) — per the enum that label is wrong:
2=**Skill**. The comment chain “the r122 rank-0 design form rode live clean (r122c/r139/r142)”
(`bar_per_class_r143.md` §2) is true WIRE-wise (no client errors) and was never verified DISPLAY-wise —
“rode live clean” ≡ no `Mismatch read`; the bar visual for rank-0 rows is first-eyeballed only at r143,
and it shows nothing.

---

## 5. Verdict per candidate mechanism (with proofs)

### 5.1 Candidate 1 — wrong source of truth (replicated bar component interior) — **ELIMINATED**

- No replicated ActionBars component exists: SDK grep of all `GameSystemsPlugin` classes finds the only
  `ActionBars`-named class is the OPTIONS widget `UActionBarsOptions : UUserWidget`
  (`classes.hpp:1859`) and `UHUD.ActionBars` widget array (`classes.hpp:12949`). The bar store lives in
  `AAoCPlayerController` native (unpadded-private), fed by RPC 213; the pawn's `AbilityComponent` is the
  abilities surface, not the bar surface.
- Genuine component export lists (s1 harvest of the genuine session,
  `Debugging/output/s1-channel-inventory.md:608-710`): ch19 pawn = AbilityComponent, AlignmentComponent,
  BackpackComponent, BaseCharacterInfo, CM_M_ABLT_General_Rest_Montage, Character Appearance, CombatInfo,
  Default__PlayerPawn_C, EquipmentComponent, OwnerInfo, QuestStorageComponent, ResourceStorageComponent,
  RewardStorageComponent, StatsComponent; ch3 PC = BP_AOCHUD_C, CollisionCylinder, Default__AoCPlayerControllerBP_C,
  **FTUE Component**, GlobalGMCommands, QuestConsumerComponent, XPTracker. **No bar component** — and our
  own sessions register all of them (2026-12-16 export-coverage finding, STATUS.md:100).
- The genuine stream's COMPLETE bar content is plain1 block2 (RPC 213) — v81c enumerated every content
  block of the ch3 registry (`v81c_ch3_registry_tables.md`): siege x38, node x5, `ClientUpdateGroup`,
  RPC 213, storage trio, EAC, wars. Nothing else carries bar rows. r137's “our ch19 AbilityComponent
  visit-6 IS the genuine push” closed the RecordsToLoad question the same way for abilities.
- Caveat (kept honest): the REAL server may have fed this user's bar over the sessions-history (drags →
  `ServerSet…` → save → next session the save is pushed via RPC 213 — the exact loop our r101/r102b
  A/B proved exists). That loop's server half = RPC 213, i.e. the surface we already emit. No second
  source of truth.

### 5.2 Candidate 2 — client-side row rejection downstream of receipt — **SUPPORTED (leading)**

Positive controls (row RENDERED, user-confirmed, emulator era — this falsifies the task brief's
“probably never”):
- r77 (2026-11-11): “the user confirmed the SPELL BAR + Quick Wit BACK” — round-log-r131:3926.
- r102b (2026-11-19): “THE DISCRIMINATING CHECK: **Quick Wit PRESENT on the spell bar and CASTABLE**
  off the generative law-form push” — round-log-r131:5316 (first time the row was GENERATIVE, not replayed).
- r119 (2026-12-08): “the ability entered cooldown and **displayed a true 2-minute cooldown** — the
  FIRST time the displayed countdown matched” — RUNBOOK-batch-r111.md:3-6 (a visible slot on the bar).

Negative observations (rank-0 rows, all eras):
- r122 B2/B3/B4 (2026-12-10, tool-created + forced-Mage = rank-0 bar): “the spellbar had no usable
  spells” — PLAN - Archetype-Driven Emission.md:262, :265, :278.
- r138b/r139/r141/r143 RenKaiMage (client-created Mage — client identity FILTER = Mage from r139 LIVE-PASS,
  PLAN:556-558): hotbar zero icons (user 2026-12-21; STATUS.md:9; PLAN:588). r141's live card never
  mentions a populated bar (grep of `gear_per_class_r141.md` — zero bar lines).

The discriminating variable between the two sets is the ROW (Bard captured shape vs rank-0 curated
shape), not the pipeline, not FTUE, not identity:
- every rendered observation = `bank0 use=2 SkillRankId=0x5429E58602DA0005` (a REAL Skill-table rank,
  cross-registered in our own `Progression` rows, `ArchetypeProfile.cs:74-75`);
- every zero observation = `bank0 use=2 SkillRankId=0` (`ActionbarSlotTable.cs:145`, the r122→r143 form).

Residual uncertainty (why SUPPORTED, not CLOSED): icon resolution logic lives in native/BP code we did
not decompile (per round rules: no IDA); a second-order filter (client “learned” set, `bUsableFromHotbar`
on `FAoCAbilityRecordBase` — `structs.hpp:11354`) could also reject rows whose AbilityId lacks a
learned/record state. Note the r122 “ability FILTER” wording (GameServerHost.cs:440-449, kept “filter
consistency” r139 amendment) is about the XClient archetype field-5 — B3 falsified field-5 as the class
carrier (PLAN:264-270), and the client-created RenKaiMage (r139 LIVE-PASS display) removes the
identity-mismatch variant. FIX-A (§6) discriminates rank-resolution vs learned-set vs generic-blank with
ONE boot.

### 5.3 Candidate 3 — FTUE/visibility gate — **ELIMINATED as the differentiator**

- Same-cause test: the FTUE emission did not change between the visible-bar boots and the zero-bar boots
  — we emit “FTUE Component” export + a **9-bit EMPTY walk chain** (CDO tutorial state,
  `PlayerConfigEmitter.cs:51,110,183-207`) in r106/r119 (visible Quick Wit) and r143 (zero) identically.
  If the FTUE state gated the hotbar, November would have been empty too.
- No gating surface: `UFTUEComponent` = locale-check timer + `RuntimeInstances` + replicated
  `CompletedFTUEs` + `Client_ReceiveFTUEToTrigger` / `Server_RemoveLocaleFTUEs`
  (`classes.hpp:26796-26830`) — tutorial locale machinery, no HUD/bars references anywhere in it.
- What IS a real content gap (documented, orthogonal): the genuine world is full of FTUE locale content
  (ANV_FTUE_“The Old Stones” sparkly interactables, `FTUE_1405_CorruptedRoot_C` actors — genuine log
  11,944 FTUE lines; AssetRegistry: 330 unique `/Game/...FTUE...` assets) and the genuine client consumed
  and uplinked `Server_RemoveLocaleFTUEs` ~15×/session (61/4) vs our 0. That is missing WORLD content
  (spawn/FTUE program), not a bar-render gate.
- Absolute closure of “some cooked widget BP checks FTUE state before showing slots” is not possible
  offline; the §7 trace card includes a pre-declared readout that closes it incidentally (R4: if the slot
  widgets exist + `OnActionbarSlotUpdated` fires + resolution events still absent ⇒ re-open this candidate).

### 5.4 Candidate 4 — post-receipt client reset via the 4 uplinks — **ELIMINATED as the bank-0 explainer; target slots NEEDS-RUNTIME**

Proof of non-explainer status: (a) genuine has ZERO of these uplinks (§3) while displaying icons;
(b) the count is a constant 4 across 5-row, 13-row, and NO-payload states (r101b round-log:5250-5252);
(c) 9 bank-0 rows in r143 produced no uplink count change (if the client cleared unresolvable bank-0 rows
via `ServerSet`, r143's bank-0 storm would be 9+, not 4).
Open: the target bank/slot of the 4 (hypotheses: bank-4 quick-slot init for a character with no local
UISave; or write-back of the unresolvable verbatim quick-slot ids). Settle by the host-side decoder
(§7.3) — no x64dbg needed. Consequence either way: on a real server these uplinks PERSIST the bar
(`FCharacterData.ActionbarData`); answering them is a parity item independent of this bug.

---

## 6. Recommended fix-if-emittable — FIX-A (spec for the implementation round)

**One-value wire change, enum-justified, single-boot falsifiable:**

1. `src/Aoc.GameServer/World/ActionbarSlotTable.cs:145` — `ComposeClassBar` currently writes
   `new ActionbarSlotRuntimeData(0, i, 2, 0, id, 0, ...)`; change `UseType 2 → 1`
   (`EActionbarUseType::Ability`) — an ABILITY-typed row keyed by the ABILITY-table design id we already
   emit (the same `use=1` element form the capture itself uses for its three `Ability` rows; our ids are
   ABILITY-table rows proven by `r143_bar_sec24.py` G3 — Fireball/Frostbolt sit in the ABILITY table).
   Keep `Instigator=0 (Player)`, `SkillRankId=0` (correct for an Ability row — the captured use=1 rows
   carry rank 0 too). Also fix the mislabeled comments (`use=2 = “design-ability form”` →
   `2=Skill` per the enum) in `ActionbarSlotTable.cs:56,76` and `ArchetypeProfile.cs:56-59`.
2. Tests to re-pin: `PerClassBarTests` row-form cases (UseType literal 2→1; “value-region round-trip”
   shape unchanged), `ArchetypeProfileTests.FromCatalog_mage` (LOUD pin, already touched once by r143).
   `ActionbarLawFormTests` (captured 5-row Bard block, 2,493/2,537 BIT-EXACT) stays UNTOUCHED — Bard
   short-circuits before `ComposeClassBar` (`ArchetypeProfile.cs:365`), so the capture oracle and the
   r102b-proven positive control are bit-identical.
3. LIVE card (one RenKaiMage boot + one Bard control boot, the r143 card shape):
   - BOOT 1 (`AOC_ARCHETYPE_DRIVE=1`, default): host line `ARCHETYPE PROFILE - drive=ON class=Mage bar=13`;
     expectation (pre-declared): the Primary hotbar's first 9 slots render icons for
     `0x5429E3D8FABC0004 / … / 0x60894A3D5678` (labels UNVERIFIED per the LIVE NAME LAW — count slots,
     not names); zero `Mismatch read`/`BunchIsError`; 4 uplinks still fine.
   - BOOT 2 (`AOC_ARCHETYPE_DRIVE=0`): captured Bard bar → Quick Wit slot visible (the r102b positive
     control — if THIS boot shows zero, the whole row-shape theory dies and §7 becomes the path).
   - Failure semantics: BOOT2 visible + BOOT1 visible ⇒ FIX-A closes the display item (mechanism 2
     confirmed); BOOT2 visible + BOOT1 still zero ⇒ the client additionally requires a
     learned/record-state or rank resolution for Ability rows too → run §7 card; BOOT2 ALSO zero ⇒ the
     November cards were mis-observations, the client display state itself is the blocker → run §7 card.
4. **Do NOT emit fabricated `SkillRankId`s** to make the `use=2` form resolve: ranks are Skill-table rows
   (the Quick-Wit rank 0x5429E58602DA0005 has no per-class offline analogue — `bar_per_class_r143.md` §4
   “no client-resolvable rank id exists for any other ability offline”). Fabricated ranks would violate
   the LIVE-NAME-LAW-style content authenticity the r143 program was built on.
5. Optional parity item (separate, NOT part of FIX-A): react to the 4 `ServerSetActionbarSlotUseData`
   uplinks (store + echo per r101b “the uplinks wait for the server echo”) once §7.3 names their
   bank/slot; the real server persists them (`FCharacterData.ActionbarData`).

If FIX-A lands PASS, the genuine-vs-emulator bar surface is: identical RPC, identical envelope,
enum-correct rows — and the remaining honest difference is ORDER (curated; no ground truth exists,
`bar_per_class_r143.md` §2) and the genuine server's per-account PERSISTED layout (unknowable offline).

---

## 7. TRACE RUN CARD (r144-trace) — for the human, x64dbg; run if FIX-A is ambiguous or before shipping, at discretion

Rig + import procedure unchanged from `docs/RUNBOOK-trace-v81d.md` (import the v81d dd64 via the
breakpoint-database dialog; TraceExecLogger; ~60 s exercise incl. one Quick Wit press on the control boot).
Client build unchanged since November — the v81d pin RVAs re-fired identically on the 2026-12-19 genuine
V82 boot (STATUS.md:21), so no rebase work is expected; if the client updated, re-derive each pin by the
same anchor pattern in IDA before running.

### 7.1 Existing pins (no new work) — receipt verification
Pins ARRBEG `0x44E514A` / ARRCNT `0x44EF3CB` / ELEM `0x44EF700` fire for fn FName **119250**
(RPC 213). **Pre-declared readouts:**
- `R1`: ARRCNT `ecx = 13` (Mage boot) or `5` (Bard control); ELEM burst = 13/5 × 495-bit walks with the
  field FName sequence Bank→Slot→UseType→Instigator→AbilityId→SkillRankId→PetCommandId→ItemRecordId→Guid→Rarity→Quality→Combo.
  Mismatch ⇒ receipt problem (reopen wire review). Match ⇒ rows land intact; all later readouts are display-side.
- `R2`: on the current build the bank-0 ELEM `UseType` values must read 2; on the FIX-A build, 1.
  (This is the only field FIX-A touches — verify nothing else moved.)

### 7.2 New pins (discoverable by FName; addresses to be filled by the human's IDA/FName route)
- `R3` (the 4 uplinks): function `AAoCPlayerController::ServerSetActionbarSlotUseData` (SDK
  `classes.hpp:15928`). Log args per the param struct (`parameters.hpp:29979`: BankIndex i32@0,
  SlotIndex i32@4, UseData@8: UseType@0, Instigator@1, AbilityId@8, SkillRankId@0x10).
  **Pre-declared:** 4 calls, all `BankIndex=4` ⇒ M4 fully dead + quick-slot-init confirmed;
  any `BankIndex=0` with UseType=0 ⇒ client IS clearing bank 0 (M4 resurrected, targeted).
- `R4` (HUD-side attempt vs gate): `UActionBar::HandleActionbarSlotUpdated` (`classes.hpp:148`) and
  `UActionBarSlotBase::HandleActionBarSlotFailed` (`classes.hpp:990`).
  **Pre-declared:** Updated fires 9-13× and Failed fires ≥1 ⇒ resolution failure (M2, FIX-A direction);
  Updated fires, Failed never, slots blank ⇒ store→widget gap (re-open FTUE/settings gate);
  Updated never fires despite R1 pass ⇒ the client dropped the rows at the RPC-213 implementation
  (read `CanEverUseActionbarSlot` `classes.hpp:14941` return at the next pin).
- `R5` (store readback): after receipt, `AAoCPlayerController::GetActionbarSlotUseData(0, 0..8)` —
  dump UseType + AbilityId. Expected FIX-A: 9 rows, UseType=1, AbilityId = the r143 Mage list.
  Empty/None ⇒ the client refused the write (then BP the ClientReceiveActionbarSlotPayload_Implementation
  body line-by-line — the rejection branch is the answer).

### 7.3 No-debugger alternative (RECOMMENDED first; host-only)
`GameServer.HandleGameData` already FName-decodes reliable C→S bunch names (r135). Extend (implementation
round) to decode the PARAM block of every ch3 `ServerSet*` bunch (law: `[0][1]`? — C→S frames are the same
grammar; 495-bit use-data at the documented offsets) and print
`[UPLINK] ServerSetActionbarSlotUseData bank=? slot=? useType=? ability=0x?` for the next boot.
This settles R3 with zero instrumentation and permanently closes the echo question.

---

## 8. Honest negatives + search censuses (what I looked for and did NOT find)

- Genuine logs naming the bar RPC anywhere: **0** — patterns `ctionbar`/`ctionBar`/`Action.?bar` (case-insens.)
  over all 6.28M lines of `AOC_replay.log` (the ONLY genuine-stream client log on disk; the Nov-2026
  real-server session left NO log in `ClientLogs/` — the newest genuine-era artifacts are the Nov x64dbg
  traces, which are our-session instrumentation).
- Replicated `ActionBars`/`ClientActionBars`/`UActionbarsComponent` class in the SDK: **0** (census: full
  `GameSystemsPlugin_classes.hpp` grep `ActionBars|ClientActionBar` → the two widget hits only).
- `ClientUpdateSkillOnActionbar` dispatch in the genuine capture's ch3 registry: **0** (v81c full table).
- `Hotbar` strings in client logs (genuine + all emu): **0** (input assets only: 24 ×
  `IA_ActivateHotbarSlotN` in AssetRegistry — hotkeys exist, never logged).
- FTUE API referencing HUD/bar: **0** (`UFTUEComponent` full surface).
- A second `ClientReceiveActionbarSlotPayload`-like bar RPC: the SDK contains exactly one receive-payload
  + one set + one skill-update surface (`classes.hpp:15033/15928/15113`); the v81c table contains only 213.
- `LearnAbilit`/`GrantAbilit`/`OnRep_Abilit`/`AbilitySystem`/`AddAbility`/`SpawnAbility` log lines: **0 in
  both corpora** (those subsystems don't narrate at enabled verbosity — their absence proves nothing).
- `Ability Not Loaded`: 0/0 (r102b used its absence as health evidence; still absent).
- cs_capture dumps covering the r138b/r139/r143-era uplink window: **0** — all seven December
  `cs_capture_*.log` files stop at packet 30 (`_csDumpCount>=30`, GameServer.cs:795) BEFORE the echoes
  (world-entry + ~8 s); no bunch with bdb in 490-599 appears in any of them. Hence §7.3.
- Prior-observation honesty: the task brief’s guess “VISIBLE icons probably never observed in the
  emulator era” is **falsified by three dated cards** (§5.2); conversely, “ZERO in EVERY emulator boot”
  (STATUS.md:9, user 2026-12-21) contradicts those cards — this dig reads the contradiction as
  *per-row-shape*, not *per-era*, and FIX-A is designed to arbitrate exactly that.
- The genuine session (AOC_replay.log) itself timed out per attempt (“Connection to the Realm timed out”,
  Character_Lobby re-entry 4×): whether ITS hotbar rendered is unrecorded; the human's Nov-2026 real-server
  observation (icons shown) is taken as the display ground truth per the task framing.

## 9. Repro

```
python -I -X utf8 Debugging\r144_hotbar_logdiff.py    # -> output/r144-hotbar-logdiff.md (the §2 table + samples + channel census)
python -I -X utf8 Debugging\r144_hotbar_rpc_census.py # -> output/r144-rpc-census.md/.tsv + r144-genuine-bar-hud-lines.md (§2/§3 counts)
python -I -X utf8 Debugging\r144_hotbar_countcheck.py # LogAoC_Ability 100-vs-200 resolution (100 is right; early scanner double-counted)
```
All three are new (r144_ prefix), read-only, and write only into `Debugging/output/` (gitignored).
Existing files were not modified; no git state changes; no dotnet invoked.

## FINAL 2026-12-21: FIX-A LIVE PASSED BOTH BOOTS (user-verified)

BOOT-1 RenKaiMage = icons on slots 1-9 (mechanism 2 CONFIRMED as root cause); BOOT-2 Bard control =
Quick Wit intact. Trace run card NOT needed; sec 7.3 host-decoder follow-up stays banked for the
genuine-vs-ours uplink asymmetry (genuine 0, ours 4 - display-independent, audit-confirmed again in
`ClientLogs/AOC-r144-boot1-2026-12-21.log`).
