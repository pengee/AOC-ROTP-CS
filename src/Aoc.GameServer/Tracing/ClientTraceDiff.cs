using System.Text;

namespace Aoc.GameServer.Tracing
{
    /// <summary>
    /// Per-run diff result: the GT reader's parse output vs the
    /// T2-traced client ground truth, under the Stage 6 v2 join
    /// (trace region Total ↔ GT bunch DeclaredBDB; per-block oracle =
    /// region pos-seq == GT block-start seq) and, when the trace carries
    /// per-bunch HDR identity events (2026-09-05 BP set), the v3 per-bunch
    /// identity join on (channel, ordinal). See
    /// <see cref="ClientTraceAligner"/> for the IDA evidence.
    /// </summary>
    public sealed class ClientTraceDiff
    {
        public int TotalBunches { get; set; }
        public int BunchAgreed { get; set; }
        public int BunchDisagreed => TotalBunches - BunchAgreed;
        public int TotalRegions { get; set; }
        public int RegionAgreed { get; set; }
        public int RegionDisagreed => TotalRegions - RegionAgreed;
        public int BdbMatchedRegions { get; set; }
        public List<ClientBunchAlignment> DisagreedBunches { get; } = new();
        public List<ClientRegionAlignment> DisagreedRegions { get; } = new();
        public int AlignedPackets { get; set; }
        public int MatchedPackets { get; set; }

        // Stage 6 v3 identity-join metrics (zero when IdentityJoinEnabled is false).
        public bool IdentityJoinEnabled { get; set; }
        public int TraceWindows { get; set; }
        public int WindowsMatched { get; set; }
        public int UnmatchedWindows { get; set; }
        public int TotalMatches { get; set; }
        // P2.0a (2026-09-13): the BDB oracle's real denominator — windows that carry a PB
        // Total (fragment initials/middles never fire ProcessBunch and have no verdict).
        public int PbBearingWindows { get; set; }
        public int PbBearingMatched { get; set; }
        public int ExportLenCompared { get; set; }
        public int ExportLenMatches { get; set; }
        public int SnaLenCompared { get; set; }
        public int SnaLenMatches { get; set; }
        public int SeqCrossCompared { get; set; }
        public int SeqCrossPass { get; set; }
        /// <summary>Constant positive client-vs-GT block-start deltas and their bunch counts (the prelude residual, e.g. the PC +40 SNA tail).</summary>
        public List<(int Delta, int Count)> TailShiftHistogram { get; set; } = new();
        /// <summary>Breakdown of which HdrBdb candidate offset matched GT DeclaredBDB (only meaningful when IdentityJoinEnabled).</summary>
        public int Bdb0Matches { get; set; }
        public int Bdb1Matches { get; set; }
        public int Bdb2Matches { get; set; }
        public int Bdb3Matches { get; set; }
        public int Bdb4Matches { get; set; }
        public int Bdb5Matches { get; set; }
        public int Fb0Matches { get; set; }
        public int Fb1Matches { get; set; }
        public int PbPreBlockMatches { get; set; }
        /// <summary>Matched windows whose PB entry Total (post-SetData FInBunch) equals GT DeclaredBDB — primary per-bunch BDB source.</summary>
        public int PbTotalMatches { get; set; }
        /// <summary>Matched windows with at least one RCP entry Total equal to GT DeclaredBDB — primary per-bunch BDB source.</summary>
        public int RcpTotalMatches { get; set; }

        public double BunchAgreementRate => TotalBunches == 0 ? 0.0 : (double)BunchAgreed / TotalBunches;
        public double RegionAgreementRate => TotalRegions == 0 ? 0.0 : (double)RegionAgreed / TotalRegions;
    }

    /// <summary>
    /// Computes the per-bunch + per-region agreement between the C#
    /// GT reader's parse output and the T2-traced client ground truth
    /// (Stage 6 v2 oracle).
    /// </summary>
    public static class ClientTraceDiffComputer
    {
        public static ClientTraceDiff Compute(ClientTraceAlignment alignment)
        {
            var diff = new ClientTraceDiff
            {
                AlignedPackets = alignment.AlignedPackets,
                MatchedPackets = alignment.MatchedPackets,
                BdbMatchedRegions = alignment.BdbMatchedRegions,
            IdentityJoinEnabled = alignment.IdentityJoinEnabled == 1,
            TraceWindows = alignment.TraceWindows,
            WindowsMatched = alignment.WindowsMatched,
            UnmatchedWindows = alignment.UnmatchedWindows,
            TotalMatches = alignment.TotalMatches,
            Bdb0Matches = alignment.Bdb0Matches,
            Bdb1Matches = alignment.Bdb1Matches,
            Bdb2Matches = alignment.Bdb2Matches,
            Bdb3Matches = alignment.Bdb3Matches,
            Bdb4Matches = alignment.Bdb4Matches,
            Bdb5Matches = alignment.Bdb5Matches,
            Fb0Matches = alignment.Fb0Matches,
            Fb1Matches = alignment.Fb1Matches,
            PbPreBlockMatches = alignment.PbPreBlockMatches,
            PbTotalMatches = alignment.PbTotalMatches,
            RcpTotalMatches = alignment.RcpTotalMatches,
            PbBearingWindows = alignment.PbBearingWindows,
            PbBearingMatched = alignment.PbBearingMatched,
            ExportLenCompared = alignment.ExportLenCompared,
            ExportLenMatches = alignment.ExportLenMatches,
            SnaLenCompared = alignment.SnaLenCompared,
            SnaLenMatches = alignment.SnaLenMatches,
            SeqCrossCompared = alignment.SeqCrossCompared,
            SeqCrossPass = alignment.SeqCrossPass,
            };
            var tailShifts = new Dictionary<int, int>();
            foreach (var b in alignment.Bunches)
            {
                diff.TotalBunches++;
                if (b.BunchAgree) diff.BunchAgreed++;
                else diff.DisagreedBunches.Add(b);
                if (b.TailShift > 0)
                    tailShifts[b.TailShift] = tailShifts.GetValueOrDefault(b.TailShift) + 1;
            }
            diff.TailShiftHistogram = tailShifts
                .OrderByDescending(kv => kv.Value)
                .Select(kv => (kv.Key, kv.Value))
                .ToList();
            foreach (var r in alignment.Regions)
            {
                diff.TotalRegions++;
                if (r.BlockMatched) diff.RegionAgreed++;
                else diff.DisagreedRegions.Add(r);
            }
            return diff;
        }

        public static string FormatReport(ClientTraceDiff diff, ClientTraceStats stats)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Stage 6 — Client trace diff (2026-09-06, v2 join) ===");
            sb.AppendLine();
            sb.AppendLine("Join: trace region Total ↔ GT bunch DeclaredBDB (the wire BDB field);");
            sb.AppendLine("      per-block oracle: region PosSeq (client block-header offsets within the");
            sb.AppendLine("      bunch data span) == GT per-block start sequence (relative to content start).");
            sb.AppendLine("Agreement is population-level: the trace has no per-bunch (Channel, ChSequence).");
            sb.AppendLine();
            sb.AppendLine("Per-bunch (every GT bunch in the fixture):");
            sb.AppendLine($"  total GT bunches        : {diff.TotalBunches}");
            sb.AppendLine($"  agreed (a trace region has its (BDB, seq)) : {diff.BunchAgreed} ({Pct(diff.BunchAgreed, diff.TotalBunches)}%)");
            sb.AppendLine($"  not observed in trace window              : {diff.BunchDisagreed} ({Pct(diff.BunchDisagreed, diff.TotalBunches)}%)");
            sb.AppendLine();
            sb.AppendLine("Per trace region (client's per-bunch content reads):");
            sb.AppendLine($"  total regions           : {diff.TotalRegions}");
            sb.AppendLine($"  BDB matches a GT bunch  : {diff.BdbMatchedRegions} ({Pct(diff.BdbMatchedRegions, diff.TotalRegions)}%)");
            sb.AppendLine($"  block-seq exact match   : {diff.RegionAgreed} ({Pct(diff.RegionAgreed, diff.TotalRegions)}%)");
            sb.AppendLine($"  BDB matched, seq mismatch (C# desync population) : {diff.BdbMatchedRegions - diff.RegionAgreed}");
            sb.AppendLine($"  Total not a fixture BDB (under-declared / header-misparse) : {diff.TotalRegions - diff.BdbMatchedRegions}");
            sb.AppendLine();
            if (diff.IdentityJoinEnabled)
            {
                sb.AppendLine("Stage 6 v3 identity join (per-bunch, trace has HDR identity events):");
                sb.AppendLine($"  trace windows (HDR)     : {diff.TraceWindows}");
                sb.AppendLine($"  GT bunches w/ window    : {diff.WindowsMatched}");
                sb.AppendLine($"  windows w/o GT bunch    : {diff.UnmatchedWindows}");
                sb.AppendLine("  per-bunch BDB oracle (2026-09-12: post-SetData sources — the HDR");
                sb.AppendLine("  merge-point Total is the channel buffer size, sess_3e428573):");
                sb.AppendLine($"  window BDB == DeclaredBDB : {diff.TotalMatches} of {diff.WindowsMatched} ({Pct(diff.TotalMatches, diff.WindowsMatched)}%)");
                sb.AppendLine($"    PB-bearing windows (the oracle's real denominator — fragment initials/middles never fire ProcessBunch): {diff.PbBearingMatched} of {diff.PbBearingWindows} ({Pct(diff.PbBearingMatched, diff.PbBearingWindows)}%)");
                sb.AppendLine($"    via PB entry Total      : {diff.PbTotalMatches}");
                sb.AppendLine($"    via RCP entry Total     : {diff.RcpTotalMatches}");
                sb.AppendLine($"    HDR candidate diagnostics: +0xD0={diff.Bdb0Matches}  +0xD8={diff.Bdb1Matches}  +0xDC={diff.Bdb2Matches}  +0xC0={diff.Bdb3Matches}  +0xC8={diff.Bdb4Matches}  +0xCC={diff.Bdb5Matches}  +0x7C={diff.Fb0Matches}  +0x174={diff.Fb1Matches}  PBpre={diff.PbPreBlockMatches}");
                sb.AppendLine($"  export span GT vs client: {diff.ExportLenMatches} of {diff.ExportLenCompared} compared");
                sb.AppendLine($"  SNA span GT vs client   : {diff.SnaLenMatches} of {diff.SnaLenCompared} compared");
                sb.AppendLine($"  CheckSeq cross-check    : {diff.SeqCrossPass} of {diff.SeqCrossCompared} reliable bunches");
                sb.AppendLine($"  tail-shift residuals (client block starts = GT starts + delta):");
                if (diff.TailShiftHistogram.Count == 0)
                    sb.AppendLine("    (none)");
                foreach (var (delta, count) in diff.TailShiftHistogram)
                    sb.AppendLine($"    delta={delta,5}  bunches={count}");
                sb.AppendLine();
            }
            sb.AppendLine("Trace event counts:");
            sb.AppendLine($"  total events          : {stats.Total}");
            sb.AppendLine($"  RCP entries           : {stats.RcpEntries}");
            sb.AppendLine($"  block payloads        : {stats.BlockPayloads}");
            sb.AppendLine($"  field headers         : {stats.FieldHeaders}");
            sb.AppendLine($"  apply blocks          : {stats.ApplyBlocks}");
            sb.AppendLine($"  bunch headers         : {stats.BunchHeaders}");
            sb.AppendLine($"  RepLayout walks       : {stats.RepLayoutWalks}");
            sb.AppendLine($"  engine DebugStrings   : {stats.EngineDebugStrings}");
            sb.AppendLine($"  other engine logs     : {stats.OtherEngineLogs}");
            sb.AppendLine($"  SetData calls         : {stats.SetDataCalls}");
            sb.AppendLine($"  unknown               : {stats.Unknown}");
            sb.AppendLine();
            sb.AppendLine("Packet coverage (T2 sent-order mapping, informational):");
            sb.AppendLine($"  P1 packets            : {diff.AlignedPackets}");
            sb.AppendLine($"  with >=1 agreed bunch : {diff.MatchedPackets} ({Pct(diff.MatchedPackets, diff.AlignedPackets)}%)");
            return sb.ToString();
        }

        private static string Pct(int n, int d) => d == 0 ? "0.0" : (100.0 * n / d).ToString("F1");
    }
}
