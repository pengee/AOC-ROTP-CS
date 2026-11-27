# RUNBOOK — trace r107: the PlayerState property narration (the nametag visit-ordinal pin)

**Purpose (one run):** pin the PS class's wire ordinals for `PlayerNamePrivate` by letting the
client NAME them itself. The 3D pawn nametag reads the client-local `PS.PlayerName` (r52 law);
our PS open writes nothing, so the tag shows the `'player'` default. The field IS CPF_Net
(client dump: `PlayerNamePrivate StrProperty 0x4048000100000220`) and the genuine PS-open window
(ch129, 2,360 bits, `PlayerStateGenuineStructureTests` artifact) carries NO name string at any
bit alignment — so either the genuine writes it in a window the fixture trace shows but our carve
missed, or we introduce the write ourselves. Either way the EMITTER needs the walk **visit
ordinal** (engine-space, r99b law — NOT the schema handle; cf. the PC wB chain visiting 19/53
where the field map says 13). This run reads the ordinal off the client's own narration
(PetCommandId precedent, `docs/RUNBOOK-trace-v81d.md`).

**Prereqs:** the r106 default-path confirming run has PASSED (docs/RUNBOOK-batch-r106.md) — this
trace rides the same host build; rebuild + restart + verify the `[HOST] BUILD STAMP: r106 ...` line.

## Steps

1. Fresh console. `set` must show NOTHING matching `AOC_*` / `SPAWN_REPLAY` (leftover-env law,
   2026-09-12).
2. Replay mode (fixture traffic = the GENUINE side under test):

   ```bat
   set AOC_SEND_ACK_GOODMOVE=1
   set AOC_SEND_SULV_ACK=1
   dotnet run --project src/Aoc.Server -- SPAWN_REPLAY 1
   ```

3. x64dbg (admin): launch/attach `AOCClient-Win64-Shipping.exe` BEFORE world entry (v80/v81
   timing). Import `Debugging/x64_bp_setup_v81d_prop_narration.dd64` (log-only BPs).
4. Launcher → login → play the boonthug row → wait for the host console
   `[Replay] Map load complete — starting replay now` → let the session run ~30 s past world
   entry (the PS open + early property traffic must drain), quit.
5. Save the x64dbg TraceExecLogger log as `ClientLogs/x64dbg_TraceExecLogger_v81d_prop_narration.txt`
   (Log tab → right-click → Save all; the trace is the one whose first line post-dates this run).

## Decode (offline — I do this)

```
python -I Debugging/v81d_parse_params.py
```

plus a targeted grep for the PS actor's events: `AoCPlayerStateBP_C` property-resolution lines
(`AddPropertyCmd` / SIMP / ARR* narrations name the property FName + the wire handle + bitpos —
exactly the anchor the r102 actionbar law came from).

## Decision this run settles

- **H1 — the genuine writes `PlayerNamePrivate`** (some window of the PS channel): the narration
  gives the visit ordinal + value form → implement the PS root-chain entry exactly, one live
  confirming run.
- **H2 — no such narration anywhere in the session:** the genuine name came from the real server's
  game-login state client-side; we then INTRODUCE the write — a `[1][1]` root-chain
  `[flag0][SIP visit-ord][FString SpawnProfile.CharacterName][SIP0]` on the PS open (the proven
  wB/BciFString grammar), with the visit ordinal A/B'd live (23/24 first candidates; a wrong
  ordinal = restartable desync, the LogRep line names the failing read position — fix forward).

## PASS/FAIL for THIS run

PASS = a trace file exists with the standard v81d event density (the parser's self-check prints
the actionbar table as liveness proof) and world entry was reached (the replay completed). The
verdict ABOUT THE NAME is offline work — no tag judgement is made in this run.

## VERDICT (decoded 2026-11-22 from the 11.12 trace): **H2 — the genuine never wrote the name**

The replay delivered the PS open byte-identically (client ChIndex 193, NetGUID 10341528/60/1860730596,
seq 954 exports-only 1,177b + seq 955 merged 1,453b). Inside the trace window 21:49:24..30 (58 HDR/PAY
events from the surrounding NPC/interactable opens — the BPs demonstrably live), **NONE belongs to the
PS stream**: the PS open is read as exports + SerializeNewActor and nothing else — zero
ReadContentBlockHeader, zero PAY, zero WALK/CNTB/LEAF property narration, no error. The decisive
contrast: `Goblin_Gravehide_C` ch169 opened at 21:49:23.548 on the SAME archive pointer with the SAME
merged size (tot=1453) and fired PAY@468 + HDR@468 + the full [1][1] root walk. Corroboration: a scan
of the ENTIRE 7,774,313-byte capture finds the character name in ZERO encodings (ASCII, UTF-16LE,
+1/−1 shift — the r75 obfuscation law — and capitalized). Also corrected: the r107-recon "genuine PS
window" (ch129 carve, 2,360b) is a **REMOTE player's** PlayerState (SNA actor 7638104968020412622, not
the session-family guid) — its offline block parse was never client-validated.
CAVEAT (banked): ch194 `NodeLayoutReplicator` registered `AddPropertyCmd` names with NO HDR/WALK
events — a command-tree initial-state read form exists on this build; the introduced write uses the
CNTB walk form (live-proven on this connection via the wB chain, r72b), so Run 2 also arbitrates the path.

## RUN 2 (the live ordinal A/B — implemented, gate OFF; this settles r107)

Shipped since stamp **r107**: `AOC_PS_NAME=1` arms a [1][1] actor-root block on our PS open carrying
`[flag0][SIP visit-ord][FString SpawnProfile.CharacterName][SIP0]` (the wB grammar); the ordinal ships
at **23** (jsonl net-prop count) and `AOC_PS_NAME_ORD` overrides it. No debugger needed.

```bat
set AOC_PS_NAME=1
dotnet run --project src/Aoc.Server
```

1. Rebuild + restart + verify `[HOST] BUILD STAMP: r107 ...` (the stale-host law). The sequencer
   arming line `[Sequencer] >> AOC_PS_NAME armed: ... visit ordinal 23` confirms the gate.
2. Enter world, look at the pawn's 3D overhead tag: PASS = it shows `boonthug`.
3. If the tag still reads `player` or the connection drops (wrong ordinal = restartable desync):
   the client's `LogRep` error line NAMES the property the walk landed on — the anchor to re-aim
   (see the ladder log below), then rerun with the new `set AOC_PS_NAME_ORD=<n>`.
4. PASS → flip default ON (r107b: sequencer default `AOC_PS_NAME, true`, STATUS round 107b,
   open-items row CLOSED), and note it in the r106-batch sense: baseline profile unchanged otherwise.

### A/B ladder log

- **ord=23 (run 1, 2026-11-23):** the walk was READ and the form VERIFIED (the client consumed the
  chain and complained by NAME): `Replicated property BoolProperty /Script/Engine.PlayerState:bIsABot
  has likely corrupted serialization` + `ReceiveProperties: Invalid property terminator handle -
  Handle=2` + `Replicator.ReceivedBunch failed. Closing connection.` (channel 5). ANCHOR:
  **engine walk ordinal 23 = bIsABot**. The dump's net order from bIsABot to PlayerNamePrivate is
  +5 entries (bIsInactive, bFromPreviousLevel, StartTime, UniqueID, PlayerNamePrivate — verified
  declaration order in the jsonl class dump) ⇒ **next candidate 28**; neighbors 27/29 if the
  client's error names an adjacent property. (The pre-anchor candidates 23/24 were schema/jsonl
  ABSOLUTE counts — the engine layout prefix shifts them; the anchor supersedes both.)
- **ord=28 (run 2, 2026-11-23):** CLEAN CONSUME — world entered, PS channel lived to session end,
  ZERO LogRep/BunchIsError on ch5 (the two later packet-seq 2165/2168 "corrupted packet" lines are
  the benign retransmit family, other channels) — **but the 3D tag still showed 'player'**. 28 is a
  walk slot that ACCEPTS an FString (silent StrProperty cmd = no AddPropertyCmd line, consistent)
  yet is not the tag's source: either it is a different FString (e.g. UniqueID — the engine layout
  evidently holds one net element between bIsABot and bIsInactive that the 0x20-bit dump filter
  missed), or it IS PlayerNamePrivate and the tag snapshot/cache never refreshed.
- **RUN 3 = TWO-ENTRY PROBE (AOC_PS_NAME_ORD=28 + AOC_PS_NAME_ORD2=29, rebuild — the probe code
  shipped r107+):** both slots carry the name. Outcomes:
  (a) tag = `boonthug` + clean → PlayerNamePrivate ∈ {28,29}; a 4th run dropping one entry pins
      which (then ship the SINGLE ordinal, flip r107b).
  (b) tag = 'player' + clean → BOTH slots are non-tag FStrings → ladder continues (30, then 27).
  (c) FATAL naming a property at 29 → 29 is non-FString ⇒ **28 = PlayerNamePrivate and APPLIED**
      ⇒ the problem is client-side tag refresh (pivot: post-possess timing — write the value via a
      later reliable delta bunch, or investigate the widget's binding).
  Either way one run decides the branch; the arming line prints `28+29 (two-entry probe)` as the
  fresh-build check (the stamp line alone stays r107 across probe builds).
- **ord=28+29 (run 3, 2026-11-23):** FATAL — but with NO "corrupted serialization" line: just
  `ReceiveProperties: Invalid property terminator handle - Handle=29` (ch5). 28 consumed fine again;
  **29 is not a property cmd at all — it is one PAST the class array end** (the engine read it where
  it required the 0 terminator). ⇒ 28 = the LAST net property = **PlayerNamePrivate** (UE5 declares
  it last), value APPLIED — branch (c): the tag never refreshed because it was never reading *that*
  PS instance's replicated value through a live path. THE ROOT CAUSE (same log family): our runs
  carry **ZERO `FGuidReferences ... PropName: PlayerState`** lines while the genuine session shows
  the unmapped→RESOLVED pair on the PC — **PC.PlayerState is NULL in our sessions** (the shipped wB
  chain skipped visit 19; the [0][1] PS-link path died at the r46 RPC-only law; AOC_SEND_PS_LINK has
  been default OFF since). A null PS link makes every PS-backed widget — the 3D tag first — fall
  back to the local 'player' default, hiding the correctly-written name.
- **RUN 4 (rebuild; same single env `AOC_PS_NAME=1`):** AOC_PS_NAME now ships TWO coordinated
  deliveries: (1) unchanged PS-open name write at 28 (default ordinal, ORD2 unset), and (2) the wB
  root chain gains the `[SIP 19][128-bit PS triple (RandomHash'd guid, as the ch5 open registers
  it)]` entry — the r47 live-proven OPEN-chain delivery of PC.PlayerState. Arming line must read
  `... visit ordinal 28 + wB chain carries the PC->PlayerState ref entry (visit 19)`. PASS = 3D tag
  shows `boonthug` + world alive + the AOC.log GAINS the `FGuidReferences ... PropName: PlayerState`
  resolve pair (the direct proof the link landed). If the tag still defaults, the FGuidReferences
  lines decide: present → widget-binding dig (client-side); absent → the wB chain entry was refused
  (LogRep names it). PASS → r107b: flip `AOC_PS_NAME` default ON (both deliveries together).
- **run 4 (2026-11-23, 03:43) — MIS-RIDE, leftover-env law:** the fatal was the ord-23 signature
  verbatim (bIsABot corrupted + terminator Handle=2) => the console had `AOC_PS_NAME=1` but NOT
  `AOC_PS_NAME_ORD=28` (fresh consoles lose old sets; the then-compiled default was 23). The wB
  visit-19 link entry rode this run, but the PS fatal killed the session before the
  UpdateUnmappedGUIDs pass, so the link evidence stayed inconclusive. FIX SHIPPED: **28 is now the
  compiled default** (sequencer + SpawnProfile) — RUN 5 = rebuild + `set AOC_PS_NAME=1` only; the
  arming line (`visit ordinal 28 + wB chain carries the PC->PlayerState ref entry (visit 19)`)
  doubles as the fresh-binary proof. Same PASS gates: tag shows `boonthug` + world alive + the
  `FGuidReferences ... PropName: PlayerState` resolve pair appears -> r107b default ON.
- **run 5 (2026-11-23, 04:57) — WIRE-CLEAN, LINK CONFIRMED:** default-28 + wB visit-19 entry. The
  AOC.log GAINED the genuine's exact resolve line (`FGuidReferences::UpdateUnmappedGUIDs: REMOVED
  unmapped property: Offset: 880, Guid: 16777220/60/3174109782, PropName: PlayerState`) - the
  PC->PS link is BOUND - with ZERO fatals (no ReceiveProperties FAILED / ConnectionLost; the
  corrupted-packet 7562/7565/7569 lines = the baseline benign retransmit family) and a clean
  ~60 s in-world session ending in normal shutdown. Remaining gate for r107b: the user's 3D-tag
  observation (boonthug?) -> flip AOC_PS_NAME default ON.

## PHASE 3 (2026-11-22): UE4SS live-object probe - what does the 3D tag ACTUALLY read?

Context: after RUN 5 the wire side is fully validated and the tag STILL read 'Player':
ordinal 28 = PlayerNamePrivate is PROVEN by the net-prop hierarchy count (bIsABot at
wire 23 = the live anchor, terminator at 29, PlayerNamePrivate = the last entry, +1 law);
the ch19 BCI block writes the name at the EXACT genuine slot (v81b table: CharacterGuid x4
-> CharacterName (cmd 7 / wire 8) -> CurrentBreathingTime); the PC->PS link resolves
(FGuidReferences REMOVED line at Offset 880). The nameplate class family: NameplateBase/
CombatNameplate/CharacterNameplate (widget, CharNameText -> UTextBlock) + NameplateComponent
(DefaultName StrProperty NOT replicated) + CharacterInfo/PlayerInfo (CharacterName NET,
no OnRep_CharacterName anywhere). The remaining question is CLIENT-SIDE: which field does
the widget bind, with what timing. Static digging stops at BP bytecode -> UE4SS live readout.

### Instrument status (offline work, done 2026-11-22)
- UE4SS_Signatures/FName_ToString.lua FIXED: the shipped file was the stock UE4SS example
  (legacy flag-format from a different game) -> the 2026-10-02 fatal "unable to find AOB for
  'FName::ToString'" (the ONLY missing sig - SCO/GUObjectArray Lua sigs work, Oct-2 log).
  New pattern = the 31-byte function ENTRY at RVA 0x150CFA0 (from the AGENTS runtime pair
  0x7FF65C19CFA0 @ base 0x7FF65AC90000, whose GUObjectArray line cross-validates), verified
  GLOBALLY UNIQUE on disk. Old file kept as `FName_ToString.lua.bak-20261002-formatfail`.
- New read-only mod UE4SS/Mods/R107TagProbe (enabled in mods.txt): dumps at (a) possession
  (ClientRestart), (b) every CharacterNameplate:Construct, (c) console command `r107_dump`:
  local PC/Pawn/PlayerState (PlayerNamePrivate + GetPlayerName()), all CharacterInfo/PlayerInfo
  instances (CharacterName, owner, Level, CharacterType, bHideNameplate, bIsPhasedOut), all
  NameplateComponents (DefaultName + the two widget refs + owner), all nameplate widgets
  (CharNameText text, TargetCharacter). GOES TO UE4SS.log. No writes.
- UE4SS is ALREADY live on every launch via the `version.dll` proxy (Win64 dir); with the
  sig fixed it now stays enabled. Settings: GuiConsoleVisible=1 (an overlay appears -
  harmless, 'O' toggles it). Engine console key '~' via ConsoleEnablerMod.

### Run procedure (NO server rebuild, NO env vars needed - the default path is fine)
1. Launch the game exactly like a normal run.
2. Enter the world as usual (the tag is expected to still read 'Player' - the probe is not a fix).
3. Once standing in the world: open the console (`~`; or the UE4SS overlay console) and type
   `r107_dump` <Enter>. Wait ~2 s.
4. Quit normally, then upload to AOC-ROTP-CS/ClientLogs/:
   - `AOC.log` (as always)
   - UE4SS/UE4SS.log  (GameFiles/Game/AOC/Binaries/Win64/UE4SS/UE4SS.log)

### What the probe settles (decision table)
| Observation | Verdict / next move |
|---|---|
| INFO CharacterName='boonthug' at ctor AND at console dump, widget text='Player' | widget never re-reads CharacterName (creation-time cache / BP binding to another source) -> instrument the setter path / find the BP source via Live View |
| widget text = 'Player' at ctor but ctor ran BEFORE the INFO block applied; console dump later shows CharacterName='boonthug' and text still 'Player' | pure timing/caching -> delivery must land earlier (spawn-window CharacterName write) or a refresh must be triggered |
| PlayerInfo instances' CharacterName = '' / 'Player' at the in-world dump | our BCI visit-8 write lands on a DIFFERENT component instance than the nameplate's -> retarget the block (compare ComponentOwnerPrivate chains) |
| PS PlayerNamePrivate='<name>' but a SECOND CharacterInfo lives under the PS (owner = PlayerState) with empty name | the tag reads the PS-side info component -> mirror the BCI block onto the PS |
| UE4SS.log shows the FName::ToString fatal again | the pattern was wrong for the live image -> report UE4SS.log; fallback = IDA dig on the class vtables |

### Safety notes
- The probe is read-only (property reads + UFUNCTION getters only); it does not touch the
  network path and needs no host restart.
- If the ImGui overlay is in the way during the screenshot, press 'O' (ToggleGuiKey).


## PHASE 3b (2026-11-23): UE4SS CDO hang ROOT-CAUSED + FIXED (config shipped)

The infinite 'Locating KismetStringLibrary CDO...' wait was the member-offset bug class
(UE4SS issue #1439 precedent). Proven LIVE via the x64dbg MCP on the running client: the UE4SS
log's 'KismetStringLibrary located: PTR' line gives the live UClass object; dumping
[PTR, PTR+0x280) to a FILE with x64dbg dump_memory_region and decoding with python (never
hand-copy hex strings - corrupted twice; memory_read needs literal absolute addresses) showed:

- RF_ClassDefaultObject = 0x10 (not 0x80000); CDO discriminator = [P+0x10] == classPtr AND flags 0x31.
- AOC fork layout vs the stock UE5.6 template: UObjectBase unchanged; UStruct region +0x20
  (SuperStruct 0x60, Children 0x68, ChildProperties 0x70, PropertiesSize cluster 0x78);
  UFunction/UScriptStruct +0x20; UClass head +0x20 (ClassConstructor 0xD0, ClassWithin 0x100,
  NetFields 0x120), second +0x20 insertion at template 0x108, so ClassDefaultObject = 0x150 and
  FuncMap 0x168 etc. +0x40; total object size 0x240 (next GUObjectArray slot at +0x240 - exact).
- Three structural anchors verified: the Children object's Outer == the class itself, the
  SuperStruct is a sibling class object, ClassWithin is the bootstrap 'Object' class.

SHIPPED: ue4ss/Game/MemberVariableLayout.ini = full 5.06 template copy with [UStruct]/[UClass]/
[UScriptStruct]/[UFunction] rewritten (51 members). The custom-config folder is literally named
'Game': UE4SSProgram.cpp matches a root dir whose name == (exe dir).parent()^3 - for
GameFiles/Game/AOC/Binaries/Win64 that is 'Game'. When it exists, the working dir moves there:
settings, LOG and object-dumper output now live in ue4ss/Game/ (fresh log = ue4ss/Game/UE4SS.log).
Game/UE4SS-settings.ini = root copy with bForceGUObjectArrayForIteration=false and
ModsFolderPath pinned to the absolute root Mods dir (mods keep loading); Game/UE4SS_Signatures/
mirrored (sigs are working-dir scoped). Root UE4SS-settings.ini experiment reverted to false.

RUN (unchanged probe flow, new log path): quit client + detach x64dbg -> normal launch
(version.dll auto-loads UE4SS; no x64dbg needed) -> UE4SS console must show the CDO line PASS
('KismetStringLibrary CDO located' or silent progress past it) + the Lua mod start lines
(R107TagProbe) -> join the emulator session, enter world -> engine console (~) 'r107_dump'
-> upload ue4ss/Game/UE4SS.log + AOC.log.
Triage: 'No specific game configuration found' again -> the Game dir name/position is wrong;
mods missing from the log -> ModsFolderPath line; a Lua scan 'unable to find AOB' ->
Game/UE4SS_Signatures mirror missing. If property reads later return nil/garbage while init
passes, the FField/FProperty region needs the same live treatment (deliberately left unshifted).


## PHASE 3c (2026-11-23): 18:54 crash ROOT-CAUSED (NOT the ini) + fix shipped

The ini was EXONERATED live: from the running (UE4SS-off) client I walked the live GUObjectArray
(Objects field = chunk-pointer array; FUObjectItem = chunk_base + 0x8 + 0x18*i, Object at item+0)
and pulled REAL UFunction objects straight out of a class FuncMap (TSet stride 0x18 =
{FName, UFunction*, next-hash}). UFunctions are packed at 0x100 stride and the verified layout is
FunctionFlags 0xD0, NumParms 0xD4, ParmsSize 0xD6 (equals UStruct PropertiesSize on every sample),
ReturnValueOffset 0xD8 (0xFFFF exactly on the void function), FirstPropertyToInit 0xE0,
EventGraphFunction 0xE8, EventGraphCallOffset 0xF0, Func 0xF8 (the unique image-code pointer,
32/32), total 0x100 - identical to the shipped ini values.

Actual crash cause = stock config vs the fork's vtable shift: the faulting UE4SS instruction loads
the settings byte FExecVTableOffsetInLocalPlayer (=0x28 stock default - the exact constant in the
disassembly) and dereferences a ULocalPlayer vtable slot that the fork shifted -> NULL -> AV read
of [8]. The stock mod set (ConsoleEnablerMod / CheatManagerEnablerMod / EventViewerMod / ...) was
enabled and mod start is what stepped on it. Separately: UE4SS's own discovery logged
'ProcessEvent address' and 'ProcessInternal address' = WRONG functions on this fork (the
ProcessInternal value is literally some UFunction::Func native body) - so RegisterHook-style
Lua features stay unavailable; the probe needs none of them.

SHIPPED (fix package): Mods/R107TagProbe (the probe, first real write to disk - it had never been
placed before); mods.txt trimmed to R107TagProbe only (original saved mods.txt.bak-20261123);
Game + root UE4SS-settings.ini [Hooks]: HookProcessInternal / HookProcessLocalScriptFunction /
HookCallFunctionByNameWithArguments / HookLocalPlayerExec / HookAActorTick / HookProcessConsoleExec
= 0 (kept: EngineTick, BeginPlay, EndPlay, LoadMap, InitGameState, UStructLink);
dwmapi.dll proxy restored (UE4SS active again).

RUN: detach x64dbg + close the client completely -> normal launch (no flags) ->
UE4SS.log (ue4ss/Game/UE4SS.log) must show 'Found configuration for game: Game' +
'R107TagProbe loaded' and NO crash dump -> join the emulator session, enter the world ->
press the UE4SS overlay console key 'O' (the game '~' console mod is disabled now) -> type
r107_dump <Enter> -> wait ~2 s -> quit -> upload ue4ss/Game/UE4SS.log + AOC.log.
Triage: crash again -> compare the last UE4SS.log lines (every hook install prints one);
no 'R107TagProbe loaded' line -> mods.txt path check; console does nothing -> verify the
overlay rendered (press O once more, screenshot).

UPDATE 21:30 (same day): first retest (21:19) = client CLOSED IMMEDIATELY, no new UE4SS.log,
no AOC LogExit, no WER event, no UE4SS dump -> config-parse abort BEFORE the buffered log ever
flushes. Cause = MY patch had appended an inline comment to the [Hooks] SECTION-HEADER LINE of
Game/UE4SS-settings.ini. Fixed (comment moved to own lines; whole-file syntax scan clean; also
HookUObjectProcessEvent=0 - its discovered target is a bogus function on this fork and a detour
there detonates at runtime). LESSON: UE4SS-settings.ini section headers must stay bare; a parse
failure = silent immediate exit with NO log. Fresh crash-attempt AOC.log archived to ClientLogs
(2026-11-23 21:19 run; previous session kept as AOC-prev-r106.log). Retest now.

PHASE 3d (2026-11-23 21:38 run): ini syntax FIXED -> everything healthy through mod load: log shows
R107TagProbe loaded + Event loop start, then the process died with a SECONDARY crash
(VCRUNTIME140+0x1c4e4, Rbp=-1, reading 0xFFFF..; primary lost; main thread; zero UE4SS frames in
the captured deep stack window; the deep window is filled with one engine function 0x1528DC0
repeating every 0x40 + the image entry return). Timing = right at engine renderer bring-up after
event-loop start -> prime suspect = UE4SS ImGui/DX overlay (GuiConsoleEnabled=1) hooking the
swapchain. MITIGATION SHIPPED: GuiConsoleEnabled/Visible = 0 in both settings files; the probe now
also registers a KEYBIND (F10, hopped to game thread via ExecuteInGameThread EngineTick mode -
HookEngineTick resolves fine on this fork). Console command r107_dump remains registered as a
second trigger.
RETEST: normal launch -> enter world -> press F10 once -> quit -> upload ue4ss/Game/UE4SS.log +
AOC.log. If it STILL crashes at startup: run the client UNDER x64dbg (attach or File-Run, just
let it run; when x64dbg breaks on the access violation, LEAVE IT PAUSED and tell me - the x64dbg
MCP lets me read the primary exception, full stack and module frames directly).
