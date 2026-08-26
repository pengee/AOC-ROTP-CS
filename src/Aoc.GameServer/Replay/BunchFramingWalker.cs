using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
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
        /// Parse all bunch headers in one packet's captured bunch stream, in stream order.
        /// </summary>
        public static List<BunchChunk> FramePacket(ReplayPacket pkt)
        {
            var result = new List<BunchChunk>();
            if (pkt.BunchBits == 0) return result;

            // Use the fixture's authoritative bunch window (replay framing), not the
            // re-derived outer-header start (which is offset from the client's framing).
            // The fixture's BunchStartBit is capture-tool-derived and is off by one bit on a
            // subset of packets (verified: pkt26's true ch4 seq-955 partial header sits at
            // 151 with content ending exactly at 151+BunchBits, while the fixture records
            // 152, from where the walk frames a phantom unreliable 4923-bit bunch that
            // swallows the real one). Client semantics: the bunch loop runs to AtEnd() — a
            // correct framing EXHAUSTS the window. Try {0,-1,+1} around the fixture start
            // and keep the parse whose final bunch ends inside the window; prefer shift 0.
            List<BunchChunk>? best = null;
            int bestDist = int.MaxValue;
            ParsedPacket? legacy = null;
            for (int shift = 0; shift <= 2; shift++)
            {
                foreach (int s in shift == 0 ? new[] { 0 } : new[] { -shift, shift })
                {
                    int start = pkt.BunchStartBit + s;
                    if (start < 0) continue;
                    ParsedPacket? parsed = PacketParser.ParsePacket(
                        pkt.Raw, PacketDirection.ServerToClient, start, pkt.BunchBits);
                    if (parsed is null || parsed.Bunches.Count == 0) continue;
                    if (shift == 0) legacy ??= parsed;

                    int lastEnd = 0;
                    foreach (var b in parsed.Bunches)
                        lastEnd = b.DataStartBit + (int)b.BunchDataBits;
                    int dist = Math.Abs(lastEnd - (start + pkt.BunchBits));
                    // The window ends at a byte boundary minus the capture tool's own
                    // padding (≤ 8 bits). A parse that leaves the window unexplained (the
                    // phantom signature: one huge unreliable chunk + a kilobit tail) is wrong.
                    if (dist <= 8 && (best is null || dist < bestDist))
                    {
                        best = Map(parsed);
                        bestDist = dist;
                    }
                }
            }
            if (best is not null) return best;

            // No shift exhausts the window (e.g. tail bytes beyond the capture window):
            // keep the historical shift-0 behavior rather than dropping the packet.
            var mapped = Map(legacy);
            return mapped;

            static List<BunchChunk> Map(ParsedPacket? parsed)
            {
                var result = new List<BunchChunk>();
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
    }
}
