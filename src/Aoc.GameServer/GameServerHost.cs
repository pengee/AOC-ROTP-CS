using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replication;
using Aoc.GameServer.Replay;
using Aoc.GameServer.World;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using Aoc.Store;
using Aoc.Services.XClient;
// ReSharper disable InconsistentNaming
// ReSharper disable IdentifierTypo

namespace Aoc.GameServer
{
    public enum CommandLineArgs : byte
    {

        // G5 (2026-11-21): the conversion-era generative gates (r70-r105: the CH19_* swaps, the
        // storage/config/gamestate/deltas/registry/wrapper gates, SYNTH_MORPH, BIND_RESOURCE_STORAGE,
        // PATCH_CHAR_NAME, DROP_CH19_COMPONENTS, RESOURCE_CLASS_GUID, SEND_H69_STATUS, SEND_ABILITY_REPLY)
        // are REMOVED - those paths ship unconditional-generative and the captured bytes now live
        // only in src/Aoc.GameServer.Tests/Oracle/. The remaining flags are route kill-switches and
        // diagnostics, not capture rollbacks.

        SPAWN_REPLAY,
        AOC_SPAWN_REPLAY_MAX_PACKETS,
        AOC_SPAWN_V3_JSON,
        AOC_SPAWN_V3_DUMP,
        AOC_SPAWN_V3_DUMP_FILE,
        AOC_SPAWN_V3_SPAWN_FILE,
        AOC_SPAWN_V3_DIFF_REPLAY,
        AOC_SPAWN_V3_REPLAY_FILE,
        AOC_DECODE_REPLAY,
        AOC_DUMP_CS,
        AOC_RPC_HUNT,
        AOC_CIC_PACE_MS,
        AOC_CIC_HANDLE,
        AOC_CIC_MAXHANDLE,
        AOC_CIC_SWEEP,
        AOC_CIC_ENVELOPE,
        AOC_CIC_WRAP,
        AOC_SPAWN_BUNCH_KINDS,
        AOC_SPAWN_BUNCH_KINDS_CPP_DECODED,
        AOC_SPAWN_NPC,
        AOC_SEND_SULV_ACK,
        AOC_SEND_WORLD_STREAMING,
        AOC_SPAWN_MINIMAL,
        AOC_SEND_NETGUID_ASSIGN,
        AOC_SEND_ACK_GOODMOVE,
        AOC_SEND_TERRAIN,
        AOC_SEND_PAWN_APPEARANCE,
        // r63 G1a: AOC_SEND_APPEARANCE_GENUINE removed (the v31/v32 trace probe +
        // AppearanceGenuinePayloadProbe - superseded by the appearance chain).
        AOC_SEND_APPEARANCE_CHAIN,
        AOC_SEND_PC_INIT_CHAIN,
        AOC_SEND_PS_LINK,
        AOC_SEND_PC_ROOT_STATE,
        AOC_SEND_PC_LOGIN_RESPONSES,
        AOC_SEND_GAMESTATE_CHAIN,
        AOC_APPEARANCE_FROM_STORE,
        AOC_SEND_PC_POSTINIT,
        AOC_SEND_PAWN_POSTINIT,
        AOC_SEND_PLAYER_CONFIG,
        AOC_SEND_ARCHETYPE_WARMUP,
        AOC_SEND_ABILITY_REPLY,
        // r107: the PS-open [1][1] root block writing PlayerNamePrivate at visit 28 (the A/B settled:
        // 23 = bIsABot named by the client, 29 = past the array end) + the wB chain PC->PlayerState
        // ref entry at visit 19. AOC_PS_NAME=1 arms both; AOC_PS_NAME_ORD/ORD2 override.
        AOC_PS_NAME,
        AOC_PS_NAME_ORD,
        // r107 A/B probe: optional SECOND ordinal entry in the same chain (0 = single-entry).
        // Both entries carry the name so one run discriminates adjacent-FString slots (28/29).
        AOC_PS_NAME_ORD2,
        // r107p: the ch3 spawn-route BaseCharacterInfo block carries the CharacterName walk
        // chain (visit 8, the Ch19Wrapper law form) - THE stale-paint fix (r107o trace: the
        // nameplate binds from the CI record at actor creation, BEFORE the ch19 name arrives;
        // nothing repaints). DEFAULT ON; AOC_BCI_NAME=0 restores the SIP(0) empty interior.
        AOC_BCI_NAME,
        // r107c: the player_session_state wire form in the XClient SessionReply - off|raw|b64.
        // (A/B settled: the PS-open name write LANDS but the local tag ignores it; the genuine
        // name never touches the game wire, so the client-side session cache is the remaining
        // self-name source. Consumed in Aoc.Server Program.cs, not in the game server itself.)
        AOC_SESSION_STATE,
        // r108c WORLD-STATE FIDELITY (docs/archive/PLAN - World-State Fidelity.md, model B-MINIMAL):
        // the generative registry pushes the genuine sends at world entry. MASTER DEFAULT ON since
        // r108c (the r108b LIVE PASS 2026-11-27: world entry stable, error profile = baseline, the
        // client consumes the node data - AoCNodeSummary property-cmd registrations 0 -> 11; the
        // request loops NOT dropping is CLOSED as refuted - refresh cadence). The ch3 node-summary
        // bunch (_NODES, default TRUE under the master) is now baseline behavior;
        // =0 restores the byte-identical sparse continuation. _WAR FLIPPED DEFAULT TRUE AT r110b
        // (the r110 law-form pair LIVE PASSED 2026-11-29: client made world entry in the expected
        // state, the WarDisplayData property-cmd family registered = the client CONSUMED our
        // records, zero ReadContentBlockPayload FAILED / BunchIsError / ConnectionLost, error
        // profile = baseline). =0 restores the no-war-push baseline.
        // _WAR rides inside the AOC_SEND_PAWN_POSTINIT route block (that route OFF also drops it).
        AOC_WORLD_STATE_FIDELITY,
        AOC_WORLD_STATE_FIDELITY_NODES,
        AOC_WORLD_STATE_FIDELITY_WAR,
        // r109 TRACE INSTRUMENT (Bundle A, docs/RUNBOOK-trace-bundle-A.md): VALUE = path to a
        // war-control file (TraceWarControl format: magic AWC1 + version + totalBits + packed bits;
        // generated by WorldStateTraceControlTests with AOC_TRACE_WAR_GEN=1). When set, the genuine
        // pd986 record pair rides ch19 as a plain bunch BEFORE the generative pair so the client's
        // HDR-ENUM trace (sub_4230D50 @0x423189D) logs a clean genuine read + our re-encode in ONE
        // session - the diff is the 17-bit header law. DIAGNOSTIC-ONLY replay (standing directive);
        // production embeds zero captured bytes (G5); absent/empty = today's exact behavior.
        AOC_TRACE_WAR_CONTROL,
        // r111 GAMEPLAY REPLY G2-2 (docs/archive/PLAN - Gameplay Reply ch77.md): the GENERATIVE
        // ch77 design-actor identity window (open + our six minted component registrations +
        // SNA + A1 + component blocks; all ids minted, checksums 0, ZERO captured bits).
        // DEFAULT FALSE until the G2-2 live A/B (flip policy: gate-OFF ship -> user run -> ON).
        // NEVER confuse with the DEAD AOC_SEND_ABILITY_REPLY replay (stays off the default path).
        AOC_CH77_GENERATIVE,
        // r111g DIAGNOSTIC: re-arm the r111f per-cast stat-effect PULSE (the closer's h6 snapshot
        // pair). RETIRED as a cast recipe in r111g (the pair is session-start stat state, not a
        // cast answer - PLAN Q3); kept switchable for wire-diagnostics only. DEFAULT FALSE.
        AOC_CH77_STAT_PULSE,
        // r114 (2026-12-05) PARAMETER UNIFICATION (user): the ch77 COOLDOWN knobs become COMMAND-LINE
        // ARGS (GetCommandLineArg "NAME value" pairs, precedence CLI > env > default; the env fallback
        // stays so old runbook lines keep working - but nothing needs to be SET in the console
        // session anymore, which is the whole point).
        // SECONDS = sweep length (default 8). CLOCK = boot (default, r114e) | sync | epoch | filetime |
        // epoch_ms | filetime_ms | filetime_ticks | bracket | ladder (r115 PROBE BISECTION - see
        // GameplayCooldownReplyEmitter.LadderBackdates). KEY = guid forces the runtime-guid
        // CooldownInst key (default = the r113 design-AbilityId priority, CONFIRMED by the r113 live
        // bracket pair). REMOVE = 0 keeps the element resident (x64dbg sessions). EPOCH_OFFSET =
        // seconds subtracted from the emission clock (retired by r114d; explicit diagnostics only).
        // LADDER = comma-separated probe backdates overriding the default r115 table (round 2 needs
        // NO rebuild, e.g. AOC_CH77_COOLDOWN_LADDER=0,600000,620000,640000).
        AOC_CH77_COOLDOWN_SECONDS,
        AOC_CH77_COOLDOWN_CLOCK,
        AOC_CH77_COOLDOWN_KEY,
        AOC_CH77_COOLDOWN_REMOVE,
        AOC_CH77_COOLDOWN_EPOCH_OFFSET,
        AOC_CH77_COOLDOWN_LADDER,
        // r121 GENERIC ABILITY CATALOG seam (docs/plans/PLAN - Generic Ability Catalog.md):
        // per-cast cooldown DURATION comes from the catalog's resolved base for the cast's
        // design guid (SeedData/abilities.json -> store Abilities -> AbilityCatalog). PRECEDENCE:
        // EXPLICIT AOC_CH77_COOLDOWN_SECONDS > catalog > 8 s default (the operator knob stays
        // the live discriminator - the r119 120 s proof rides it). ALSO extends the bar-trigger
        // SET to catalog rows with a resolved cooldown (the statics stay the fallback). DEFAULT
        // FALSE (flip policy: gate-OFF ship -> user live run -> ON); =0 restores the byte-
        // identical baseline. Cooldown-field ATTRIBUTION is unverified offline (PLAN M5: the IDB
        // schema dig / one live read) - a SelectFloat-shaped row may NOT be the Cooldown field;
        // the live run arbitrates the value, the dig arbitrates the law.
        AOC_CH77_COOLDOWN_FROM_CATALOG,
        // r118 PERIODIC ClientSetTime: seconds between ch3 h260 re-pushes after world entry
        // (0/off default). THE GENUINE PUSHES IT REPEATEDLY - the fixture's ch3 handle tally
        // shows h260 x8 across the capture window; we pushed once at login ever since Phase D.
        // Each push re-anchors the client's synchronized clock AND refreshes the bootwall model
        // atomically (BuildSetTimeContent records sync + boot-wall at the same instant).
        AOC_SETTIME_PUSH_SECONDS,
        // r121 GENERIC ABILITY CATALOG (docs/plans/PLAN - Generic Ability Catalog.md): the
        // path of the extraction artifact SeedData/abilities.json (Debugging/dbc_export_abilities.py
        // generates it from the client's CacheDB.dbc; it is the HAND-OFF - the store's
        // Abilities table is the runtime store, the AbilityCatalog snapshot the read path).
        // r121b: importing is the ONE-SHOT `Aoc.Server import-abilities [path]` command
        // (user decision - import must not be part of running the server); this knob is
        // that command's fallback path (a positional arg beats it). The server boot itself
        // NEVER imports - it reads the table and hints when empty. Absolute or relative
        // (CWD, then AppContext.BaseDirectory). Default <content root>/SeedData/abilities.json.
        AOC_ABILITY_CATALOG_PATH,
        // r122 ARCHETYPE-DRIVEN EMISSION (docs/plans/PLAN - Archetype-Driven Emission.md):
        // DEFAULT ON since r140 (2026-12-20: RERUN-B5 LIVE PASSED - the client-UI-created Mage
        // booted with the gate ON rendered the correct Mage identity + ability profile; the
        // r139 class-display law is live-verified). ON selects ArchetypeProfile.Current via
        // ArchetypeProfile.FromCatalog (keyed-header wire guids from the imported catalog);
        // with no resolvable classKey the host keeps Bard and says so. A Bard ROW still
        // resolves to the pinned Bard profile = byte-identical emission. =0 restores the
        // r122 opt-in shape.
        AOC_ARCHETYPE_DRIVE,
        // r122 C4 test override: force the profile classKey (Bard/Cleric/Fighter/Mage/Ranger/
        // Rogue/Summoner/Tank) when AOC_ARCHETYPE_DRIVE is ON - the character-creation flow
        // for non-Bard classes isn't wired end-to-end, so the knob carries the live test on
        // the existing character. Without it, the XClient wire archetype id (17747 + enum)
        // of the last-created character selects the key. Unknown key = Bard retained.
        AOC_FORCE_CLASSKEY,
        // r122g (2026-12-10): differential-override knob for the morph block's ord-4
        // SharedAppearanceInfoId (hex, with or without the 0x prefix). THE ORD-4 DIG: the wire
        // rides ONE 64-bit design id per character ([flag][sip 4][id 64b][sip 7][struct]); two
        // GENUINE values are observed - 0x5429E4D3D50D0000 (the only Chain-A morph guid in the
        // replay capture, x8 retransmits, sip(4) head + sip(7) struct tail verified bit-level)
        // and 0x5429E4D51CE60000 (the v31 in-memory pawn value we emit for everyone - the B5
        // "prior data set" root cause). The client's shipped CacheDB holds the 16 SharedAppearanceInfo
        // NAMES in a key chain with NO id map (and no Vek row at all), so the per-race ids must come
        // from the client's runtime design provider (x64dbg readout pending; id domain = 48-bit ids,
        // wire form = id << 16). Until the race table fills, this knob is the zero-rebuild
        // differential. Unset + table miss = the captured constant (byte-identical default).
        AOC_ORD4_OVERRIDE,
        // r124 (2026-12-12) W8b THE BODY SLOT KNOB: AOC_PRESET_OVERRIDE (hex u64) forces the morph
        // struct's FIRST presence slot - FCharacterCustomizationSaveData::PresetGuid, declared
        // int64 @0x08 = member 0 (SDK-verified; despite the name it is a design id, same family as
        // the wire-proven EyeColor 0x627151A35678 raw form). THE W7g BODY LAW: the server's
        // LoadCharacter (sub_6C266A0) writes the RESOLVED RaceGenderAppearanceRecord id into this
        // NET property (pawn appearance comp vtbl+1672 <- FCharacterData+0x130 = exactly this
        // member), and the client repaint sub_5FE9BB0 reads the record-ref BEFORE the ord-4 +
        // mirror-bytes chain (which is frozen on AutonomousProxy - the W6/W6b KaeM root cause).
        // Wire value = the stored map-slot u64 RAW (fixture map 0x61AF485F567A slot 11 VekF =
        // 0x000062B1A4BF56A8, slot 10 VekM = 0x000062BB12A256C1; the low-16-zero on the 5429-family
        // ord-4 ids is the id itself, not a shift - corrected the r122g "wire = id << 16" reading).
        // Unset = the store json's presetGuid (every row is '0' = skip = pres bit 0 = the
        // byte-identical baseline; the fixture genuinely rode pres 0 = template default).
        // r124 LIVE (W6d): the value LANDED (frame 673, zero errors) but the paint ran at frame
        // 670 from CDO defaults and nothing re-resolved - and IDA (session 84bbc827) shows the
        // repaint reads ONLY @0x4E0 + mirror: @0x690 is the OUTPUT. Diagnostic slot, kept inert.
        // W10 RETIREMENT (2026-12-13, the r125/W6e LIVE post-mortem): the r125 AOC_RGA_REF knob is
        // DELETED. "ord-6 = NET RaceGenderAppearanceId" was FALSE - @0x560 is NOT replicated (no SDK
        // Net flag; the live cmd table leaves no room: walk visits = bReplicates, bIsActive,
        // AppearanceIDs, SharedAppearanceInfoId x3 members {Guid 64b = our ord-4, TypeId, Name},
        // CharacterCustomization bulk = our ord-7, bForceHideHeldItems). Handle 6 = SAII's third
        // (FName-typed, variable-width) member; the raw u64 broke its reader -> BunchIsError on
        // SharedAppearanceInfoId -> ConnectionLost (r125 log, frame 639). The body lever is NOT on
        // this component's wire at all - see Debugging/ord4_reader_runbook.md W10 (the sec76
        // UCharacterInfo ARCHETYPE key resolved client-side at component construction).
        AOC_PRESET_OVERRIDE,
        // r122h (2026-12-09): THE RACE CARRIER. The BaseCharacterInfo component IS a UPlayerInfo
        // (subclass of UCharacterInfo), and UCharacterInfo declares Race (0x128) + Gender (0x129) as
        // NET + RepNotify properties - the ONLY replicated race/gender site on the player wire. The
        // morph struct's Gender/Race/Class stay RepSkip-absent (r104 M1 tiling is zero-slack; B7
        // proved the ord-4 record alone does NOT carry race: the generic id rendered the race-less
        // male base for Vek-F and Kaelar-M alike). The v81b BaseCharacterInfo leaf table walks
        // [bReplicates, bIsActive, CharacterGuid(4xSIP 3..6), CharacterType(SIP 7),
        // CharacterName(SIP 8), RACE(SIP 9), GENDER(SIP 10), ...] in SDK declaration order. Enums are
        // bit-packed ceil(log2(MAX+1)) (ERole RemoteRole/Role = 3b anchors the G3c tiling):
        // ECharacterRace (MAX 10) = 4b, ECharacterGender (MAX 3) = 2b. This knob extends the r107p
        // name-only ch3 chain with the race/gender entries; the values come from the store row's
        // CustomizationJson (RaceByName/GenderByName), a row without resolvable keys rides the
        // name-only chain. DEFAULT ON since r140 (2026-12-20): the header race/gender LABELS
        // follow these writes (r139 law, live-verified by RERUN-B5) - a gate-OFF boot ships the
        // client's Kaelar/Male label defaults BY DESIGN for non-default characters. =0 restores
        // the byte-identical r107p name-only chain.
        AOC_BCI_IDENTITY,
        // r123 W5 (2026-12-11) THE WORLD CARRIER (D4.1/D4.2 BASE BODY LAW; owner docs
        // docs/plans/PLAN - Offline Deciphering Program.md + Debugging/ord4_reader_runbook.md):
        // the ch3 route lands where the UI reads, but the pawn's appearance-component BASE-BODY
        // SEED (W1: mirror bytes +0x782/+0x783 written ONCE at component construction from the
        // BOUND CharacterInfo; no net path re-pushes them) reads the BCI registered inside the
        // pawn's OWN ch19 region-955 initial window - which never carried the ordinals (the
        // genuine fixture carries NEITHER: a default-race pawn skips them, UE initial-state law).
        // With this knob (requires AOC_BCI_IDENTITY armed + values resolved), the SAME
        // [SIP raceOrdinal 4b][SIP genderOrdinal 2b] entries ALSO ride Ch19WrapperEmitter block 1
        // (BaseCharacterInfo chain ...[SIP 8 name][10 race][11 gender][SIP 61 breathing][0]) -
        // region-955 properties apply BEFORE the window-final init burst (r22/r23 law), so the
        // seed reads the real race. DEFAULT OFF = emission byte-identical to today.
        AOC_BCI_IDENTITY_WORLD,
        // r122i/r122j BCI ORDINAL KNOBS (r107 PS-name pattern): THE B8 RUN PROVED THE SDK LIES -
        // the client died at "ReadHandle=9, Property=CreatureOwnerName": a pet-era replicated property
        // ABSENT from the stale Dumper-7 SDK (same trap as r104 RacialHorns). THE DERIVED TRUTH
        // (r122j, shipped as the defaults): Race=10, Gender=11 - v81b anchors CharacterName=8, B8
        // names handle 9 = CreatureOwnerName, and the live UE4SS_ObjectDump.txt table shows
        // CharacterName 0x130 -> CreatureOwnerName 0x140 -> Race 0x150 -> Gender 0x151 with ZERO GAP
        // (consecutive scalar visits). Live enums verified ECharacterRace/ECharacterGender (4b/2b).
        // These knobs stay as the zero-rebuild A/B levers for any future re-pin.
        AOC_BCI_RACE_ORD,
        AOC_BCI_GENDER_ORD,
        // W10 (2026-12-13) THE BODY-LEVER PROBES (post-r125 law: the appearance component's wire
        // field-space is EXHAUSTED - RaceGenderAppearanceId is NOT replicated, the SaveData's
        // Race/Gender/Class are RepSkip; the ONLY inputs are the SAII preset (walk visit 4) and
        // the component's race/gender MIRROR bytes @0x782/0x783). Two gated probes, default OFF:
        // AOC_W10_RACE_RPC <byte> = deliver AAoCPlayerController::ServerSetRace (field-cache
        //   handle 902, v45 runtime map) as a reliable ch3 bunch post-entry; the consumer chain
        //   (exec wrapper sub_6C490C0 -> pawn SetRace + comp SetRace gate {1,2,0}, our pawn logs
        //   Role:1) sets the mirror + repaints from the preset map's (gender,race) slot.
        //   Value = ECharacterRace u8: Vek=2. Open question = Server*-RPC direction on receive.
        // AOC_W10_SAI2_DELTA <hex> = append the ch19-window SAII trigger block (walk visit 4 with
        //   a CHANGED guid = a real delta = OnRep_SharedAppearanceInfo -> sub_5FF9160 rebuild
        //   from the mirror bytes; initial-state writes never notify = the W6d inertness root).
        AOC_W10_RACE_RPC,
        AOC_W10_SAI2_DELTA
    }
    
    /// <summary>
    /// Composition root for the live game server. Owns the NetGuidAllocator, Net.GameServer,
    /// UdpGameTransport, NativeConnectSequencer, WorldClock, EventBus, ActorRegistry,
    /// VisibilityManager, and BroadcastManager. Starts/stops the 20 Hz replication tick.
    /// </summary>
    public sealed class GameServerHost : IDisposable
    {
        // The UDP port the game server is listening on (7229 by default).
        public int Port => _transport.Port;

        // The generic ability design catalog snapshot (round 121; built in the ctor from
        // the store - the table is filled by the one-shot import-abilities command, r121b,
        // never at boot). Null without a store; consumers treat "null or empty" as
        // "statics + knobs carry".
        public World.AbilityCatalog? Catalog { get; }
    
        // Shared NetGUID allocator for player blocks.
        private readonly NetGuidAllocator _alloc = new();
        // Core NMT game server handler (handshake + packet dispatch).
        // UDP transport on port 7229 for StatelessConnect and game packets.
        private readonly UdpGameTransport _transport;
        // Sequencer that allocates player NetGUIDs and builds spawn bunches.
        private readonly NativeConnectSequencer _sequencer;
        // World clock for simulated time (GameTimeScalar from config).
        private readonly WorldClock _clock = new();
        // Event bus for world events (tick, map change, etc.).
        private readonly EventBus _bus = new();
        // Registry of all actors in the current world.
        private readonly ActorRegistry _registry;
        // Visibility manager — currently flat all-see-all.
        private readonly VisibilityManager _visibility = new();
        // Broadcast manager fans spawn/delta/destroy/movement to clients at 20 Hz.
        private readonly BroadcastManager _broadcast;
        // Per-client actor-channel allocator used by the real emitter (Phase 6a spine).
        private readonly ChannelAllocator _channelAllocator = new();
        // Timer for the 20 Hz replication tick.
        private Timer? _replicationTick;
        // True once Start() has been called.
        private bool _started;

        /// <summary>
        /// Create a GameServerHost with optional config and store.
        /// </summary>
        /// <param name="config">Game server configuration (default ports, time scale, etc.).</param>
        /// <param name="store">Persistent character store for spawn data.</param>
        public GameServerHost(GameServerConfig? config = null, IEmulatorStore? store = null, XClientEmulator? xclient = null)
        {
            // THE BUILD STAMP (r46): the stale-host law has bitten three times (r43/r46) -
            // a live run against a pre-change binary wastes a whole user round. This line is
            // THE version check: it must name the round the code was built from. If the
            // stamp does not match the current round, STOP and rebuild before testing.
            Console.WriteLine("[HOST] BUILD STAMP: r145 - PROGRESSION: EXTRACTION DONE, WIRE UNTOUCHED (2026-12-21): the LAST wire-content item on the archetype plan resolved by analysis, not guesswork. FFMap window-B anatomy now BYTE-VERIFIED: delta header = [u32 alloc][u64 0][u32 changed][1b 0] (129 bits; h2 rides the ZERO-element shape live; h5 89/0/44; Bard h6 25/0/12 + 2,448-bit chain), counts NOT decipherable from one capture -> non-Bard progression STAYS the live-healthy placeholder (assumption 4 holds; a plausible-but-wrong number ships never). THE HARVEST: anchor[295] leveling curves 122/122 rows accounted into World/LevelingCurves.cs (assert-guarded generated data): LevelUpCurve-family keyframes FOUND (identical 12-key series 0/10/316..8409 + 11-key decay families); the Base_Kill/Quest_XP ladder keyframes are EXTERNALIZED (x132 pool refs) = the authentic ladder is NOT inline in the dbc; name->id join proven NEGATIVE (labels use-derived). A future EvalCurve trace run card (Debugging/progression_seed_r145.md sec 5) on the x132 stub yields the real ladder as a ONE-TABLE drop-in, zero plumbing. VERDICT MARKERS: emission BYTE-IDENTICAL to r144 by design - a healthy boot (latched + exactly one STORAGE-REPLY + zero Mismatch read/BunchIsError) IS the pass; fresh character = level 1 / empty XP, unchanged display. Tests 913/5 (+5 ProgressionSeedTests). Also merged this stamp: ClientMods/BodySync v1 (eda9a94, first-run card in its README).");
            Console.WriteLine("[HOST] (prior stamp r144, 2026-12-21: BAR FIX-A use=1 (ABILITY) on curated bank-0 rows; the empty-hotbar dig (Debugging/hotbar_empty_r144.md) found the enum misread behind every zero-icon boot - the r122 'design form use=2' is actually EActionbarUseType::SKILL (SDK GameSystemsPlugin_structs.hpp), and a SKILL row with an ABILITY-table id + rank 0 resolves to NOTHING client-side; the only rows ever OBSERVED to render (Quick Wit, user-cards r77/r102b/r119) rode use=2 + a REAL rank grant, while use=1 = plain Ability is the captured quick-slot rows' own form and fits our Ability ids. ComposeClassBar now emits use=1 (SkillRankId stays 0); Bard captured rows UNTOUCHED = in-boot positive control (Quick Wit must STILL render - if it stops, FIX-A shipped wrong). ALSO corrected: the r143 disposition claimed the client's four ServerSetActionbarSlotUseData echoes matched the GENUINE baseline - they do NOT (genuine shows ZERO uplinks across 4 captured attempts; the match was vs our OWN Bard-era logs; mechanism banked for the §7.3 host-decoder follow-up, bank-0 explainer ELIMINATED). BOOT VERDICT (two-boot card, hotbar doc + bar doc sec 10): BOOT-1 plain run + RenKaiMage = Mage bar shows ability ICONS in slots 1-9 (nine rows ride; ids in the profile's granted set - names may read oddly per the LIVE NAME LAW); BOOT-2 AOC_ARCHETYPE_DRIVE=0 + Bard = Quick Wit icon still visible. Both PASS = hotbar display CLOSED; BOOT-1 empty + BOOT-2 Quick Wit visible = FIX-A hypothesis falsified cleanly -> trace run card (hotbar doc sec 7) is next, NOT another guess. Rest UNCHANGED (r143 curated content law; gear/stats/identity untouched; zero new gates.)");
            Console.WriteLine("[HOST] (prior stamp r143, 2026-12-21: CURATED PER-CLASS BARS (granted-only content, SEC24 order Ranger/Mage, SEC43 excluded by type) + STATS CLOSED NEGATIVE with swap-point shipped (StartingStatsKit, six-f32 seam); full laws: Debugging/bar_per_class_r143.md + stats_per_class_r143.md.)");
            Console.WriteLine("[HOST] (prior stamp r142, 2026-12-20: GEAR LIVE FIX - LIVE NAME LAW (client render = the only name authority; sec161 join falsified off-by-one) + WEAPON SLOT LAW (wire 15 = MAIN hand, 17 = off); Mage = Verdant Oath Scepter at slot 15. Full law: Debugging/gear_per_class_r141.md sec 10.)");
            Console.WriteLine("[HOST] (prior stamp r141, 2026-12-20: PER-CLASS STARTER GEAR - kits from the game's own CacheDB.dbc sec289 table, Bard row = the captured fixture = byte-identity anchor; AOC_ARCHETYPE_DRIVE the only selector.)");
            Console.WriteLine("[HOST] (prior stamp r139, 2026-12-20: CLASS-DISPLAY ROW PER-PROFILE - the class label rides the CombatInfo visit-23 PrimaryClassId = the SEC44 class-table row key (Mage 0x62CEC52C567F, Bard 0x62CEC20F5679 = the captured constant); the race/gender labels ride the REPLICATED BCI (r132 C1 client-local + C2 row-label readings both FALSIFIED by the first B5 boot). RERUN PASSED; full law: Debugging/ord4_reader_runbook.md 'r139 CLASS-DISPLAY LAW'.)");
            Console.WriteLine("[HOST] (prior stamp r135b2) STORAGE-REPLY LATCH-FIXED (2026-12-19): the r135b decode LANDED live (client log 'Sent RPC PlayerPawn_C::ServerRequestStorageData [21.4 bytes]' = our '<< C→S bunch ch=19 seq=660 bits=171 rpc=ServerRequestStorageData(h177)' - the banked raw head 2254, the FIRST reliable bunch on the client-opened pawn channel), but the reply STILL did not fire: the request ARRIVES MID SPAWN ROUTE, i.e. before MarkWorldBootstrapComplete sets WorldBootstrapComplete, the r135b gate - so the decoded request was silently swallowed (same in the 12-18 run). FIX: HandleGameData LATCHES it (ClientSession.StorageRequestSeen) and the answer flushes through GameServer.TrySendStorageReply, called from BOTH that path and NativeConnectSequencer.MarkWorldBootstrapComplete. Route end is also the SEQUENCE-CLEAN seam: the pre-built ch19 appearance tail + post-init track own chSeq 61..93, so a mid-route reply would have collided with them - ours now continues the space at 94 (the capture's answer rode 985, right after its 971 push, the same relative position). BOOT VERDICT LINES: '<< STORAGE-REQ latched (ServerRequestStorageData h177 mid spawn route)' followed by exactly one '>> STORAGE-REPLY r135b2 (ServerRequestStorageData h177 via bootstrap-complete -> ch19 ResourceStorage re-push chSeq=<n>)' = the leg fired end-to-end; the 171-bit bunch with NO latched line = decode regression; latched with NO reply = flush wiring/gate bug. DECODE LAW UNCHANGED from r135b (Ch3FNameDecoder.ReadCsRpcHandle, bounded-SI function head at content bit 0, NOT an FName; banked raw heads 2254=h177 ServerRequestStorageData, 24 ServerTriggerAbility, 2292 ClientIsReadyToPhaseIn, 2270 AcknowledgePossession, 2340 RequestClientLoad - head patterns session-stable across the 09-28/12-18/12-19 hunts; docs/wire/ReplicationGrammar.md §2.9). WATCH after the reply lands: the ch19 reliable-seq asymmetry (the client's own ch19 space sits at 849+, our reply rides 94) - grep the client log for BunchDataSequence/PendingReceivedBunch gripes around it, and confirm the client stops re-requesting. EMISSION otherwise UNCHANGED from the r133/r134 LIVE-VERIFIED baseline (2026-12-17: inventory Crude Pick/Laxe/Dull Focus, worn Bard Hat + Adventurer set, zero Mismatch read/bIncompatible). Gates as shipped: AOC_BCI_IDENTITY(+WORLD) default OFF; RaceGenderOrd4 stays EMPTY. The r131/r132 body-closure verdicts STAND. History: docs/STATUS.md.");
            Console.WriteLine("[HOST] (prior stamp r135b, 2026-12-18: C→S RPC HEAD FIXED - bounded-SerializeInt function head, not the inbound FName law; decode proven live, reply still gated out by the mid-route arrival - latch shipped in r135b2 above.)");
            Console.WriteLine("[HOST] (prior stamp r135, 2026-12-18: STORAGE-DATA REPLY LIVE - the leg SHIPPED but its FName-head trigger could never match (see r135b above); reply emitter, law and pins unchanged.)");
            Console.WriteLine("[HOST] (prior stamp r131, 2026-12-15: ORD-4 ROW CENSUS DONE - EMISSION unchanged since r129; THE DATA (ROW-SWAP) LEVER FORMALLY CLOSED: the two-boot AOC_ORD4_OVERRIDE census returned row0=KaeM (genuine fixture's KAELAR row; wonky anim under the synth morph) and row2=degenerate (no body, floating gear) - every shipped sec15 row has a KaeM-or-broken cell0. NON-KAELAR-MALE WORLD BODIES ARE UNREACHABLE FROM SERVER-EMITTED DATA ON THIS BUILD: mirror is the only path to cell11=VekF 0x62BB12A256C1 and it has NO client writer (gate sub_56F0EC0 = SERVER-FAMILY-ONLY). Runtime oracle: cell0=KaeM 0x62598D32567E, cell11=VekF, cell8=RenM 0x62B1A23E5698; the UI race LABEL rides the ord-4 row identity. PIVOT: identity + gameplay on the KaeM body. Runbook §r130/§r131 VERDICTs.)");
            Console.WriteLine("[HOST] (r126; BODY LAW SUPERSEDED by runbook §r130 - the lever IS this component's ord-4 SAII row + client mirror, NOT the sec76/0x388 archetype key) W6e ROLLBACK + W10 BODY LAW: the r125 ord-6 AOC_RGA_REF emission is DELETED (RaceGenderAppearanceId comp+0x560 is NOT replicated - the live appearance cmd table has no RGA slot; handle 6 = SharedAppearanceInfoId's FName-typed third member, the raw u64 = BunchIsError + ConnectionLost at r125 frame 639). Default path = byte-identical to the pre-r125 baseline (ord-4 = SAII.Guid stays - live-proven). The body is NOT on this component's wire: it is the client-side sec76 UCharacterInfo ARCHETYPE record (race/gender bytes @+0x150/151) selected by the owner+0x388 design key (W10, Debugging/ord4_reader_runbook.md). AOC_PRESET_OVERRIDE kept as inert diagnostic. Knobs CLI>env>default. History: docs/STATUS.md.");
            // r114c TRUTH LINES (the cast-2 incident: args set on the wrong side of the process
            // looked identical from the bar). (1) the EXACT command line this process was started
            // with - settles "did the args reach the server?" outright; (2) the RESOLVED cooldown
            // settings (CLI > env > default applied) - an env leak shows up here too.
            Console.WriteLine($"[HOST] CMDLINE: {Environment.CommandLine}");
            Console.WriteLine($"[HOST] {Protocol.Emit.GameplayCooldownReplyEmitter.EffectiveSettingsLine()}");
            // r122g ORD-4 DIFFERENTIAL KNOB (AOC_ORD4_OVERRIDE, hex): applied by the emitter's
            // ord-4 policy on EVERY morph model (store or default). ASSIGNED on every host build
            // (tests share the process - a previous host's override must never leak). Unparseable
            // = loud line + no override.
            string ord4Arg = GetCommandLineArg(CommandLineArgs.AOC_ORD4_OVERRIDE, string.Empty).Trim();
            Protocol.Emit.AppearanceChainEmitter.Ord4Override = null;   // reset FIRST (the assign-on-every-build law)
            if (ord4Arg.Length > 0
                && ulong.TryParse(ord4Arg.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? ord4Arg[2..] : ord4Arg,
                                 System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture,
                                 out ulong ord4Value))
            {
                Protocol.Emit.AppearanceChainEmitter.Ord4Override = ord4Value;
                Console.WriteLine($"[HOST] ORD4 OVERRIDE ACTIVE - every morph block's SharedAppearanceInfoId = 0x{ord4Value:X16} (r122g differential)");
            }
            else if (ord4Arg.Length > 0)
            {
                Console.WriteLine($"[HOST] !! AOC_ORD4_OVERRIDE '{ord4Arg}' is not a hex u64 - ignored (captured constant stands)");
            }
            // r124 W8b PRESET-SLOT DIFFERENTIAL KNOB (AOC_PRESET_OVERRIDE, hex): forces the morph
            // struct's first presence slot (PresetGuid = the RGA-ref body override position per the
            // W7g body law). Same assign-on-every-build law as ORD4 - unset resets to null so no
            // host-to-host leak in the shared test process. Applied by the emitter's appearance
            // policy on EVERY morph model (store and default paths).
            string presetArg = GetCommandLineArg(CommandLineArgs.AOC_PRESET_OVERRIDE, string.Empty).Trim();
            Protocol.Emit.AppearanceChainEmitter.PresetOverride = null;   // reset FIRST
            if (presetArg.Length > 0
                && ulong.TryParse(presetArg.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? presetArg[2..] : presetArg,
                                 System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture,
                                 out ulong presetValue))
            {
                Protocol.Emit.AppearanceChainEmitter.PresetOverride = presetValue;
                Console.WriteLine($"[HOST] PRESET OVERRIDE ACTIVE - every morph block's PresetGuid slot = 0x{presetValue:X16} (r124 W8b body lever)");
            }
            else if (presetArg.Length > 0)
            {
                Console.WriteLine($"[HOST] !! AOC_PRESET_OVERRIDE '{presetArg}' is not a hex u64 - ignored (json/absent preset stands)");
            }
            // (W10 2026-12-13: the r125 AOC_RGA_REF parse block is REMOVED - RaceGenderAppearanceId
            // has no wire cmd; the ord-6 record was fatal (r125/W6e BunchIsError post-mortem, see the
            // CommandLineArgs.AOC_PRESET_OVERRIDE comment + runbook W10).)
            // W10 PROBE 1 (AOC_W10_RACE_RPC, enum byte 0..9, default OFF): ServerSetRace (h902)
            // delivered on ch3 post-entry - the genuine creator-flow lever (mirror + repaint).
            string raceRpcArg = GetCommandLineArg(CommandLineArgs.AOC_W10_RACE_RPC, string.Empty).Trim();
            Protocol.Emit.PcPostOpenPropertyEmitter.W10RaceRpc = null;   // reset FIRST (assign-on-every-build law)
            if (raceRpcArg.Length > 0 && byte.TryParse(raceRpcArg, out byte raceRpcValue) && raceRpcValue <= 9)
            {
                Protocol.Emit.PcPostOpenPropertyEmitter.W10RaceRpc = raceRpcValue;
                Console.WriteLine($"[HOST] W10 RACE RPC ACTIVE - ServerSetRace(h902) value={raceRpcValue} rides ch3 post-entry (W10 probe 1)");
            }
            else if (raceRpcArg.Length > 0)
            {
                Console.WriteLine($"[HOST] !! AOC_W10_RACE_RPC '{raceRpcArg}' is not a byte 0..9 - ignored (no race RPC)");
            }
            // W10 PROBE 2 (AOC_W10_SAI2_DELTA, hex u64, default OFF): the ch19 component window
            // gains the SAII trigger block (walk visit 4, changed value = real delta =
            // OnRep_SharedAppearanceInfo -> sub_5FF9160 rebuild from the mirror bytes).
            string sai2Arg = GetCommandLineArg(CommandLineArgs.AOC_W10_SAI2_DELTA, string.Empty).Trim();
            Protocol.Emit.AppearanceChainEmitter.W10Sai2Guid = null;   // reset FIRST
            if (sai2Arg.Length > 0
                && ulong.TryParse(sai2Arg.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? sai2Arg[2..] : sai2Arg,
                                 System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture,
                                 out ulong sai2Value))
            {
                Protocol.Emit.AppearanceChainEmitter.W10Sai2Guid = sai2Value;
                Console.WriteLine($"[HOST] W10 SAI2 TRIGGER ACTIVE - the ch19 window appends the SAII=0x{sai2Value:X16} repaint block (W10 probe 2)");
            }
            else if (sai2Arg.Length > 0)
            {
                Console.WriteLine($"[HOST] !! AOC_W10_SAI2_DELTA '{sai2Arg}' is not a hex u64 - ignored (no trigger block)");
            }
            // r121 ABILITY CATALOG truth line: the snapshot of the store's Abilities table
            // (Program.cs imported the artifact BEFORE this ctor). 0 rows = the import was
            // missing/off - consumers run on their statics + knobs (byte-identical baseline).
            Catalog = store is null ? null : World.AbilityCatalog.FromStore(store);
            Console.WriteLine(Catalog is null
                ? "[HOST] ABILITY CATALOG - no store (empty; statics carry)"
                : $"[HOST] ABILITY CATALOG - {Catalog.Count} rows, {Catalog.ResolvedGuidCount} guid-resolved, {Catalog.CooldownResolvedCount} cooldown-resolved");
            // r122 C4 ARCHETYPE DRIVE selection (docs/plans/PLAN - Archetype-Driven Emission.md).
            // Gate OFF (default) = the B law: Current is PINNED to Bard, every bit identical
            // to the pre-profile emitters (the run-1 regression tell). Gate ON selects a
            // catalog-derived profile: AOC_FORCE_CLASSKEY wins, else the XClient wire
            // archetype id (17747 + enum) of the last-created character. Unresolvable = keep
            // Bard with a loud line. The static is ASSIGNED on every host build (tests share
            // the process - a previous host's choice must never leak).
            // r140: DEFAULT ON (RERUN-B5 live-passed 2026-12-20; =0 restores the r122 opt-in shape).
            bool archDrive = GetCommandLineArg(CommandLineArgs.AOC_ARCHETYPE_DRIVE, true);
            string forceKey = GetCommandLineArg(CommandLineArgs.AOC_FORCE_CLASSKEY, string.Empty).Trim();
            World.ArchetypeProfile profile = World.ArchetypeProfile.Bard;
            if (archDrive)
            {
                string classKey = forceKey.Length > 0
                    ? forceKey
                    : xclient is null
                        ? string.Empty
                        : World.ArchetypeProfile.ClassKeyForArchetype(xclient.LastCharacterArchetypeId) ?? string.Empty;
                World.ArchetypeProfile? derived = World.ArchetypeProfile.FromCatalog(Catalog, classKey);
                if (derived is null)
                {
                    Console.WriteLine($"[HOST] ARCHETYPE DRIVE ON but classKey '{classKey}' UNRESOLVED (empty/unknown, catalog has no keyed rows, or no catalog) - BARD baseline retained");
                }
                else
                {
                    profile = derived;
                    // r122d IDENTITY THREADING (run-B2 verdict): the client-local ABILITY FILTER
                    // reads the XClient character record's field-5 archetype id - a forced
                    // classKey therefore also drives the RECORD responses. Response-only: the
                    // store record stays honest; the override lives for the process.
                    // [SUPERSEDED r139: the IN-WORLD class DISPLAY is NOT record-sourced - it rides
                    // the replicated CombatInfo PrimaryClassId class row (B3/B4 only ever showed
                    // the record path does NOT drive it; the run-B2 "no spells" was the FILTER,
                    // not the display). Kept: filter consistency.]
                    if (forceKey.Length > 0 && xclient is not null
                        && xclient.TrySetResponseArchetype(classKey, out ulong wireArchetypeId))
                    {
                        Console.WriteLine($"[HOST] ARCHETYPE IDENTITY OVERRIDE - XClient character records answer archetype {wireArchetypeId} + creation-payload class '{classKey}' (r122e - filter/record consistency; the class DISPLAY carrier is the r139 PrimaryClassId row, NOT this text); store records UNTOUCHED");
                    }
                }
            }
            World.ArchetypeProfile.Current = profile;
            Console.WriteLine($"[HOST] ARCHETYPE PROFILE - drive={(archDrive ? "ON" : "OFF")} class={profile.ClassKey} bar={profile.BarSlots.Count} progression={profile.Progression.Count} known={profile.KnownAbilitiesIds.Count} groups={profile.GroupAbilityIds.Count} blockBits={profile.AbilityBlockBits}"
                + (!ReferenceEquals(profile, World.ArchetypeProfile.Bard) ? " (r143 CURATED per-class bar + generic-core knowns - live run arbitrates)" : string.Empty));
            foreach (CommandLineArgs commandLineArg in Enum.GetValues<CommandLineArgs>())
            {
                string argValue = GetCommandLineArg(commandLineArg, string.Empty);

                if (string.IsNullOrEmpty(argValue)) { continue; }

                Console.WriteLine($"[HOST] {commandLineArg} -> {argValue}");
            }
            
            Net.GameServer server = new Net.GameServer(config ?? new GameServerConfig());
            server.Catalog = Catalog; // r121: the catalog snapshot (the truth line above)
            _transport = new UdpGameTransport(server);
            _sequencer = new NativeConnectSequencer(server, _alloc, _transport, store, xclient);
            _registry = new ActorRegistry(_bus, _clock);
            _broadcast = new BroadcastManager(_bus, _registry, _visibility,
                new RealPacketEmitter(_transport, key => server.Sessions.FirstOrDefault(s => s.ClientKey == key), _alloc, SchemaRegistry.Instance, _channelAllocator),
                SchemaRegistry.Instance);
            _broadcast.InstallSubscriptions();
            SchemaRegistry.Instance.LoadAll();
            SeedProofOfLoopNpc();
        
            // NMT control-channel replies / keep-alive are pushed via this callback
            // (the server is otherwise a pure request/response handler).
            server.SendPacket = (cs, bytes) =>
            {
                if (cs.RemoteEndpoint != null)
                {
                    _transport.Send(cs.RemoteEndpoint, bytes);
                }
            };
            
            _sequencer.WireHandshake();
            
            // ── SPAWN_REPLAY: arm the full captured-stream replay path ──
            // Loaded ONCE here (before any client connects) because the handshake
            // cookie must carry the captured initial_seq (StatelessConnect patches
            // cookie[0:2] → InReliableBase=1977). The replay stream then carries the
            // captured NetGUID registration context our synthetic path lacks.
            // Synthetic path stays the default; this is purely additive and gated.

            bool spawnReplay = GetCommandLineArg(CommandLineArgs.SPAWN_REPLAY, false);
        
            if (spawnReplay)
            {
                ReplayData? replay = TryLoadReplay();
                if (replay != null)
                {
                    server.ReplayInitialSeqOverride = replay.InitialSeq;
                    _sequencer.ReplayData = replay;
                    Console.Error.WriteLine($"[Host] SPAWN_REPLAY armed: {replay.LoadedPacketCount} packets, initial_seq={replay.InitialSeq} (InReliableBase={replay.InitialSeq & 0xFFF})");

                    // AOC_DECODE_REPLAY=1: decode the entire loaded replay into a resolved-name
                    // transcript (Debugging/output/replay_full.json) in the background, so live
                    // replay runs self-document. A full decode is ~3.5 min, so it runs off the
                    // startup path and just logs when finished.
                    if (GetCommandLineArg(CommandLineArgs.AOC_DECODE_REPLAY, false))
                    {
                        _ = Task.Run(() =>
                        {
                            try
                            {
                                ReplayJsonEmitter emitter = new ReplayJsonEmitter();
                                new FullReplayReader().Run(replay!, emitter);
                                Console.Error.WriteLine($"[Host] AOC_DECODE_REPLAY: wrote transcript ({emitter.ChannelCount} channels) to Debugging/output/replay_full.json");
                            }
                            catch (Exception ex)
                            {
                                Console.Error.WriteLine($"[Host] AOC_DECODE_REPLAY failed: {ex.Message}");
                            }
                        });
                    }
                }
                else
                {
                    Console.Error.WriteLine("[Host] SPAWN_REPLAY set but replay_data.bin could not be loaded — falling back to synthetic spawn");
                }
            }

            // Register clients with the broadcast manager only once the world is
            // ready (after the player spawn is delivered), so property/movement
            // deltas fan out after LoadMap — not before. Spawn bunches are delivered
            // directly by the sequencer; OnClientWorldReady fires at that point.
            _sequencer.OnClientWorldReady += cs => _broadcast.AddClient(cs.ClientKey);
        }

        /// <summary>
        /// Phase 6a proof-of-loop: seed one NPC into the world (opt-in via AOC_SPAWN_NPC=1) so the
        /// 20 Hz tick emits it to every connecting client through the real emitter. The NPC reuses the
        /// known-good PlayerPawn archetype/class path so the real client reliably renders it; 6e swaps
        /// in real creature classes from the SDK dump. Registry.Spawn fires ActorSpawned → BroadcastManager
        /// → VisibilityManager, so the next tick opens the actor channel on the client.
        /// </summary>
        private void SeedProofOfLoopNpc()
        {
            if (!GetCommandLineArg(CommandLineArgs.AOC_SPAWN_NPC, false)) { return; }

            ulong npcGuid = _alloc.AllocateNpcGuid();
            SimulationActor npc = new SimulationActor
            {
                NetGuid = npcGuid,
                Type = ActorType.NPC,
                OwnerClientKey = "",
            };

            ActorRuntime rt = npc.Runtime;
            rt.ActorNetGuid = npcGuid;
            rt.ActorServerId = 60;
            rt.ActorRandomizer = SpawnEmitters.RandomHash(npcGuid);
            rt.ArchetypeNetGuid = SpawnEmitters.PawnArchetypeObj;
            rt.ArchetypeServerId = 60;
            rt.ArchetypeRandomizer = SpawnEmitters.RandomHash(SpawnEmitters.PawnArchetypeObj);
            rt.LevelNetGuid = SpawnEmitters.PcLevelObj;
            rt.LevelServerId = 60;
            rt.LevelRandomizer = SpawnEmitters.RandomHash(SpawnEmitters.PcLevelObj);
            rt.SerializeLocation = true;
            rt.QuantizeLocation = true;
            // Fixed 6a spawn point = the Phase 5 fixture ground truth (see
            // SpawnEmitters.ProofOfLoop*), so the emitter decode-back test asserts the
            // exact location the real client must render in M7.
            rt.LocationScaledX = SpawnEmitters.ProofOfLoopScaledX;
            rt.LocationScaledY = SpawnEmitters.ProofOfLoopScaledY;
            rt.LocationScaledZ = SpawnEmitters.ProofOfLoopScaledZ;
            rt.LocationMaxBits = SpawnEmitters.ProofOfLoopLocationMaxBits;

            _registry.Spawn(npc);
        }

        /// <summary>
        /// Locate + load replay_data.bin. Resolution order:
        ///   SPAWN_REPLAY_FILE (explicit path) → Resources\replay_data.bin under
        ///   AppContext.BaseDirectory (matches the captured_*.bin fixture convention)
        ///   → replay_data.bin in the current directory.
        /// </summary>
        private static ReplayData? TryLoadReplay()
        {
            string? explicitPath = null;
            string[] candidates = explicitPath is { Length: > 0 }
                ? [explicitPath]
                : [
                    Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin"),
                    Path.Combine(Directory.GetCurrentDirectory(), "replay_data.bin"),
                ];

            foreach (string candidate in candidates)
            {
                if (!File.Exists(candidate))
                {
                    Console.WriteLine($"{candidate} MISSING");
                    continue;
                }
                ReplayData? replay = ReplayData.TryLoad(candidate);
                if (replay != null) { return replay; }
            }

            return null;
        }
    
        /// <summary>
        /// Start the game server: begin listening on UDP and start the 20 Hz replication tick.
        /// Idempotent — calling multiple times has no effect.
        /// </summary>
        public void Start()
        {
            if (_started) return;
        
            _started = true;
            _transport.Start();
        
            // Replication tick at the configured cadence (default 20 Hz).
            TickConfig tick = new TickConfig();
            int intervalMs = (int) (1_000_000 / tick.ReplicationHz / 1000);
            _replicationTick = new Timer(_ => _broadcast.Tick(), null, 0, intervalMs);
        }

        /// <summary>
        /// Stop the game server: dispose the replication tick timer, dispose the sequencer, and stop UDP transport.
        /// </summary>
        public void Stop()
        {
            _replicationTick?.Dispose();
            _replicationTick = null;
            _sequencer.Dispose();
        
            if (!_started) { return; }
        
            _transport.Stop();
            _started = false;
        }

        /// <summary>Disposes resources by calling Stop(). Implements IDisposable.</summary>
        public void Dispose() => Stop();
        
        /// <summary>
        /// Handles named arguments (e.g., "KEY VALUE" on the command line).
        /// Falls back to an environment variable of the same name when the key is
        /// not present as a CLI arg — the documented "env-var gates" convention
        /// (STATUS.md, RUNBOOK-live-client.md) sets these with "set AOC_*=1".
        /// Precedence: CLI arg > env var > defaultValue.
        /// </summary>
        /// <param name="key"></param>
        /// <param name="defaultValue"></param>
        /// <returns></returns>
        public static string GetCommandLineArg(CommandLineArgs key, string defaultValue)
        {
            return FindArgValue(Environment.GetCommandLineArgs(), key.ToString())
                   ?? Environment.GetEnvironmentVariable(key.ToString()) ?? defaultValue;
        }

        /// <summary>
        /// r114b: shared CLI-arg lookup. Accepts BOTH spellings: the pair form "NAME value" and the
        /// single-token "NAME=value" (the form every shell copy-paste naturally produces - the r114
        /// calibration run found users writing "NAME=622860", which the old pair-only lookup silently
        /// ignored). A bare trailing "NAME" (no value) = not found (the caller falls back to env/default).
        /// Exact, case-sensitive name match. A quoted non-numeric value parses to nothing downstream =
        /// the knob's default - always verify the [HOST] NAME -> value echo line at startup.
        /// </summary>
        public static string? FindArgValue(string[] args, string name)
        {
            string eq = name + "=";
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a.StartsWith(eq, StringComparison.Ordinal))
                {
                    return a.Substring(eq.Length); // "NAME=a=b" -> "a=b"
                }
                if (a.Equals(name, StringComparison.Ordinal))
                {
                    return i + 1 < args.Length ? args[i + 1] : null;
                }
            }
            return null;
        }

        // Accepts the documented gate spellings: "1"/"true" enable, "0"/"false" disable,
        // anything else (or absent) falls back to defaultValue. CLI arg wins over env var.
        public static bool GetCommandLineArg(CommandLineArgs key, bool defaultValue)
        {
            return ParseGateBool(FindArgValue(Environment.GetCommandLineArgs(), key.ToString()))
                   ?? ParseGateBool(Environment.GetEnvironmentVariable(key.ToString())) ?? defaultValue;

            static bool? ParseGateBool(string? value) => value?.ToUpper() switch
            {
                "1" or "TRUE" => true,
                "0" or "FALSE" => false,
                _ => null
            };
        }

        public static int GetCommandLineArg(CommandLineArgs key, int defaultValue) => int.TryParse(GetCommandLineArg(key, defaultValue.ToString()), out int result) ? result : defaultValue;

        public static long GetCommandLineArg(CommandLineArgs key, long defaultValue) => long.TryParse(GetCommandLineArg(key, defaultValue.ToString()), out long result) ? result : defaultValue;
    }
}
