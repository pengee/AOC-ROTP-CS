// Phase D — per-class spawn emitters (port of net/pc_emitter.cpp Session G wiring).
// Each emitter builds the full actor-open bunch payload for one actor class,
// drawing NetGUIDs from a PlayerNetGuidBlock (PC=base+0, Pawn=base+2,
// PlayerState=base+4) and the static content-addressable archetype/level GUIDs.
// The RepLayout property tail we have not yet reverse-engineered is spliced in
// verbatim from the captured fixtures.

using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Per-player spawn profile (character name, channel assignment, ...).
    /// </summary>
    public sealed class SpawnProfile
    {
        public uint PcChannel = 3;
        public uint PcChSequence = 954;
        public string CharacterName = "StevenSharif";
        public uint ServerId = 60;
        public double SpawnX = -777664.5;
        public double SpawnY = 616578.7;
        public double SpawnZ = 15952.0;
        public int LocationMaxBits = 24;

        /// <summary>
        /// The pawn's spawn facing in degrees (yaw, quantized at 360/65536 on the wire).
        /// 330.47 = the captured spawn facing (the ch78 pawn's quantized yaw — the same class
        /// of game-state spawn parameter as the location). The rot wire shape with a nonzero
        /// yaw = has + pitch(flag clear) + yaw(flag set + 16b) + roll(flag clear) = 20 bits,
        /// giving the capture's exact 296-bit transform.
        /// </summary>
        public double SpawnYawDegrees = 330.47;

        /// <summary>
        /// True when the logging-in account has been flagged as a GM. When set, the PC spawn
        /// export section includes the GlobalGMCommands export; otherwise it is omitted (the
        /// default). Source: set by the account/auth layer onto <c>ClientSession.IsGm</c>, which
        /// NativeConnectSequencer copies here during spawn assembly.
        /// </summary>
        public bool IsGm { get; set; }

        /// <summary>
        /// RUNG-3 (2026-10-20i): the selected character's CustomizationJson (the client
        /// creator's own payload, captured by the XClient CreateCharacter flow). When
        /// non-null, AppearanceChainEmitter synthesizes the ch19 morph block from it
        /// (AppearanceStoreMapper -> MorphBlockSynthesizer.Build) instead of the rung-2
        /// captured struct slice. The sequencer populates this only while
        /// AOC_APPEARANCE_FROM_STORE is armed (default ON).
        /// </summary>
        public string? AppearanceJson { get; set; }

        /// <summary>
        /// r107: when armed (AOC_PS_NAME=1), the PS actor-open appends a [1][1] actor-root block
        /// whose wB-form walk chain writes PlayerNamePrivate = CharacterName (the 3D pawn nametag
        /// reads the client-local PS.PlayerName; r52 law). The v81d r107 fixture-replay trace proved
        /// the genuine PS open carries NO content blocks (zero ReadContentBlockHeader reads on the
        /// byte-identical ch193 delivery) — this write is INTRODUCED, not copied, and PlayerNamePrivate
        /// IS CPF_Net (r43 gate satisfied). Default OFF until the live ordinal A/B passes.
        /// </summary>
        public bool PsNameWrite { get; set; }

        /// <summary>
        /// r107: the engine walk visit-ordinal of PlayerNamePrivate in AoCPlayerStateBP_C's RepLayout
        /// (AOC_PS_NAME_ORD; the r99b walk-ordinal space, NOT the schema handle — cf. the wB chain's 9/53
        /// where the field map says 13). SETTLED by the r107 live A/B: 23 = bIsABot (client-named),
        /// 29 = past the class property-cmd array end ('Invalid property terminator handle') ⇒ 28 =
        /// PlayerNamePrivate, the last net property — the shipped default.
        /// </summary>
        public uint PsNameVisitOrdinal { get; set; } = 28;

        /// <summary>
        /// r107 A/B probe (AOC_PS_NAME_ORD2): an OPTIONAL second chain entry at this ordinal, also
        /// carrying the name — one run discriminates two adjacent FString slots (the ord-23 run
        /// anchored bIsABot@23; the ord-28 run consumed clean with the tag unchanged ⇒ 28 is a
        /// different FString slot, e.g. UniqueID, and/or the tag caches). 0 = single entry.
        /// </summary>
        public uint PsNameVisitOrdinal2 { get; set; }

        /// <summary>
        /// r107p (2026-11-27): THE SELF-NAMETAG FIX — the name rides INSIDE the ch3 spawn-route
        /// BaseCharacterInfo block (visit-8 walk chain, the r105b live-proven Ch19WrapperEmitter
        /// block-1 law form, sparse to the name visit alone). The r107o x64dbg trace proved the
        /// tag is a STALE PAINT: the nameplate binds from the BaseCharacterInfo record
        /// (pawn+0x7C8 → FString +0x130) at actor-creation moments — both inside ch3 bunch
        /// consumption — and nothing repaints; the ch19 name write lands 0.39 s AFTER the final
        /// paint (WPUSH count stays 2 all session). Writing the record during the ch3 block
        /// processing puts the name in place BEFORE the bind paints. AOC_BCI_NAME=0 restores the
        /// old SIP(0) empty-interior block. The ch19 wrapper's duplicate name write stays
        /// (same value, proven harmless — it is what finally populated the record r107o saw).
        /// </summary>
        public bool BciNameOnRoute { get; set; } = true;

        /// <summary>
        /// r122h (2026-12-09) THE BCI IDENTITY LAW (AOC_BCI_IDENTITY, DEFAULT ON since r140 - the
        /// live A/B passed: RERUN-B5 2026-12-20 rendered the correct race/class/gender labels):
        /// THE RACE CARRIER IS FOUND - the BaseCharacterInfo record IS a UPlayerInfo instance
        /// (client log: "InternalLoadObject loaded PlayerInfo ...PlayerPawn_C_....BaseCharacterInfo"),
        /// and UCharacterInfo declares Race @0x128 + Gender @0x129 as plain NET + RepNotify - the only
        /// replicated race/gender site on the player wire. The morph struct's Gender/Race/Class stay
        /// RepSkip-ABSENT (the r104 M1 tiling is zero-slack: no room) and B7 LIVE proved the ord-4
        /// record alone never carries race (the generic id = the race-less male base for Vek-F and
        /// Kaelar-M alike). ORDINALS (the v81b BaseCharacterInfo leaf table + SDK declaration order):
        /// bReplicates/cmd0, bIsActive/cmd1, CharacterGuid/cmd2 (4x u32 = SIP 3..6), CharacterType/
        /// cmd3 (absent in the genuine sparse chain), CharacterName/cmd4 = SIP 8 (the r107p live
        /// anchor) => RACE = SIP 9, GENDER = SIP 10. WIDTHS: IntrepidNet bit-packs enums to
        /// ceil(log2(MAX+1)) bits - ERole rides 3b in the bit-exact G3c root tiling - so ECharacterRace
        /// (MAX 10, values 0..10) = 4b and ECharacterGender (MAX 3, values 0..3) = 2b. Both ride the
        /// SAME ch3 chain as the name, i.e. inside the record before any appearance bind. Nulls =
        /// sparse skip (the name-only chain - rows without resolvable json keys).
        /// </summary>
        public bool BciIdentityOnRoute { get; set; }
        public int? BciRace { get; set; }
        public int? BciGender { get; set; }

        /// <summary>
        /// r123 W5 THE WORLD CARRIER (D4.2 BASE BODY LAW): the identity ordinals ALSO ride the
        /// pawn's OWN ch19 region-955 BaseCharacterInfo block (Ch19WrapperEmitter block 1) - the
        /// BCI the pawn actually binds and whose Race/Gender the appearance-component
        /// construction-time seed reads (mirror bytes +0x782/+0x783, seeded ONCE at component
        /// construction; no net path re-pushes them). The sequencer sets it only when
        /// AOC_BCI_IDENTITY_WORLD is on AND identity values resolved; the ch3 route
        /// (BciIdentityOnRoute) stays independent. False = byte-identical emission.
        /// </summary>
        public bool BciIdentityInWorld { get; set; }

        /// <summary>
        /// r122i/r122j: the LIVE wire handles for Race/Gender in the BaseCharacterInfo walk chain.
        /// THE DERIVED TRUTH (r122j): Race=10, Gender=11 - proven three ways: (1) the v81b live trace
        /// anchors CharacterName=8; (2) the B8 client died at 'ReadHandle=9, Property=
        /// CreatureOwnerName' (a live-build insertion absent from the stale SDK - the r104 trap);
        /// (3) the UE4SS_ObjectDump.txt live property table: CharacterName 0x130 (FString, 1 visit)
        /// -> CreatureOwnerName 0x140 (FString, 1 visit) -> Race 0x150 -> Gender 0x151 - ZERO GAP,
        /// consecutive scalar visits. Live enums verified = ECharacterRace/ECharacterGender (widths
        /// 4b/2b unchanged). The AOC_BCI_RACE_ORD/AOC_BCI_GENDER_ORD knobs stay for future A/Bs.
        /// Ascending-order law: genderOrdinal > raceOrdinal > 8.
        /// </summary>
        public int BciRaceOrdinal { get; set; } = 10;
        public int BciGenderOrdinal { get; set; } = 11;
    }

    public static class SpawnEmitters
    {
        /// <summary>
        /// Deterministic Randomizer hash (mirrors NetGuidAllocator::alloc_rnd_for).
        /// </summary>
        public static uint RandomHash(ulong obj)
        {
            ulong hash = obj * 0x9E3779B97F4A7C15UL;
            hash ^= hash >> 33;
            hash *= 0xFF51AFD7ED558CCDUL;
            hash ^= hash >> 33;
            return (uint) hash;
        }

        // ── Phase 6a: fixed proof-of-loop NPC spawn location ──
        // Scaled 1/10-cm units that decode to the Phase 5 fixture ground truth
        // (loc = [-777664.5, 616578.7, 15952.0] cm, SpawnWriterTests.RoundTrip). Shared by the
        // live AOC_SPAWN_NPC seed (GameServerHost.SeedProofOfLoopNpc) and the emitter
        // decode-back test, so the unit test asserts the exact point the real client must render.
        public const int ProofOfLoopScaledX = -7776645;
        public const int ProofOfLoopScaledY = 6165787;
        public const int ProofOfLoopScaledZ = 159520;
        public const int ProofOfLoopLocationMaxBits = 24;

        // ── Shared static export GUIDs (content-addressable, identical on all clients) ──

        internal const ulong PcArchetypeObj = 3503756484819958835UL;
        internal const ulong PcLevelObj = 16442478405498561049UL;

        // /Script/GameSystemsPlugin module package ObjectId — outer STUB for the four PC component
        // CLASS export chains (unpathed, genuine GMCommands-chain shape; see BuildPcExportEntries).
        // Fixed project constant (never captured).
        internal const ulong GameSystemsPluginModuleObj = 0x4753504C00000001UL;

        // Pawn export GUIDs (mirror C++ player_pawn_emitter.cpp PM107 baseline).
        internal const ulong PawnArchetypeObj = 9327572450991073355UL;   // Default__PlayerPawn_C (captured CDO)
        private const ulong PawnArchetypeOuterObj = 4074085207143396458UL; // /Game/ThirdPersonCPP/Blueprints/PlayerPawn (PC outer + 1)

        // Well-known pawn CLASS GUIDs (static, identical on every client — NOT per-player
        // captured data). The live client resolves these from its own package map, so the pawn
        // ActorOpen export section need not re-export them. They are class identity constants
        // exactly like PcArchetypeObj/PcLevelObj; the only difference is the client already knows
        // them (the player-pawn path therefore exports only the six component sub-objects).
        // Source: the genuine capture decode (PawnSpawnTopologyTests) — srv=0/rnd=0, i.e. class
        // constants, transcribed as named project constants to keep the emitter capture-free.
        // CAPTURE-ERA CONSTANT (P6.4 session-1 correction, 2026-09-29): 0x6D5B8B6E7A3DDD97 is
        // the GOBLIN class CDO (Default__Goblin_LanguidGoblin_C â the v2/liveclient traces
        // register it to that path) â the capture's ch78/94/111 "player pawn" channels are
        // goblin spawns. NOT resolvable as the player-pawn archetype (ch4 "Unresolved Archetype
        // GUID. Guid not registered!" in the session-1 run). Retained as the capture/template
        // constant; the LIVE pawn SNA uses PawnClassCdoGuid below.
        internal const ulong PawnClassArchetypeObj = 0x6D5B8B6E7A3DDD97UL;

        // The minted PLAYER-PAWN class CDO GUID. The client's true static CDO GUID for
        // PlayerPawn_C is not known offline, so we mint one and REGISTER it via NetGuidAssign
        // (the mechanism proven in the session-1 run: the PS component classes resolved through
        // it): NativeConnectSequencer assigns (PawnClassCdoGuid, ServerId, RandomHash(guid)) to
        // "/Game/ThirdPersonCPP/Blueprints/PlayerPawn.Default__PlayerPawn_C" and the pawn SNA
        // writes the SAME 128 bits (PawnV3BlockGenerator stamps ArchetypeServerId/
        // ArchetypeRandomizer to match AssignOne).
        internal const ulong PawnClassCdoGuid = 0x51A9E2C701D0F001UL;
        // The BP-asset outer for the CDO leaf above (the export pair: asset -> CDO leaf).
        internal const ulong PawnClassAssetGuid = 0x51A9E2C701D0F000UL;
        internal const ulong PawnClassLevelObj = 0xE42F6AFE6AC5E219UL;      // pawn PersistentLevel

        // PlayerState export GUIDs (deterministic placeholders; the client resolves the
        // class by the blueprint path carried in the export, not by the GUID value).
        internal const ulong PsArchetypeObj = 0x6123_4567_89AB_CDEFUL;       // Default__AoCPlayerStateBP_C
        internal const ulong PsArchetypeOuterObj = 0x6123_4567_89AB_CDEEUL;  // /Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP

        // The four PC component classes (module = GameSystemsPlugin per Dumper-7 SDK header
        // GameSystemsPlugin_classes.hpp — the ExportObject/InstancedReference members of
        // AAoCPlayerController). These are minted fresh (never captured) and registered in the
        // PC actor-open export section so the client resolves each sub-object's class.
        // THREE of the four SDK members: IntrepidSocialComponent is omitted — the full-proven-shape
        // export chains (pathed module outer + checksums, mirroring the live-resolved PersistentLevel
        // chain) cost ~650 bits each and the bunch header's BunchDataBits caps at SerializeInt(8192);
        // four chains measured 8745 bits (wraps to 554). The genuine PC open itself carries only ONE
        // dynamic sub-object, so three is a defensible P3 subset (P4 root-first restructure supersedes).
        internal static readonly string[] PcComponentScriptPaths =
        [
            "/Script/GameSystemsPlugin.ActionResponseComponent",
            "/Script/GameSystemsPlugin.LevelingComponent",
            "/Script/GameSystemsPlugin.CombatProfileComponent"
        ];

        // HYPOTHESIS: the 3 dynamic PlayerState sub-object classes. AAoCPlayerState (SDK) has ZERO
        // component members, so the real class names are unknown — they are hypothesized to mirror
        // the PC's component classes. Resolve via IDA (PlayerState::ReplicateSubobjects) or the live
        // client. GUIDs are minted (never captured), so pure first-principles still holds.
        internal static readonly string[] PsComponentScriptPaths =
        [
            "/Script/Engine.DefaultSceneRoot",
            "/Script/GameSystemsPlugin.ActionResponseComponent",
            "/Script/GameSystemsPlugin.LevelingComponent",
            "/Script/GameSystemsPlugin.IntrepidSocialComponent"
        ];

        /// <summary>
        /// Deterministically derive a component sub-object / class NetGUID ObjectId from the
        /// owning actor's ObjectId + a salt. Well-distributed, non-zero, and NEVER a captured
        /// value (pure first-principles minting).
        /// </summary>
        public static ulong DeriveComponentObjId(ulong baseObj, uint salt)
        {
            ulong h = baseObj * 0x9E3779B97F4A7C15UL + salt * 0x85EBCA6BUL;
            h ^= h >> 29;
            h *= 0xC2B2AE35UL;
            h ^= h >> 31;
            return h | 0x1UL;
        }

        /// <summary>
        /// Deterministically mint the component CLASS GUID (distinct ObjectId space from the
        /// instance GUID, so the content-block ClassObj reference resolves to the UClass while the
        /// SubObj reference resolves to the instance). Never a captured value (pure first-principles).
        /// </summary>
        public static ulong DeriveComponentClassObjId(ulong baseObj, uint salt) => DeriveComponentObjId(baseObj, salt + 1000);

        /// <summary>
        /// Deterministically mint the GlobalGMCommands SUB-OBJECT instance guid for a player's
        /// PC (salt 200 — clear of the component instance salts 1..3 and class salts 1001..1003).
        /// The genuine open's [0][0] block instantiates this sub-object from the
        /// <see cref="AssetStrings.AssetIds.GmCommandLeaf"/> class guid (the 2026-10-12 ch3 decode:
        /// sub 10341532 / class 485698175673737329 in the capture); ours mints both from the
        /// PC ObjectId, never captured.
        /// </summary>
        public static ulong DeriveGmCommandsObjId(ulong pcObjId) => DeriveComponentObjId(pcObjId, 200);

        // Minted BP_AOCHUD export guids (the HUD asset UPackage + its generated class). The
        // genuine registers the pair via a DEDICATED exports-only ch3 bunch right after the
        // open chain (the 2026-10-12 ch3 decode: asset 7805116325763694055
        // "/Game/UI/Widgets/BP_AOCHUD" + class 8463636446363390223 "BP_AOCHUD_C"); the client
        // resolves by path, so minted identity values are used (never captured).
        internal const ulong HudAssetObj = 0x51A9E2C701D0F010UL;   // /Game/UI/Widgets/BP_AOCHUD
        internal const ulong HudClassObj = 0x51A9E2C701D0F011UL;   // BP_AOCHUD_C

        /// <summary>
        /// Build the PackageMap export entries for the PC ActorOpen:
        ///   [0] Default__AoCPlayerControllerBP_C → /Game/.../AoCPlayerControllerBP
        ///   [1] PersistentLevel → Verra_World_Master → /Game/Levels/Verra_World_Master
        ///   [2] (INIT CHAIN) GlobalGMCommands class (ObjectId 485698175673737329) — the genuine
        ///       open's export section carries this chain for EVERY player (the 2026-10-12 ch3
        ///       decode: guid 485698175673737329, path "GlobalGMCommands", outer = the
        ///       /Script/GameSystemsPlugin module package), and the open's [0][0] block then
        ///       instantiates the sub-object from it. The 2026-08-19 "poisons the bunch" finding
        ///       is SUPERSEDED on two counts: (a) the stub declared the CAPTURE's checksum
        ///       0xCAAAEE3E — per the 2026-10-10i CHECKSUM LAW a declared nonzero mismatch
        ///       disconnects (0 = the check skips); (b) the captured module-outer guid was
        ///       unregistered in our sessions — the MINTED module outer
        ///       (<see cref="GameSystemsPluginModuleObj"/>) is the live-proven form (the
        ///       component class chains resolve through it every run).
        /// </summary>
        /// <param name="pcGuid">The PC actor's full minted NetGUID (ObjectId + ServerId + Randomizer).</param>
        /// <param name="includeGmCommands">When true, append the GlobalGMCommands export (the
        /// init-chain extension; the genuine sends it for every player, so the sequencer passes
        /// the AOC_SEND_PC_INIT_CHAIN flag through here).</param>
        public static List<ExportEntry> BuildPcExportEntries(FIntrepidNetworkGUID pcGuid, bool includeGmCommands = false)
        {
            ExportEntry leaf0 = ExportEntry.Asset(PcArchetypeObj, AssetStrings.Blueprints.PlayerController, 0x6b62891c, noLoad: false);
            ExportEntry outer0 = ExportEntry.Asset(4074085207143396457UL, AssetStrings.AssetPaths.PlayerController, 0, noLoad: false);
            leaf0.Outer = outer0;
            leaf0.HasChecksum = true;
            leaf0.Outer.HasChecksum = true;

            ExportEntry leaf1 = ExportEntry.Asset(PcLevelObj, AssetStrings.Assets.PersistentLevel, 0, noLoad: true);
            ExportEntry mid1 = ExportEntry.Asset(16604466839667550161UL, AssetStrings.Assets.GameWorld, 0, noLoad: true);
            ExportEntry outer1 = ExportEntry.Asset(12923414834320654503UL, AssetStrings.AssetPaths.GameWorld, 0, noLoad: true);
            mid1.Outer = outer1;
            leaf1.Outer = mid1;
            leaf1.HasChecksum = true;
            leaf1.Outer.HasChecksum = true;
            leaf1.Outer.Outer!.HasChecksum = true;

            List<ExportEntry> entries = [leaf0, leaf1];
            
            if (!includeGmCommands) return entries;

            // GlobalGMCommands class chain — shaped exactly like the live-proven component
            // class chains: a PATHED leaf + the MINTED module-package outer (both checksummed;
            // the declared values ride 0 per the 2026-10-10i CHECKSUM LAW). NoLoad=false on the
            // leaf so the UClass binds eagerly (the 2026-08-24 lesson), NoLoad=true on the
            // module outer (resident UPackage, the level-chain form).
            ExportEntry gmModuleOuter = new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = GameSystemsPluginModuleObj },
                HasPath = true,
                NoLoad = true,
                Path = AssetStrings.AssetPaths.GameSystemsPlugins,
                HasChecksum = true,
            };
            ExportEntry gmLeaf = new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = AssetStrings.AssetIds.GmCommandLeaf, ServerId = 0, Randomizer = 0 },
                HasPath = true,
                NoLoad = false,
                Path = AssetStrings.Assets.GmCommands,
                Outer = gmModuleOuter,
                HasChecksum = true,
            };
            entries.Add(gmLeaf);

            return entries;
        }

        /// <summary>
        /// Build the BP_AOCHUD export pair for the DEDICATED exports-only ch3 bunch (the genuine
        /// chSeq-956 form; the 2026-10-12 ch3 decode):
        ///   [0] the BP ASSET ("/Game/UI/Widgets/BP_AOCHUD", a full path with a null outer —
        ///       the genuine registers the asset guid with OuterGUID 0)
        ///   [1] the generated class ("BP_AOCHUD_C") pathed onto the asset entry.
        /// The genuine declared its session's computed checksum (2892960337) on the class; ours
        /// declares 0 per the 2026-10-10i CHECKSUM LAW. The HUD class registration is what the
        /// client's HUD init needs (the UISave/HUD crash family) and sits inside the open window
        /// in the genuine flow (f541, before the IntrepidInitialize event at f543).
        /// </summary>
        public static List<ExportEntry> BuildHudClassExportEntries()
        {
            ExportEntry asset = new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = HudAssetObj, ServerId = 0, Randomizer = 0 },
                HasPath = true,
                NoLoad = true,      // a UPackage asset path registration (the level-chain outer form)
                Path = AssetStrings.AssetPaths.HudWidget,
                HasChecksum = true, // declares 0 (the CHECKSUM LAW)
            };
            ExportEntry cls = new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = HudClassObj, ServerId = 0, Randomizer = 0 },
                HasPath = true,
                NoLoad = false,     // bind the BlueprintGeneratedClass eagerly (the component-class form)
                Path = AssetStrings.Assets.HudClass,
                Outer = asset,
                HasChecksum = true, // declares 0 (the CHECKSUM LAW)
            };
            return [asset, cls];
        }

        /// <summary>
        /// Build the PackageMap export entries for the PC ActorOpen, INCLUDING the four component
        /// CLASS export chains. Shape mirrors the archetype chain that is LIVE-VERIFIED to resolve
        /// (2026-08-24 run: archetype CDO loaded from its export entry): a PATHED leaf +
        /// PATHED module-package outer, both <c>NoLoad=false</c>.
        ///
        /// IDA-grounded resolution semantics (sub_42740F0 InternalLoadObject, export mode):
        ///  - UNPATHED entries (flags bit0=0) can NEVER yield an object — they are cache lookups
        ///    only. The earlier standalone unpathed INSTANCE exports resolved to NULL forever
        ///    ("InternalLoadObject loaded NULL") and are RETIRED; the genuine PC open carries no
        ///    instance exports either — the client constructs each component FROM ITS CLASS during
        ///    ReadContentBlockHeader and binds the SubObj GUID itself (same flow as the actor).
        ///  - PATHED entries pass flags bit1 (bNoLoad) into the resolver (sub_427EF30); with
        ///    NoLoad=true the client registers the path but NEVER LOADS the object — our class
        ///    GUIDs stayed path-without-object ("loaded NULL ... ignore (2)") ->
        ///    "Unable to read sub-object class" -> ContentBlockFail (2026-08-24 live run).
        ///    Class exports therefore MUST be NoLoad=false so the UClass binds eagerly.
        ///
        /// Export indices: 0 = PC archetype CDO, 1 = PersistentLevel,
        /// 2..5 = component class chains, (+GlobalGMCommands when GM).
        /// </summary>
        public static List<ExportEntry> BuildPcExportEntries(FIntrepidNetworkGUID pcGuid, FIntrepidNetworkGUID[] compInstance, bool includeGmCommands = false)
        {
            List<ExportEntry> entries = BuildPcExportEntries(pcGuid, includeGmCommands);

            // Component CLASS export chains — shaped BYTE-EQUIVALENT to the live-proven
            // PersistentLevel chain (2026-08-24 night run analysis): PATHED leaf + PATHED outer,
            // HasChecksum=true on every node. Evidence: the arch/level chains (checksummed,
            // pathed outers) register AND resolve synchronously ("… has network checksum N" logs),
            // while the previous class attempts failed — unpathed stub outer + no checksum flag
            // left the GUID unregistered ("Unable to resolve object from path … Outer: NULL",
            // sub_4288D60 miss). NoLoad: leaf=false (force-bind the UClass like the arch CDO);
            // outer=true (module UPackage is resident; level chain proves noLoad=true resolves).
            // Paths are ABSOLUTE (/Script/...), so the outer is used for registration identity,
            // not relative-path building.
            //
            // BUDGET: BunchDataBits caps at SerializeInt(8192). Measured after this shape change
            // (see PcV3BlockGeneratorTests) the payload must stay <= 8191 bits.
            for (int i = 0; i < PcComponentScriptPaths.Length && i < compInstance.Length; i++)
            {
                ulong classObj = DeriveComponentClassObjId(pcGuid.ObjectId, (uint)(i + 1));
                ExportEntry moduleOuter = new ExportEntry
                {
                    Guid = new FIntrepidNetworkGUID { ObjectId = GameSystemsPluginModuleObj },
                    HasPath = true,
                    NoLoad = true,
                    Path = "/Script/GameSystemsPlugin",
                    HasChecksum = true,
                };
                
                entries.Add(new ExportEntry
                {
                    Guid = new FIntrepidNetworkGUID { ObjectId = classObj, ServerId = pcGuid.ServerId, Randomizer = pcGuid.Randomizer },
                    HasPath = true,
                    NoLoad = false,
                    Path = PcComponentScriptPaths[i],
                    Outer = moduleOuter,
                    HasChecksum = true,
                });
            }
            return entries;
        }

        /// <summary>
        /// r46 (2026-10-24d): the PAWN-ARCHETYPE WARM-UP entries - the same eager pair the
        /// pawn open and the ch19 fragA export (the CDO leaf + its package outer), sent on a
        /// dedicated exports-only ch3 bunch BEFORE the first ch4 bunch. The first attempt's
        /// eager load may fail-and-drop one packet (the package not yet resident), but the
        /// failed attempt TRIGGERS the client's async package load and the reliable
        /// retransmission lands after it completes - so every later reference (the ch4 open,
        /// the ch19 SNA) resolves from the bound cache. See
        /// <see cref="PcV3BlockGenerator.BuildExportsOnlyBunch"/> for the recovery rationale.
        /// </summary>
        public static ExportEntry[] BuildPawnArchetypeWarmupEntries()
        {
            ExportEntry package = ExportEntry.Asset(9839620482321143831UL, AssetStrings.AssetPaths.PlayerPawn, 0, noLoad: false);
            ExportEntry cdo = ExportEntry.Asset(PawnArchetypeObj, "Default__PlayerPawn_C", 0, noLoad: false);
            cdo.Outer = package;
            return [package, cdo];
        }

        /// <summary>
        /// Legacy synthetic pawn export entries (archetype + PersistentLevel chain) — the
        /// pre-2026-08-16 shape, kept for the generic NPC spawn path (RealPacketEmitter), which
        /// has no player NetGUID block. The player-pawn path uses the capture-derived
        /// <see cref="BuildPawnExportEntries(FIntrepidNetworkGUID, PlayerNetGuidBlock, uint)"/>.
        /// Real NPC export entries are pending the archetype survey.
        /// </summary>
        public static List<ExportEntry> BuildPawnArchetypeExportEntries()
        {
            ExportEntry leaf0 = ExportEntry.Asset(PawnArchetypeObj, AssetStrings.Blueprints.PlayerPawn, 0, noLoad: false);
            ExportEntry outer0 = ExportEntry.Asset(PawnArchetypeOuterObj, AssetStrings.AssetPaths.PlayerPawn, 0, noLoad: false);
            leaf0.Outer = outer0;

            ExportEntry leaf1 = ExportEntry.Asset(PcLevelObj, AssetStrings.Assets.PersistentLevel, 0, noLoad: true);
            ExportEntry mid1 = ExportEntry.Asset(16604466839667550161UL, AssetStrings.Assets.GameWorld, 0, noLoad: true);
            ExportEntry outer1 = ExportEntry.Asset(12923414834320654503UL, AssetStrings.AssetPaths.GameWorld, 0, noLoad: true);
            mid1.Outer = outer1;
            leaf1.Outer = mid1;

            return [leaf0, leaf1];
        }

        /// <summary>
        /// Build the REAL pawn ActorOpen PackageMap export entries, derived from the capture
        /// (2026-08-16, closure-verified decode of the export-preserving re-extraction —
        /// Debugging/output/pawn_fullbunch_exports.md; owner doc wire/NetGUID_Exports_Wire_Format.md).
        ///
        /// The real server exports SIX component sub-objects (NOT archetype/level): each entry
        /// is a leaf with the component's NetGUID, flags 0x07 (hasPath|noLoad|hasChecksum),
        /// a recursive outer = the pawn actor's own GUID with flags 0x06 (no path), then the
        /// component-name FString and a class-constant checksum. GUID ObjectIds are the
        /// stride-2 block slots pawn+{6,8,10,12,14,16}:
        ///   +6 Alignment, +8 InteractInfo, +10 BaseCharacterInfo, +12 CombatInfo,
        ///   +14 AbilityComponent, +16 StatsComponent
        /// (the emulator block's own slot VALUES differ in order — mapping here is by NAME so
        /// the exported GUIDs equal the ones the V3 blocks reference).
        /// Section size 2793 bits, identical across all nine captured channels.
        /// </summary>
        public static List<ExportEntry> BuildPawnExportEntries(FIntrepidNetworkGUID pawnGuid, PlayerNetGuidBlock block, uint serverId, bool includeAppearance = false)
        {
            // The pawn's export section in the ch78/94/111 capture is exactly 6 entries
            // (one per component sub-object). The archetype and PersistentLevel are NOT in
            // this section — they are bound via the live server's pre-spawn NMT-18
            // NetGuidAssign bunches (3 of them: PC class, Pawn class, PS class), enabled
            // by the AOC_SEND_NETGUID_ASSIGN=1 CLI flag. Without that flag (the default),
            // the pawn SNA archetype ObjectId 0x6D5B8B6E7A3DDD97 is NOT_IN_CACHE on the
            // client and the pawn channel opens with no actor — verified 2026-08-31.
            // Total section size ~2793 bits; combined with the 4738-bit content stream
            // stays under the 8191-bit BunchDataBits cap.
            //
            // (The previous 2026-08-28 working live test did NOT use AOC_SEND_NETGUID_ASSIGN
            // and still succeeded, because BuildSpawnWithPossession's embedded
            // ClientRestart/CIC field-commands did the class registration implicitly. Once
            // BuildSpawnWithPossession was removed (2026-08-31, to retire the retired
            // ClientRestart model), the NetGuidAssign path is the only way to register
            // the Pawn class on the client without putting the archetype in the export.)
            // 2026-10-10i: the checksums MUST stay 0. The client VERIFIES a declared
            // export checksum against its own computed value at first guid resolution
            // (GetObjectFromNetGUID) and kills the connection on mismatch
            // (NetChecksumMismatch -> "Connection to the Realm timed out"): the
            // 2026-10-10h run declared the remote-pawn decode value for InteractInfo
            // (0xE2E9AD91) and the client computed 0xC24B8DEE for OUR instance -
            // instance-specific, unknowable without the client's algorithm. Declared 0
            // = the check SKIPS (proven M6 -> r17). Only verbatim genuine bytes (the
            // ch19 tail fragments) carry real checksums - those re-register
            // already-resolved guids, which empirically do not re-verify (r17).
            (ulong Obj, string Path, uint Checksum)[] components =
            [
                (block.AlignmentComponent, "AlignmentComponent", 0),
                (block.InteractInfo,       "InteractInfo",       0),
                (block.BaseCharacterInfo,  "BaseCharacterInfo",  0),
                (block.CombatComponent,    "CombatInfo",         0),
                (block.AbilityComponent,   "AbilityComponent",   0),
                (block.StatsComponent,     "StatsComponent",     0),
            ];

            // P6.4 session-1 run-2 fix: the pawn CLASS CDO pair rides the export section (the
            // PS-proven resolution shape: leaf CDO + BP-asset outer). Run 2 proved the NMT
            // NetGuidAssign flat path does NOT produce a resolvable archetype entry ("loaded
            // NULL" -> "Unresolved Archetype GUID"), while the PS archetype resolved through
            // exactly this export pair form.
            ExportEntry pawnAsset = ExportEntry.Asset(PawnClassAssetGuid, AssetStrings.AssetPaths.PlayerPawn, 0, noLoad: false);
            ExportEntry pawnCdo = ExportEntry.Asset(PawnClassCdoGuid, AssetStrings.Blueprints.PlayerPawn, 0, noLoad: false);
            pawnCdo.Outer = pawnAsset;

            // P6.4 session-1 run-5 fix: each component leaf MUST carry the pawn ACTOR as its
            // outer (the real server's form: "a recursive outer = the pawn actor's own GUID with
            // flags 0x06 (no path)" — pawn_fullbunch_exports.md). The client's stably-named
            // branch (ReadContentBlockHeader sub_3F2C340) requires the block GUID to be BOUND
            // to an object: the leaf's path resolves relative to the outer
            // (<pawn_actor>.AlignmentComponent) once the pawn actor's GUID binds at fragB's SNA,
            // via the queued-guid outer-dependency machinery. The previous bare-name + no-outer
            // leaves registered path-without-object ("InternalLoadObject loaded NULL") ->
            // "Stably named sub-object not found. Its level may have streamed out." -> all 6
            // component blocks skipped (the 2026-09-29 run-5 client log). Outer flags mirror
            // the capture's 0x06 (no path, noLoad, hasChecksum); the actor GUID is already
            // bound client-side (RegisterNetGUID_Client: ObjectId 16777218) when resolution fires.
            ExportEntry actorRef = new() { Guid = pawnGuid, NoLoad = true, HasChecksum = true };

            List<ExportEntry> entries = new List<ExportEntry>(components.Length + 2) { pawnAsset, pawnCdo };
            foreach ((ulong obj, string path, uint checksum) in components)
            {
                entries.Add(new ExportEntry
                {
                    Guid = new FIntrepidNetworkGUID { ObjectId = obj, ServerId = serverId, Randomizer = RandomHash(obj) },
                    HasPath = true,
                    NoLoad = true,
                    Path = path,
                    HasChecksum = true,
                    Checksum = checksum,
                    Outer = actorRef,
                });
            }

            // P2 (2026-10-05): the 7th component leaf — the stably-named "Character Appearance"
            // sub-object (the CharacterAppearanceComponent instance, pawn+18), the same
            // actor-outer + HasChecksum leaf shape as the six proven components. Bound by the
            // 8th/final content block's stably-named header (PawnV3BlockGenerator). Checksum
            // stays 0 (the 2026-10-10i NetChecksumMismatch law: declared nonzero values the
            // client cannot reproduce kill the connection at first resolution).
            if (includeAppearance)
            {
                entries.Add(new ExportEntry
                {
                    Guid = new FIntrepidNetworkGUID { ObjectId = block.Appearance, ServerId = serverId, Randomizer = RandomHash(block.Appearance) },
                    HasPath = true,
                    NoLoad = true,
                    Path = "Character Appearance",
                    HasChecksum = true,
                    Checksum = 0,
                    Outer = actorRef,
                });
            }
            return entries;
        }

        /// <summary>
        /// Build the PackageMap export entries for the PlayerState ActorOpen: the
        /// AoCPlayerStateBP CDO archetype plus the shared PersistentLevel (Verra) reference,
        /// mirroring BuildPcExportEntries / BuildPawnExportEntries so the client can resolve
        /// the AAoCPlayerState class from the blueprint path. The sub-object INSTANCE GUIDs
        /// (minted by the emitter) are exported with their class paths + the PS as outer, so the
        /// V3 blocks (which reference each sub-object by its full 128-bit FIntrepidNetworkGUID,
        /// IntrepidNetGuid.Write — per IDA sub_141E960 the client reads object refs as raw 128-bit)
        /// bind the inline GUID to its path via the export section. Pure first-principles: GUIDs are
        /// minted (never captured).
        /// </summary>
        public static List<ExportEntry> BuildPlayerStateExportEntries(FIntrepidNetworkGUID psGuid, FIntrepidNetworkGUID[] subInstance)
        {
            ExportEntry leaf0 = ExportEntry.Asset(PsArchetypeObj, AssetStrings.Blueprints.PlayerState, 0, noLoad: false);
            ExportEntry outer0 = ExportEntry.Asset(PsArchetypeOuterObj, AssetStrings.AssetPaths.PlayerState, 0, noLoad: false);
            leaf0.Outer = outer0;

            ExportEntry leaf1 = ExportEntry.Asset(PcLevelObj, AssetStrings.Assets.PersistentLevel, 0, noLoad: true);
            ExportEntry mid1 = ExportEntry.Asset(16604466839667550161UL, AssetStrings.Assets.GameWorld, 0, noLoad: true);
            ExportEntry outer1 = ExportEntry.Asset(12923414834320654503UL, AssetStrings.AssetPaths.GameWorld, 0, noLoad: true);
            mid1.Outer = outer1;
            leaf1.Outer = mid1;

            List<ExportEntry> entries = new List<ExportEntry> { leaf0, leaf1 };
            // The 4 sub-object instances (DefaultSceneRoot + 3 component classes), referenced in the
            // V3 blocks by their full 128-bit FIntrepidNetworkGUID (IntrepidNetGuid.Write), matching
            // the IDA-proven client read (sub_141E960); the export entry binds that GUID to its path.
            for (int i = 0; i < PsComponentScriptPaths.Length && i < subInstance.Length; i++)
            {
                entries.Add(new ExportEntry
                {
                    Guid = subInstance[i],
                    HasPath = true,
                    NoLoad = true,
                    Path = PsComponentScriptPaths[i],
                    Outer = new ExportEntry { Guid = psGuid },
                });
            }
            return entries;
        }

        /// <summary>
        /// Build the PC ActorOpen bunch payload. When <paramref name="pcObjId"/> is
        /// the captured value 10341530 and <paramref name="tailBits"/> is the captured
        /// RepLayout tail, the output byte-matches captured_pc_spawn_reassembled.bin
        /// (after stripping the 6-byte bunch header the fixture omits).
        /// </summary>
        public static byte[] BuildPcSpawn(ulong pcObjId, uint pcServerId, uint pcRandomizer, SpawnProfile profile)
        {
            FIntrepidNetworkGUID pcGuid = new FIntrepidNetworkGUID { ObjectId = pcObjId, ServerId = pcServerId, Randomizer = pcRandomizer };
            List<ExportEntry> exports = BuildPcExportEntries(pcGuid);
            ActorRuntime runtime = new ActorRuntime
            {
                ActorNetGuid = pcObjId,
                ActorServerId = pcServerId,
                ActorRandomizer = pcRandomizer,
                ArchetypeNetGuid = PcArchetypeObj,
                LevelNetGuid = PcLevelObj,
                SerializeLocation = true,
                QuantizeLocation = true,
                LocationScaledX = (int)Math.Round(profile.SpawnX * 10),
                LocationScaledY = (int)Math.Round(profile.SpawnY * 10),
                LocationScaledZ = (int)Math.Round(profile.SpawnZ * 10),
                LocationMaxBits = profile.LocationMaxBits,
            };

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = false,
                IsControl = true,
                BOpen = true,
                PackageMapExports = exports,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(2048);
            new ActorBuilder().BuildSpawn(PcSchema.Build(), runtime, context, writer);
        
            return writer.ToArray();
        }

        /// <summary>
        /// Build the PC ActorOpen bunch payload with possession embedded inside the
        /// V3 content blocks (after SNA), mirroring the real AOC server. Embedding
        /// ClientRestart inside the PC's own ActorOpen means it fires during PC
        /// channel opening, before Pawn/PlayerState channels open — same as the
        /// captured fixture. Use instead of <see cref="BuildPcSpawn"/> when a
        /// <see cref="PlayerNetGuidBlock"/> is available.
        /// </summary>
        public static byte[] BuildPcSpawnWithPossession(ulong pcObjId, uint pcServerId, uint pcRandomizer, SpawnProfile profile, PlayerNetGuidBlock block)
        {
            FIntrepidNetworkGUID pcGuid = new FIntrepidNetworkGUID { ObjectId = pcObjId, ServerId = pcServerId, Randomizer = pcRandomizer };
            List<ExportEntry> exports = BuildPcExportEntries(pcGuid);
            ActorRuntime runtime = new ActorRuntime
            {
                ActorNetGuid = pcObjId,
                ActorServerId = pcServerId,
                ActorRandomizer = pcRandomizer,
                ArchetypeNetGuid = PcArchetypeObj,
                LevelNetGuid = PcLevelObj,
                SerializeLocation = true,
                QuantizeLocation = true,
                LocationScaledX = (int)Math.Round(profile.SpawnX * 10),
                LocationScaledY = (int)Math.Round(profile.SpawnY * 10),
                LocationScaledZ = (int)Math.Round(profile.SpawnZ * 10),
                LocationMaxBits = profile.LocationMaxBits,
            };

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = false,
                IsControl = true,
                BOpen = true,
                PackageMapExports = exports,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(2048);
            new ActorBuilder().BuildSpawn(PcSchema.Build(), runtime, context, writer);

            return writer.ToArray();
        }

        /// <summary>
        /// Build the Pawn ActorOpen as a multi-fragment partial chain (P6.4 session-1 run-2
        /// fix; extended to N fragments 2026-10-05 for the P2 appearance payload):
        ///   fragment A: open + partial-initial, BunchDataBits = the export section (with the
        ///               pawn-class CDO pair, + the Character Appearance leaf when gated on),
        ///               0 content bits;
        ///   fragments B..: the content stream (SNA + the blocks) split at the 8191-bit
        ///               BunchDataBits cap — middle fragments = partial continuations
        ///               (PartialCont: no initial/final bit), the last = partial-final.
        /// All fragments carry consecutive reliable channel sequences (the fresh-channel
        /// accept rule, IDA sub_3F34BA0: the first bunch must be InSeq[ch]+1) and the ChName
        /// rides every reliable fragment (the P6.4 fix — a name-less fragment parses as null
        /// and the client drops it).
        /// </summary>
        public static List<byte[]> BuildPawnSpawnFragments(PlayerNetGuidBlock block, SpawnProfile profile, bool includeAppearance = false)
        {
            // 7616 bits = the GENUINE capture's own middle-fragment BDB (region#49:
            // 7616+7616+7616+6502) - the live-2026-10-05 lesson: 8191-bit fragments produce
            // 1051-byte datagrams that the client DROPS with SE_EMSGSIZE ("Received Packet
            // with bytes > max MTU"), parking the channel on the missing dependency.
            const int Cap = 7616;

            ulong pawnObj = block.Pawn;
            uint random = RandomHash(pawnObj);
            var (exports, exportBits, content, contentBits) = PawnV3BlockGenerator.BuildSplit(
                pawnObj, profile.ServerId, random, profile, block, includeAppearance);

            if (exportBits > Cap)
            {
                throw new InvalidOperationException(
                    $"Pawn open export fragment exceeds BunchDataBits: {exportBits}b (cap {Cap}).");
            }

            EmitContext fragA = new EmitContext
            {
                Channel = profile.PcChannel + 1,
                // First reliable bunch on a NEW channel must carry the connection base sequence
                // (InSeq[ch]+1; IDA sub_3F34BA0) — live run #3 lesson.
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = true,
                PartialInitial = true,
                PartialFinal = false,
                IsControl = true,
                BOpen = true,
                ExplicitHasPme = true,
                HasPmeValue = true,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            List<byte[]> bunches = new List<byte[]>(4);

            void AppendFragment(EmitContext context, byte[] payload, int bits)
            {
                Ue5BitWriter w = new Ue5BitWriter(2048);
                ActorBuilder.WriteBunchHeader(w, context, (uint)bits);
                for (int i = 0; i < bits; i++)
                {
                    int bit = (payload[i >> 3] >> (i & 7)) & 1;
                    w.WriteBit(bit);
                }
                bunches.Add(w.ToArray());
            }

            void AppendFragmentFromBits(EmitContext context, byte[] source, int srcBitOffset, int bits)
            {
                // The split offset is not byte-aligned (8191 % 8 != 0): extract the bit range
                // bit-wise into a fresh buffer so fragment N starts at its own bit 0.
                byte[] slice = new byte[(bits + 7) / 8];
                for (int i = 0; i < bits; i++)
                {
                    if (((source[(srcBitOffset + i) >> 3] >> ((srcBitOffset + i) & 7)) & 1) != 0)
                    {
                        slice[i >> 3] |= (byte)(1 << (i & 7));
                    }
                }
                AppendFragment(context, slice, bits);
            }

            AppendFragment(fragA, exports, exportBits);

            // The content stream split across initial-continuation fragments at the cap.
            int offset = 0;
            ushort chSeq = (ushort)(profile.PcChSequence + 1);
            while (offset < contentBits)
            {
                int chunk = Math.Min(Cap, contentBits - offset);
                bool final = offset + chunk >= contentBits;
                EmitContext frag = new EmitContext
                {
                    Channel = profile.PcChannel + 1,
                    ChSequence = chSeq,
                    IsReliable = true,
                    IsPartial = true,
                    PartialInitial = false,
                    PartialFinal = final,
                    IsControl = false,
                    BOpen = false,
                    ExplicitHasPme = true,
                    HasPmeValue = false,
                    ChNameIsHardcoded = true,
                    ChNameENameIdx = 102,
                };
                AppendFragmentFromBits(frag, content, offset, chunk);
                offset += chunk;
                chSeq = (ushort)((chSeq + 1) & 0x3FF);
                if (chSeq == 0) { chSeq = 1; }
            }
            return bunches;
        }

        /// <summary>
        /// Build a PlayerState ActorOpen bunch payload using minted per-player GUIDs.
        /// ROUND 38 (2026-10-13): the PS open = a PARTIAL window like the genuine (the client's
        /// live log showed OUR ch5 open as "bPartial: 0" while the genuine = partial-initial +
        /// partial-final — the non-partial form never triggers the client's begin-play path).
        /// This builds the partial-INITIAL bunch (the exports + the first content split);
        /// <see cref="BuildPlayerStateFinal"/> closes the window with the remainder.
        /// </summary>
        public static byte[] BuildPlayerStateSpawn(PlayerNetGuidBlock block, SpawnProfile profile)
        {
            ulong psObj = block.PlayerState;
            uint random = RandomHash(psObj);

            byte[] payload = PlayerStateV3BlockGenerator.Build(psObj, profile.ServerId, random, profile, block, out int payloadBits);
            int splitBits = PsOpenSplitBits(payload, payloadBits);

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel + 2,
                // Base sequence — fresh-channel rule, see BuildPawnSpawn (IDA sub_3F34BA0).
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = true,
                PartialInitial = true,
                PartialFinal = false,
                IsControl = true,
                BOpen = true,
                PackageMapExports = BuildPlayerStateExportEntries(
                    new FIntrepidNetworkGUID { ObjectId = psObj, ServerId = profile.ServerId, Randomizer = random },
                    PlayerStateV3BlockGenerator.MintSubInstances(psObj, profile.ServerId, random)),
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(2048);
            ActorBuilder.WriteBunchHeader(writer, context, (uint)splitBits);
            for (int i = 0; i < splitBits; i++)
            {
                int bit = (payload[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }

            return writer.ToArray();
        }

        /// <summary>The PS open's partial-cont FINAL bunch (ch5, PcChSequence + 1): the
        /// remaining content bits; closes the partial window so the client's begin-play
        /// path runs for the PlayerState actor.</summary>
        public static byte[] BuildPlayerStateFinal(PlayerNetGuidBlock block, SpawnProfile profile)
        {
            ulong psObj = block.PlayerState;
            uint random = RandomHash(psObj);

            byte[] payload = PlayerStateV3BlockGenerator.Build(psObj, profile.ServerId, random, profile, block, out int payloadBits);
            int splitBits = PsOpenSplitBits(payload, payloadBits);
            int finalBits = payloadBits - splitBits;

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel + 2,
                ChSequence = (ushort)((profile.PcChSequence + 1) & 0x3FF),
                IsReliable = true,
                IsPartial = true,
                PartialInitial = false,
                PartialFinal = true,
                IsControl = false,
                BOpen = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(2048);
            ActorBuilder.WriteBunchHeader(writer, context, (uint)finalBits);
            for (int i = 0; i < finalBits; i++)
            {
                int bit = (payload[(splitBits + i) >> 3] >> ((splitBits + i) & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// The PS open's split point (the round-38 regression fix, same law as the PC):
        /// the client reads the export section PER BUNCH — the split must land at-or-after
        /// the export section's end (the canonical StripExportSection walk), with the
        /// genuine's ~1314-bit final tail as the floor.
        /// </summary>
        private static int PsOpenSplitBits(byte[] payload, int payloadBits)
        {
            int exportEnd = Replay.PartialReassembler.StripExportSection(payload, 0, payloadBits, null, 0);
            int split = Math.Max(exportEnd, payloadBits - 1314);
            if (split < 8) split = 8;
            if (split > payloadBits - 8) split = payloadBits - 8;
            return split;
        }
    }
}
