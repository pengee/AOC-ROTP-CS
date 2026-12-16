# RUNBOOK — r97 batch: the four window-closing block flips (ONE session)

> **Status:** COMPLETED - PASSED (2026-11-16 run, stamp r97, all four flags: in-world per baseline, ch19 window Completed at
> 78,235 bits EXACT, zero Mismatch/bIncompatible/ConnectionLost -> ALL FOUR FLIPPED DEFAULT ON at r97b; the ch19 972-983 component
> window is CLOSED on the default path, 0 captured bits; debt ~287,014 -> ~268,552). Four gates ride DEFAULT OFF:
> `AOC_CH19_OWNER_GENERATIVE` (613b), `AOC_CH19_APPEARANCE_GENERATIVE` (796b),
> `AOC_CH19_ABILITY_GENERATIVE` (14,038b), `AOC_CH19_BASECHAR_GENERATIVE` (3,015b).
> Every swap is a ZERO-BIT-DIFF re-encode of the capture (offline-arbitrated: 12 tests incl. the
> ELEVEN-SWAP identity = the whole 82,444-bit ch19 972-983 window base64-identical with all generative
> gates on). So the expected live verdict = the baseline EXACTLY; any deviation is a real finding.
> On PASS: flip the four defaults to ON (sequencer `GetCommandLineArg(..., true)`) in the same commit
> + bump the stamp r97b. Window captured 18,462 -> 0; debt ~287,014 -> ~268,552.

## Prerequisites

1. Rebuild explicitly, then start the host (the standing rebuild law - a running host executes the
   code it started with): `dotnet build AOC-ROTP-CS.sln` (or the usual forced-rebuild batch).
2. Start with the FOUR flags on (they are independent but wire-identical, so one run with all four
   is the designed batch; if you prefer staged rollback granularity, run them in the order
   BASECHAR -> ABILITY -> OWNER -> APPEARANCE - each is the same argument):
   ```
   dotnet run --project src/Aoc.Server -- AOC_CH19_OWNER_GENERATIVE 1 AOC_CH19_APPEARANCE_GENERATIVE 1 AOC_CH19_ABILITY_GENERATIVE 1 AOC_CH19_BASECHAR_GENERATIVE 1
   ```
   (env vars work too). All other gates stay at their defaults (Stats/Combat/Resource/Root/
   Alignment/PInit = ON since r90b/r94b/r95b).
3. Verify the console prints `[HOST] BUILD STAMP: r97 ...` BEFORE logging in. If it does not,
   STOP - stale host.
4. The sequencer line must then end with all four markers:
   `OWNER BLOCK GENERATIVE (r97 ...)`, `APPEARANCE BLOCK GENERATIVE (r97 AppearanceIDs)`,
   `ABILITY BLOCK GENERATIVE (r97 KnownAbilities walk)`, `BASECHAR BLOCK GENERATIVE (r97 Frames/phase/attunements)`.

## Run steps

1. Enter the world with the usual character.
2. Baseline sanity (the r94b/r95b checklist): stat bar populated (Str 24/Dex 24/Con 30/Int 60/Wis 36/Men 30),
   gear renders, movement/locomotion normal, Quick Wit usable (the "Ability Not Loaded" path is NOT hit),
   the character model + nameplate correct.
3. In the client log, the ch19 apply must complete as always: `Completed` around 78,235 bits of the
   window, no NEW error families. Known benign baseline: 6 corrupted-packet/IsError pairs (the pInit
   BitsLeft residual), 2 tether, 2 Wwise/NodeAudio; the SanityCheckExport Mismatch warnings for
   PlayerPawn/BP_AOCHUD are benign.
4. Optional confirmation of the flips from the client side: the `FastArrayDeltaSerialize` LogRep lines
   for the KnownAbilities/AppearanceIDs properties should fire READING (as in baseline) - the client's
   own deserializers consuming our generated walk streams.

## Verdict rules

- IN-WORLD + baseline checklist + error profile = baseline -> PASS: flip all four defaults ON
  (commit message: r97b, window captured 18,462 -> 0, debt ~268,552, ch19 972-983 component window
  fully generative end-to-end).
- ConnectionLost/fatal during world entry -> record the client-log tail; each gate is independent -
  re-run with the four flags individually OFF to isolate (only BaseChar/Ability carry new semantics;
  Owner/Appearance byte streams are identical to what replay emits, so a failure under all four is
  almost certainly environmental). Rollback per gate = that flag `0`.
- Missing marker in the sequencer line -> the flag did not reach the host (argument form/port check),
  not an emitter failure.

## After the flip

The ch19 972-983 component window is generative end-to-end (all eleven regions). Next program (own
kickoff): the post-window debt regions - ch6 gamestate + ch3 post-init (~268k) per
`docs/archive/PLAN - Generative Emission Conversion.md`.
