# RUNBOOK — batch r106 (G5 CLOSED: confirm the rollback-deleted default path)

**What changed:** the entire G5 deletion program (STATUS round 106 + PLAN section G5 CLOSED). NO emission
logic changed: every deleted branch was the gate-OFF replay; the live path runs the same generative
writers it ran at r105b. What DID change: the sequencer call sites, the marker prints, 25 dead
command-line gates, the login cluster (h69 deleted - it was already OFF by default), and the ch77
ability trigger (its dead replay is gone).

**Build + stamp:**

```
dotnet build AOC-ROTP-CS.sln
dotnet run --project src/Aoc.Server
```

The first lines must include: `[HOST] BUILD STAMP: r106 (G5 - ...)`. A different stamp = stale host -
STOP and rebuild (the stale-host law).

**Run:** NO environment variables, NO command-line flags. Launcher -> login -> select your character
-> enter the world, exactly as the r105b run.

**PASS = the r105 checklist, all of it:**
1. World entered and STAYS; model correct; stat bar live; action bar populated; Quick Wit castable.
2. `ClientLogs/AOC.log` (save it next to `aoc_spawn_dump.txt`):
   - ch19 `Completed` at 29,638b (region) + the component window at 78,235b; storage windows
     13,338 / 15,652 / 18,694; the ch3 login cluster + every actor-open final at their law lengths
     (config windows 1,315 / 4,638; ch6 GameState Completed).
   - ZERO new error families vs the r105b baseline (known residuals: corrupted-packet retransmit
     early seqs, NodeAudio x4, PVP opt-in x1, tether reply_* x2). Specifically watch for ANY
     `ReceiveProperties` / `BunchIsError` / `ReadContentBlockPayload FAILED` / `ConnectionLost` line.
3. Console: the sequencer markers now print `GENERATIVE ... G5 unconditional` /
   `ch19 region-955 wrapper emitted GENERATIVE end-to-end` - no `spliced`/`captured replay`
   markers exist anymore.

**FAIL handling:** the only plausible r106 regressions are wiring bugs (a chSeq seed slip after the
marker changes, a bunch dropped by a rewritten emitter). Capture AOC.log + the console, note the
first failing channel/seq; the replay rollback does NOT exist - fix forward (the ratchet stays at 0).

**Verdict protocol:** PASS -> the r106 baseline is confirmed. Known cosmetic (pre-existing, NOT
r106): the 3D pawn nametag shows 'player' (banked r107).
