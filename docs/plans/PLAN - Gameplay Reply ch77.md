# Plan: Gameplay Reply (ch77 design-actor state)

> **Status:** **CLOSED 2026-12-08 (r120) — G2-4 DONE: `AOC_CH77_GENERATIVE` FLIPPED DEFAULT ON after the r119 LIVE PASS. THE COOLDOWN ARC, RESOLVED: the r119 EXCAVATION recovered the genuine shared clock VERBATIM from the capture (all 8 h260 ClientSetTime pushes: period 120.0 s, sync = SERVER WORLD-UPTIME seconds ~15.06e6 rate 1.0, game = 9.0 x sync + 39,389,244.94; the capture holds NO genuine CooldownInst rows — the replay session never entered a cooldown), and the ONE-CLOCK LAW (every timestamped field — h260 x2, ch6 GameState ord23, CooldownInst doubles — rides ONE `World/SharedWorldClock.cs` at the genuine scale) made `end - clientNow == duration` land: the r119 run (SECONDS=120) displayed a TRUE 2-MINUTE cooldown with a baseline error profile. The decade of dead clock rungs (epoch/boot/sync-uptime/filetime/... r111i-r118) was pushed-clock SCALE, never the mechanism; the x64dbg read-BP arbiter was never needed. LAWS FINAL: KEY = the CLIENT'S OWN design AbilityId (r113); LOCKOUT = server duration, enter + reset exactly (20/60/120 s proven); CLOCK = the shared world clock at genuine scale, re-pushed every 120 s (genuine period). Kill-switch AOC_CH77_COOLDOWN_CLOCK (world default; bootwall/boot/sync/epoch/bracket/ladder A/B rungs kept) + AOC_CH77_GENERATIVE=0 (full baseline). Non-blocking backlog: the true design cooldown seconds (8 s = the client-native sweep; only the SECONDS knob, no law) + bar-cooldown coverage beyond Quick Wit. Full trail: docs/RUNBOOK-batch-r111.md (r111-r120).** G2-2 identity half stays CLOSED-STABLE (r111e: closer 1533 bits,
> SerializeNewActor END Channel:77 = PlayerPawn_C_* on our mint; the r111d crash detour left the
> two banked laws of §2.8). ARCHETYPE = FINAL: pawn CDO + 2 km geometry (do not re-litigate;
> §2.8 header warning).
> Content model (b) SIGNED OFF by the user 2026-11-29: identity window + per-cast stat deltas;
> 958/map sparse-omitted.**
> Program goal: make ability presses have SERVER-AUTHORITATIVE effects by emitting OUR OWN ch77
> design-actor window (the genuine's gameplay-state channel) 100% generatively, then writing
> stat-effect deltas per cast. Successor to the r58-r63 ability-reply REPLAY, which is DEAD
> (2026-11-08 calibration: captured component checksums -> NetChecksumMismatch FATAL) and was
> moved to the test Oracle at G5 — nothing from the replay bytes ships.
> Law pins shipped with this kickoff: `src/Aoc.GameServer.Tests/Ch77GameplayReplyLawTests.cs`
> (8/8 since r111f) — every fact below marked PINNED is asserted there.

## 1. Why this is the next milestone

The default path is a stable in-world baseline (r110b): correct model, live stat bar, action bar
with Quick Wit CASTABLE (r102b law-form), nametag, appearance, world-state fidelity — but every
spell effect is CLIENT-LOCAL. The genuine server answered casts by streaming state on channel 77:
a dedicated actor channel carrying the character's replicated gameplay components (Stats, Ability,
Leveling). We emit nothing there. This is the last known functional gap in the single-player loop.

The genuine servers are SHUT DOWN (user, 2026-11-28): all evidence is the existing fixtures +
traces against OUR emulator. Fortunately the r55-r63 era captured the complete genuine ch77
window (one partial pair, 2793 + 6905 content bits) and its reader-side forensics.

## 2. THE WINDOW (fixture anatomy, all PINNED unless marked)

Two reliable bunches on ch77 (channel name EName[102] "Actor"), `Debugging/output/
ch77_genuine_framing.txt` + the r58 true-start sweep (`ch77_bunches_v3.txt`):

| seq | role | bits | shape |
|-----|------|------|-------|
| 954 | partial-initial, OPEN, PME | 2793 content (51 b header) | `INIT` |
| 955 | partial-final | 6905 content (49 b header) | `CLOSER` |

- **INIT = the COMPLETE NetGUID export section** (gate 0 + count 6 + six entries): the components
  `592 AlignmentComponent`, `594 InteractInfo`, `596 BaseCharacterInfo`, `598 CombatInfo`,
  `600 AbilityComponent`, `602 StatsComponent`, each outer-chained to the design actor
  `586|60|0x6EE87EE4` — all ids under the GENUINE session family `60|0x6EE87EE4`. ANSI export
  paths parse it bit-exact end to end (the r56 "FName-indexed paths" note is OVERTURNED for this
  section; it came from a v1 extraction with wrong framing). PINNED.
- **CLOSER head** = the raw 128-bit design-actor guid `586|60|0x6EE87EE4` @0, then the captured
  archetype slot @128..255 (`0x1CB486316E8BBB21` — the genuine's unreplayed registration; the
  r59 remap forensics target). PINNED. (The semantic tension — initial carries bOpen yet the
  SNA rides the closer — is open question Q5.)
- **CLOSER @3264: the StatComponent(602) FastArray delta** — r36 header law, dead-exact:
  `[u32 alloc=25][u64 0][u32 changed=9]` + nine 128-bit elements
  `[u32 elementKey][u64 subject id][u32 value raw bits]` tiling 3392..4544. PINNED.
  - keys 17..25, write order 17,19,18,20,21,22,23,24,25; the non-spell rows are two-subject
    PAIRS (same value, same subject guid HIGH half, low nibble 8/9); values 56.36576, 140.75,
    1.05, then **24/25 = +1.0/-1.0 on design-family subjects** (`0x5429E7C0562F018E` /
    `0x5429E594439B0079`) = the spell APPLY then REMOVE (r53-F, now bit-verified).
  - LIVE PROOF IT WORKS: the r63 calibration run APPLIED these delta writes on the real client
    (`StatInt32InstRep` 9 new + `StatFloatArrayInstRep` 1 new) — the fatal was ONLY the captured
    component identity, not the delta grammar.
- **CLOSER @4805: the ULevelingComponent re-create** (sub 958, class `0x4487050C8BBC876F`,
  bOuterIsActor=1, payload SIP 1823 -> ends EXACTLY at the bunch end). PINNED. The genuine's own
  stream shows a DELETE-958 then re-create (its component pre-existed the window — state we never
  have; our emission CREATES fresh, so the r70 sparse-FastArray precedent applies).
- **Inside the 958 map payload (5082..6905): a 152-bit-stride design-id record family** — four
  consecutive `0x5429E4B16EDx` rows bit-verified (5179/5331/5483/5635). PINNED. The INTERIOR law
  is unknown (Q1).
- **Cross-channel tie:** design id `0x5429E57211280029` (the v81c spawn-region node #2 register,
  already shipped live in our r108 node push via `WorldStateRegistry`) rides the closer @2727.
  PINNED — an authored reply can key against `WorldStateRegistry` / `LevelingDesignMaps`, no new
  id table needed.

## 2.5 THE r111 LIVE RESULT (2026-11-29): window PERFECT, archetype VISIBLE

The r111 gate-ON run (`ClientLogs/AOC.log` 23:10): ch77 `Created channel 77 of type Actor`; INIT
`Received New partial bunch. It only contained NetGUIDs`; closer `Completed Partial Bunch ...
NumBits Total: 1533` (our exact emitted size); `SerializeNewActor END ... PlayerPawn_C_2147474203
| ObjectId: 16777242 | ServerId: 60`; ALL SIX components resolved by their real classes
(CharacterSecondaryInfo/PlayerInfo/PlayerCombatInfo/AoCAbilityComponent/AoCStatsComponent +
AlignmentComponent). ZERO ch77 errors; error profile = baseline. **The checksum-0 law, the
export/registration chain, the SNA form and the stably component-block form are LIVE-PROVEN.**
The ONE artifact: the design actor RENDERED as a second unarmored 'Player' pawn (the pawn CDO is
a visible Blueprint class) — the genuine never shows its design entity.

## 2.6 THE DESIGN-CLASS IDENTITY (r111c forensics, all offline)

> **SUPERSEDED IN PART by §2.7 (2026-11-30):** the "CLIENT-KNOWN STATICALLY / client-keyed mint"
> theory is DEAD — the r111c run proved the ECHO LAW and the genuine log produced the exact
> identity. The 11-actor forensics and the SDK component-member analysis stand.

- The genuine archetype `0x1CB486316E8BBB21|0|0` (static class-constant form) is referenced by
  **11 actor SNAs in the July capture** (ObjectId family 60|0x6EE87EE4: 560, **586**, 750, 802,
  828, 880, 3376, 3402, 3428, 3454, 3610 — 586 = our ch77 design actor, hit #10), EVERY one in
  level `0xE42F6AFE6AC5E219` (= the Verra PersistentLevel constant) with NORMAL coordinates
  (586's own transform: (-779599.8, 621763.7, 15926), rot yaw 90 — ~55 m from the pawn spawn).
- **No wire registration for the archetype exists ANYWHERE in the capture** (full byte-scan; the
  11 hits are all SNA headers actor|archetype|level) -> the class is CLIENT-KNOWN STATICALLY —
  the same family as the `/Script/GameSystemsPlugin.ResourceStorageComponent` mint
  (11144499416456600109|0|0, byte-identical across sessions). The IDA mint dig
  (RegisterNetGUIDFromPath_Client sub_427EF30 -> sub_14FE830 -> FName-hash chain) shows the
  client keys /Script paths on its own deterministic ObjectId; plain CityHash64/FNV/Murmur/xxHash
  over the path were all REFUTED against the two known pairs (the exact mixer is unconfirmed).
- The invisibility therefore comes from the CLASS, not the level/position: the SDK dump puts the
  six component members (AlignmentComponent/AbilityComponent/StatsComponent/
  CharacterInformationComponent/CharacterCombatInformationComponent/
  CharacterSecondaryInformationComponent) on C++ **`BaseCharacter`**, inherited by
  **`PlayerCharacter`** and `AutonomousPlayerCharacter` (`/Script/GameSystemsPlugin`). A bare C++
  character CDO carries NO skeletal-mesh ASSET (the BP/runtime supply it) -> spawning it renders
  nothing while all six stably-named subobjects still resolve (constructor-created names — the
  same ones the client resolved in the r111 run).
- **r111c (shipped)**: INIT export section += the CLASS-REVEAL trio (module + `PlayerCharacter` +
  `BaseCharacter` leaves, the r61 chain form) — the client logs its own mint for each; the
  design actor spawns `GhostAltitudeOffset` = 2 km UP meanwhile (no movement stream = the proxy
  stands still, r111-observed). **r111d**: if a revealed mint == 0x1CB486316E8BBB21 -> the
  registry archetype becomes that constant and the reveal chain STAYS in INIT (it registers the
  class before the SNA resolves it — the r61 ordering precedent); the transform may then return
  toward the genuine near-spawn form.

## 2.7 THE ECHO LAW + THE GENUINE IDENTITY (r111c RUN 2026-11-30, Q9 CLOSED)

**THE r111c RESULT.** Clean run (user: "consistent with the expected 'normal' state"; profile =
baseline, ch77 closer completed at 1533 bits again). The reveal produced DATA, but not the data we
predicted:

- **THE ECHO LAW (new, replaces the mint-law interpretation for /Script paths):** the client's
  `RegisterNetGUIDFromPath_Client` registers a not-yet-known path under the SERVER-DECLARED
  ObjectId VERBATIM. Our leaves logged back `5884483732493103361`/`5884483732493103362` = our own
  `0x51A9E2C701D0F101/F102` declarations. Corollaries: (a) there is NO client-side path-hash mixer
  — the "byte-identical determinism" of every historic "client mint" is OUR OWN constancy (or, in
  the r41-r63 era, the splice-replayed genuine streams): `5139539887107604481`
  (`0x4753504C00000001` = "GSPL"+1) is `SpawnEmitters.GameSystemsPluginModuleObj`,
  `158953490572197689` is `AssetStrings.GmCommandOuter`, and `11144499416456600109` is
  `ResourceStorageBind.ClientClassObjId` ("identical to the captured header" per its own comment).
  (b) WE can mint ANY client-loadable path at ANY ObjectId — a first-class capability (this is
  exactly what the r61 LevelingComponent class-chain always did). (c) A path registered twice
  (ours + someone else's) is tolerated (the client logs both; the module shows 3 registrations
  per session).
- **THE GENUINE ARCHETYPE IS IDENTIFIED (Q9 CLOSED):** the genuine-session client log
  `ClientLogs/AOC_replay.log` (2026-10-09, frame 543) logs
  `RegisterNetGUIDFromPath_Client ... ObjectId: 2068425675736070945 | 0 | 0, PathName:
  Default__Node_Villager_F_C, OuterGUID: 10364690816643129101` then
  `InternalLoadObject loaded Node_Villager_F_C /Game/DesignAssets/Population/NPC/PCRaces/Node/
  Filler/Node_Villager_F.Default__Node_Villager_F_C`. The ch77 "design actors" are instances of
  the **population-NPC villager Blueprint** `Node_Villager_F` (consistent with `LogAoC_Population`
  / the Puppets system, and with 11 mesh-bearing actors at normal Verra coordinates). The July
  capture's missing registration = the export bunch simply lies outside the captured window (the
  Oct-9 genuine log carries it).
- **THE EMULATOR DEVIATION (deliberate, documented):** copying the genuine = spawning villager
  NPCs with meshes beside the player (the genuine population system's job, not the reply's). The
  design actor's class instead = the meshless C++ `BaseCharacter` — registered by OUR INIT
  class-registration exports at `0x51A9E2C701D0F102|0|0` (ECHO LAW), resolved before the SNA
  (r61 ordering), and the r111c run PROVED the client accepts both the registrations and the
  chain form. CDO has no skeletal-mesh ASSET -> renders NOTHING; all six stably-named component
  members still resolve (§2.6 SDK analysis).
- **r111d SHIPPED:** `GameplayActorRegistry.ArchetypeGuid` -> `BaseCharacterClassObjId`; ground
  coords restored (the 2 km mitigation retired — the run's visual check IS the invisibility
  test); `BuildClassRevealExports` renamed `BuildClassRegistrationExports` (now LOAD-BEARING —
  NEVER renumber the two leaf ObjectIds). Marker `GENERATIVE r111d`. Fallback (one line) if
  `Unresolved Archetype`/`Failed to load path name` fires: revert to `PawnArchetypeObj` +
  re-apply the altitude.

## 2.8 THE r111d CLIENT CRASH + THE REVERT (r111e, 2026-11-30) — read before any archetype experiment

**THE RUN.** r111d (archetype → echo-law-registered `BaseCharacter`, ground coords) CRASHED the
client during world entry (user report + minidump
`%LOCALAPPDATA%/AOC/.sentry-native/reports/de274fcc-….dmp`, triaged with the new
`Debugging/mp_triage.py` / `Debugging/mp_stack.py`).

**THE EVIDENCE (log + dump):**
- ch77 INIT (NetGUIDs-only) + closer (1533 bits) both PARSED (`Completed Partial Bunch. Channel: 77`).
- The ECHO-LAW registration RESOLVED: `InternalLoadObject loaded Class
  /Script/GameSystemsPlugin.BaseCharacter from NetGUID <5884483732493103362|0|0>` — §2.7's
  mechanism is SOUND; that part of the plan worked.
- Then NO `SerializeNewActor END` line (printed in r111/r111c) — the client died INSIDE actor
  construction. Minidump: `EXCEPTION_ACCESS_VIOLATION_READ` of `0xFFFFFFFFFFFFFFFF` at
  `AOCClient-Win64-Shipping.exe + 0x269B8DE` — inside `sub_269B8C0`, a component/render-init helper
  (reads rotator-ish fields at `this + 0x1A8` / `this + 0x1B8`, wraps 360° angles, tail-calls
  `sub_3EB1F10` with `this + 0x118` / `this + 0x120`) dereferencing a garbage `this`. Stack frames
  (scan) run through
  `InternalLoadObject` (`sub_42740F0` return sites) — construction-time, not tick-time.
- Sentry screenshot + envelope in `.sentry-native` (crash 02:31:23Z; last engine output = montage
  warnings, unrelated baseline noise).

**THE LAWS (banked):**
1. **BARE-C-CHARACTER-NETSPAWN LAW:** the client cannot construct a net actor whose archetype is a
   raw native class (`BaseCharacter`) — the genuine never does it (all 11 genuine design actors use
   a BLUEPRINT CDO, `Default__Node_Villager_F_C`; BP subclasses supply what the native
   construction/render-init path assumes). The pawn CDO `Default__PlayerPawn_C` (also a BP class)
   remains the ONLY construct-proven archetype. The raw-C++ invisibility route is DEAD; a BP route
   (e.g. the genuine villager) means eager /Game asset loads (r42/r45 corruption risk) — not worth
   it while the geometry solution holds.
2. **STABLY-NAMED BINDING LAW:** our six component blocks are `bStablyNamed=1` and carry NO class —
   they BIND TO THE OWNER CLASS'S CDO SUBOBJECTS BY NAME (r34b's `Stably named sub-object not
   found` error is the failure mode). Host class must therefore be BaseCharacter-derived (or the
   blocks converted to the r61 dynamic class-carrying form — future work, only if we ever want a
   non-character host).
3. Geometry solution RESTATED: pawn CDO + 2 km altitude = the r111c user-verified "normal state".
   ZERO-SCALE (degenerate render state kills the mesh, proxy-safe in theory) was considered and
   DEFERRED as unverified (transform math divides by scale elsewhere; not worth a burned run — the
   altitude already delivers).

**r111e SHIPPED = exact r111c geometry restored** (pawn CDO + 2 km + scale 1 + 6-export INIT; the
class-registration trio removed as no-longer-load-bearing). Confirmation run owed; expected result =
r111c result. Then G2-3 — the delta path is component-GUID-targeted and archetype-independent, so
this detour does NOT block it.

## 2.9 r111e LIVE CONFIRMATION PASSED (2026-11-30) — IDENTITY HALF CLOSED-STABLE

User run stamp r111e: "client behavior was consistent with the expected 'normal' state." Log proof:
zero fatal families, `Bunch.IsError` 6 = baseline, ch77 closer `Completed Partial Bunch ... Total:
1533`, `SerializeNewActor END ... Channel: 77` = `PlayerPawn_C_2147474099` at our design-actor mint
`16777242|60` (the client names the instance after the archetype class - the construct-proven pawn
CDO). The identity half of model (b) is DONE: window + registration law + archetype + geometry are
FINAL (§2.8 warning applies to any future archetype experiment). The gate stays DEFAULT OFF until
G2-4 flips the whole model-(b) feature (a window without deltas has no user-visible value).

## 2.10 G2-3 THE 602 DELTA LAW + PULSE EMITTER SHIPPED (2026-11-29, r111f) — Q2 CLOSED

The Q2 walk (fixture closer bits 3095 -> 4805, production readers, pinned by
`Ch77GameplayReplyLawTests.Payload_of_the_602_block_is_the_r90_property_stream_to_the_block_end`):

- **Block** = `[hasRep 0][isActor 0][raw-128 602 guid][bStablyNamed 1][SIP(payloadBits)]` — the
  SAME form our closer's identity blocks ship, only with a non-empty payload.
- **Payload = the r90 Stats property stream** (`StatsStreamEmitter`/`BaseCharacterStatOps`
  grammar, same component class, ch19-proven): `[SerializeInt(handle, 24)][SIP(windowBits)]
  [window]` per entry, NO terminator. Fixture: handle **6** -> SIP 1281 -> window 3263..4544;
  handle **10** -> SIP 241 -> window 4564..4805 = flush with the block end (the 958 block head).
  THE ~22-bit "mystery container" = the 21-bit entry framing (5 SI + 16 SIP) + the window's
  leading bit; the "261-bit tail" = the h10 entry.
- **Window** = `[1b =1][u32 AllocCount][u32 0][u32 0][u32 NumChanged]` + NumChanged x
  `[u32 key][u64 design-record][f32 value]` (h10: u16 tail instead of f32). The 1b is LEADING:
  the dword alignment (alloc @3264, ops @3392) forces 1 + 4x32 before the ops. r90's "trailing
  delta-kind bit" is the SHIFT-EQUIVALENT reading of the same 129-bit header — the shipped ch19
  wire is byte-identical to its capture either way, so ch19 is untouched; only FRESH windows built
  from constants must place the bit first (documented in the emitter).
  Independent confirmation: the fixture h10 record decodes to `0x5429E401E1D60000` — r90's OWN
  captured h10 design key (same component, same key, different session).
- Client side: the IntrepidRepKeyComponent wrapper readers (`sub_5C59110` family, stats
  instantiation; foliage cousin `sub_33CD100`) read the four u32 header fields with the
  `GetMaxNumberOfAllowedChangesPerUpdate` cvar bounds, then consume ops to the SIP-bounded window
  end (window-exhaustion law, r90). A/D are bookkeeping — advisory to the client.

**SHIPPED (gate `AOC_CH77_GENERATIVE`, still DEFAULT OFF):**
`src/Aoc.GameServer/Protocol/Emit/GameplayStatDeltaEmitter.cs` — ONE plain reliable ch77 bunch per
detected cast (the r110-live-proven plain-bunch form): our StatsComponent block (the closer's
mint — one guid one client object) + one h6 window carrying the genuine closer's OWN spell pair in
the genuine order: APPLY `+1.0f` at record `0x5429E7C0562F018E` (key 24) then REMOVE `-1.0f` at
record `0x5429E594439B0079` (key 25), alloc bookkeeping 25, changed 2. **SEMANTICS = transient
pulse, net-zero** — no fabricated durations, no cooldown authority (the recommendation the user
received; a sustained-effect upgrade would be a single `+v` window + timed `-v`, only once a
genuine sustained record is ever observed). Wiring: the sequencer arms the session
(`ClientSession.Ch77StatsComponent` = the StatsComponent mint triple) when the window is sent; the
GameServer detector fires per `BC 73 0F F1` hit via `NextReliableChSeq(77)` +
`ReliableDelivery.SendReliable` and logs `>> ch77 stat-effect pulse GENERATIVE r111f`. Offline
arbitration: `GameplayStatDeltaEmitterTests` 3/3 (header flags, block walk to the EXACT bunch end,
stream + window re-parse with zero slack, net-zero pin) on top of the G2-2 walks.

## 2.11 THE r111f LIVE RESULT + THE COOLDOWN LAW (2026-11-30, r111g) — Q3 CRACKED

**r111f LIVE (user run, `ClientLogs/AOC-r111f-pulse.log`): plumbing PASSED, semantics OVERTURNED.**
Every pulse bunch parsed clean client-side (`LogNetFastTArray` `Received [25/0]`; first press
`New. ID: 24` + `New. ID: 25`; later presses `Changed. ID: 24 -> Idx: 0` with the SAME values =
idempotent re-assert — the pulse was EXONERATED as corruption); error profile = baseline. But
QuickWit was castable ONCE, then the bar sat at max 8 s — and this is the FIRST round the cooldown
UI engaged at all (baseline pre-ch77 runs spammed casts freely): the ch77 gameplay view made the
client treat casts as server-authoritative, and we confirm nothing.

**Root cause (SDK, `GameSystemsPlugin`):** the bar sweep's truth-source is
`UAoCAbilityComponent.Cooldowns` (`FCooldownInstArray`, Net @0x630 — the net member right after
`KnownAbilities` @0x620), with RepNotifies OnPostReplicatedCooldownAdd/Change/Remove.
`FCooldownInst` (0x38): `AbilityGuid i64 @0x10`, `bCooldownTriggered bool @0x18`,
`InitialCooldown f32 @0x1C`, `CooldownSynchronizedStartTime double @0x20`,
`CooldownSynchronizedEndTime double @0x28`, `Charges i32 @0x30`; `bExpiredOnClient @0x34` +
`EPredictedCooldownState PredictionState @0x35` are **RepSkip — never on the wire**. The cast's
PREDICTED entry resolves only when the server entry replicates; without it the sweep freezes at
max. The 602 stat pair is the closer's **SESSION-START SNAPSHOT** (`FStatInt32InstRep {i64 Record;
FStatPackedInt32 Value}` = plain stat rows) — r104's snapshot-form lesson relived: a value present
in the closer is not a cast recipe.

**THE COOLDOWNS DELTA LAW (client's own reader — IDA clones of the generic FastArray delta
serializer: `sub_1D43620` generic, Cooldowns instantiation `sub_59D0030` -> `sub_59D6960`; log
tells `Received [A/B].` / `Read NumChanged: %d NumDeletes: %d.` / `New. ID: %d. New Element!` /
`Changed. ID: %d -> Idx: %d`):** the SIP-bounded window is
`[1b =1][u32 A Max][u32 B][u32 C NumDeletes][u32 D NumChanged]` + **C x [u32 deletedElementId]
AFTER the four u32s, BEFORE the ops** + D x `[u32 elementId][element struct]` consumed to WINDOW
EXHAUSTION. ElementIds are SERVER-ASSIGNED (client tracks MaxAssignedId = max(existing, received);
deletes resolve through the client's rep-id hash -> `OnPreReplicatedCooldownRemove`). C/D are
cvar-bounded (`GetMaxNumberOfAllowedChangesPerUpdate`) — over-bound = truncation warning, and the
SIP bound keeps any element-layout error CONTAINED to this property (never a stream desync).

**TARGETING (the one law-form-only emission in this program):** r111g aimed at OUR ch77 **600
AbilityComponent** — the genuine 600 carried **payloadBits = 0** (new closer-walk probe:
600@2956..3095; geometry 598@2799 h=20 sip=0, 602@3095, 958@4805->6905). **No genuine Cooldowns
capture exists anywhere** — the window above is built from the reader clone alone (G5-clean by
construction). **Carrier (r111g LIVE): the client sends `ServerTriggerAbility` FROM the ch19
PAWN's AbilityComponent (`Sent RPC: AoCAbilityComponent ...PlayerPawn_C_2147479153.AbilityComponent`,
NetGUID block+6) and the action bar froze although the ghost's component read our window -> the
display binds the CASTING pawn's component. r111h dual-fires: ch19 pawn PRIMARY + ch77 ghost
control (same class, same handle space, independent per-array element-id spaces).** Property
stream = the r90 dialect on the component block:
`[SI(handle, bound)][SIP(windowBits)][window]`. **THE HANDLE LAW (r111g LIVE PROBE corrected it):**
handles = CPF_Net DECLARATION order WITHOUT `bReplicates` (jsonl dump): bIsActive=1,
KnownAbilities=2 (v81b walk table cmdIdx 2), **Cooldowns=3**, ReplicatedActiveAbilities=4,
RecordsToLoad=5. The r111g write carried handle 4 and the client consumed it as the
`ReplicatedActiveAbilities` array (`FastArrayDeltaSerialize for ReplicatedAbilityInfo`) — the
probe CONFIRMED the law; the r111g off-by-one was reading `AbilityVisitKnownAbilities=3` (a WALK
VISIT-COUNT) as a handle. The same law reproduces the XPTracker anchors (LevelingComponent maps
2..6, R69) and r111f's 602 StatsComponent h6/h10. Bound **24**: our `WriteSerializeInt` bucket
math matches the client for any bound in (20, 36]; the v80 builder LIST `cnt = 0x1E/0x1C` (30/28)
sits in-bucket. Per-class bounds are real (Stats terminates at 24, 958 only at 32) — the bucket,
not the exact value, is what must match.

**ELEMENT (ADD)** = `[u32 elementId][i64 designGuid | 1b Triggered(1) | f32 InitialCooldown(8.0) |
f64 SyncStart | f64 SyncEnd | i32 Charges(1)]` = **257 bits** (THE ELEMENT LAW, r111i: every numeric
is FIXED RAW width — the r90 stat fixture rows pin it: the 128-bit op = id32 + i64 + i32 EXACT and
the 112-bit h10 = id32 + i64 + u16 EXACT, both consumed by this same engine with no zero-bit
optimizations — and the ONLY variable-width type is the native bool = 1 BIT; r111h wrote it as 1
byte and `FRepLayout` logged `Mismatch read. Property: Cooldowns` = the reader stopped exactly 7
bits short -> property REJECTED with no other error, contained). Guid = THE CANONICAL-GUID LAW
(r111j): the array is keyed by the confirmed DESIGN guid; triggers arrive as EITHER the predicted
first-press (design - `0x20000100 << 32`, the r58b PREDICTION TRAP) OR the design guid itself
(every confirmed press — the r111i server output caught `ServerTriggerAbility abilityGuid=
0x3EF01A9DF10F73BC` producing phantom `0x5EF01B9D...` from the blind offset) — both forms map to
`0x3EF01A9DF10F73BC` via `Abilities.TryGetCooldownDesignGuid`, and emission is GATED on resolution
(never fabricate a key). Times = THE DOMAIN ELIMINATION (r111k): the comparison clock is the client's SYNCHRONIZED clock
(`UAoCGameplayStatics::GetSynchronizedTimeSeconds`, BlueprintCallable - found in the string pool
alongside the engine `GetServerWorldTimeSeconds` + `ServerWorldTimeSeconds*` ack cvars; the
cooldown persistence flag `bCooldownPersistenceDirty` proves the domain must be
machine-independent). ELIMINATED by live results: session-relative ~0 (r111i - cleared, not froze)
and BOOT-SECONDS (r111j - 740,630+ still cleared => client-now exceeds uptime; element 1 in both
rounds had the CORRECT guid and still cleared). r111k writes UNIX EPOCH SECONDS (`SyncNowSeconds`;
kill-switch env `AOC_CH77_COOLDOWN_CLOCK=epoch|boot|filetime`); the `R111KCooldownProbe` UE4SS mod
logs `CLOCKS sync=X srvWorld=Y` + every Cooldowns element (`EXPIRED=`/`PRED=`) so ONE run yields
the exact domain from the numbers even on failure. **REMOVE** = a zero-change window
with C=1 + the elementId, emitted ~8.2 s after the ADD from the post-spawn keepalive drain.

**r111g LIVE VERDICT (user run 2026-11-30, `ClientLogs/AOC.log`):** the whole mechanics chain is
PROVEN — `Received: Channel[77]. Seq 73` -> our 600 guid RESOLVED (`InternalLoadObject loaded
AoCAbilityComponent ...PlayerPawn_C_2147474205.AbilityComponent`) -> `CreateReplicator` -> the
window was consumed as a FastArray delta (`Received [8/0].`, `Read NumChanged: 1 NumDeletes: 0.`,
`New. ID: 1. New Element!`) -> the REMOVE arrived at Seq 74 ~9 s later -> error profile = baseline
(ZERO fatal families). The two visible fails + their fixes are the HANDLE LAW + CARRIER LAW above;
the element `NetSerializeStruct: Reader.IsError()` stayed CONTAINED inside the SIP window exactly
as modeled (never a stream desync).

**r111h LIVE VERDICT (user run 2026-11-30):** HANDLE + CARRIER LAWS CONFIRMED — `Received:
Channel[19]. Seq 107` + ch77 Seq 79, both `FastArrayDeltaSerialize for CooldownInst` +
`New. ID: 1. New Element!`, no FastArray-layer error. The one residual was the element SIZE (the
8-byte bool): `FRepLayout::ReceiveCustomDeltaProperty: NetDeltaSerialize - Mismatch read. Property:
Cooldowns` + `FieldCache->bIncompatible` = RePlayout rejected the write (contained; profile =
baseline otherwise). -> r111i 1-bit bool (above).

**r111i LIVE VERDICT (user run 2026-12-01):** THE ELEMENT LAW CONFIRMED — ZERO `Mismatch read`
lines; `FastArrayDeltaSerialize for CooldownInst` on both carriers per cast and the replicated
array GENUINELY HELD our generative elements (`FastArrayDeltaSerialize: Recreating Items map.
Struct: CooldownInst, Items.Num: 5` then `6` = all six casts present). Wire form CLOSED. UX
inverted though: QuickWit never entered cooldown, immediately recastable — and the SERVER output
named both causes: every confirmed press carried `abilityGuid=0x3EF01A9DF10F73BC` yet our marker
printed `designGuid=0x5EF01B9DF10F73BC` (phantom — the blind prediction offset; the bar's notify
cannot resolve it), and the sync doubles rode near-zero session-relative seconds (element 1 had
the CORRECT guid and still never blocked — six presses inside 8 s — so the time basis was wrong
in the expired direction even there).

**SHIPPED r111j (= r111i + the two payload-semantics fixes):** `Abilities.TryGetCooldownDesignGuid`
(`src/Aoc.GameServer/World/Abilities.cs`: predicted-first-press AND confirmed both -> the design
guid; bar-cooldown set = {QuickWit} until design cooldown data lands) gating the detector
(`src/Aoc.GameServer/Net/GameServer.cs`); boot-seconds basis at the call site (`Ch77EpochMs`
retired); markers `>> {tag} COOLDOWN ADD/REMOVE GENERATIVE r111j` (ADD now prints start/end for
the round read). Pins: `CanonicalGuid_Law_...` test (confirmed idempotent, predicted maps once,
phantom + sprint + dodge resolve to NOTHING). Suite GameServer 718/5-skip/0-fail.

**SHIPPED r111i (gate `AOC_CH77_GENERATIVE`, still DEFAULT OFF; = r111h + the 257-bit element):**
`src/Aoc.GameServer/Protocol/Emit/GameplayCooldownReplyEmitter.cs` (ADD/REMOVE builders + `channel`
parameter + `PawnChannel`; header carries the full law); `ClientSession` armed with
`Ch77AbilityComponent` (closer mint) + `Ch19PawnAbilityComponent` (block+6 + `RandomHash` — the
exact triple the client resolves the cast RPC sender to) + `Ch77EpochMs` + element-id counter +
pending-removals queue (1 Hz keepalive drain under `Ch77CooldownLock`, FANS OUT to both carriers,
shared element ids, per-carrier chSeqs); the `BC 73 0F F1` detector fires the ADD on BOTH carriers
via `NativeConnectSequencer.CooldownCarriers`; the r111f stat pulse stays behind
`AOC_CH77_STAT_PULSE=1`. Pins: `GameplayCooldownReplyEmitterTests` 6/6 (prediction law; handle law
= 3 pin; ADD/REMOVE plain-reliable ch77 AND ch19 <= 7616; block walks EXACT to bunch end; payload
re-parse incl. window exhaustion). Suite: GameServer 717/5-skip/0-fail (run in flight), DocTests
9/9.

**r111j LIVE VERDICT (user run 2026-12-01):** the canonical guid delivered on EVERY ADD line (`designGuid=0x3EF01A9DF10F73BC`, zero phantoms - CANONICAL-GUID LAW CONFIRMED at the wire layer) + boot-seconds start/end in the thousands + still ZERO cooldown behavior (4 presses in ~13 s, instantly recastable). Decisive as an ELIMINATION: with correct keying the element reaches the consumer's clock comparison and expires -> the domain exceeds boot-seconds. Same-day static follow-ups: the idc/x64dbg symbol files proved to be heap/script-bytecode addresses (NOT code - dead end for function location), the mirror-table entries carry no code pointers, and RegisterHook is broken on this fork (mods.txt 2026-11-23 law) -> the decisive instrument is a poll-only UE4SS probe.

**SHIPPED r111k (= r111j + the epoch basis + the probe):** `GameplayCooldownReplyEmitter.SyncNowSeconds()` (default epoch; env `AOC_CH77_COOLDOWN_CLOCK=epoch|boot|filetime` selects without rebuild); markers r111k (start/end printed); stamp r111k; UE4SS/Mods/R111KCooldownProbe (READ-ONLY 400 ms poller: every live AoCAbilityComponent.Cooldowns element incl. bExpiredOnClient/PredictionState + a ~5 s `CLOCKS sync= srvWorld=` heartbeat; everything pcall-wrapped, NO hooks). Pin: `SyncNowSeconds_Defaults_To_Unix_EPOCH_Seconds_And_The_Kill_Switch_Selects_Boot`; cooldown suite 8/8.

**REMAINING = the r111l FILETIME ladder (runbook r111l section). The probe arbitration path is CLOSED-FAILED — see the post-mortem at the foot of this doc.
4. **Checksum law for minted exports** — the G2-1 Q-CHECK (do shipped entries pass by FLAG
   ABSENCE (`HasChecksum=false`) or value? check `PackageMapExporter` + the r40-bind live proof).
5. **Initial/closer semantics** — bOpen rides 954, the SNA rides 955's head, and the client-side
   reassembler reports a 6905-bit region; two readings (one partial pair vs re-open). Our
   emission only needs the r63-PROVEN header form; semantics matter only if G2-3 needs an
   additional mid-window re-create pattern.
6. **Genuine open trigger + pre-954 ch77 context** (why Index=1): only needed if we must answer
   something on ch77 BEFORE opening (no evidence any C->S RPC targets ch77 today).
7. **Class resolution of 592..602 — LARGELY RESOLVED 2026-11-29 (offline):** the export entries
   carry INSTANCE names only (no classes); our own ch3 pawn spawn already registers THE SAME SIX
   component names (SpawnEmitters pawn sub-object slots +6..+16: AlignmentComponent/InteractInfo/
   BaseCharacterInfo/CombatInfo/AbilityComponent/StatsComponent) AND the r59 remap PROVED the
   client accepts the pawn CDO (`Default__PlayerPawn_C`) as the ch77 design-actor archetype — the
   window COMPLETED with it in r63. So the design actor = a pawn-shaped authoritative entity; our
   mint rides proven mechanics. SDK cross-refs where present: BaseCharacterInfo = UCharacterInfo,
   CombatInfo = UPlayerCombatInfo, AbilityComponent = UAoCAbilityComponent, StatsComponent =
   UAoCStatsComponent (the dump has no U*Alignment*/InteractInfo classes — the SDK-STALE law;
   only needed if a class-carrying creation block is authored for them).
8. **`0x6E7CF7` keyed records** — named by r53-F; NOT bit-present in the ch77 window fixtures
   (verified by full bit-offset scan) -> they live in other gameplay-phase packets; compiled
   corpus scan (Q1 harness).
9. **The design class's identity — CLOSED 2026-11-30 (§2.7):** the r111c reveal run refuted the
   client-mint premise (THE ECHO LAW: the client registers our declared ObjectIds verbatim — it
   logged back our own `0x51A9E2C701D0F101/F102`), and the genuine-session log
   `ClientLogs/AOC_replay.log` frame 543 names it outright: `0x1CB486316E8BBB21` =
   `Default__Node_Villager_F_C` — the population-NPC villager Blueprint CDO under
   `/Game/DesignAssets/Population/NPC/PCRaces/Node/Filler/Node_Villager_F` (the genuine design
   actors are visible population fillers; we deliberately deviate to the meshless `BaseCharacter`
   registered at our own id). r111d rides that flip; no further identity work.

## 8. Standing constraints (re-read before every ship step)

No verbatim replay / no splicing (fixtures = reader-side oracles; the shipped bytes are GENERATED)
· G5 zero captured bits in production · user runs all live tests · 7616-bit fragment cap · baked
seq law · bunch-content law (r50) · warm-up law for first asset refs (r46) · mint/SID law · sparse
skip is legal (r70/r47) · build-stamp + fresh-console laws · DocTests hygiene on every docs change.

## Probe post-mortem (r111k, 2026-12-01) — UE4SS in-process measurement on this fork = PERMANENT DEAD END

Seven live iterations, two client crashes, zero clock values measured. Laws, do not re-litigate:
1. UE4SS loads only with an ACTIVE DLL proxy next to the exe (dwmapi.dll had been renamed inert after
   the Nov 23 stock-set crash; restored 2026-12-01 and verified injecting).
2. v4.0.0 Lua mod layout = Mods/<name>/scripts/main.lua; a top-level mod.lua is SILENTLY IGNORED (i1).
   mods.txt IS parsed; the enabled.txt marker is a C++-mod alternative.
3. v4.0.0 REMOVED RegisterTimerCallback and import() (i2 nil-global crash). Polling API =
   LoopInGameThreadWithDelay (needs HookEngineTick=1) or LoopAsync; static UFunction calls =
   StaticFindObject + method syntax; FindAllOf takes the SHORT class name.
4. ASYNC-THREAD ENUMERATION-ONLY LAW (i4/i5): from LoopAsync, FindAllOf COUNTS objects fine, but every
   property/method access (GetName/GetPathName/struct fields/TArray Num) is a Lua error (observed text:
   TArray index out of range) — harmless (a clean full session with 250+ failed accesses) but blind.
5. GAME-THREAD OBJECT ACCESS KILLS THE CLIENT during world entry (i3 AND i6): both crashes are
   0xC0000005 reading UE4SS.dll+0xB0C10E on the game thread, within milliseconds of reading live
   AoCAbilityComponent objects mid-entry (i3: after ~52 s of otherwise-working reads, at pawn spawn;
   i6: on the worker's FIRST tick — its +10 s release landed still inside loading; the comp-count
   settled-heuristic is defeat). Same instruction pointer twice = deterministic UE4SS-vs-fork
   incompatibility, consistent with the fork's known core breakage (FExec vtable, bogus ProcessEvent
   discovery, Nov 23).
CONCLUSION: measurements go OUT OF PROCESS (x64dbg BPs at IDA-pinned RVAs — the r107n/o pattern) or
pure offline IDA. The probe dir stays disabled (mods.txt : 0) until r111 close-out, then delete per
r108 hygiene. HookEngineTick back to 0 in both settings.ini copies (hookless).
