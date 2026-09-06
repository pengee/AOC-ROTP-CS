// Stage 6 (2026-09-06) — join-key probe.
//
// The original Stage 6 join matched the fixture's ABSOLUTE (ContentStartBit, BDB)
// pair against the client trace's (pos, total) pair. The real trace proved that
// join is unsatisfiable: the client's RCP (entry) BP at 0x3F2DA40 fires at the
// entry of ReadContentBlockPayload, where rdx is the CURRENT region reader —
// pos is the block-header offset RELATIVE to that reader's span, and total is
// the region reader's TotalBits (the reader is re-scoped per region via the
// FInBunch SetData pattern; the same reader address appears with different
// totals across the trace). The fixture's ContentStartBit is absolute within
// pkt.Raw (outer header included). The origins differ, so 0% agreement is the
// mathematically expected result of the original join, not a reader bug.
//
// This probe measures the two oracles the trace ACTUALLY contains:
//   J1 — scale check: do the client's RCP region totals appear in the fixture's
//        BDB multiset (and in the C# per-block payload multiset)?
//   J2 — block-boundary check: for each client reader+region, the RCP pos
//        sequence (block-header offsets within the region) vs the C# GT content
//        walk's per-block StartBit-relative sequence for a bunch with the same
//        region size.
//
// Diagnostic by repo convention: writes a report, never hard-fails.

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class Stage6JoinProbeTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Probe_RcpRegionsVsFixtureBdbAndBlockOffsets()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            string tracePath = ResolveRealTracePath();
            output.WriteLine($"[probe] trace = {tracePath} exists={File.Exists(tracePath)}");
            if (!File.Exists(tracePath))
            {
                output.WriteLine("[probe] real trace missing — skipping (write the report anyway)");
                File.WriteAllText(ResolveRepoOutput("stage6_join_probe.txt"), "real trace missing\n");
                return;
            }

            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // ── Fixture side: frame every packet, collect BDBs + per-block offsets ──
            var bunchBdbList = new List<(int PktIdx, int BunchIdx, int Ch, int ContentStartBit, int Bdb)>();
            var bdbHistogram = new Dictionary<int, int>();
            var payloadBitHistogram = new Dictionary<int, int>();
            // Per bunch: the GT content walk's per-block header offsets (relative to the
            // bunch's content start), so J2 can compare sequences.
            var bunchBlockOffsets = new List<(int PktIdx, int BunchIdx, int Bdb, int[] BlockStarts, int[] Payloads)>();
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                List<BunchChunk> chunks = BunchFramingWalker.FramePacket(rp);
                for (int k = 0; k < chunks.Count; k++)
                {
                    BunchChunk c = chunks[k];
                    if (c.ContentBitCount <= 0) continue;
                    bunchBdbList.Add((i, k, (int)c.Channel, c.ContentStartBit, (int)c.ContentBitCount));
                    bdbHistogram[(int)c.ContentBitCount] = bdbHistogram.GetValueOrDefault((int)c.ContentBitCount) + 1;
                }
                // GT content walk for the per-block offsets (relative to content start).
                var (bunches, blocks) = GtContentPath.WalkPacket(rp);
                for (int bi = 0; bi < bunches.Count; bi++)
                {
                    GtBunchRecord gb = bunches[bi];
                    var starts = new List<int>();
                    var payloads = new List<int>();
                    foreach (var b in blocks.Where(b => b.BunchIdx == bi).OrderBy(b => b.FailBit))
                    {
                        starts.Add(b.FailBit - gb.ContentStartBit);
                        payloads.Add(b.PayloadBits);
                    }
                    if (starts.Count > 0)
                        bunchBlockOffsets.Add((i, bi, gb.DeclaredBDB, starts.ToArray(), payloads.ToArray()));
                    foreach (int p in payloads)
                        payloadBitHistogram[p] = payloadBitHistogram.GetValueOrDefault(p) + 1;
                }
            }

            // ── Trace side: parse, group RCP entries into (reader, total) regions ──
            var (events, stats) = ClientTraceReader.ParseFileWithStats(tracePath);
            var regions = new List<(ulong Reader, int Total, List<int> PosSeq)>();
            var regionTotals = new Dictionary<int, int>();
            var rcpTotalValues = new List<int>();
            foreach (var ev in events)
            {
                if (ev.Kind != ClientTraceKind.RcpEntry) continue;
                int total = (int)ev.Total!.Value;
                int pos = (int)ev.Pos!.Value;
                rcpTotalValues.Add(total);
                regionTotals[total] = regionTotals.GetValueOrDefault(total) + 1;
                // Same reader address + same total = same region (consecutive events).
                // Reader addresses can be REUSED after a bunch is freed, so group only
                // CONSECUTIVE same-(reader,total) runs.
                if (regions.Count > 0)
                {
                    var last = regions[^1];
                    if (last.Reader == ev.ReaderAddress!.Value && last.Total == total)
                    {
                        last.PosSeq.Add(pos);
                        continue;
                    }
                }
                regions.Add((ev.ReaderAddress!.Value, total, new List<int> { pos }));
            }

            // ── J1: scale check ──
            int rcpTotalInBdb = 0;
            int rcpTotalInPayload = 0;
            foreach (int t in rcpTotalValues.Distinct())
            {
                if (bdbHistogram.ContainsKey(t)) rcpTotalInBdb++;
                if (payloadBitHistogram.ContainsKey(t)) rcpTotalInPayload++;
            }
            int rcpTotalInBdbWeighted = rcpTotalValues.Count(t => bdbHistogram.ContainsKey(t));
            int rcpTotalInPayloadWeighted = rcpTotalValues.Count(t => payloadBitHistogram.ContainsKey(t));

            var sb = new StringBuilder();
            sb.AppendLine("=== Stage 6 — join-key probe (2026-09-06) ===");
            sb.AppendLine();
            sb.AppendLine($"Fixture bunches (content>0): {bunchBdbList.Count}");
            sb.AppendLine($"Fixture distinct BDBs      : {bdbHistogram.Count}");
            sb.AppendLine($"Fixture C# payload sizes   : {payloadBitHistogram.Count} distinct (from GT content walk)");
            sb.AppendLine($"Trace RCP entries          : {rcpTotalValues.Count}");
            sb.AppendLine($"Trace distinct RCP totals  : {rcpTotalValues.Distinct().Count()}");
            sb.AppendLine($"Trace reader+total regions : {regions.Count}");
            sb.AppendLine();
            sb.AppendLine("J1 — scale check (do client RCP totals appear in the fixture?):");
            sb.AppendLine($"  distinct totals in BDB multiset    : {rcpTotalInBdb} / {rcpTotalValues.Distinct().Count()}");
            sb.AppendLine($"  weighted (per-entry) in BDB        : {rcpTotalInBdbWeighted} / {rcpTotalValues.Count}");
            sb.AppendLine($"  distinct totals in payload multiset: {rcpTotalInPayload} / {rcpTotalValues.Distinct().Count()}");
            sb.AppendLine($"  weighted (per-entry) in payload    : {rcpTotalInPayloadWeighted} / {rcpTotalValues.Count}");
            sb.AppendLine();
            sb.AppendLine("Top 30 RCP totals (count, in-bdb?, in-payload?, top fixture BDBs matching):");
            var topTotals = regionTotals.OrderByDescending(kv => kv.Value).Take(30);
            foreach (var kv in topTotals)
            {
                int t = kv.Key;
                sb.AppendLine($"  total={t,-7} x{kv.Value,-5} inBdb={bdbHistogram.ContainsKey(t)} inPayload={payloadBitHistogram.ContainsKey(t)}");
            }
            sb.AppendLine();
            sb.AppendLine("Smallest 10 RCP totals:");
            foreach (var t in rcpTotalValues.Distinct().OrderBy(t => t).Take(10))
            {
                sb.AppendLine($"  total={t,-7} x{regionTotals[t],-5} inBdb={bdbHistogram.ContainsKey(t)} inPayload={payloadBitHistogram.ContainsKey(t)}");
            }

            // ── J2: block-boundary check for regions whose total matches a fixture BDB ──
            // Index the fixture's per-bunch block-start sequences by BDB.
            var byBdb = bunchBlockOffsets
                .Where(b => b.Bdb > 0)
                .GroupBy(b => b.Bdb)
                .ToDictionary(g => g.Key, g => g.ToList());
            sb.AppendLine();
            sb.AppendLine("J2 — block-boundary check (client pos-seq vs C# block-start seq, per BDB):");
            int j2Comparable = 0, j2Match = 0, j2Mismatch = 0;
            int j2Shown = 0;
            foreach (var region in regions)
            {
                if (!byBdb.TryGetValue(region.Total, out var cands)) continue;
                j2Comparable++;
                bool anyMatch = cands.Any(c =>
                    c.BlockStarts.Length == region.PosSeq.Count
                    && c.BlockStarts.Zip(region.PosSeq).All(z => z.First == z.Second));
                if (anyMatch) j2Match++;
                else j2Mismatch++;
                if (j2Shown < 12)
                {
                    sb.AppendLine($"  region reader=0x{region.Reader:X12} total={region.Total} posSeq=[{string.Join(",", region.PosSeq)}] ({region.PosSeq.Count} blocks)");
                    sb.AppendLine($"    candidates with BDB={region.Total}: {cands.Count}; match={anyMatch}");
                    int shown = 0;
                    foreach (var c in cands.Take(6))
                    {
                        sb.AppendLine($"    pkt{c.PktIdx} bunch{c.BunchIdx} C# starts=[{string.Join(",", c.BlockStarts)}] payloads=[{string.Join(",", c.Payloads)}]");
                        if (++shown == 6) break;
                    }
                    j2Shown++;
                }
            }
            sb.AppendLine($"  regions whose total matches a fixture BDB: {j2Comparable}");
            sb.AppendLine($"  of those, pos-seq exactly matches a C# block-start seq: {j2Match}");
            sb.AppendLine($"  mismatched: {j2Mismatch}");

            // ── J3: for mismatched regions, is client posSeq == C# starts + const offset? ──
            // A constant per-bunch offset with C# starting at 0 would indicate a
            // fixed prelude (e.g. export section) the C# walk does not consume.
            sb.AppendLine();
            sb.AppendLine("J3 — constant-offset analysis (mismatched regions whose BDB has a same-block-count C# candidate):");
            var offsetHistogram = new Dictionary<int, int>();
            int j3SameCount = 0, j3ConstOffset = 0, j3Suffix = 0;
            foreach (var region in regions)
            {
                if (!byBdb.TryGetValue(region.Total, out var cands)) continue;
                bool anyMatch = cands.Any(c =>
                    c.BlockStarts.Length == region.PosSeq.Count
                    && c.BlockStarts.Zip(region.PosSeq).All(z => z.First == z.Second));
                if (anyMatch) continue;
                var sameCount = cands.Where(c => c.BlockStarts.Length == region.PosSeq.Count).ToList();
                if (sameCount.Count == 0) continue;
                j3SameCount++;
                bool foundConst = false;
                foreach (var c in sameCount)
                {
                    int off = c.BlockStarts[0] - region.PosSeq[0];
                    if (c.BlockStarts.Zip(region.PosSeq).All(z => z.First - z.Second == off))
                    {
                        offsetHistogram[off] = offsetHistogram.GetValueOrDefault(off) + 1;
                        j3ConstOffset++;
                        foundConst = true;
                        break;
                    }
                }
                if (!foundConst)
                {
                    // suffix test: client posSeq == const offset + a window of a longer C# seq?
                    bool suffix = cands.Any(c =>
                    {
                        int n = region.PosSeq.Count;
                        if (c.BlockStarts.Length < n) return false;
                        for (int s = 0; s <= c.BlockStarts.Length - n; s++)
                        {
                            int off = c.BlockStarts[s] - region.PosSeq[0];
                            if (c.BlockStarts.Skip(s).Take(n).Zip(region.PosSeq).All(z => z.First - z.Second == off))
                                return true;
                        }
                        return false;
                    });
                    if (suffix) j3Suffix++;
                }
            }
            sb.AppendLine($"  mismatched regions with a same-block-count C# candidate: {j3SameCount}");
            sb.AppendLine($"  of those, client seq == C# seq + const offset: {j3ConstOffset}");
            sb.AppendLine($"  of those, client seq == suffix of a longer C# seq: {j3Suffix}");
            foreach (var kv in offsetHistogram.OrderByDescending(kv => kv.Value).Take(15))
                sb.AppendLine($"    const offset={kv.Key,-6} x{kv.Value}");

            string report = sb.ToString();
            File.WriteAllText(ResolveRepoOutput("stage6_join_probe.txt"), report);
            output.WriteLine(report);
            Assert.True(true);
        }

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
