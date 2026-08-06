using System.Text.RegularExpressions;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Diagnostic probe for the S→C bunch-framing desync. This is NOT a pass/fail
/// verification — it writes a detailed alignment report to
/// <c>Debugging/output/framing_probe.txt</c> telling us WHERE the framing walker
/// first diverges from the client, and why.
///
/// The client trace (ClientLogs/x64dbg_TraceExecLogger.txt) is the oracle:
///   - `=== RCP (entry) === ... pos=S total=T` — the client's content-block walk
///     over each logical region; `total` = the region's total bits (matches the
///     `Completed Partial ... NumBits Total` value, e.g. 1314).
///   - `Bunch Create <ch>: ... ChSequence: <seq>, bPartialInitial/Final` — channel
///     bunch creation events.
///   - `Completed Partial Bunch. Channel: <ch> ChSequence: <s>. NumBits Total: N` —
///     the reassembled region size for a partial chain.
///
/// Expected outputs:
///   - emulator regions (PartialReassembler.CompletedCount) should approach the
///     client's 15,685 regions; the report prints the RCP-grouped client count.
///   - emulator region[i].ContentBits should equal client region[i].total in the
///     same stream order; the FIRST mismatch localizes the first bad packet.
///   - a per-packet bunch histogram shows whether whole packets fail (0 bunches)
///     or a later bunch desyncs.
/// All events in the trace are logged twice (identical DebugString), so we dedupe.
/// </summary>
public sealed class FramingTraceAlignmentTests
{
    private static readonly string FixturePath =
        Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

    private static readonly Regex BunchCreateRe = new(
        @"Bunch Create (\d+): ChName .*?ChSequence: (\d+), bReliable: (\d), bPartial: (\d), bPartialInitial: (\d), bPartialFinal: (\d)",
        RegexOptions.Compiled);

    private static readonly Regex CompletedPartialRe = new(
        @"Completed Partial Bunch\. Channel: (\d+) ChSequence: (\d+)\. NumBits Total: (\d+)",
        RegexOptions.Compiled);

    private static readonly Regex RcpEntryRe = new(
        @"^=== RCP \(entry\) === reader=(\d+) pos=(\d+) total=(\d+) buf=(?:0x)?([0-9A-Fa-f]+)$",
        RegexOptions.Compiled);

    // The per-packet oracle: "Received: Channel[C]. Seq S. PacketId P" (client receive log).
    private static readonly Regex ReceivedBunchRe = new(
        @"Received: Channel\[(\d+)\]\. Seq (\d+)\. PacketId: (\d+)",
        RegexOptions.Compiled);

    // "Reliable Bunch, Channel C Sequence S: Size H+P" — H = header bits, P = payload BYTES.
    private static readonly Regex SizeRe = new(
        @"Reliable Bunch, Channel (\d+) Sequence (\d+): Size ([\d.]+)\+([\d.]+)",
        RegexOptions.Compiled);

    /// <summary>Find the repo root (the dir containing AOC-ROTP-CS.sln).</summary>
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

    private static string TracePath => Path.Combine(RepoRoot, "ClientLogs", "x64dbg_TraceExecLogger.txt");

    private static string ReportPath => Path.Combine(RepoRoot, "Debugging", "output", "framing_probe.txt");

    // The oracle probe writes its own file — the index-aligned probe shares this
    // report path and truncates it (test order is not guaranteed).
    private static string OracleReportPath => Path.Combine(RepoRoot, "Debugging", "output", "framing_oracle_probe.txt");

    private ReplayData LoadFixture()
    {
        Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
        ReplayData? replay = ReplayData.TryLoad(FixturePath);
        Assert.NotNull(replay);
        return replay!;
    }

    private (List<int> RegionTotals, int CompletedPartial, List<(int Ch, int FinalSeq)>
        CompletedPartials, List<(int Ch, int Seq)> BunchCreates) ParseClientTrace()
    {
        var regionTotals = new List<int>();
        var completedPartials = new List<(int, int)>();
        var bunchCreates = new List<(int, int)>();
        var seenBunch = new HashSet<string>();
        var seenComplete = new HashSet<string>();
        int? curRegionTotal = null;

        foreach (string raw in File.ReadLines(TracePath))
        {
            var m = RcpEntryRe.Match(raw);
            if (m.Success)
            {
                int start = int.Parse(m.Groups[2].Value);
                int total = int.Parse(m.Groups[3].Value);
                // A new region begins when the block stream restarts at pos=0.
                if (start == 0 || curRegionTotal is null)
                    regionTotals.Add(total);
                curRegionTotal = total;
                continue;
            }

            m = BunchCreateRe.Match(raw);
            if (m.Success)
            {
                if (seenBunch.Add(raw))
                    bunchCreates.Add((int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
                continue;
            }

            m = CompletedPartialRe.Match(raw);
            if (m.Success)
            {
                if (seenComplete.Add(raw))
                    completedPartials.Add((int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
            }
        }
        return (regionTotals, completedPartials.Count, completedPartials, bunchCreates);
    }

    /// <summary>Emulate walker + reassembler over the whole replay, returning the
    /// list of completed regions, the per-packet bunch histogram, the count of
    /// packets that produced zero bunches, and the reassembly drop count.</summary>
    private static (List<CompletedRegion> Regions, Dictionary<int, int> BunchHistogram,
        int ZeroBunchPackets, int Drops) WalkAll(ReplayData replay)
    {
        var regions = new List<CompletedRegion>();
        var hist = new Dictionary<int, int>();
        int zero = 0;

        void OnRegion(CompletedRegion region) => regions.Add(region);

        var reassembler = new PartialReassembler(OnRegion);
        foreach (ReplayPacket rpkt in replay.Packets)
        {
            if (rpkt.BunchBits == 0) continue;
            var chunks = BunchFramingWalker.FramePacket(rpkt);
            hist[chunks.Count] = hist.GetValueOrDefault(chunks.Count) + 1;
            if (chunks.Count == 0) zero++;
            foreach (var chunk in chunks)
                reassembler.Feed(chunk, rpkt.Raw);
        }
        reassembler.AbandonAll();
        return (regions, hist, zero, reassembler.DropCount);
    }

    [Fact]
    public void FramingAlignmentProbe_WritesReport()
    {
        ReplayData replay = LoadFixture();
        Assert.True(File.Exists(TracePath), $"trace missing: {TracePath}");

        var (regions, hist, zero, drops) = WalkAll(replay);
        var (clientRegions, completedPartial, _, _) = ParseClientTrace();

        int n = Math.Min(regions.Count, clientRegions.Count);
        var mismatches = new List<(int idx, int emu, int cli)>();
        for (int i = 0; i < n; i++)
            if (regions[i].ContentBits != clientRegions[i])
                mismatches.Add((i, regions[i].ContentBits, clientRegions[i]));

        int firstDiv = mismatches.Count > 0 ? mismatches[0].idx : -1;

        using var sw = new StreamWriter(ReportPath);
        sw.WriteLine("=== S->C bunch framing alignment probe ===");
        sw.WriteLine($"emulator completed regions : {regions.Count}");
        sw.WriteLine($"client   RCP-logged regions: {clientRegions.Count}  (target ~15685)");
        sw.WriteLine($"trace completed partials   : {completedPartial}  (client partial-chain regions)");
        sw.WriteLine($"reassembler drops          : {drops}");
        sw.WriteLine($"packets yielding 0 bunches : {zero}");
        sw.WriteLine($"per-packet bunch histogram : {string.Join(", ", hist.OrderBy(k => k.Key).Select(k => $"{k.Key}->{k.Value}"))}");
        sw.WriteLine($"aligned region-content matches: {n - mismatches.Count}/{n}");
        sw.WriteLine($"FIRST divergence region idx : {firstDiv}");

        sw.WriteLine($"per-channel emu regions     : {string.Join(", ", regions.GroupBy(r => r.Channel).OrderBy(g => g.Key).Select(g => $"ch{g.Key}->{g.Count()}"))}");
        int nonActor = regions.Count(r => r.Channel < 3);
        sw.WriteLine($"emu regions on ch0/1/2 (Control/Voice/DataStream): {nonActor}  (client never RCP-walks these)");

        sw.WriteLine();
        sw.WriteLine("--- first 24 regions side-by-side (emu ContentBits vs client total) ---");
        for (int i = 0; i < Math.Min(24, Math.Max(regions.Count, clientRegions.Count)); i++)
        {
            string er = i < regions.Count ? $"{regions[i].ContentBits}(ch{regions[i].Channel},seq{regions[i].ChSeq})" : "—";
            string cr = i < clientRegions.Count ? $"{clientRegions[i]}" : "—";
            string mark = (i < regions.Count && i < clientRegions.Count && regions[i].ContentBits == clientRegions[i]) ? "OK" : "!!";
            sw.WriteLine($"  region[{i,4}]  emu={er,20}  cli={cr,6}  {mark}");
        }

        sw.WriteLine();
        sw.WriteLine($"--- first {Math.Min(25, mismatches.Count)} content mismatches (emulator index -> emu vs cli bits) ---");
        for (int i = 0; i < Math.Min(25, mismatches.Count); i++)
            sw.WriteLine($"  idx={mismatches[i].idx}: emu={mismatches[i].emu} cli={mismatches[i].cli}");
        sw.Flush();

        // Pure diagnostic — never a hard failure. The report is the artifact.
        Assert.True(true);
    }

    /// <summary>
    /// Per-packet (channel, seq) framing accuracy against the client's receive log
    /// oracle: "Received: Channel[C]. Seq S. PacketId P" lines. The client RCP walk
    /// includes the emulator's SYNTHETIC spawn traffic (PacketId 7916+), which the
    /// replay dump does not contain, so the index-aligned probe above is contaminated;
    /// this one compares packet-by-packet, which is immune.
    /// </summary>
    [Fact]
    public void FramingOracle_ReportsPerPacketChannelSeqAccuracy()
    {
        ReplayData replay = LoadFixture();
        Assert.True(File.Exists(TracePath), $"trace missing: {TracePath}");

        // packetId -> ordered list of (channel, seq) the client received
        var oracle = new Dictionary<int, List<(int ch, int seq)>>();
        var sizes = new List<(int ch, int seq, double headBits, double payloadBytes)>();
        foreach (string raw in File.ReadLines(TracePath))
        {
            var m = ReceivedBunchRe.Match(raw);
            if (m.Success)
            {
                int ch = int.Parse(m.Groups[1].Value);
                int seq = int.Parse(m.Groups[2].Value);
                int pkt = int.Parse(m.Groups[3].Value);
                if (!oracle.TryGetValue(pkt, out var list))
                    oracle[pkt] = list = new List<(int, int)>();
                if (!list.Contains((ch, seq))) list.Add((ch, seq));
            }
            m = SizeRe.Match(raw);
            if (m.Success)
            {
                sizes.Add((int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                    double.Parse(m.Groups[3].Value), double.Parse(m.Groups[4].Value)));
            }
        }

        int exact = 0, partial = 0, missed = 0, wrong = 0, checkedCount = 0;
        var firstBad = new List<string>();
        var payloadMismatch = new List<(int ch, int seq, int oracleBits, int emuBits)>();
        var sizeLookup = sizes.ToHashSet();

        foreach (ReplayPacket rpkt in replay.Packets)
        {
            if (rpkt.BunchBits == 0) continue;
            if (!oracle.TryGetValue(rpkt.OriginalSeq, out var expected)) continue; // not in oracle window
            checkedCount++;
            var got = BunchFramingWalker.FramePacket(rpkt)
                .Select(c => (c.Channel, c.ChSeq))
                .ToList();
            if (got.Count == 0) { missed++; continue; }
            if (got.SequenceEqual(expected)) { exact++; continue; }
            // count how many of the expected (ch, seq) pairs appear in the walker output
            int hits = got.Count(g => expected.Contains(g));
            if (hits > 0) partial++; else wrong++;
            if (firstBad.Count < 10)
                firstBad.Add($"pkt={rpkt.OriginalSeq}: oracle={string.Join(";", expected)} walker={string.Join(";", got)}");
        }

        // content-bits per bunch: walker bdb vs oracle "Size H+P" (P bytes * 8)
        foreach (ReplayPacket rpkt in replay.Packets)
        {
            if (rpkt.BunchBits == 0) continue;
            foreach (var c in BunchFramingWalker.FramePacket(rpkt))
            {
                var hit = sizeLookup.FirstOrDefault(s => s.ch == c.Channel && s.seq == c.ChSeq);
                if (hit == default) continue;
                int oracleBits = (int)Math.Round(hit.payloadBytes * 8.0);
                if (oracleBits != c.ContentBitCount && payloadMismatch.Count < 10)
                    payloadMismatch.Add((c.Channel, c.ChSeq, oracleBits, c.ContentBitCount));
            }
        }

        var report = new StreamWriter(OracleReportPath);
        report.WriteLine();
        report.WriteLine("=== per-packet (channel, seq) framing oracle ===");
        report.WriteLine($"oracle packets: {oracle.Count}  checked (in replay window): {checkedCount}");
        report.WriteLine($"exact match  : {exact}   partial : {partial}   wrong: {wrong}   missed(0 bunches): {missed}");
        foreach (var s in firstBad) report.WriteLine($"  BAD {s}");
        report.WriteLine($"payload-bits mismatches (oracle Size vs walker bdb), first 10: {payloadMismatch.Count}");
        foreach (var p in payloadMismatch) report.WriteLine($"  ch={p.ch} seq={p.seq}: oracle={p.oracleBits} walker={p.emuBits}");
        report.Flush();
        report.Close();

        Assert.True(true);
    }

    /// <summary>
    /// Corrected packetId mapping: ReplayLoop sends replay packets with
    /// session.OutSeq (starts at 14265 = InitialSeq), advancing ONLY on successful
    /// builds (BunchBits &gt; 0). So client PacketId P = 14265 + (index of this replay
    /// packet among BunchBits&gt;0 packets). The client trace's PacketId 14289 therefore
    /// maps to a DIFFERENT replay packet than OriginalSeq 14289 — the naive
    /// oracle[OriginalSeq] keying is contaminated. This probe resolves each oracle
    /// packetId to its real replay packet via send order and re-checks alignment.
    /// </summary>
    [Fact]
    public void FramingOracle_RecheckBySentOrderMapping()
    {
        ReplayData replay = LoadFixture();
        Assert.True(File.Exists(TracePath), $"trace missing: {TracePath}");

        // oracle: client PacketId -> ordered (ch, seq) list received
        var oracle = new Dictionary<int, List<(int ch, int seq)>>();
        foreach (string raw in File.ReadLines(TracePath))
        {
            var m = ReceivedBunchRe.Match(raw);
            if (!m.Success) continue;
            int ch = int.Parse(m.Groups[1].Value);
            int seq = int.Parse(m.Groups[2].Value);
            int pkt = int.Parse(m.Groups[3].Value);
            if (!oracle.TryGetValue(pkt, out var list))
                oracle[pkt] = list = new List<(int, int)>();
            if (!list.Contains((ch, seq))) list.Add((ch, seq));
        }

        // map replay send order -> packetId
        var replayBySentId = new Dictionary<int, ReplayPacket>();
        ushort outSeq = replay.InitialSeq;
        foreach (ReplayPacket rpkt in replay.Packets)
        {
            if (rpkt.BunchBits == 0) continue;
            replayBySentId[outSeq] = rpkt;
            outSeq = (ushort)((outSeq + 1) & GamePacketConstants.SeqMask);
        }

        int exact = 0, wrong = 0, missed = 0, checkedCount = 0;
        var firstBad = new List<string>();

        foreach ((int pktId, var expected) in oracle)
        {
            if (!replayBySentId.TryGetValue(pktId, out var rpkt)) continue; // synthetic/out of replay
            checkedCount++;
            var got = BunchFramingWalker.FramePacket(rpkt)
                .Select(c => (c.Channel, c.ChSeq))
                .ToList();
            if (got.Count == 0) { missed++; continue; }
            if (got.SequenceEqual(expected)) { exact++; continue; }
            int hits = got.Count(g => expected.Contains(g));
            if (hits == 0) wrong++;
            if (firstBad.Count < 12)
                firstBad.Add($"pkt={pktId} (replay orig={rpkt.OriginalSeq} idx={replay.Packets.IndexOf(rpkt)} bsb={rpkt.BunchStartBit} bits={rpkt.BunchBits}): oracle={string.Join(";", expected)} walker={string.Join(";", got)}");
        }

        var report = new StreamWriter(Path.Combine(RepoRoot, "Debugging", "output", "framing_oracle_sentorder.txt"));
        report.WriteLine("=== per-packet (channel, seq) oracle, re-keyed by SENT ORDER ===");
        report.WriteLine($"oracle packets: {oracle.Count}  mapped to replay: {checkedCount}");
        report.WriteLine($"exact match  : {exact}   wrong(0 overlap): {wrong}   missed(0 bunches): {missed}");
        foreach (var s in firstBad) report.WriteLine($"  BAD {s}");

        // Dump the replay packet that the client logged as PacketId 14289 (ch3 chain).
        if (replayBySentId.TryGetValue(14289, out var p14289))
        {
            report.WriteLine();
            report.WriteLine("===== client PacketId 14289 -> replay packet (sent-order mapping) =====");
            report.WriteLine($"replay OriginalSeq={p14289.OriginalSeq} idx={replay.Packets.IndexOf(p14289)} BunchStartBit={p14289.BunchStartBit} BunchBits={p14289.BunchBits}");
            report.WriteLine($"oracle bunches for 14289: {string.Join(";", oracle.GetValueOrDefault(14289) ?? new List<(int, int)>())}");
            SurgicalBunchDump.DumpWindow(report, p14289);
        }
        else
        {
            report.WriteLine("client PacketId 14289 not in replay send-order window");
        }
        report.Flush();
        report.Close();

        Assert.True(true);
    }

    /// <summary>
    /// Trace the NetGUID export strip on real export-bearing chunks: dump the walker
    /// output for the packets around the ch3 spawn chain (indices 18-26) and, for each
    /// export chunk, replicate the strip grammar with per-step tracing so we can see
    /// exactly where (if anywhere) the production StripExportSection would bail.
    /// </summary>
    [Fact]
    public void ExportsStrip_DiagnosticWritesReport()
    {
        ReplayData replay = LoadFixture();
        var report = new StreamWriter(Path.Combine(RepoRoot, "Debugging", "output", "exports_strip_diag.txt"));
        report.WriteLine("=== exports strip diagnostic (packets 18..26) ===");

        int pktIdx = 0;
        foreach (ReplayPacket rpkt in replay.Packets)
        {
            if (pktIdx > 26) break;
            if (pktIdx < 18) { pktIdx++; continue; }
            var chunks = BunchFramingWalker.FramePacket(rpkt);
            report.WriteLine($"\npkt[{pktIdx}] origSeq={rpkt.OriginalSeq} bsb={rpkt.BunchStartBit} bits={rpkt.BunchBits} " +
                $"hpkt={rpkt.HasPktInfo} hsrv={rpkt.HasSrvFrame} chunks={chunks.Count}");
            foreach (var c in chunks)
            {
                report.WriteLine($"  chunk ch={c.Channel} seq={c.ChSeq} rel={c.IsReliable} part={c.IsPartial} " +
                    $"init={c.PartialInitial} fin={c.PartialFinal} exp={c.HasExports} " +
                    $"start={c.ContentStartBit} bdb={c.ContentBitCount}");
                if (!c.HasExports) continue;
                int stripped = TraceStrip(report, rpkt.Raw, c.ContentStartBit, c.ContentBitCount);
                report.WriteLine($"  -> strip result: {stripped} (remaining {c.ContentBitCount - stripped})");
            }
            pktIdx++;
        }
        report.Flush();
        report.Close();

        Assert.True(true);
    }

    /// <summary>Mirror of StripExportSection with step tracing. Returns strip length (0 = bail).</summary>
    private static int TraceStrip(StreamWriter w, byte[] raw, int startBit, int totalBits)
    {
        byte[] content = new byte[(totalBits + 7) / 8];
        for (int i = 0; i < totalBits; i++)
        {
            int bit = (raw[(startBit + i) >> 3] >> ((startBit + i) & 7)) & 1;
            if (bit != 0) content[i >> 3] |= (byte)(1 << (i & 7));
        }
        w.WriteLine($"    content[0..64]: {Convert.ToHexString(content.Take(64).ToArray())}");
        var r = new Ue5BitReader(content, totalBits);

        int gate = r.ReadBit();
        w.WriteLine($"    gate={gate}");
        if (gate == 1) return 0;
        uint count = r.ReadUInt32();
        w.WriteLine($"    count={count}  pos={r.Position}");
        if (count == 0 || count > 1000) return 0;

        for (uint i = 0; i < count; i++)
        {
            w.Write($"    entry{i} pos={r.Position}");
            if (!TraceEntry(w, ref r, 0))
            {
                w.WriteLine($" -> BAIL at entry{i} (pos={r.Position}, remaining={r.RemainingBits})");
                return 0;
            }
            w.WriteLine();
        }
        w.WriteLine($"    done pos={r.Position} / {totalBits} remaining={totalBits - r.Position}");
        return r.Position;
    }

    private static bool TraceEntry(StreamWriter w, ref Ue5BitReader r, int depth)
    {
        if (r.RemainingBits < 128) return false;
        ulong lo = r.ReadUInt64();
        ulong hi = r.ReadUInt64();
        if (lo == 0)
        {
            w.Write($" NULL-guid@{r.Position - 128}");
            return true;
        }
        if (r.RemainingBits < 8) return false;
        byte flags = r.ReadUInt8();
        w.Write($" guid={lo:X16}{hi:X16} flags={flags}");
        if ((flags & 1) == 0) return true;
        if (!TraceEntry(w, ref r, depth + 1)) return false;
        if (r.RemainingBits < 32) return false;
        int len = unchecked((int)r.ReadUInt32());
        w.Write($" pathLen={len}");
        if (len == 0) { /* empty */ }
        else if (len > 0 && len < 0x100000)
        {
            if (r.RemainingBits < len * 8) return false;
            r.Position += len * 8;
        }
        else if (len < 0 && len > -0x100000)
        {
            if (r.RemainingBits < -len * 16) return false;
            r.Position += -len * 16;
        }
        else return false;
        if ((flags & 4) != 0)
        {
            if (r.RemainingBits < 32) return false;
            r.Position += 32;
            w.Write(" cks");
        }
        return true;
    }

    /// <summary>
    /// Derive the live OutSeq base offset empirically. ReplayLoop starts OutSeq at the
    /// handshake serverSeq, but the map-load wait sends keepalives (each advancing
    /// OutSeq) before replay packet #0. The walker parses ch0 reliable bunches
    /// correctly, so we can anchor: client PacketId = base + nonKeepaliveIndex, where
    /// base = live start = InitialSeq + preReplayKeepalives. Each ch0 (channel 0,
    /// seq&gt;0) replay packet whose walker decode matches a trace ch0 entry with the
    /// same seq yields one vote for base = tracePktId - InitialSeq - nonKeepaliveIdx.
    /// The modal vote is the correct base (assuming no keepalives were interleaved
    /// mid-stream in the traced run — vote consistency confirms this).
    /// </summary>
    [Fact]
    public void FramingOracle_DeriveLiveOutSeqBase()
    {
        ReplayData replay = LoadFixture();
        Assert.True(File.Exists(TracePath), $"trace missing: {TracePath}");

        // trace: (PacketId, ch, seq) for ch0 reliable bunches
        var traceCh0 = new List<(int pkt, int ch, int seq)>();
        foreach (string raw in File.ReadLines(TracePath))
        {
            var m = ReceivedBunchRe.Match(raw);
            if (m.Success && m.Groups[1].Value == "0")
                traceCh0.Add((int.Parse(m.Groups[3].Value), 0, int.Parse(m.Groups[2].Value)));
        }
        var ch0Seqs = traceCh0.Select(t => (t.pkt, t.seq)).Distinct().ToList();

        // walker-decode every replay packet with BunchBits>0, keyed by nonKeepaliveIdx
        var votes = new List<(int replayIdx, int nonKeepaliveIdx, int baseCandidate)>();
        int k = 0;
        foreach (ReplayPacket rpkt in replay.Packets)
        {
            if (rpkt.BunchBits == 0) continue;
            var got = BunchFramingWalker.FramePacket(rpkt);
            foreach (var c in got)
            {
                if (c.Channel != 0 || c.ChSeq == 0) continue;
                var hit = ch0Seqs.FirstOrDefault(x => x.seq == c.ChSeq);
                if (hit.pkt == 0 && hit.seq == 0) continue;
                votes.Add((replay.Packets.IndexOf(rpkt), k, hit.pkt - replay.InitialSeq - k));
            }
            k++;
        }

        var histogram = votes.GroupBy(v => v.baseCandidate)
            .OrderByDescending(g => g.Count())
            .Select(g => $"{g.Key}->{g.Count()}")
            .ToList();

        var report = new StreamWriter(Path.Combine(RepoRoot, "Debugging", "output", "framing_oracle_base.txt"));
        report.WriteLine("=== derive live OutSeq base from ch0 anchors ===");
        report.WriteLine($"trace ch0 entries: {ch0Seqs.Count}   ch0 votes: {votes.Count}");
        report.WriteLine($"base candidates (candidate->votes): {string.Join(" ", histogram.Take(8))}");
        int best = votes.GroupBy(v => v.baseCandidate).OrderByDescending(g => g.Count()).First().Key;
        report.WriteLine($"BEST base offset (live OutSeq start - InitialSeq): {best}");
        report.WriteLine($"  -> live OutSeq start = {replay.InitialSeq + best}");
        report.WriteLine("first 20 votes (replayIdx, nonKeepaliveIdx, baseCandidate):");
        foreach (var v in votes.Take(20))
            report.WriteLine($"  replayIdx={v.replayIdx} nonKeepaliveIdx={v.nonKeepaliveIdx} base={v.baseCandidate}");
        report.Flush();
        report.Close();

        Assert.True(true);
    }
}