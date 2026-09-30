using System.Text;
using System.Text.Json;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 6 P6.1a diagnostic (exploratory — never hard-fails on corpus specifics): the
    /// 56-fixture FastArray alternate-shape residual vs the REASSEMBLED content.
    ///
    /// The FastArrayCarveDiag fixtures are per-bunch chunks (<see cref="BunchFramingWalker"/>),
    /// but the seq956-family deltas ride REASSEMBLED fragment groups (m7_redecode_scan.txt:
    /// ch16 seq956 = a 3-fragment merged group) — a mid-fragment is a mid-stream slice, so the
    /// delta is not contiguous in the carved fixture. This diag joins each ground-truth-keyed
    /// StatInt32InstRep group (Debugging/output/fa_expected_model.json) to the fragment-aware
    /// merged content (<see cref="GtContentPath.WalkReplay(ReplayData, GtMergedResult)"/>, the
    /// 904/904-validated reassembly model), re-runs the 128-bit run locator on the reassembled
    /// buffer, and for every still-missing group dumps the buffer + the first-key hit scan +
    /// the merged group's structure (SNA accepted/bits, fragment list, block count).
    ///
    /// Output: Debugging/output/fa_merged_residual.txt (+ REASM2_*.bin dumps under
    /// Debugging/output/fastarray_delta/ for the still-missing groups).
    /// </summary>
    [Collection("FullCorpus")]
    public class FastArrayMergedResidualDiag
    {
        private readonly ITestOutputHelper _output;
        private readonly FullCorpusFixture _fixture;

        public FastArrayMergedResidualDiag(FullCorpusFixture fixture, ITestOutputHelper output)
        {
            _fixture = fixture;
            _output = output;
        }

        private static string RepoRoot
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                {
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    {
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return d.FullName;
                    }
                }

                return AppContext.BaseDirectory;
            }
        }

        private static string ModelPath => Path.Combine(RepoRoot, "Debugging", "output", "fa_expected_model.json");

        private static string DeltasModelPath => Path.Combine(RepoRoot, "Debugging", "output", "fa_expected_model_deltas.json");

        private static string DeltaDir => Path.Combine(RepoRoot, "Debugging", "output", "fastarray_delta");

        private sealed record ExpectedGroup(int Ch, int Seq, string Prop, uint NumChanged, uint NumDeleted,
            uint? ElementCount, List<uint> ElementIds);

        private static List<ExpectedGroup> LoadGroundTruth(string path)
        {
            var doc = JsonDocument.Parse(File.ReadAllText(path));
            var list = new List<ExpectedGroup>();
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var ids = new List<uint>();
                foreach (var id in e.GetProperty("element_ids").EnumerateArray())
                    ids.Add(id.GetUInt32());
                list.Add(new ExpectedGroup(
                    e.GetProperty("ch").GetInt32(),
                    e.GetProperty("seq").GetInt32(),
                    e.GetProperty("prop").GetString()!,
                    e.GetProperty("num_changed").GetUInt32(),
                    e.GetProperty("num_deletes").GetUInt32(),
                    e.TryGetProperty("element_count", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetUInt32() : null,
                    ids));
            }

            return list;
        }

        private static uint ReadUInt32Le(byte[] data, int bitPos)
        {
            uint v = 0;
            for (int i = 0; i < 32; i++)
            {
                int bit = (data[(bitPos + i) >> 3] >> ((bitPos + i) & 7)) & 1;
                v |= (uint)bit << i;
            }

            return v;
        }

        [Fact]
        public void Diag_MergedPerDeltaGate_LocateAndReencode()
        {
            if (!File.Exists(DeltasModelPath))
            {
                _output.WriteLine("SKIP: per-delta ground truth not found (run Debugging/fa_distill.py)");
                return;
            }

            var deltas = LoadGroundTruth(DeltasModelPath)
                .Where(g => g.Prop == "StatInt32InstRep" && g.NumChanged > 0 && g.ElementIds.Count > 0)
                .ToList();

            ReplayData replay = _fixture.Replay;
            var mergedResult = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, mergedResult);
            var mergedById = new Dictionary<(int Ch, int Seq), GtContentPath.GtMergedBunch>();
            foreach (var mb in mergedResult.Merged)
            {
                if (mb.MergedBytes is not null)
                    mergedById.TryAdd((mb.Ch, mb.ChSeq), mb);
            }

            var plainById = new Dictionary<(int Ch, int Seq), byte[]>();
            foreach (var pkt in replay.Packets)
            {
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    byte[] content = new byte[(chunk.ContentBitCount + 7) >> 3];
                    for (int i = 0; i < chunk.ContentBitCount; i++)
                    {
                        int src = chunk.ContentStartBit + i;
                        if ((pkt.Raw[src >> 3] >> (src & 7) & 1) != 0)
                            content[i >> 3] |= (byte)(1 << (i & 7));
                    }

                    plainById.TryAdd((chunk.Channel, chunk.ChSeq), content);
                }
            }

            int located = 0, exact = 0;
            var misses = new List<string>();
            var mismatches = new List<string>();
            var positions = new List<string>();
            foreach (var g in deltas)
            {
                byte[]? content = null;
                GtContentPath.GtMergedBunch? mb = null;
                if (!mergedById.TryGetValue((g.Ch, g.Seq), out var foundMb) || foundMb.MergedBytes is null)
                {
                    if (!plainById.TryGetValue((g.Ch, g.Seq), out var plain))
                    {
                        misses.Add($"ch{g.Ch}_seq{g.Seq}#{g.ElementIds[0]}..: no content");
                        continue;
                    }

                    content = plain;
                }
                else
                {
                    mb = foundMb;
                    content = foundMb.MergedBytes;
                }

                var delta = FastArrayDeltaReader.LocateAndDecode(content, g.ElementIds, g.NumChanged, g.ElementCount);
                if (delta is null)
                {
                    misses.Add($"ch{g.Ch}_seq{g.Seq} nc={g.NumChanged} keys=[{g.ElementIds[0]},{g.ElementIds[1]},..]: run not located");
                    continue;
                }

                located++;
                if (mb is not null)
                    positions.Add($"ch{g.Ch}_seq{g.Seq}: run@{delta.RegionStartBit} snaBits={mb.SnaBits} runAfterSna={delta.RegionStartBit - mb.SnaBits}");
                var emit = FastArrayDeltaWriter.Write(delta);
                if (BitsEqual(content, delta.RegionStartBit, emit, delta.BitsConsumed))
                    exact++;
                else
                    mismatches.Add($"ch{g.Ch}_seq{g.Seq}");
            }

            _output.WriteLine($"per-delta merged gate: located {located}/{deltas.Count}, bit-exact {exact}/{located}");
            foreach (var p in positions.Take(40))
                _output.WriteLine("  " + p);
            foreach (var m in misses.Take(20))
                _output.WriteLine("  MISS " + m);
            foreach (var m in mismatches.Take(20))
                _output.WriteLine("  MISMATCH " + m);

            // P6.1b: for the located groups whose merged walk has PayloadZero blocks, dump the
            // GT block list + the FA run position — is the pz block the V3 walk hitting the
            // FA-delta region, or an independent walk artifact?
            _output.WriteLine("P6.1b — located groups with PayloadZero blocks in the merged walk:");
            int dumped = 0;
            foreach (var g in deltas)
            {
                if (!mergedById.TryGetValue((g.Ch, g.Seq), out var foundMb) || foundMb.MergedBytes is null)
                    continue;
                var pz = foundMb.Blocks.Where(b => b.FailReason == GtBlockFailReason.PayloadZero).ToList();
                if (pz.Count == 0 || dumped >= 12)
                    continue;
                dumped++;
                _output.WriteLine($"  ch{g.Ch}_seq{g.Seq}: blocks={foundMb.Blocks.Count} pz={pz.Count} snaBits={foundMb.SnaBits}");
                foreach (var b in foundMb.Blocks.Take(12))
                    _output.WriteLine($"    blk{b.BlockIdx} payload={b.PayloadBits} fail={b.FailReason}@{b.FailBit} type={b.Type} obj={b.SubGuidObjectId:x}");
            }

            // The Phase-6 P6.1a gate (measured 2026-09-28): 163 of 164 per-delta keyed
            // StatInt32InstRep groups locate in the REASSEMBLED content and all 163 located
            // re-encode BIT-EXACT — the carved-fixture "alternate-shape" family dissolved (the
            // deltas ride reassembled fragment groups; a carved per-bunch chunk is a mid-stream
            // slice). The 1 miss is NAMED: ch19_seq983's nc=335 delta = 331 elements at the
            // verified 128-bit shape + a 4-element tail at 192-bit stride (keys 668/390/669/670;
            // byte evidence in Debugging/output/fa_merged_residual.txt + the REASM2 dump) — the
            // tail's middle-field encoding (full-GUID variant candidate) is the named residual.
            Assert.True(located >= 163, $"located {located}/{deltas.Count} — below the measured Phase-6 baseline");
            Assert.True(exact == located, $"bit-exact {exact}/{located} — a located region failed to re-encode");
        }

        private static bool BitsEqual(byte[] capture, int startBit, byte[] emit, int bitCount)
        {
            int fullBytes = bitCount / 8;
            for (int i = 0; i < fullBytes; i++)
            {
                int bit = startBit + i * 8;
                byte cb = 0;
                for (int b = 0; b < 8; b++)
                    cb |= (byte)(((capture[(bit + b) >> 3] >> ((bit + b) & 7)) & 1) << b);
                if (cb != emit[i])
                    return false;
            }

            int rem = bitCount % 8;
            if (rem == 0)
                return true;

            int tailBit = startBit + fullBytes * 8;
            for (int b = 0; b < rem; b++)
            {
                int cbit = (capture[(tailBit + b) >> 3] >> ((tailBit + b) & 7)) & 1;
                int ebit = (emit[fullBytes] >> b) & 1;
                if (cbit != ebit)
                    return false;
            }

            return true;
        }

        [Fact]
        public void Diag_MergedResidualFamily_LocateAndDump()
        {
            if (!File.Exists(ModelPath))
            {
                _output.WriteLine("SKIP: ground truth not found");
                return;
            }

            var corpus = LoadGroundTruth(ModelPath)
                .Where(g => g.Prop == "StatInt32InstRep" && g.ElementIds.Count > 0)
                .ToList();

            ReplayData replay = _fixture.Replay;
            var mergedResult = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, mergedResult);

            // (ch, finalChSeq) -> merged group. The reassembled seq = the LAST fragment's seq.
            var mergedById = new Dictionary<(int Ch, int Seq), GtContentPath.GtMergedBunch>();
            foreach (var mb in mergedResult.Merged)
                mergedById.TryAdd((mb.Ch, mb.ChSeq), mb);

            // Plain (non-fragment) bunch content fallback — the carve's own framing.
            var plainById = new Dictionary<(int Ch, int Seq), byte[]>();
            foreach (var pkt in replay.Packets)
            {
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    byte[] content = new byte[(chunk.ContentBitCount + 7) >> 3];
                    for (int i = 0; i < chunk.ContentBitCount; i++)
                    {
                        int src = chunk.ContentStartBit + i;
                        if ((pkt.Raw[src >> 3] >> (src & 7) & 1) != 0)
                            content[i >> 3] |= (byte)(1 << (i & 7));
                    }

                    plainById.TryAdd((chunk.Channel, chunk.ChSeq), content);
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== FastArray merged-residual diag (Phase 6 P6.1a) ===");
            sb.AppendLine($"keyed StatInt32InstRep groups: {corpus.Count}");
            sb.AppendLine($"merged groups: {mergedResult.Merged.Count} (fragments {mergedResult.FragmentBunches})");
            sb.AppendLine($"plain bunches indexed: {plainById.Count}");

            int locatedPlain = 0, locatedMerged = 0, noContent = 0;
            var residual = new List<(ExpectedGroup G, byte[] Content, string Source, GtContentPath.GtMergedBunch? Mb)>();
            foreach (var g in corpus)
            {
                byte[]? content = null;
                string source = "none";
                GtContentPath.GtMergedBunch? mb = null;
                if (mergedById.TryGetValue((g.Ch, g.Seq), out var foundMb) && foundMb.MergedBytes is not null)
                {
                    mb = foundMb;
                    content = foundMb.MergedBytes;
                    source = "merged";
                }
                else if (plainById.TryGetValue((g.Ch, g.Seq), out var plain))
                {
                    content = plain;
                    source = "plain";
                }

                if (content is null)
                {
                    noContent++;
                    sb.AppendLine($"  ch{g.Ch}_seq{g.Seq}: NO content (not merged, not a plain bunch)");
                    continue;
                }

                var delta = FastArrayDeltaReader.LocateAndDecode(content, g.ElementIds, g.NumChanged, g.ElementCount);
                if (delta is not null)
                {
                    if (source == "merged") locatedMerged++;
                    else locatedPlain++;
                    continue;
                }

                residual.Add((g, content, source, mb));
            }

            sb.AppendLine($"located: plain={locatedPlain} merged={locatedMerged}; still-missing={residual.Count}; no-content={noContent}");
            sb.AppendLine();

            string outDir = DeltaDir;
            Directory.CreateDirectory(outDir);
            var hitHistogram = new SortedDictionary<int, int>();
            foreach (var (g, content, source, mb) in residual)
            {
                int nbits = content.Length * 8;
                sb.AppendLine($"--- ch{g.Ch}_seq{g.Seq} src={source} bits={nbits} nc={g.NumChanged} nd={g.NumDeleted} cnt={g.ElementCount?.ToString() ?? "?"} keys=[{string.Join(',', g.ElementIds)}]");
                if (mb is not null)
                {
                    sb.AppendLine($"    merged: totalBits={mb.TotalBits} init={mb.InitCount} mid={mb.MiddleCount} exportBits={mb.ExportBitsTotal} blocks={mb.Blocks.Count} fails={mb.FailCount} snaAttempted={mb.SnaSkipAttempted} snaAccepted={mb.SnaSkipAccepted} snaBits={mb.SnaBits} frags={mb.Fragments.Count}");
                }

                // First-key scan: every bit offset where key[0] appears as a u32 LE.
                var hits = new List<int>();
                uint key0 = g.ElementIds[0];
                for (int start = 0; start + 32 <= nbits && hits.Count < 24; start++)
                {
                    if (ReadUInt32Le(content, start) == key0)
                        hits.Add(start);
                }

                hitHistogram[Math.Min(hits.Count, 24)] = hitHistogram.TryGetValue(Math.Min(hits.Count, 24), out var v) ? v + 1 : 1;
                sb.AppendLine($"    key0={key0} u32-LE hits: {(hits.Count == 0 ? "NONE" : string.Join(',', hits))}");
                if (mb is not null && mb.SnaSkipAccepted && mb.SnaBits > 0)
                {
                    var relHits = hits.Select(h => h - mb.SnaBits).Where(h => h >= 0).Take(8).ToList();
                    sb.AppendLine($"    key0 hits relative to SNA end ({mb.SnaBits}): {(relHits.Count == 0 ? "none" : string.Join(',', relHits))}");
                }

                string dumpPath = Path.Combine(outDir, $"REASM2_StatInt32InstRep_ch{g.Ch}_seq{g.Seq}.bin");
                File.WriteAllBytes(dumpPath, content);
            }

            sb.AppendLine();
            sb.AppendLine("key0-hit-count histogram (capped at 24): " +
                string.Join(", ", hitHistogram.Select(kv => $"{kv.Key} hits: {kv.Value} groups")));

            string reportPath = Path.Combine(RepoRoot, "Debugging", "output", "fa_merged_residual.txt");
            File.WriteAllText(reportPath, sb.ToString());
            _output.WriteLine($"report: {reportPath}");
            _output.WriteLine(sb.ToString());

            Assert.True(true);
        }
    }
}
