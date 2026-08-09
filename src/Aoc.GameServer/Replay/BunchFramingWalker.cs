using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay;

/// <summary>
/// One FInBunch parsed from an S→C packet's bunch stream. Mirrors the writer grammar in
/// <c>ActorBuilder.WriteBunchHeader</c> (ActorBuilder.cs:308) so the parse round-trips the
/// same bytes the emulator emits / the captured replay carries.
/// </summary>
public readonly record struct BunchChunk(
    int Channel,
    int ChSeq,
    int Index,
    bool IsReliable,
    bool IsOpen,
    bool IsClose,
    bool IsPartial,
    bool PartialInitial,
    bool PartialFinal,
    bool HasExports,
    bool HasMustMap,
    int ContentStartBit,   // absolute bit offset within pkt.Raw where the bunch content begins
    int ContentBitCount,   // BunchDataBits — number of content bits in this bunch
    BunchType Kind,        // semantic classification of the fragment (BunchTypeClassifier)
    string? ChannelName);  // parsed ChName (populated for reliable/open bunches; null otherwise)

/// <summary>
/// S→C bunch framing walker. Frames one packet's captured bunch stream into per-bunch
/// <see cref="BunchChunk"/> records for <see cref="PartialReassembler"/>.
///
/// The framing is delegated to <see cref="PacketParser.ParsePacket"/>. For the replay path
/// it passes the fixture's authoritative bunch window (<c>BunchStartBit</c>/<c>BunchBits</c>)
/// so bunches are parsed exactly where the client began reading them — re-deriving the bunch
/// start from the outer-header model shifts the whole stream and misreads every channel/seq
/// (the x64dbg oracle shows channel 85 vs the client's channel 3 at pkt 14289). The walker's
/// job is only the mapping <c>ParsedBunch → BunchChunk</c>.
/// </summary>
public static class BunchFramingWalker
{
    /// <summary>
    /// Parse all bunch headers in one packet's captured window, in stream order.
    /// </summary>
    public static List<BunchChunk> FramePacket(ReplayPacket pkt)
    {
        var result = new List<BunchChunk>();
        if (pkt.BunchBits == 0) return result;

        // Use the fixture's authoritative bunch window (replay framing), not the
        // re-derived outer-header start (which is offset from the client's framing).
        ParsedPacket? parsed = PacketParser.ParsePacket(
            pkt.Raw, PacketDirection.ServerToClient, pkt.BunchStartBit, pkt.BunchBits);
        if (parsed is null) return result;

        int index = 0;
        foreach (ParsedBunch b in parsed.Bunches)
        {
            result.Add(new BunchChunk(
                (int)b.Channel,
                (int)b.CheckSequence,
                index++,
                b.IsReliable,
                b.IsOpen,
                b.IsClose,
                b.IsPartial,
                b.PartialInitial,
                b.PartialFinal,
                b.HasPackageMapExports,
                b.HasMustMapGuids,
                b.DataStartBit,
                (int)b.BunchDataBits,
                b.Kind,
                b.ChannelName.Length == 0 ? null : b.ChannelName));
        }
        return result;
    }
}
