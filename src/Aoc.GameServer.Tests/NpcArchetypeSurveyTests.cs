using System.Text;
using Aoc.GameServer.Replay;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// B7 (2026-08-16): archetype survey of ALL actor-open channels in replay_data.bin.
    /// Extracts every region with exports preserved, reads the SNA triple
    /// {actor, archetype, level} at [ExportBits..], and dumps a per-channel table for
    /// clustering by archetype (the seed for an NPC spawn topology — M5's "spawn ONE NPC").
    /// Channels whose export parse failed (ExportBits==0 on a HasExports chunk) are flagged.
    /// Output: Debugging/output/actor_archetype_survey.tsv
    /// </summary>
    public class NpcArchetypeSurveyTests
    {
        private readonly ITestOutputHelper _output;
        public NpcArchetypeSurveyTests(ITestOutputHelper output) => _output = output;

        private static string OutputDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.Combine(Path.GetTempPath(), "npc-survey");
            }
        }

        private sealed record Row(int Channel, int Bits, int ExportBits, ulong Actor, uint Srv, uint Rnd, ulong Archetype, ulong Level);

        [Fact]
        public void DumpSurvey()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var rows = new List<Row>();
            RegionContent = new Dictionary<int, byte[]>();
            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: false, preserveExports: true);
            void OnRegion(CompletedRegion region)
            {
                if (!RegionContent.ContainsKey(region.Channel)) RegionContent[region.Channel] = region.Content;
                int s = region.ExportBits;
                if (s + 384 > region.ContentBits) return;
                rows.Add(new Row(region.Channel, region.ContentBits, region.ExportBits,
                    ReadBits(region.Content, s, 64),
                    (uint)ReadBits(region.Content, s + 64, 32),
                    (uint)ReadBits(region.Content, s + 96, 32),
                    ReadBits(region.Content, s + 128, 64),
                    ReadBits(region.Content, s + 256, 64)));
            }

            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            // keep the FIRST region per channel (the ActorOpen)
            var first = new Dictionary<int, Row>();
            foreach (var r in rows)
                if (!first.ContainsKey(r.Channel)) first[r.Channel] = r;

            var sb = new StringBuilder();
            sb.AppendLine("channel\tbits\texportBits\tactor\tsrv\trnd\tarchetype\tlevel");
            foreach (var r in first.Values.OrderBy(r => r.Channel))
                sb.AppendLine($"{r.Channel}\t{r.Bits}\t{r.ExportBits}\t0x{r.Actor:X16}\t0x{r.Srv:X}\t0x{r.Rnd:X8}\t0x{r.Archetype:X16}\t0x{r.Level:X16}");

            string path = Path.Combine(OutputDir, "actor_archetype_survey.tsv");
            File.WriteAllText(path, sb.ToString());

            // archetype clusters
            var clusters = first.Values.GroupBy(r => r.Archetype).OrderByDescending(g => g.Count()).ToList();
            var clusterSummary = string.Join("\n", clusters.Take(12).Select(g =>
                $"arch 0x{g.Key:X16} x{g.Count()}: ch[{string.Join(",", g.Select(r => r.Channel).OrderBy(c => c))}]"));
            File.WriteAllText(Path.Combine(OutputDir, "actor_archetype_clusters.txt"), clusterSummary + "\n");
            _output.WriteLine($"regions={rows.Count} channels={first.Count} archetypes={clusters.Count}");
            _output.WriteLine(clusterSummary);
            Assert.True(first.Count > 50, $"expected most actor channels, got {first.Count}");
        }

        internal Dictionary<int, byte[]> RegionContent { get; private set; } = new();

        internal string Head48(int channel)
        {
            if (!RegionContent.TryGetValue(channel, out byte[]? c) || c is null) return "-";
            var sb2 = new StringBuilder();
            for (int i = 0; i < 48; i++)
                sb2.Append((c[i >> 3] >> (i & 7)) & 1);
            return sb2.ToString();
        }

        [Fact]
        public void DumpRegionHeads()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);
            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: false, preserveExports: true);
            void OnRegion(CompletedRegion region)
            {
                if (!RegionContent.ContainsKey(region.Channel)) RegionContent[region.Channel] = region.Content;
            }
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();
            var sb = new StringBuilder();
            foreach (int ch in new[] { 4, 9, 19, 24, 147 })
                sb.AppendLine($"ch{ch}: {Head48(ch)}");
            string path = Path.Combine(OutputDir, "npc_region_heads.txt");
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine(sb.ToString());
        }

        private static ulong ReadBits(byte[] d, int pos, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++)
                if ((d[(pos + i) >> 3] >> ((pos + i) & 7) & 1) != 0) v |= 1UL << i;
            return v;
        }
    }
}
