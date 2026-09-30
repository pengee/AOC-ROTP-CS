// Phase 1 diagnostic (Grammar Completion plan) — client-faithful full-corpus bunch-header
// scan. Answers the 1965-bit question: does the raw replay contain ch3 reliable bunches
// with BDB 1965 that the GT walk loses to mid-packet parse aborts, or are the client's
// 1965-bit PB totals accumulated partial-bunch reassemblies (Initial+Final fragments)?
//
// Outputs to Debugging/output/replay_bunch_header_scan.txt (diagnostic never hard-fails).

using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    [Collection("FullCorpus")]
    public class ReplayBunchHeaderScan(ITestOutputHelper output, FullCorpusFixture corpus)
    {
        private readonly FullCorpusFixture _corpus = corpus;

        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Scan_AllBunchHeaders_Find1965AndPartialSums()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData replay = _corpus.Replay;

            int totalBunches = 0;
            int abortedPackets = 0;
            var bdb1965 = new List<string>();
            var ch3Reliable = new List<string>();
            // per (channel) list of (pkt, seq, bdb, initial, final) for partial bunches
            var partials = new List<(int Pkt, int Ch, int Seq, int Bdb, bool Init, bool Fin)>();

            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) continue;

                ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt.Raw, PacketDirection.ServerToClient);
                if (!outer.Ok) continue;
                int walkEnd = outer.TotalBits - 1; // client's bunch window end (P1.4q-3)

                Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
                bool aborted = false;
                while (r.Position < walkEnd)
                {
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, walkEnd, enforceChannelCap: false);
                    if (b is null) { aborted = true; break; }
                    if (b.Channel > 4200) { aborted = true; break; }
                    totalBunches++;

                    if (b.BunchDataBits == 1965)
                        bdb1965.Add($"pkt={i} ch={b.Channel} rel={b.IsReliable} seq={b.CheckSequence} part(i={b.PartialInitial},cef={b.PartialHasCompExport},f={b.PartialFinal}) hdrStart={b.DataStartBit - b.HeaderBits}");

                    if (b.Channel == 3 && b.IsReliable && b.CheckSequence is >= 950 and <= 1010)
                        ch3Reliable.Add($"pkt={i} seq={b.CheckSequence} bdb={b.BunchDataBits} part(i={b.PartialInitial},f={b.PartialFinal})");

                    if (b.IsPartial && b.Channel == 3)
                        partials.Add((i, (int)b.Channel, (int)b.CheckSequence, (int)b.BunchDataBits, b.PartialInitial, b.PartialFinal));

                    int next = b.DataStartBit + (int)b.BunchDataBits;
                    if (next > walkEnd) break;
                    r.Position = next;
                }
                if (aborted) abortedPackets++;
            }

            // Adjacent partial-fragment sums on ch3 that equal 1965.
            var partialSums = new List<string>();
            for (int p = 0; p + 1 < partials.Count; p++)
            {
                var a = partials[p];
                var b = partials[p + 1];
                if (a.Ch == 3 && b.Ch == 3 && a.Bdb + b.Bdb == 1965 && a.Init && b.Fin)
                    partialSums.Add($"pkt {a.Pkt}(bdb={a.Bdb},init={a.Init}) + pkt {b.Pkt}(bdb={b.Bdb},fin={b.Fin}) = 1965");
            }

            var lines = new List<string>
            {
                $"total bunches: {totalBunches}",
                $"packets aborted mid-walk (later bunches lost to GT): {abortedPackets}",
                $"bunches with BDB==1965: {bdb1965.Count}",
                $"ch3 reliable bunches seq 950-1010: {ch3Reliable.Count}",
                $"ch3 adjacent partial pairs summing 1965: {partialSums.Count}",
            };
            lines.AddRange(bdb1965.Take(20).Select(s => "  BDB1965: " + s));
            lines.AddRange(ch3Reliable.Take(60).Select(s => "  CH3REL: " + s));
            lines.AddRange(partialSums.Take(10).Select(s => "  PARTSUM: " + s));

            string outPath = ResolveRepoOutput("replay_bunch_header_scan.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(40)) output.WriteLine(l);

            Assert.True(true);
        }

        private static string ResolveRepoOutput(string fileName)
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        string outDir = Path.Combine(d.FullName, "Debugging", "output");
                        Directory.CreateDirectory(outDir);
                        return Path.Combine(outDir, fileName);
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }
    }
}
