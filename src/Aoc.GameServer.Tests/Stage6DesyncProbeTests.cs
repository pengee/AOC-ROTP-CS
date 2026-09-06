// Stage 6 (2026-09-06) — desync-population probe.
//
// The v2 join (ClientTraceAligner) shows 90.1% of the client's trace regions
// match the C# GT content walk exactly; the remainder splits into:
//   bucket A — regions whose Total is NOT a fixture BDB (524)
//   bucket B — regions whose BDB matches but the block-seq mismatches (223)
//
// This probe localizes the two populations:
//   bucket B, per candidate GT bunch (same BDB):
//     - does a ±1/±2 span shift make the C# block-start seq match the client?
//       (framing-drift hypothesis — the retired ContentShift population)
//     - export bits (HasExports / stripped>0 / stripped==0)
//     - under-declared BDB (GapToNext > 256)
//     - client first pos > 0 (prelude present)
//   bucket A:
//     - is Total within ±4 of some fixture BDB? (drifted-BDB hypothesis)
//
// Diagnostic by repo convention: writes a report, never hard-fails.

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class Stage6DesyncProbeTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Probe_DesyncPopulations()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            string tracePath = ResolveRealTracePath();
            if (!File.Exists(tracePath))
            {
                File.WriteAllText(ResolveRepoOutput("stage6_desync_probe.txt"), "real trace missing\n");
                return;
            }

            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // ── Fixture walk: per-bunch metadata + block starts ──
            var byBdb = new Dictionary<int, List<BunchMeta>>();
            var bdbSet = new HashSet<int>();
            // Mirror the aligner's SNA-aware walk (per-replay actor-established set) so the
            // measured desync population reflects the post-SNA-fix GT block starts.
            var actorChannels = new HashSet<int>();
            foreach (int i in Enumerable.Range(0, replay!.Packets.Count))
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                ParsedOuterHeader outer = PacketParser.ParseOuterHeader(rp.Raw, PacketDirection.ServerToClient);
                if (!outer.Ok) continue;
                int walkEnd = Math.Min(outer.BunchStreamStartBit + rp.BunchBits, outer.TotalBits);

                // Header walk (mirrors GtContentPath pass 1) for the export gate.
                var hdrs = new List<(int Ch, int CS, int BDB, bool Exp)>();
                Ue5BitReader hr = new Ue5BitReader(rp.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
                while (hr.Position < walkEnd)
                {
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref hr, walkEnd, enforceChannelCap: false);
                    if (b is null) break;
                    if (b.Channel > GtPacketPath.SaneChannelMax) break;
                    hdrs.Add(((int)b.Channel, b.DataStartBit, (int)b.BunchDataBits, b.HasPackageMapExports));
                    int next = b.DataStartBit + (int)b.BunchDataBits;
                    if (next > walkEnd) break;
                    hr.Position = next;
                }

                var (bunches, blocks) = GtContentPath.WalkPacket(rp);
                for (int bi = 0; bi < bunches.Count; bi++)
                {
                    if (bi >= hdrs.Count) break;
                    GtBunchRecord gb = bunches[bi];
                    if (gb.DeclaredBDB <= 0) continue;
                    bdbSet.Add(gb.DeclaredBDB);
                    bool exp = hdrs[bi].Exp;
                    int stripped = 0;
                    if (exp)
                    {
                        stripped = PartialReassembler.StripExportSection(
                            rp.Raw, gb.ContentStartBit, gb.ContentStartBit + gb.DeclaredBDB, null, gb.Channel);
                    }
                    var starts = blocks
                        .Where(x => x.BunchIdx == bi)
                        .OrderBy(x => x.FailBit)
                        .Select(x => x.FailBit - gb.ContentStartBit)
                        .ToArray();
                    var meta = new BunchMeta
                    {
                        PktIdx = i, BunchIdx = bi, Channel = gb.Channel,
                        SpanStart = gb.ContentStartBit, Bdb = gb.DeclaredBDB,
                        GapToNext = gb.GapToNext, HasExports = exp, Stripped = stripped,
                        FailCount = gb.FailCount, BlockCount = gb.BlockCount, Starts = starts,
                    };
                    if (!byBdb.TryGetValue(gb.DeclaredBDB, out var list)) byBdb[gb.DeclaredBDB] = list = new();
                    list.Add(meta);
                }
            }

            // ── Trace regions (same grouping as the v2 aligner) ──
            var (events, _) = ClientTraceReader.ParseFileWithStats(tracePath);
            var regions = new List<(int Total, List<int> PosSeq)>();
            foreach (var ev in events)
            {
                if (!ev.IsPerRegion) continue;
                if (!ev.Pos.HasValue || !ev.Total.HasValue) continue;
                int pos = (int)ev.Pos.Value, total = (int)ev.Total.Value;
                if (regions.Count > 0 && regions[^1].Total == total && pos > regions[^1].PosSeq[^1])
                {
                    regions[^1].PosSeq.Add(pos);
                    continue;
                }
                regions.Add((total, new List<int> { pos }));
            }

            // ── Bucket B: BDB matched, seq mismatched ──
            int bCount = 0;
            var shiftHistogram = new Dictionary<int, int>();   // shift that made a candidate match
            int bShiftMatchedRegions = 0;
            int bFirstPosNonZero = 0, bCandUnderDeclared = 0, bCandExpStripped = 0,
                bCandExpNotStripped = 0, bCandNoExp = 0, bCandFailed = 0, bCandClean = 0;
            int bCandsWalked = 0;
            var examples = new List<string>();
            foreach (var r in regions)
            {
                if (!byBdb.TryGetValue(r.Total, out var cands)) continue;
                bool exact = cands.Any(c => SeqEq(c.Starts, r.PosSeq));
                if (exact) continue;
                bCount++;
                if (r.PosSeq[0] > 0) bFirstPosNonZero++;
                foreach (var c in cands)
                {
                    if (c.GapToNext > BunchFramingWalker.UnderDeclaredBdbThreshold) bCandUnderDeclared++;
                    if (c.HasExports)
                    {
                        if (c.Stripped > 0) bCandExpStripped++;
                        else bCandExpNotStripped++;
                    }
                    else bCandNoExp++;
                    if (c.FailCount > 0) bCandFailed++;
                    else bCandClean++;
                }
                // Shift test: re-walk each candidate at spanStart+shift.
                bool anyShift = false;
                foreach (var c in cands)
                {
                    ReplayPacket rp = replay.Packets[c.PktIdx];
                    foreach (int s in new[] { 0, -1, +1, -2, +2 })
                    {
                        int[] seq = WalkStarts(rp, c.SpanStart + s, Math.Max(0, c.Bdb - s),
                            c.HasExports, c.Channel);
                        if (SeqEq(seq, r.PosSeq))
                        {
                            shiftHistogram[s] = shiftHistogram.GetValueOrDefault(s) + 1;
                            bShiftMatchedRegions++;
                            anyShift = true;
                            if (examples.Count < 25)
                            {
                                examples.Add($"  client total={r.Total} posSeq=[{Trunc(r.PosSeq)}] " +
                                    $"→ pkt{c.PktIdx} bunch{c.BunchIdx} ch{c.Channel} shift={s} " +
                                    $"(exp={c.HasExports} stripped={c.Stripped} gap={c.GapToNext} fails={c.FailCount})");
                            }
                        }
                    }
                    bCandsWalked++;
                }
                if (!anyShift && examples.Count < 25)
                {
                    var c0 = cands[0];
                    examples.Add($"  NO-SHIFT-MATCH total={r.Total} client=[{Trunc(r.PosSeq)}] " +
                        $"cands={cands.Count} e.g. pkt{c0.PktIdx} bunch{c0.BunchIdx} " +
                        $"C#=[{Trunc(c0.Starts)}] (exp={c0.HasExports} stripped={c0.Stripped} " +
                        $"gap={c0.GapToNext} fails={c0.FailCount})");
                }
            }

            // ── Bucket A: Total not a fixture BDB ──
            int aCount = 0, aNear1 = 0, aNear2 = 0, aNear4 = 0;
            var aTotals = new Dictionary<int, int>();
            foreach (var r in regions)
            {
                if (bdbSet.Contains(r.Total)) continue;
                aCount++;
                aTotals[r.Total] = aTotals.GetValueOrDefault(r.Total) + 1;
                if (bdbSet.Contains(r.Total + 1) || bdbSet.Contains(r.Total - 1)) aNear1++;
                if (bdbSet.Contains(r.Total + 2) || bdbSet.Contains(r.Total - 2)) aNear2++;
                if (bdbSet.Contains(r.Total + 4) || bdbSet.Contains(r.Total - 4)) aNear4++;
            }

            // ── Report ──
            var sb = new StringBuilder();
            sb.AppendLine("=== Stage 6 — desync-population probe (2026-09-06) ===");
            sb.AppendLine();
            sb.AppendLine($"trace regions: {regions.Count}");
            sb.AppendLine();
            sb.AppendLine($"bucket B (BDB matched, block-seq mismatched): {bCount} regions");
            sb.AppendLine($"  client first pos > 0 (prelude): {bFirstPosNonZero}");
            sb.AppendLine($"  regions where SOME candidate matches at a ±shift: {bShiftMatchedRegions}");
            sb.AppendLine("  shift histogram (candidate matches per shift):");
            foreach (var kv in shiftHistogram.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"    shift {kv.Key:+#;-#} : {kv.Value}");
            sb.AppendLine($"  candidate bunches examined: {bCandsWalked}");
            sb.AppendLine($"    under-declared (gap>256)      : {bCandUnderDeclared}");
            sb.AppendLine($"    has-exports, strip succeeded : {bCandExpStripped}");
            sb.AppendLine($"    has-exports, strip failed(0) : {bCandExpNotStripped}");
            sb.AppendLine($"    no exports                   : {bCandNoExp}");
            sb.AppendLine($"    GT walk failed (FailCount>0) : {bCandFailed}");
            sb.AppendLine($"    GT walk clean                : {bCandClean}");
            sb.AppendLine();
            sb.AppendLine("  examples:");
            sb.AppendLine(string.Join("\n", examples));
            sb.AppendLine();
            sb.AppendLine($"bucket A (Total not a fixture BDB): {aCount} regions");
            sb.AppendLine($"  Total ±1 is a fixture BDB : {aNear1}");
            sb.AppendLine($"  Total ±2 is a fixture BDB : {aNear2}");
            sb.AppendLine($"  Total ±4 is a fixture BDB : {aNear4}");
            sb.AppendLine("  top 20 totals:");
            foreach (var kv in aTotals.OrderByDescending(kv => kv.Value).Take(20))
                sb.AppendLine($"    total={kv.Key} x{kv.Value}");

            string report = sb.ToString();
            File.WriteAllText(ResolveRepoOutput("stage6_desync_probe.txt"), report);
            output.WriteLine(report);
            Assert.True(true);
        }

        private sealed class BunchMeta
        {
            public int PktIdx, BunchIdx, Channel, SpanStart, Bdb, GapToNext, Stripped, FailCount, BlockCount;
            public bool HasExports;
            public int[] Starts = Array.Empty<int>();
        }

        private static bool SeqEq(int[] a, List<int> b) =>
            a.Length == b.Count && a.Zip(b).All(z => z.First == z.Second);

        private static string Trunc(IEnumerable<int> seq)
        {
            var it = seq.Take(16).ToList();
            return string.Join(",", it) + (seq.Count() > 16 ? ",…" : "");
        }

        /// <summary>Walk one bunch's content at an arbitrary span start + length, applying the
        /// export strip, and return the block-start offsets relative to the original span start
        /// (the client Pos origin).</summary>
        private static int[] WalkStarts(ReplayPacket pkt, int spanStart, int bdb, bool hasExports, int channel)
        {
            var starts = new List<int>();
            if (spanStart < 0 || bdb <= 0) return starts.ToArray();
            int start = spanStart;
            if (hasExports)
            {
                int stripped = PartialReassembler.StripExportSection(
                    pkt.Raw, start, start + bdb, null, channel);
                if (stripped > 0) start += stripped;
            }
            ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt.Raw, PacketDirection.ServerToClient);
            if (!outer.Ok) return starts.ToArray();
            Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = start };
            r.SetBunchEnd(start + bdb);
            for (int n = 0; n < GtContentPath.SafetyMaxBlocks; n++)
            {
                if (r.Position >= start + bdb) break;
                int posBefore = r.Position;
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: false, forceUnconditionalGuid: true);
                if (bn is null) break;
                starts.Add(posBefore - spanStart);
                if (bn.Value.HardOverflow) break;
            }
            return starts.ToArray();
        }

        private static string ResolveRealTracePath()
        {
            DirectoryInfo? d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null)
            {
                if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    return Path.Combine(d.FullName, "ClientLogs", "x64dbg_TraceExecLogger.txt");
                d = d.Parent;
            }
            return Path.Combine(AppContext.BaseDirectory, "x64dbg_TraceExecLogger.txt");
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
