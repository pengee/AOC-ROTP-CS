# BodySync — client-side pawn-body fixer (v1.1.0, 2026-12-21)

> **v1.1.0 = the r146 redesign.** v1.0.0 met reality twice (attempt 2: LIVE-config trap; attempt 3:
> deterministic AV one worker-tick in — `Debugging/bodysync_gt_av_r146.md`). The law that came out of
> it: **UE4SS Lua must never do object work on the game thread on this fork; the LIVE ini must run
> `HookEngineTick = 0`.** The entire state machine now runs on the one proven-survivable thread (the
> async Lua thread, Ord4-pattern), the unproven `GetWorld`/`GameplayStatics` ScriptCalls are banned,
> and `RegisterCustomProperty` — the only still-unproven call — is checkpointed line-by-line.
> Everything below describes v1.1.0; the physics (§1) is unchanged from v1.0.0.

UE4SS Lua mod for `AOCClient.exe` (UE 5.6, fork build). Makes a non-Kaelar character render its
correct **race/sex body** by writing the two client-local *mirror* bytes the game's own appearance
resolver reads, then letting the resolver re-run. Uses **only data the emulated server already
replicates** (`AOC_BCI_IDENTITY`, r139/r140) — zero new server-side wire work.

This folder (`AOC-ROTP-CS/ClientMods/BodySync/`) is the mod's home in the repo. The game install is
**never written by this repo** — installation is a copy step the human runs (see Install).

---

## 1. What/why — the r131 closure and this mod's charter

The server-side program closed the body problem as **impossible from emitted data**
(`Debugging/ord4_reader_runbook.md`, "r131 RUN VERDICT - FAIL -> CLOSED", lines ~1192–1242):

> "WORLD BODIES ARE UNREACHABLE FROM SERVER-EMITTED DATA ON THIS BUILD. Remaining paths are OUT OF
> PROGRAM SCOPE: client-side memory modding, or a netmode where the gate passes…"
> "Pivot (accepted reality): ship non-Bard characters with correct IDENTITY + GAMEPLAY … riding the
> KaeM body."

That closure stands. **This mod is the documented complement** — the "client-side" path, human-
approved as its own scope. The labels/gear/bar already work (r139 class-display law, RERUN-B5 PASS);
only the 3D body is still KaeM on a pure client. This mod fixes exactly that, client-side.

### Why the server cannot do it (gate law, r129b §3 — trace-proven)

* `SetRace`/`SetGender` → mirror write → repaint → rebuild are **server-family-only** (gate
  `sub_56F0EC0`; net-mode classifier `sub_3B847B0`: {1,2}=server, 3=pure client). On our client the
  setters are called from the init sync and **rejected** — mirror stays 0/0 (r129b §2: `SETR val=2
  mirror=0` fired, REPAINT=0 hits).
* The mirror bytes are **not replicated and not reflected** (r130: "Mirror @0x782/783 are NOT
  UPROPERTYs … no wire handle exists") — so there is *nothing* to emit on the wire.
* Every shipped SAII row's cell0 resolves to the KaeM record (r131 boots 1–2, empirical). Row-swap
  lever dead.

### Why a client mod can do it

The only client-legal resolver is
`UBaseModularAppearanceComponent::AsyncInitSharedAppearanceInfo` (IDA `sub_5FFECF0`, self-named;
runbook "THE ASYNCINIT LAW", r130 ~lines 1082–1096). At (re-)init it runs:

```
FindRow(SharedAppearanceInfo, comp+SAII)          <- replicated ord-4 value; ours = row1 0x5429E4D51CE60000
  -> row's RaceGenderAppearanceMap (0x61AF485F)   <- the race-neutral 16-slot table (r130 join)
  -> sub_61D8260(map, out, GENDER = comp+0x782,   <- THE MIRROR READS HERE, every AsyncInit run
                            RACE  = comp+0x783)
  -> sub_5FFE8A0(comp) applies mesh/skeleton/silhouette/customization
```

Mirror 0/0 → cell0 → KaeM = **the bug**. A client mod writing `+0x782`/`+0x783` bypasses the
server-family gate legitimately (the gate guards the *setters*, not memory), and the game's own
resolver does all the real work — no assets, no tables, no wire changes.

### The cell model (fixed switch, fully decoded — r130 "SELECTOR + CHAIN FULLY CRACKED")

`sub_61D8260(map, out, gender a3, race a4)` picks an OWORD **pair** per combo; cell index =
`(pair-67)/2`. Runtime-validated **3/3** (r130 R1/R2: previews for KaeM/VekF/RenM matched the
positional model exactly).

| race value | `ECharacterRace` (SDK structs :764) | pair g=0 | pair g=1 | cell g=0 | cell g=1 |
|---|---|---|---|---|---|
| 0 | Kaelar *(default branch)* | 67 | 69 | **c0 KaeM ✓oracle** | c1 KaeF |
| 1 | Vaelune | 71 | 73 | c2 VaeM | c3 VaeF |
| 2 | Vek | 87 | 89 | c10 VekM | **c11 VekF ✓oracle** |
| 3 | Renkai | 83 | 85 | **c8 RenM ✓oracle** | c9 RenF ← *first-boot target* |
| 4 | Empyrean | 91 | 93 | c12 EmpM | c13 EmpF |
| 5 | Pyrai | 95 | 97 | c14 PyM | c15 PyF |
| 6 | Dunir | 75 | 77 | c4 DunM | c5 DunF |
| 7 | Nikua | 79 | 81 | c6 NikM | c7 NikF |
| 8 | Tulnar | 99 | 101 | c16 TulM | c17 TulF |

✓oracle = name-oracle records (r130 R2): `0x62598D32567E=KaeM`, `0x62BB12A256C1=VekF`,
`0x62B1A23E5698=RenM`. Other cell *names* are derived (UNVERIFIED — first boot extends the oracle).

**No off-by-one between wire and selector:** the BCI identity wire carries `ECharacterRace`/
`ECharacterGender` values (r132 audit A1: TESTVEKMAGE writes 2/1; r139 RERUN-B5: Renkai female
writes 3/1), the sync setters copy those values into the mirror unchanged (r129b `SETR val=2`), and
the r130 runtime validation used the same numbering (mirror (g1,r2)→VekF, (g0,r3)→RenM). The
selector's "default" branch is race 0 = Kaelar, which is *why* the frozen mirror renders KaeM.
(Off-by-one vigilance is warranted — three pathologies were caught in this dig — but this mapping is
runtime-proven, not inferred. The falsifier: boot a forced race and check the body/label pair, §7.)

### Re-trigger physics (what actually makes the write show up)

* AsyncInit re-fires **naturally ~3x per session** (r130 R3: "re-init hook IS available").
  The mirror is sticky state, so *any* re-init after our write applies it. **v1 relies on this.**
* The rebuild path (`sub_5FF9160`, vtbl+1384) is server-only and cannot reach the selector on a
  client (r129b §6, SLOT 0 hits). Not a client option.
* The client re-apply path `sub_65C6B20` is gated by `comp+0x83C` (r129b §4: on our pawns it is 0,
  factory/server-only writer). **v3 experiment only** — see VERSIONS.md.
* v1's explicit lever (manual, console): `comp:OnRep_SharedAppearanceInfo()` — a **reflected**
  UFunction (`SDK/GameSystemsPlugin_classes.hpp:17764`). Under the r146 fork law a Lua→UFunction call
  is exactly the ScriptCall class that died on the GT; whether a Lua-*thread* ProcessEvent call is
  survivable is **untested**, so v1.1 ships it hard-gated (`CONFIG.ALLOW_RETRIGGER_CONSOLE=false`;
  the console `retrigger` subcommand refuses with a fork-law line). v2a must re-qualify it before
  arming — see VERSIONS.md. Default path stays natural re-init only, so the boot cleanly answers the
  natural-re-init question.

---

## 2. What the mod does (stage diagram)

```
S0 LOADED (lua load; registrations only, zero object access)
 │   S0 API probes incl. UE.NativeFunction/RemoteFunction presence (v2 intel)
 │   ONE LoopAsync(1000) cadence + `bodysync` console cmd + component-birth watcher
 │   (LoopInGameThreadWithDelay NOT registered - CONFIG.USE_GT_WORKER=false, r146 law)
S1 SENTINEL (same async cadence, COUNT-ONLY FindAllOf - R111K i4/i5 law)
 │   arms at load+30s, needs count>=1 stable 5 ticks  -> S1 RELEASED ASYNC WORKER
S2 BIRTH   (NotifyOnNewObject records new CharacterAppearanceComponent ptrs; named on the worker)
S3 WORKER  (async Lua thread, +10s after release; ONLY Ord4-proven primitives)
 │   STEP RCP-BEGIN -> 3x STEP RCP k/3 (RegisterCustomProperty checkpoints) -> registered line
 │   scan = FindAllOf('CharacterAppearanceComponent') ∪ birthed comps
 │     -> comp:GetOuter() -> FName string ('S3 SCAN outer=… [MATCH/skip]' per distinct name)
 │     -> outer name matches PlayerPawn*/PlayerCharacter* AND not menu/creator/CDO = the pawn
 │     (menu hints: Creator/Login/Lobby/Preview/Spectator/Default__; first match + identity guard)
 │   ├─ bci  = pawn.CharacterInformationComponent | BaseCharacterInfo   (proven property-name read)
 │   └─ logs pawn/comp/bci names + SAII + rga + raw mirror BEFORE touching anything
S5 IDENTITY  race/gender from bci.Race / bci.Gender (reflected Net+RepNotify props, name-based)
 │   0/0 -> WAIT-IDENTITY (never write 0/0; heartbeat continues)   forced via CONFIG/console for A/B
S4 WRITE     custom-prop write comp+0x782=gender, +0x783=race -> READBACK VERIFY
 │   (idempotent: write only on mismatch; re-writes if anything reverts it; SKIP line if already OK)
S5 WATCH     polls reflected RaceGenderAppearanceId (+Skeleton) vs baseline, window WATCH_S=240s
 │   (re-trigger: REFUSED by default - ScriptCall class, v2a re-qualification, VERSIONS.md)
S5 APPLIED   rga flipped -> VERDICT PASS (+ oracle-extend candidate line: new-guid=Name)
 └ else after WATCH_S: VERDICT WRITTEN-NOT-APPLIED -> v2 (VERSIONS.md)
```

Safety rules baked in (all from this repo's own crash/binary law):

* **r146 FORK LAW** (`Debugging/bodysync_gt_av_r146.md`): ALL object work on the async Lua thread —
  the only thread with live-verified object reads on this fork (Ord4, dozens of boots; BodySync S1
  across 3 boots). GT Lua executor AV'd inside UE4SS.dll (+0xB0A64A READ null+0xC) one tick into
  first work; R111K (UE4SS+0xB0C10E) same subsystem. **LIVE ini `HookEngineTick = 0`, always.**
  Nothing before load+30 s; worker idles +10 s after release; everything `pcall`'d, first error per
  kind printed with text.
* **Safe-API law (r146):** hot path uses ONLY `FindAllOf`, `GetOuter()`, `GetFName()/FName
  ToString`, plain property-name `__index` reads/writes, `RegisterCustomProperty` (checkpointed).
  BANNED: `GetWorld()`, `GameplayStatics:GetPlayerController`, `GetClass()/GetName()`,
  `GetPathName()` — all ScriptCall/never-proven class; v1.0.0's crash window included two of them.
* **Local pawn only** — outer-name classification + never-write-on-0/0-identity + first-match;
  single-player world on the emulator, every skip logged as `S3 SCAN` for falsification.
* **Idempotent & self-healing**: state machine keyed by component name; rewrite only on
  mirror≠intent; nothing persists (two in-memory bytes).
* **Writes go through `RegisterCustomProperty`** (docs-verified, Lua-side `__index/__newindex` only —
  no game-visible reflection change): two `ByteProperty`s at the mirror offsets + one read-only
  `IntProperty` context dword at 0x784 (expected low byte 0x08 on an untouched pawn, r130 rawm
  decode). ONE class, THREE registrations, checkpointed (`STEP RCP k/3`) — this is the mod's only
  unexercised call and therefore the boot's prime suspect; the checkpoint lines are the discriminator.
* **Config**: `CONFIG.ENABLED=false` → total no-op (one log line). `CONFIG.FORCE_RACE`/
  `FORCE_GENDER` for A/B, plus runtime `bodysync setrace/setgender/clear`.

---

## 3. Evidence table (every offset/name → source; inferred = labeled)

| Item | Value | Source |
|---|---|---|
| Mirror gender/race offsets | `comp+0x782` / `comp+0x783` | runbook r129b trace re-decode (~line 1098: rawm = 8 bytes at comp+0x782, gender=byte0 race=byte1) + r130 AsyncInit law (~1088); rebuild call-site T1 (~926: `mov r9d,[rbx+783]` RACE, `mov r8d,[rbx+782]` GENDER) — runtime BP-verified on THIS build |
| Mirror not replicated/reflected | (no wire handle) | runbook r130 (~1095–1096, live dump: 4 reflected props) |
| Setter gate = server family | `sub_56F0EC0` / classifier `sub_3B847B0` | runbook r129b §2–3 (~1051–1057) |
| AsyncInit = only client-legal resolver | `sub_5FFECF0`, gate `sub_56F0E70(owner,1)` | runbook r130 (~1083) |
| Selector pair table | §1 table | runbook r130 (~1125–1128), runtime-validated 3/3 (~1177) |
| Name oracle (3 records) | KaeM `0x62598D32567E`, VekF `0x62BB12A256C1`, RenM `0x62B1A23E5698` | runbook r130 R2 (~1183) |
| SAII row1 (race-neutral 16-slot) | `0x5429E4D51CE60000` | runbook r130 join (~1107) + r130 R3 world pawn (~1184) + r131 close (row1 stays the captured constant) |
| 3× natural AsyncInit re-inits/session | (v1's application mechanism) | runbook r130 R3 (~1185) |
| Identity on the client | `UCharacterInfo.Race` `+0x128`, `.Gender` `+0x129`, Net+RepNotify; runtime object = pawn's instanced BCI (`...PlayerPawn_C_...BaseCharacterInfo`) | `SDK/GameSystemsPlugin_classes.hpp:11815–11816` (class block 11808); r128 CDO dump quote (runbook ~945–948). ⚠ Build drift: the live CI getters used `+0x150/+0x151` (r129, ~909/~930) — SDK dump is an older build. **The mod reads by NAME** (reflected props), so layout drift cannot bite; raw CI offsets are never used. |
| Pawn chain | `APlayerCharacter : ABaseCharacter`; `ABaseCharacter.CharacterInformationComponent` (instanced `UCharacterInfo`); `APlayerCharacter.CharacterAppearance` (instanced `UCharacterAppearanceComponent`) | `SDK/GameSystemsPlugin_classes.hpp:3397`, `:2779/:2783`, `:3430`; runtime instance names `BaseCharacterInfo` / `Character Appearance` (runbook ~945, task r128 quote) — mod tries both spellings per property |
| Appearance class pair | `UCharacterAppearanceComponent : UBaseModularAppearanceComponent` | SDK `:17811` / `:17720` |
| Reflected re-trigger fn | `OnRep_SharedAppearanceInfo()` | SDK `:17764`. **UNVERIFIED** that it re-invokes AsyncInit → boot check: `S5 RE-RESOLVE` followed by `S5 APPLIED` within ~5 s (settles it) |
| Reflected v3 fn + gate byte | `UpdateHeldItemAppearances()` SDK `:17830`; gate `comp+0x83C`(=2108) `sub_65C6B20` | r129b §4 (~1058–1059), r130 CREATOR law (~1148) |
| Enums | `ECharacterRace` Kaelar=0,Vaelune=1,Vek=2,Renkai=3,Empyrean=4,Pyrai=5,Dunir=6,Nikua=7,Tulnar=8; `ECharacterGender` Male=0,Female=1 | `SDK/GameSystemsPlugin_structs.hpp:764` / `:1635` |
| Mirror bytes = enum values verbatim | (no translation anywhere) | r129b SETR/SETG vals; r130 mirror (g1,r2)=VekF / (g0,r3)=RenM |
| BCI identity currently replicated | Race=3/Gender=1 for Renkai♀; gates **default ON since r140** | r139 RERUN-B5 **PASS** + r140 flip (runbook ~1330–1350) |
| Resolution primitives (r146) | `FindAllOf('CharacterAppearanceComponent')` + `comp:GetOuter():GetFName():ToString()` match + property-name reads (`pi.Race`/`pi.Gender`, struct fields) | the LIVE-VERIFIED-ON-LUA-THREAD set from Ord4ReaderMod (Nov 2026, dozens of boots; `UE4SS/Mods/Ord4ReaderMod/scripts/main.lua` — incl. `c:GetOuter():GetFName()` line 77, `read_doid` struct reads, `pi.Race/pi.Gender`). **Ban list** (`GetWorld`, `GameplayStatics:GetPlayerController`, `GetClass/GetName`, `GetPathName`): never proven on the Lua thread; the R123 chain that used them ran on the GT and died (r146) |
| Thread law (r146 fork law) | ALL object work on the async Lua thread after +30 s; LIVE ini `HookEngineTick = 0`; GT Lua executor = AV | `Debugging/bodysync_gt_av_r146.md` (dump-proven: UE4SS.dll+0xB0A64A READ null+0xC, 5 ms into the first GT worker tick, 2026-12-21); R111K i1–i6 header; Ord4 v5.3 header (GT loop never fired) |
| Raw write mechanism | `RegisterCustomProperty` + `PropertyTypes.ByteProperty`, ONE class × 3 props, checkpointed `STEP RCP k/3` | `UE4SS/Docs/lua-api/global-functions/registercustomproperty.md`, `.../table-definitions/propertytypes.md` (bundled with the installed v4.0.0); `RegisterCustomProperty`/`PropertyTypes` strings present in the installed `UE4SS.dll`. **NEVER EXERCISED on this fork — v1.1's designated crash suspect** (v1.0.0 died before its completion line) |
| Mod enable | `enabled.txt` in folder ⇒ loads regardless of mods.txt | `UE4SS/Changelog.md:1356`; folder convention `scripts/main.lua` per `Docs/guides/creating-a-lua-mod.md` |
| Console command | `RegisterConsoleCommandHandler("bodysync", …)` | `Docs/lua-api/global-functions/registerconsolecommandhandler.md`; present in DLL. Needs the *game* console to be reachable — **not required for v1** |

**UNVERIFIED items are listed again in §7 with their boot-time falsifiers.**

---

## 4. Prerequisite run-card (30-second UE4SS-alive check FIRST)

⚠ **UE4SS is currently NOT injecting and its runtime state has an open question.** Facts on disk
(verified 2026-12-20): the install is v4.0.0 (commit `30afe5ff`) at
`D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\UE4SS\`; signature providers are in place and were
working (`UE4SS.log` 2026-11-23 14:28: `StaticConstructObject_Internal address: … <- Lua Script`,
`GUObjectArray address: … <- Lua Script`, `EngineVersion: 5.6`; patterns in
`UE4SS_Signatures/{StaticConstructObject,GUObjectArray,FName_ToString}.lua`). BUT: the injection
proxy is renamed (`dwmapi.dll.UE4SS` sits in `Win64\`, no live `dwmapi.dll`), the newest log entries
are the Nov-23 18:52–18:54 loop `Still waiting for the KismetStringLibrary CDO after … attempts`
(the session that crashed — `crash_2026_11_23_18_53_59*.dmp`; `mods.txt` header documents the
stock-mods FExec crash and the reduced mod set), and **no UE4SS boot is logged after Nov-23** even
though the Dec probe runs (R111K i1–i6, R123 W6c) demonstrably executed — so treat “UE4SS alive” as
the first question of every session, before any BodySync debugging. If P1–P3 pass but UE4SS still
won't initialize, that is a **separate prerequisite follow-up** — do not debug this mod against a
dead UE4SS.

| # | Check | Pass signal | Fix if failing |
|---|---|---|---|
| **P0** | UE4SS alive (30 s): boot game, open **today's** `UE4SS.log` under `ue4ss\` — on this install that is `ue4ss\Game\UE4SS.log` (v4 root-detection quirk, see §6) | fresh timestamped lines incl. `Loading mods from …` + a `Config: …` line (it names the LIVE ini — see P3) | see P1 |
| **P1** | Injection proxy active | `Win64\dwmapi.dll` exists | rename `Win64\dwmapi.dll.UE4SS` → `dwmapi.dll` (HUMAN action; revert = rename back — that is also the global kill switch) |
| **P2** | Mod enabled | log shows `Starting Lua mod 'BodySync'` + `[BodySync] v1.1.0 LOADED` | run `install.ps1`; `mod\enabled.txt` present ⇒ loads regardless of `mods.txt` (installed copy currently ships renamed `enabled.txt.disabled-r146-gt-crash` — v1.1.0 install restores it) |
| **P3** | **`HookEngineTick = 0` in the LIVE ini — r146 law, INVERTED from v1** | the LIVE ini (path named by the boot log's `Config:` line — here `ue4ss\Game\UE4SS-settings.ini`) literally reads `HookEngineTick = 0`; at load UE4SS prints `[EngineTick] …hooking is disabled for this function.` (= EngineTick unhooked = correct) | **THE LIVE-CONFIG TRAP (2026-12-20) + THE r146 KILLER (2026-12-21):** UE4SS v4.0.0 reads its ini wherever the `Config:` log line points and **silently ignores** the sibling copy — always edit/read the copy the log names. `HookEngineTick = 1` there arms UE4SS's Lua-on-GT executor → BodySync v1.0.0 AV'd inside `UE4SS.dll+0xB0A64A` on its first GT tick (dump `crash_2026_12_21_09_28_30.5505586.dmp`). v1's old P3 advice ("set it to 1") was exactly wrong — orchestrator reverted it 2026-12-21. It stays **0**. |
| **P4** | Identity on the wire | host console: `BCI IDENTITY ON: writes Race=3 … Gender=1` + in-world labels read `Female Renkai …` | `AOC_BCI_IDENTITY`/`AOC_ARCHETYPE_DRIVE` default ON (r140) — check the BUILD STAMP line (stale-host law) and the r139 RERUN-B5 recipe |
| **P5** | Stock mods stay disabled | `mods.txt` keeps `Keybinds : 0` and no `ConsoleEnablerMod`/`CheatManagerEnablerMod`-style lines re-enabled | the Nov-23 FExec-vtable crash was traced to the stock set — keep the minimal hygiene recorded in `mods.txt` |

---

## 5. Install (HUMAN executes — this repo never writes into `GameFiles`)

```powershell
# from D:\DEV\AOC\AOC-ROTP-CS\ClientMods\BodySync
pwsh -File install.ps1            # refuses if Mods\BodySync exists; -Force to overwrite contents
```

Manual equivalent: copy `ClientMods\BodySync\mod\*` →
`D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\UE4SS\Mods\BodySync\` so the result is

```
Mods\BodySync\enabled.txt
Mods\BodySync\scripts\main.lua
```

The installer performs **no deletions** and touches nothing outside `Mods\BodySync\`.

Config knobs live at the top of the *installed* `scripts\main.lua` (`CONFIG` table) and survive
nothing across updates — keep notes in this folder, not there. Runtime overrides: console
`bodysync help` (requires the game console; optional).

## 6. RUN CARD — expected console/log lines, in order

**Where the `[BodySync]` lines appear: the UE4SS log, NOT `AOC.log`.** On this install the LIVE file is
`Win64\ue4ss\Game\UE4SS.log` (UE4SS v4.0.0 root-detection quirk — its startup prints
`IterateGameDirectories: Could not locate the root directory`, so it writes under `ue4ss\Game\`; the
older `ue4ss\UE4SS.log` is stale from Nov-23). Practical rule: **whichever `UE4SS.log` under `ue4ss\`
has today's timestamp**. Verified 2026-12-20 first attempt: UE4SS booted (proxy armed, HookEngineTick=1,
`Setting up mods...` + `Starting mods (from enabled.txt ...)` all present), but zero `[BodySync]` lines —
cause was the flat-install bug below (fixed on disk + in install.ps1; re-boot needed).

Server + client per the r139/RERUN-B5 boot (identity gates default ON); play the female Renkai Mage.
v1.1.0 timing: +30 s gate, sentinel ~5 ticks, worker first tick ~**+45 s** — roughly unchanged from
v1, but everything after `S1 RELEASED` now runs on the **async Lua thread** (r146 law).

| stage | expected line(s) (`[BodySync]`) | meaning |
|---|---|---|
| load | `v1.1.0 LOADED (… ASYNC LUA-THREAD per r146 fork law) …` `S0 API: LoopAsync=function …` `S0 API(v2-probe): UE.NativeFunction=… UE.RemoteFunction=…` `S0 PropertyTypes=table ByteProperty=true` `S0 REGISTRY async_worker_loop=true gt_loop=not-registered(r146) HookEngineTick_MUST_BE_0=true (r146 law)` | mod live, GT executor provably NOT armed; records v2 path availability for VERSIONS.md |
| +30s | `S1 SENTINEL comps=N stable=k +Ns` ×~5 → `S1 RELEASED ASYNC WORKER …` | world present, R111K warm-up passed (attempt-3 proved this stage 3/3) |
| worker+RCP | `S3 WORKER live (first tick at +45s, LUA THREAD per r146 law)` → `STEP RCP-BEGIN (3 RegisterCustomProperty calls …)` → `STEP RCP 1/3 cls=/Script/GameSystemsPlugin.CharacterAppearanceComponent prop=BodySyncGender @0x782 ok` → `STEP RCP 2/3 …BodySyncRace…` → `STEP RCP 3/3 …BodySyncCtx…` → `S3 custom props registered: … ok=true` | the ONLY unproven call, checkpointed — a crash boot's LAST line here names the exact culprit (falsifier path #2 below) |
| resolve | `S3 SCAN outer=PlayerPawn_C_1 [MATCH: pawn]` (+ one `[skip…]` line per other distinct outer: creator actors, `Default__…` CDOs) → `S3 component identity (…) - (re)arming` → `S3 RESOLVE pawn=PlayerPawn_C_1 comp=Character Appearance… bci=BaseCharacterInfo…` → `S3 STATE saii=0x5429E4D51CE60000 … rga=0x000062598D32567E name=KaeM` → `S3 MIRROR raw: gender@0x782=0 race@0x783=0 ctx@0x784&0xFF=8` | Ord4-primitive resolution; the readout settles class/name/offset law for this build (ctx `8` expected pre-write, r130 rawm decode; saii≠row1 prints a NOTE) |
| identity | `S5 IDENTITY race=3(Renkai) gender=1(Female) intended=RenF-cell9 os=…` | replicated BCI read = intended cell from the §1 table (diagnostic) |
| write | `S4 WRITE gender=1 race=3 set_ok=true readback g=1 r=3 ctx&0xFF=8` → `S4 VERIFY OK - mirror now RenF-cell9; waiting for a NATURAL AsyncInit re-resolution …` | bytes landed; first-ever Lua-thread custom-prop WRITE verified (falsifier #3 below) |
| watch | `HEARTBEAT phase=WRITTEN_WATCH …` every ~30 s (up to 240 s) | passive observation of r130 R3's natural re-fires |
| apply | `S5 APPLIED rga …KaeM → <name>/<guid> oracle=… NATURAL re-init (no re-trigger used)` → `VERDICT PASS RenF-cell9 resolved via NATURAL re-init … Oracle-extend candidate: <guid>=<name>` + **body visibly becomes Renkai female** + `AOC.log` shows a `found for MeshSet { Name: Ren…` line (r129-decal law; RenF guid already confirmed present client-side, attempt-2 triage) | **v1 SUCCESS** |
| no-apply | after 240 s: `VERDICT WRITTEN-NOT-APPLIED … NO natural AsyncInit re-fire landed after the write` | mirror held but nothing re-ran → go v2 (VERSIONS.md; the re-trigger must first pass re-qualification under the r146 law) |

One boot is diagnostic even on failure: the sequence pinpoints the first stage that lies.

## 7. Failure-signature table

| signature | diagnosis | action |
|---|---|---|
| no `[BodySync]` lines at all | mod not loaded | P1/P2; check path is `Mods\BodySync\scripts\main.lua` (i1: top-level `main.lua` loads SILENTLY — this exact flat-layout bug is what happened on the 2026-12-20 first attempt; install.ps1 now copies explicitly + self-repairs; also confirm you're reading TODAY's `UE4SS.log`, see §6) |
| `Failed to execute main script: ...BPModLoaderMod...` (+ `error loading the chunk: UE4SS does not support loading mods for this game`) | stock BPModLoaderMod rejects this fork — **harmless for BodySync** (observed 2026-12-20; UE4SS proceeds to `Event loop start`, per-mod Lua still loads) | ignore; optionally disable BPModLoaderMod in mods.txt |
| log stuck at `Still waiting for the KismetStringLibrary CDO` and no `Starting Lua mod` lines | **UE4SS init unresolved** (Nov-23 failure mode) | STOP; prerequisite follow-up per §4 — not a BodySync bug |
| S1 SENTINEL forever `comps=0` | class name `CharacterAppearanceComponent` absent on this build (unlikely — Ord4 saw it) | log line has the evidence; adjust `COMP_CLASS_PATH` |
| **process dies at `S2 BIRTH …` / first worker tick, dump = `UE4SS.dll` + `0xB0A64A`, READ null+0xC** | **GT executor armed — the r146 AV** (v1.0.0 attempt 3, 2026-12-21): LIVE ini had `HookEngineTick = 1` | LIVE ini back to `HookEngineTick = 0` (P3; r146 law — 1 is the danger value). v1.1 never registers the GT loop, so this signature means the ini or the deployed main.lua is not v1.1 — verify the `gt_loop=not-registered(r146)` S0 line |
| process dies with last line = `STEP RCP-BEGIN` / `STEP RCP k/3 …` (or right after `S3 WORKER live`) | **`RegisterCustomProperty` itself faults on this fork even on the Lua thread** — the sole remaining single-call crash candidate | VERSIONS.md **v1.9** (renumbered): another raw-byte mechanism (or the client-mod path closes as infeasible). Report the last STEP line + dump base+offset |
| `S3 WORKER SILENT >120s after release …` | loop alive (the line itself proves it) but the worker body never passed its start gate — check for `ERROR in loop body` lines just above. NOT a HookEngineTick question — this fork MUST stay 0 (r146) | paste the surrounding lines; missing `S3 WORKER live` = early throw inside `worker_body` |
| `S3 SCAN` lines exist but all `[skip: not pawn-hint]` while IN WORLD | outer naming differs from the r128 quote (`PlayerPawn_C_*`) | the SCAN lines name the actual outers — add the observed hint to `PAWN_ACCEPT_HINTS` (v1.1.x, name drift only) |
| `S3 RESOLVE FAIL pawn=… bci=false (tried CharacterInformationComponent, BaseCharacterInfo)` | pawn found but BCI property names drifted | ERR lines + pawn name drive a v1.1.x name addition |
| `S3 MIRROR raw:` shows non-`0`/`0` or ctx≠`8` on a fresh pawn | **mirror offsets wrong for this build** (offset law falsified) | STOP; re-derive from a trace — the mod's writes would be pointing at the wrong fields |
| `S4 ABORT cannot read mirror custom properties` / `VERDICT WRITE-FAIL` readback mismatch | RCP survived but ByteProperty custom-prop READ/WRITE semantics differ on this fork | VERSIONS.md **v1.1.1** packed-IntProperty contingency |
| `S5 WAIT-IDENTITY BCI=0/0` forever while labels say Kaelar | server identity gates OFF / stale host (P4) — mod behaving correctly | fix server boot recipe, not the mod |
| `S5 IDENTITY out of range` | enum layout differs from SDK dump | report values (races ≥9 shouldn't exist) |
| `VERDICT WRITTEN-NOT-APPLIED` | no natural re-init after write window (r130 R3's 3 fires all landed pre-write) | v2 — re-trigger path must pass its r146 re-qualification first (VERSIONS.md v2a) |
| `VERDICT PASS … NATURAL re-init` but **wrong body** — rendered race ≠ header label race | **enum/selector off-by-one tell** | cross-check the APPLIED rga against the §1 table for (gender, race) actually on the BCI (`bodysync status` shows current mirror) and report the triple (label race, mirror r/g, rga) |
| body flips then **reverts** mid-session | server-side re-stamp suspected (r129 inventory item 5, `sub_5DA2C30` default-appearance stamp) | self-healing rewrite may re-fix it (watch HEARTBEAT lines); otherwise v2.1 cadence policy |

## 8. Rollback

`pwsh -File uninstall.ps1` (literal-path-guarded; deletes **only** `Mods\BodySync\`) — or rename
`dwmapi.dll` back to `dwmapi.dll.UE4SS` to kill all of UE4SS. Zero persistent state: the mod mutates
two in-memory bytes on the local pawn's component only; the next clean boot is clean.

## 9. Honest status (v1.1.0)

**LIVE PASSED 2026-12-21 10:06 (attempt 4) — VERDICT PASS, the mirror law confirmed end-to-end.**
Async worker lived through every stage: `STEP RCP 1..3 ok` (RegisterCustomProperty survives on the
Lua thread), `S3 SCAN outer=PlayerPawn_C_2147478876 [MATCH]`, raw mirror `0/0 ctx 8` exactly as the
r130 decode predicted, `S4 WRITE g=1 r=3 readback OK` → **natural** re-init landed ONE SECOND later →
`rga 0x62598D32567E (KaeM slot-0 default) → 0x5429E5A50AFD0000`, and `AOC.log` independently shows a
fresh `RenF` MeshSet decal query 46 s later (r129 decal law holding). The async pattern is now the
permanent architecture. The three assumptions v1.1.0 shipped with, resolved by the same boot:

1. **`RegisterCustomProperty` survives on the Lua thread** — **PROVEN** (`STEP RCP 3/3 ok`, no AV;
   the v1.9 contingency stays unshelved-but-unneeded).
2. **Custom-property READ/WRITE semantics** (ByteProperty get/set) — **PROVEN** (raw `0/0` read,
   `S4 WRITE readback g=1 r=3`, persisted through re-init; v1.1.1 stays a contingency).
3. **A natural AsyncInit re-fire lands after the write window** — **PROVEN, emphatically**: the
   re-init fired **one second** after the write (r130 R3's timing worry dissolved).

**OPEN — PARTIAL BODY (corrected diagnosis by r147; supersedes this section's first version):** eyes
report hair/upper-torso/pants CORRECT Renkai female, head = standard male, lower-torso/upper-legs/
wrists missing. Offline forensics (`Debugging/renf_body_finish_r147.md`) closed the WHY: a **wiring
bug in shipped data** - the keyed cell word `0x5429E5A50AFD0007` in our row's map leads to a **KaeM
clone** definition (part refs byte-equal the KaeM runtime triplet), while the real complete
female-Renkai chain exists but is wired to no shipped cell (def `0x0000637CE709567A` -> rec
`0x5429E41084630004` -> meshset `0x5429E5A513B40001` = the very Guid this client logs for RenF). The
earlier "key law" (race*2+gender) and the customization/preset-completion hypotheses are BOTH
REFUTED there (Q1/Q4); the emitter is exonerated. Fix lane = in-memory cell-word patch; the UE4SS Lua surface has NO raw-memory API (v1.2.0 gate
audited: blocked), so the shipped recipe is the MANUAL x64dbg card
`Debugging/renf_cell_patch_r147_card.md` (Q5 anchor verified exactly-1 in-file, natural re-init only,
fallback words declared).

The Lua-thread property READ path itself is no longer a guess (Ord4 pattern, dozens of boots), and
the resolution primitives are exactly the ones that ran for weeks in November. UE4SS liveness (§4)
and the LIVE-ini value (`HookEngineTick = 0`, r146 law) remain prerequisites, not BodySync claims.
