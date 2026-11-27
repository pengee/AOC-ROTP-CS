# RUNBOOK — batch r107 A/B: the PS-open PlayerNamePrivate write (nametag)

**Goal (one run):** live-test `AOC_PS_NAME` — the introduced `[1][1]` PS-open root-chain entry
writing `PlayerNamePrivate = <character name>` at walk visit ordinal **28** (default) + the wB
chain's PC→PlayerState ref entry (visit 19). The UE4SS v6c probe (2026-11-24) settled the
mechanism: the 3D tag consumes the PlayerState-side name; live session showed
`PS.PlayerNamePrivate=''` while `PInfo.CharacterName='boonthug'` — tag fell back to the
client-local `'player'`. This run should make the tag read **`boonthug`**.

## Steps (user)

1. Fresh console; `set` shows NOTHING matching `AOC_*` / `SPAWN_REPLAY` (leftover-env law).
2. Arm the writer + start the host:

   ```bat
   set AOC_PS_NAME=1
   StartServer.bat
   ```

   Verify BOTH host lines before logging in:
   - `[HOST] BUILD STAMP: r107 ...`
   - `[Sequencer] >> AOC_PS_NAME armed: PS open rides a [1][1] root chain writing PlayerNamePrivate='<name>' at visit ordinal 28 + wB chain carries the PC->PlayerState ref entry (visit 19)`

3. `StartClient.bat` → login → play the boonthug row → enter world.
4. **Judge the 3D nametag over the pawn** (first-person: look down/at HUD target, or third-person
   camera). PASS = it shows the character name (`boonthug`), NOT `player`.
5. Stay ~60 s (movement, one ability press), quit normally.
6. Tell me the tag verdict — I read ue4ss/Game/UE4SS.log (optional F9 probe re-run still works
   and would print `PS#1.PlayerNamePrivate = str='boonthug'`) + `%LOCALAPPDATA%\AOC\Saved\Logs\AOC.log` + host console tail myself.

## PASS → r107b

Flip the default ON (`NativeConnectSequencer`: `PsNameWrite` default true, env `AOC_PS_NAME=0`
becomes the kill-switch), rerun the suite, STATUS rounds 107/107b + ledger + memory + AGENTS.

## FAIL ladder

- **Connection drop / bunch error right at PS open** (LogRep/`BunchIsError` in AOC.log):
  ordinal 28 wrong for the client's walk of THIS PS class → rerun with
  `set AOC_PS_NAME_ORD=29`, then `27`, then `23`/`24` (runbook-era candidates). The client's
  LogRep line names the failing read position (r39 lever).
- **Tag still shows `player`, session healthy otherwise:** write landed but the tag caches PS
  name from actor-open time without OnRep refresh (PlayerNamePrivate has OnRep_PlayerName — a
  late write after `bAreActorsInitialized` should fire it; if not, try
  `set AOC_PS_NAME_ORD=28` + move the write EARLIER — bank for a follow-up increment).
- **UE4SS as the arbiter either way:** F9 in-world prints the PS field — it separates
  "value never arrived" (str='') from "arrived but tag ignores it" (str='boonthug', tag wrong).
