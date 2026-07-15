// Phase D — per-class spawn emitters (port of net/pc_emitter.cpp Session G wiring).
// Each emitter builds the full actor-open bunch payload for one actor class,
// drawing NetGUIDs from a PlayerNetGuidBlock (PC=base+0, Pawn=base+2,
// PlayerState=base+4) and the static content-addressable archetype/level GUIDs.
// The RepLayout property tail we have not yet reverse-engineered is spliced in
// verbatim from the captured fixtures.

using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Numerics;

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

    // ── Shared static export GUIDs (content-addressable, identical on all clients) ──

    private const ulong PcArchetypeObj = 3503756484819958835UL;
    private const ulong PcLevelObj = 16442478405498561049UL;

    // Pawn export GUIDs (mirror C++ player_pawn_emitter.cpp PM107 baseline).
    private const ulong PawnArchetypeObj = 9327572450991073355UL;   // Default__PlayerPawn_C (captured CDO)
    private const ulong PawnArchetypeOuterObj = 4074085207143396458UL; // /Game/ThirdPersonCPP/Blueprints/PlayerPawn (PC outer + 1)

    // PlayerState export GUIDs (deterministic placeholders; the client resolves the
    // class by the blueprint path carried in the export, not by the GUID value).
    private const ulong PsArchetypeObj = 0x6123_4567_89AB_CDEFUL;       // Default__AoCPlayerStateBP_C
    private const ulong PsArchetypeOuterObj = 0x6123_4567_89AB_CDEEUL;  // /Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP

    /// <summary>
    /// Build the 3 captured PackageMap export entries for the PC ActorOpen.
    /// </summary>
    public static List<ExportEntry> BuildPcExportEntries()
    {
        ExportEntry leaf0 = ExportEntry.Asset(PcArchetypeObj, "Default__AoCPlayerControllerBP_C", 0x6b62891c, noLoad: false);
        ExportEntry outer0 = ExportEntry.Asset(4074085207143396457UL, "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP", 0, noLoad: false);
        leaf0.Outer = outer0;
        leaf0.HasChecksum = true;
        leaf0.Outer.HasChecksum = true;

        ExportEntry leaf1 = ExportEntry.Asset(PcLevelObj, "PersistentLevel", 0, noLoad: true);
        ExportEntry mid1 = ExportEntry.Asset(16604466839667550161UL, "Verra_World_Master", 0, noLoad: true);
        ExportEntry outer1 = ExportEntry.Asset(12923414834320654503UL, "/Game/Levels/Verra_World_Master/Verra_World_Master", 0, noLoad: true);
        mid1.Outer = outer1;
        leaf1.Outer = mid1;
        leaf1.HasChecksum = true;
        leaf1.Outer.HasChecksum = true;
        leaf1.Outer.Outer!.HasChecksum = true;

        ExportEntry leaf2 = ExportEntry.Asset(485698175673737329UL, "GlobalGMCommands", 0xcaaaee3e, noLoad: false);
        ExportEntry outer2 = ExportEntry.Asset(158953490572197689UL, "/Script/GameSystemsPlugin", 0, noLoad: false);
        leaf2.Outer = outer2;
        leaf2.HasChecksum = true;
        leaf2.Outer.HasChecksum = true;

        return [leaf0, leaf1, leaf2];
    }

    /// <summary>
    /// Build the 2 captured PackageMap export entries for the Pawn ActorOpen
    /// (mirror C++ player_pawn_emitter.cpp PM107 baseline — gated class-export
    /// probes are OFF so this stays under the 8192-bit bunch cap):
    ///   [0] Default__PlayerPawn_C → /Game/ThirdPersonCPP/Blueprints/PlayerPawn
    ///   [1] PersistentLevel → Verra_World_Master → /Game/Levels/Verra_World_Master
    /// </summary>
    public static List<ExportEntry> BuildPawnExportEntries()
    {
        ExportEntry leaf0 = ExportEntry.Asset(PawnArchetypeObj, "Default__PlayerPawn_C", 0, noLoad: false);
        ExportEntry outer0 = ExportEntry.Asset(PawnArchetypeOuterObj, "/Game/ThirdPersonCPP/Blueprints/PlayerPawn", 0, noLoad: false);
        leaf0.Outer = outer0;

        ExportEntry leaf1 = ExportEntry.Asset(PcLevelObj, "PersistentLevel", 0, noLoad: true);
        ExportEntry mid1 = ExportEntry.Asset(16604466839667550161UL, "Verra_World_Master", 0, noLoad: true);
        ExportEntry outer1 = ExportEntry.Asset(12923414834320654503UL, "/Game/Levels/Verra_World_Master/Verra_World_Master", 0, noLoad: true);
        mid1.Outer = outer1;
        leaf1.Outer = mid1;

        return [leaf0, leaf1];
    }

    /// <summary>
    /// Build the PackageMap export entries for the PlayerState ActorOpen: the
    /// AoCPlayerStateBP CDO archetype plus the shared PersistentLevel (Verra) reference,
    /// mirroring BuildPcExportEntries / BuildPawnExportEntries so the client can resolve
    /// the AAoCPlayerState class from the blueprint path.
    /// </summary>
    public static List<ExportEntry> BuildPlayerStateExportEntries()
    {
        ExportEntry leaf0 = ExportEntry.Asset(PsArchetypeObj, "Default__AoCPlayerStateBP_C", 0, noLoad: false);
        ExportEntry outer0 = ExportEntry.Asset(PsArchetypeOuterObj, "/Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP", 0, noLoad: false);
        leaf0.Outer = outer0;



        ExportEntry leaf1 = ExportEntry.Asset(PcLevelObj, "PersistentLevel", 0, noLoad: true);
        ExportEntry mid1 = ExportEntry.Asset(16604466839667550161UL, "Verra_World_Master", 0, noLoad: true);
        ExportEntry outer1 = ExportEntry.Asset(12923414834320654503UL, "/Game/Levels/Verra_World_Master/Verra_World_Master", 0, noLoad: true);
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
    public static byte[] BuildPcSpawn(ulong pcObjId, uint pcServerId, uint pcRandomizer, SpawnProfile profile, byte[]? tailBits, int tailBitCount)
    {
        List<ExportEntry> exports = BuildPcExportEntries();
        ActorRuntime runtime = new ActorRuntime
        {
            ActorNetGuid = pcObjId,
            ActorServerId = pcServerId,
            ActorRandomizer = pcRandomizer,
            ArchetypeNetGuid = PcArchetypeObj,
            LevelNetGuid = PcLevelObj,
            SerializeLocation = true,
            QuantizeLocation = true,
            LocationScaledX = -5940754,
            LocationScaledY = -502674,
            LocationScaledZ = -7750527,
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
        
        if (tailBits != null && tailBitCount > 0)
        {
            context.SplicedTailBits = tailBits;
            context.SplicedTailBitCount = tailBitCount;
        }

        Ue5BitWriter writer = new Ue5BitWriter(2048);
        new ActorBuilder().BuildSpawn(PcSchema.Build(), runtime, context, writer);
        
        return writer.ToArray();
    }

    /// <summary>
    /// Build a Pawn ActorOpen bunch payload using minted per-player GUIDs.
    /// </summary>
    public static byte[] BuildPawnSpawn(PlayerNetGuidBlock block, SpawnProfile profile, byte[]? tailBits, int tailBitCount)
    {
        ulong pawnObj = block.Pawn;
        uint random = RndFor(pawnObj);

        // The pawn's actor-open transform IS the player's spawn position: the
        // client renders the locally-controlled pawn from its SerializeNewActor
        // location. Must be quantized (QuantizeLocation=true) so ActorBuilder
        // writes SerializePackedVector<10,24>; without it the builder emits raw
            // doubles of zero and the pawn stays at the origin. This only takes
            // effect once the captured PC tail's PC.Pawn reference is remapped to
            // this minted pawn GUID (PlayerPawnSplicer.SubstitutePcTailGuids) —
            // otherwise the client never possesses our pawn.
        ActorRuntime runtime = new ActorRuntime
        {
            ActorNetGuid = pawnObj,
            ActorServerId = profile.ServerId,
            ActorRandomizer = random,
            ArchetypeNetGuid = PawnArchetypeObj,
            LevelNetGuid = PcLevelObj,
            SerializeLocation = true,
            QuantizeLocation = true,
            LocationScaledX = -7777622,
            LocationScaledY = 6166111,
            LocationScaledZ = 159441,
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
            PackageMapExports = BuildPawnExportEntries(),
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102,
        };
        
        if (tailBits != null && tailBitCount > 0)
        {
            context.SplicedTailBits = tailBits;
            context.SplicedTailBitCount = tailBitCount;
        }

        Ue5BitWriter w = new Ue5BitWriter(2048);
        new ActorBuilder().BuildSpawn(PawnSchema.Build(), runtime, context, w);
        
        return w.ToArray();
    }

    /// <summary>
    /// Build a PlayerState ActorOpen bunch payload using minted per-player GUIDs.
    /// </summary>
    public static byte[] BuildPlayerStateSpawn(PlayerNetGuidBlock block, SpawnProfile profile, byte[]? tailBits, int tailBitCount)
    {
        ulong psObj = block.PlayerState;
        uint random = RndFor(psObj);

        ActorRuntime runtime = new ActorRuntime
        {
            ActorNetGuid = psObj,
            ActorServerId = profile.ServerId,
            ActorRandomizer = random,
            ArchetypeNetGuid = PsArchetypeObj,
            LevelNetGuid = PcLevelObj,
            SerializeLocation = false,
            SerializeRotation = false,
            SerializeScale = false,
            SerializeVelocity = false,
        };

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
        
        if (tailBits != null && tailBitCount > 0)
        {
            context.SplicedTailBits = tailBits;
            context.SplicedTailBitCount = tailBitCount;
        }

        Ue5BitWriter writer = new Ue5BitWriter(2048);
        new ActorBuilder().BuildSpawn(PlayerStateSchema.Build(), runtime, context, writer);
        
        return writer.ToArray();
    }

    /// <summary>
    /// Build a SpawnLocationOverride (APlayerController.SpawnLocation, FVector_NetQuantize10)
    /// property-delta bunch on the PlayerController channel. Sent AFTER the actor-open /
    /// possession / name-update bunches so the pawn is repositioned off V(0) once possessed.
    ///
    /// Wire format mirrors <see cref="NameUpdateBunch.BuildPayloadV2"/> (AoC simplified delta):
    /// <c>bHasRepLayoutExport=0</c> + <c>NumGUIDsInBunch=0</c> + absolute uint32 <c>cmd_index</c>
    /// + the property value. The cmd_index is configurable (default 16 from wire-format.md's flat
    /// catalog) because the RE for APlayerController's property handle is unverified — the Name
    /// property is actually observed at 0x6A (106), not the catalog's 28, so the index must be
    /// tuned against a live client NetTraffic capture. The value uses
    /// <c>SerializePackedVector&lt;10,24&gt;</c> (FVector_NetQuantize10), matching the pawn's
    /// SerializeNewActor location encoding and the RE type tag.
    /// </summary>
    public static byte[] BuildSpawnLocationDelta(SpawnProfile profile, uint chSequence, Vector3 location, uint spawnLocationCmdIndex = 16)
    {
        EmitContext context = new EmitContext
        {
            Channel = profile.PcChannel,
            ChSequence = chSequence,
            IsReliable = true,
            IsPartial = false,
            IsControl = false,
            BOpen = false,
            BClose = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102,
        };

        Ue5BitWriter payload = new Ue5BitWriter(128);
        // AoC simplified property-delta prefix (matches NameUpdateBunch V2).
        payload.WriteBit(0);            // bHasRepLayoutExport = 0
        payload.WriteUInt32(0);         // NumGUIDsInBunch = 0
        payload.WriteUInt32(spawnLocationCmdIndex);
        // SpawnLocation uses the same packed-vector location encoding as the pawn's
        // SerializeNewActor (SerializePackedVector<10,24>) applied to RAW cm coordinates
        // — NOT the x1024 scaling a stock FVector_NetQuantize10 would use. A true
        // NetQuantize10 (x1024) cannot hold Verra world coords (millions of cm) inside the
        // 24-bit per-component range, so AoC's location quantization carries raw integers.
        int ix = (int)Math.Round(location.X);
        int iy = (int)Math.Round(location.Y);
        int iz = (int)Math.Round(location.Z);
        ActorBuilder.WritePackedVector(payload, ix, iy, iz, 24);

        uint payloadBits = (uint)payload.BitPosition;
        int pad = ActorBuilder.ComputeByteAlignmentPad(context, payloadBits);
        uint padded = payloadBits + (uint)pad;

        Ue5BitWriter writer = new Ue5BitWriter(256);
        ActorBuilder.WriteBunchHeader(writer, context, padded);
        for (int i = 0; i < payloadBits; i++)
        {
            int bit = (payload.RawBytes[i >> 3] >> (i & 7)) & 1;
            writer.WriteBit(bit);
        }
        if (pad > 0) writer.WriteBits(0, pad);
        return writer.ToArray();
    }
}
