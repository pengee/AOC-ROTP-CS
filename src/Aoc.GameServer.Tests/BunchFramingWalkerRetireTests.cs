// Stage 4 (2026-09-03) — diagnostic for the ±1/±2 ContentShift probe retirement.
// Verifies that the probe is no longer applied (D1 should report 0 non-zero shifts
// for shipped walk) and that the under-declared BDB fallback fires on the expected
// population (the 25,534 bunches with GapToNext > 256 from Stage 2's GapToNext metric).
//
// Diagnostic by repo convention: writes reports, Assert.True(true), never hard-fails.
// Artifacts:
//   Debugging/output/bunch_framing_walker_retire.txt (probe-retired counts, fallback rate, residual list)

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public sealed class BunchFramingWalkerRetireTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void ProbeRetired_UnderDeclaredBdbFallback_SuccessMetrics()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // Walk every P1 packet's framing and count non-zero shifts, fallback
            // activations, and residual bunches.
            int totalPackets = 0, totalBunches = 0;
            int nonZeroShifts = 0;
            int fallbackActivations = 0;
            var residualBunches = new List<(int PktIdx, int BunchIdx, int Channel, int DeclaredBDB, int Gap, int BunchDataBits)>();
            var fallbackByGap = new Dictionary<string, int>
            {
                ["gap_le_16"] = 0,
                ["gap_17_64"] = 0,
                ["gap_65_256"] = 0,
                ["gap_gt_256"] = 0,
            };

            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                totalPackets++;
                List<BunchChunk> chunks = BunchFramingWalker.FramePacket(rp);
                ParsedOuterHeader outer = PacketParser.ParseOuterHeader(rp.Raw, PacketDirection.ServerToClient);
                if (!outer.Ok) continue;

                for (int k = 0; k < chunks.Count; k++)
                {
                    BunchChunk c = chunks[k];
                    totalBunches++;
                    if (c.ContentShift != 0) nonZeroShifts++;

                    // Compute GapToNext (same derivation as GtContentPath).
                    int nextStart = k + 1 < chunks.Count
                        ? chunks[k + 1].ContentStartBit
                        : outer.BunchStreamStartBit + rp.BunchBits;
                    int gap = nextStart - (c.ContentStartBit + c.ContentBitCount);

                    if (gap > BunchFramingWalker.UnderDeclaredBdbThreshold
                        && k + 1 < chunks.Count)
                    {
                        fallbackActivations++;
                        if (gap <= 64) fallbackByGap["gap_17_64"]++;
                        else if (gap <= 256) fallbackByGap["gap_65_256"]++;
                        else fallbackByGap["gap_gt_256"]++;
                    }
                    else if (gap <= 16)
                    {
                        fallbackByGap["gap_le_16"]++;
                    }

                    // Residual = a bunch whose strict walk under-runs even with
                    // the fallback. We approximate: a bunch with GapToNext < 0
                    // (declared end past next start) is unrecoverable.
                    if (gap < 0)
                    {
                        residualBunches.Add((i, k, c.Channel, c.ContentBitCount, gap, c.ContentBitCount));
                    }
                }
            }

            // Per-channel fallback concentration.
            var fallbackByChannel = residualBunches
                .GroupBy(b => b.Channel)
                .OrderByDescending(g => g.Count())
                .Take(10)
                .Select(g => $"{g.Key}={g.Count()}")
                .ToList();

            StringBuilder rep = new();
            rep.AppendLine("=== Stage 4 — BunchFramingWalker probe retire (2026-09-03) ===");
            rep.AppendLine($"packets walked (P1)  : {totalPackets}");
            rep.AppendLine($"bunches walked       : {totalBunches}");
            rep.AppendLine();
            rep.AppendLine("Probe-usage (should be 0):");
            rep.AppendLine($"  non-zero ContentShift hits: {nonZeroShifts} ({Pct(nonZeroShifts, totalBunches)}%)");
            rep.AppendLine();
            rep.AppendLine("Under-declared BDB fallback activations (GapToNext > 16):");
            rep.AppendLine($"  total fallback hits       : {fallbackActivations} ({Pct(fallbackActivations, totalBunches)}%)");
            rep.AppendLine($"  by gap bucket:");
            rep.AppendLine($"    gap <= 16 (no fallback)    : {fallbackByGap["gap_le_16"]}");
            rep.AppendLine($"    gap 17..64 (small)         : {fallbackByGap["gap_17_64"]}");
            rep.AppendLine($"    gap 65..256 (medium)      : {fallbackByGap["gap_65_256"]}");
            rep.AppendLine($"    gap > 256 (large; recovery): {fallbackByGap["gap_gt_256"]}");
            rep.AppendLine();
            rep.AppendLine($"Residual bunches (GapToNext < 0; declared runs past next start):");
            rep.AppendLine($"  count: {residualBunches.Count}");
            if (residualBunches.Count > 0)
            {
                rep.AppendLine($"  by channel (top 10): {string.Join(", ", fallbackByChannel)}");
                rep.AppendLine($"  first 30:");
                foreach ((int p, int b, int ch, int decl, int gap, int bdb) in residualBunches.Take(30))
                {
                    rep.AppendLine($"    pkt#{p} bunch#{b} ch={ch} gap={gap} declaredBDB={decl}");
                }
            }

            string txt = rep.ToString();
            File.WriteAllText(ResolveRepoOutput("bunch_framing_walker_retire.txt"), txt);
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
