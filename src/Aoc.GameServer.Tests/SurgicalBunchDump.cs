using System.Text;
using Aoc.GameServer.Replay;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Surgical bit-level dump of the first packets' bunch windows. Prints the raw
    /// window bits with an 8-bit ruler and the walker's per-bunch field decode, so a
    /// human (or diff against PacketParser's grammar) can see exactly where the header
    /// desyncs. Writes to Debugging/output/packet_dump.txt.
    /// </summary>
    public sealed class SurgicalBunchDump
    {
        private static string FixturePath =>
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private static string RepoRoot
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return d.FullName;
                return AppContext.BaseDirectory;
            }
        }

        private static string ReportPath => Path.Combine(RepoRoot, "Debugging", "output", "packet_dump.txt");

        // Separate file: the main dump truncates its own path, and xunit test order is
        // not guaranteed, so an appender would be wiped by the truncater.
        private static string DesyncReportPath => Path.Combine(RepoRoot, "Debugging", "output", "packet_dump_desync.txt");

        [Fact]
        public void DumpWindowBitsAndWalkerDecode()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            using var sw = new StreamWriter(ReportPath);
            int shown = 0;
            foreach (ReplayPacket rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) { continue; }
                if (shown++ >= 8) { break; }

                sw.WriteLine($"\n===== pkt idx {shown - 1} seq={rpkt.OriginalSeq} BunchStartBit={rpkt.BunchStartBit} BunchBits={rpkt.BunchBits} =====");
                DumpWindow(sw, rpkt);
            }
            sw.Flush();
            Assert.True(true);
        }

        /// <summary>Dump the raw window bits + walker decode for one packet (shared helper).</summary>
        internal static void DumpWindow(StreamWriter sw, ReplayPacket rpkt)
        {
            int winEnd = rpkt.BunchStartBit + rpkt.BunchBits;
            sw.WriteLine("raw window bits (bit index relative to BunchStartBit, groups of 8):");
            var bits = new char[Math.Min((int)rpkt.BunchBits, 192)];
            for (int i = 0; i < bits.Length; i++)
            {
                int b = (rpkt.BunchStartBit + i) >> 3;
                int bit = (rpkt.Raw[b] >> ((rpkt.BunchStartBit + i) & 7)) & 1;
                bits[i] = bit == 0 ? '0' : '1';
            }
            var s = new string(bits);
            for (int row = 0; row * 32 < s.Length; row++)
            {
                int lo = row * 32;
                string seg = s.Substring(lo, Math.Min(32, s.Length - lo));
                sw.WriteLine($"  [+{lo,3}] {seg}");
            }

            // Full-window hex: byte offset relative to BunchStartBit/8, for external decode.
            int winBytes = (winEnd + 7) / 8;
            var hex = new StringBuilder();
            for (int i = rpkt.BunchStartBit / 8; i < winBytes; i++)
                hex.Append(rpkt.Raw[i].ToString("x2"));
            sw.WriteLine($"  raw hex ({winBytes - rpkt.BunchStartBit / 8} bytes): {hex}");

            // Context hex: 16 bytes before the window start (packet header tail) + first
            // 16 window bytes, so offset hypotheses around BunchStartBit can be tested.
            int ctxStart = Math.Max(0, rpkt.BunchStartBit / 8 - 16);
            int ctxEnd = Math.Min(rpkt.Raw.Length, rpkt.BunchStartBit / 8 + 16);
            var ctx = new StringBuilder();
            for (int i = ctxStart; i < ctxEnd; i++)
                ctx.Append(rpkt.Raw[i].ToString("x2"));
            sw.WriteLine($"  context hex (byte {ctxStart}..{ctxEnd - 1}, '|' = BunchStartBit/8): {ctx}");

            sw.WriteLine("walker decode:");
            var chunks = BunchFramingWalker.FramePacket(rpkt);
            foreach (BunchChunk c in chunks)
                sw.WriteLine($"  ch={c.Channel,-4} seq={c.ChSeq,-4} rel={c.IsReliable} part={c.IsPartial} init={c.PartialInitial} final={c.PartialFinal} exports={c.HasExports} mustmap={c.HasMustMap} bdb={c.ContentBitCount} contentStart={c.ContentStartBit}");
        }

        /// <summary>
        /// Dump the ch3 anchor region identified by the T1 oracle. The C++ reference decode
        /// (replay_decoded.txt packet #22) shows the player-controller actor-open chain lives
        /// at fixture OriginalSeq=14287 (4 bunches: ch3 seq 954 ActorOpen / 955 PartialCont /
        /// 956 GUIDExport / 957 PartialCont). The client logged this same chain under PacketId
        /// 14289 in its trace — a +2 drift between the fixture's server OriginalSeq and the
        /// client's emulation-run PacketId (Correlated_NetGUID_Export_Schema.md §5). These are
        /// the fixture-seq values; the prior 14289/14290/14291 was off by +2.
        /// </summary>
        [Fact]
        public void DumpDesyncPacketsFromOracleProbe()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            using var sw = new StreamWriter(DesyncReportPath);
            foreach (ReplayPacket rpkt in replay!.Packets)
            {
                if (rpkt.OriginalSeq is 14287 or 14288 or 14289)
                {
                    sw.WriteLine($"\n===== pkt seq={rpkt.OriginalSeq} BunchStartBit={rpkt.BunchStartBit} BunchBits={rpkt.BunchBits} =====");
                    DumpWindow(sw, rpkt);
                }
            }
            sw.Flush();
            Assert.True(true);
        }
    }
}