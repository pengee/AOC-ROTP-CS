# BodySync — version ladder (pre-declared pass/fail readouts)

Every rung states its mechanism, the config delta, and what lines on the console DECIDE it —
written BEFORE the boots that test it, per repo evidence law. "APPLIED" always means: the reflected
`RaceGenderAppearanceId` (+skeleton) on the local pawn's `CharacterAppearanceComponent` flipped from
the KaeM baseline (`0x000062598D32567E`, r130 R2 oracle) toward the intended cell during the watch.

## v1.1.0 (shipped 2026-12-21) — async-thread redesign under the r146 fork law

*Forensics (orchestrator, `Debugging/bodysync_gt_av_r146.md` + `Debugging/r146_dump_triage.py`):*
attempt 2 (2026-12-20 22:15) = LIVE-config trap (UE4SS reads `ue4ss\Game\UE4SS-settings.ini`, the
edited root copy was silently ignored → `HookEngineTick` stayed 0 → GT worker never ran). Attempt 3
(2026-12-21 09:28) = all S1 stages passed (+54 s, comps=6, RELEASED), GT worker first tick,
`S2 BIRTH … constructed` — then **0xC0000005 READ of null+0xC at UE4SS.dll base+0xB0A64A**, 5 ms
later, stack all UE4SS lua-exec frames (`crash_2026_12_21_09_28_30.5505586.dmp`). Same subsystem as
R111K's two deterministic AVs (UE4SS+0xB0C10E, 2026-12-01) whose same-evening fix was the LIVE-ini
`HookEngineTick = 0`. **THE FORK LAW: UE4SS Lua must never execute object work on the game thread on
this build.** Every live-verified object read (Ord4, Nov 2026) ran on the async Lua thread after the
+30 s gate — so v1.1.0 moves the whole state machine there (`LoopAsync(1000)`, sentinel then worker),
keeps the GT registration behind `CONFIG.USE_GT_WORKER=false` (arming it requires re-arming
HookEngineTick=1, i.e. the killer mechanism), **bans the never-proven ScriptCalls**
(`GetWorld`, `GameplayStatics:GetPlayerController`, plus `GetClass/GetName`, `GetPathName`) from the
hot path, and resolves the local pawn with Ord4-proven primitives only:
`FindAllOf ∪ NotifyOnNewObject` → `comp:GetOuter():GetFName()` name match (`PlayerPawn*`/
`PlayerCharacter*` accept; Creator/Login/Lobby/Preview/Spectator/`Default__` skip) →
bci via property-name reads. **THE LIVE ini MUST RUN `HookEngineTick = 0` (P3 inverted).**

*Mechanism unchanged from v1.0.0:* mirror write +0x782/0x783 + watch for a NATURAL AsyncInit re-fire.
`RegisterCustomProperty` is now the **only unexercised call in the mod** and is CHECKPOINTED:
`STEP RCP-BEGIN`, then `STEP RCP k/3 cls=… prop=… @… ok/FAIL` after EACH call (one concrete class ×
three props — the v1 base-class double registration is gone). The last line before any future crash
names the exact culprit.

* **PASS** = `S3 WORKER live … LUA THREAD per r146 law` → `STEP RCP 3/3 … ok` → `S3 RESOLVE/STATE/
  MIRROR raw` → `S4 VERIFY OK` → `S5 APPLIED … (NATURAL re-init (no re-trigger used))` →
  `VERDICT PASS` + eyes: correct body. → the async pattern is the permanent mod architecture.
* **FAIL-A (the designated falsifier):** boot dies with last line `STEP RCP-BEGIN` or
  `STEP RCP k/3 …` → **`RegisterCustomProperty` itself is dead on this fork even on the Lua thread**
  → **v1.9** below (renumbered from v1.2 by r147). This is now the mod's ONLY single-call crash candidate — everything after the
  checkpoints uses primitives Ord4 ran for weeks.
* **FAIL-B:** `S4 ABORT cannot read mirror custom properties` / `VERDICT WRITE-FAIL` (RCP survived,
  semantics differ) → **v1.1.1** below.
* **FAIL-C:** `S3 SCAN` all `[skip: not pawn-hint]` / `S3 RESOLVE FAIL bci=false` → pure name drift,
  trivial config-touch fix (v1.1.x) — r146.md pre-declared this as the cheap branch.
* **FAIL-D:** `VERDICT WRITTEN-NOT-APPLIED` → resolution+write chain fully works, natural re-init
  timing is the problem → v2 (below, with r146 re-qualification).
* **FAIL-E:** boot dies elsewhere (last line e.g. `S3 SCAN…`/`S3 RESOLVE…` on Lua thread) → would
  falsify the Ord4-proven-primitive claim for that exact call; paste last line + dump base+offset
  (expect a DIFFERENT UE4SS offset than 0xB0A64A — that delta is the new datum).

* **LIVE RESULT, attempt 4 (2026-12-21 10:06): PASS.** Full clean run: RCP 3/3 ok → SCAN MATCH →
  MIRROR raw 0/0 ctx 8 → WRITE readback g=1 r=3 → **natural** re-init at +1 s →
  `rga 0x62598D32567E → 0x5429E5A50AFD0000` keyed-record flip + fresh `RenF` MeshSet query in
  `AOC.log` (+46 s).
  README §9 records the numbers. FAIL-A..E all retired unspent.
  **Visual result was a PARTIAL RenF body** (head=male, legs/pelvis/wrists missing) - diagnosis
  FINALIZED by r147 offline forensics (`Debugging/renf_body_finish_r147.md`): a **wiring bug in the
  shipped data** - the keyed cell word leads to a KaeM-clone definition, while the real complete
  female-Renkai chain (def `0x0000637CE709567A`) is wired to no shipped cell. The first-version
  hypotheses here (key law race*2+gender; creator-customization completion) are BOTH REFUTED there
  (Q1/Q4; supersedes commit 14eccb4's STATUS wording). The fix lane is a BodySync IN-MEMORY
  cell-word patch (new v1.2.0 rung below) - server stays untouched; `setrace`/`setgender` stay the
  safe pure-mirror tools (`ALLOW_RETRIGGER_CONSOLE` remains false).

## v1.2.0 (PROPOSED, r147) — CELL-PATCH stage: finish the RenF body

*Gate before any code:* v1.1.0's proven primitives (RCP, property reads, FindAllOf) can only touch
**UObject fields** - the RaceGenderAppearanceMap cell lives in the parsed record-store (raw data).
The rung is implementable ONLY IF a raw-memory scan/write path exists for Lua on this UE4SS build
(docs audit first, local ue4ss Docs + installed API surface); otherwise DO NOT hack around it -
produce the x64dbg manual-patch card instead (same anchor, pattern search, 8-byte edit, documented
steps) and keep this rung design-only.
**GATE AUDIT RESULT (2026-12-21): NO.** The shipped `ue4ss\Docs\lua-api\global-functions\` tree was
read in full (51 functions) - zero raw-memory APIs; UE4SS.dll string scan concurs. **This rung is
BLOCKED by the UE4SS Lua surface and stays design-only; the shipped lane is the MANUAL x64dbg
card: `Debugging/renf_cell_patch_r147_card.md`** (pattern + five validated neighbor words +
re-entry procedure + pre-declared outcome table; rec1 self-id `0x000061AF485F567A` confirms identity).
Revisit v1.2.0 only if a future UE4SS build adds a memory API.
Design when implementable (per `Debugging/renf_body_finish_r147.md` Q5): stage S2.5 after mirror
VERIFY - locate loaded row rec1 by the pair anchor (slot0 word `0x62598D32567E`; `0x55A077F5C133D504`
type tokens; keyed word `0x5429E5A50AFD0007` at the computed offset - framing from
`r147_q1_map_framing.py`, in-file uniqueness verified: exactly 1 hit at `0x5C7DB60`), then write
`0x0000637CE709567A` over the RenF cell word; checkpointed `S2.5 SCAN FOUND/NOT-FOUND`,
`S2.5 PATCH ok readback=...`; CONFIG.CELL_PATCH word table (primary + fallbacks `5429E6EC55E00003`
complete-RenM / `5429E41083370002` builtin); Lua thread only; natural re-init only (ScriptCall ban);
never the dbc file (GameFiles read-only law); NOT-FOUND degrades to today's behavior (mirror-only).
Honest gap (from the card): live re-read of a cell WORD within a session is unobserved - if 240 s
watch shows no rga change after a successful patch, the re-boot lane decides.

## v1.1.1 (contingency, code-ready pattern) - packed IntProperty mirror write

Only if FAIL-B (RCP survived, ByteProperty get/set semantics differ): replace the two ByteProperty
props with ONE `IntProperty` custom prop at `+0x782` covering bytes `782..785`: read the dword,
preserve the high half (`ctx` bytes at 0x784/0x785 — r130 saw 0x08 at 0x784), write
`(gender | race<<8) | (old & 0xFFFF0000)`. Config delta: `MIRROR_PACKED_INT=true`.
* **PASS** = `S4 VERIFY OK` with readback `(g, r, ctx preserved)`; then FAIL-C/D/E branches apply.
* **FAIL** = readback mismatch again → custom-property access is unusable → merge into v1.9.

## v1.9 (contingency, design-before-code; renumbered from v1.2 by r147 to free v1.2.0 for CELL-PATCH) - alternative raw-byte mechanism, or honest closure

Only if FAIL-A (RCP faults on the Lua thread too). Candidates to evaluate offline BEFORE any boot:
(a) small C++ UE4SS mod (native `FProperty`-free direct pointer writes; UE4SS cpp-api is
docs-shipped — no Lua binding involved); (b) different UE4SS Lua surface for raw memory if the
installed v4.0.0 exposes one that survives S0 probing; (c) give up the memory-write lever and close
the client-mod path as **infeasible on this fork** — the r131 server-side closure then remains the
program's final word, unchanged. Decision gate: one offline design note, human-approved, NO
speculative boots.

## v1.0.0 (met reality 2026-12-20/21 — SUPERSEDED by v1.1.0; kept for the record)

*Mechanism*: write mirror `+0x782/0x783` from the replicated BCI on a game-thread worker, then watch
for a natural re-fire. *Live results*: S0/S1 stages pass 3/3 boots (loading architecture sound);
attempt 2 died at the LIVE-config trap (`S3 GT WORKER SILENT`); attempt 3 proved the fork law (GT
first-tick AV inside UE4SS, dump-parsed). Outcome: thread architecture replaced; physics, stages,
idempotency and this ladder's structure survive.

## v2 — explicit re-resolution becomes the mechanism (ALL rungs require r146 re-qualification first)

> **r146 caveat for this whole section:** every rung below is a ScriptCall-class operation
> (Lua→UFunction / Lua→native). v1.0.0's death proves UE4SS's GT executor is lethal; whether the
> async-Lua-thread executor survives such calls is **untested**. `CONFIG.ALLOW_RETRIGGER_CONSOLE`
> gates the existing re-trigger off by default in v1.1.0. First step of any v2 boot: ONE deliberate,
> human-present boot with the retrigger armed, watching for an AV whose offset we then diff against
> 0xB0A64A.

**v2a — `OnRep_SharedAppearanceInfo()`** (reflected UFunction; already coded, gated off):
arm via `ALLOW_RETRIGGER_CONSOLE=true`, manual `bodysync retrigger` first, auto after
`RETRIGGER_AFTER_S`=45 s only once manual is proven.
* **PASS** = `S5 RE-RESOLVE … returned OK` followed within seconds by `S5 APPLIED … (after explicit
  re-trigger)` + correct body → v2a IS the shipping mod.
* **FAIL** = `RE-RESOLVE call FAILED` (error text) → UFunction not script-reachable.
* **FAIL-2** = call OK, no APPLIED → OnRep does not re-enter AsyncInit → v2b.
* **CRASH** = AV at first retrigger → Lua-thread ScriptCall is ALSO lethal → the explicit-trigger
  idea dies entirely; v1's natural-re-init verdict (if WRITTEN-NOT-APPLIED) becomes the terminal
  finding and v3 is the only remaining probe before closure.

**v2b — observe AsyncInit via `UE.NativeFunction`** (`sub_5FFECF0` = imagebase+0x5FFECF0; S0's
`API(v2-probe)` line reports whether the class exists in the Lua state). Step 1 = log-only hook to
map the natural fire times; Step 2 = only then, consider calling it — under the same crash law.
* **PASS** = hook logs natural fires (telemetry even without Step 2) / direct call → APPLIED.
* **FAIL** = class absent, or hook AVs → stop; stay on v2a outcome.

**v2c — `UE.RemoteFunction` direct native call** — LAST resort (undocumented in shipped v4.0.0
Docs; frame semantics unverified; highest AV risk). Do not jump here.

## v3 — the `comp+0x83C` factory-gate experiment (documented, never default)

r129b §4: the held-item thunk's client leg `sub_65C6B20` (re-apply, 4 selector calls) runs only if
`comp+0x83C == E70(owner,0)` — which is **1** on a pure client, while world pawns carry **0**
(factory/server-only writer). Experiment: write `+0x83C = 1` (custom prop, default-off flag
`V3_GATE_EXPERIMENT=false`), then trigger the held-item sync **naturally (equip swap)** — note the
reflected `UpdateHeldItemAppearances` (SDK `:17830`) call form is ScriptCall-class → r146
re-qualification applies, prefer the natural equip trigger.
* **PASS** = after the equip event, `S5 APPLIED` with NO AsyncInit involvement → an independent,
  instant client re-apply path.
* **FAIL** = equip swap does nothing → r129b's condition reading is incomplete.
* **RISK (pre-declared)**: `+0x83C` gates OTHER held-item/factory behavior; wrong value could
  misbehave equipment sync for the session. Rollback = rename `enabled.txt` + reboot (in-memory
  only). Needs an explicit human-approved re-read of r129b before enabling.

## Always-on hygiene between rungs

* Every boot: check `S3 MIRROR raw:` pre-write state first — it re-validates the offset law for
  free (FAIL-C above).
* Every APPLIED boot: paste the `Oracle-extend candidate` line back into this repo's runbook
  (`rga` guid → body name table) so the cell model gains a fourth+ validation.
* Wrong-body tell (body race ≠ label race) at ANY rung = enum off-by-one suspicion → capture
  `bodysync status` + the header label + APPLIED guid triple before changing anything.
