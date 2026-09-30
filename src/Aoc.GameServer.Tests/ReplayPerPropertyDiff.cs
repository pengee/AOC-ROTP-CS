// P2.1 + P2.3 (2026-09-13, Grammar Completion plan Phase 2) — per-property diff.
//
// P2.1 (v3 positional form): the client's FieldHeader block-total runs vs the GT walk's
// block PayloadBits sequence per (channel, ordinal) window.
//
// P2.3 (v4 capture): the client's FH handle/payload BPs give the per-property wire
// sequence (handle, payloadBits, valueStart, FProperty*) grouped per block. The GT
// mirror re-decodes each block's payload with the ReadPropertyChangeHeader grammar,
// using the client's exact bounded-read Max = S+1+C (captured per-channel range,
// 2026-09-16). Pre-S/C traces fall back to the wire-derived bound (the handle reads'
// bit widths bound Max — the break condition mask*2+value >= Max at the final bit
// gives Max ≤ 2^w+V; the previous bit's non-break gives Max ≥ 2^(w-1)+V' + 1;
// intersected over the block).
// First divergence per window + cause class (pos-chain / npb-size / overrun /
// tail-open / mirror-pos-missing / prefix-width / handle / handle0 / payloadBits /
// no-payload / gt-block-missing).
//
// The FH handle/payload BPs fire only on sub_3F2DC60's Mode B (legacy range) branch
// (trace: 363 pairs vs 1303 FieldHeader entries), so Mode A blocks and property-less
// blocks have no FH events, and a block can carry a leading (and trailing) region of
// Mode A properties before/after the logged Mode B ones. Runs therefore join to GT
// payload blocks IN ORDER BY SIZE (run TotalBits == GT PayloadBits), and client
// events join to the GT mirror decode BY VALUE-START POSITION (the mirror decodes the
// whole wire stream from bit 0 — the header grammar is mode-independent); unmatched
// GT blocks/mirror entries are absent evidence (Mode A), not divergence. The first
// client event is unanchored (stream start != 0); its handle is recovered from the
// matched mirror entry's entry-start width. Single-event runs WITHOUT a range
// (pre-S/C traces) verify tail closure + NPB encoding size only (handle unanchored)
// and count as agreement-tail-only; with S/C they get a full mirror decode.
//
// P2.3b (2026-09-14, superseded 2026-09-16): the v4 FH-handle BP's H field read 0
// because H={d:[r15]} read the caller's out-slot (resolved only at 0x3F2E174);
// fixed to [rbp+0x77] (the function's own arg slot). The 2026-09-16 full-corpus
// capture carries the fixed H plus the per-channel range S=[rbx] / C=[rbx+0x28]
// (first node of sub_3F2DC60's Mode B range list; x64dbg reads 8 bytes, so the
// parser masks H/S/C to the low dword). Max resolution now PREFERs the exact
// client Max = S+1+C over the wire-derived anchored bound (the latter remains the
// fallback for pre-S/C traces, and a cross-check flags derived < exact as
// max-mismatch — it has not fired on any of the 904 full-corpus windows).
// Handles for event 0 are still recovered from the matched mirror entry's
// entry-start width; events 1..N-1 from the tail-anchor chain as before.
//
// Merged fragment groups: windows whose GT bunch is a merged final compare against the
// reassembled buffers (GtContentPath.WalkReplay's merged pass). Non-merged windows
// compare against the plain bunch's blocks (payloads extracted from the packet raw).
//
// Output → Debugging/output/client_trace_per_property_diff.txt (never hard-fails).

using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    [Collection("FullCorpus")]
    public class ReplayPerPropertyDiff(ITestOutputHelper output, FullCorpusFixture corpus)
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

        // Phase 5 item 2 (2026-09-20): per-class post-V3 boundary evidence. The fh windows
        // are grouped by the window channel's actor archetype (the survey TSV) so the
        // matrix's "PC proven; Pawn/PS/NPC pending" row gets explicit per-class evidence.
        private const ulong ArchPC = 0x309FD7F5912A3C33;           // ch3 (the player controller)
        private const ulong ArchPawn = 0x6D5B8B6E7A3DDD97;         // 53 channels
        private const ulong ArchPlayerState = 0xC3E8EE6168429C0D;  // 25 channels

        /// <summary>Channel → archetype from actor_archetype_survey.tsv (cols[0] = channel, cols[6] = archetype hex).</summary>
        private static Dictionary<int, ulong> LoadChannelArchetypes()
        {
            var result = new Dictionary<int, ulong>();
            string path = ResolveRepoOutput("actor_archetype_survey.tsv");
            if (!File.Exists(path)) return result;
            foreach (string line in File.ReadLines(path).Skip(1))
            {
                string[] cols = line.Split('\t');
                if (cols.Length < 7) continue;
                if (!int.TryParse(cols[0], out int ch)) continue;
                if (!cols[6].StartsWith("0x")
                    || !ulong.TryParse(cols[6].Substring(2), System.Globalization.NumberStyles.HexNumber, null, out ulong arch))
                    continue;
                result[ch] = arch;
            }
            return result;
        }

        private static string ClassOf(ulong arch) => arch switch
        {
            ArchPC => "PC",
            ArchPawn => "Pawn",
            ArchPlayerState => "PlayerState",
            0 => "no-arch",
            _ => "NPC-other",
        };

        [Fact]
        public void Diff_PerProperty_BlockShapes()
        {
            // The trace is archived when absent (the P6.0a convention); the documented
            // oracle state (904/904, 2026-09-20 change log + the retained
            // client_trace_per_property_diff.before/after.txt snapshots) stands, and the
            // re-capture (P6.3) restores the fixed path — this oracle un-skips automatically.
            if (!File.Exists(RealTracePath))
            {
                output.WriteLine($"SKIP: real trace missing (archived per the P6.0a convention; re-capture = Phase 6 P6.3): {RealTracePath}");
                return;
            }
            ReplayData replay = corpus.Replay;

            var (events, stats) = ClientTraceReader.ParseFileWithStats(RealTracePath);
            List<ClientTraceEvent> evList = events.ToList();

            // The join: alignment rows carry (channel, ordinal) → GT (pkt, bunchIdx).
            ClientTraceAlignment alignment = ClientTraceAligner.Align(replay, evList, corpus.Walks);
            var blocksByPacket = corpus.Walks.ToDictionary(w => w.PktIdx, w => w.Blocks);
            var gtByWindow = new Dictionary<(int Ch, int Ord), (int Pkt, int BunchIdx, List<GtBlockRecord> Blocks)>();
            foreach (ClientBunchAlignment row in alignment.Bunches)
            {
                if (!row.WindowObserved) continue;
                var key = (row.Channel, row.Ordinal);
                if (!gtByWindow.ContainsKey(key) && blocksByPacket.TryGetValue(row.ReplayPktIdx, out var blocks))
                {
                    gtByWindow[key] = (row.ReplayPktIdx, row.ReplayBunchIdx,
                        blocks.Where(b => b.BunchIdx == row.ReplayBunchIdx).ToList());
                }
            }

            // The merged (reassembled) pass — keyed by the final fragment's (pkt, bunchIdx).
            GtContentPath.GtMergedResult mergedResult = new();
            GtContentPath.WalkReplay(replay, mergedResult);
            var mergedByEnd = new Dictionary<(int, int), GtContentPath.GtMergedBunch>();
            foreach (var m in mergedResult.Merged)
                if (!mergedByEnd.ContainsKey((m.FinalPktIdx, m.FinalBunchIdx)))
                    mergedByEnd[(m.FinalPktIdx, m.FinalBunchIdx)] = m;

            // Client windows: split the event stream on HDR lines. EVERY window on a channel
            // consumes an ordinal (matching the aligner's enumeration).
            // P2.1: FieldHeader (pos, total) runs. P2.3: FH handle/payload pairs per block run.
            var winOrd = new Dictionary<int, int>();
            var fhOrd = new Dictionary<int, int>();
            var p21 = new List<(int Ch, int Ord, List<int> ClientTotals, List<int> GtPayloads)>();
            var p23 = new List<(int Ch, int Ord, List<FhRun> Runs)>();
            int curCh = -1, curFhCh = -1;
            var curRuns = new List<List<(int Pos, int Total)>>();
            var curFhRuns = new List<FhRun>();
            ulong? pendH = null;
            ulong pendPosH = 0;
            uint? pendS = null, pendC = null;
            void CloseP21()
            {
                if (curCh < 0) return;
                int o = winOrd.GetValueOrDefault(curCh);
                winOrd[curCh] = o + 1;
                if (curRuns.Count > 0 && gtByWindow.TryGetValue((curCh, o), out var gt))
                    // P6.1e (2026-09-29): 0-payload GT blocks (property-less DynamicSubObject,
                    // V3 terminators, deleted blocks) emit NO client property headers — the
                    // client's logged total-runs structurally cannot include them (P6.1b:
                    // the 0-payload DynamicSubObject is legitimate and the client parses it
                    // fine). Filter the GT side to the payload-bearing blocks so the
                    // comparison compares like with like; nonzero-payload shape diffs stay
                    // honest divergences.
                    p21.Add((curCh, o, curRuns.Select(r => r[0].Total).ToList(),
                        gt.Blocks.Where(b => b.PayloadBits > 0).Select(b => b.PayloadBits).ToList()));
            }
            void CloseP23()
            {
                if (curFhCh < 0) return;
                int o = fhOrd.GetValueOrDefault(curFhCh);
                fhOrd[curFhCh] = o + 1;
                if (curFhRuns.Count > 0) p23.Add((curFhCh, o, curFhRuns));
            }
            foreach (ClientTraceEvent ev in evList)
            {
                if (ev.Kind == ClientTraceKind.BunchHeader)
                {
                    CloseP21(); CloseP23();
                    curCh = ev.Channel.HasValue ? (int)ev.Channel.Value : -1;
                    curFhCh = curCh;
                    curRuns = new List<List<(int Pos, int Total)>>();
                    curFhRuns = new List<FhRun>();
                    pendH = null; pendPosH = 0; pendS = null; pendC = null;
                    continue;
                }
                if (ev.Kind == ClientTraceKind.FieldHeader && ev.Pos.HasValue && ev.Total.HasValue)
                {
                    int pos = (int)ev.Pos.Value, total = (int)ev.Total.Value;
                    if (curRuns.Count == 0 || curRuns[^1][^1].Total != total)
                        curRuns.Add(new List<(int Pos, int Total)>());
                    curRuns[^1].Add((pos, total));
                }
                if (ev.Kind == ClientTraceKind.FhHandle && ev.Handle.HasValue)
                {
                    pendH = ev.Handle;
                    pendPosH = ev.Pos ?? 0;
                    pendS = ev.RangeStart;
                    pendC = ev.RangeCount;
                    continue;
                }
                if (ev.Kind == ClientTraceKind.FhPayload && ev.NumBits.HasValue && ev.Total.HasValue && pendH.HasValue)
                {
                    int total = (int)ev.Total.Value;
                    if (curFhRuns.Count == 0 || curFhRuns[^1].Total != total)
                        curFhRuns.Add(new FhRun { Total = total, RangeStart = pendS, RangeCount = pendC });
                    curFhRuns[^1].Events.Add((pendH.Value, ev.NumBits.Value, pendPosH, ev.Pos ?? 0, ev.Prop ?? 0));
                    pendH = null; pendS = null; pendC = null;
                }
            }
            CloseP21(); CloseP23();

            var lines = new List<string>
            {
                "P2.1 per-property diff (v3 positional form: block-total runs vs GT PayloadBits)",
                $"windows with FieldHeaders: {p21.Count}",
            };

            // ── P2.1: block-shape comparison ──
            int compared = 0, shapeAgree = 0;
            foreach (var (ch, ord, clientTotals, gtPayloads) in p21)
            {
                compared++;
                bool shape = clientTotals.SequenceEqual(gtPayloads);
                if (shape) shapeAgree++;
            }
            lines.Add($"windows compared: {compared}");
            lines.Add($"block-shape agreement (client total-runs == GT PayloadBits seq): {shapeAgree}/{compared}");
            lines.Add("");
            foreach (var w in p21.Where(w => !w.ClientTotals.SequenceEqual(w.GtPayloads)).Take(12))
            {
                string c = string.Join(",", w.ClientTotals.Take(8)) + (w.ClientTotals.Count > 8 ? ",…" : "");
                string g = string.Join(",", w.GtPayloads.Take(8)) + (w.GtPayloads.Count > 8 ? ",…" : "");
                lines.Add($"ch{w.Ch} ord{w.Ord} DIFF client[{w.ClientTotals.Count}]={c} gt[{w.GtPayloads.Count}]={g}");
            }

            // ── P2.3: handle-joined per-property oracle ──
            lines.Add("");
            lines.Add("── P2.3 handle-joined oracle (v4 FH events, wire-reconstructed handles vs GT mirror decode) ──");
            int fhCompared = 0, fhAgree = 0, fhAgreeTailOnlyWindows = 0, runTailOnly = 0;
            // 2026-09-16: single/multi-event run breakdown. Single-event runs were
            // tail-only agreements before exact S/C Max existed; with Max=S+1+C they
            // now get a full mirror decode, so their mirror-pos-missing count is
            // expected to grow (leading Mode-A regions) — the breakdown keeps the
            // regression vs the multi-event true residual visible.
            int fhSingleEventRuns = 0, fhMultiEventRuns = 0, fhMirrorMissingSingle = 0, fhMirrorMissingMulti = 0;
            // 2026-09-18: windows whose mirror was anchored past a nested content-block
            // prelude (event-0 entry-start = PosH - SerializeInt-width; IDA PreInit
            // sub_44E4A40 / nested reader sub_44E55B0). Plain blocks yield 0 and are not
            // counted — this isolates the nested-payload windows the anchor moved.
            int fhPreludeWindows = 0;
            var causeCounts = new Dictionary<string, int>();
            var divergeLines = new List<string>();
            var chToArch = LoadChannelArchetypes();
            var perChannelAgg = new Dictionary<int, (int Compared, int Agree)>();
            var perClass = new Dictionary<string, (int Compared, int Agree, int TailCloses)>();
            foreach (var (ch, ord, fhRuns) in p23)
            {
                if (!gtByWindow.TryGetValue((ch, ord), out var gt)) continue;

                // The block payloads to compare against: the merged reassembled buffer when
                // the window's bunch is a merged final, else the plain bunch's blocks.
                List<GtBlockRecord> gtBlocks;
                List<byte[]?> payloads;
                bool isMerged = mergedByEnd.TryGetValue((gt.Pkt, gt.BunchIdx), out var mb);
                if (isMerged && mb is not null)
                {
                    gtBlocks = mb.Blocks;
                    payloads = mb.BlockPayloads;
                }
                else
                {
                    if (corpus.Walks.All(w => w.PktIdx != gt.Pkt)) continue;
                    ReplayPacket pkt0 = replay.Packets[gt.Pkt];
                    gtBlocks = gt.Blocks;
                    payloads = gt.Blocks.Select(b =>
                    {
                        if (b.PayloadBits <= 0) return null;
                        int payloadStart = b.FailBit + b.ConsumedBits - b.PayloadBits;
                        return (byte[]?)CopyBits(pkt0.Raw, payloadStart, b.PayloadBits);
                    }).ToList();
                }

                // Per-run (per-block) comparison. The FH handle/payload BPs sit ONLY on
                // sub_3F2DC60's Mode B (legacy range) branch — the trace carries 363
                // handle/payload pairs vs 1303 FieldHeader entries, so Mode A (FProperty-
                // array) blocks and property-less blocks emit no FH events at all. The
                // runs therefore do NOT map positionally to the GT payload blocks.
                // Join in order by block size: run.Total (the block TotalBits logged by
                // the payload BP) must equal the matched GT block's PayloadBits. GT
                // payload blocks with no matching run are absent evidence (Mode A / no
                // properties), not divergence. DeriveMax per run — the width chain is
                // block-relative.
                var gtPayloadBlocks = gtBlocks
                    .Select((b, i) => (b, i))
                    .Where(x => x.b.PayloadBits > 0)
                    .ToList();
                fhCompared++;
                foreach (var r in fhRuns)
                    if (r.Events.Count == 1) fhSingleEventRuns++; else fhMultiEventRuns++;
                string? cause = null; int div = -1, runIdx = 0, matchedGi = -1;
                var gtPropsAll = new List<(uint Handle, int PayloadBits)>();
                var clientAll = new List<(ulong H, ulong P, ulong PosH, ulong VPos, ulong Prop)>();
                int blkCursor = 0;
                int lastMatchedBlkBits = -1;
                bool allRunsClose = true;
                List<(uint Handle, int PayloadBits, int ValueStart, int EntryStart)>? lastMirror = null;
                for (int ri = 0; ri < fhRuns.Count; ri++)
                {
                    var run = fhRuns[ri];
                    // The client re-parses the accumulated partial buffer on EVERY
                    // fragment arrival (raw trace: "=== ApplyContentBlock === ... pos=0"
                    // markers; the FH BPs fire again identically — pos=286/total=487 hit
                    // 5x consecutively with the same prop pointer). Within one monotonic
                    // pass PosH strictly increases (PosH_i >= VPos_{i-1}+P_{i-1} >
                    // PosH_{i-1}), so consecutive identical events can only be a re-parse
                    // restart — collapse them to the client's final view before the chain
                    // check (full 5-tuple equality incl. Prop = same property re-read).
                    var dedup = new List<(ulong H, ulong P, ulong PosH, ulong VPos, ulong Prop)>(run.Events.Count);
                    foreach (var e in run.Events)
                        if (dedup.Count == 0 || dedup[^1] != e) dedup.Add(e);
                    run.Events = dedup;
                    while (blkCursor < gtPayloadBlocks.Count && gtPayloadBlocks[blkCursor].b.PayloadBits != run.Total)
                        blkCursor++;
                    if (blkCursor >= gtPayloadBlocks.Count) { cause ??= "gt-block-missing"; div = ri; break; }
                    matchedGi = gtPayloadBlocks[blkCursor].i;
                    var blk = gtPayloadBlocks[blkCursor].b;
                    blkCursor++;
                    lastMatchedBlkBits = blk.PayloadBits;
                    var payload = payloads.Count > matchedGi ? payloads[matchedGi] : null;
                    if (payload is null) { cause ??= "no-payload"; div = ri; break; }

                    // Tail-anchor chain: events 1..N-1 are positioned relative to the
                    // previous event (w = PosH - prevValueEnd in [1,62]). Event 0 is
                    // UNANCHORED — the block can carry a leading region (Mode A
                    // properties / other data) before the first logged Mode B property,
                    // so the stream start is not bit 0.
                    bool chain = true;
                    long prevEnd = (long)run.Events[0].VPos + (long)run.Events[0].P;
                    for (int i = 1; i < run.Events.Count; i++)
                    {
                        var pr = run.Events[i];
                        long w = (long)pr.PosH - prevEnd;
                        if (w < 1 || w > 62 || pr.VPos < pr.PosH
                            || prevEnd + w > (long)payload.Length * 8) { chain = false; break; }
                        run.Events[i] = ((ulong)ReadBitsAt(payload, prevEnd, (int)w), pr.P, pr.PosH, pr.VPos, pr.Prop);
                        prevEnd = (long)pr.VPos + (long)pr.P;
                    }
                    if (!chain) { cause = "pos-chain"; div = ri; break; }

                    // Per-event grammar checks: NumPayloadBits occupies VPos-PosH wire
                    // bits and must equal the chunked-8 encoding size of P (IDA
                    // sub_14F5750), and the value must close inside the block.
                    for (int i = 0; i < run.Events.Count && cause is null; i++)
                    {
                        var pr = run.Events[i];
                        if (pr.VPos - pr.PosH != NpbSize(pr.P)) { cause = "npb-size"; div = runIdx + i; }
                        else if (pr.VPos + pr.P > (ulong)blk.PayloadBits) { cause = "overrun"; div = runIdx + i; }
                    }
                    if (cause is not null) break;

                    // Max resolution (2026-09-16): prefer the client's exact bounded-read
                    // Max from the captured per-channel range — first range node S/C,
                    // Max = S+1+C (IDA sub_3F2DC60 Mode B: slot50(a5, &a6, *a3+1+a3[10])).
                    // This closes the entry0 Max-ambiguity: even a single logged property
                    // now gets a full mirror decode. Fall back to the wire-derived bound
                    // (anchored handle-read widths) only for pre-S/C traces.
                    int? exactMax = run.RangeStart is { } rs && run.RangeCount is { } rc
                        ? (int)(rs + 1 + rc)
                        : null;
                    int? maxHandle = exactMax ?? DeriveMaxAnchored(run.Events);
                    if (exactMax is not null)
                    {
                        // Cross-check: the wire-derived bound must not be below the true
                        // Max (each anchored read bounds Max ≤ 2^w + V).
                        int? derived = DeriveMaxAnchored(run.Events);
                        if (derived is not null && derived.Value < exactMax.Value)
                        { cause = "max-mismatch"; div = ri; break; }
                    }
                    if (maxHandle is null)
                    {
                        if (run.Events.Count >= 2)
                        { cause = "max-inconsistent"; div = ri; break; }
                        // One logged property with no range (pre-S/C trace): no Max
                        // source. Verify the tail closure instead — weaker agreement,
                        // counted separately.
                        var le = run.Events[^1];
                        if (le.VPos + le.P != (ulong)run.Total) { cause = "tail-open"; div = ri; break; }
                        gtPropsAll.Add((0, (int)le.P));
                        clientAll.AddRange(run.Events);
                        runIdx += run.Events.Count;
                        runTailOnly++;
                        continue;
                    }

                    // The property stream may start after a nested content-block prelude
                    // (IDA 2026-09-18: PreInit sub_44E4A40 consumes the prelude via the
                    // nested reader sub_44E55B0 — branch predicate (*(a2+72)+240)&1 —
                    // before the property loop runs). Anchor the mirror to event-0's
                    // entry-start = PosH - SerializeInt-width(client H at Max=S+1+C):
                    // the exact bit where the nested walk terminates. Plain blocks (no
                    // leading region) yield 0 (unchanged); fail-open to 0 when the anchor
                    // is absent or out of range.
                    int preludeEnd = 0;
                    if (run.Events.Count > 0 && run.Events[0].PosH > 0)
                    {
                        int hw = SerializeIntWidth(run.Events[0].H, maxHandle.Value);
                        int cand = (int)run.Events[0].PosH - hw;
                        if (cand > 0 && cand <= blk.PayloadBits) preludeEnd = cand;
                    }
                    if (preludeEnd > 0) fhPreludeWindows++;
                    var mirror = MirrorDecode(payload, blk.PayloadBits, maxHandle.Value, preludeEnd);
                    lastMirror = mirror;
                    if (mirror.Count == 0
                        || mirror[^1].ValueStart + mirror[^1].PayloadBits != blk.PayloadBits)
                        allRunsClose = false;
                    gtPropsAll.AddRange(mirror.Select(me => (me.Handle, me.PayloadBits)));
                    clientAll.AddRange(run.Events);

                    // Position join: client events map to the mirror entries at the same
                    // value-start bit. Mirror entries with no client event are the Mode A
                    // (unlogged) properties — absent evidence, not divergence.
                    var byPos = new Dictionary<int, (uint Handle, int PayloadBits, int ValueStart, int EntryStart)>();
                    foreach (var me in mirror) byPos[me.ValueStart] = me;
                    for (int i = 0; i < run.Events.Count && cause is null; i++)
                    {
                        var pr = run.Events[i];
                        if (!byPos.TryGetValue((int)pr.VPos, out var me))
                        { cause = "mirror-pos-missing"; div = runIdx + i; break; }
                        if (pr.P != (ulong)me.PayloadBits) { cause = "payloadBits"; div = runIdx + i; break; }
                        if (i > 0 && pr.H != me.Handle) { cause = "handle"; div = runIdx + i; break; }
                        if (i == 0)
                        {
                            // Recover the unanchored first handle from the mirror entry's
                            // entry-start: w0 = PosH - EntryStart must be a legal width
                            // and the wire bits must equal the mirror handle.
                            long w0 = (long)pr.PosH - me.EntryStart;
                            if (w0 < 1 || w0 > 62) { cause = "prefix-width"; div = runIdx; break; }
                            long v0 = ReadBitsAt(payload, me.EntryStart, (int)w0);
                            if (v0 != (long)me.Handle) { cause = "handle0"; div = runIdx; break; }
                            run.Events[i] = ((ulong)v0, pr.P, pr.PosH, pr.VPos, pr.Prop);
                        }
                    }
                    if (cause is not null) break;
                    runIdx += run.Events.Count;
                }
                if (cause is null)
                {
                    fhAgree++;
                    causeCounts["agree"] = causeCounts.GetValueOrDefault("agree") + 1;
                    if (runTailOnly > 0) fhAgreeTailOnlyWindows++;
                }
                else
                {
                    string c = cause ?? "trailing";
                    causeCounts[c] = causeCounts.GetValueOrDefault(c) + 1;
                    var cl = string.Join(",", clientAll.Take(6).Select(pp => "H" + pp.H + "/P" + pp.P + "@" + pp.VPos));
                    var gtl = string.Join(",", gtPropsAll.Take(6).Select(pp => "H" + pp.Handle + "/P" + pp.PayloadBits));
                    string runDiag = "";
                    if (fhRuns.Count > div)
                    {
                        var fr = fhRuns[div];
                        var ev = string.Join(" | ", fr.Events.Take(4).Select(pp => $"H{pp.H} P{pp.P} PosH{pp.PosH} VPos{pp.VPos}"));
                        int gtBlockBits = matchedGi >= 0 && payloads.Count > matchedGi && payloads[matchedGi] is { } pb0
                            ? pb0.Length * 8 : -1;
                        runDiag = $" total={fr.Total} gtBlockBits={gtBlockBits} run[{fr.Events.Count}]={ev}";
                        if (c == "mirror-pos-missing" && lastMirror is not null)
                        {
                            if (fr.Events.Count == 1) fhMirrorMissingSingle++; else fhMirrorMissingMulti++;
                            runDiag += " mirror[" + lastMirror.Count + "]="
                                + string.Join("|", lastMirror.Take(6).Select(me => $"H{me.Handle}/P{me.PayloadBits}@{me.ValueStart}/e{me.EntryStart}"));
                        }
                        if (c == "gt-block-missing")
                        {
                            runDiag += " gtSeq=[" + string.Join(",", gtPayloadBlocks.Take(10).Select(x => x.b.PayloadBits))
                                + (gtPayloadBlocks.Count > 10 ? ",…" : "") + "]";
                        }
                    }
                    divergeLines.Add($"  ch{ch} ord{ord} DIVERGE[{c}{(div >= 0 ? $"@{div}" : "")}] merged={isMerged} client[{clientAll.Count}]={cl} gt[{gtPropsAll.Count}]={gtl}{runDiag}");
                }

                // Phase 5 item 2: per-channel/per-class aggregation — which classes the fh
                // windows cover, and whether the exhaustion hand-off holds per class.
                var (pc0, pa0) = perChannelAgg.GetValueOrDefault(ch);
                perChannelAgg[ch] = (pc0 + 1, pa0 + (cause is null ? 1 : 0));
                string cls = ClassOf(chToArch.GetValueOrDefault(ch));
                var (cc0, ca0, ct0) = perClass.GetValueOrDefault(cls);
                perClass[cls] = (cc0 + 1, ca0 + (cause is null ? 1 : 0), ct0 + (cause is null && allRunsClose ? 1 : 0));
            }
            lines.Add($"fh windows compared: {fhCompared}, agreement: {fhAgree} ({100 * fhAgree / Math.Max(1, fhCompared)}%), of which {fhAgreeTailOnlyWindows} with tail-only runs (single-event: tail closure + NPB size verified, handle unanchored); runs: single-event={fhSingleEventRuns} multi-event={fhMultiEventRuns}; prelude-anchored={fhPreludeWindows}; causes: {string.Join(", ", causeCounts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"))} (mirror-pos-missing: single={fhMirrorMissingSingle} multi={fhMirrorMissingMulti})");
            lines.AddRange(divergeLines.Take(30));

            // ── Phase 5 item 2: per-class post-V3 boundary evidence ──
            lines.Add("");
            lines.Add("── Phase 5 item 2: per-class post-V3 boundary evidence (fh windows grouped by the window channel's actor archetype) ──");
            lines.Add("archetypes: PC=0x309FD7F5912A3C33, Pawn=0x6D5B8B6E7A3DDD97, PlayerState=0xC3E8EE6168429C0D, else=NPC-other; exhaustion-closed = every matched run's mirror ends exactly at its block payload (no terminator handle)");
            foreach (var kv in perClass.OrderBy(k => k.Key))
            {
                var (cmp, agr, tl) = kv.Value;
                lines.Add($"{kv.Key}: windows={cmp} agree={agr} ({100 * agr / Math.Max(1, cmp)}%) exhaustion-closed={tl}");
            }
            lines.Add($"fh-window channels: {perChannelAgg.Count}, channels with a surveyed archetype: {chToArch.Count}");

            string outPath = ResolveRepoOutput("client_trace_per_property_diff.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(40)) output.WriteLine(l);
            Assert.True(true);
        }

        /// <summary>
        /// Copy bitCount bits starting at startBit (LSB-first packed). Bits past the raw
        /// array's end read as 0 and negative starts clamp to 0 — the fresh capture's
        /// (channel, ordinal) joins can compute out-of-range payload windows for
        /// mis-joined blocks (IndexOutOfRange crash 2026-09-29); a diagnostic never
        /// hard-fails, and the clipped copy marks the window as absent evidence.
        /// </summary>
        private static byte[] CopyBits(byte[] raw, int startBit, int bitCount)
        {
            if (startBit < 0) startBit = 0;
            int nbits = raw.Length * 8;
            if (startBit + bitCount > nbits)
                bitCount = Math.Max(0, nbits - startBit);
            byte[] outBytes = new byte[(bitCount + 7) >> 3];
            for (int i = 0; i < bitCount; i++)
            {
                int src = startBit + i;
                if ((raw[src >> 3] >> (src & 7) & 1) != 0)
                    outBytes[i >> 3] |= (byte)(1 << (i & 7));
            }
            return outBytes;
        }

        /// <summary>Read w wire bits starting at startBit (LSB-first packed) as a long.</summary>
        private static long ReadBitsAt(byte[] payload, long start, int w)
        {
            long v = 0;
            for (int b = 0; b < w; b++)
            {
                int bit = (int)(start + b);
                if ((payload[bit >> 3] >> (bit & 7) & 1) != 0) v |= 1L << b;
            }
            return v;
        }

        /// <summary>
        /// Derive the client's SerializeInt Max for a run from its ANCHORED handle
        /// reads (events 1..N-1; the first event's width is unanchored when the block
        /// carries a leading region). width_k = PosH_k − valueEnd_{k−1}; each read
        /// bounds Max (break rule mask*2+value ≥ Max); the intersection reproduces the
        /// client's reads exactly. Returns null with fewer than two events (no anchored
        /// width) or when the reads are inconsistent with the SerializeInt model.
        /// </summary>
        private static int? DeriveMaxAnchored(List<(ulong H, ulong P, ulong PosH, ulong VPos, ulong Prop)> props)
        {
            if (props.Count < 2) return null;
            long lo = 1, hi = int.MaxValue;
            long prevEnd = (long)props[0].VPos + (long)props[0].P;
            for (int i = 1; i < props.Count; i++)
            {
                var pr = props[i];
                long w = (long)pr.PosH - prevEnd;  // the handle read's width in bits
                long v = (long)pr.H;
                if (w < 1 || w > 62) return null;
                // break at bit w: 2^w + V >= Max → Max <= 2^w + V
                hi = Math.Min(hi, (1L << (int)w) + v);
                // the check at the previous bit passed (when w > 1): 2^(w-1) + (V & (2^(w-1)-1)) < Max
                if (w > 1)
                {
                    long vPrev = v & ((1L << (int)(w - 1)) - 1);
                    lo = Math.Max(lo, (1L << (int)(w - 1)) + vPrev + 1);
                }
                prevEnd = (long)pr.VPos + (long)pr.P;
            }
            if (lo > hi || hi > int.MaxValue) return null;
            return (int)hi;
        }

        /// <summary>
        /// P2.3 GT mirror: decode a block payload with the ReadPropertyChangeHeader
        /// grammar (SerializeInt(handle, Max) → NumPayloadBits → value), recording
        /// per-entry (handle, payloadBits). Max = the client-derived bound.
        /// NumPayloadBits (IDA 2026-09-14, vtable slot 51 = sub_14F5750) is NOT a SIP:
        /// chunked varint, 8 wire bits per byte, 7 value bits (bits 1..7) + LSB
        /// continuation flag (bit 0), max 5 bytes (35 bits), no Max argument.
        /// </summary>
        private static List<(uint Handle, int PayloadBits, int ValueStart, int EntryStart)> MirrorDecode(byte[] payload, int totalBits, int maxHandle, int startBit = 0)
        {
            var result = new List<(uint, int, int, int)>();
            var r = new Ue5BitReader(payload, totalBits);
            r.SetBunchEnd(totalBits);
            // Position at the property-stream start (after any nested prelude). EntryStart/
            // ValueStart remain payload-absolute, so the position join is untouched.
            r.Position = Math.Min(Math.Max(0, startBit), totalBits);
            while (!r.Overflowed && r.RemainingBits >= 1)
            {
                int entryStart = r.Position;
                uint handle = ReadSerializeIntBounded(ref r, maxHandle);
                if (r.Overflowed || handle >= (uint)maxHandle) break; // the client's termination rule
                ulong? pb = ReadNumPayloadBits(ref r);
                if (pb is null) break;
                int valueStart = r.Position;
                int bits = (int)Math.Min(pb.Value, (ulong)r.RemainingBits);
                r.Position = valueStart + bits;
                if (r.Position <= entryStart) break; // no progress
                result.Add((handle, bits, valueStart, entryStart));
            }
            return result;
        }

        /// <summary>
        /// Wire size of a NumPayloadBits value (sub_14F5750): 8 bits per chunk, 7 value
        /// bits per chunk, min 1 chunk, max 5 — so 8 * max(1, ceil(bitlen(p)/7)).
        /// </summary>
        private static ulong NpbSize(ulong p)
        {
            int bitlen = 0;
            ulong t = p;
            while (t > 0) { bitlen++; t >>= 1; }
            int chunks = Math.Max(1, (bitlen + 6) / 7);
            if (chunks > 5) chunks = 5;
            return (ulong)chunks * 8;
        }

        /// <summary>
        /// NumPayloadBits per IDA (sub_14F5750, vtable slot 51, called with no Max at
        /// 0x3F2E1EB): 8-bit chunks, 7 value bits (bits 1..7) per chunk, LSB (bit 0) =
        /// continuation flag, at most 5 chunks (35-bit value). Verified against the v4
        /// trace: P=0→8b, P=1→8b, P=129→16b (03 02), P=3449→16b (81 34).
        /// </summary>
        private static ulong? ReadNumPayloadBits(ref Ue5BitReader r)
        {
            ulong value = 0;
            int shift = 0;
            while (true)
            {
                uint c = (uint)r.ReadBits(8);
                if (r.Overflowed) return null;
                value |= (ulong)(c >> 1) << shift;
                shift += 7;
                if ((c & 1) == 0 || shift >= 35) break;
            }
            return value;
        }

        /// <summary>The client's variable-width SerializeInt (sub_14F5520): LSB-first bits, break when mask*2+value ≥ Max.</summary>
        private static uint ReadSerializeIntBounded(ref Ue5BitReader r, int max)
        {
            uint mask = 1, value = 0;
            while (true)
            {
                uint bit = (uint)r.ReadBits(1);
                if (r.Overflowed) return value;
                if (bit != 0) value |= mask;
                if ((ulong)mask * 2 + value >= (ulong)max) break;
                mask <<= 1;
                if (mask == 0) break; // 32-bit safety
            }
            return value;
        }

        /// <summary>
        /// Wire width (bits) of a bounded SerializeInt read (sub_14F5520) for a known
        /// (value, Max): the smallest n ≥ 1 with (1&lt;&lt;n) + (value &amp; ((1&lt;&lt;n)−1)) ≥ Max,
        /// which matches ReadSerializeIntBounded's break condition exactly. Used to place
        /// the mirror at event-0's entry-start = PosH - width (the nested-prelude end).
        /// </summary>
        private static int SerializeIntWidth(ulong value, int max)
        {
            int n = 1;
            while (n <= 63)
            {
                ulong oneN = 1UL << n;
                ulong acc = value & (oneN - 1);
                if (oneN + acc >= (ulong)max) return n;
                n++;
            }
            return 64;
        }

        /// <summary>One client Mode-B property block: the block's TotalBits (from the
        /// FH payload BP), the per-channel range (first node S/C → Max = S+1+C), and
        /// its per-property (H, P, PosH, VPos, Prop) events.</summary>
        private sealed class FhRun
        {
            public int Total;
            public uint? RangeStart;
            public uint? RangeCount;
            public List<(ulong H, ulong P, ulong PosH, ulong VPos, ulong Prop)> Events = new();
        }
    }
}
