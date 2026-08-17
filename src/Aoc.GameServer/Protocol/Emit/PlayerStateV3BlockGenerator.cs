using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PlayerStateV3BlockGenerator
{
    public static byte[] Build(ulong psObjId, uint psServerId, uint psRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits)
    {
        FIntrepidNetworkGUID psGuid = new()
        {
            ObjectId = psObjId,
            ServerId = psServerId,
            Randomizer = psRandomizer,
        };

        List<ExportEntry> exports = SpawnEmitters.BuildPlayerStateExportEntries();
        ActorRuntime runtime = new()
        {
            ActorNetGuid = psObjId,
            ActorServerId = psServerId,
            ActorRandomizer = psRandomizer,
            ArchetypeNetGuid = 0x6123_4567_89AB_CDEFUL,
            LevelNetGuid = SpawnEmitters.PcLevelObj,
            SerializeLocation = false,
            SerializeRotation = false,
            SerializeScale = false,
            SerializeVelocity = false,
        };

        Ue5BitWriter payload = new(4096);
        if (exports.Count > 0)
        {
            PackageMapExporter.WriteExportSection(payload, exports.ToArray());
        }
        
        ActorBuilder.WriteSerializeNewActor(payload, runtime);

        WriteV3Blocks(payload, block, profile);

        payloadBits = payload.BitPosition;
        return payload.ToArray();
    }

    private static void WriteV3Blocks(Ue5BitWriter w, PlayerNetGuidBlock block, SpawnProfile profile)
    {
        // Deleted placeholder block
        WriteDeletedSubobjWithFullGuid(w, block.PlayerState, profile.ServerId, SpawnEmitters.RndFor(block.PlayerState), 0xEE);

        // Actor-root block for PlayerState properties – first-principles schema-driven
        // Use PlayerState handle map 0-9, emit SIP(cmd = handle+1) + SIP(valueBits=0) per property
        w.WriteBit(0); // bHasRepLayout
        w.WriteBit(1); // bIsActor
        const int handleCount = 10;
        // Each command = SIP(cmd) 2 bytes + SIP(0) 1 byte = ~24 bits average; reserve 128 bits
        int payloadBitsInt = handleCount * 24;
        WriteSipByte(w, (ulong)payloadBitsInt);
        for (int handle = 0; handle < handleCount; handle++)
        {
            ulong cmd = (ulong)(handle + 1);
            WriteSipByte(w, cmd);
            WriteSipByte(w, 0); // valueBits = 0 for MVP
        }
        // Pad to declared payloadBits if needed
        int bitsWritten = handleCount * 24; // approximate
        // For simplicity, terminate actor-root with zero payload terminator
        w.WriteBit(0);
        w.WriteBit(1);
        WriteSipByte(w, 0);
    }

    private static void WriteDeletedSubobjWithFullGuid(Ue5BitWriter w, ulong objId, uint serverId, uint randomizer, byte closeReason)
    {
        w.WriteBit(0);
        w.WriteBit(0);
        w.WriteSip(0x10000);
        IntrepidNetGuid.Write(w, new FIntrepidNetworkGUID { ObjectId = objId, ServerId = serverId, Randomizer = randomizer });
        w.WriteBit(0);
        w.WriteBit(1);
        w.WriteUInt8(closeReason);
    }

    private static void WriteSipByte(Ue5BitWriter w, ulong value)
    {
        if (value == 0)
        {
            w.WriteUInt8(0);
            return;
        }
        w.WriteUInt8((byte)(((value & 0x7F) << 1) | 1));
        w.WriteUInt8(0);
    }
}
