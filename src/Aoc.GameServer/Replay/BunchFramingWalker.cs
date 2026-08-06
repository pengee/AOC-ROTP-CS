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
/// The framing itself is delegated to the canonical <see cref="PacketParser.ParsePacket"/>
/// (validated against the live server's IDA grammar, PacketParser.cs): it reads ChIndex
/// unconditionally, gates ChName on <c>reliable || open</c>, iterates with the real packet
/// end (<c>StripTermination</c>) and a max-bunch cap. The walker's job is only the mapping
/// <c>ParsedBunch → BunchChunk</c> — so the walker cannot diverge from the client's framing
/// at the packet tail the way the old hand-rolled loop did (it missed the final tiny bunch
/// via its <c>+8</c> loop margin and kept parsing padding because it had no cap).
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

        ParsedPacket? parsed = PacketParser.ParsePacket(pkt.Raw, PacketDirection.ServerToClient);
        if (parsed is null) return result;

        int index = 0;
        foreach (ParsedBunch b in parsed.Bunches)
        {
            result.Add(new BunchChunk(
                (int)b.Channel,
                (int)b.CheckSequence,
                index++,
                b.IsReliable,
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
