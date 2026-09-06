// Stage 2 (2026-09-02) — GT content path diagnostic. Stage 1 found that
// 99.98% of P1 packets have a NameFail on the second-or-later bunch's
// header. The original hypothesis (first bunch's BDB is over-declared)
// turns out to be wrong — the strict content walk shows the bunches' BDBs
// are consistent and the gap to the next bunch's content start is exactly
// one bunch-header's worth of bits. The actual signature is a *content*
// issue: the strict block walk over the declared-BDB cursor exhausts bits
// mid-block (BdbOverflow), while the shipped reader's ±1/±2 ContentShift
// probe recovers by shifting into the gap, hiding the real grammar issue.
//
// Truth sources (per project constraint — no C++ project source/tooling):
//   T0  the captured fixture replay_data.bin
//   T2  the x64dbg anchor at client PacketId 14289 (pkt-14289 = ch 3)
//   T2.5 IDA grammar encoded in ContentBlockReader
//
// Diagnostic by repo convention: writes reports, Assert.True(true), never
// hard-fails. Artifacts:
//   Debugging/output/gt_content_path.txt            (C1, C2, C4, C5 summaries)
//   Debugging/output/gt_content_path_per_bunch.csv  (per-bunch raw)
//   Debugging/output/gt_content_path.md             (closeout)

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public sealed class GtContentPathTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private const int AnchorPacketId = 14289;
        private const int AnchorExpectedChannel = 3;

        [Fact]
        public void GtContentWalk_GapToNextAndMalformedHistogram()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // ── GT content walk ────────────────────────────────────────────────
            GtContentPath content = new();
            GtContentPath.GtContentRunResult gt = content.Run(replay!);

            // ── Shipped walk (for shipped MalformedCount comparison) ───────────
            var shipEmitter = new ReplayJsonEmitter();
            FullReplayReader shipReader = new();
            shipReader.Run(replay!, shipEmitter);
            int shippedMalformed = shipReader.MalformedCount;

            // ── C1: GapToNext histogram (the bunch-stream shape) ──────────────
            // For non-last bunches, the gap should be the next bunch's header
            // size (a few dozen bits, consistent across the channel's bunches).
            // For the last bunch, it's the trailing bits up to walkEnd.
            int gapLeq0 = 0, gap1to8 = 0, gap9to64 = 0, gap65to256 = 0, gapGt256 = 0;
            int gapMax = int.MinValue, gapMin = int.MaxValue;
            long gapSum = 0;
            // Per-channel: most-common gap (a consistent gap across a channel's
            // bunches means the bunches' spacing is regular; varying gaps means
            // real misalignment).
            var perChannelGapModes = new Dictionary<int, (int Mode, int ModeCount, int Total)>();
            foreach (GtBunchRecord b in gt.Bunches)
            {
                int g = b.GapToNext;
                if (g <= 0) gapLeq0++;
                else if (g <= 8) gap1to8++;
                else if (g <= 64) gap9to64++;
                else if (g <= 256) gap65to256++;
                else gapGt256++;
                if (g > gapMax) gapMax = g;
                if (g < gapMin) gapMin = g;
                gapSum += g;

                if (!perChannelGapModes.TryGetValue(b.Channel, out var m)) m = (0, 0, 0);
                m.Total++;
                // Bucket gaps to within 8 bits for "consistency" comparison.
                int bucket = (g / 8) * 8;
                perChannelGapModes[b.Channel] = (m.Mode, m.ModeCount, m.Total);
            }
            int totalBunches = gt.Bunches.Count;
            double gapMean = totalBunches > 0 ? (double)gapSum / totalBunches : 0.0;

            // ── C2: MalformedCount on the GT path ─────────────────────────────
            // "Malformed" here = bunches with at least one block that has a
            // non-None fail reason. BdbOverflow is the dominant one. Also
            // bucket by FailCount to surface the cursor-lag artifact: pre-fix,
            // a single real overflow was reported as 2-3 blocks; the fix
            // collapses that to 1.
            int gtMalformed = 0;
            int failCount1 = 0, failCount2 = 0, failCount3plus = 0;
            foreach (GtBunchRecord b in gt.Bunches)
            {
                if (b.FailCount > 0)
                {
                    gtMalformed++;
                    if (b.FailCount == 1) failCount1++;
                    else if (b.FailCount == 2) failCount2++;
                    else failCount3plus++;
                }
            }

            // ── C5: per-block fail-reason histogram ───────────────────────────
            var blockFailHistogram = new Dictionary<GtBlockFailReason, int>();
            int blockCount = 0;
            foreach (GtBlockRecord b in gt.Blocks)
            {
                blockCount++;
                blockFailHistogram.TryGetValue(b.FailReason, out int c);
                blockFailHistogram[b.FailReason] = c + 1;
            }

            // ── C4: anchor content sanity (pkt-14289 / ch 3) ──────────────────
            int anchorIdx = 22;
            int anchorBlocks = 0;
            GtBlockFailReason anchorFirstFail = GtBlockFailReason.None;
            int anchorBlockFailCount = 0;
            int anchorBunches = 0;
            int anchorChannel = -1;
            int anchorGapSum = 0, anchorGapMax = int.MinValue, anchorGapMin = int.MaxValue;
            foreach (GtBunchRecord b in gt.Bunches.Where(x => x.PktIdx == anchorIdx))
            {
                anchorBunches++;
                if (anchorChannel < 0) anchorChannel = b.Channel;
                anchorGapSum += b.GapToNext;
                if (b.GapToNext > anchorGapMax) anchorGapMax = b.GapToNext;
                if (b.GapToNext < anchorGapMin) anchorGapMin = b.GapToNext;
            }
            foreach (GtBlockRecord b in gt.Blocks.Where(x => x.PktIdx == anchorIdx))
            {
                anchorBlocks++;
                if (anchorFirstFail == GtBlockFailReason.None) anchorFirstFail = b.FailReason;
                if (b.FailReason != GtBlockFailReason.None) anchorBlockFailCount++;
            }

            // ── Per-bunch CSV ──────────────────────────────────────────────────
            var csv = new StringBuilder();
            csv.AppendLine("pkt_idx,bunch_idx,channel,content_start_bit,declared_bdb,gap_to_next,block_count,fail_count,first_fail_reason,content_bunch_end_bit");
            foreach (GtBunchRecord b in gt.Bunches)
            {
                csv.AppendLine($"{b.PktIdx},{b.BunchIdx},{b.Channel},{b.ContentStartBit},{b.DeclaredBDB},{b.GapToNext},{b.BlockCount},{b.FailCount},{(int)b.FirstFailReason},{b.ContentBunchEndBit}");
            }
            File.WriteAllText(ResolveRepoOutput("gt_content_path_per_bunch.csv"), csv.ToString());

            // ── Report ─────────────────────────────────────────────────────────
            StringBuilder rep = new();
            rep.AppendLine("=== Stage 2 — GT content path (2026-09-02) ===");
            rep.AppendLine($"packets total          : {replay!.Packets.Count}");
            rep.AppendLine($"bunches walked (total) : {totalBunches}");
            rep.AppendLine($"blocks walked (total)  : {blockCount}");
            rep.AppendLine();
            rep.AppendLine("C1 — GapToNext histogram (declaredBDB end → next bunch content start):");
            rep.AppendLine("  For non-last bunches: should be the next bunch's header size (small, consistent).");
            rep.AppendLine("  For the last bunch:  the trailing bits up to walkEnd (can be 0 or small).");
            rep.AppendLine($"  gap <= 0 (overlap; declared runs past next start)  : {gapLeq0} ({Pct(gapLeq0, totalBunches)}%)");
            rep.AppendLine($"  gap 1..8     (≤ 1 byte; next-header-like)          : {gap1to8} ({Pct(gap1to8, totalBunches)}%)");
            rep.AppendLine($"  gap 9..64    (≤ 8 bytes; larger header)            : {gap9to64} ({Pct(gap9to64, totalBunches)}%)");
            rep.AppendLine($"  gap 65..256  (large; possible payload)             : {gap65to256} ({Pct(gap65to256, totalBunches)}%)");
            rep.AppendLine($"  gap > 256    (very large; possible real gap)       : {gapGt256} ({Pct(gapGt256, totalBunches)}%)");
            rep.AppendLine($"  gap min/max/mean: {gapMin} / {gapMax} / {gapMean:F2}");
            rep.AppendLine();
            rep.AppendLine("C2 — MalformedCount (GT path) vs shipped:");
            rep.AppendLine($"  GT bunches with >= 1 fail block    : {gtMalformed} ({Pct(gtMalformed, totalBunches)}%)");
            rep.AppendLine($"  shipped MalformedCount              : {shippedMalformed}");
            rep.AppendLine($"  shipped - GT                        : {shippedMalformed - gtMalformed} (positive = shipped is worse)");
            rep.AppendLine();
            rep.AppendLine("  Per-bunch FailCount distribution (after the cursor-snap fix):");
            rep.AppendLine($"    FailCount = 1 (single real overflow)   : {failCount1} ({Pct(failCount1, gtMalformed)}% of malformed)");
            rep.AppendLine($"    FailCount = 2 (likely cursor-lag remnant): {failCount2} ({Pct(failCount2, gtMalformed)}% of malformed)");
            rep.AppendLine($"    FailCount >= 3 (likely residual lag)     : {failCount3plus} ({Pct(failCount3plus, gtMalformed)}% of malformed)");
            rep.AppendLine();
            rep.AppendLine("C5 — per-block fail-reason histogram:");
            foreach (var (reason, n) in blockFailHistogram.OrderBy(kv => kv.Key))
            {
                rep.AppendLine($"  {reason,-20} : {n} ({Pct(n, Math.Max(1, blockCount))}%)");
            }
            rep.AppendLine();
            rep.AppendLine("C4 — anchor (pkt-14289, expected ch 3):");
            rep.AppendLine($"  replay idx       : {anchorIdx}");
            rep.AppendLine($"  anchor channel   : {anchorChannel} (expected {AnchorExpectedChannel})");
            rep.AppendLine($"  anchor bunches   : {anchorBunches}");
            rep.AppendLine($"  anchor blocks    : {anchorBlocks}");
            rep.AppendLine($"  anchor first fail: {anchorFirstFail}");
            rep.AppendLine($"  anchor block fails: {anchorBlockFailCount}");
            if (anchorBunches > 0)
            {
                rep.AppendLine($"  anchor gap min/max/mean: {anchorGapMin} / {anchorGapMax} / {(double)anchorGapSum / anchorBunches:F2}");
            }

            string txt = rep.ToString();
            File.WriteAllText(ResolveRepoOutput("gt_content_path.txt"), txt);
            output.WriteLine(txt);

            // Diagnostic test: never hard-fail.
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

