# PLAN — Offline Post-Spawn Evidence Sweep

**Opened:** 2026-12-17. **Status:** ACTIVE — S0, **S1a** (359/364 channels named from the client's own log),
**S1b** (byte-side export parse, 786/786 bit-exact + 347/347 paths reproduced) and **S2 law** (wire-ordinal
announcement law + ch6 ordinal map, capture-validated — r136, 2026-12-19, `docs/wire/ReplicationGrammar.md`
§2.10) complete; the quest-cache typed-interior dig (r137) CLOSED-OFF 2026-12-19e - laws documented
(§2.11), emission parked, live server no longer sends the container;
**S3 next** for anything the interior dig doesn't need.
**Owner of:** "which replicated state does the real server push that we don't, and where does each piece
come from".
**Evidence base:** `Debugging/rpc-init-chain-2026-12-17.md` (this plan's S0 dig), the genuine capture
`AOC-ROTP/fixtures/replay_data.bin` + its decodes in `Debugging/output/`, the genuine-realm UE4SS object
dump (`GameFiles/Game/AOC/Binaries/Win64/ue4ss/Game/UE4SS_ObjectDump.txt`, 2026-11-24), the decompiled SDK
(`AOC-ROTP/docs/aoc-sdk/CppSDK/SDK/GameSystemsPlugin_classes.hpp`), and the shipped emitters under
`src/Aoc.GameServer/Protocol/Emit/`.

## Why

The appearance/identity dig closed r130/r131 with a negative result on the body route, and the r132 audit
certified zero *unknown* emitted data. Both are consistent with a fact neither program tested: **we emit a
deliberately narrow slice** — the ch19 component window's 11 regions, the ch3 post-init registry + actionbar
law, the ch6 GameState window, the pawn deltas, node/war records — while the genuine capture contains
**420,098 `ActorUpdate` bunches across 357 channels** (`Debugging/output/replay_full_decoded.json`, verified
C# walker) versus our handful. Every user-visible symptom still open (pawn sex/race/class readout, no items,
no gear on the body, no xp/level bar, empty action bars beyond the one slotted ability) is a *missing-state*
symptom, and no artifact currently says, property by property, whether that state is server-pushed,
request→reply, or client-local. Guessing at that has already cost rounds (see "Closed levers").

This plan buys that knowledge **offline**, in two independently verifiable tools, before any emission code.

## Guardrails — closed levers, do not re-open

| Lever | Status | Evidence |
|---|---|---|
| ord-4 row / preset / mirror-byte body program (`AOC_PRESET_OVERRIDE`, `AOC_W10_RACE_RPC`, `AOC_W10_SAI2_DELTA`) | CLOSED, negative | r130 body law + r131 census: every shipped sec15 row is KaeM-or-broken; mirror bytes @`0x782/0x783` have no client writer (`Debugging/ord4_reader_runbook.md`) |
| "the client never runs the character-init chain" | SUPERSEDED 2026-12-17 | see §S0-c below and the `## Superseded` entry in `docs/archive/STATUS-round-log-r131.md` |
| "the 49× node/siege request loop is starvation" | CLOSED | r108c: it is the client's refresh cadence |
| nametag 'Player' | CLOSED | r107p stale-paint root cause; name rides the ch3 BCI block |

This plan does **not** chase 3-D body/race meshes. If the sweep shows a *new* server-side route for bodies it
will be recorded as a finding and judged on its own evidence, not folded into the closed program.

## S0 — Assessment (DONE 2026-12-17)

**(a) The three-axis split is real, and the emulator has no reply leg.** `src/Aoc.GameServer/Net/GameServer.cs`
parses C→S packets for acks / channel opens / closes only (`HandleGameData`, ~line 195; its own comment notes
"without decoding bunch contents"). No reliable RPC from the client is ever decoded or answered. The genuine
client's C→S vocabulary is catalogued in `Debugging/output/client_rpc.json` (405 calls, 17 RPCs, 2026-07-31
realm session): `ServerAcknowledgePossession`, `ServerRequestClientLoad` (ch3, 3.5 b), `ServerUpdateAccountCombatSettings`
(ch6, 79.8 b), `ServerRequestStorageData` (ch78, 21.4 b), `ServerClientIsReadyToPhaseIn` (ch54),
`ServerSetPvpFlag`, `ServerSetEssentialCitizenshipWindowData`, `ServerRequestAllNodeSiegeCooldowns`, node/siege
loops ×49. Today those are answered only *semantically*, by our proactive emitters
(`Protocol/Emit/PcPostInitWindowEmitter.cs`), never by request.

**(b) The client-side storage receiver names a hard ordering dependency.**
`AAoCPlayerController::ClientReceiveStoragePayload_Implementation` (`0x6AA10A0`; pawn twin
`APlayerCharacter::ClientReceiveStoragePayload_Implementation` at `0x6C04120`) logs `"TargetStorage does not
exist on client yet!   Replication race condition!!!"` — the payload addresses a **storage object that must
already be replicated into the client's view**. Item/gear emission therefore needs a storage actor+component
export before any payload; shipping rows alone cannot land.

**(c) The init chain runs identically in our sessions — the old "0× in every generative run" is wrong.**
Phrase counts over `ClientLogs/` (108 files): `"Client Event IntrepidInitialize"`,
`"Calling RequestInitializeCharacter"`, `"Calling InitializeHUDModeForInGame"` each appear in **43 logs**,
including current runs (`AOC-prev-r106.log`, `AOC-r107p-tag-fix.log`, `AOC_5429E4D3D50D0000.log`). At that
moment ours (frame 360) and genuine (`AOC_replay.log` frame 543) are line-for-line identical, including the
client's two ch3 RPC sends at **exactly 638 and 667 bits in both sessions**. So the missing state is not an
un-initialized client; it is (i) the server's reply leg and (ii) plain missing content.

**(d) The only visible divergence at that instant, unreconciled:** genuine sends the two bunches then goes
quiet; ours continues a `Sent RPC` stream on ch3 with **monotonic +93-bit growth** (695, 788, 881, 974, 1067 …).
That is the shape of a retried request accumulating state — unidentified, and an S1/S3 target.

**(e) Trigger topology (from the IDB, complete xref sets):** `ClientInitializeCharacter` is processed only by
`sub_5D19B90`, whose only callers are `AAoCPlayerController::BeginPlay` (`0x6A8D2C0`) and the
`RequestInitializeCharacter` helper (`0x6AE6A30`, gate `sub_56F0E70(pc,0)` + once-latch at `pc+5368`), whose
only caller is the RPC dispatch thunk `0x5D457A0`. The helper's UE_LOG string appears in **no log, genuine
included**, so the *late* activation in a real session is either the server sending the Client RPC or nothing
at all. Handle **173**, parameterless (`docs/archive/INFO - V3 Block Payload Reference.md`).

**(f) Per-character constants shipped as constants (identity symptom, verified in code):**
`Protocol/Emit/Ch19WrapperEmitter.cs` writes region-955 `FGuid CharacterGuid` (wire ordinals 3–6) from a fixed
constant for every character, and `PrimaryClassId` from the hard-coded Bard constant `0x000062CEC20F5679`.
Region-955 ordinals 10/11 = Race/Gender exist in the writer but are gated behind `AOC_BCI_IDENTITY` /
`AOC_BCI_IDENTITY_WORLD` (both default OFF). Wire ordinals derived but **unconfirmed**: `ServerId`=12 (shipped as
`BaseCharFramesValue=60`; the live `CharacterInfo` has no "Frames" property), `Level`=13,
`DynamicLevelAmount`=14, `CharacterTitle`=26 — S2 must confirm these against the live property tables.

**(g) Component matrix — SDK Net-declared properties vs what the default path emits today** (read 2026-12-17;
"emitted" = as-shipped generative path, not fixture counts):

| Component (SDK Net count) | Emitted today | Gap class |
|---|---|---|
| `UCharacterInfo` (15) | ch19 region-955 + the ch3 BCI name block (r107p); Race/Gender gated OFF; Guid/class constant | identity content + gates |
| `UPlayerInfo` (21) | nothing | **unknown provenance** |
| `UCharacterCombatInfo` (15) | partial (stats bar path) | content |
| `UPlayerCombatInfo` (10) | nothing | unknown |
| `UCharacterSecondaryInfo` (15) | nothing | unknown |
| `UAoCAbilityComponent` (4) | actionbar slots law (r102b) only | ability/kit content |
| `UAoCStatsComponent` (11) | stat-bar subset | parameterization |
| `UOwnerInfoComponent` (31) | h3/h5/h6/h10 skeleton (`ComponentChainEmitter.cs`) | content |
| guild (5) / social (4) / FTUE (1) / Leveling (5) | zero/record-level | unknown |
| appearance (2) | morph struct, bit-exact (r104d) | **closed** |
| `AAoCPlayerController` (`CharacterInGameSettings` + `bCharacterInGameSettingsDirty` + `OnRep_…`) | seen in capture, not emitted | **new, unexplored** |
| GameState `ReplicatedGlobalQuestCache` (448 leaves) + `CombatSettings` (119) | node/war records only | content |

No row above is currently labelled by *provenance*, which is exactly what S3 produces.

**(h) S1a correction to the matrix — the authoritative replicated component sets.** The client's own
registrations (not the SDK) say what a real session replicates on each local channel, and how that compares to
our ch19/ch3 chains (`Protocol/Emit/ComponentChainEmitter.cs` and friends):

| Actor | Genuine replicated components (S1a) | Our session's registered set (`AOC_5429E4D3D50D0000.log`, same harvest) | Read |
|---|---|---|---|
| `PlayerPawn_C` | `AbilityComponent`, `AlignmentComponent`, `BackpackComponent`, `BaseCharacterInfo`, `Character Appearance`, `CombatInfo`, `EquipmentComponent`, `OwnerInfo`, `QuestStorageComponent`, `ResourceStorageComponent`, `RewardStorageComponent`, `StatsComponent` | **all 12 present** — but split across two channels: ch4 carries `AbilityComponent`/`AlignmentComponent`/`BaseCharacterInfo`/`CombatInfo`/`StatsComponent`/`InteractInfo`, ch19 carries `OwnerInfo`/`Character Appearance`/`Backpack`/`Equipment`/`QuestStorage`/`ResourceStorage`/`RewardStorage` | coverage OK; genuine registers all 12 on the ONE pawn channel |
| `AoCPlayerControllerBP_C` | `BP_AOCHUD_C`, `CollisionCylinder`, `FTUE Component`, `GlobalGMCommands`, `QuestConsumerComponent`, `XPTracker` | **all 6 present** | coverage OK |
| `AoCPlayerStateBP_C` | `TransformComponent0` only | ch5 (`AoCPlayerStateBP_C_…`) | coverage OK |
| `AoCGameStateBP_C` | `AoCGameModeBaseBP_C` | present, identical set | coverage OK |

**Correction (same day, after re-running the harvest over our own session):** the first read of this table -
"we export 8 of 12 pawn components; `BackpackComponent`/`EquipmentComponent`/`QuestStorageComponent`/
`RewardStorageComponent` and the PC's `XPTracker` are missing" - was **WRONG**. It came from grepping our
emitter sources for those names (`ComponentChainEmitter.cs` and friends) instead of observing the session.
Re-running `s1_log_channel_map.py` on `AOC_5429E4D3D50D0000.log` shows the client registering every one of
them from OUR exports. Component *export coverage is complete*; what is missing is **content** — the item /
currency / quest / xp values inside those components, and the `ClientReceiveStoragePayload` pushes that fill
the storages. Two smaller real differences remain: we split the pawn's component registrations across ch4 and
ch19 (genuine uses one channel), and `InteractInfo` is exported on our pawns/NPCs where the genuine local
pawn does not list it.

**Method rule this earns:** component/object existence claims come from a *session log or the capture*, never
from grepping emission sources - emission is scattered across several emitters and a name search under-reports
it badly.
## S1 — Bind the capture to actors (1 working session, offline)

Re-run the existing walker with persistence (it currently keeps almost nothing usable): the 156 MB
`Debugging/output/replay_full_decoded.json` covers **20 of 423,104 blocks** with property names and resolves
**zero actor names** (`PlayerPawn` / `AoCPlayerController` occur 0 times).

1. **Root cause of the empty names, found in code:** the reader used to capture the export section's
   `hasPath` FStrings and that code was **removed at Stage 5 (2026-09-03)** — see
   `src/Aoc.GameServer/Replay/FullReplayReader.cs:422-428` ("ExportPaths / ActorPath population (which used
   hasPath FStrings) is preserved for any future stage that re-implements export-section parsing in the
   per-bunch walker"). Measured in the shipped artifact: of 357 channels, `actor_class` is `"Actor"` (the
   engine constant) on 207, `null` on 146, and 4 are raw unresolved EName indices (`_700563456`,
   `_3242196992`, `EName[116]`, `_1736704`); **`actor_path` is null on all 357 and `net_guid` null on all 357**.
   So step 1 is to re-implement export-section parsing in the per-bunch walker (grammar: `docs/wire/ReplicationGrammar.md` §4)
   and to resolve EName indices through `ClientLogs/fname_dictionary.tsv` (851,279 names).
**Session-identity anchor (proven 2026-12-17):** `ClientLogs/AOC_replay.log` (1.37 GB, 2026-10-09, JSON-line
format) **is the same session as `replay_data.bin`** — the fixture's channel 3 open bunch is
`ch_seq 954 @ fixture_seq 14287`, and the log's first package-map line is
`UPackageMapClient::ReceiveNetGUIDBunch 3 NetGUIDs. PacketId 14289. ChSequence 954. ChIndex 3`. The log holds
2,796 `ReceiveNetGUIDBunch` lines and 1,788 `Bunch Create` lines over **359 distinct channels** (fixture: 357).
That matters because the log's `LogNetPackageMap` lines are the client's *own* decode of the very export
sections S1 needs: `RegisterNetGUIDFromPath_Client: NetGUID: ObjectId: … | ServerId: … | Randomizer: …,
PathName: …, OuterGUID: …` (plus `X has network checksum N` and `InternalLoadObject loaded <obj> <path> from
NetGUID …`), each attributable to a channel by the enclosing `ChIndex`/`ChSequence`.

**S1a — name the channels from the log (cheap, authoritative, do first).** Parse `AOC_replay.log` with a
proximity state machine (a `ReceiveNetGUIDBunch … ChIndex C` line opens a window; the following
`RegisterNetGUIDFromPath_Client` / `has network checksum` / `InternalLoadObject` lines belong to channel `C`
until the next bunch line). Output `Debugging/output/s1-log-channel-map.tsv`
(channel, order, objectId, serverId, randomizer, pathName, outerGuid, kind). Deliverable inventory:
channel → actor instance path (the `…PersistentLevel.<Class>_<n>` export) → class → component path list →
bunch count → total bits → first/last packet → destroyed. Already visible in the sample: ChIndex 3's open
registers `/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP` + `Default__AoCPlayerControllerBP_C`, i.e. **ch3 is the PlayerController**, confirmed by the client itself.

**S1a RESULTS (2026-12-17) — acceptance (1), (2) and (4) PASS.** Artifacts in `Debugging/output/`:
`s1-log-channel-map.tsv` (9,772 export records), `s1-log-guidbunch-bitpos.tsv` (2,796 export windows with
their bit lengths — the S1b oracle), `s1-bunch-actors.tsv` (2,116 RPC-bearing bunches attributed to actors),
`s1-sent-rpc-stream.tsv` (**13,691 C→S calls, 18 distinct RPCs**, with a histogram), `s1-channel-inventory.md`
(**359 / 364 channels named, 79 distinct classes**).

The complete genuine C→S vocabulary at whole-session fidelity (calls over the log's 4 attempts):
`ServerMovePacked` 12,820 · `ServerUpdateLevelVisibility` 364 · `ServerRequestCurrentSiegeSummary` 196 ·
`ServerRequestNodeSummary` 196 · `Server_RemoveLocaleFTUEs` 61 · `ServerRequestAllNodeSiegeCooldowns` 8 ·
`ServerUpdateMultipleLevelsVisibility` 4 · `ServerShortTimeout` 4 · `ServerSetSpectatorLocation` 4 ·
`ServerUpdateAccountCombatSettings` 4 · `NotifyAntiCheatState` 4 · `ServerAcknowledgePossession` 4 ·
`ServerRequestClientLoad` 4 · `ServerRequestStorageData` 4 · `UnregisterWithEACServer` 4 ·
`ServerSetEssentialCitizenshipWindowData` 4 · `ServerClientIsReadyToPhaseIn` 4 · `ServerSetPvpFlag` 2.
Everything the client asks for is now enumerated — this is the target list for the reply leg (§S4 item 5).

Two wire facts fell out, both of which S2 must respect:

* **Packet ids are a 14-bit space** — the fixture's `fixture_seq` spans 0..16383 and wraps, so arrival order
  must come from `chSeq`, never from a packet id (and any ack arithmetic must be 14-bit aware).
* `AOC_replay.log` contains **four** connection/spawn attempts (every spawn-critical RPC appears exactly 4×),
  while the fixture holds one open per channel. Naming is therefore first-occurrence-wins anchored on the
  attempt that matches the fixture (ch3 `chSeq 954` @ PacketId 14289); per-session rates are the totals ÷ 4.


| ch | actor (client-named) | actor GUID | components the client registered on that channel |
|---|---|---|---|
| 3 | `AoCPlayerControllerBP_C_2147478994` | `10341530｜60｜1860730596` | `BP_AOCHUD_C`, `CollisionCylinder`, `FTUE Component`, `GlobalGMCommands`, `QuestConsumerComponent`, `XPTracker` |
| 6 | `AoCGameStateBP_C_2147477916` | `4608｜60｜1860730596` | `AoCGameModeBaseBP_C` |
| **19** | **`PlayerPawn_C_2147476974`** | `10341538｜60｜1860730596` | `AbilityComponent`, `AlignmentComponent`, `BackpackComponent`, `BaseCharacterInfo`, `Character Appearance`, `CombatInfo`, `EquipmentComponent`, `OwnerInfo`, `QuestStorageComponent`, `ResourceStorageComponent`, `RewardStorageComponent`, `StatsComponent` |
| 193 | `AoCPlayerStateBP_C_2147470328` | `10341528｜60｜1860730596` | `TransformComponent0` **only** |

* **ch19 = the local pawn, proven**: on `Channel[3] Seq 992` the client resolved an object reference to
  `PlayerPawn_C_2147476974` (`ObjectId: 10341538`) and immediately sent `ServerAcknowledgePossession`.
  Order at spawn: possession ack → `ServerRequestClientLoad` (3.5 b, same packet).
* **Storage content is SERVER-PUSH, not request→reply.** At ch19 chSeq 970/971 (frame 543) the genuine server
  sent `ClientReceiveStoragePayload` (643.8 b) **before** any client request, and its `TargetStorage`
  reference (`ObjectId: 10341556`) was not yet registered — the real server loses that race too
  (`APlayerCharacter::ClientReceiveStoragePayload_Implementation`, `LogAoC_Inventory` warning). The client's
  class for `QuestStorageComponent` is **`ItemStorageComponent`** — one shared storage component class.
* The PlayerState owning only `TransformComponent0` independently confirms `AAoCPlayerState` replicates no
  components (corroborates the live-dump finding that refuted `PsComponentScriptPaths`).
* Population census (channel counts): `Goblin_LanguidGoblin_C` 61, `GatherableActor` 28,
  `Goblin_Gravehide_C` 26, `Node_Villager_F_C` 11 + `_M_C` 10, `AnimatedArmor_Knight_C` 9,
  `IntrepidStateIFA` 8, `Skeleton_C` 7, then FTUE discarded-weapon interactables and placed props
  (`BP_Hukaelar_Light_Torch_…`, `BP_LA_GOB_Braizer_…`) — the deep-sweep shortlist beyond the local quartet.
* Unattributed-but-real: 123 fixture channels have **no open record** in the reader while the log shows them
  opening (ch4, ch5, ch8, ch9, …) — the partial-open classification gap S1b must fix.


**S1b — reproduce the same lists from the capture bytes (the keeper).** Wire the existing, bit-exact
`PartialReassembler.StripExportSection(buf, startBit, totalBits, onExport, channel)`
(`Replay/PartialReassembler.cs:240-308`, IDA `sub_427E810` + `sub_42740F0`; gate(1)+count+entries, recursive
outer entry, FString path, optional checksum) into `FullReplayReader`'s per-bunch path, filling
`st.ExportPaths` / `st.NetGuid` / `st.ActorPath` from `onExport`. Notes for the implementation:
* `DecodeActorClassPath` (`FullReplayReader.cs:578-603`) is a **second, divergent reading of the same
  section** (it reads `NumGuids` as a plain u32 with no gate bit, and throws `pathByObj` away) — replace it
  with the shared strip, don't run both.
* `ChannelState.ExportPaths` exists but is never written, so the Task-2 post-pass
  `ClassPathFromExports(st.ExportPaths)` (`:340`) can never route — that single wiring gap is why 207 channels
  still say `"Actor"` and 146 say nothing.
* ch19 has `open_close: []` because its first bunch is classified `PartialCont` at `ch_seq 955`: open
  classification must look **through partial bunches**, or ch19 (the morph/identity window) stays unnamed
  forever. Same for any channel whose open rides a partial.
* S1a's log-derived lists are the **oracle** for S1b: assert the byte-derived GUID set per channel matches the
  log-derived set. S1b is what survives when there is no log; S1a is what proves it.

**S1b RESULTS (2026-12-17) — acceptance (3) PASS, byte-side.** Landed in the *ground-truth* walker, not the
legacy one: `GtContentPath.WalkPacket` / `WalkReplay` gained an optional
`Action<int, ContentBlockReader.NetworkGuid>? exportSink` which `StripExportSection` feeds in wire order
(entry, then again with `Path` resolved — the byte twin of the client's `RegisterNetGUIDFromPath_Client` pair).
Defaults are null, so no existing caller changes behaviour. Two tests in
`src/Aoc.GameServer.Tests/S1bExportParityTests.cs`:

* `StripExportSection_MatchesClientReportedBitPos` — joins our per-bunch `ExportBits` against the client's
  logged `ReceiveNetGUIDBunch end. BitPos` for every window: **786 bunches compared, 786 exact (100 %),
  2,162,754 bits identical on both sides**, anchor `ch3 / chSeq 954 = 3545 bits` asserted. The export grammar is
  now client-validated at whole-capture scale.
* `ExportPaths_FromBytes_MatchClientLoggedPaths` — per channel, the client-logged path set vs the set parsed
  from the capture: **347 channels with logged paths, 347 fully reproduced, 0 missing names** (byte-side saw
  359 channels, the same set S1a named from the log). ch3/ch6/ch19/ch193 anchor names asserted individually.

**Defect this exposed (open, and it matters for S2):** the *shipped* reader
(`FullReplayReader.WalkBunchContent`, `:467-519`) starts its block walk at the bunch content start with **no
export strip and no SNA skip**, while `GtContentPath` has done both since Stage 6 (2026-09-06) precisely because
"without the strip the block walk starts at the export bits and desyncs". That is why
`replay_full_decoded.json` names almost nothing (20 of 423,104 blocks) and mis-types the rest — its blocks are
parsed out of the export bytes. **S2 must be built on `GtContentPath`, not `FullReplayReader`**; the legacy
reader's dead `ExportPaths`/`ActorPath` fields and its divergent `DecodeActorClassPath` (`:578-603`, reads
`NumGuids` without the gate bit) should be deleted or re-pointed when it is next touched.

**S1c — persist arrival order.** Add the delivering packet seq to `ContentBlockRecord` (bunch seq is already
tagged via `BunchIdx`) so S2 can order property changes per actor.

**Artifact hygiene — do NOT delete.** `replay_full_decoded.json` (156 MB), `replay_full.json`,
`replay_full_pc_decode.json`, `gt_replay_full.json` (~550 MB) are derived from the same fixture by different
tests. Record `replay_full_decoded.json` as canonical + the others as derived in a
`Debugging/output/README.md`; deletion needs the user's word (they are expensive to regenerate).

**Acceptance (S1 done when all four hold):** (1) ch3 names the PlayerController, and the local pawn /
PlayerState / GameState channels are each named with an instance path; (2) ≥ 80 % of the 357 channels carry a
resolved actor or class path; (3) S1b's byte-derived export lists match S1a's log-derived lists on the
overlapping channels, with every mismatch explained; (4) the ch19 channel is identified — which settles the
open question of whether ch19's actor is the local pawn (its component blocks appear twice today).

## S1 side-result — C→S parity, our sessions vs genuine (`Debugging/output/s1-cs-parity.md`)

`Debugging/sent_rpc_compare.py` harvests the same `Sent RPC:` lines from our own generative logs
(`AOC_5429E4D3D50D0000.log`, `AOC_5429E4DE51B1008D.log`, `AOC-r107p-tag-fix.log`, `AOC-prev-r106.log`) and
diffs them against the genuine histogram. Result:

* **Our C→S framing is already correct.** Bits/call match genuine exactly on every shared RPC:
  `ServerAcknowledgePossession` 21.6, `ServerUpdateAccountCombatSettings` 79.8, `ServerUpdateLevelVisibility`
  104.2, `ServerRequestStorageData` 21.4, `ServerRequestClientLoad` 3.5, `ServerRequestNodeSummary` /
  `ServerRequestCurrentSiegeSummary` 11.6, `ServerShortTimeout` 3.5, `ServerClientIsReadyToPhaseIn` 3.1,
  `NotifyAntiCheatState` 3.6. And the cadence matches: 49 siege + 49 node requests per session on **both**
  sides (independent confirmation of r108c — it is refresh cadence, not starvation).
  So the request→reply gap is entirely on **our server side**: the client asks correctly, nothing answers.
* **Only one shared RPC differs:** `ServerMovePacked` 28.2 b/call (ours) vs 37.2 (genuine) — the client generates
  both, so the payload difference reflects a different pawn move-state, which is an S2-class question about what
  movement/mode state our pawn actually has.
* **We never send** (genuine does, per attempt): `Server_RemoveLocaleFTUEs` 15.2, `ServerSetEssentialCitizenshipWindowData`
  1.0, `ServerSetPvpFlag` 0.5, `ServerSetSpectatorLocation` 1.0, `ServerUpdateMultipleLevelsVisibility` 1.0,
  `ServerRequestAllNodeSiegeCooldowns` 2.0, `UnregisterWithEACServer` 1.0 — mostly actions our short test
  sessions never take (spectate, PvP toggle, disconnect cleanup); `Server_RemoveLocaleFTUEs` is FTUE-driven, which
  fits the missing `FTUE Component` on our PC channel.
* **We send, genuine never did:** `ServerSetActionbarSlotUseData` (16), `ServerTriggerAbility` (6),
  `ServerSetHoverTargetGuid`, `ServerSetActiveTarget`, `ServerNotifyHeldAbilityCancelled`,
  `ServerFetchDeployedVehicles` — our test sessions cast things; the genuine attempts were mostly login/idle.
  Useful as a reminder that the genuine histogram is *not* a full feature census.

Consequence for the live-boot budget: the `AOC_DUMP_CS=1` boot is still worth running (it names the
+93-bit ch3 accumulation, which is packet-level rather than per-RPC and so is not resolved by this table), but it
is no longer the only open question on the C→S axis, and the reply-handling work can start from
`s1-sent-rpc-histogram.md` without waiting for it.

## S2 — Decode `ActorUpdate` change lists against a live ordinal map (the critical path)

**Settled (2026-12-19, r136):** the walk-ordinal law is CLOSED and capture-validated — see
`docs/wire/ReplicationGrammar.md` §2.10 for the canonical statement (`CNTB c` = the ordinal of the
NEXT visit, `c=0` terminates the walk space, each space's first ordinal = its `WALK exp`; the
generated tables' CNT columns are forward-lookahead artifacts and the r99b "idx+1" phrasing was a
head coincidence). The ch6 GameState ordinal map is generated by `Debugging/v81b_ord_map_ch6.py` →
`Debugging/output/ch6_ord_map.tsv`; replaying the announced stream against the capture
(`Debugging/output/p5_ch6_archive.bin`, chain bit 3887) validates 124/127 announced ordinals at their traced
value-starts (the 3 exceptions are segment-open/container boundaries where a nested count read
absorbs the SIP slot), head `[flag 0][SIP 1]` exact. The ten BCI anchor ordinals are resolved per
carrier (§2.10 table): 8/9/10/11 = the ch3 spawn-route BCI chain (r107 live-pinned), 61 = the
region-955 announced c, 19/20/22/25/58 = the apply archive's announced c-chain; 22/25 prove the
wire ordinals follow the cooked FRepLayout order, NOT the SDK declaration order — property dumps
cannot seed an ordinal map (this retires step 1 as originally written;
`Debugging/aocplayerstate_repindex_map.json` stays flagged misderived until the decoder leans on
it). The map-derived head chain reproduces every `GameStateRootBlockEmitter` constant (1/8/16/19/
21/23/28/30/33). **Re-scoped remainder:** the 448 quest-cache "leaves" are NOT ordinal-stream rows —
the interior after the terminal SIP is exactly 32 records x 14 leaves, identical flag signature
`[5,5,5,5,5,5,5,5,2,2,5,2,2,4]`, record sizes 712..739 bits (§2.10) — one
opaque container value. S2's live decode work is therefore the `FGlobalQuestDataArray`
TYPED-INTERIOR dig (SDK `GameSystemsPlugin_classes.hpp:18343`, field 0x1D40 + the capture bytes,
the item-interior/morph-m1 precedent), NOT per-leaf names from the trace. `Level`/`DynamicLevelAmount`
(13/14) stay unconfirmed — uncaptured visits; the arbitration boot remains the check.

**r137 progress (2026-12-19)**: the typed-interior dig is underway and the element law is PROVEN -
`Debugging/r137_master.py` validates the 8-bit tag framing (`[0x80 flag|ordinal]` at value-start-8,
448/448) for 32 elements x 14 leaves from chain bit 99,867 of `Debugging/output/p5_ch6_archive.bin`,
and `Debugging/r137_shift.py` proves the SHIFTED-SCALAR law (interior 64/32-bit scalars carry
`true_bits >> 1`): RecordId/QuestLocationId recover as even ids in the
`DefaultAoCRecordConstants.json` snowflake family, ActivationStartTime as monotonic f64 seconds,
MapMarkerSize as exactly 20000.0f - SDK field mapping confirmed from the capture. Open: the
GeneralQuestMarker micro-grammar (~1000 offline variants rejected - `Debugging/r137_j9w.py` holds the
authoritative bit windows), the 92.5Kb silent gap ahead of the container, and the root-space route.
**FINAL (2026-12-19e): CLOSED-OFF.** The V82 probe ran against the live server: the quest cache is no longer
sent at all (ch6 join block = 774 bits; content moved to the `ReplicatedRecordsToLoad` Dolt fast array), and
all v81b RVAs fired identically (client build unchanged; laws frozen to the Nov capture, client-build-static).
The IDA serializer-identity route exhausted (callee values land in a UObject ctor/dtor table region; two
findings retracted). Faithful emission was blocked on the unfillable gap + unknown route anyway; our r99b
sparse ch6 matches the CURRENT live-server shape (healthy client), so emission is parked - see
`docs/wire/ReplicationGrammar.md` §2.11 for the full record. Step 2's decoder now targets the
`ReplicatedRecordsToLoad` path (candidate next program; census in `Debugging/output/v82_diag2.txt`).

1. ~~Build per-class wire-ordinal → property-name maps from the live UE4SS property tables~~ —
   SUPERSEDED by the trace/law map above (declaration order proven wrong); the UE4SS dump stays as
   the name/source-of-truth for field interiors only.
2. Write the decoder in `src/Aoc.GameServer.Tests/Oracle/` (reader-side oracle convention, per r106: no capture
   arrays in production), parsing the ch3/ch6/ch19 ActorUpdate change lists: property id, rep index, value,
   actor. The ch6 head chain + segment spaces are already fully attributed; this step now means the
   quest-cache interior record (`r137`) and any ActorUpdate change lists S3 surfaces.
3. **Acceptance test (hard gate, no exceptions):** independently reproduce the v81b BCI leaves at wire ordinals
   **8/9/10/11/19/20/22/25/58/61** (`Debugging/output/v81b_walk_table.md`,
   `v81b_walk_table_ch19_region.md`), and the ch19 972–983 / 955 law already shipped. **ch6 head
   chain DONE at r136** (`v81b_ord_map_ch6.py` prints `[OK]` for the head + 124/127 stream;
   pin it as a C# oracle test when the decoder consumes the map). If the decoder cannot
   reproduce the anchors, nothing downstream is trusted.

## S3 — The provenance matrix

Per component × property: `SERVER-PUSH` (arrives unrequested) | `REQUEST→REPLY` (arrives after a named C→S
call, with the latency and the handle) | `CLIENT-LOCAL` (never arrives, or exists before any traffic) — plus,
for every field, **the site in our emitter that would carry it** (`file:line`). Deliverable:
`Debugging/output/s3-provenance-matrix.md`. This is the artifact that turns "no items" into either "we must
answer `ServerRequestStorageData` after exporting a storage object (S0-b)" or "the client synthesizes the grid
itself" (`Protocol/Emit/StoragePayloadEmitter.cs` now implements the cracked law - `837 + 178×slots + 1095×items`, §2.9 - and ships the real item records).

## S4 — Ranked emission backlog derived from S3


Re-ranked after S1a + the correction above. The export machinery for every one of these already exists, so
the backlog is content, not plumbing:

1. **Fill the storage payloads with real item instances.** **DONE + LIVE VERIFIED (2026-12-17, r133/r134).** The client names them: Crude Mining Pickaxe, Crude
   Lumberjacking Axe and Dull Focus in the bag; Bard Hat + Adventurer's Garb/Pants/Boots worn; Rusty Scepter +
   Dull Focus main hand; Musty Spellbook off hand - with zero `Mismatch read` / `bIncompatible`. The law the r82 trap demanded is cracked and pinned in
   `docs/wire/ReplicationGrammar.md` §2.9: `valueBits = 837 + 178 x SlotCount + 1095 x nItems` (nodes at
   value bit 692, count u16 at 676, 145-bit tail), and it re-encodes EVERY captured window on both channels
   bit-exactly (`ItemStorageLawTests`), which is what makes the item-inflated length safe to declare.
   `ItemStorageTable` holds the design rows (the captured 13 Equipment records by slot + a 3-row starting
   backpack; record ids and the interior f32 transcribed from the capture, instance guids MINTED per
   character) and `StoragePayloadEmitter.WriteValueRegion` writes them; the emitter also carries the
   capture's only non-zero tail field, the resource grid `Dimension=(6,4)`. Gear on the body rides the
   Equipment storage, so the live check covers the paper doll too.
2. **`XPTracker` content on the PC** (exported, empty) - the xp/level bar, plus the `Level` /
   `DynamicLevelAmount` values that ride the BCI block (ordinals 13/14, still unconfirmed - S2 will settle them).
3. **Quest state** - `QuestStorageComponent` payload + `QuestConsumerComponent` + the GameState
   `ReplicatedGlobalQuestCache` (448 leaves); three halves of one feature, which is why no single push shows a
   quest on screen.
4. **Per-character identity constants** - the ch19 region-955 `CharacterGuid` is one fixed value for every
   character and `PrimaryClassId` the fixed Bard id; Race/Gender fields exist but ride `AOC_BCI_IDENTITY`
   (default OFF). Store-driven values + the one arbitration boot.
5. **Currencies** - visible, self-contained once they have a storage/container to ride.
6. **Reply handlers for the enumerated C->S set** (`Debugging/output/s1-sent-rpc-histogram.md`):
   `ServerRequestClientLoad`, ~~`ServerRequestStorageData`~~ **DONE + LIVE VERIFIED r135b2 (2026-12-19)** - the reliable C->S bunch head is the v45 bounded-SI FUNCTION head (not an FName), and `ServerRequestStorageData` (raw head 2254 / h177, arriving MID spawn route) now LATCHES and is answered at the route-end seam with the capture's exact reply (one plain reliable ch19 re-push of the generative ResourceStorage window, law + timing in `docs/wire/ReplicationGrammar.md` 2.9), `ServerRequestNodeSummary` /
   `ServerRequestCurrentSiegeSummary` / `ServerRequestAllNodeSiegeCooldowns`, `ServerSetPvpFlag`,
   `ServerSetEssentialCitizenshipWindowData`, `Server_RemoveLocaleFTUEs`,
   `ServerUpdateAccountCombatSettings`, `ServerClientIsReadyToPhaseIn`,
   `NotifyAntiCheatState` / `UnregisterWithEACServer`, plus `ServerMove` authority (12,820 calls in one log -
   by volume the single biggest hole). The r135 name-decode is the shared substrate: every remaining
   handler keys off the same decoded function head (r135b law - raw head 12-bit, banked + free `h<n>`
   calibration in the hunt logs, NOT an FName).
7. Guild / social / FTUE components' content; `CharacterInGameSettings` on the PC (seen in the capture, never
   emitted, and the client keeps a dirty flag + `OnRep` for it).
8. **Fix `PlayerStateSchema.cs` / `Debugging/aocplayerstate_repindex_map.json`** - both derived from
   `GameSystemsPlugin.PlayerCharacter` while the real PlayerState carries only `TransformComponent0`; and
   re-decide whether the pawn's component registrations should ride ONE channel like the genuine session
   instead of ch4 + ch19.

## Live-boot budget (kept small on purpose)

1. **`AOC_DUMP_CS=1`** on one genuine-shaped boot: dump every reliable C→S call with its function handle and
   payload — names the S0-d retry loop and supplies the request→reply table. Gate exists
   (`GameServer.cs:195`), never run against a live session.
2. **`AOC_CIC_HANDLE=173`** single clean boot (parameterless `ClientInitializeCharacter`). A wrong handle costs
   a `bIncompatible` and feeds the NetFaultState quota, so exactly one boot, screenshot, stop. The 2026-10-03
   abandonment was attributed to a stale env var, not to a verdict.
3. **One arbitration boot:** `AOC_BCI_IDENTITY=1` + a distinctive `Level` write at derived ordinal 13 — settles
   both the identity-gate question and the 12/13/14 ordinal derivation in one session. Retire
   `AOC_BCI_IDENTITY_WORLD` at the next parked deletion round; no new gates.
4. **RERUN B5** (`AOC_ARCHETYPE_DRIVE=1` + client-created Mage) is still owed from r132 and can share this window.

## Verification

Doc edits: `dotnet test src/Aoc.DocTests`. Code added by S1/S2 ships with round-trip tests in
`src/Aoc.GameServer.Tests` (fixture-free where possible; oracle-side otherwise).
