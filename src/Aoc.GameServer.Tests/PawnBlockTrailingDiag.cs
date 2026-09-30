using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 6 P6.2 — trailing-region derivation (exploratory, never hard-fails).
    ///
    /// The pawn spawn's 7 blocks decode PARTIALLY under the fh grammar with Max=31
    /// (A1: end=297/672 ch78; blk1: 329/536; ...) — before the emitter rewrite, pin
    /// down what occupies each block's trailing bits:
    ///   (a) the client trace's FH events for windows whose payload Total matches the
    ///       block sizes — the client's exact handle/payload read sequence + the S/C
    ///       range (Max = S+1+C);
    ///   (b) the replay-side Max sweep (31/63/127/255/1032) — which Max yields an
    ///       exhaustion-clean decode;
    ///   (c) the trailing-bit scan — zeros (padding) vs non-zero content after the
    ///       decode's end.
    ///
    /// Output: Debugging/output/pawn_block_trailing.txt.
    /// </summary>
    [Collection("FullCorpus")]
    public class PawnBlockTrailingDiag
    {
        private readonly ITestOutputHelper _output;
        private readonly FullCorpusFixture _fixture;

        public PawnBlockTrailingDiag(FullCorpusFixture fixture, ITestOutputHelper output)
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

        private const int BlockA1 = 672;
        private static readonly int[] BlockSizes = { 672, 529, 153, 241, 18, 202, 1563 };

        [Fact]
        public void Diag_PawnBlockTrailingRegions()
        {
            ReplayData replay = _fixture.Replay;
            var mergedResult = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, mergedResult);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== Pawn block trailing regions (Phase 6 P6.2) ===");
            ActorSchema pawnSchema = PlayerPawnSchema.Build();

            // ── (a) the client trace's FH evidence for the pawn channels ──
            string tracePath = Path.Combine(RepoRoot, "ClientLogs", "x64dbg_TraceExecLogger.txt");
            var fhBySize = new Dictionary<(int Ch, int Total), List<string>>();
            var fieldHeaderBySize = new Dictionary<(int Ch, int Total), List<string>>();
            if (File.Exists(tracePath))
            {
                var (traceEvents, _) = ClientTraceReader.ParseFileWithStats(tracePath);
                int curCh = -1;
                ulong? s = null, c = null;
                ulong? pendH = null;
                int pendPos = 0;
                var curFh = new List<string>();
                var curFieldHeaderPos = new List<int>();
                void CloseWindow()
                {
                    if (curCh is 78 or 94 or 111 && curFh.Count > 0)
                    {
                        foreach (string line in curFh)
                        {
                            var m = System.Text.RegularExpressions.Regex.Match(line, @"total=(\d+)");
                            if (m.Success && int.TryParse(m.Groups[1].Value, out int t)
                                && BlockSizes.Contains(t))
                            {
                                var key = (curCh, t);
                                if (!fhBySize.TryGetValue(key, out var list))
                                    fhBySize[key] = list = new List<string>();
                                if (list.Count < 40) list.Add($"Max={(s is { } s2 && c is { } c2 ? (s2 + 1 + c2).ToString() : "?")} | {line}");
                            }
                        }
                    }
                    if (curCh is 78 or 94 or 111 && curFieldHeaderPos.Count > 0)
                    {
                        // group by the window's distinct totals (the FieldHeader total = the
                        // block payload size the reader is bounded by)
                        foreach (var g in curFieldHeaderPos.GroupBy(_ => 0))
                        {
                            // attach to each distinct total seen in this window via FH events;
                            // if none, log under the raw totals seen in FieldHeader events
                            var key = (curCh, -1);
                            if (!fieldHeaderBySize.TryGetValue(key, out var list))
                                fieldHeaderBySize[key] = list = new List<string>();
                            if (list.Count < 60)
                                list.Add($"FH-pos[{string.Join(",", curFieldHeaderPos.Take(24))}{(curFieldHeaderPos.Count > 24 ? "…" : "")}] n={curFieldHeaderPos.Count}");
                        }
                    }
                    curFh.Clear();
                    curFieldHeaderPos.Clear();
                }
                foreach (var ev in traceEvents)
                {
                    if (ev.Kind == ClientTraceKind.BunchHeader)
                    {
                        CloseWindow();
                        curCh = ev.Channel.HasValue ? (int)ev.Channel.Value : -1;
                        s = null; c = null;
                        continue;
                    }
                    if (curCh is not (78 or 94 or 111)) continue;
                    if (ev.Kind == ClientTraceKind.FieldHeader)
                    {
                        if (ev.Pos.HasValue) curFieldHeaderPos.Add((int)ev.Pos.Value);
                        continue;
                    }
                    if (ev.Kind == ClientTraceKind.FhHandle && ev.Handle.HasValue)
                    {
                        pendH = ev.Handle;
                        pendPos = (int)(ev.Pos ?? 0);
                        if (ev.RangeStart is { } rs) s = rs;
                        if (ev.RangeCount is { } rc) c = rc;
                        continue;
                    }
                    if (ev.Kind == ClientTraceKind.FhPayload && ev.NumBits.HasValue && pendH.HasValue)
                    {
                        curFh.Add($"H={pendH} pos={pendPos} P={ev.NumBits} total={ev.Total} prop={ev.Prop}");
                        pendH = null;
                    }
                }
                CloseWindow();
            }

            sb.AppendLine();
            sb.AppendLine("── (a2) client FieldHeader pos sequences per pawn window (all totals) ──");
            foreach (var kvp in fieldHeaderBySize.OrderBy(k => k.Key.Ch).Take(40))
            {
                foreach (string line in kvp.Value.Take(8))
                    sb.AppendLine($"  ch{kvp.Key.Ch}: {line}");
            }

            sb.AppendLine();
            sb.AppendLine("── (a) client FH evidence per (channel, block size) ──");
            foreach (var kvp in fhBySize.OrderBy(k => k.Key.Ch).ThenBy(k => k.Key.Total))
            {
                sb.AppendLine($"  ch{kvp.Key.Ch} total={kvp.Key.Total}: {kvp.Value.Count} events (first shown)");
                foreach (string line in kvp.Value.Take(14))
                    sb.AppendLine($"    {line}");
            }

            // ── (b)+(c) replay-side: per-block Max sweep + trailing-bit scan ──
            sb.AppendLine();
            sb.AppendLine("── (b)(c) replay blocks: Max sweep + trailing-bit scan ──");
            foreach (int ch in new[] { 78, 94, 111 })
            {
                var spawn = mergedResult.Merged.Where(m => m.Ch == ch).OrderBy(m => m.ChSeq).FirstOrDefault();
                if (spawn is null || spawn.BlockPayloads.Count == 0)
                {
                    sb.AppendLine($"--- ch{ch}: no spawn group");
                    continue;
                }
                sb.AppendLine($"--- ch{ch}: spawn ChSeq={spawn.ChSeq} totalBits={spawn.TotalBits} snaBits={spawn.SnaBits}");
                foreach (var b in spawn.Blocks)
                {
                    if (spawn.BlockPayloads.Count <= b.BlockIdx || spawn.BlockPayloads[b.BlockIdx] is not byte[] pay)
                        continue;
                    int declared = b.PayloadBits;
                    sb.AppendLine($"  blk{b.BlockIdx} {b.Type} declared={declared} bytes={pay.Length}");

                    // (b) Max sweep
                    foreach (int mx in new[] { 31, 63, 127, 255, 1032 })
                    {
                        var rd = new Ue5BitReader(pay, pay.Length * 8);
                        var props = PropertyValueDecoder.DecodeRepLayout(ref rd, pawnSchema, declared, mx);
                        int n = props?.Count ?? 0;
                        string tail = props is null ? "-" : $"last=H{props[^1].Handle}";
                        sb.AppendLine($"    Max={mx}: props={n} end={rd.Position}/{declared} overflow={rd.Overflowed} {tail}");
                    }

                    // (c) trailing-bit scan at the Max=31 decode end
                    var rd31 = new Ue5BitReader(pay, pay.Length * 8);
                    var props31 = PropertyValueDecoder.DecodeRepLayout(ref rd31, pawnSchema, declared, 31);
                    int end31 = rd31.Position;
                    int nz = 0, firstNz = -1;
                    for (int i = end31; i < declared && i < pay.Length * 8; i++)
                    {
                        if ((pay[i >> 3] >> (i & 7) & 1) != 0) { nz++; if (firstNz < 0) firstNz = i; }
                    }
                    sb.AppendLine($"    trailing after Max=31 decode end {end31}: nonzero={nz} firstNz={firstNz}");
                    if (nz > 0 && firstNz >= 0)
                    {
                        // dump 96 bits from the first non-zero as a bit string
                        var bits = new System.Text.StringBuilder();
                        for (int i = firstNz; i < Math.Min(firstNz + 96, declared) && i < pay.Length * 8; i++)
                            bits.Append((pay[i >> 3] >> (i & 7) & 1) != 0 ? '1' : '0');
                        sb.AppendLine($"      bits@{firstNz}: {bits}");
                        // hex dump of the byte range
                        int b0 = firstNz >> 3, b1 = Math.Min((declared + 7 >> 3) - 1, (firstNz + 96 >> 3));
                        var hex = new System.Text.StringBuilder();
                        for (int i = b0; i <= b1; i++) hex.Append($"{pay[i]:X2}");
                        sb.AppendLine($"      hex[{b0}..{b1}]: {hex}");
                    }
                }
            }

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "pawn_block_trailing.txt");
            File.WriteAllText(outPath, sb.ToString());
            _output.WriteLine($"report: {outPath}");
            foreach (string line in sb.ToString().Split('\n').Take(30)) _output.WriteLine(line.TrimEnd());
            Assert.True(true);
        }
    }
}
