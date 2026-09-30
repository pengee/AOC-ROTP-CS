// P2.3 GT-boundary diagnostic (2026-09-17, Grammar Completion plan Phase 2) —
// for the two reference residual windows (ch8 ord2: client first handle ~1334
// inside a 2883-bit GT payload whose mirror decodes from bit 0; ch78 ord1:
// 1563-bit client run with gt-block-missing), dump everything needed to
// hand-parse the GT merged buffer against the IDA content-block grammar:
// the alignment row, the merged bunch metadata, the EXACT merged buffer
// reconstruction (per-fragment CopyBits from the plain-walk bunch records —
// bit-identical to GtContentPath.WalkMerged's assembly), the GT merged block
// table, the plain-walk records for every fragment packet and the final
// bunch, the client FH run, and a raw bit-dump of the leading region.
//
// Report → Debugging/output/gt_merged_window_diag.txt (never hard-fails).

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    [Collection("FullCorpus")]
    public class GtMergedWindowDiag(ITestOutputHelper output, FullCorpusFixture corpus)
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

        private static byte[] CopyBits(byte[] raw, int startBit, int bitCount)
        {
            byte[] outBytes = new byte[(bitCount + 7) >> 3];
            for (int i = 0; i < bitCount; i++)
            {
                int src = startBit + i;
                if ((raw[src >> 3] >> (src & 7) & 1) != 0)
                    outBytes[i >> 3] |= (byte)(1 << (i & 7));
            }
            return outBytes;
        }

        private sealed class FhEv
        {
            public ulong H;
            public uint P;
            public ulong PosH;
            public ulong VPos;
            public ulong Prop;
            public int Total;
            public uint? S;
            public uint? C;
        }

        [Fact]
        public void Dump_MergedWindow_Boundaries()
        {
            // The trace is archived when absent (the P6.0a convention); the re-capture (P6.3)
            // restores the fixed path and this diag un-skips automatically.
            if (!File.Exists(RealTracePath))
            {
                output.WriteLine($"SKIP: real trace missing (archived per the P6.0a convention): {RealTracePath}");
                return;
            }
            ReplayData replay = corpus.Replay;

            var (events, _) = ClientTraceReader.ParseFileWithStats(RealTracePath);
            List<ClientTraceEvent> evList = events.ToList();

            ClientTraceAlignment alignment = ClientTraceAligner.Align(replay, evList, corpus.Walks);

            GtContentPath.GtMergedResult mergedResult = new();
            GtContentPath.WalkReplay(replay, mergedResult);
            var mergedByEnd = new Dictionary<(int, int), GtContentPath.GtMergedBunch>();
            foreach (var m in mergedResult.Merged)
                if (!mergedByEnd.ContainsKey((m.FinalPktIdx, m.FinalBunchIdx)))
                    mergedByEnd[(m.FinalPktIdx, m.FinalBunchIdx)] = m;

            // corpus.Walks is indexed by the n-th non-keepalive packet, NOT by true
            // packet index — fragment tuples store true indices, so look up by PktIdx.
            var walkByPkt = new Dictionary<int, GtPacketWalk>();
            foreach (var w in corpus.Walks)
                if (!walkByPkt.ContainsKey(w.PktIdx))
                    walkByPkt[w.PktIdx] = w;

            // Client windows — the SAME split the oracle uses: split on BunchHeader,
            // every window on a channel consumes an ordinal (empty included).
            var fhOrd = new Dictionary<int, int>();
            var windows = new Dictionary<(int Ch, int Ord), (List<(ulong Pos, ulong Total)> Rcp, List<FhEv> Fh, List<(ulong Pos, ulong Total)> Apply)>();
            int curFhCh = -1;
            var curRcp = new List<(ulong, ulong)>();
            var curFh = new List<FhEv>();
            var curApply = new List<(ulong, ulong)>();
            ulong pendH = 0; ulong pendPosH = 0; uint? pendS = null, pendC = null; bool pend = false;
            void CloseWin()
            {
                if (curFhCh < 0) return;
                int o = fhOrd.GetValueOrDefault(curFhCh);
                fhOrd[curFhCh] = o + 1;
                if (curRcp.Count > 0 || curFh.Count > 0)
                    windows[(curFhCh, o)] = (curRcp.ToList(), curFh.ToList(), curApply.ToList());
                curRcp = new List<(ulong, ulong)>();
                curFh = new List<FhEv>();
                curApply = new List<(ulong, ulong)>();
            }
            foreach (ClientTraceEvent ev in evList)
            {
                if (ev.Kind == ClientTraceKind.BunchHeader)
                {
                    CloseWin();
                    curFhCh = ev.Channel.HasValue ? (int)ev.Channel.Value : -1;
                    pend = false;
                    continue;
                }
                if (curFhCh < 0) continue;
                if (ev.Kind == ClientTraceKind.RcpEntry && ev.Pos.HasValue && ev.Total.HasValue)
                {
                    curRcp.Add((ev.Pos.Value, ev.Total.Value));
                }
                else if (ev.Kind == ClientTraceKind.FhHandle && ev.Handle.HasValue)
                {
                    pendH = ev.Handle.Value; pendPosH = ev.Pos ?? 0; pendS = ev.RangeStart; pendC = ev.RangeCount; pend = true;
                }
                else if (ev.Kind == ClientTraceKind.FhPayload && ev.NumBits.HasValue && ev.Total.HasValue && pend)
                {
                    curFh.Add(new FhEv { H = pendH, P = ev.NumBits.Value, PosH = pendPosH, VPos = ev.Pos ?? 0,
                        Prop = ev.Prop ?? 0, Total = (int)ev.Total.Value, S = pendS, C = pendC });
                    pend = false;
                }
                else if (ev.IsPerApplyBlock && ev.Pos.HasValue && ev.Total.HasValue)
                {
                    curApply.Add((ev.Pos.Value, ev.Total.Value));
                }
            }
            CloseWin();

            var lines = new List<string>();
            lines.Add("GT merged-window boundary diagnostic (2026-09-17)");
            lines.Add($"merged groups: {mergedResult.Merged.Count}, fragment bunches: {mergedResult.FragmentBunches}, unclosed: {mergedResult.UnclosedGroups}");
            lines.Add("");

            // Window targets: (channel, ordinal) pairs, plus (channel, pktIdx) pairs —
            // the latter resolve the alignment row by the merged group's final packet
            // (Phase 5 item 1: the failing update groups are keyed by final pkt, not by
            // a known client ordinal).
            var windowTargets = new List<(int Ch, int Ord, int Pkt)> { (8, 2, -1), (126, 26, -1), (117, 1, -1), (117, -1, 687), (13, 4, -1), (123, 24, -1), (3, 3, -1) };
            foreach (var (ch, ord, pkt) in windowTargets)
            {
                lines.Add($"════════ ch{ch} ord{ord} pkt{pkt} ════════");
                var rows = pkt >= 0
                    ? alignment.Bunches.Where(r => r.Channel == ch && r.ReplayPktIdx == pkt).ToList()
                    : alignment.Bunches.Where(r => r.Channel == ch && r.Ordinal == ord).ToList();
                if (rows.Count == 0)
                {
                    lines.Add("NO ALIGNMENT ROW (channel, ordinal)");
                    lines.Add("");
                    continue;
                }
                ClientBunchAlignment row = rows[0];
                if (rows.Count > 1) lines.Add($"(note: {rows.Count} rows; using first)");
                lines.Add($"align: pkt={row.ReplayPktIdx} bunchIdx={row.ReplayBunchIdx} chSeq={row.ChSequence} " +
                    $"clientTotal={row.ClientTotal} contentStart={row.ContentStartBit} contentBits={row.ContentBitCount} " +
                    $"bunchAgree={row.BunchAgree} totalMatch={row.TotalMatch} pbTotal={row.PbTotal} " +
                    $"gtExport={row.GtExportBits} gtSna={row.GtSnaBits} tailShift={row.TailShift} seqCross={row.SeqCrossCheck}");

                if (!mergedByEnd.TryGetValue((row.ReplayPktIdx, row.ReplayBunchIdx), out var mb))
                {
                    lines.Add("NO MERGED BUNCH for (pkt, bunchIdx)");
                    lines.Add("");
                    continue;
                }
                lines.Add($"merged: totalBits={mb.TotalBits} init={mb.InitCount} middle={mb.MiddleCount} exportTotal={mb.ExportBitsTotal} " +
                    $"snaAttempted={mb.SnaSkipAttempted} snaAccepted={mb.SnaSkipAccepted} snaBits={mb.SnaBits} failCount={mb.FailCount}");
                for (int fi = 0; fi < mb.Fragments.Count; fi++)
                {
                    var f = mb.Fragments[fi];
                    lines.Add($"  frag{fi}: pkt={f.Pkt} chSeq={f.ChSeq} dbd={f.Bits} export={f.Export} " +
                        $"(offsets list has {mb.FragmentOffsets.Count} part entries; part idx tracked in rebuild below)");
                }

                // Plain-walk records for every fragment packet (channel ch) + the final bunch.
                foreach (var f in mb.Fragments)
                {
                    if (!walkByPkt.TryGetValue(f.Pkt, out var pw))
                    {
                        lines.Add($"  plainWalk pkt={f.Pkt}: NO WALK (keepalive?)");
                        continue;
                    }
                    var cands = pw.Bunches.Where(b => b.Channel == ch).ToList();
                    string candStr = string.Join(" | ", cands.Select(b =>
                        $"idx{b.BunchIdx} seq{b.CheckSeq} dbd{b.DeclaredBDB} cs{b.ContentStartBit} exp{b.ExportBits} " +
                        $"sna{b.SnaBits} init{b.PartialInit} fin{b.PartialFinal} blk{b.BlockCount} fail{b.FailCount} {b.FirstFailReason} gap{b.GapToNext}"));
                    lines.Add($"  plainWalk pkt={f.Pkt} ch={ch} bunches=[{candStr}]");
                }
                GtPacketWalk pwFinal = null!;
                if (!walkByPkt.TryGetValue(row.ReplayPktIdx, out var wf))
                {
                    lines.Add($"  plainWalk FINAL pkt={row.ReplayPktIdx}: NO WALK (keepalive?)");
                    wf = null!;
                }
                if (wf != null)
                {
                    pwFinal = wf;
                    GtBunchRecord? finalBunch = null;
                    foreach (var b in pwFinal.Bunches)
                        if (b.BunchIdx == row.ReplayBunchIdx) { finalBunch = b; break; }
                    if (finalBunch.HasValue)
                    {
                        GtBunchRecord fb = finalBunch.Value;
                        lines.Add($"  plainWalk FINAL bunch: idx{fb.BunchIdx} dbd{fb.DeclaredBDB} cs{fb.ContentStartBit} " +
                            $"exp{fb.ExportBits} sna{fb.SnaBits} blk{fb.BlockCount} fail{fb.FailCount} {fb.FirstFailReason}");
                        var finalBlocks = pwFinal.Blocks.Where(b => b.BunchIdx == row.ReplayBunchIdx).ToList();
                        foreach (var b in finalBlocks)
                        {
                            lines.Add($"    blk{b.BlockIdx}: start{b.FailBit} {b.Type} obj={b.SubGuidObjectId} sn={b.StablyNamed} " +
                                $"del={b.ObjectDeleted} close={b.CloseReason} payload={b.PayloadBits} consumed={b.ConsumedBits} {b.FailReason}");
                        }
                    }
                }

                // GT merged block table.
                for (int bi = 0; bi < mb.Blocks.Count; bi++)
                {
                    var b = mb.Blocks[bi];
                    lines.Add($"  gtmblk{bi}: start{b.FailBit} {b.Type} obj={b.SubGuidObjectId} sn={b.StablyNamed} " +
                        $"del={b.ObjectDeleted} close={b.CloseReason} payload={b.PayloadBits} consumed={b.ConsumedBits} {b.FailReason}");
                }

                // Reconstruct the merged buffer EXACTLY as WalkReplay's fragment
                // assembly does: part = CopyBits(raw, contentStart + export, dbd - export).
                var parts = new List<byte[]>();
                int rebuiltBits = 0;
                for (int fi = 0; fi < mb.Fragments.Count; fi++)
                {
                    var f = mb.Fragments[fi];
                    if (!walkByPkt.TryGetValue(f.Pkt, out var pwRb))
                    {
                        lines.Add($"  REBUILD frag{fi}: NO WALK for pkt={f.Pkt}");
                        continue;
                    }
                    GtPacketWalk pw = pwRb;
                    var cands = pw.Bunches.Where(b => b.Channel == ch).ToList();
                    GtBunchRecord? gb = null;
                    foreach (var b in cands)
                        if (b.CheckSeq == f.ChSeq) { gb = b; break; }
                    if (gb is null && cands.Count > 0) gb = cands[0];
                    if (gb is null)
                    {
                        lines.Add($"  REBUILD frag{fi}: NO plain-walk bunch (pkt={f.Pkt} chSeq={f.ChSeq})");
                        continue;
                    }
                    GtBunchRecord g = gb.Value;
                    int contentBits = g.DeclaredBDB - g.ExportBits;
                    if (contentBits != f.Bits - f.Export)
                        lines.Add($"  REBUILD frag{fi}: tuple (dbd-exp)={f.Bits - f.Export} != plain (dbd-exp)={contentBits}");
                    if (contentBits <= 0)
                    {
                        lines.Add($"  rebuild frag{fi}: export-only (contentBits=0), no part");
                        continue;
                    }
                    byte[] part = CopyBits(replay.Packets[f.Pkt].Raw, g.ContentStartBit + g.ExportBits, contentBits);
                    parts.Add(part);
                    lines.Add($"  rebuild frag{fi}: bunchIdx={g.BunchIdx} contentStart={g.ContentStartBit} +exp={g.ExportBits} " +
                        $"+sna={g.SnaBits} → part[{contentBits}b] at offset {rebuiltBits}");
                    rebuiltBits += contentBits;
                }
                var mergedBuf = new byte[(rebuiltBits + 7) >> 3];
                int acc = 0;
                foreach (var p in parts)
                {
                    for (int i = 0; i < p.Length * 8 && acc + i < rebuiltBits; i++)
                    {
                        if ((p[i >> 3] >> (i & 7) & 1) != 0)
                            mergedBuf[(acc + i) >> 3] |= (byte)(1 << ((acc + i) & 7));
                    }
                    acc += p.Length * 8;
                }
                lines.Add($"  rebuild: {parts.Count} parts, {rebuiltBits} bits (merged TotalBits={mb.TotalBits}, " +
                    $"payload 1:1={mb.Blocks.Count == mb.BlockPayloads.Count})");

                // Client window.
                if (windows.TryGetValue((ch, ord), out var win))
                {
                    string rcp = string.Join(",", win.Rcp.Take(12).Select(r => $"{r.Pos}/{r.Total}"));
                    lines.Add($"client rcp[{win.Rcp.Count}]={rcp}");
                    var totals = new List<int>();
                    for (int i = 0; i < win.Fh.Count; i++)
                    {
                        if (i == 0 || win.Fh[i].Total != win.Fh[i - 1].Total)
                            totals.Add(win.Fh[i].Total);
                    }
                    lines.Add($"client fh runs={string.Join(",", totals)} totalEvents={win.Fh.Count}");
                    // The client's per-fragment re-parse structure: each
                    // ApplyContentBlock marks a fresh re-parse of the accumulated
                    // buffer at pos (0 = restart); total = the block TotalBits it
                    // applied. This is the client-side view the GT merged walk must
                    // reproduce.
                    string ap = string.Join(",", win.Apply.Take(40).Select(a => $"{a.Pos}/{a.Total}"));
                    lines.Add($"client apply[{win.Apply.Count}]{(win.Apply.Count > 40 ? ",…" : "")}={ap}");
                    int run = 0;
                    for (int i = 0; i < win.Fh.Count; i++)
                    {
                        var e = win.Fh[i];
                        if (i == 0 || e.Total != win.Fh[i - 1].Total) run++;
                        lines.Add($"  fhev run{run}: H{e.H} P{e.P} PosH{e.PosH} VPos{e.VPos} Prop=0x{e.Prop:X} Total{e.Total} S={e.S} C={e.C}");
                    }
                }
                else
                {
                    lines.Add("NO CLIENT WINDOW (ch, ord) in trace");
                }

                // Targeted region dumps — LSB-first bit groups of 10.
                void DumpRegion(string label, byte[]? buf, int bitCount, int maxBits)
                {
                    if (buf is null)
                    {
                        lines.Add($"  {label}: (no buffer)");
                        return;
                    }
                    int n = Math.Min(Math.Min(bitCount, maxBits), buf.Length * 8);
                    lines.Add($"  {label}: {buf.Length * 8} buffer bits, dumping {n}");
                    for (int g = 0; g * 10 < n; g++)
                    {
                        string s = "";
                        for (int b = 0; b < 10 && g * 10 + b < n; b++)
                            s += (buf[(g * 10 + b) >> 3] >> ((g * 10 + b) & 7) & 1);
                        lines.Add($"{g * 10:D5}: {s}");
                    }
                }
                if (ch == 8)
                {
                    // blk5 = the 2883-bit payload; client first property handle at
                    // ~1331 (PosH=1334, H=4) — dump the prelude to see its structure.
                    byte[]? p5 = mb.BlockPayloads.Count > 5 ? mb.BlockPayloads[5] : null;
                    DumpRegion("GT blk5 payload (2883b) leading 1400 (client 1st handle @~1331)", p5, 2883, 1400);
                    DumpRegion("rebuild merged head 700 (SNA region, compare ch78)", mergedBuf, rebuiltBits, 700);
                }
                else
                {
                    // ch78/ch117: dump the merged buffer head — ch78's client first block
                    // sits at 680 (SNA prelude); ch117's update group starts raw at 0
                    // (the first fail and the block structure live in the head).
                    DumpRegion("rebuild merged head 700", mergedBuf, rebuiltBits, 700);
                }
                lines.Add("");
            }

            string outPath = ResolveRepoOutput("gt_merged_window_diag.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(60)) output.WriteLine(l);
            Assert.True(true);
        }
    }
}
