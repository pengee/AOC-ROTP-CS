# RUNBOOK — r95 batch: pInit-head live A/B + v81 walk-chain capture (ONE session)

> **Status:** COMPLETED - PASSED (2026-11-15 run: r95 + flag, window Completed 78,235 bits, profile = baseline;
> gate flipped DEFAULT ON in r95b). The v81 half captured framing OK but the walker-internal BPs were broken ->
> **the next capture ask is v81b**: `Debugging/output/v81_README.md` (recipe) + `Debugging/x64_bp_setup_v81b_walk_ordinals.dd64`.
> **Batches:** (A) `AOC_CH19_PINIT_GENERATIVE=1` increment-3a A/B · (B) v81 instrument capture
> (`Debugging/x64_bp_setup_v81_walk_ordinals.dd64`, recipe in `Debugging/output/v81_README.md`).
> Per the grouped-testing process this is the only run needed for both items.

## Prerequisites

1. Rebuild explicitly, then start the host (the standing rebuild law — a running host executes the
   code it started with): `dotnet build AOC-ROTP-CS.sln` (or the usual forced-rebuild batch).
2. Start with the ONE new gate:
   ```
   dotnet run --project src/Aoc.Server -- AOC_CH19_PINIT_GENERATIVE 1
   ```
   (env var `AOC_CH19_PINIT_GENERATIVE=1` works too). All other gates stay at their defaults
   (Stats/Combat/Resource/Root/Alignment = ON since r90b/r94b).
3. Verify the console prints `[HOST] BUILD STAMP: r95 ...` BEFORE logging in. If it does not,
   STOP — stale host.

## Run steps

1. Enter the world with the usual character.
2. Sanity: stat bar populated, gear renders, Quick Wit usable, movement normal — the r94b baseline.
3. Attach x64dbg (admin) to `AOCClient-Win64-Shipping.exe` BEFORE world entry (same timing
   discipline as v80), import `Debugging/x64_bp_setup_v81_walk_ordinals.dd64`
   (10 breakpoints, all log-only, module `aocclient-win64-shipping.exe`), let it run into the
   world. (If attaching is inconvenient for this run, the A/B half is still valuable — say so and
   skip steps 3-5; the v81 capture can move to the next batch.)
4. Press Quick Wit once, play a few seconds, quit the client.
5. Save the x64dbg log (Log tab → right-click → Save all) as `ClientLogs/v81_log.txt`.
6. Copy `AOC.log` and `aoc_spawn_dump.txt` into `ClientLogs/` as usual.

## What I verify from the artifacts

- `AOC.log`: `Completed Partial Bunch ... Channel: 19` at `Total: 78235`; zero
  `bIncompatible`/dependency-queue lines; error profile = baseline (6 corrupted-packet/IsError
  pairs, 2 tether, 2 Wwise, 2 SanityCheckExport `Mismatch`).
- Sequencer marker line contains `PINIT HEAD GENERATIVE (r95 export section)`.
- `python -I Debugging/v81_parse.py ClientLogs/v81_log.txt` → the five proven-block self-checks
  all OK → the four unknown block tables (BaseChar / Ability / OwnerInfo / Appearance) become the
  construction input for increment 3c.

## Verdict rules

- Baseline behavior + clean log → I flip `AOC_CH19_PINIT_GENERATIVE` default ON (r95b), bank
  4,209 captured bits (debt ~291,223 → ~287,014), and the window's remaining captured content is
  BaseChar 3,015 + Ability 14,038 + OwnerInfo 613 + Appearance 796 = 18,462 bits (the v81-fed
  increment 3c/3d).
- Any anomaly → relaunch WITHOUT the flag (byte-identical baseline) and report the symptom; the
  swap is bit-exact offline, so an anomaly would itself be a finding about the remap's assumptions.
