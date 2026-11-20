# RUNBOOK — r98: the ch6 GameState window generative twin (ONE session)

> **Status: COMPLETED — RUN FAILED (2026-11-16).** The sparse twin reached the world BROKEN
> (environment mostly missing, pawn nametag without mesh, UI disabled) while ch6 `Completed`
> cleanly at 447 bits: **world entry rides CONTENT, not just completion** — the r24 question the
> "What this run proves" section asked, answered NO to the completion-only hypothesis. Root cause
> = the omitted engine-state head (Role/RemoteRole/bReplicatedHasBegunPlay/world clock/GameMode
> ref). Superseded by **docs/RUNBOOK-batch-r99.md** (engine-head twin). Gate stayed OFF throughout
> (default replay); the diagnostic section at the bottom of "Verdict rules" was executed offline —
> the v81b anchor table came from the ALREADY-PRESENT Nov-15 trace, no extra run. Details:
> STATUS rounds 98b + 99.

> Original r98 text below (historical). One gate, default OFF:
> `AOC_GAMESTATE_GENERATIVE` (the P5 conversion of the ch6 begin-play window, the last big
> captured region on the live path — ConversionLedger 127,314b). On PASS: flip the default ON
> (sequencer `GetCommandLineArg(AOC_GAMESTATE_GENERATIVE, true)`) in the same commit + bump the
> stamp r98b. Emitted captured ch6 bits 127,314 → 0.

## What this run actually proves (the one discriminating question)

The r98 generative window is **not** bit-identical to the capture (unlike the ch19 swaps). The
export head (3,473b) and the SNA (388b) ARE bit-identical (offline-proven: the swap test asserts
base64 equality), so the client's guid registration + GameState actor spawn land exactly. But the
ActorRootRepLayout block is **SPARSE**: it carries only `GameTimeScalar=6.0`; the
`NodeIDToClientNodeData` registry, the war-reward maps, the quest cache and the EstateID→Guid map
are **omitted** (they are capture-session world state the no-splice directive forbids).

So the single question this run answers is:

> **Does world entry (BeginPlay → SetActorsInitialized → the whole downstream init chain) depend on
> the GameState window's CONTENT, or only on its clean COMPLETION?**

The r24 evidence (BeginPlay fires on window completion via the catch-up driver `sub_47BB130`) says
completion. If that holds, PASS. If the actor spawns but the world never completes (the BeginPlay
wall returns), the sparse cut is insufficient and we need the anchor run (see Failure rules).

## Prerequisites

1. **Rebuild explicitly, then start the host** (the standing rebuild law — a running host executes
   the code it started with): `dotnet build AOC-ROTP-CS.sln`.
2. Verify the console prints `[HOST] BUILD STAMP: r98 (P5 ch6 GameState join-window generative
   twin ...)` BEFORE logging in. If it does not, STOP — stale host.
3. Start with the gate on:
   ```
   dotnet run --project src/Aoc.Server -- AOC_GAMESTATE_GENERATIVE 1
   ```
   (env var works too). All other gates stay at their defaults. `AOC_SEND_GAMESTATE_CHAIN` stays ON
   (it is the pre-r23 kill-switch; `AOC_GAMESTATE_GENERATIVE 0` = verbatim replay rollback).
4. The sequencer line must then carry the marker:
   `... ch6 GameState window (2 bunches, ...) sent after the spawn route; GAMESTATE WINDOW
   GENERATIVE (r98 sparse walk-chain, 0 captured bits) -> ...`
   The bunch count is now **2** (was 18): the pInit export head + one partial-final.

## What to expect on the wire (so a correct run isn't mistaken for a regression)

- ch6 collapses 18 bunches → **2**: the exports-only partial-initial (3,473b, bOpen+pme) and one
  partial-final carrying the SNA + the 59-bit sparse block (447 bits merged).
- The client `Completed Partial Bunch. Channel: 6 ...` line reports a much **smaller** `NumBits
  Total` (~447 vs the replay's 123,841). That is EXPECTED — the omitted registry is the whole point.
  The window still COMPLETES (the bunch merge is plain bit concatenation; the client logs
  `Channel now fully open` + `SetChannelActor AoCGameStateBP_C` + `Received outdated bunch
  (Channel 6 ...)` retransmits exactly as in baseline).
- The export checksums land identically: `Default__AoCGameStateBP_C has network checksum 21241939`
  (0x1442053) + the PersistentLevel / GameMode registrations — unchanged from the replay (bit-
  identical head).

## Run steps

1. Enter the world with the usual character.
2. **Baseline gameplay checklist** (the r94b/r95b/r97 set): correct character model + nametag,
   stat bar populated (Str 24 / Dex 24 / Con 30 / Int 60 / Wis 36 / Men 30), gear renders,
   movement/locomotion normal, **Quick Wit usable** (the "Ability Not Loaded" path NOT hit),
   day/night advancing at the usual (6x) rate. If you reach the world with these, BeginPlay fired.
3. **Known EXPECTED deltas from the sparse cut (these are NOT failures):**
   - the world map shows **no city/node markers** (the Verra `NodeIDToClientNodeData` registry is
     omitted; the replay baseline showed the genuine session's cities — that was world state we
     must not ship);
   - the global quest cache is empty; PvP / war-reward / siege state ride CDO defaults.
   None of these are required for the spawn→live-bar→Quick-Wit loop. They are candidates for the
   later fidelity pass (seed OUR server's own world state), not conversion blockers.
4. Error profile must equal baseline: no NEW families. Known benign: 6 corrupted-packet/IsError
   pairs (ch3/ch19 storage pInits), the 6 "Corrupt partial bunch BitsLeft" warnings (ch3/ch19),
   the SanityCheckExport warnings for PlayerPawn/BP_AOCHUD, 2 tether + 2 Wwise lines. **Zero
   Mismatch / bIncompatible on Channel 6** specifically.

## Verdict rules

- **PASS** — in-world + the step-2 checklist + ch6 `Completed` (smaller total) + zero ch6
  Mismatch/bIncompatible + no new error family → flip `AOC_GAMESTATE_GENERATIVE` default true
  (commit: "r98b — ch6 GameState window generative, LIVE-PROVEN; window content is completion-
  driven not content-driven; ch6 emitted captured bits → 0").
- **BeginPlay wall returns** (actor spawns per the log but the world never completes / connection
  drops at world entry) → the sparse chain is insufficient. Record the AOC.log tail (the
  `ReceivedNextBunch` / Mismatch / ProcessBunch lines around ch6). Rollback is the default (gate
  off). Step-up: run ONCE with the gate OFF (verbatim replay) **and** `x64_bp_setup_v81b_walk_ordinals.dd64`
  imported, so the ch6 archive (single HDR, `tot=123841`) is bracketed — that LEAF table pins the
  minimal driving content (and the visit-1 AActor-state width, which measures 52b in the pawn
  capture and lands differently here). Re-point the emitter accordingly. The head/SNA are
  bit-identical, so any failure is isolated to the block content, not the spawn.
- **Missing marker in the sequencer line** → the flag did not reach the host (argument/port),
  not an emitter failure.

## After the flip

The ch6 region ships generative (sparse). Next (own kickoffs, per the conversion plan): the ch3
post-init war/name-registry track (105,145b), the ch19 appearance region 29,350b (G3a morph-interior
IDA), the pawn deltas 6,725b, the camera 18b — plus the ch6 FIDELITY pass (seed our own
node/quest/war state) as a separate gameplay milestone, not an emission one.
