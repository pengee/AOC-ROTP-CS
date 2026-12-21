# BodySync — client-side pawn-body fixer (v1.0.0, 2026-12-20)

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
  UFunction (`SDK/GameSystemsPlugin_classes.hpp:17764`), callable through UE4SS ProcessEvent
  marshalling = the safest possible re-entry. Whether it re-invokes AsyncInit is **UNVERIFIED**; the
  mod's rga-watch decides. Default OFF in v1 (`CONFIG.AUTO_RETRIGGER=false`) so the first boot
  cleanly answers the natural-re-init question.

---

## 2. What the mod does (stage diagram)

```
S0 LOADED (lua load; registrations only, zero object access)
 │   S0 API probes incl. UE.NativeFunction/RemoteFunction presence (v2 intel)
 │   registers: 2s GT loop + 1s async sentinel + `bodysync` console cmd + component-birth watcher
S1 SENTINEL (Lua thread, COUNT-ONLY FindAllOf - R111K i4/i5 law)
 │   arms at load+30s, needs count>=1 stable 5 ticks  -> S1 RELEASED
S2 BIRTH   (NotifyOnNewObject: records new CharacterAppearanceComponent ptrs; logged on GT)
S3 RESOLVE (GT only: GameplayStatics[world]:GetPlayerController(0).Pawn  [R123-proven chain])
 │   ├─ menu/creator controller (name matches Creator/Login/Lobby/Preview/Spectator) -> IDLE, no-op
 │   ├─ bci  = pawn.CharacterInformationComponent | BaseCharacterInfo
 │   ├─ comp = pawn.CharacterAppearance | "Character Appearance" | AppearanceComponent
 │   └─ logs pawn/comp/bci paths + SAII + rga + raw mirror BEFORE touching anything
S5 IDENTITY  race/gender from bci.Race / bci.Gender (reflected Net+RepNotify props, name-based)
 │   0/0 -> WAIT-IDENTITY (never write 0/0; heartbeat continues)   forced via CONFIG/console for A/B
S4 WRITE     custom-prop write comp+0x782=gender, +0x783=race -> READBACK VERIFY
 │   (idempotent: write only on mismatch; re-writes if anything reverts it; SKIP line if already OK)
S5 WATCH     polls reflected RaceGenderAppearanceId (+Skeleton) vs baseline, window WATCH_S=240s
 │   (optional trigger here: `bodysync retrigger` manual, or AUTO_RETRIGGER= v2 mode)
S5 APPLIED   rga flipped -> VERDICT PASS (+ oracle-extend candidate line: new-guid=Name)
 └ else after WATCH_S: VERDICT WRITTEN-NOT-APPLIED -> v2 (VERSIONS.md)
```

Safety rules baked in (all from this repo's own crash/binary law):

* **R111K i1–i6 template**: async thread counts only; all reads/writes on the game thread; nothing
  before load+30 s; GT worker idles +10 s after release; everything `pcall`'d, first error per kind
  printed with text. (Header: `UE4SS/Mods/R111KCooldownProbe/scripts/main.lua`.)
* **Local pawn only** — resolved via local PlayerController index 0; creator/login/menu worlds are
  rejected by controller-class denylist + require BCI+comp to both exist.
* **Idempotent & self-healing**: state machine keyed by component path; rewrite only on
  mirror≠intent; never writes when identity is 0/0; nothing persists (two in-memory bytes).
* **Writes go through `RegisterCustomProperty`** (docs-verified, Lua-side `__index/__newindex` only —
  no game-visible reflection change): two `ByteProperty`s at the mirror offsets + one read-only
  `IntProperty` context dword at 0x784 (expected low byte 0x08 on an untouched pawn, r130 rawm
  decode) as a sanity sentinel.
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
| Accessor chain in Lua | `StaticFindObject('/Script/Engine.GameplayStatics'):GetPlayerController(world,0).Pawn`; `comp:GetWorld()`; `FindAllOf('CharacterAppearanceComponent')` | proven working on this fork: `UE4SS/Mods/R123BodyProbe/scripts/main.lua` lines 129–147 |
| Thread law | async=count only; GT=real work; +30 s gate; `HookEngineTick=1` required | `UE4SS/Mods/R111KCooldownProbe/scripts/main.lua` i1–i6 header |
| Raw write mechanism | `RegisterCustomProperty` + `PropertyTypes.ByteProperty` | `UE4SS/Docs/lua-api/global-functions/registercustomproperty.md`, `.../table-definitions/propertytypes.md` (bundled with the installed v4.0.0); `RegisterCustomProperty`/`PropertyTypes` strings present in the installed `UE4SS.dll` |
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
| **P2** | Mod enabled | log shows `Starting Lua mod 'BodySync'` + `[BodySync] v1.0.0 LOADED` | run `install.ps1`; `mod\enabled.txt` present ⇒ loads regardless of `mods.txt` |
| **P3** | GT loop armed | load-time: **no** `[EngineTick] Tried to install hook but hooking is disabled for this function.` line; in-world: `[BodySync] S3 GT worker live` | **THE LIVE-CONFIG TRAP (verified 2026-12-20):** UE4SS v4.0.0 reads its ini from wherever its `Config:` log line points — on this install `ue4ss\Game\UE4SS-settings.ini` — and **silently ignores** the sibling `ue4ss\UE4SS-settings.ini`. Editing the wrong copy leaves `HookEngineTick = 0` in force; the EngineTick hook install is then refused at load and BodySync logs `S3 GT WORKER SILENT >120s`. Fixed on disk 2026-12-20: `ue4ss\Game\UE4SS-settings.ini` now ships `HookEngineTick = 1` |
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

| stage | expected line(s) (`[BodySync]`) | meaning |
|---|---|---|
| load | `v1.0.0 LOADED …` `S0 API: LoopAsync=function …` `S0 API(v2-probe): UE.NativeFunction=… UE.RemoteFunction=…` `S0 REGISTRY async_sentinel=true gt_worker=true …` | mod live; records v2 path availability for VERSIONS.md |
| +30s | `S1 SENTINEL comps=N stable=k +Ns` ×~5 → `S1 RELEASED GT worker …` | world present, R111K warm-up passed |
| resolve | `S3 GT worker live …` → `S3 custom props registered …` → `S3 component identity (…) - (re)arming` → `S3 RESOLVE pawn=…/PlayerPawn_C_… comp=… bci=…BaseCharacterInfo` → `S3 STATE saii=0x5429E4D51CE60000 … rga=0x000062598D32567E name=KaeM` → `S3 MIRROR raw: gender@0x782=0 race@0x783=0 ctx@0x784&0xFF=8` | the readout alone settles class/offset law for this build (ctx `8` expected pre-write, r130 rawm decode; saii≠row1 prints a NOTE) |
| identity | `S5 IDENTITY race=3(Renkai) gender=1(Female) intended=RenF-cell9 os=…` | replicated BCI read = intended cell from the §1 table (diagnostic) |
| write | `S4 WRITE gender=1 race=3 set_ok=true readback g=1 r=3 ctx&0xFF=8` → `S4 VERIFY OK - mirror now RenF-cell9; waiting for a NATURAL AsyncInit re-resolution …` | bytes landed; verification = falsifier #2 below |
| watch | `HEARTBEAT phase=WRITTEN_WATCH …` every ~30 s (up to 240 s) | passive observation of r130 R3's natural re-fires |
| apply | `S5 APPLIED rga …KaeM → <name>/<guid> oracle=… NATURAL re-init (no re-trigger used)` → `VERDICT PASS RenF-cell9 resolved via NATURAL re-init … Oracle-extend candidate: <guid>=<name>` + **body visibly becomes Renkai female** + `AOC.log` shows a `found for MeshSet { Name: Ren…` line (r129-decal law) | **v1 SUCCESS** |
| no-apply | after 240 s: `VERDICT WRITTEN-NOT-APPLIED … NO natural AsyncInit re-fire landed after the write` | mirror held but nothing re-ran → go v2 (VERSIONS.md); optionally first try `bodysync retrigger` and see if THAT flips it |

One boot is diagnostic even on failure: the sequence pinpoints the first stage that lies.

## 7. Failure-signature table

| signature | diagnosis | action |
|---|---|---|
| no `[BodySync]` lines at all | mod not loaded | P1/P2; check path is `Mods\BodySync\scripts\main.lua` (i1: top-level `main.lua` loads SILENTLY — this exact flat-layout bug is what happened on the 2026-12-20 first attempt; install.ps1 now copies explicitly + self-repairs; also confirm you're reading TODAY's `UE4SS.log`, see §6) |
| `Failed to execute main script: ...BPModLoaderMod...` (+ `error loading the chunk: UE4SS does not support loading mods for this game`) | stock BPModLoaderMod rejects this fork — **harmless for BodySync** (observed 2026-12-20; UE4SS proceeds to `Event loop start`, per-mod Lua still loads) | ignore; optionally disable BPModLoaderMod in mods.txt |
| log stuck at `Still waiting for the KismetStringLibrary CDO` and no `Starting Lua mod` lines | **UE4SS init unresolved** (Nov-23 failure mode) | STOP; prerequisite follow-up per §4 — not a BodySync bug |
| S1 SENTINEL forever `comps=0` | class name `CharacterAppearanceComponent` absent on this build (unlikely — Ord4 saw it) | log line has the evidence; adjust `COMP_CLASS_PATH` |
| `S3 GT WORKER SILENT >120s` (+ at load time `[EngineTick] Tried to install hook but hooking is disabled for this function.`) | EngineTick hook refused = LIVE ini has `HookEngineTick = 0` — check the ini named by the boot log's `Config:` line, NOT `ue4ss\UE4SS-settings.ini` (P3 live-config trap; hit for real on the 2026-12-20 22:15 boot) | P3 |
| `S3 IDLE menu/creator controller=…` while IN WORLD | denylist false-positive (controller class renamed) | capture the printed class name, tighten `MENU_CLASS_HINTS` (v1.1) |
| `S3 RESOLVE FAIL` (bci/comp false flags) | pawn property names drifted from both spellings | printed tried-list + ERR lines drive a v1.1 name addition |
| `S3 MIRROR raw:` shows non-`0`/`0` or ctx≠`8` on a fresh pawn | **mirror offsets wrong for this build** (offset law falsified) | STOP; re-derive from a trace — the mod's writes would be pointing at the wrong fields |
| `S4 ABORT cannot read mirror custom properties` / `VERDICT WRITE-FAIL` readback mismatch | ByteProperty custom-prop semantics differ on this fork | VERSIONS.md **v1.1** packed-IntProperty contingency |
| `S5 WAIT-IDENTITY BCI=0/0` forever while labels say Kaelar | server identity gates OFF / stale host (P4) — mod behaving correctly | fix server boot recipe, not the mod |
| `S5 IDENTITY out of range` | enum layout differs from SDK dump | report values (races ≥9 shouldn't exist) |
| `VERDICT WRITTEN-NOT-APPLIED` | no natural re-init after write window (r130 R3's 3 fires all landed pre-write) | v2 (explicit re-trigger as default) |
| `VERDICT PASS … NATURAL re-init` but **wrong body** — rendered race ≠ header label race | **enum/selector off-by-one tell** | cross-check the APPLIED rga against the §1 table for (gender, race) actually on the BCI (`bodysync status` shows current mirror) and report the triple (label race, mirror r/g, rga) |
| body flips then **reverts** mid-session | server-side re-stamp suspected (r129 inventory item 5, `sub_5DA2C30` default-appearance stamp) | self-healing rewrite may re-fix it (watch HEARTBEAT lines); otherwise v2.1 cadence policy |

## 8. Rollback

`pwsh -File uninstall.ps1` (literal-path-guarded; deletes **only** `Mods\BodySync\`) — or rename
`dwmapi.dll` back to `dwmapi.dll.UE4SS` to kill all of UE4SS. Zero persistent state: the mod mutates
two in-memory bytes on the local pawn's component only; the next clean boot is clean.

## 9. Honest v1 status

**Static-verified; never booted — the human's first run is the arbiter, and iteration is expected.**
The offset/gate/cell law is runtime-proven by the r128–r131 traces; the *mod's* use of the v4.0.0 Lua
API on this fork is new glue. The three highest-risk assumptions (falsifiers in main.lua's own
output): (1) natural re-init arrives after the write window opens; (2) `RegisterCustomProperty`
ByteProperty writes land (S4 VERIFY); (3) `OnRep_SharedAppearanceInfo` (only if explicitly invoked)
re-enters AsyncInit. UE4SS's own liveness (§4) is a *prerequisite*, not a BodySync claim. See
VERSIONS.md for the pre-declared iteration ladder before the first boot.
