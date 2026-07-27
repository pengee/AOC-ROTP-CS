using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PcV3BlockGenerator
{
    public static byte[] Build(
        ulong pcObjId, uint pcServerId, uint pcRandomizer,
        SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits)
    {
        FIntrepidNetworkGUID pcGuid = new()
        {
            ObjectId = pcObjId,
            ServerId = pcServerId,
            Randomizer = pcRandomizer,
        };

        List<ExportEntry> exports = SpawnEmitters.BuildPcExportEntries(pcGuid);
        ActorRuntime runtime = new()
        {
            ActorNetGuid = pcObjId,
            ActorServerId = pcServerId,
            ActorRandomizer = pcRandomizer,
            ArchetypeNetGuid = SpawnEmitters.PcArchetypeObj,
            LevelNetGuid = SpawnEmitters.PcLevelObj,
            SerializeLocation = true,
            QuantizeLocation = true,
            LocationScaledX = -5940754,
            LocationScaledY = -502674,
            LocationScaledZ = -7750527,
            LocationMaxBits = 24,
        };

        Ue5BitWriter payload = new(2048);
        if (exports.Count > 0)
            PackageMapExporter.WriteExportSection(payload, exports.ToArray());
        ActorBuilder.WriteSerializeNewActor(payload, runtime);

        WriteV3Blocks(payload, block, profile);
        WritePostV3RepLayout(payload, block, profile);

        payloadBits = payload.BitPosition;
        return payload.ToArray();
    }

    public static byte[] BuildBunch(byte[] payload, int payloadBits, SpawnProfile profile)
    {
        EmitContext context = new()
        {
            Channel = profile.PcChannel,
            ChSequence = profile.PcChSequence,
            IsReliable = true,
            IsPartial = false,
            IsControl = true,
            BOpen = true,
            ExplicitHasPme = true,
            HasPmeValue = true,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102,
        };

        uint bunchDataBits = (uint)payloadBits;
        Ue5BitWriter writer = new(2048);
        ActorBuilder.WriteBunchHeader(writer, context, bunchDataBits);
        for (int i = 0; i < bunchDataBits; i++)
        {
            int bit = (payload[i >> 3] >> (i & 7)) & 1;
            writer.WriteBit(bit);
        }
        return writer.ToArray();
    }

    private static void WriteV3Blocks(Ue5BitWriter w, PlayerNetGuidBlock block, SpawnProfile profile)
    {
        // Blocks 0-7: [0][0] dynamic sub-object stubs (matching capture topology)
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 63, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 1, stably: true, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);

        // Block 8: [0][1] actor-root with SIP(8) payload = 0x08
        WriteActorRootBlock(w, payloadBits: 8, payloadBytes: [0x08]);

        // Block 9: [1][0] stably-named sub-object (subGuid=4873, matches capture: stably=false)
        WriteStablyNamedSubobj(w, subGuid: 4873, stably: false);

        // Block 10: [1][1] MODERN RepLayout — AttachmentReplication (handle 9, empty ByteArray)
        var props = PcSchema.Build().RootProperties;
        Ue5BitWriter b10 = new(64);
        b10.WriteSerializeInt(9, 37); // handle 9 = AttachmentReplication
        var prop9 = props.First(p => p.Handle == 9);
        ActorBuilder.EmitProperty(prop9, SchemaValue.GetByteArray([]), b10);
        b10.WriteSerializeInt(0, 37); // handle 0 = terminator
        int block10Bits = b10.BitPosition;
        w.WriteBit(1); // hasRep=1
        w.WriteBit(1); // bIsActor=1
        w.WriteSip((uint)block10Bits);
        for (int i = 0; i < block10Bits; i++)
            w.WriteBit((b10.RawBytes[i >> 3] >> (i & 7)) & 1);

        // Block 11: [1][1] single-bit boolean init (matching capture: 1 bit, value=0)
        WriteBoolInitBlock(w, bitValue: 0);

        // Block 12-13: [0][0] stubs (matching capture)
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);

        // Block 14: [0][1] actor-root content payload=96 (matching capture)
        WriteActorRootBlock(w, payloadBits: 96, payloadBytes:
        [
            0xDD, 0x93, 0x60, 0x00, 0x00, 0x00, 0xB0, 0x82,
            0x68, 0x91, 0x20, 0x00,
        ]);

        // Block 15: [0][0] stub (matching capture)
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);

        // End of V3 content block stream: [0][1] actor-root with zero payload
        w.WriteBit(0); // hasRep=0
        w.WriteBit(1); // bIsActor=1
        w.WriteSip(0); // numPayloadBits=0
    }

    private static void WriteSubobjDynamic(Ue5BitWriter w, ulong subIdx,
        bool stably, bool bNew, ulong classGuid, bool hasPayload, int payloadBits)
    {
        w.WriteBit(0); // bHasRepLayout
        w.WriteBit(0); // bIsChannelActor
        w.WriteSip(subIdx);
        w.WriteBit(stably ? 1 : 0);
        w.WriteBit(bNew ? 1 : 0);
        if (bNew)
            w.WriteSip(classGuid);
        w.WriteBit(hasPayload ? 1 : 0);
        if (hasPayload)
        {
            w.WriteSip((uint)payloadBits);
            for (int i = 0; i < payloadBits; i++)
                w.WriteBit(0);
        }
    }

    private static void WriteActorRootBlock(Ue5BitWriter w, int payloadBits, byte[]? payloadBytes = null)
    {
        w.WriteBit(0); // hasRep=0
        w.WriteBit(1); // bIsActor=1
        w.WriteSip((uint)payloadBits);
        if (payloadBytes != null)
        {
            for (int i = 0; i < payloadBits; i++)
            {
                int bit = (payloadBytes[i >> 3] >> (i & 7)) & 1;
                w.WriteBit(bit);
            }
        }
        else
        {
            for (int i = 0; i < payloadBits; i++)
                w.WriteBit(0);
        }
    }

    private static void WriteStablyNamedSubobj(Ue5BitWriter w, ulong subGuid, bool stably)
    {
        w.WriteBit(1); // bHasRepLayout
        w.WriteBit(0); // bIsChannelActor
        w.WriteSip(subGuid);
        w.WriteBit(stably ? 1 : 0);
    }

    private static void WritePostV3RepLayout(Ue5BitWriter w, PlayerNetGuidBlock block, SpawnProfile profile)
    {
        // LEGACY-format property stream after the V3 end marker.
        // No block wrapper — raw [SerializeInt(handle)] [SIP(NumPayloadBits)] [value].
        // PlayerState (14) NetGUID.
        var props = PcSchema.Build().RootProperties;
        var values = new Dictionary<uint, SchemaValue>
        {
            [14] = SchemaValue.OfNetGuidFull(block.PlayerState, profile.ServerId, SpawnEmitters.RndFor(block.PlayerState)),
        };

        foreach ((uint handle, SchemaValue sv) in values)
        {
            var prop = props.FirstOrDefault(p => p.Handle == handle)
                ?? new PropertySchema { Handle = handle, Type = sv.Type, Name = "" };

            Ue5BitWriter valueWriter = new(64);
            ActorBuilder.EmitProperty(prop, sv, valueWriter);

            w.WriteSerializeInt(handle, 37);
            w.WriteSip((uint)valueWriter.BitPosition);
            for (int i = 0; i < valueWriter.BitPosition; i++)
                w.WriteBit((valueWriter.RawBytes[i >> 3] >> (i & 7)) & 1);
        }
    }

    private static void WriteBoolInitBlock(Ue5BitWriter w, int bitValue)
    {
        w.WriteBit(1); // hasRep=1
        w.WriteBit(1); // bIsActor=1
        w.WriteSip(1); // payload size = 1 bit
        w.WriteBit(bitValue);
    }

    private static FIntrepidNetworkGUID GetGuid(ulong objectId, SpawnProfile profile, ulong overrideRnd = 0)
    {
        return new FIntrepidNetworkGUID
        {
            ObjectId = objectId,
            ServerId = profile.ServerId,
            Randomizer = overrideRnd != 0 ? (uint)overrideRnd : SpawnEmitters.RndFor(objectId),
        };
    }

}
