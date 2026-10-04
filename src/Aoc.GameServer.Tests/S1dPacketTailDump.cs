// S1-1d diagnostic (2026-10-03): for every genuine capture packet, walk the bunch window
// with the client-validated PacketParser and report the LEFTOVER BITS after the last bunch
// (the byte-alignment pad the client's packet loop would attempt as a phantom bunch header).
// Report -> Debugging/output/s1d_genuine_packet_tails.txt. Never hard-fails.

using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class S1dPacketTailDump(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Dump_Genuine_Packet_Tails()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();
            var padHistogram = new SortedDictionary<int, int>();
            int packetsWalked = 0;
            int packetsNoBunches = 0;
            int parseFailures = 0;

            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket p = replay.Packets[i];
                if (p.BunchBits == 0)
                {
                    continue; // keepalive / no bunch content
                }
                ParsedOuterHeader o = PacketParser.ParseOuterHeader(p.Raw, PacketDirection.ServerToClient);
                int walkEnd = o.TotalBits - 1; // the client's bunch window end (P1.4q-3)
                Ue5BitReader r = new Ue5BitReader(p.Raw, o.TotalBits) { Position = o.BunchStreamStartBit };
                int bunches = 0;
                int lastBunchEnd = r.Position;
                bool failed = false;
                while (r.Position < walkEnd)
                {
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, walkEnd, enforceChannelCap: false);
                    if (b is null)
                    {
                        failed = true;
                        break;
                    }
                    bunches++;
                    lastBunchEnd = r.Position + (int)b.BunchDataBits;
                    if (lastBunchEnd > walkEnd)
                    {
                        failed = true;
                        break;
                    }
                    r.Position = lastBunchEnd;
                }
                if (failed)
                {
                    parseFailures++;
                    lines.Add($"pkt{i}: PARSE-FAIL bunches={bunches} pos={r.Position} walkEnd={walkEnd}");
                    continue;
                }
                int pad = walkEnd - lastBunchEnd;
                packetsWalked++;
                if (bunches == 0)
                {
                    packetsNoBunches++;
                }
                padHistogram[pad] = padHistogram.GetValueOrDefault(pad) + 1;
                if (bunches > 0)
                {
                    lines.Add($"pkt{i}: bunches={bunches} windowBits={walkEnd - o.BunchStreamStartBit} lastEnd={lastBunchEnd} PAD={pad}");
                }
            }

            lines.Add("");
            lines.Add($"packets walked={packetsWalked} (no-bunch={packetsNoBunches}) parse-failures={parseFailures}");
            lines.Add("PAD histogram (leftover bits after the last bunch):");
            foreach ((int pad, int count) in padHistogram)
            {
                lines.Add($"  pad={pad}: {count} packets");
            }

            string outPath = ResolveRepoOutput("s1d_genuine_packet_tails.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.TakeLast(20)) output.WriteLine(l);
            Assert.True(true);
        }

        private static string ResolveRepoOutput(string fileName)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8; i++)
            {
                string candidate = Path.Combine(dir, "Debugging", "output");
                if (Directory.Exists(Path.Combine(dir, "Debugging")))
                {
                    Directory.CreateDirectory(candidate);
                    return Path.Combine(candidate, fileName);
                }
                dir = Path.GetDirectoryName(dir)!;
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }
    }
}
