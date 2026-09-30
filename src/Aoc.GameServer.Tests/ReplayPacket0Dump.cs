using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P6.1c follow-on: dump the replay's packet 0 bunch headers (ch, seq, partial flags,
    /// BDB) — the 23 remaining standalone real-fail bunches all report pkt0, but the client
    /// trace shows different PacketIds per channel (14265/14296/14533), which is impossible
    /// for a single datagram. This settles whether the replay's packet 0 is one datagram or
    /// a parse artifact.
    /// </summary>
    [Collection("FullCorpus")]
    public class ReplayPacket0Dump
    {
        private readonly FullCorpusFixture corpus;
        private readonly ITestOutputHelper output;

        public ReplayPacket0Dump(FullCorpusFixture corpus, ITestOutputHelper output)
        {
            this.corpus = corpus;
            this.output = output;
        }

        [Fact]
        public void Diag_Packet0_BunchHeaders()
        {
            ReplayData replay = corpus.Replay;
            var lines = new List<string>
            {
                $"replay packets: {replay.Packets.Count}",
            };
            ReplayPacket pkt0 = replay.Packets[0];
            lines.Add($"pkt0: BunchBits={pkt0.BunchBits} RawLen={pkt0.Raw.Length}");

            ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt0.Raw, PacketDirection.ServerToClient);
            lines.Add($"outer ok={outer.Ok} TotalBits={outer.TotalBits} BunchStreamStart={outer.BunchStreamStartBit}");
            if (!outer.Ok)
            {
                File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "packet0_dump.txt"), lines);
                Assert.True(true);
                return;
            }

            int walkEnd = outer.TotalBits - 1;
            Ue5BitReader r = new Ue5BitReader(pkt0.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
            int count = 0;
            while (r.Position < walkEnd && count < 300)
            {
                int before = r.Position;
                if (PacketParser.ParseBunchHeader(ref r, walkEnd, enforceChannelCap: false) is not { } b)
                { lines.Add($"  parse failed @ {before}"); break; }
                if (b.Channel > GtPacketPath.SaneChannelMax) { lines.Add($"  insane ch @ {before}"); break; }
                lines.Add($"  [{count}] ch={(int)b.Channel} seq={(int)b.CheckSequence} BDB={b.BunchDataBits} partial={b.IsPartial} init={b.PartialInitial} fin={b.PartialFinal} hdr={b.HeaderBits}");
                count++;
                int next = b.DataStartBit + (int)b.BunchDataBits;
                if (next > walkEnd) break;
                r.Position = next;
            }
            lines.Add($"bunch headers parsed: {count}");

            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "packet0_dump.txt"), lines);
            foreach (string l in lines.Take(25)) output.WriteLine(l);
            Assert.True(true);
        }
    }
}
