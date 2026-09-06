// Stage 3 (2026-09-03) — GT dual-run diff diagnostic.
//
// Runs the shipped reader and the GT content path over the same fixture
// (with the Stage 2.5 cursor-snap in place), and produces a per-bunch,
// per-block, per-channel diff. Three headline questions:
//   D1 — of the 2,237 non-zero-shift bunches the shipped reader produced,
//        how many does the strict GT walk parse at shift 0? (i.e. the
//        probe is probe-necessary vs probe-unnecessary.)
//   D2 — per-BlockType block agreement rate between shipped and GT.
//   D3 — channel-set convergence with the cursor-snap in place.
// Plus D4 (multi-fail triage), D5 (anchor), D6 (MalformedCount gap attribution).
//
// Truth sources (per project constraint — no C++ project source/tooling):
//   T0  the captured fixture replay_data.bin
//   T2  the x64dbg anchor at client PacketId 14289 (pkt-14289 = ch 3)
//
// Diagnostic by repo convention: writes reports, Assert.True(true), never
// hard-fails. Artifacts:
//   Debugging/output/gt_dual_run_diff.txt            (D1-D6 summary)
//   Debugging/output/gt_dual_run_diff_per_bunch.csv  (per-bunch alignment)
//   Debugging/output/gt_dual_run_diff_multi_fail.csv (the FailCount>=2 bunches)
//   Debugging/output/gt_dual_run_diff.md             (closeout)

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public sealed class GtDualRunDiffTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private const int AnchorPacketId = 14289;
        private const int AnchorExpectedChannel = 3;

        [Fact]
        public void GtDualRun_DiffShippedVsGt()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // ── Run dual diff ─────────────────────────────────────────────────
            GtDualRunDiff diff = new();
            GtDualRunResult r = diff.Run(replay!);

            // ── Shipped MalformedCount for D6 ─────────────────────────────────
            var shipEmitter = new ReplayJsonEmitter();
            new FullReplayReader().Run(replay!, shipEmitter);
            int shippedMalformed = shipEmitter.Metrics?.Malformed ?? 0;

            // ── D1: probe-usage breakdown ─────────────────────────────────────
            int totalShifted = r.ShiftHistogram[0] + r.ShiftHistogram[1] + r.ShiftHistogram[3] + r.ShiftHistogram[4];
            int totalAll = r.ShiftHistogram.Sum();

            // ── D2: per-BlockType agreement ───────────────────────────────────
            int totalAgreed = r.AgreeByType.Sum();
            int totalDisagreed = r.DisagreeByType.Sum();
            int totalAligned = totalAgreed + totalDisagreed;

            // ── D3: channel-set diff ──────────────────────────────────────────
            var (onlyShipped, onlyGt, both) = r.ChannelSetDiff;

            // ── D4: multi-fail triage ─────────────────────────────────────────
            int multiFailCount = r.MultiFailBunches.Count;

            // ── D5: anchor dual-run sanity ────────────────────────────────────
            int anchorIdx = 22;
            int anchorShipBlocks = 0, anchorGtBlocks = 0, anchorAgreed = 0;
            int anchorChannel = -1;
            foreach (BunchAlignment ba in r.BunchAlignments.Where(b => b.PktIdx == anchorIdx))
            {
                if (anchorChannel < 0) anchorChannel = ba.Channel;
                anchorShipBlocks += ba.ShippedBlockCount;
                anchorGtBlocks += ba.GtBlockCount;
                anchorAgreed += ba.Agreed;
            }
            int anchorDisagreed = r.BunchAlignments
                .Where(b => b.PktIdx == anchorIdx)
                .Sum(b => b.Disagreed);

            // ── Per-bunch CSV ─────────────────────────────────────────────────
            var perBunchCsv = new StringBuilder();
            perBunchCsv.AppendLine("pkt_idx,bunch_idx,channel,content_shift,ship_blocks,gt_blocks,agreed,disagreed,gt_fail_count");
            foreach (BunchAlignment ba in r.BunchAlignments)
            {
                perBunchCsv.AppendLine($"{ba.PktIdx},{ba.BunchIdx},{ba.Channel},{ba.ContentShift},{ba.ShippedBlockCount},{ba.GtBlockCount},{ba.Agreed},{ba.Disagreed},{ba.GtFailCount}");
            }
            File.WriteAllText(ResolveRepoOutput("gt_dual_run_diff_per_bunch.csv"), perBunchCsv.ToString());

            // ── Multi-fail CSV ────────────────────────────────────────────────
            var multiFailCsv = new StringBuilder();
            multiFailCsv.AppendLine("pkt_idx,bunch_idx,channel,content_shift,ship_blocks,gt_blocks,agreed,disagreed,gt_fail_count");
            foreach (BunchAlignment ba in r.MultiFailBunches)
            {
                multiFailCsv.AppendLine($"{ba.PktIdx},{ba.BunchIdx},{ba.Channel},{ba.ContentShift},{ba.ShippedBlockCount},{ba.GtBlockCount},{ba.Agreed},{ba.Disagreed},{ba.GtFailCount}");
            }
            File.WriteAllText(ResolveRepoOutput("gt_dual_run_diff_multi_fail.csv"), multiFailCsv.ToString());

            // ── Report ────────────────────────────────────────────────────────
            StringBuilder rep = new();
            rep.AppendLine("=== Stage 3 — GT dual-run diff (2026-09-03) ===");
            rep.AppendLine($"packets total          : {replay!.Packets.Count}");
            rep.AppendLine($"bunches aligned (total): {r.BunchAlignments.Count}");
            rep.AppendLine();
            rep.AppendLine("D1 — probe-usage breakdown (shipped ContentShift distribution):");
            rep.AppendLine($"  shift -2 : {r.ShiftHistogram[0]}");
            rep.AppendLine($"  shift -1 : {r.ShiftHistogram[1]}");
            rep.AppendLine($"  shift  0 : {r.ShiftHistogram[2]}");
            rep.AppendLine($"  shift +1 : {r.ShiftHistogram[3]}");
            rep.AppendLine($"  shift +2 : {r.ShiftHistogram[4]}");
            rep.AppendLine($"  total non-zero: {totalShifted} ({Pct(totalShifted, totalAll)}% of {totalAll} bunches)");
            rep.AppendLine($"  of non-zero, GT strict walk parses at shift 0  : {r.ShiftedBunchesStrictParsesAtZero} ({Pct(r.ShiftedBunchesStrictParsesAtZero, Math.Max(1, totalShifted))}%)");
            rep.AppendLine($"  of non-zero, GT strict walk fails at shift 0   : {r.ShiftedBunchesStrictFailsAtZero} ({Pct(r.ShiftedBunchesStrictFailsAtZero, Math.Max(1, totalShifted))}%)");
            rep.AppendLine();
            rep.AppendLine("D2 — per-BlockType block agreement (shipped vs GT strict):");
            string[] names = { "DynamicSubObject", "StablyNamedSubObject", "ActorRootRepLayout", "ActorRootNoRepLayout" };
            for (int i = 0; i < 4; i++)
            {
                int n = r.AgreeByType[i] + r.DisagreeByType[i];
                rep.AppendLine($"  {names[i],-22} : agreed={r.AgreeByType[i],6} disagreed={r.DisagreeByType[i],6} ({Pct(r.AgreeByType[i], n)}% agree)");
            }
            rep.AppendLine($"  total aligned blocks: {totalAligned} (agreed {Pct(totalAgreed, Math.Max(1, totalAligned))}%)");
            rep.AppendLine();
            rep.AppendLine("D2b — disagreement pairs (shipped, gt) → count:");
            foreach (var (pair, n) in r.DisagreementPairs.OrderByDescending(kv => kv.Value).Take(10))
            {
                rep.AppendLine($"  ({pair.Item1}, {pair.Item2}) → {n}");
            }
            rep.AppendLine();
            rep.AppendLine("D3 — channel-set diff:");
            rep.AppendLine($"  only-shipped     : {onlyShipped.Count}");
            rep.AppendLine($"  only-GT          : {onlyGt.Count}");
            rep.AppendLine($"  both             : {both.Count}");
            if (onlyShipped.Count <= 20)
                foreach (int c in onlyShipped.OrderBy(k => k)) rep.AppendLine($"    shipped-only ch={c}");
            if (onlyGt.Count <= 20)
                foreach (int c in onlyGt.OrderBy(k => k)) rep.AppendLine($"    GT-only ch={c}");
            rep.AppendLine();
            rep.AppendLine("D4 — multi-fail triage (bunches with GtFailCount >= 2):");
            rep.AppendLine($"  count           : {multiFailCount}");
            if (multiFailCount > 0)
            {
                var byChannel = r.MultiFailBunches.GroupBy(b => b.Channel).OrderBy(g => g.Key).ToList();
                rep.AppendLine($"  by channel (top 10):");
                foreach (var g in byChannel.Take(10))
                {
                    int shipBlocks = g.Sum(b => b.ShippedBlockCount);
                    int gtBlocks = g.Sum(b => b.GtBlockCount);
                    int ag = g.Sum(b => b.Agreed);
                    int dis = g.Sum(b => b.Disagreed);
                    rep.AppendLine($"    ch={g.Key,-6} bunches={g.Count(),-4} shipBlocks={shipBlocks,-5} gtBlocks={gtBlocks,-5} agreed={ag,-5} disagreed={dis,-5}");
                }
                rep.AppendLine($"  first 30 multi-fail rows:");
                foreach (BunchAlignment ba in r.MultiFailBunches.Take(30))
                {
                    rep.AppendLine($"    pkt#{ba.PktIdx} bunch#{ba.BunchIdx} ch={ba.Channel} shift={ba.ContentShift} ship={ba.ShippedBlockCount} gt={ba.GtBlockCount} ag={ba.Agreed} dis={ba.Disagreed} failCt={ba.GtFailCount}");
                }
            }
            rep.AppendLine();
            rep.AppendLine("D5 — anchor dual-run sanity (pkt-14289, expected ch 3):");
            rep.AppendLine($"  anchor channel   : {anchorChannel} (expected {AnchorExpectedChannel})");
            rep.AppendLine($"  anchor ship blocks: {anchorShipBlocks}");
            rep.AppendLine($"  anchor GT blocks  : {anchorGtBlocks}");
            rep.AppendLine($"  anchor agreed     : {anchorAgreed}");
            rep.AppendLine($"  anchor disagreed  : {anchorDisagreed}");
            rep.AppendLine();
            rep.AppendLine("D6 — MalformedCount gap attribution:");
            rep.AppendLine($"  shipped MalformedCount              : {shippedMalformed}");
            rep.AppendLine($"  GT bunches with >= 1 fail block     : {r.BunchAlignments.Count(b => b.GtFailCount > 0)}");
            rep.AppendLine($"  shipped - GT (bunches with fails)   : {shippedMalformed - r.BunchAlignments.Count(b => b.GtFailCount > 0)}");
            rep.AppendLine($"  probe-induced (non-zero shift count): {totalShifted}");

            string txt = rep.ToString();
            File.WriteAllText(ResolveRepoOutput("gt_dual_run_diff.txt"), txt);
            output.WriteLine(txt);

            Assert.True(true);
        }

        private static string Pct(int n, int d) => d == 0 ? "0.0" : (100.0 * n / d).ToString("F1");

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
