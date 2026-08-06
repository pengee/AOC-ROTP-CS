using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PcV3BlockGenerator
{
    public static byte[] Build(ulong pcObjId, uint pcServerId, uint pcRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, string? verbatimCapturePath = null, Action<V3BlockDumpRecord>? blockDump = null)
    {
        // DIAGNOSTIC: when verbatimCapturePath is set, the V3 content-block region is
        // copied bit-for-bit from the captured fixture (bits 4011..NB of
        // captured_pc_spawn_reassembled.bin) instead of being synthetically emitted.
        // The real client consumed our synthetic 11-block stream (4372 bits) and then
        // failed with ReadContentBlockPayload FAILED — this mode sends the exact bytes
        // the real server sent to decide whether the capture tail (blocks 11-25) or a
        // different block grammar is required. Gate: AOC_SPAWN_V3_VERBATIM=1 in
        // PlayerPawnSplicer.Assemble.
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

        if (verbatimCapturePath != null)
        {
            AppendCaptureV3Region(payload, verbatimCapturePath);
        }
        else
        {
            WriteV3Blocks(payload, block, profile, blockDump);
        }
        // Post-V3 RepLayout is written as raw trailing bits after V3 end marker in WriteV3Blocks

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


    /// <summary>
    /// Verbatim diagnostic mode: append the captured V3 content-block region
    /// (bits 4011..4864 of captured_pc_spawn_reassembled.bin — the exact bytes the
    /// real server sent) instead of the synthetic 11-block stream. Lets the live
    /// client decide whether the capture's full block sequence (incl. tail blocks
    /// 11-25) is what its ReadContentBlockPayload expects.
    /// </summary>
    private static void AppendCaptureV3Region(Ue5BitWriter payload, string fixturePath)
    {
        byte[] fixture = File.ReadAllBytes(fixturePath);
        const int v3StartBit = 4011; // verified: capture exports+SNA = 4011 bits, NB = 4864
        int totalBits = fixture.Length * 8;
        for (int i = v3StartBit; i < totalBits; i++)
            payload.WriteBit((fixture[i >> 3] >> (i & 7)) & 1);
    }
    private static void WriteV3Blocks(Ue5BitWriter w, PlayerNetGuidBlock block, SpawnProfile profile, Action<V3BlockDumpRecord>? dump)
    {
        // Optional dump sink (AOC_SPAWN_V3_DUMP): one record per emitted block, with
        // StartBit/ConsumedBits in the pc payload bit space and the payload bits that
        // ContentBlockReader would capture back for the same block. The synthetic
        // stream emits NO trailing block SIP on [0][0] blocks — PayloadBits is 0 there,
        // which is exactly the divergence the replay diff surfaces.
        int index = 0;
        int start;
        void Done(int payloadBits, string type, int payloadStartBit) =>
            dump?.Invoke(new V3BlockDumpRecord(index++, 0, start, w.BitPosition - start, payloadBits, type,
                payloadBits > 0 ? V3BlockDump.HexBits(w.RawBytes, payloadStartBit, payloadBits) : ""));

        // Blocks 0-7: [0][0] dynamic sub-object stubs (verified capture @4011..4126)
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 63, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 1, stably: true, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 0, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);

        // Block 8: [0][0] subIdx=33 stably=0 bNew=0 hasPayload=0 (verified capture @4113..4126)
        start = w.BitPosition;
        WriteSubobjDynamic(w, subIdx: 33, stably: false, bNew: false, classGuid: 0, hasPayload: false, payloadBits: 0);
        Done(0, "DynamicSubObject", start);

        // Block 9: [0][0] full 128-bit GUID + stably=0 + bNew=1 + classType=119 (0xEE),
        // 140 bits total (verified capture @4126..4266). The bNew=1 path has NO
        // hasPayload field and NO trailing block SIP.
        // Uses the captured session's class GUID: Obj=169435597217 Srv=983040 Rnd=532217856
        // TODO: resolve classType=119 to proper exported class GUID for dynamic sessions
        start = w.BitPosition;
        WriteSubobjDynamicWithFullGuid(w,
            objId: 169435597217UL, serverId: 983040, randomizer: 532217856,
            classType: 119);
        Done(0, "DynamicSubObject", start);

        // Block 10: [0][1] actor-root with 88-bit payload (verified capture @4266..4372, 106b).
        // Size field is the captured 2-byte SIP(88): 0xB1 0x00 (byte 0 has the continuation
        // bit set). NOTE: Ue5BitWriter.WriteSip(88) would emit a single byte 0xB0 — the
        // capture uses the 2-byte form, so the size is written explicitly to stay byte-faithful.
        // Payload is an actor-root command stream; the SIP decoder is
        // Aoc.Protocol.Replication.ActorRootReader.Decode (IDA sub_1444E55B0).
        start = w.BitPosition;
        w.WriteBit(0); // isChannelActor=0
        w.WriteBit(1); // hasRep=1 -> actor-root (no vtable[832])
        w.WriteUInt8(0xB1);
        w.WriteUInt8(0x00);
        int payloadStart = w.BitPosition;
        byte[] b10 = [0x00, 0x00, 0x00, 0x04, 0xEE, 0x9E, 0x04, 0x03, 0x00, 0x00, 0x80];
        for (int i = 0; i < 88; i++)
            w.WriteBit((b10[i >> 3] >> (i & 7)) & 1);
        Done(88, "ActorRootNoRepLayout", payloadStart);

        // V3 content-block stream ends here. The capture has no end marker after block 10
        // (bits @4372+ are post-V3 data, not part of the clean block stream).
    }

    private static void WriteSubobjDynamic(Ue5BitWriter w, ulong subIdx,
        bool stably, bool bNew, ulong classGuid, bool hasPayload, int payloadBits)
    {
        w.WriteBit(0); // isChannelActor=0 (IDA bit 0)
        w.WriteBit(0); // hasRep=0 (IDA bit 1) → vtable[832] reads sub-path
        WriteSipByte(w, subIdx);
        w.WriteBit(stably ? 1 : 0);
        if (!stably)
        {
            w.WriteBit(bNew ? 1 : 0);
            if (bNew)
            {
                // Verified capture: the bNew=1 path has NO hasPayload field (block 9).
                WriteSipByte(w, classGuid);
            }
            else
            {
                w.WriteBit(hasPayload ? 1 : 0);
                if (hasPayload)
                {
                    WriteSipByte(w, (uint)payloadBits);
                    for (int i = 0; i < payloadBits; i++)
                        w.WriteBit(0);
                }
            }
        }
        // NOTE: no trailing block SIP — verified: [0][0] blocks end after their sub-path.
    }

    private static void WriteSubobjDynamicWithFullGuid(Ue5BitWriter w, ulong objId, uint serverId, uint randomizer, ulong classType)
    {
        // [0][0] dynamic sub-object with a full 128-bit FIntrepidNetworkGUID instead of a
        // small SIP sub-path (verified capture block 9: 2 + 128 + 1 + 1 + 8 = 140 bits).
        w.WriteBit(0); // isChannelActor=0
        w.WriteBit(0); // hasRep=0
        IntrepidNetGuid.Write(w, new FIntrepidNetworkGUID
        {
            ObjectId = objId,
            ServerId = serverId,
            Randomizer = randomizer,
        });
        w.WriteBit(0); // stably=0
        w.WriteBit(1); // bNew=1
        WriteSipByte(w, classType); // 119 -> 0xEE, matches capture
        // No hasPayload on the bNew=1 path (verified); no trailing block SIP.
    }

    /// <summary>
    /// Capture-verified byte-level SIP used by the V3 block stream: 7 value bits per
    /// byte (bits 1-7), continuation bit = bit 0. Small values (&lt; 128) emit exactly
    /// one byte: subIdx 0 -> 0x00, 1 -> 0x02, 33 -> 0x42, 63 -> 0x7E, classType 119 -> 0xEE.
    /// This matches the capture — NOT Ue5BitWriter.WriteSip (which is bit-packed).
    /// </summary>
    private static void WriteSipByte(Ue5BitWriter w, ulong value)
    {
        while (value > 0x7F)
        {
            w.WriteUInt8((byte)(((value & 0x7F) << 1) | 1));
            value >>= 7;
        }
        w.WriteUInt8((byte)(value << 1));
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





