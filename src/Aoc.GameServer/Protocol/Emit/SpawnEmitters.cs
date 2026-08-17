// Phase D — per-class spawn emitters (port of net/pc_emitter.cpp Session G wiring).
// Each emitter builds the full actor-open bunch payload for one actor class,
// drawing NetGUIDs from a PlayerNetGuidBlock (PC=base+0, Pawn=base+2,
// PlayerState=base+4) and the static content-addressable archetype/level GUIDs.
// The RepLayout property tail we have not yet reverse-engineered is spliced in
// verbatim from the captured fixtures.

using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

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

    // Pawn export GUIDs (mirror C++ player_pawn_emitter.cpp PM107 baseline).
    internal const ulong PawnArchetypeObj = 9327572450991073355UL;   // Default__PlayerPawn_C (captured CDO)
    private const ulong PawnArchetypeOuterObj = 4074085207143396458UL; // /Game/ThirdPersonCPP/Blueprints/PlayerPawn (PC outer + 1)

    // PlayerState export GUIDs (deterministic placeholders; the client resolves the
    // class by the blueprint path carried in the export, not by the GUID value).
    private const ulong PsArchetypeObj = 0x6123_4567_89AB_CDEFUL;       // Default__AoCPlayerStateBP_C
    private const ulong PsArchetypeOuterObj = 0x6123_4567_89AB_CDEEUL;  // /Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP

    /// <summary>
    /// Build the PackageMap export entries for the PC ActorOpen:
    ///   [0] Default__AoCPlayerControllerBP_C → /Game/.../AoCPlayerControllerBP
    ///   [1] PersistentLevel → Verra_World_Master → /Game/Levels/Verra_World_Master
    ///   [2] GlobalGMCommands class (ObjectId 485698175673737329) — capture-verified;
    ///       the client resolves the post-V3 tail's sub-object class from THIS export.
    ///       (The old 12928 id was never exported by the real server and made
    ///       ReadContentBlockHeader fail with "Unable to read sub-object class".)
    /// </summary>
    /// <param name="pcGuid">The PC actor's full minted NetGUID (ObjectId + ServerId + Randomizer).
    /// The outer of the GMCommands instance MUST use this exact 128-bit value, or the client
    /// cannot resolve the sub-object's parent and fails with "SubObj: Null".</param>
    public static List<ExportEntry> BuildPcExportEntries(FIntrepidNetworkGUID pcGuid)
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

        ExportEntry leaf2 = ExportEntry.Asset(485698175673737329UL, AssetStrings.Assets.GmCommands, 0xcaaaee3e, noLoad: false);
        ExportEntry outer2 = ExportEntry.Asset(158953490572197689UL, AssetStrings.AssetPaths.GameSystemsPlugins, 0, noLoad: false);
        leaf2.Outer = outer2;
        leaf2.HasChecksum = true;
        leaf2.Outer.HasChecksum = true;

        return [leaf0, leaf1, leaf2];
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
        // (component slot, path, checksum) — paths + checksums are class constants.
        (ulong Obj, string Path, uint Checksum)[] components =
        [
            (block.AlignmentComponent, "AlignmentComponent",  0x3FBD829C),
            (block.InteractInfo,       "InteractInfo",        0xE2E9AD91),
            (block.BaseCharacterInfo,  "BaseCharacterInfo",   0xCC5F18A9),
            (block.CombatComponent,    "CombatInfo",          0x38E78C41),
            (block.AbilityComponent,   "AbilityComponent",    0x9E63AE5C),
            (block.StatsComponent,     "StatsComponent",      0xF04938D2),
        ];

        var entries = new List<ExportEntry>(components.Length);
        foreach (var (obj, path, checksum) in components)
        {
            entries.Add(new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = obj, ServerId = serverId, Randomizer = RndFor(obj) },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = path,
                Checksum = checksum,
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
    /// the AAoCPlayerState class from the blueprint path.
    /// </summary>
    public static List<ExportEntry> BuildPlayerStateExportEntries()
    {
        ExportEntry leaf0 = ExportEntry.Asset(PsArchetypeObj, AssetStrings.Blueprints.PlayerState, 0, noLoad: false);
        ExportEntry outer0 = ExportEntry.Asset(PsArchetypeOuterObj, AssetStrings.AssetPaths.PlayerState, 0, noLoad: false);
        leaf0.Outer = outer0;

        ExportEntry leaf1 = ExportEntry.Asset(PcLevelObj, AssetStrings.Assets.PersistentLevel, 0, noLoad: true);
        ExportEntry mid1 = ExportEntry.Asset(16604466839667550161UL, AssetStrings.Assets.GameWorld, 0, noLoad: true);
        ExportEntry outer1 = ExportEntry.Asset(12923414834320654503UL, AssetStrings.AssetPaths.GameWorld, 0, noLoad: true);
        mid1.Outer = outer1;
        leaf1.Outer = mid1;

        return [leaf0, leaf1];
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
    public static byte[] BuildPcSpawnWithPossession(ulong pcObjId, uint pcServerId, uint pcRandomizer,
        SpawnProfile profile, PlayerNetGuidBlock block)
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
            ChSequence = profile.PcChSequence + 1,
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
        var blockRanges = V3BlockSplicer.FindBlockBitRanges(v3Blocks);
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
        var blockRanges = V3BlockSplicer.FindBlockBitRanges(v3Blocks);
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
            ChSequence = profile.PcChSequence + 1,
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
            ChSequence = profile.PcChSequence + 2,
            IsReliable = true,
            IsPartial = false,
            IsControl = true,
            BOpen = true,
            PackageMapExports = BuildPlayerStateExportEntries(),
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
    }}
