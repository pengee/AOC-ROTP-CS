# BodySync GT-AV forensics (r146, 2026-12-21) - the UE4SS Lua-on-GT fork law

## Incident
Boot 2026-12-21 09:27 (BodySync v1.0.0, HookEngineTick=1 - the value the P3 prerequisite told the
human to set). Mod stages all passed: S0 API/registry, `NotifyOnNewObject` armed, S1 sentinel
comps=6, `S1 RELEASED`, `S3 GT worker live (first tick at +54s)`, `S2 BIRTH ... constructed` -
then the client **crashed entering the world**, 5 ms after the S2 line.
UE4SS wrote `ue4ss\Game\crash_2026_12_21_09_28_30.5505586.dmp`.

## Dump forensics (`Debugging/r146_dump_triage.py`, pure minidump struct parsing)
- Exception `0xC0000005`, `READ of 0x000000000000000C` (null+0xC), 2 params.
- Faulting address = module base `0x7FFE49640000` **+ 0xB0A64A**. Module identified by SizeOfImage
  `0x13D4000` (file `ue4ss\UE4SS.dll` = 0x13C1200 + section slack; AOCClient is `0xE555000` - ruled
  out; no other 20 MB candidate). **The fault is inside UE4SS.dll, not the engine.**
- Registers at fault: Rip=fault, Rax=0xC, RCX=0xF, RDX=0xF; stack return addresses all inside
  UE4SS.dll (Lua-exec/binding frame region). (Module *names* fail to resolve in this dump variant -
  every `ModuleNameRVA` reads out of bounds; bases/sizes parse perfectly.)

## The fork law (unifies every UE4SS death since November)
**UE4SS Lua must never execute object work on the game thread on this build.**
`LoopInGameThreadWithDelay` runs the Lua function ON THE GAME THREAD; with
`HookEngineTick=1` that executor is armed and its first object touch AVs inside UE4SS.

| Evidence | Reading |
|---|---|
| Today: AV at UE4SS.dll+0xB0A64A, 5 ms into the first GT tick (birth flush/ensure_props) | GT Lua executor lethal on first work |
| R111K 2026-12-01: "two deterministic AVs at UE4SS+0xB0C10E on GT object walk"; the LIVE ini (`ue4ss\Game\UE4SS-settings.ini`) was rewritten **that same evening** with `HookEngineTick = 0` | Same subsystem, same trigger; the Nov/Dec fix WAS disabling EngineTick |
| Ord4ReaderMod v5.3 header: GT loop callback "NEVER FIRED ... this fork defers GT loops until EngineTick attaches" -> survived by running FindAllOf/property dumps on the **async Lua thread** after the +30 s gate | Every live-verified November object read was Lua-thread; GT Lua never actually ran (HookEngineTick was 0) |
| BodySync S1 sentinel (Lua-thread, count-only) survived 45 s across three boots | Lua-thread pattern is sound |

Corollary: the 2026-12-20 "fix" (setting HookEngineTick=1 so the GT worker could run) armed the
killing mechanism. Attempt-2's silence and attempt-3's death are two faces of the same law.

## Response (v1.1.0, delegated to the mod author with this brief)
- Entire state machine -> `LoopAsync` Lua-thread cadence (R111K/Ord4-proven); `LoopInGameThreadWithDelay`
  registration removed behind `CONFIG.USE_GT_WORKER = false`.
- Banned by safe-API law: `GetWorld()`, `GameplayStatics:GetPlayerController` (UFunction calls, never
  proven here). Resolution via Ord4-proven primitives only: `FindAllOf('CharacterAppearanceComponent')`
  + `GetOuter()` + FName string match + property-name reads.
- Sole remaining unproven call = `RegisterCustomProperty` (the v1 crash landed before its completion
  line, so it is also a suspect): now a checkpointed stage - `STEP RCP k/N` printed after EACH call,
  so any future crash boot names the exact culprit from the last line.
- LIVE ini reverted to `HookEngineTick = 0` (orchestrator, proven Nov steady state); P3 in README and
  the `install.ps1` precheck INVERTED to match (1 is now the danger value).
- Installed mod disabled on disk (`enabled.txt.disabled-r146-gt-crash`) - the game boots clean again;
  re-enable ships with v1.1.0 install.

Falsifiers pre-declared (VERSIONS.md v1.1): (1) AV again at first worker tick with last line
`STEP RCP-BEGIN`/`STEP RCP k/N` -> RegisterCustomProperty itself is dead on this fork -> v1.2 must
find another raw-byte mechanism or the client-mod path closes as infeasible. (2) Worker runs, resolve
fails -> Ord4-primitive resolution issue only (name drift), cheap fix.
