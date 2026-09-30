using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 6 P6.2b derivation diagnostic (exploratory — never hard-fails): decode the real
    /// pawn actor-open's A1 root property block (the fh-verified property grammar +
    /// PlayerPawnSchema) so the pawn emitter's rework carries the REAL property set — which
    /// handles the server sends at spawn and with what payload widths/values (our own values
    /// go into the emitter; the SET + grammar come from the capture, per the Option-2 rule).
    ///
    /// Ground truth (Phase 5 item 6): the pawn's true V3 = 7 blocks from the transform end
    /// (T=680): A1 root property block (672/681 bits) + 5 stably-named + 1 dynamic. This diag
    /// joins the pawn channels' spawn groups (the fragment-aware merged content, the
    /// 904/904-validated reassembly model) and decodes the A1 payload.
    ///
    /// Output: Debugging/output/pawn_a1_property_set.txt.
    /// </summary>
    [Collection("FullCorpus")]
    public class PawnA1PropertySetDiag
    {
        private readonly ITestOutputHelper _output;
        private readonly FullCorpusFixture _fixture;

        public PawnA1PropertySetDiag(FullCorpusFixture fixture, ITestOutputHelper output)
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

        [Fact]
        public void Diag_PawnA1RootPropertySet()
        {
            ReplayData replay = _fixture.Replay;
            var mergedResult = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, mergedResult);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== Pawn A1 root property set (Phase 6 P6.2b derivation) ===");

            ActorSchema pawnSchema = PlayerPawnSchema.Build();
            sb.AppendLine($"pawn schema roots: {pawnSchema.RootProperties.Count} (MaxHandle = {PlayerPawnSchema.MaxHandle})");

            // P6.2 increment 2: the client trace's FH handle events for the pawn channels
            // (RangeStart/RangeCount) — Max = S+1+C per run, joined by run.Total to blocks.
            var pawnFhMax = new List<(int total, int max)>();
            int curFhTotal = 0;
            string tracePath = Path.Combine(RepoRoot, "ClientLogs", "x64dbg_TraceExecLogger.txt");
            if (File.Exists(tracePath))
            {
                var (traceEvents, _) = Aoc.GameServer.Tracing.ClientTraceReader.ParseFileWithStats(tracePath);
                int curCh = -1;
                uint? s = null, c = null;
                ulong? pendH = null;
                foreach (var ev in traceEvents)
                {
                    if (ev.Kind == Aoc.GameServer.Tracing.ClientTraceKind.BunchHeader)
                    {
                        if (curCh >= 0 && s is { } s2 && c is { } c2)
                            pawnFhMax.Add((curFhTotal, (int)(s2 + 1 + c2)));
                        curCh = ev.Channel.HasValue ? (int)ev.Channel.Value : -1;
                        s = null; c = null; curFhTotal = 0;
                        continue;
                    }
                    if (ev.Kind == Aoc.GameServer.Tracing.ClientTraceKind.FhHandle && curCh >= 0)
                    {
                        if (ev.RangeStart is { } rs) s = rs;
                        if (ev.RangeCount is { } rc) c = rc;
                        pendH = ev.Handle;
                        continue;
                    }
                    if (ev.Kind == Aoc.GameServer.Tracing.ClientTraceKind.FhPayload && ev.Total.HasValue && pendH.HasValue && curCh is 78 or 94 or 111)
                    {
                        curFhTotal = (int)ev.Total.Value;
                        pendH = null;
                    }
                }
            }

            foreach (int ch in new[] { 78, 94, 111 })
            {
                var groups = mergedResult.Merged.Where(m => m.Ch == ch).OrderBy(m => m.ChSeq).ToList();
                if (groups.Count == 0)
                {
                    sb.AppendLine($"--- ch{ch}: no merged groups");
                    continue;
                }

                // The SPAWN group = the earliest (the SNA-carrying open).
                var spawn = groups[0];
                sb.AppendLine($"--- ch{ch}: groups={groups.Count}; spawn group ChSeq={spawn.ChSeq} totalBits={spawn.TotalBits} blocks={spawn.Blocks.Count} snaBits={spawn.SnaBits} fails={spawn.FailCount}");
                foreach (var b in spawn.Blocks.Take(8))
                    sb.AppendLine($"    blk{b.BlockIdx} payload={b.PayloadBits} fail={b.FailReason}@{b.FailBit} type={b.Type} stably={b.StablyNamed} obj={b.SubGuidObjectId:x}");

                // The A1 = the first ActorRootRepLayout block; its payload = BlockPayloads[BlockIdx].
                int a1Idx = spawn.Blocks.FindIndex(b => b.Type == ContentBlockReader.BlockType.ActorRootRepLayout);
                if (a1Idx < 0 || spawn.BlockPayloads.Count <= a1Idx || spawn.BlockPayloads[a1Idx] is not byte[] payload)
                {
                    sb.AppendLine($"    A1 payload: NOT CAPTURED (a1 block idx = {(a1Idx >= 0 ? a1Idx.ToString() : "none")})");
                    continue;
                }

                sb.AppendLine($"    A1 payload: {payload.Length} bytes ({payload.Length * 8} bits; declared {spawn.Blocks[a1Idx].PayloadBits})");
                var reader = new Ue5BitReader(payload, payload.Length * 8);
                var props = PropertyValueDecoder.DecodeRepLayout(ref reader, pawnSchema, payload.Length * 8, PlayerPawnSchema.MaxHandle);
                if (props is null)
                {
                    sb.AppendLine("    decode: NULL (no properties)");
                    continue;
                }

                sb.AppendLine($"    decode: {props.Count} properties, reader end={reader.Position}/{payload.Length * 8} overflow={reader.Overflowed}");
                foreach (var p in props)
                    sb.AppendLine($"      H{p.Handle} {p.Name} [{p.TypeName}] = {p.Value}");

                // P6.2 increment 2 (2026-09-29): the 5 component sub-object blocks + the
                // dynamic block, decoded with the fh-verified grammar. Per-block Max from
                // the client trace's FH handle events (RangeStart/RangeCount, Max = S+1+C)
                // joined to blocks by payload size (run.Total == block PayloadBits).
                foreach (var b in spawn.Blocks)
                {
                    if (b.BlockIdx == a1Idx || b.PayloadBits <= 0) continue;
                    if (spawn.BlockPayloads.Count <= b.BlockIdx || spawn.BlockPayloads[b.BlockIdx] is not byte[] bpay)
                    {
                        sb.AppendLine($"    blk{b.BlockIdx} payload={b.PayloadBits}: NOT CAPTURED");
                        continue;
                    }
                    int mx = PlayerPawnSchema.MaxHandle;
                    var maxRun = pawnFhMax.FirstOrDefault(kv => kv.total == b.PayloadBits);
                    if (maxRun.max > 0) mx = maxRun.max;
                    var breader = new Ue5BitReader(bpay, bpay.Length * 8);
                    var bprops = PropertyValueDecoder.DecodeRepLayout(ref breader, pawnSchema, bpay.Length * 8, mx);
                    if (bprops is null)
                    {
                        sb.AppendLine($"    blk{b.BlockIdx} payload={b.PayloadBits} (Max={mx}{(maxRun.max > 0 ? " trace" : " schema")}): decode NULL");
                        continue;
                    }
                    string tr = maxRun.max > 0 ? " trace" : " schema";
                    sb.AppendLine($"    blk{b.BlockIdx} payload={b.PayloadBits} (Max={mx}{tr}): {bprops.Count} properties, end={breader.Position}/{bpay.Length * 8} overflow={breader.Overflowed}");
                    foreach (var p in bprops.Take(12))
                        sb.AppendLine($"      H{p.Handle} {p.Name} [{p.TypeName}] = {p.Value}");
                }
            }

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "pawn_a1_property_set.txt");
            File.WriteAllText(outPath, sb.ToString());
            _output.WriteLine($"report: {outPath}");
            _output.WriteLine(sb.ToString());

            Assert.True(true);
        }
    }
}
