// S1-1d follow-up (2026-10-03, run 15): parse the GENUINE capture's challenge packet
// (pkt 0) with the client-validated PacketParser and dump the bunch walk + tail bits,
// next to the same walk of OUR synthesized challenge packet. The genuine packet's
// final byte is 0x03 (sentinel + termination) while ours is 0x04 (termination only) -
// this diag pins the genuine bunch's BDB and the bits between its data end and the
// termination. Never hard-fails.

using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class S1dGenuineChallengeParse(ITestOutputHelper output)
    {
        private static string Bits(byte[] data, int bitCount)
        {
            var sb = new System.Text.StringBuilder(bitCount);
            for (int i = 0; i < bitCount; i++)
            {
                sb.Append((data[i >> 3] >> (i & 7)) & 1);
            }
            return sb.ToString();
        }

        private static void WalkOne(string label, byte[] raw, List<string> lines)
        {
            ParsedOuterHeader o = PacketParser.ParseOuterHeader(raw, PacketDirection.ServerToClient);
            lines.Add($"{label}: rawSize={raw.Length} TotalBits={o.TotalBits} BunchStreamStartBit={o.BunchStreamStartBit}");

            int windowEnd = o.TotalBits - 1;
            int pos = o.BunchStreamStartBit;
            int bunchIndex = 0;
            while (pos + 8 <= o.TotalBits && bunchIndex < 8)
            {
                Ue5BitReader r = new(raw, o.TotalBits) { Position = pos };
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, o.TotalBits, enforceChannelCap: false);
                if (b is null)
                {
                    lines.Add($"  bunch #{bunchIndex} @bit{pos}: PARSE FAILED");
                    break;
                }
                int dataEnd = r.Position + (int)b.BunchDataBits;
                lines.Add($"  bunch #{bunchIndex} @bit{pos}: readerPos={r.Position} bdb={b.BunchDataBits} " +
                          $"dataEnd={dataEnd} ctrl={b.IsControl} ch={b.Channel}");
                string tail = Bits(raw, o.TotalBits);
                lines.Add($"    tail bits [{dataEnd}..{o.TotalBits}): {tail[dataEnd..o.TotalBits]}");
                pos = dataEnd;
                bunchIndex++;
                if (dataEnd >= windowEnd) { break; }
            }
        }

        [Fact]
        public void Dump()
        {
            string fixture = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fixture));
            ReplayData? replay = ReplayData.TryLoad(fixture);
            Assert.NotNull(replay);
            ReplayPacket p0 = replay!.Packets[0];

            var lines = new List<string>
            {
                $"genuine pkt0: rawSize={p0.Raw.Length} seq={p0.OriginalSeq} bsBit={p0.BunchStartBit} bBits={p0.BunchBits}",
                $"genuine hex: {Convert.ToHexString(p0.Raw).ToLowerInvariant()}",
            };
            WalkOne("genuine", p0.Raw, lines);

            // Gap histogram across ALL packets with bunches: the bits between the last
            // bunch's data end and the raw's last set bit (the termination). Each packet's
            // gap bits tell whether the sentinel '1' is universal in the genuine S>C.
            var gapHist = new SortedDictionary<int, int>();
            int sentinelAlways = 0;
            int sentinelNever = 0;
            int walked = 0;
            int walkFails = 0;
            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket p = replay.Packets[i];
                if (p.BunchBits == 0) { continue; }
                ParsedOuterHeader o = PacketParser.ParseOuterHeader(p.Raw, PacketDirection.ServerToClient);
                int pos = o.BunchStreamStartBit;
                int lastDataEnd = -1;
                bool ok = true;
                while (pos + 8 <= o.TotalBits)
                {
                    Ue5BitReader r = new(p.Raw, o.TotalBits) { Position = pos };
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, o.TotalBits, enforceChannelCap: false);
                    if (b is null) { ok = false; break; }
                    lastDataEnd = r.Position + (int)b.BunchDataBits;
                    pos = lastDataEnd;
                }
                if (!ok || lastDataEnd < 0) { walkFails++; continue; }
                string all = Bits(p.Raw, o.TotalBits + 1);
                if (all.Length < o.TotalBits + 1) { walkFails++; continue; }
                string gap = all[lastDataEnd..(o.TotalBits + 1)];
                gapHist[gap.Length] = gapHist.GetValueOrDefault(gap.Length) + 1;
                if (gap.EndsWith("1")) { sentinelAlways++; }
                if (gap.Length >= 2 && !gap[^2].Equals('1')) { sentinelNever++; }
                walked++;
            }
            lines.Add(string.Empty);
            lines.Add($"packets walked={walked} walkFails={walkFails}");
            lines.Add("gap-length histogram (bits between last bunch data end and termination incl.):");
            foreach ((int len, int n) in gapHist)
            {
                lines.Add($"  {len} bits: {n} packets");
            }
            lines.Add($"gap ends with '1' (sentinel present at dataEnd): {sentinelAlways}/{walked}");
            lines.Add($"gap[len-2] != '1' (no sentinel): {sentinelNever}/{walked}");

            string outPath = RepoOutputPath("s1d_genuine_challenge_parse.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines)
            {
                output.WriteLine(line);
            }
        }

        // Debugging/output sits next to the repo root (Debugging/output rule), not under bin/.
        private static string RepoOutputPath(string fileName)
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")) &&
                   !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.slnx")))
            {
                dir = dir.Parent;
            }
            string root = dir is null ? AppContext.BaseDirectory : dir.FullName;
            return Path.Combine(root, "Debugging", "output", fileName);
        }
    }
}
