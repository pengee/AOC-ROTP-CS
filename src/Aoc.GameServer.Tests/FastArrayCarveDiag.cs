using System.Text;
using System.Text.Json;
using Aoc.GameServer.Replay;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 5 item-5 carve (exploratory diag — never hard-fails on corpus specifics): joins the
    /// client's own FastArrayDeltaSerialize log events (Debugging/output/array_replication.json,
    /// the "Reading" headers = the client decoding an array delta, anchored by channel + ChSeq +
    /// packet) to the replay corpus via <see cref="BunchFramingWalker"/>, and dumps the anchored
    /// bunch contents — the candidate FastArray-delta payload regions.
    ///
    /// Output: Debugging/output/fastarray_carve.txt (+ the per-anchor content dumps under
    /// Debugging/output/fastarray_delta/). The fixture promotion into test Resources happens after
    /// the delta-header grammar is confirmed against these bytes (the item-5 ladder).
    /// </summary>
    public class FastArrayCarveDiag
    {
        private readonly ITestOutputHelper _output;

        public FastArrayCarveDiag(ITestOutputHelper output) { _output = output; }

        private static string RepoDir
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

        private sealed record Anchor(string PropType, int Ch, int ChSeq, int PacketId);

        [Fact]
        public void Carve_AnchoredArrayDeltaBunches()
        {
            string repo = RepoDir;
            string anchorsPath = Path.Combine(repo, "Debugging", "output", "array_replication.json");
            if (!File.Exists(anchorsPath))
            {
                _output.WriteLine("SKIP: array_replication.json not found");
                return;
            }

            var doc = JsonSerializer.Deserialize<List<JsonElement>>(File.ReadAllText(anchorsPath));
            var anchors = new List<Anchor>();
            var seen = new HashSet<(int, int)>();
            foreach (var e in doc!)
            {
                if (e.GetProperty("direction").GetString() != "Reading") continue;
                if (e.GetProperty("event_type").GetString() != "header") continue;
                var a = e.GetProperty("anchor");
                int ch = a.GetProperty("ch_index").GetInt32();
                int seq = a.GetProperty("ch_seq").GetInt32();
                if (!seen.Add((ch, seq))) continue;
                anchors.Add(new Anchor(e.GetProperty("property_type").GetString() ?? "?", ch, seq,
                    a.GetProperty("packet_id").GetInt32()));
            }

            ReplayData? replay = ReplayData.TryLoad(Path.Combine(repo, "src", "Aoc.GameServer.Tests", "Resources", "replay_data.bin"));
            Assert.NotNull(replay);

            // (ch, chseq) -> bunch content (the S→C channel sequences are unique per channel)
            var index = new Dictionary<(int, int), (ReplayPacket Pkt, BunchChunk Chunk)>();
            foreach (var pkt in replay!.Packets)
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                    index.TryAdd((chunk.Channel, chunk.ChSeq), (pkt, chunk));

            var sb = new StringBuilder();
            sb.AppendLine("=== FastArray delta carve (item 5, 2026-09-24) ===");
            sb.AppendLine($"anchors (Reading, deduped by ch+seq): {anchors.Count}");
            string outDir = Path.Combine(repo, "Debugging", "output", "fastarray_delta");
            Directory.CreateDirectory(outDir);

            int joined = 0;
            var byType = new SortedDictionary<string, List<string>>();
            foreach (Anchor a in anchors)
            {
                if (!index.TryGetValue((a.Ch, a.ChSeq), out var hit)) continue;
                joined++;
                var (pkt, chunk) = hit;
                int bits = chunk.ContentBitCount;
                var bytes = new byte[(bits + 7) / 8];
                for (int i = 0; i < bits; i++)
                {
                    int abs = chunk.ContentStartBit + i;
                    bytes[i >> 3] |= (byte)(((pkt.Raw[abs >> 3] >> (abs & 7)) & 1) << (i & 7));
                }
                string line = $"{a.PropType} ch={a.Ch} seq={a.ChSeq} pkt={a.PacketId} rel={chunk.IsReliable} open={chunk.IsOpen} bits={bits} hex={Convert.ToHexString(bytes)}";
                if (!byType.TryGetValue(a.PropType, out var list)) byType[a.PropType] = list = new List<string>();
                list.Add(line);
                File.WriteAllBytes(Path.Combine(outDir, $"{a.PropType}_ch{a.Ch}_seq{a.ChSeq}.bin"), bytes);
            }

            sb.AppendLine($"joined to corpus bunches: {joined}/{anchors.Count}");
            sb.AppendLine();
            foreach ((string type, var lines) in byType)
            {
                sb.AppendLine($"── {type}: {lines.Count} bunch(es) ──");
                foreach (string l in lines.Take(3)) sb.AppendLine("  " + l);
                if (lines.Count > 3) sb.AppendLine($"  … +{lines.Count - 3} more (files in fastarray_delta/)");
            }

            string outPath = Path.Combine(repo, "Debugging", "output", "fastarray_carve.txt");
            File.WriteAllText(outPath, sb.ToString());
            _output.WriteLine($"joined {joined}/{anchors.Count}; types: {byType.Count}; → {outPath}");
        }

        /// <summary>
        /// Targeted re-carve: the single-fragment index above loses multi-fragment (partial)
        /// bunches, so the late-session nc=9 anchors with KNOWN element IDs (the client's
        /// "Changed. ID" log lines in array_delta_events.json) were missing. This pass runs the
        /// full <see cref="PartialReassembler"/> over every channel and dumps the completed
        /// regions whose (channel, opening-or-final ChSeq) falls on a target anchor.
        /// </summary>
        [Fact]
        public void Carve_TargetAnchors_Reassembled()
        {
            string repo = RepoDir;
            int[] targetChannels = { 125, 114, 121, 242 };
            int[] targetSeqs = { 15042, 15045, 15047, 955 };
            var targets = new HashSet<(int ch, int seq)>();
            foreach (int ch in targetChannels)
                foreach (int seq in targetSeqs)
                    targets.Add((ch, seq));

            ReplayData? replay = ReplayData.TryLoad(Path.Combine(repo, "src", "Aoc.GameServer.Tests", "Resources", "replay_data.bin"));
            Assert.NotNull(replay);

            var regions = new List<CompletedRegion>();
            var reasm = new PartialReassembler(
                r => regions.Add(r),
                filterNonActorChannels: false);
            foreach (var pkt in replay!.Packets)
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                    reasm.Feed(chunk, pkt.Raw);

            string outDir = Path.Combine(repo, "Debugging", "output", "fastarray_delta");
            Directory.CreateDirectory(outDir);
            var lines = new List<string>();
            foreach (CompletedRegion r in regions)
            {
                // match on the opening seq, or the seqs the chain consumed (final seq = opening + fragments - 1)
                bool hit = false;
                foreach (int seq in targetSeqs)
                    if (r.Channel is 125 or 114 or 121 or 242 && r.ChSeq <= seq && seq - r.ChSeq < 8)
                        hit = true;
                if (!hit) continue;
                string name = $"REASM_ch{r.Channel}_open{r.ChSeq}_bits{r.ContentBits}.bin";
                File.WriteAllBytes(Path.Combine(outDir, name), r.Content);
                lines.Add($"{name}: ch={r.Channel} openSeq={r.ChSeq} bits={r.ContentBits} exportBits={r.ExportBits}");
            }

            // probe: what chunks/regions exist for the target channels in the late-session window?
            var probe = new List<string>();
            foreach (CompletedRegion r in regions)
                if (r.Channel is 125 or 114 or 121)
                    probe.Add($"region ch={r.Channel} openSeq={r.ChSeq} bits={r.ContentBits}");
            foreach (var pkt in replay!.Packets)
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                    if (chunk.Channel is 125 or 114 or 121)
                        probe.Add($"chunk ch={chunk.Channel} seq={chunk.ChSeq} seqOrig={pkt.OriginalSeq} bits={chunk.ContentBitCount} partial={chunk.IsPartial} final={chunk.PartialFinal} rel={chunk.IsReliable}");
            File.WriteAllLines(Path.Combine(repo, "Debugging", "output", "fastarray_late_probe.txt"), probe);
            _output.WriteLine($"regions total: {regions.Count}; target hits: {lines.Count}; probe lines: {probe.Count}");
            foreach (string l in lines) _output.WriteLine("  " + l);
        }
    }
}
