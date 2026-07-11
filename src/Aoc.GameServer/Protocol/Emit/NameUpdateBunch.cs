// Phase D — Name-update bunch emitter (port of protocol/emit/name_update_bunch.{h,cpp}).
// Produces a PlayerController.Name property-update bunch. The 16-byte prefix of
// the V1 payload is copied verbatim from captured pkt#104 (see the C++ header
// for the full rationale); the V2 payload uses the canonical UE5 delta format.

using Aoc.Protocol.Wire;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class NameUpdateBunch
{
    // Verbatim 16-byte prefix copied from captured pkt#104 (bits 1496..1624).
    // byte layout: 00 00 00 01 | 00 00 00 01 | 00 00 00 01 | 00 00 00 6A
    private static readonly byte[] KPrefix =
    {
        0x00, 0x00, 0x00, 0x01,
        0x00, 0x00, 0x00, 0x01,
        0x00, 0x00, 0x00, 0x01,
        0x00, 0x00, 0x00, 0x6A,
    };

    /// <summary>
    /// V1 payload (deprecated for live sends; kept for byte-identity tests
    /// against the captured pkt#104 region). Writes the 16-byte prefix
    /// followed by an ANSI FString name + NUL. Returns bits written.
    /// </summary>
    public static int BuildPayloadV1(string name, Ue5BitWriter w)
    {
        int start = w.BitPosition;
        foreach (var b in KPrefix) w.WriteUInt8(b);
        NmtBuilder.WriteFStringAnsi(w, name);
        return w.BitPosition - start;
    }

    /// <summary>
    /// V2 payload — canonical property-delta bunch on an already-open actor
    /// channel: [bHasRepLayoutExport=0][uint32 NumGUIDs=0][uint32 cmd_index]
    /// [FString save_num][FString bytes + NUL]. Returns bits written.
    /// </summary>
    public static int BuildPayloadV2(string name, uint cmdIndex, Ue5BitWriter w)
    {
        int start = w.BitPosition;
        w.WriteBit(0);            // bHasRepLayoutExport = 0
        w.WriteUInt32(0);         // NumGUIDsInBunch = 0
        w.WriteUInt32(cmdIndex);  // property cmd_index
        NmtBuilder.WriteFStringAnsi(w, name);
        return w.BitPosition - start;
    }

    /// <summary>
    /// Build a full Name-update bunch (bunch header + V1 verbatim payload).
    /// Caller provides the PC actor channel and a reliable sequence number.
    /// </summary>
    public static byte[] BuildBunchV1(uint channel, uint chSeq, string name)
    {
        var ctx = new EmitContext
        {
            Channel = channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsPartial = false,
            IsControl = false,
            BOpen = false,
            BClose = false,
            ChNameIsHardcoded = true,
            ChNameEnameIdx = 102,
        };
        var w = new Ue5BitWriter(128);
        var payload = new Ue5BitWriter(64);
        BuildPayloadV1(name, payload);
        uint bdb = (uint)payload.BitPosition;
        ActorBuilder.WriteBunchHeader(w, ctx, bdb);
        for (int i = 0; i < payload.BitPosition; i++)
        {
            int bp = i;
            int bit = (payload.RawBytes[bp >> 3] >> (bp & 7)) & 1;
            w.WriteBit(bit);
        }
        return w.ToArray();
    }

    /// <summary>Build a full Name-update bunch (bunch header + V2 payload).</summary>
    public static byte[] BuildBunchV2(uint channel, uint chSeq, string name, uint cmdIndex)
    {
        var ctx = new EmitContext
        {
            Channel = channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsPartial = false,
            IsControl = false,
            BOpen = false,
            BClose = false,
            ChNameIsHardcoded = true,
            ChNameEnameIdx = 102,
        };
        var w = new Ue5BitWriter(128);
        var payload = new Ue5BitWriter(64);
        BuildPayloadV2(name, cmdIndex, payload);
        uint bdb = (uint)payload.BitPosition;
        ActorBuilder.WriteBunchHeader(w, ctx, bdb);
        for (int i = 0; i < payload.BitPosition; i++)
        {
            int bp = i;
            int bit = (payload.RawBytes[bp >> 3] >> (bp & 7)) & 1;
            w.WriteBit(bit);
        }
        return w.ToArray();
    }
}
