using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P6.1c follow-on: dump the ch93 seq955 bunch's parsed header from the replay —
    /// the client trace says this bunch is a partial bunch ("Merging Partial Bunch: 7616
    /// Bits", PacketId 14533) but the walk parsed partial=False. Dumps the header fields
    /// and the first bytes of the raw header to locate the partial-flag desync.
    /// </summary>
    [Collection("FullCorpus")]
    public class Ch93HeaderDump
    {
        private readonly FullCorpusFixture corpus;
        private readonly ITestOutputHelper output;

        public Ch93HeaderDump(FullCorpusFixture corpus, ITestOutputHelper output)
        {
            this.corpus = corpus;
            this.output = output;
        }

        [Fact]
        public void Diag_Ch93Seq955_Header()
        {
            ReplayData replay = corpus.Replay;
            ReplayPacket pkt = replay.Packets[263];
            var lines = new List<string> { $"pkt263: BunchBits={pkt.BunchBits} RawLen={pkt.Raw.Length}" };

            ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt.Raw, PacketDirection.ServerToClient);
            lines.Add($"outer ok={outer.Ok} TotalBits={outer.TotalBits} BunchStreamStart={outer.BunchStreamStartBit}");

            int walkEnd = outer.TotalBits - 1;
            Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
            int count = 0;
            while (r.Position < walkEnd && count < 20)
            {
                int before = r.Position;
                if (PacketParser.ParseBunchHeader(ref r, walkEnd, enforceChannelCap: false) is not { } b)
                { lines.Add($"  parse failed @ {before}"); break; }
                lines.Add($"  [{count}] ch={(int)b.Channel} seq={(int)b.CheckSequence} BDB={b.BunchDataBits} partial={b.IsPartial} init={b.PartialInitial} fin={b.PartialFinal} ctrl={b.IsControl} open={b.IsOpen} rel={b.IsReliable} name={b.ChannelName ?? "-"}");
                count++;
                int next = b.DataStartBit + (int)b.BunchDataBits;
                if (next > walkEnd) break;
                r.Position = next;
            }

            // The raw header bits of the first bunch (hex of the 8 bytes before the content).
            Ue5BitReader r2 = new(pkt.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
            byte[] head = new byte[10];
            for (int i = 0; i < 10; i++) head[i] = (byte)r2.ReadBits(8);
            lines.Add($"first 10 header bytes: {Convert.ToHexString(head)}");

            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "ch93_header_dump.txt"), lines);
            foreach (string l in lines) output.WriteLine(l);
            Assert.True(true);
        }
    }
}
