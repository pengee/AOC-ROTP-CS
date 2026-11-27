# RUNBOOK — batch r107p: the BCI name chain on the ch3 spawn route (the stale-paint fix)

**Why (one paragraph):** the r107n/r107o x64dbg traces (see
`docs/RUNBOOK-trace-r107n-nameplate.md` RESULT blocks) root-caused the 'Player' nametag as a
**stale paint**: the nameplate component binds from the BaseCharacterInfo record at
actor-creation moments — both observed paints happen BEFORE our ch19 wrapper delivers the name
(19:54:33.965 vs 19:54:34.351) — and nothing ever repaints. r107p rides `CharacterName` inside
the ch3 spawn-route BaseCharacterInfo content block (sparse visit-8 walk chain, the r105b
live-proven Ch19Wrapper block-1 law form), so the record holds the name ~4 s before the bind
paints. `PawnV3BlockGenerator.WriteBciNameBlock`; pinned offline by `PawnV3BciNameChainTests`.

**This is a DEFAULT-ON change** (the r105 flip-policy exception: the baseline it replaces is the
broken state we just diagnosed, so an OFF run adds no information — the kill-switch exists for
regressions only).

## Run (server + client, ~2 min)

1. Rebuild + restart per the stale-host law:
   `dotnet build AOC-ROTP-CS.sln`, fresh console (`set` shows NO `AOC_*`), `StartServer.bat`.
2. **Stamp check (mandatory):** the console must print
   `[HOST] BUILD STAMP: r107p ...` — anything else = stale host, rebuild again.
3. Launcher → login → play **boonthug**. In the server console expect, during world load, the
   new line:
   `[Sequencer] >> BCI name chain ON: the ch3 pawn open writes CharacterName='boonthug' into BaseCharacterInfo (visit 8) - the r107p stale-paint fix`
4. **THE VERDICT LINE: the 3D nametag above your pawn at world entry — 'boonthug' or 'Player'?**
   No x64dbg needed for the verdict.
5. Stay ~60 s (the r105 checklist): live stat bar, action bar present, Quick Wit castable, no
   new error families in `AOC.log` (the known BitsLeft=545 residual + benign 'outdated bunch'
   retransmits are baseline). Save `AOC.log` into `ClientLogs/` either way.

## Interpretation

- **Tag 'boonthug' + no new errors → PASS.** The ch3 write landed before the bind. Close-out:
  STATUS rounds r107g-r107p + the trace saga, memory law updates, probe cleanup. The ch19
  wrapper's duplicate name write stays (same value, proven harmless — it is what finally
  populated the record in the traces).
- **Tag 'Player', no spawn errors** → the chain is consumed but the paint order differs from
  the trace model (e.g. the bind happens DURING the SNA export processing, before block 3's
  write in the same bunch). Next step = one r107o-style traced run (import
  `Debugging/x64_bp_setup_r107o_nameplate2.dd64`): the BIND/WPUSH `len=` at the two binds tells
  us exactly where the ch3 write lands vs the paint.
- **Connection lost / spawn-window errors (BunchIsError, desync families)** → the enlarged BCI
  block desynced the ch3 route. `set AOC_BCI_NAME=0` (restore baseline), report the log tail;
  the fix design gets re-scoped to the ch19-only repaint problem.

## Rollback

`set AOC_BCI_NAME=0` (or `AOC_BCI_NAME 0` on the server command line) restores the byte-identical
pre-r107p stream (pinned by `PawnV3BciNameChainTests.GateOff_Restores_Legacy_ZeroInterior_Stream`).
