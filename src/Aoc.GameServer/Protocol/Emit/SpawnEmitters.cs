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
        /// True when the logging-in account has been flagged as a GM. When set, the PC spawn
        /// export section includes the GlobalGMCommands export; otherwise it is omitted (the
        /// default). Source: set by the account/auth layer onto <c>ClientSession.IsGm</c>, which
        /// NativeConnectSequencer copies here during spawn assembly.
        /// </summary>
        public bool IsGm { get; set; }
    }

    public static class SpawnEmitters
    {
        /// <summary>
        /// Deterministic Randomizer hash (mirrors NetGuidAllocator::alloc_rnd_for).
        /// </summary>
        public static uint RndFor(ulong obj)
        {
            ulong h = obj * 0x9E3779B97F4A7C15UL;
            h ^= h >> 33;
            h *= 0xFF51AFD7ED558CCDUL;
            h ^= h >> 33;
            return (uint)h;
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
        internal const ulong PawnClassArchetypeObj = 0x6D5B8B6E7A3DDD97UL;  // Default__PlayerPawn_C CDO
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
        {
            "/Script/GameSystemsPlugin.ActionResponseComponent",
            "/Script/GameSystemsPlugin.LevelingComponent",
            "/Script/GameSystemsPlugin.CombatProfileComponent",
        };

        // HYPOTHESIS: the 3 dynamic PlayerState sub-object classes. AAoCPlayerState (SDK) has ZERO
        // component members, so the real class names are unknown — they are hypothesized to mirror
        // the PC's component classes. Resolve via IDA (PlayerState::ReplicateSubobjects) or the live
        // client. GUIDs are minted (never captured), so pure first-principles still holds.
        internal static readonly string[] PsComponentScriptPaths =
        {
            "/Script/Engine.DefaultSceneRoot",
            "/Script/GameSystemsPlugin.ActionResponseComponent",
            "/Script/GameSystemsPlugin.LevelingComponent",
            "/Script/GameSystemsPlugin.IntrepidSocialComponent",
        };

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
        public static ulong DeriveComponentClassObjId(ulong baseObj, uint salt)
            => DeriveComponentObjId(baseObj, salt + 1000);

        /// <summary>
        /// Build the PackageMap export entries for the PC ActorOpen:
        ///   [0] Default__AoCPlayerControllerBP_C → /Game/.../AoCPlayerControllerBP
        ///   [1] PersistentLevel → Verra_World_Master → /Game/Levels/Verra_World_Master
        ///   [2] (GM ONLY) GlobalGMCommands class (ObjectId 485698175673737329) — capture-verified.
        ///       It is UNHOOKED from the default spawn: appended only when
        ///       <paramref name="includeGmCommands"/> is true (i.e. the logging-in account has been
        ///       flagged as a GM). For normal players the bare "GlobalGMCommands" path plus its module
        ///       outer (GmCommandOuter) cannot be resolved by the client (that module NetGUID is never
        ///       assigned), so including it poisons the bunch → InternalLoadObject fails →
        ///       Bunch.IsError → ReadContentBlockHeader fails → ContentBlockFail → disconnect
        ///       (see the 2026-08-19 root-cause analysis in AOC-ROTP-CS docs / ClientLogs/AOC.log).
        /// </summary>
        /// <param name="pcGuid">The PC actor's full minted NetGUID (ObjectId + ServerId + Randomizer).</param>
        /// <param name="includeGmCommands">When true, append the GlobalGMCommands export (GM accounts only).</param>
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

            List<ExportEntry> entries = new List<ExportEntry> { leaf0, leaf1 };

            // GM-only export. Kept (not deleted) so GM-flagged accounts can receive it, but unhooked
            // from the default spawn — the bare "GlobalGMCommands" path + module outer is unresolvable
            // on the client unless the GmCommandOuter NetGUID is assigned, which would poison the bunch
            // (ContentBlockFail) for non-GM players. Only appended for GM accounts.
            if (includeGmCommands)
            {
                ExportEntry leaf2 = ExportEntry.Asset(485698175673737329UL, AssetStrings.Assets.GmCommands, 0xcaaaee3e, noLoad: false);
                // Genuine capture: GlobalGMCommands is a module-level singleton parented to the
                // GameSystemsPlugin module (AssetStrings.GmCommandOuter), NOT to the PC actor.
                leaf2.Outer = new ExportEntry { Guid = FIntrepidNetworkGUID.FromU64(AssetStrings.AssetIds.GmCommandOuter) };
                leaf2.HasChecksum = true;
                entries.Add(leaf2);
            }

            return entries;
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
        public static List<ExportEntry> BuildPawnExportEntries(FIntrepidNetworkGUID pawnGuid, PlayerNetGuidBlock block, uint serverId)
        {
            // ARCHETYPE + LEVEL chains prepended (2026-08-24 live run #5): the genuine server
            // resolved the pawn's archetype via global-cache assigns, which our emulator lacks,
            // so the pawn open must bind its OWN SNA identities inline — same rule the PC uses.
            // Shape mirrors the proven PersistentLevel chain. Identities match PawnV3BlockGenerator's
            // SNA exactly (PawnArchetypeObj / PcLevelObj).
            ExportEntry pawnArch = ExportEntry.Asset(PawnArchetypeObj, AssetStrings.Blueprints.PlayerPawn, 0, noLoad: false);
            ExportEntry pawnArchOuter = ExportEntry.Asset(PawnArchetypeOuterObj, AssetStrings.AssetPaths.PlayerPawn, 0, noLoad: false);
            pawnArch.Outer = pawnArchOuter;

            ExportEntry leafL = ExportEntry.Asset(PcLevelObj, AssetStrings.Assets.PersistentLevel, 0, noLoad: true);
            ExportEntry midL = ExportEntry.Asset(16604466839667550161UL, AssetStrings.Assets.GameWorld, 0, noLoad: true);
            ExportEntry outerL = ExportEntry.Asset(12923414834320654503UL, AssetStrings.AssetPaths.GameWorld, 0, noLoad: true);
            leafL.Outer = midL;
            midL.Outer = outerL;

            // (component slot, path) — paths are class constants. NO checksum field
            // (2026-08-24 live run #6): the genuine entries carry LIVE-computed object
            // checksums; replaying the captured constants made the client fail
            // `GetObjectFromNetGUID: Network checksum mismatch … InteractInfo,
            //  3806965137(stored), 3257521646(computed)` -> NetChecksumMismatch -> disconnect,
            // because our freshly instantiated components hash differently than the captured
            // session's instances. Omitting the flag (0x03: hasPath|noLoad) registers and binds
            // cleanly — proven by the PS archetype/level chains, which carry no checksums.
            (ulong Obj, string Path)[] components =
            [
                (block.AlignmentComponent, "AlignmentComponent"),
                (block.InteractInfo,       "InteractInfo"),
                (block.BaseCharacterInfo,  "BaseCharacterInfo"),
                (block.CombatComponent,    "CombatInfo"),
                (block.AbilityComponent,   "AbilityComponent"),
                (block.StatsComponent,     "StatsComponent"),
            ];

            List<ExportEntry> entries = new List<ExportEntry>(components.Length + 2) { pawnArch, leafL };
            foreach ((ulong obj, string path) in components)
            {
                entries.Add(new ExportEntry
                {
                    Guid = new FIntrepidNetworkGUID { ObjectId = obj, ServerId = serverId, Randomizer = RndFor(obj) },
                    HasPath = true,
                    NoLoad = true,
                    Path = path,
                    Outer = new ExportEntry
                    {
                        Guid = pawnGuid,
                        HasPath = false,   // flags 0x06 — entry ends after flags
                        NoLoad = true,
                        HasChecksum = true,
                    },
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

            Ue5BitWriter possessionInner = PossessionBunch.BuildPossessionInner(profile, block);
            Ue5BitWriter writer = new Ue5BitWriter(2048);
            new ActorBuilder().BuildSpawnWithPossession(PcSchema.Build(), runtime, context, possessionInner, writer);

            return writer.ToArray();
        }

        /// <summary>
        /// Build a Pawn ActorOpen bunch payload using minted per-player GUIDs.
        /// </summary>
        public static byte[] BuildPawnSpawn(PlayerNetGuidBlock block, SpawnProfile profile)
        {
            ulong pawnObj = block.Pawn;
            uint random = RndFor(pawnObj);

            int payloadBits;
            byte[] payload = PawnV3BlockGenerator.Build(pawnObj, profile.ServerId, random, profile, block, out payloadBits);

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel + 1,
                // First reliable bunch on a NEW channel must carry the connection base sequence
                // (InSeq[ch]+1 where every fresh channel initializes to the same InReliableBase;
                // IDA sub_3F34BA0: accept iff ChSequence == *(conn+5232)[chIdx] + 1, else the
                // bunch is queued forever — live run #3: pawn/PS opens with base+1/+2 queued as
                // "unreceived dependency: 254 / 253"). Per-channel offsets were WRONG.
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = false,
                IsControl = true,
                BOpen = true,
                PackageMapExports = BuildPawnExportEntries(
                    new FIntrepidNetworkGUID { ObjectId = pawnObj, ServerId = profile.ServerId, Randomizer = random },
                    block, profile.ServerId),
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter w = new Ue5BitWriter(2048);
            ActorBuilder.WriteBunchHeader(w, context, (uint)payloadBits);
            for (int i = 0; i < payloadBits; i++)
            {
                int bit = (payload[i >> 3] >> (i & 7)) & 1;
                w.WriteBit(bit);
            }
        
            return w.ToArray();
        }

        /// <summary>
        /// Build the PC ActorOpen from a captured payload: extract V3 blocks, substitute
        /// GUIDs, emit our export+SNA + substituted V3 blocks.
        /// </summary>
        public static byte[] BuildPcSpawnFromCaptured(byte[] capturedPayload, PlayerNetGuidBlock block, SpawnProfile profile)
        {
            byte[] v3Blocks = V3BlockSplicer.ExtractV3Blocks(capturedPayload);
            List<(int startBit, int endBit)> blockRanges = V3BlockSplicer.FindBlockBitRanges(v3Blocks);
            // Extend to cover post-V3 tail data (after the last V3 block)
            int totalBits = v3Blocks.Length * 8;
            if (blockRanges.Count > 0)
            {
                int lastEnd = blockRanges[^1].endBit;
                if (lastEnd < totalBits)
                    blockRanges.Add((lastEnd, totalBits));
            }
            byte[] substituted = V3BlockSplicer.SubstituteCapturedGuids(v3Blocks, block, profile.ServerId, blockRanges);
            int v3Bits = substituted.Length * 8;

            FIntrepidNetworkGUID pcGuid = new FIntrepidNetworkGUID { ObjectId = block.PlayerController, ServerId = profile.ServerId, Randomizer = RndFor(block.PlayerController) };
            List<ExportEntry> exports = BuildPcExportEntries(pcGuid);
            ActorRuntime runtime = new ActorRuntime
            {
                ActorNetGuid = block.PlayerController,
                ActorServerId = profile.ServerId,
                ActorRandomizer = RndFor(block.PlayerController),
                ArchetypeNetGuid = PcArchetypeObj,
                LevelNetGuid = PcLevelObj,
                SerializeLocation = true,
                QuantizeLocation = true,
                LocationScaledX = -7776645,
                LocationScaledY = 6165787,
                LocationScaledZ = 159520,
                LocationMaxBits = 24,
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
            new ActorBuilder().BuildSpawnWithCapturedV3(PcSchema.Build(), runtime, context, substituted, v3Bits, writer);

            return writer.ToArray();
        }

        /// <summary>
        /// Build the Pawn ActorOpen from a captured payload: extract V3 blocks, substitute
        /// GUIDs, emit our export+SNA + substituted V3 blocks.
        /// </summary>
        public static byte[] BuildPawnSpawnFromCaptured(byte[] capturedPayload, PlayerNetGuidBlock block, SpawnProfile profile)
        {
            byte[] v3Blocks = V3BlockSplicer.ExtractV3Blocks(capturedPayload);
            List<(int startBit, int endBit)> blockRanges = V3BlockSplicer.FindBlockBitRanges(v3Blocks);
            byte[] substituted = V3BlockSplicer.SubstituteCapturedGuids(v3Blocks, block, profile.ServerId, blockRanges);
            int v3Bits = substituted.Length * 8;

            ActorRuntime runtime = new ActorRuntime
            {
                ActorNetGuid = block.Pawn,
                ActorServerId = profile.ServerId,
                ActorRandomizer = RndFor(block.Pawn),
                ArchetypeNetGuid = PawnArchetypeObj,
                LevelNetGuid = PcLevelObj,
                SerializeLocation = true,
                QuantizeLocation = true,
                LocationScaledX = -7776645,
                LocationScaledY = 6165787,
                LocationScaledZ = 159520,
                LocationMaxBits = 24,
                SerializeRotation = false,
                SerializeScale = false,
                SerializeVelocity = false,
            };

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel + 1,
                // Base sequence — see the generated-path note above (fresh-channel rule).
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = false,
                IsControl = true,
                BOpen = true,
                PackageMapExports = BuildPawnExportEntries(
                    new FIntrepidNetworkGUID { ObjectId = runtime.ActorNetGuid, ServerId = runtime.ActorServerId, Randomizer = runtime.ActorRandomizer },
                    block, profile.ServerId),
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter w = new Ue5BitWriter(2048);
            new ActorBuilder().BuildSpawnWithCapturedV3(PawnSchema.Build(), runtime, context, substituted, v3Bits, w);

            return w.ToArray();
        }

        /// <summary>
        /// Build a PlayerState ActorOpen bunch payload using minted per-player GUIDs.
        /// </summary>
        public static byte[] BuildPlayerStateSpawn(PlayerNetGuidBlock block, SpawnProfile profile)
        {
            ulong psObj = block.PlayerState;
            uint random = RndFor(psObj);

            int payloadBits;
            byte[] payload = PlayerStateV3BlockGenerator.Build(psObj, profile.ServerId, random, profile, block, out payloadBits);

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel + 2,
                // Base sequence — fresh-channel rule, see BuildPawnSpawn (IDA sub_3F34BA0).
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = false,
                IsControl = true,
                BOpen = true,
                PackageMapExports = BuildPlayerStateExportEntries(
                    new FIntrepidNetworkGUID { ObjectId = psObj, ServerId = profile.ServerId, Randomizer = random },
                    PlayerStateV3BlockGenerator.MintSubInstances(psObj, profile.ServerId, random)),
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(2048);
            ActorBuilder.WriteBunchHeader(writer, context, (uint)payloadBits);
            for (int i = 0; i < payloadBits; i++)
            {
                int bit = (payload[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
        
            return writer.ToArray();
        }
    }
}
