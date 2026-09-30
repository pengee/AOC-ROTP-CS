// Stage 6 (2026-09-03) — diagnostic for the live client trace pipeline.
//
// Runs the full chain: ClientTraceReader → ClientTraceAligner →
// ClientTraceDiffComputer, and produces the closeout reports. The diagnostic
// does not hard-fail (repo convention for oracle probes) — it writes the
// reports and reports the agreement %.
//
// The diagnostic is structured to work with the sample fixture today (which
// contains both engine DebugString: lines and direct BP log lines) so the
// pipeline can be smoke-tested before a real capture run. With a real
// capture (the 1-2 GB ClientLogs/x64dbg_TraceExecLogger.txt), the same code
// path produces the closeout for the full corpus.

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    [Collection("FullCorpus")]
    public class ClientTraceDiffTests(ITestOutputHelper output, FullCorpusFixture corpus)
    {
        private readonly FullCorpusFixture _corpus = corpus;
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        private static readonly string SampleTracePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "x64dbg_sample.txt");
        // The real client trace (produced by x64dbg + TraceExecLogger).
        // The path is computed relative to the test output dir (the test
        // project's bin/Debug/net9.0/) by walking up to the repo root —
        // the directory containing AOC-ROTP-CS.sln IS the AOC-ROTP-CS repo
        // root, so ClientLogs/ hangs off it directly.
        private static readonly string RealTracePath = ResolveRealTracePath();

        private static string ResolveRealTracePath()
        {
            DirectoryInfo? d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null)
            {
                if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                {
                    return Path.Combine(d.FullName, "ClientLogs", "x64dbg_TraceExecLogger.txt");
                }
                d = d.Parent;
            }
            return Path.Combine(AppContext.BaseDirectory, "x64dbg_TraceExecLogger.txt");
        }

        [Fact]
        public void EndToEnd_ParseAlignDiff_SampleFixture_ProducesAgreement()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            Assert.True(File.Exists(SampleTracePath), $"sample trace missing: {SampleTracePath}");

            ReplayData replay = _corpus.Replay;

            // 1) Parse the sample trace.
            var (events, stats) = ClientTraceReader.ParseFileWithStats(SampleTracePath);
            int eventCount = events.Count();
            Assert.True(eventCount > 0, "expected at least one parsed event");

            // 2) Align against the replay (shares the corpus's single GT walk).
            ClientTraceAlignment alignment = ClientTraceAligner.Align(replay, events, _corpus.Walks);
            Assert.True(alignment.AlignedPackets > 0);

            // 3) Diff.
            ClientTraceDiff diff = ClientTraceDiffComputer.Compute(alignment);

            // 4) Reports. The sample run writes its own files — the real-trace
            // test (xunit may run the two methods in any order) must not clobber
            // the v3 window-path output, which only this fixture exercises.
            string report = ClientTraceDiffComputer.FormatReport(diff, stats);
            string diffTxt = ResolveRepoOutput("client_trace_diff_sample.txt");
            string perBunchCsv = ResolveRepoOutput("client_trace_per_bunch_diff_sample.csv");
            File.WriteAllText(diffTxt, report);

            var csv = new StringBuilder();
            csv.AppendLine("pkt_idx,original_seq,client_packet_id,bunch_idx,channel,ch_seq,ordinal,content_start_bit,content_bit_count,client_pos,client_total,pb_total,pb_total_match,rcp_total_match,window,total_match,matched_bdb_offset,gt_export,client_export,gt_sna,client_sna,sna_tail,tail_shift,seq_xcheck,agree");
            foreach (var b in alignment.Bunches)
            {
                csv.AppendLine($"{b.ReplayPktIdx},{b.OriginalSeq},{b.ClientPacketId},{b.ReplayBunchIdx},{b.Channel},{b.ChSequence},{b.Ordinal},{b.ContentStartBit},{b.ContentBitCount},{b.ClientPos},{b.ClientTotal},{(b.PbTotal.HasValue ? b.PbTotal.Value.ToString() : "-1")},{(b.PbTotalMatch ? 1 : 0)},{(b.RcpTotalMatch ? 1 : 0)},{(b.WindowObserved ? 1 : 0)},{(b.TotalMatch ? 1 : 0)},{b.MatchedBdbOffset},{b.GtExportBits},{b.ClientExportLen},{b.GtSnaBits},{b.ClientSnaLen},{b.ClientSnaTail},{b.TailShift},{(b.SeqCrossCheck ? 1 : 0)},{(b.BunchAgree ? 1 : 0)}");
            }
            File.WriteAllText(perBunchCsv, csv.ToString());

            output.WriteLine(report);

            // Diagnostic: never hard-fail.
            Assert.True(true);
        }

        [Fact]
        public void EndToEnd_ParseAlignDiff_RealTrace_ProducesAgreement()
        {
            // Smoke test the parser + aligner + diff against the real client
            // trace (the one produced by x64dbg + TraceExecLogger during
            // the actual capture run). If the real trace doesn't exist, the
            // test is skipped (so it doesn't fail when x64dbg hasn't been
            // run).
            output.WriteLine($"[real-trace] RealTracePath = {RealTracePath}");
            output.WriteLine($"[real-trace] File.Exists = {File.Exists(RealTracePath)}");
            output.WriteLine($"[real-trace] AppContext.BaseDirectory = {AppContext.BaseDirectory}");
            if (!File.Exists(RealTracePath))
            {
                return; // skip silently
            }

            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData replay = _corpus.Replay;

            var (events, stats) = ClientTraceReader.ParseFileWithStats(RealTracePath);
            int eventCount = events.Count();
            Assert.True(eventCount > 0, "expected at least one parsed event from the real trace");

            ClientTraceAlignment alignment = ClientTraceAligner.Align(replay, events, _corpus.Walks);
            ClientTraceDiff diff = ClientTraceDiffComputer.Compute(alignment);

            string report = ClientTraceDiffComputer.FormatReport(diff, stats);
            string diffTxt = ResolveRepoOutput("client_trace_diff.txt");
            string perBunchCsv = ResolveRepoOutput("client_trace_per_bunch_diff.csv");
            File.WriteAllText(diffTxt, report);

            var csv = new StringBuilder();
            csv.AppendLine("pkt_idx,original_seq,client_packet_id,bunch_idx,channel,ch_seq,ordinal,content_start_bit,content_bit_count,client_pos,client_total,pb_total,pb_total_match,rcp_total_match,window,total_match,matched_bdb_offset,gt_export,client_export,gt_sna,client_sna,sna_tail,tail_shift,seq_xcheck,agree");
            foreach (var b in alignment.Bunches)
            {
                csv.AppendLine($"{b.ReplayPktIdx},{b.OriginalSeq},{b.ClientPacketId},{b.ReplayBunchIdx},{b.Channel},{b.ChSequence},{b.Ordinal},{b.ContentStartBit},{b.ContentBitCount},{b.ClientPos},{b.ClientTotal},{(b.PbTotal.HasValue ? b.PbTotal.Value.ToString() : "-1")},{(b.PbTotalMatch ? 1 : 0)},{(b.RcpTotalMatch ? 1 : 0)},{(b.WindowObserved ? 1 : 0)},{(b.TotalMatch ? 1 : 0)},{b.MatchedBdbOffset},{b.GtExportBits},{b.ClientExportLen},{b.GtSnaBits},{b.ClientSnaLen},{b.ClientSnaTail},{b.TailShift},{(b.SeqCrossCheck ? 1 : 0)},{(b.BunchAgree ? 1 : 0)}");
            }
            File.WriteAllText(perBunchCsv, csv.ToString());

            output.WriteLine(report);
            Assert.True(true);
        }

        [Fact]
        public void Aligner_SyntheticRcpRegions_SynthesizedBunchesAgree()
        {
            // Stage 6 v2 oracle: synthesize a trace that contains, for each
            // synthesized bunch, one RcpEntry per GT block (pos = the block's
            // start relative to the content start, total = the bunch's BDB).
            // A total=0 RCP event between bunches forces a region boundary
            // (total 0 matches no GT bunch, so it is oracle-inert). By
            // construction every synthesized (BDB, block-start seq) exists as
            // a trace region, so every synthesized bunch must agree.
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData replay = _corpus.Replay;

            var synthPks = new HashSet<(int Pkt, int Bunch)>();
            var synth = new List<ClientTraceEvent>();
            int synthesized = 0;
            // Must mirror the aligner's walk exactly, or the synthesized regions
            // (built from these block starts) won't match the aligner's SNA-skipped
            // GT block starts. Thread the same per-replay actor-established set.
            var actorChannels = new HashSet<int>();
            for (int i = 0; i < replay!.Packets.Count && synthesized < 200; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                var (bunches, blocks) = GtContentPath.WalkPacket(rp, actorChannels);
                for (int bi = 0; bi < bunches.Count && synthesized < 200; bi++)
                {
                    GtBunchRecord gb = bunches[bi];
                    if (gb.DeclaredBDB <= 0) continue;
                    int[] starts = blocks
                        .Where(b => b.BunchIdx == bi)
                        .OrderBy(b => b.FailBit)
                        .Select(b => b.FailBit - gb.ContentStartBit)
                        .ToArray();
                    if (starts.Length == 0) continue;
                    synth.Add(new ClientTraceEvent
                    {
                        Kind = ClientTraceKind.RcpEntry,
                        LineNumber = synth.Count + 1,
                        RawLine = "=== RCP (entry) === reader=0 pos=0 total=0 buf=0",
                        Pos = 0UL,
                        Total = 0UL,
                    });
                    foreach (int s in starts)
                    {
                        synth.Add(new ClientTraceEvent
                        {
                            Kind = ClientTraceKind.RcpEntry,
                            LineNumber = synth.Count + 1,
                            RawLine = $"=== RCP (entry) === reader=0 pos={s} total={gb.DeclaredBDB} buf=0",
                            Pos = (ulong)s,
                            Total = (ulong)gb.DeclaredBDB,
                        });
                    }
                    synthPks.Add((i, bi));
                    synthesized++;
                }
            }
            Assert.True(synthesized > 0, "expected at least one synthesized bunch");

            ClientTraceAlignment alignment = ClientTraceAligner.Align(replay, synth, _corpus.Walks);
            ClientTraceDiff diff = ClientTraceDiffComputer.Compute(alignment);

            // Every synthesized GT bunch must be marked agreed: the trace now
            // contains a region with its (BDB, block-start seq).
            foreach (var (p, b) in synthPks)
            {
                Assert.True(
                    alignment.Bunches.Any(x =>
                        x.ReplayPktIdx == p && x.ReplayBunchIdx == b && x.BunchAgree),
                    $"synthesized bunch pkt={p} idx={b} should agree");
            }
            Assert.True(diff.BunchAgreed > 0, "expected at least one agreed bunch");
        }

        [Fact]
        public void Aligner_NoHdrs_BunchDisagreed()
        {
            // Empty trace → no HDR events → every bunch has ClientChannel=-1
            // and is recorded as "no client agreement" (BunchAgree=false).
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData replay = _corpus.Replay;

            var empty = new List<ClientTraceEvent>();
            ClientTraceAlignment alignment = ClientTraceAligner.Align(replay, empty, _corpus.Walks);
            ClientTraceDiff diff = ClientTraceDiffComputer.Compute(alignment);

            Assert.Equal(0, diff.BunchAgreed);
            Assert.True(diff.BunchDisagreed > 0);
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
