# RUNBOOK — r99: the ch6 GameState engine-head twin (ONE session)

> **Status: COMPLETED — RUN PASSED (2026-11-17).** The world entered FULLY ALIVE (environment, pawn
> mesh, HUD/UI — the r98 failure signature gone); ch6 `Completed ... NumBits Total: 774` exactly as
> predicted, `fully open` + `SetChannelActor AoCGameStateBP_C` + checksum 21241939, zero
> Mismatch/bIncompatible; error profile = baseline + 3 expected `UNodeAudioComponent` lines (the
> omitted node registry's audio side) + 1 PVP-effect line. **The engine-state head was the
> load-bearing content.** `AOC_GAMESTATE_GENERATIVE` FLIPPED DEFAULT ON at r99b (stamp r99b); `0`
> = replay rollback. Details: STATUS round 99b. Original r99 text below (historical).

> One gate, default OFF at build time:
> `AOC_GAMESTATE_GENERATIVE`. The r99 generative window adds the **engine-state head** to the
> walk chain (the r98 live run proved the sparse cut leaves the client inert — STATUS round 98b).
> On PASS: flip the default ON in the sequencer (`GetCommandLineArg(AOC_GAMESTATE_GENERATIVE,
> true)`), commit as r99b, bump the stamp. Emitted captured ch6 bits 127,314 → 0.

## What changed since r98 (all offline-proven; this run only confirms live)

- The ActorRootRepLayout block now emits the chain head at the v81b-anchored WIRE ordinals
  (v81b CNTB idx+1 — NOT the LEAF cmd field, NOT the v78 handles):
  `1` AuthServerID=0 · `8` RemoteRole=1 · `16` Role=4 · `19` GameMode static ref
  `0xF417B1429E1749E1|0|0` (the id our export trio already registers) · `21` begunPlay=1 ·
  `23` ReplicatedWorldTimeSecondsDouble = session uptime (the same clock ClientSetTime's sync
  domain uses) · `28` GameTimeScalar=6.0 · `30` GameTimeNightAccelerationScalar=6.0 · `SIP 0`.
- r98's ordinal bug is fixed (it wrote GameTimeScalar as ordinal 22 — a different property's slot).
- Round-trip proof: `Debugging/p5_ch6_head_roundtrip.py` reproduces the capture head bit-exactly
  through bit 360 with the capture's own values (only the intentional terminator differs).
- Tests: `GameStateCh6GenerativeTests` 7/7 including the capture-anchor oracle. Suite green.

## Run steps

1. **Rebuild, then start the host** (standing rebuild law): `dotnet build AOC-ROTP-CS.sln`.
2. Verify `[HOST] BUILD STAMP: r99 (P5 ch6 GameState generative twin ...)` BEFORE logging in.
   If not — STOP, stale host.
3. Start with the gate on:
   ```
   dotnet run --project src/Aoc.Server -- AOC_GAMESTATE_GENERATIVE 1
   ```
   All other gates at defaults. `AOC_SEND_GAMESTATE_CHAIN` stays ON.
4. The sequencer marker must read:
   `... ch6 GameState window (2 bunches, ...) sent after the spawn route; GAMESTATE WINDOW
   GENERATIVE (r99 engine-head walk chain, 0 captured bits) -> ...`
5. Enter the world. **The r98 failure signature must be GONE**: environment loads, the pawn has
   its real mesh (not just a nametag), HUD + UI alive, stat bar populated (Str 24 / Dex 24 /
   Con 30 / Int 60 / Wis 36 / Men 30), Quick Wit usable, day/night at the 6x rate.
6. Expected deltas vs replay (NOT failures): no city/node markers on the world map, empty quest
   cache, PvP/war/siege state at CDO defaults (the containers are still omitted — the sparse
   decision). The two r98 PVP-effect log lines (`Failed to find effect record ... PVP opt-in
   protection` / `GetInjectedUIEffects(): ... PVP force flag`) may persist — GlobalPvpState is
   still unemitted; they are not world-entry blockers.
7. Log checks: ch6 `Completed Partial Bunch ... NumBits Total: 774` (was 447 in r98 — the head
   grew the final bunch by 327 bits; anything else = a framing change, investigate).
   Zero Mismatch / bIncompatible on Channel 6. Error profile otherwise = baseline.

## Verdict rules

- **PASS** — world alive per step 5 → flip the default ON (r99b), STATUS round 99b, ledger note,
  memory, then the fidelity-pass backlog (own kickoff: seed OUR node/quest/war state).
- **PARTIAL** (world loads but a specific r98 symptom remains, e.g. UI or a specific system) →
  gate OFF (rollback), record the AOC.log tail, and bisect on the anchor table: the next omitted
  regions in order are the CombatSettings interior (wire ords 32/33+, capture region bits
  368..1089 in the chain) and the GlobalPvpState-style scalars — each an increment behind the
  same gate, never a blob re-ship.
- **FULL FAIL** (BeginPlay wall returns) → gate OFF; capture the v81b anchor run WITH the gate ON
  (import `x64_bp_setup_v81b_walk_ordinals.dd64` on a session running the generative twin) so the
  client's read sequence over OUR chain is bracketed directly — the reader-side diff vs the
  capture table localizes the rejection precisely.
