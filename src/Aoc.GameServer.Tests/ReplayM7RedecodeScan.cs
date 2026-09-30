// P1.4q-4 (2026-09-13, Grammar Completion plan) — M7 ActorUpdate re-decode scan.
//
// Runs the fragment-aware re-decode over the full corpus: partial fragments are
// grouped per channel (client sub_3F32E00 model — contribution = BDB − exportBits),
// each closed group's merged content is walked ONCE, and the block-failure histogram
// is compared against the standalone walk. This is the measurement behind the plan's
// Phase 1.4 expectation that the fragment grammar collapses the historical ~79%
// ActorUpdate MALFORMED population (fragments decoded standalone were garbage by
// design — a middle fragment is a mid-stream slice, not a block stream).
//
// Output → Debugging/output/m7_redecode_scan.txt (diagnostic never hard-fails).

using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    [Collection("FullCorpus")]
    public class ReplayM7RedecodeScan(ITestOutputHelper output, FullCorpusFixture corpus)
    {
        private static readonly string RealTracePath = ResolveRealTracePath();

        private static string ResolveRealTracePath()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        return Path.Combine(d.FullName, "ClientLogs", "x64dbg_TraceExecLogger.txt");
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), "x64dbg_TraceExecLogger.txt");
        }

        /// <summary>
        /// Stage 2 grammar-fit decode: the fh-oracle-verified client property-loop
        /// grammar (variable-width bounded handle, sub_14F5520; NumPayloadBits varint,
        /// sub_14F5750; termination handle >= Max / reader exhaustion) walked over a
        /// merged update-group content. fit = exhausted cleanly (the last value-end
        /// == totalBits); near-fit = ended by reader exhaustion (the buffer ended
        /// mid-handle or mid-NumPayloadBits — the client's reader hits the same
        /// boundary, so the walk ends in both views) with no declared-overrun;
        /// fail = a declared payload exceeding remaining bits while the reader still
        /// had them, or a mid-buffer terminator (a genuine misparse).
        /// </summary>
        private static (string Outcome, string Why, int Entries, int EndBit) FitDecode(byte[] payload, int totalBits, int maxHandle)
        {
            var r = new Ue5BitReader(payload, totalBits);
            r.SetBunchEnd(totalBits);
            int entries = 0;
            while (!r.Overflowed && r.RemainingBits >= 1)
            {
                int entryStart = r.Position;
                uint handle = r.ReadSerializeInt((uint)maxHandle);
                if (r.Overflowed)
                    return ("near-fit", $"reader exhausted mid-handle @{entryStart} (entry {entries})", entries, entryStart);
                if (handle >= (uint)maxHandle)
                    return ("fail", $"terminator {handle} >= Max {maxHandle} @{entryStart}, {r.RemainingBits}b trailing (entry {entries})", entries, entryStart);
                ulong? pb = r.ReadSip();
                if (pb is null)
                    return ("near-fit", $"reader exhausted mid-NumPayloadBits @{r.Position} (entry {entries})", entries, entryStart);
                if (pb.Value > (ulong)r.RemainingBits)
                    return ("fail", $"declared payload {pb.Value} > remaining {r.RemainingBits} @{r.Position} (entry {entries}, handle {handle})", entries, entryStart);
                r.Position += (int)pb.Value;
                entries++;
            }
            return ("fit", $"exhausted cleanly, {entries} entries", entries, r.Position);
        }

        [Fact]
        public void Scan_MergedFragmentDecode_Histogram()
        {
            ReplayData replay = corpus.Replay;
            GtContentPath.GtMergedResult merged = new();
            IReadOnlyList<GtPacketWalk> walks = GtContentPath.WalkReplay(replay, merged);

            // Standalone (non-fragment) block-failure histogram from the per-packet walk.
            // P6.1c follow-on (2026-09-29): the fragment definition is CROSS-PACKET (the
            // client's sub_3F32E00 reassembly state) — a bunch is a fragment when it carries
            // PartialInit/PartialFinal OR its channel had an open fragment group when it
            // arrived. The per-packet fragIdx alone misses middle fragments arriving in later
            // packets: they were walked as standalone content (the mid-stream slice artifact)
            // and inflated the standalone real-fail count to 241; the client trace shows those
            // bunches are "Merging Partial Bunch" fragments (ch6 seq955-970 = 16 of the 241).
            var standaloneFails = new Dictionary<string, int>();
            int standaloneBlocks = 0;
            int standaloneFailsTotal = 0;
            var standaloneFailsByCh = new Dictionary<int, int>();
            int standaloneBunches = 0;
            int standaloneBunchesWithFails = 0;
            var openFragChannels = new HashSet<int>();
            foreach (GtPacketWalk w in walks)
            {
                var fragIdx = new HashSet<int>();
                foreach (GtBunchRecord gb in w.Bunches)
                {
                    if (gb.PartialInit || gb.PartialFinal) fragIdx.Add(gb.BunchIdx);
                    if (gb.PartialInit) openFragChannels.Add(gb.Channel);
                    else if (gb.PartialFinal) openFragChannels.Remove(gb.Channel);
                }
                var standaloneBunchSet = new HashSet<int>();
                foreach (GtBunchRecord gb in w.Bunches)
                {
                    if (fragIdx.Contains(gb.BunchIdx) || openFragChannels.Contains(gb.Channel)) continue;
                    standaloneBunchSet.Add(gb.BunchIdx);
                    standaloneBunches++;
                    if (gb.FailCount > 0)
                    {
                        standaloneBunchesWithFails++;
                        standaloneFailsByCh[gb.Channel] =
                            standaloneFailsByCh.GetValueOrDefault(gb.Channel) + 1;
                    }
                }
                foreach (GtBlockRecord b in w.Blocks)
                {
                    if (!standaloneBunchSet.Contains(b.BunchIdx)) continue;
                    standaloneBlocks++;
                    if (b.FailReason != GtBlockFailReason.None)
                    {
                        standaloneFails[b.FailReason.ToString()] =
                            standaloneFails.GetValueOrDefault(b.FailReason.ToString()) + 1;
                    }
                    if (b.FailReason.IsRealFail()) standaloneFailsTotal++;
                }
            }

            // Merged (reassembled) block-failure histogram.
            var mergedFails = new Dictionary<string, int>();
            int mergedBlocks = 0;
            int mergedClean = 0;
            int mergedFailsTotalReal = 0;
            foreach (GtContentPath.GtMergedBunch m in merged.Merged)
            {
                foreach (GtBlockRecord b in m.Blocks)
                {
                    mergedBlocks++;
                    if (b.FailReason != GtBlockFailReason.None)
                    {
                        mergedFails[b.FailReason.ToString()] =
                            mergedFails.GetValueOrDefault(b.FailReason.ToString()) + 1;
                    }
                    if (b.FailReason.IsRealFail()) mergedFailsTotalReal++;
                }
                if (m.FailCount == 0) mergedClean++;
            }

            // Stage 2 (2026-09-20) semantics: the SNA trial is attempted for every group;
            // SnaSkipAccepted = VALIDATED-accepted (archetype ∈ the surveyed set + all GUIDs
            // valid). Accepted groups = [SNA][blocks] (the V3 walk is the right grammar);
            // trial-rejected groups = raw content (the post-V3 property-stream candidates
            // the Stage 2 fh-grammar decode tests).
            var snaAccepted = merged.Merged.Count(m => m.SnaSkipAccepted);
            var snaOpenGroups = merged.Merged.Count(m => m.SnaSkipAttempted);
            var updateGroups = merged.Merged.Count(m => !m.SnaSkipAccepted);
            var openFailing = merged.Merged.Count(m => m.SnaSkipAccepted && m.FailCount > 0);
            var updateFailing = merged.Merged.Count(m => !m.SnaSkipAccepted && m.FailCount > 0);
            var lines = new List<string>
            {
                $"fragment bunches seen        : {merged.FragmentBunches}",
                $"merged (reassembled) bunches : {merged.Merged.Count}",
                $"  accepted groups (validated SNA, [SNA][blocks]): {snaAccepted}, failing: {openFailing}",
                $"  raw groups (SNA trial rejected)     : {updateGroups}, failing: {updateFailing}  <- post-V3 property-stream candidates (the fh-grammar decode tests these)",
                $"  (trial attempted on all {snaOpenGroups} groups; rejected = content not starting with a real SNA)",
                $"unclosed groups at walk end  : {merged.UnclosedGroups}",
                $"dropped over 64KB cap        : {merged.DroppedOverCap}",
                $"merged blocks total          : {mergedBlocks}",
                $"merged blocks clean          : {mergedBlocks - mergedFailsTotalReal} (real-fail basis; PayloadZero/V3Terminator are legitimate — the histogram below flags them)",
                $"merged bunches fully clean   : {mergedClean}/{merged.Merged.Count}",
                $"standalone (non-fragment) blocks: {standaloneBlocks}, fails: {standaloneFailsTotal} (real-fail basis; histogram below counts all reasons)",
                $"standalone bunches           : {standaloneBunches}, with fails: {standaloneBunchesWithFails}",
                "",
                "merged block-fail histogram:",
            };
            lines.AddRange(mergedFails.OrderByDescending(kv => kv.Value)
                .Select(kv => $"  {kv.Key}: {kv.Value}"));
            lines.Add("");
            lines.Add("standalone block-fail histogram:");
            lines.AddRange(standaloneFails.OrderByDescending(kv => kv.Value)
                .Select(kv => $"  {kv.Key}: {kv.Value}"));
            lines.Add("");
            // P6.1d triage: which channels carry the standalone real-fail blocks.
            lines.Add("standalone failing-bunch channel histogram (P6.1d, real-fail basis):");
            lines.AddRange(standaloneFailsByCh.OrderByDescending(kv => kv.Value)
                .Select(kv => $"  ch{kv.Key}: {kv.Value} bunches"));
            lines.Add("");
            lines.Add("largest merged bunches:");
            lines.AddRange(merged.Merged.OrderByDescending(m => m.TotalBits).Take(10)
                .Select(m => $"  ch{m.Ch} pkt{m.FinalPktIdx} chseq={m.ChSeq} bits={m.TotalBits} blocks={m.Blocks.Count} fails={m.FailCount} (init={m.InitCount} mid={m.MiddleCount})"));

            // P2.0b — boundary analysis of failing merged bunches: are fails AT fragment
            // boundaries (export-strip bit-count shift) or inside fragments (decode)?
            // Phase 5 item 1 classification (2026-09-19): SNA groups = the V3 walk is the
            // RIGHT grammar (real misparses); update groups = the WRONG grammar (a post-V3
            // property stream walked as V3 blocks — the PayloadZero cascades + terminal
            // BdbOverflow are the expected signature of that misread).
            lines.Add("");
            var snaFailing = merged.Merged.Where(m => m.FailCount > 0 && m.SnaSkipAccepted).ToList();
            var updFailing = merged.Merged.Where(m => m.FailCount > 0 && !m.SnaSkipAccepted).ToList();
            lines.Add("failing-merged classification (Phase 5 item 1):");
            lines.Add($"  SNA-group fails (V3 walk is the RIGHT grammar — real misparses): {snaFailing.Count}");
            lines.Add($"  update-group fails (WRONG grammar: post-V3 property stream walked as V3): {updFailing.Count}");
            lines.Add("  update-group signature clusters (blocks / PayloadZero / BdbOverflow):");
            foreach (var g in updFailing
                .GroupBy(m => (m.Blocks.Count, m.Blocks.Count(b => b.FailReason == GtBlockFailReason.PayloadZero),
                    m.Blocks.Count(b => b.FailReason == GtBlockFailReason.BdbOverflow)))
                .OrderByDescending(g => g.Count()).Take(8))
            {
                var chans = string.Join(",", g.GroupBy(m => m.Ch).OrderByDescending(c => c.Count()).Take(4).Select(c => $"ch{c.Key}x{c.Count()}"));
                lines.Add($"    blocks={g.Key.Item1} pz={g.Key.Item2} bdb={g.Key.Item3}: {g.Count()} groups ({chans})");
            }
            lines.Add("  SNA-group fail detail (first fail per group):");
            foreach (var g in snaFailing.GroupBy(m => (m.Blocks.Count, m.Blocks.Count(b => b.FailReason == GtBlockFailReason.PayloadZero),
                m.Blocks.Count(b => b.FailReason == GtBlockFailReason.BdbOverflow)))
                .OrderByDescending(g => g.Count()).Take(8))
            {
                var first = g.First();
                var fb = first.Blocks.Where(b => b.FailReason != GtBlockFailReason.None).First();
                lines.Add($"    blocks={g.Key.Item1} pz={g.Key.Item2} bdb={g.Key.Item3}: {g.Count()} groups; first={first.Blocks.FindIndex(b => b.FailReason != GtBlockFailReason.None)} " +
                    $"@{fb.FailBit} type={fb.Type} obj={fb.SubGuidObjectId} payload={fb.PayloadBits}");
            }
            lines.Add("");
            lines.Add("failing merged bunches with fragment boundaries (F|=fail, O|=offset):");
            int dumped = 0;
            foreach (var m in merged.Merged.Where(m => m.FailCount > 0).OrderByDescending(m => m.FailCount))
            {
                if (dumped++ >= 400) { lines.Add("  … (more)"); break; }
                var offs = m.FragmentOffsets;
                var fragDesc = string.Join(" + ", m.Fragments.Take(6)
                    .Select(f => $"pkt{f.Pkt}/seq{f.ChSeq}/{f.Bits - f.Export}b" + (f.Export > 0 ? $"(exp{f.Export})" : "")));
                if (m.Fragments.Count > 6) fragDesc += $" + {m.Fragments.Count - 6} more";
                var failBlocks = m.Blocks.Where(b => b.FailReason != GtBlockFailReason.None)
                    .Select(b =>
                    {
                        // nearest fragment boundary at or below the fail position
                        int prev = 0;
                        foreach (int o in offs) { if (o <= b.FailBit) prev = o; else break; }
                        return $"{b.FailReason}@{b.FailBit}(frag+{b.FailBit - prev})";
                    });
                lines.Add($"  ch{m.Ch} seq{m.ChSeq} bits={m.TotalBits} sna(attempt={m.SnaSkipAttempted},accept={m.SnaSkipAccepted},bits={m.SnaBits}) frags[{m.Fragments.Count}]: {fragDesc}");
                lines.Add($"    fails: {string.Join(", ", failBlocks)}");
            }

            // ── Stage 2 (2026-09-19) — update-group post-V3 property-stream decode ────
            // The client's ProcessBunch (sub_3F2A2A0) runs the content loop for delta
            // bunches too, and the Mode-B property loop reads [handle varint
            // (variable-width, Max=S+1+C)][NumPayloadBits][value] until exhaustion —
            // the fh-oracle-verified grammar (904/904). Decode each update group's
            // merged content with that grammar, Max pinned to the client's per-channel
            // range from the trace (the oracle's own S/C source, low-dword masked).
            // Channels without trace coverage use the schema default (count+1) and are
            // counted separately — the schema count excludes children, so it under-reads
            // the handle width on real captures (unreliable).
            var chMax = new Dictionary<int, int>();
            if (File.Exists(RealTracePath))
            {
                var (traceEvents, _) = ClientTraceReader.ParseFileWithStats(RealTracePath);
                int curTCh = -1;
                uint? curS = null, curC = null;
                foreach (var ev in traceEvents)
                {
                    if (ev.Kind == ClientTraceKind.BunchHeader)
                    {
                        if (curTCh >= 0 && curS is { } s && curC is { } c) chMax[curTCh] = (int)(s + 1 + c);
                        curTCh = ev.Channel.HasValue ? (int)ev.Channel.Value : -1;
                        curS = null; curC = null;
                        continue;
                    }
                    if (ev.Kind == ClientTraceKind.FhHandle && curTCh >= 0)
                    {
                        if (ev.RangeStart is { } rs) curS = rs;
                        if (ev.RangeCount is { } rc) curC = rc;
                    }
                }
                if (curTCh >= 0 && curS is { } s2 && curC is { } c2) chMax[curTCh] = (int)(s2 + 1 + c2);
            }
            var probeSchema = new ActorSchema { ClassName = "GrammarFitProbe" };
            var updFit = new List<(GtContentPath.GtMergedBunch M, string Outcome, string Why)>();
            foreach (GtContentPath.GtMergedBunch m in merged.Merged)
            {
                if (m.SnaSkipAccepted || m.MergedBytes is null) continue;
                bool hasMax = chMax.TryGetValue(m.Ch, out int mx);
                var (outcome0, why, entries, endBit) = FitDecode(m.MergedBytes, m.TotalBits, hasMax ? mx : 2);
                string outcome = !hasMax ? $"max-unknown/{outcome0}" : outcome0;
                updFit.Add((m, outcome, $"{(hasMax ? $"Max={mx}" : "Max=default2")} entries={entries} end={endBit}/{m.TotalBits}: {why}"));
            }
            lines.Add("");
            lines.Add("update-group post-V3 property-stream decode (fh-verified grammar, Stage 2):");
            lines.Add($"  decoded: {updFit.Count} of {merged.Merged.Count(m => !m.SnaSkipAccepted)} raw (trial-rejected) groups");
            var fitHisto = updFit.GroupBy(u => u.Outcome).OrderByDescending(g => g.Count())
                .Select(g => $"  {g.Key}: {g.Count()}");
            lines.AddRange(fitHisto);
            int tracedMax = updFit.Count(u => u.Outcome is "fit" or "near-fit" or "fail");
            int tracedFit = updFit.Count(u => u.Outcome is "fit" or "near-fit");
            lines.Add($"  trace-Max groups (grounded): {tracedMax}, fit+near-fit: {tracedFit} ({(tracedMax > 0 ? 100 * tracedFit / tracedMax : 0)}%)  <- near-fit = reader exhaustion at the buffer end (the client's read hits the same boundary)");
            lines.Add("  per-channel fit summary (trace-Max groups only):");
            foreach (var g in updFit.Where(u => u.Outcome is "fit" or "near-fit" or "fail")
                         .GroupBy(u => u.M.Ch).OrderBy(g => g.Count(u2 => u2.Outcome != "fail")))
            {
                int n = g.Count(), ok = g.Count(u => u.Outcome != "fail");
                string mxs = string.Join(",", g.Take(1).Select(u => u.Why.Split(' ')[0]));
                lines.Add($"    ch{g.Key}: {ok}/{n} ({mxs})");
            }
            lines.Add("  failing groups (first divergent entry):");
            foreach (var (m, outcome, why) in updFit.Where(u => u.Outcome.EndsWith("fail")))
                lines.Add($"    ch{m.Ch} pkt{m.FinalPktIdx} seq{m.ChSeq} bits={m.TotalBits} {why}");

            string outPath = ResolveRepoOutput("m7_redecode_scan.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(40)) output.WriteLine(l);
            Assert.True(true);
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
