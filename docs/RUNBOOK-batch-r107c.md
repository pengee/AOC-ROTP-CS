# RUNBOOK — batch r107c/r107d: the player_session_state cache A/B (self nametag)

> **SUPERSEDED 2026-11-25 by docs/RUNBOOK-batch-r107f.md** (kept for the r107c/d/e retrospective).

**Goal:** test the LAST surviving self-name-source theory. Evidence chain so far:
- genuine capture: character name in ZERO game-wire encodings (H2, r107 trace);
- genuine launcher/tether/ICS-auth decompile: NO display-name field anywhere — the login
  handoff cannot seed it;
- UE4SS A/B: replicated `PS.PlayerNamePrivate='boonthug'` LANDS ord-28 yet the local tag stays
  'Player' (`PInfo.CharacterName='boonthug'`, `NameplateComponent.DefaultName=''`) — the local
  nameplate reads NEITHER replicated field; IDA shows `UNameplateComponent::SetOwningPlayersName`
  with a <=20-retry schedule ("failed after max retries" path) = an ASYNC wait that fails on us;
- remaining store: the client's XClient session cache — `SessionReply.player_session_state`
  (PlayerSessionState proto: id+name+world mini-records). Our emitter corrupted it
  (`Encoding.UTF8.GetString(bytes)` -> U+FFFD mojibake). The genuine format was never captured,
  so run A = RAW bytes, run B = BASE64, value delivered in BOTH the `tags` and `data_map` homes.

**r107c RETROSPECTIVE (both runs, 2026-11-25): WIRING BUG FOUND.** The r107c gate armed only
the XClient surface, and no armed line ever fired — the client's SessionOpen evidently lands on
a DIFFERENT surface (we had never verified which of Auth/Launcher/XClient answers it; Auth and
Launcher replied with bare echoes, ignoring the gate). Also the construction-time env read
printed `off` while the host echo printed the assigned value. r107d fixes BOTH: the gate
resolves at CALL time and ALL THREE surfaces arm (shared `SessionStateGate`), and EVERY
SessionRequest now prints a per-surface receipt line.

**Judge = the 3D tag over your own pawn** (third-person / look at it): PASS = `boonthug`.
The probe (v7, installed) auto-dumps 3x and the UE4SS log + AOC.log I read myself afterward.

## Run A — raw bytes (r107e build)

1. Fresh console; `set` shows NOTHING matching `AOC_*` (leftover-env law). Keep
   `AOC_PS_NAME` UNSET (settled inert — keep the game wire at baseline).
2. EITHER spelling works since r107e (the r107d runs never armed exactly here: the gate read
   env only while the launch fed the value as app args):
   - `set AOC_SESSION_STATE=raw` then `StartServer.bat`, or
   - `StartServer.bat AOC_SESSION_STATE raw`
3. Before judging, verify host lines:
   - `[HOST] BUILD STAMP: r107e ...`
   - at client login, at least ONE per-surface receipt WITH the mode echoed:
     [ICS/Auth] << SessionRequest type=Open mode=raw (or the Launcher/XClient variant — WHICH
     one fires is itself a result; tell me which you see; mode MUST read raw or the gate
     didn't take)
   - and an armed line on the same surface(s): [ICS/...] >> AOC_SESSION_STATE armed (raw):
     player_session_state = <N> raw bytes into tags+data_map (<K> mini-record(s) from provider)
4. `StartClient.bat` → login → play boonthug → enter world → **read the tag**.
5. If PASS: stay ~60 s (one ability press, move), quit normally. Done — tell me the verdict +
   which surface armed.
6. If FAIL (tag still 'Player'): quit normally, do Run B below.

## Run B — base64 (only if Run A failed)

1. Same console hygiene; `set AOC_SESSION_STATE=b64` or `StartServer.bat AOC_SESSION_STATE b64`;
   restart host.
2. Verify stamp + the SAME surface receipt (`mode=b64`) + armed lines (now `(b64)`), then
   client → world → tag.
3. Quit normally either way.

## Afterward (both runs)

Tell me the tag verdict for each run + which ICS/[surface] surfaces printed. I read:
- ue4ss/Game/UE4SS.log (the R107 v7 dumps: the widget `CharNameText.Text` values — which
  object holds 'Player' locally vs the NPCs' correct names),
- ClientLogs/AOC.log (any gRPC/ICS parse errors or SetOwningPlayersName lines),
- host console tail.

Outcomes:
- **A or B flips the tag** → the cache theory is PROVEN → I pin the format + the surface,
  reduce the homes if trivial, flip default ON, r107e close-out (STATUS/ledger/memory/AGENTS).
- **Receipt lines NEVER appear in any armed run** (none of the three ICS surface receipts print)
  → the client never sends SessionRequest(Open) at all → cache theory CLOSED by construction;
  the v7 widget dumps drive the next step (text-holder identity decides write-timing vs
  missing-state-surface).
- **Both fail (receipts present, tag unchanged)** → cache theory CLOSED; the v7 widget dumps
  tell apart "write timing / late refresh" vs "missing state surface" — each has a different
  lever, and the dumps tell them apart.

## Probe note (v7)

R107TagProbe is at GameFiles/Game/AOC/Binaries/Win64/ue4ss/Mods/R107TagProbe/ — pure built-in
FProperty reads, ZERO custom registrations (no crash-law surface), auto-dumps at world ticks
3/4/8 + F9 + console `r107_dump`. It reads: GameModeBase via ForEachUObject,
NP -> CharacterNameplate/CombatNameplate -> CharNameText -> Text (local + every
WBP_NamePlateWidget_C instance), the whole CharacterInfo family, PS baseline, and a GameInstance
name-field shotgun.
