# RUNBOOK — batch r107f: the ACTIVE character id in the session-state cache (self nametag)

**Supersedes RUNBOOK-batch-r107c.md** (that file documents the r107c/d/e retrospective — read it
for history, follow THIS one for the run).

> **RUN A DONE 2026-11-25 (stamp r107f, raw, armed active id
> `'f4d10da77bae86df9ad09c6985761e90' world 'aoc-emu-uswest0-local'`): tag STILL 'Player' →
> the session-state CACHE THEORY is CLOSED** (empty AND active ids delivered, both ignored).
> v8 delivered: the local pawn's own `PlayerInfo(BaseCharacterInfo).CharacterName = 'boonthug'`
> tick-time, yet ZERO non-empty FText readings in 1378 dump entries while 'Player' is visibly
> on screen — either the FText read path lies or the visible text lives outside the named
> properties. **Run B below (client-only, probe v9) hunts the literal.**

## Run E — client-only v14 EARLY DefaultName (no server change)

**v13 verdict (2026-11-26): the property-WRITE plane WORKS** (12/12 PROPSET `ok=true`,
readback held 2.5 min — the last untested fork capability, now proven) **but the tag slots are
not consumed**: a property write runs no native refresh (`npupd`/`force`/NP-`SetText` stayed 0),
and IDA says the tag consumes neither: the bind chain (`sub_653B950`) takes `record+0x130` unless
len<=1, then the component fallback FString `comp+0x718`; `pawn.CharacterName @0x13A8` and
`gi.CharacterName` are not in the chain at all. The producer dig is otherwise COMPLETE: the ONLY
local-player name feed is `APlayerCharacter::LoadCharacter` (name from `FLoadedCharacterData+5480`)
— called ONLY from `AAoCGameModeBase::AoCSpawnDefaultPawnAtTransform` (AUTHORITY side); the NPC
analogue writes from population-record data (`ANPCCharacter::ApplyPopulationRecordData`), and the
`"Player_%d"(rand 1..999)` fallback (`sub_6C346C0`, a UFunction) runs client-side ONLY when the
controller's login-record ptr `PC+0x1F08` is null or its flag byte +411 is clear. Every native
writer is authority-or-NPC — so the genuine client feed is either an init copy of `DefaultName`
into the fallback buffer, or the Blueprint layer.
**v14 tests the first hypothesis**: `NotifyOnNewObject` on `UNameplateComponent` writes
`DefaultName='boonthug'` at CONSTRUCT time (before `CreateWidget`+bind) for PlayerPawn components
only; `NOTIFY NP-COMP ... write/readback` lines + `notify npc=` counter prove it landed pre-bind.
PASS (tag = boonthug) => the bind-time fallback is DefaultName-fed; fix = a tiny sanctioned mod.
FAIL => probe plane exhausted (all writes land, nothing consumed pre-bind) => **Run F = x64dbg
instrument** on `sub_6B5F430` + `sub_653B950` + `sub_65455B0` (callstacks + values, v81d precedent).
ALSO REPORTED WITH THIS RUN: the EXACT tag text — 'Player' vs 'Player_<digits>' discriminates
whether the `%d` fallback ran (record written) or the record stayed empty.
Protocol unchanged: fresh console, no `AOC_*`, plain `StartServer.bat`, stamp `r107f` (no rebuild
owed); client → boonthug → world → stay ~60 s (bind happens in the first seconds) → judge tag → quit.

---
## Run D — client-only v13 PROPERTY-WRITE BATTERY (no server change; THE FIX ATTEMPT)

**Chain of verdicts.** v11 census (DECISIVE): hooks 7/7 at load; CI `OnRep_CharacterName` fired LOCAL
once (+4.6 s); `SetCharacterName`/npupd/`ForceUpdate`/NP-`SetText` ALL ZERO for 150 s; every non-CI slot
empty (`pc=<none>`). IDA decoded the full consumer chain: the nameplate binds to a C++-only per-pawn
**name record** (`*(pawn+0x7C8)`); its display FString `record+0x130` is what the game's reflected
Get/SetCharacterName read/write (copy + bump two rev counters — LOCAL ONLY); init takes
`record+0x130` else component fallback → **'Player' is the empty fallback** (`"Player_%d"` literal in
`sub_6C346C0`, which KEEPS a non-empty record — the producer must fill BEFORE bind).
**v12 verdict (2026-11-26): the fork's UFunction-CALL plane is DEAD** — every Lua call of the reflected
functions returned "attempt to call a Trivial", and the one call that reported ok (`UpdateNameplateType`)
never reached its own hook (HOOKSUM npupd stayed 0) = silent no-op. **v13 therefore tests the last
untested plane: PROPERTY WRITES** — writing `gi.CharacterName` / `pawn.CharacterName @0x13A8` /
`np.DefaultName @0x748` via `obj.Prop = value`, each with ok + READBACK logged (`PROPSET ...` lines).
Battery runs: mod-load menu era (GI exists pre-login), world ticks 1/3/8/14, and F8 / console
`r107_fix` manually. The poller line now prints `dn=[np.DefaultName]`; dump prints fix-count. Hooks +
census kept — HOOKSUM decides whether any write triggers the native refresh chain. Still ZERO calls,
ZERO custom registrations.
Protocol: same hygiene (fresh console, no `AOC_*`, plain `StartServer.bat`, verify stamp `r107f` —
no rebuild owed, the server binary is unchanged); client → boonthug → world → **stay >= 2.5 min →
JUDGE THE 3D TAG** (expect any flip right after an auto# round; you may press F8 a couple of times and
watch) → quit → ping me. PASS = tag shows **boonthug**. The `PROPSET` lines decide everything:
readback shows the name = the write plane WORKS (then feed-timing/which-slot is the remaining lever);
`ok=false` or readback empty = property writes are dead too → the probe plane is exhausted and the
next lever is x64dbg runtime or the remaining C++ setter-caller dig.

---
## Run C — client-only v11 NAME-SLOT CENSUS + LOAD-TIME HOOKS (no server change) — DONE, see Run D header

**v10 result (2026-11-25): hook plane proven working (5/7 registered, SetText caught calls) but
ZERO events on the local nameplate for the whole window** - the construct write (if BP-driven)
beat the world-tick-1 registration. IDA then found the fuller name topology the probes never
read: `AAoCPlayerController` has a replicated `CharacterName` (reflection-tables only - not in
the SDK body), `ABaseCharacter.CharacterName @0x13A8` (NOT-net) with a **BP-callable
`SetCharacterName(FString)` UFunction**, `UAoCGameInstance.CharacterName @0x12D8` (read EMPTY by
v7), alongside the CI name (always 'boonthug') and the (empty) PS name. Theory: the nameplate
composes from a NON-CI slot; ours never gets filled client-locally; 'Player' is the literal
fallback. v11 reads ALL five slots every 2 s (plain FStrings = trustworthy), hooks
`BaseCharacter:SetCharacterName` (FString param = READABLE) + OnRep + SetText + NP refresh
**at mod load** (menu era -> construct-time calls caught), and stamps
`NotifyOnNewObject` creation times for the pawn CI and the nameplate WBP.
Protocol unchanged: enter world, **stay >= 2.5 minutes** (poller = 150 s), quit; I read the logs.

---
### (v10 archive) Run B — client-only v10 HOOK BATTERY (no server change; superseded by Run C)

**v9 result (2026-11-25): the read-plane hunt was inconclusive by FORK LIMITS** - no
`UKismetTextLibrary` Lua global, `ChildWidgets` tree walk returned 1 node, and the global scan
read ZERO non-empty Text across 1,821 AoCCommonTextBlock + 2,666 TextBlock + 84 RichTextBlock
instances while the HUD visibly renders text - the property-read plane cannot arbitrate. It DID
re-confirm: the local pawn's `PlayerInfo.CharacterName='boonthug'` for the full ~120 s poller
window. v10 therefore observes the WRITES via `RegisterHook` (path strings, no custom offsets -
no crash-law surface): OnRep_CharacterName (CharacterInfo/PlayerInfo/NpcInfo), NameplateComponent
UpdateNameplateType + ForceUpdate, UMG.TextBlock:SetText (FText) and UMG.RichTextBlock:SetText
(FString param = the sound-read CONTROL for my whole stack). Every dump prints HOOKSUM counters.
Protocol identical to below: enter world, **stay >= 2 minutes**, quit normally; I read the logs.
Expected discriminators: does OnRep fire LOCAL at all (replication delivers the CI name), does
the local NP's refresh chain ever run, what values cross SetText, and whether the FString hook
prints real text (read-path sanity).

---
### (v9 archive) Run B — client-only v9 TEXT HUNT (no server change)

1. The r107f host from Run A can keep running (any mode; the game wire is at baseline either
   way). Fresh client launch as usual.
2. Enter world on boonthug, then **STAY AT LEAST 2 MINUTES** (the v9 poller runs ~120 s and
   this is the measurement — quitting early cost Run A the whole poller window). Walk a few
   steps, look at the tag, wait. Quit normally.
3. Nothing else to report — I read:
   - the SELFTEST/`HITPATH` lines: `Conv_TextToString` (engine code path) vs the UE4SS wrapper
     `ToString()` on the SAME FText — this declares the measurement sound or broken;
   - the `TREE` walk of the local nameplate widget: every node + both text read paths; a
     `<<< LITERAL-PLAYER-HOLDER` line names the exact object showing 'Player';
   - the `SCAN` lines: every non-empty TextBlock/AoCCommonTextBlock/RichTextBlock in the game
     with its owner path (HUD labels also sanity-prove the read path);
   - `POLL` change lines (2 s cadence): the write timing of the visible name.

**What r107e PROVED (run of 2026-11-25, raw mode):**
- the client's session surface is **XClient**, and the RAW protobuf form parses natively:
  client log `XClient_AsyncSessionReplySink, ::ics_xclient::PlayerSessionState::ParseFromString
  success` — no base64 needed (Run B b64 is RETIRED);
- the client STORES the cache: `XClient_SessionReplyCallback ... CharacterMiniRecordCount:4`;
- BUT the same log line shows `CharacterId:"", WorldId:""` — the ACTIVE character fields
  (proto fields 1/2) rode empty. If the client-local name resolution keys the cached roster by
  the active id, empty id = lookup miss = the 'Player' default survives.
- H2 stands (re-verified against the full trace verdict): the genuine name is in ZERO game-wire
  encodings — client-local resolution from this cache is the only surviving source, so this
  field is the last lever on the theory.

**r107f change:** the ARMED payload (gate on) now stamps `character_id`/`world_id` from the
most-recently-played character (LastPlayedMs law; on your store that is boonthug). The OFF-mode
payload stays byte-identical to baseline. New builder `BuildArmedPlayerSessionState`; all three
surfaces use it. Probe is v8 (see the probe note).

## Run A — armed raw WITH the active id

1. Fresh console; `set` shows NOTHING matching `AOC_*` (leftover-env law). Keep `AOC_PS_NAME`
   UNSET.
2. `set AOC_SESSION_STATE=raw` + `StartServer.bat` (or `StartServer.bat AOC_SESSION_STATE raw` —
   either spelling works since r107e).
3. Before judging, verify host lines:
   - `[HOST] BUILD STAMP: r107f ...`
   - `[ICS/XClient] << SessionRequest type=Open mode=raw`
   - the armed line now carries the stamp — it MUST show the active id + world:
     `[ICS/XClient] >> AOC_SESSION_STATE armed (raw): player_session_state = N bytes into
     tags+data_map (active id '<32-hex-id>' world 'aoc-emu-uswest0-local')`
     If it prints `(active id '' world '')` the store has no played character (the cache is only
     delivered at login, so a same-session bounce back to select does NOT help) — tell me; the
     fix is one full playthrough to stamp the store, then restart host + client and run again.
4. `StartClient.bat` → login → play boonthug → enter world → **read the 3D tag over your pawn**.
   Stay ~2 minutes in world (the v8 poller records every name change for ~120 s — do NOT quit
   early; walk a few steps).
5. Quit normally. Report the verdict (boonthug vs 'Player').

No Run B: raw is proven-parseable; if the stamped id doesn't fix it the theory is CLOSED (both
id states have then been delivered: empty AND active).

## Outcomes

- **Tag = `boonthug`** → cache theory PROVEN: format = raw protobuf bytes, surface = XClient,
  key = active character_id. Then: reduce the homes (tags vs data_map) if trivial, flip the
  default ON, r107 close-out (STATUS rounds r107c-f, ledger note, memory, AGENTS).
- **Tag still 'Player' with `active id '<real-id>'` on the armed line** → cache theory CLOSED
  (empty and stamped ids both delivered, both ignored). The v8 dumps then decide the next lever:
  - SELFTEST lines: does FText property reading work at all (the CDO '[GTAG] Char. Name Here'
    read) — if broken, earlier '' readings were artifacts and the widget-text question reopens;
  - `[LOCAL] pawn CI address` cross-checked against the CI# family: which CharacterInfo the
    local pawn binds (one of the four 'Player' ones? the 'boonthug' one?);
  - `POLL n: ci=... widget=...` changes: exact write timing of the visible name.
  Each answer maps to a different lever (CI property write on the pawn's channel vs widget
  refresh timing vs the parked IDA OnRep chain).

## Probe note (v8)

R107TagProbe at GameFiles/Game/AOC/Binaries/Win64/ue4ss/Mods/R107TagProbe/ — pure built-in
FProperty reads, ZERO custom registrations (no crash-law surface). v8 adds: the FText
self-test against the widget CDO, `pawn.CharacterInformationComponent.CharacterName` (the
property the tag provably consumes — Net+RepNotify per SDK), CI class/outer-chain with failure
text, and a 2 s change-poller (~120 s) on the local pawn CI name + local CharNameText text.
Auto-dumps still at world ticks 3/4/8 + F9 + console `r107_dump`.
