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
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 63, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 1, stably: true, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);

        // Block 8: [0][1] actor-root with SIP(8) payload = 0x08
        WriteActorRootBlock(w, payloadBits: 8);

        // Block 9: [1][0] stably-named sub-object (subGuid=4873, bStablyNamed=0)
        WriteStablyNamedSubobj(w, subGuid: 4873, stably: false);

        // Block 10: [1][1] RepLayout with property stream
        WriteRepLayoutBlock(w, block, profile);

        // Block 11: [1][1] single-bit boolean init (matching capture: 1 bit, value=0)
        WriteBoolInitBlock(w, bitValue: 0);

        // Block 12-13: [0][0] stubs (matching capture)
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);

        // Block 14: [0][1] actor-root content payload=96 (matching capture size, zero content)
        WriteActorRootBlock(w, payloadBits: 96);

        // Block 15: [0][0] stub (matching capture)
        WriteSubobjStub(w, subIdx: 0, stably: false, bNew: false, subType: 0, hasPayload: false, payloadBits: 0);
    }

    private static void WriteSubobjStub(Ue5BitWriter w, ulong subIdx,
        bool stably, bool bNew, ulong subType, bool hasPayload, int payloadBits)
    {
        w.WriteBit(0); // hasRep=0
        w.WriteBit(0); // bIsActor=0
        w.WriteSip(subIdx);
        w.WriteBit(stably ? 1 : 0);
        w.WriteBit(bNew ? 1 : 0);
        if (bNew)
            w.WriteSip(subType);
        w.WriteBit(hasPayload ? 1 : 0);
        if (hasPayload)
        {
            w.WriteSip((uint)payloadBits);
            for (int i = 0; i < payloadBits; i++)
                w.WriteBit(0);
        }
    }

    private static void WriteActorRootBlock(Ue5BitWriter w, int payloadBits)
    {
        w.WriteBit(0); // hasRep=0
        w.WriteBit(1); // bIsActor=1
        w.WriteSip((uint)payloadBits);
        for (int i = 0; i < payloadBits; i++)
            w.WriteBit(0); // zero payload (matching capture: 0x08)
    }

    private static void WriteStablyNamedSubobj(Ue5BitWriter w, ulong subGuid, bool stably)
    {
        w.WriteBit(1); // hasRep=1
        w.WriteBit(0); // bIsActor=0
        w.WriteSip(subGuid);
        w.WriteBit(stably ? 1 : 0);
        // No payload field for [1][0] blocks (hasRep=1 returns early)
    }

    private static void WriteBoolInitBlock(Ue5BitWriter w, int bitValue)
    {
        w.WriteBit(1); // hasRep=1
        w.WriteBit(1); // bIsActor=1
        w.WriteSip(1); // payload size = 1 bit
        w.WriteBit(bitValue);
    }

    private static void WriteRepLayoutBlock(Ue5BitWriter w, PlayerNetGuidBlock block, SpawnProfile profile)
    {
        // [1][1] payload: flat property stream (NO inner sub-object blocks).
        // Fixture decode confirms: handle=4 (PlayerState NetGUID) + value + handle=0 terminator.
        // RepLayout's ReceiveProperties reads handles + values directly from the payload.
        Ue5BitWriter inner = new(256);
        inner.WriteSip(4);             // handle 4 = PlayerState NetGUID property
        inner.WriteSip(block.PlayerState); // ObjectId as SIP-encoded uint64
        inner.WriteSip(0);             // handle 0 = terminator

        w.WriteBit(1); // hasRep=1
        w.WriteBit(1); // bIsActor=1
        w.WriteSip((uint)inner.BitPosition);
        for (int i = 0; i < inner.BitPosition; i++)
        {
            int bit = (inner.RawBytes[i >> 3] >> (i & 7)) & 1;
            w.WriteBit(bit);
        }
    }
}
