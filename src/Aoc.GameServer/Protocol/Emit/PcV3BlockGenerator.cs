using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PcV3BlockGenerator
{
    public static byte[] Build(ulong pcObjId, uint pcServerId, uint pcRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, string? verbatimCapturePath = null, Action<V3BlockDumpRecord>? blockDump = null)
    {
        // DIAGNOSTIC: when verbatimCapturePath is set, the V3 content-block region is
        // copied bit-for-bit from the captured fixture (bits 4140..NB of
        // captured_pc_spawn_reassembled.bin — the client-exact content start) instead of
        // being synthetically emitted. The real client consumed our synthetic block
        // stream (4372 bits) and then failed with ReadContentBlockPayload FAILED — this
        // mode sends the exact bytes the real server sent to decide whether the capture
        // tail or a different block grammar is required. Gate: AOC_SPAWN_V3_VERBATIM=1 in
        // PlayerPawnSplicer.Assemble. WriteSerializeNewActor emits the SNA header +
        // transform + 127-bit residual (3545..4140), so the verbatim region starts exactly
        // at the client-exact content-block start (4140).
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
            LocationScaledX = (int)Math.Round(profile.SpawnX * 10),
            LocationScaledY = (int)Math.Round(profile.SpawnY * 10),
            LocationScaledZ = (int)Math.Round(profile.SpawnZ * 10),
            LocationMaxBits = profile.LocationMaxBits,
        };

        Ue5BitWriter payload = new(2048);
        if (exports.Count > 0)
            PackageMapExporter.WriteExportSection(payload, exports.ToArray());
        ActorBuilder.WriteSerializeNewActor(payload, runtime);

        // Align V3 start to the capture-verified content-block start (4126). The SNA
        // naturally ends at bit 4013; the 113-bit residual matches the capture frame
        // exactly (capture: 4013..4126 residual = 113). Do NOT pad to 4140 — that would
        // shift the whole V3 block stream 14 bits and desync the full-bunch BitDiff.
        const int V3StartBit = 4126;
        // WriteSerializeNewActor emits 127-bit residual (4140). Truncate to 4126 to match capture.
        if (payload.BitPosition > V3StartBit)
            payload.BitPosition = V3StartBit;
        while (payload.BitPosition < V3StartBit)
            payload.WriteBit(0);

        if (verbatimCapturePath != null)
        {
            AppendCaptureV3Region(payload, verbatimCapturePath);
        }
        else
        {
            WriteV3Blocks(payload, pcObjId, pcServerId, pcRandomizer, blockDump);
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
    /// (bits 4140..4864 of captured_pc_spawn_reassembled.bin — the client-exact content
    /// start, matching the client's window@4142 read of 10341528|60|1860730596) instead
    /// of the synthetic block stream. Lets the live client decide whether the capture's
    /// full block sequence is what its ReadContentBlockPayload expects.
    /// WriteSerializeNewActor already emitted the SNA header + transform + residual, so
    /// the copy starts at the client-exact content-block start, matching
    /// SpawnHeaderReader.ContentBlockStart.
    /// </summary>
    private static void AppendCaptureV3Region(Ue5BitWriter payload, string fixturePath)
    {
        byte[] fixture = File.ReadAllBytes(fixturePath);
        const int v3StartBit = SpawnHeaderReader.ContentBlockStart; // 4140 — SNA header region is emitted by WriteSerializeNewActor
        int totalBits = fixture.Length * 8;
        for (int i = v3StartBit; i < totalBits; i++)
            payload.WriteBit((fixture[i >> 3] >> (i & 7)) & 1);
    }
    /// <summary>
    /// Capture-verified PC V3 content-block topology (captured_pc_spawn_reassembled.bin,
    /// T2.5 / IDA sub_3F2C340): exactly TWO blocks followed by the post-V3 RepLayout
    /// substream. Block 0 is a [0][0] dynamic sub-object DESTROY carrying a bare full
    /// 128-bit FIntrepidNetworkGUID (the client reads sub-object GUIDs unconditionally —
    /// NO SIP prefix) + bStablyNamed=0 + bDeleted=1 + CloseReason 0xEE (2+128+1+1+8=140b
    /// @4126). Block 1 is a [0][1] actor-root with a 2-byte SIP(88) size field
    /// (0xB1 0x00 — the AoC continuation-bit form; Ue5BitWriter.WriteSip emits 0xB0 and
    /// would NOT match) + the captured 88-bit payload (2+16+88=106b @4266). The post-V3
    /// RepLayout substream (4372..4864, 492 bits) is GUID-free and baked verbatim from the
    /// capture as the PC-family constant. Total payload = 4864 bits (608 bytes).
    /// </summary>
    private static void WriteV3Blocks(Ue5BitWriter w, ulong pcObjId, uint pcServerId, uint pcRandomizer, Action<V3BlockDumpRecord>? dump)
    {
        int index = 0;
        int start;
        void Done(int payloadBits, string type, int payloadStartBit) =>
            dump?.Invoke(new V3BlockDumpRecord(index++, 0, start, w.BitPosition - start, payloadBits, type,
                payloadBits > 0 ? V3BlockDump.HexBits(w.RawBytes, payloadStartBit, payloadBits) : ""));

        // ── Block 0: [0][0] DESTROY (full 128-bit GUID, no SIP) ──
        start = w.BitPosition;
        ulong block0Obj = pcObjId + 0x200;
        WriteDeletedSubobjWithFullGuid(w, block0Obj, pcServerId, SpawnEmitters.RndFor(block0Obj), 0xEE);
        Done(0, "DestroySubObject", start);

        // ── Block 1: [0][1] actor-root (2-byte SIP(88) + captured 88-bit payload) ──
        start = w.BitPosition;
        w.WriteBit(0); // bHasRepLayout=0
        w.WriteBit(1); // bIsActor=1
        w.WriteUInt8(0xB1);
        w.WriteUInt8(0x00);
        foreach (byte b in PcActorRootPayload)
            w.WriteUInt8(b);
        Done(PcActorRootPayload.Length * 8, "ActorRoot", start);

        // ── Post-V3 RepLayout substream (492 bits, GUID-free, capture-derived constant) ──
        int postStart = w.BitPosition;
        for (int i = 0; i < PcPostV3BitCount; i++)
        {
            int byteIdx = i >> 3;
            int bitIdx = i & 7;
            w.WriteBit((PcPostV3[byteIdx] >> bitIdx) & 1);
        }
        Done(PcPostV3BitCount, "PostV3RepLayout", postStart);
    }

    // Capture-verified actor-root [0][1] payload (88 bits) — verbatim from
    // captured_pc_spawn_reassembled.bin block 1 (@4266). The client resolves this as
    // ReceiveProperties_r filler; replaying the exact bytes avoids the Handle=5
    // terminator error. 11 bytes = 88 bits.
    private static readonly byte[] PcActorRootPayload =
        { 0x00, 0x00, 0x00, 0x04, 0xEE, 0x9E, 0x04, 0x03, 0x00, 0x00, 0x80 };

    // Capture-verified post-V3 RepLayout substream (492 bits) — verbatim from the same
    // fixture (bits 4372..4864). GUID-free; safe to bake as a PC-family constant. 62
    // bytes = 496 bits; only the first 492 bits are written (last 4 are padding).
    private static readonly byte[] PcPostV3 =
    {
        0x15, 0x44, 0x8B, 0x04, 0x01, 0x00, 0x00, 0x80, 0x19, 0xA0,
        0x3C, 0x03, 0xC1, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0xA0, 0xCD, 0x0E, 0x0A, 0x27, 0x01, 0xC0, 0xC9, 0xDC,
        0x09, 0x00, 0x00, 0x00, 0x00, 0xC0, 0x03, 0x00, 0x00, 0x40,
        0xEE, 0x87, 0xEE, 0x46, 0x1C, 0xA8, 0x45, 0xB7, 0xFA, 0x62,
        0xAF, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40,
        0x00, 0x00,
    };
    private const int PcPostV3BitCount = 492;

    private static void WriteDeletedSubobjWithFullGuid(Ue5BitWriter w, ulong objId, uint serverId, uint randomizer, byte closeReason)
    {
        // [0][0] dynamic sub-object with a full 128-bit FIntrepidNetworkGUID, marked as
        // deleted (bDeleted=1). Capture-verified: 2 + 128 + 1 + 1 + 8 = 140 bits.
        // The sub-object GUID is emitted BARE (no SIP prefix) — the client reads
        // [x][0] sub-object GUIDs unconditionally. bDeleted=1 path: NO ClassNetGUID,
        // NO bOuterIsActor, NO payload SIP — short-circuits after CloseReason.
        w.WriteBit(0); // bHasRepLayout=0
        w.WriteBit(0); // bIsActor=0
        IntrepidNetGuid.Write(w, new FIntrepidNetworkGUID
        {
            ObjectId = objId,
            ServerId = serverId,
            Randomizer = randomizer,
        });
        w.WriteBit(0); // stably=0
        w.WriteBit(1); // bDeleted=1
        w.WriteUInt8(closeReason); // CloseReason (0xEE = 238, matches capture)
    }

}





