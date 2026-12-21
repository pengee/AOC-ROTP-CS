# BodySync — version ladder (pre-declared pass/fail readouts)

Every rung states its mechanism, the config delta, and what lines on the console DECIDE it —
written BEFORE the boots that test it, per repo evidence law. "APPLIED" always means: the reflected
`RaceGenderAppearanceId` (+skeleton) on the local pawn's `CharacterAppearanceComponent` flipped from
the KaeM baseline (`0x000062598D32567E`, r130 R2 oracle) toward the intended cell during the watch.

## v1.0.0 (shipped) — natural-re-init reliance

*Mechanism*: write mirror `+0x782/0x783` from the replicated BCI, then **only watch** for one of the
~3 natural per-session `AsyncInitSharedAppearanceInfo` re-fires (r130 R3) to apply it. Explicit
re-trigger exists but is OFF (`CONFIG.AUTO_RETRIGGER=false`; manual `bodysync retrigger` only, so a
first boot cleanly measures nature).

* **PASS** = `S4 VERIFY OK` then `S5 APPLIED … (NATURAL re-init (no re-trigger used))` +
  `VERDICT PASS` + eyes: correct body. → v1 ships as the fix; freeze the mod; oracle table grows with
  the `Oracle-extend candidate` line.
* **FAIL-A** = `VERDICT WRITTEN-NOT-APPLIED` (mirror held, verified, nothing re-ran within 240 s).
  → natural re-inits all precede the write window → **go v2a**.
* **FAIL-B** = `S4 ABORT cannot read mirror custom properties` / `VERDICT WRITE-FAIL readback
  mismatch` → ByteProperty custom-prop semantics differ → **go v1.1**.
* **FAIL-C** = `S3 MIRROR raw:` pre-write state ≠ `0/0` + ctx low byte `8` on a fresh pawn → the
  offset law itself is false for the currently installed build → STOP everything; re-trace (this
  falsifies README §3 row 1, not the mod).

## v1.1 (contingency, code-ready pattern) — packed IntProperty mirror write

Replace the two ByteProperty writes with ONE `IntProperty` custom prop at `+0x782` covering bytes
`782..785`: read the dword, preserve the high half (`ctx` bytes at 0x784/0x785 — r130 saw 0x08 at
0x784), write `(gender | race<<8) | (old & 0xFFFF0000)`. Config delta: `MIRROR_PACKED_INT=true`.
* **PASS** = `S4 VERIFY OK` with readback `(g, r, ctx preserved)`; then v1's A/C branches apply.
* **FAIL** = readback mismatch again → `RegisterCustomProperty` itself is unusable on this fork →
  pivot to a v1.2 C++ UE4SS mod (out of Lua scope — flag before burning boots).

## v2 — explicit re-resolution becomes the mechanism

Run strictly in this order (each rung only if the previous failed to apply):

**v2a — auto `OnRep_SharedAppearanceInfo()`** (already implemented, just defaulted off):
`CONFIG.AUTO_RETRIGGER=true` (fires `RETRIGGER_AFTER_S`=45 s after VERIFY, i.e. AFTER natural gets
first refusal — the log still distinguishes natural vs triggered).
* **PASS** = `S5 RE-RESOLVE #1 … returned OK` followed within seconds by `S5 APPLIED … (after
  explicit re-trigger)` + correct body → re-trigger law confirmed → v2a IS the shipping mod (v1's
  passive window stays as the fallback path; iteration complete).
* **FAIL** = `RE-RESOLVE call FAILED` (error text) → UFunction not script-reachable (protected/no
  thunks shouldn't matter for ProcessEvent — the text will say why).
* **FAIL-2** = call OK but no APPLIED within the window → `OnRep_SharedAppearanceInfo` does NOT
  re-enter AsyncInit on this build (UNVERIFIED item settled, negatively) → **go v2b**.

**v2b — observe AsyncInit directly via `UE.NativeFunction`** (`sub_5FFECF0` = imagebase+0x5FFECF0;
`UE.NativeFunction`/`RemoteFunction` strings ARE present in the installed `UE4SS.dll` — S0's
`API(v2-probe)` line says whether they're registered in the Lua state).
Step 1 = NativeFunction **hook in log-only mode**: one `print` per natural fire with a timestamp —
this finally maps WHEN the 3 re-inits happen vs our write (the missing datum). Step 2 = only with
that map in hand, decide calling it directly.
* **PASS** = hook logs ≥1 natural fire (telemetry win even if v2b step-2 is never used) and/or a
  direct call produces APPLIED.
* **FAIL** = `UE.NativeFunction=nil` at S0, or hooking AV-class errors (R111K i3 class) → kill by
  renaming `enabled.txt`, stay on OnRep-only v2a outcome.

**v2c — `UE.RemoteFunction` direct native call** — LAST resort only (undocumented in the shipped
v4.0.0 Docs; arbitrary-arity risk; the AsyncInit signature `this=comp` is IDA-derived but full
frame semantics are not re-verified). Pass/fail = APPLIED vs an AV dump. Do not jump here.

## v3 — the `comp+0x83C` factory-gate experiment (documented, never default)

r129b §4: the held-item thunk's client leg `sub_65C6B20` (re-apply, 4 selector calls) runs only if
`comp+0x83C == E70(owner,0)` — which is **1** on a pure client, while world pawns carry **0**
(factory/server-only writer). Experiment: write `+0x83C = 1` (third custom prop, gated behind
`CONFIG.V3_GATE_EXPERIMENT=false` default-off — the byte must NEVER be touched in v1/v2 boots), then
trigger the held-item sync (natural equip swap, or reflected `UpdateHeldItemAppearances` SDK
`:17830`).
* **PASS** = after the equip event, `S5 APPLIED` with NO AsyncInit involvement → an independent,
  instant client re-apply path (better UX than waiting for natural re-inits).
* **FAIL** = equip swap does nothing → r129b's condition reading is incomplete (maybe more fields
  feed the dispatch).
* **RISK (pre-declared)**: `+0x83C` gates OTHER held-item/factory behavior (its name suggests a
  component-factory flag). A wrong value could misbehave equipment sync for the session. Rollback =
  rename `enabled.txt` and reboot (byte is in-memory only). This is why v3 needs an explicit
  human-approved re-read of r129b before enabling, and why it is not a v1/v2 fallback.

## Always-on hygiene between rungs

* Every boot: check `S3 MIRROR raw:` pre-write state first — it re-validates the offset law for
  free (FAIL-C above).
* Every APPLIED boot: paste the `Oracle-extend candidate` line back into this repo's runbook
  (`rga` guid → body name table) so the cell model gains a fourth+ validation.
* Wrong-body tell (body race ≠ label race) at ANY rung = enum off-by-one suspicion → capture
  `bodysync status` + the header label + APPLIED guid triple before changing anything.
