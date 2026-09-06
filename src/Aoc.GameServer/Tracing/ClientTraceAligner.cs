using Aoc.GameServer.Replay;

namespace Aoc.GameServer.Tracing
{
    // Stage 6 v2 (2026-09-06) — the join the original aligner used is
    // unsatisfiable, and v2 implements the join the IDA + real-trace evidence
    // supports:
    //
    //   1. The client's RCP BP (entry of ReadContentBlockPayload, RVA 0x3F2DA40)
    //      reads rdx = the FInBunch object itself (the content loop in
    //      sub_3F2A2A0 passes the FInBunch as its reader; there is no per-bunch
    //      SetData re-scope on that path). The BP logs:
    //        pos   = [rdx+0xA8] = FBitReader::Pos of the FInBunch's embedded reader
    //        total = [rdx+0xA0] = FBitReader::TotalBits of that reader
    //      The content loop reads content blocks until the reader's AtEnd
    //      (vtable slot 56) or the channel's [a1+404] flag == 1 — i.e. the walk
    //      is bounded by the bunch data span, not by any other cursor.
    //
    //   2. FInBunch's TotalBits equals the bunch's declared BunchDataBits (the
    //      wire field PacketParser reads at PacketParser.cs:344) for
    //      well-formed bunches — the probe measured 92.4% of the trace's RCP
    //      totals present in the fixture's BDB multiset (weighted).
    //
    //   3. pos is the block-header offset RELATIVE to the bunch data span start.
    //      The fixture's ContentStartBit is absolute within the packet (outer
    //      header + prior bunches included). The original aligner joined
    //      (absolute ContentStartBit, BDB) against (span-relative pos, BDB) —
    //      different origins, so 0% agreement was the mathematically expected
    //      result, not a reader bug.
    //
    // v2 oracle (population-level; used when the trace carries no per-bunch
    // identity, i.e. captures from the pre-2026-09-05 BP set):
    //   region-level : a trace bunch region's Total == a GT bunch's DeclaredBDB
    //   block-level  : the region's pos sequence (client block-header offsets
    //                  within the span) == the GT walk's per-block start
    //                  sequence (relative to the bunch content start), exactly.
    //
    // Stage 6 v3 (2026-09-05) — the updated capture (Debugging/x64_breakpoints.csv)
    // adds a per-bunch identity BP at the header-dispatch merge point 0x4231CAB
    // (sub_4230D50), reached by EVERY bunch kind, logging (Channel, Sequence,
    // parsed flags, bunch flags, Pos, Total, reader). With that in hand the
    // join becomes per-bunch and exact:
    //
    //   1. Each HDR event delimits one trace "bunch window"; all RCP / SNA /
    //      export / ProcessBunch events between two HDRs belong to that bunch.
    //   2. The join key is the per-channel ordinal: the k-th window on channel
    //      c == the k-th GT-parsed header on channel c. Both sides count every
    //      parsed header in stream order (control bunches, close bunches, and
    //      partial fragments included), so the ordinal streams line up as long
    //      as the client and the GT reader parse the same header sequence. A
    //      (Channel, Sequence) cross-check is recorded for reliable bunches.
    //      (Sequence is only written by the client's header parse on the
    //      reliable path — sub_4230D50 stores var_37C from the CheckSequence
    //      SIP — so it is a cross-check, not the key.)
    //   3. Per matched pair the oracle compares:
    //        TotalBits   : window HdrTotal == GT DeclaredBDB
    //        block starts: client RCP pos seq == GT block-start seq (delta 0)
    //                      a constant positive delta is the post-SNA prelude
    //                      residual (the PC +40 all-zero tail) — reported, not
    //                      tuned away
    //        export span : client ExportExit-ExportEntry == GT StripExportSection
    //        SNA span    : client SnaRet-SnaEntry == GT SNA skip (SpawnHeaderReader)
    //        SNA tail    : client firstRcp - SnaRet (GT consumes 0 — the residual)
    //   The v2 population metrics (regions, BDB match) are still computed for
    //   every run so old and new captures stay comparable.

    /// <summary>
    /// One trace bunch window: the span between one HDR identity event and the
    /// next, carrying every per-bunch event the client logged for that bunch.
    /// <see cref="Channel"/> &lt; 0 marks a synthetic window holding orphan
    /// events that arrived before the first HDR (smoke fixtures only).
    /// </summary>
    internal sealed class TraceBunchWindow
    {
        public int Channel = -1;
        public uint Sequence;
        public uint ParsedFlags;
        public uint BunchFlags;
        public ulong? HdrPos;
        public ulong? HdrTotal;
        public long HdrLine = -1;
        public ulong? PbChannelPtr;
        public ulong? PbActor;
        public ulong? PbPos;
        public ulong? PbTotal;
        public ulong? ExportEntryPos;
        public ulong? ExportExitPos;
        public ulong? SnaEntryPos;
        public ulong? SnaPostVelPos;
        public ulong? SnaRetPos;
        public ulong? SnaActor;
        public List<ulong> RcpPos = new();
        public List<ulong> PreBlockPos = new();
    }

    /// <summary>
    /// One GT-bunch row in the per-bunch report: the strict GT walk's bunch
    /// record paired with the trace-side evidence. In v2 mode
    /// (<see cref="ClientTraceAlignment.IdentityJoinEnabled"/> == 0)
    /// <see cref="BunchAgree"/> is the population-level oracle: some trace
    /// region has Total == <see cref="ContentBitCount"/> and a pos sequence
    /// exactly equal to this bunch's GT block-start sequence. In v3 mode
    /// (== 1) <see cref="BunchAgree"/> is the per-bunch identity oracle: the
    /// bunch's (channel, ordinal) window exists, its TotalBits matches, and
    /// its client block-start sequence equals the GT's with delta 0.
    /// </summary>
    public readonly record struct ClientBunchAlignment(
        int ReplayPktIdx,
        ushort OriginalSeq,
        int ClientPacketId,
        int ReplayBunchIdx,
        int Channel,
        int ChSequence,
        int Ordinal,
        int ContentStartBit,
        int ContentBitCount,
        int ClientPos,
        int ClientTotal,
        bool BunchAgree,
        bool WindowObserved,
        bool TotalMatch,
        int GtExportBits,
        int ClientExportLen,
        int GtSnaBits,
        int ClientSnaLen,
        int ClientSnaTail,
        int TailShift,
        bool SeqCrossCheck);

    /// <summary>
    /// One trace bunch region (a consecutive run of RCP entries with the same
    /// Total and strictly increasing Pos) and its fixture-side evidence.
    /// <see cref="BlockMatched"/> is the block-level oracle: the region's pos
    /// sequence exactly equals some GT bunch's block-start sequence among
    /// bunches with DeclaredBDB == <see cref="RegionTotal"/>.
    /// </summary>
    public readonly record struct ClientRegionAlignment(
        int RegionTotal,
        int ClientBlockCount,
        string ClientPosSeq,
        bool BdbMatched,
        int CandidateBunches,
        bool BlockMatched,
        int ExamplePktIdx,
        int ExampleBunchIdx,
        string ExampleCsharpStarts);

    /// <summary>
    /// Per-run alignment result: per-GT-bunch rows, per-trace-region rows, and
    /// the T2 packet-coverage counters (informational — the T2 sent-order
    /// mapping is no longer used for matching).
    /// </summary>
    public sealed class ClientTraceAlignment
    {
        public List<ClientBunchAlignment> Bunches { get; } = new();
        public List<ClientRegionAlignment> Regions { get; } = new();
        /// <summary>Number of P1 (BunchBits>0) replay packets in the T2 window.</summary>
        public int AlignedPackets { get; set; }
        /// <summary>Number of replay packets with at least one agreed bunch.</summary>
        public int MatchedPackets { get; set; }
        /// <summary>Number of trace bunch regions (after pos-reset splitting).</summary>
        public int TraceRegions { get; set; }
        /// <summary>Trace regions whose Total equals some GT bunch's DeclaredBDB.</summary>
        public int BdbMatchedRegions { get; set; }
        /// <summary>Trace regions with a BDB match AND an exact block-sequence match.</summary>
        public int BlockMatchedRegions { get; set; }
        // Stage 6 v3 identity-join counters (all zero in v2 mode).
        /// <summary>1 when the trace carries per-bunch HDR identity events (v3 join active), else 0.</summary>
        public int IdentityJoinEnabled { get; set; }
        /// <summary>Trace bunch windows (HDR events, including synthetic orphan windows).</summary>
        public int TraceWindows { get; set; }
        /// <summary>GT bunches whose (channel, ordinal) window was found in the trace.</summary>
        public int WindowsMatched { get; set; }
        /// <summary>Trace windows (Channel &gt;= 0) for which no GT bunch claimed the (channel, ordinal) slot.</summary>
        public int UnmatchedWindows { get; set; }
        /// <summary>Matched bunches whose window TotalBits == declared BDB.</summary>
        public int TotalMatches { get; set; }
        /// <summary>Matched bunches with export events on both sides (denominator of ExportLenMatches).</summary>
        public int ExportLenCompared { get; set; }
        /// <summary>Matched bunches whose client export span equals the GT StripExportSection count.</summary>
        public int ExportLenMatches { get; set; }
        /// <summary>Matched bunches with SNA events on both sides (denominator of SnaLenMatches).</summary>
        public int SnaLenCompared { get; set; }
        /// <summary>Matched bunches whose client SNA span equals the GT SNA skip.</summary>
        public int SnaLenMatches { get; set; }
        /// <summary>Reliable matched bunches where GT CheckSeq &gt; 0 (denominator of SeqCrossPass).</summary>
        public int SeqCrossCompared { get; set; }
        /// <summary>Reliable matched bunches whose client Sequence equals GT CheckSeq.</summary>
        public int SeqCrossPass { get; set; }
    }

    /// <summary>
    /// Stage 6 v2/v3 — joins the parsed client trace against
    /// <see cref="ReplayData"/>. v2 oracle: (BDB, block-start sequence),
    /// population-level. v3 oracle (active when the trace carries HDR
    /// identity events): per-bunch exact join on (channel, ordinal).
    /// See the file header for the IDA evidence behind the join semantics.
    /// </summary>
    public static class ClientTraceAligner
    {
        /// <summary>
        /// Run the alignment. Groups the trace's RCP entries into bunch regions
        /// (v2) and, when the trace carries per-bunch identity events, into
        /// per-HDR bunch windows (v3); compares both against the strict GT
        /// content walk of the fixture.
        /// </summary>
        /// <param name="replay">The replay fixture (replay_data.bin parsed).</param>
        /// <param name="events">The parsed client trace events (from <see cref="ClientTraceReader"/>).</param>
        public static ClientTraceAlignment Align(ReplayData replay, IEnumerable<ClientTraceEvent> events)
        {
            ClientTraceAlignment result = new();

            // ── Trace side: RCP entries → bunch regions. ──
            // A region is a consecutive run of RCP events with the same Total
            // whose Pos is strictly increasing. Within one bunch the client's
            // reader Pos advances monotonically (every block header consumes
            // bits); a new bunch re-scopes the same reader slot, so its first
            // block's pos restarts from that bunch's prelude offset (often the
            // same value as the previous bunch's first pos). A non-increasing
            // pos is therefore a reliable bunch boundary — this also splits
            // consecutive bunches that happen to share a Total.
            var regions = new List<(int Total, ulong FirstReader, List<int> PosSeq)>();
            foreach (var ev in events)
            {
                if (!ev.IsPerRegion) continue;
                if (!ev.Pos.HasValue || !ev.Total.HasValue) continue;
                int pos = (int)ev.Pos.Value;
                int total = (int)ev.Total.Value;
                if (regions.Count > 0)
                {
                    var last = regions[^1];
                    if (last.Total == total && pos > last.PosSeq[^1])
                    {
                        last.PosSeq.Add(pos);
                        continue;
                    }
                }
                regions.Add((total, ev.ReaderAddress ?? 0UL, new List<int> { pos }));
            }
            result.TraceRegions = regions.Count;

            // Region identity for the per-bunch lookup: (Total, pos-seq string).
            var regionKeys = new Dictionary<(int Total, string Seq), int>(); // → first pos
            foreach (var r in regions)
            {
                var key = (r.Total, string.Join(',', r.PosSeq));
                if (!regionKeys.ContainsKey(key)) regionKeys[key] = r.PosSeq[0];
            }
            var regionTotals = new HashSet<int>(regions.Select(r => r.Total));

            // ── Trace side (v3): per-HDR bunch windows. ──
            var windows = BuildWindows(events);
            bool v3 = windows.Any(w => w.Channel >= 0);
            result.IdentityJoinEnabled = v3 ? 1 : 0;
            result.TraceWindows = windows.Count;
            var windowByChanOrd = new Dictionary<(int Ch, int Ord), TraceBunchWindow>();
            {
                var perChan = new Dictionary<int, int>();
                foreach (var w in windows)
                {
                    if (w.Channel < 0) continue;
                    int ord;
                    perChan.TryGetValue(w.Channel, out int c);
                    perChan[w.Channel] = c + 1;
                    ord = c;
                    if (!windowByChanOrd.ContainsKey((w.Channel, ord)))
                        windowByChanOrd[(w.Channel, ord)] = w;
                }
            }

            // ── Fixture side: single GT content walk; per-bunch rows + BDB index. ──
            int nonKeepaliveIndex = 0;
            int initialSeq = replay.InitialSeq;
            int clientPacketBase = initialSeq + 4; // +4 = NMT hello/join/welcome/time/netspeed

            var candidatesByBdb = new Dictionary<int, List<(int PktIdx, int BunchIdx, int[] Starts)>>();
            var matchedPackets = new HashSet<int>();
            // Replay-wide actor-established state so the SNA prelude (3x128b GUIDs + transform)
            // on actor-creation bunches is consumed before the block walk — the first block's
            // start then equals the SNA length, matching the client's reader Pos.
            var actorChannels = new HashSet<int>();
            // v3 join bookkeeping.
            var chanOrdinal = new Dictionary<int, int>();
            var usedWindowKeys = new HashSet<(int Ch, int Ord)>();

            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                result.AlignedPackets++;
                int clientPacketId = clientPacketBase + nonKeepaliveIndex;
                nonKeepaliveIndex++;

                var (bunches, blocks) = GtContentPath.WalkPacket(rp, actorChannels);
                for (int bi = 0; bi < bunches.Count; bi++)
                {
                    GtBunchRecord gb = bunches[bi];

                    // v3 ordinal: every GT-parsed header advances its channel's
                    // ordinal (matching the client's HDR population, which
                    // includes control/close/BDB-0 bunches).
                    int ord;
                    chanOrdinal.TryGetValue(gb.Channel, out int oc);
                    chanOrdinal[gb.Channel] = oc + 1;
                    ord = oc;

                    if (gb.DeclaredBDB <= 0 && !v3) continue; // v2 rows: BDB>0 bunches only

                    int[] starts = blocks
                        .Where(b => b.BunchIdx == bi)
                        .OrderBy(b => b.FailBit)
                        .Select(b => b.FailBit - gb.ContentStartBit)
                        .ToArray();

                    if (starts.Length > 0)
                    {
                        if (!candidatesByBdb.TryGetValue(gb.DeclaredBDB, out var list))
                        {
                            list = new List<(int, int, int[])>();
                            candidatesByBdb[gb.DeclaredBDB] = list;
                        }
                        list.Add((i, bi, starts));
                    }

                    // v2 population oracle (always computed; THE oracle in v2 mode).
                    bool bdbSeen = regionTotals.Contains(gb.DeclaredBDB);
                    bool v2Agree = false;
                    int clientPos = -1;
                    if (starts.Length > 0 &&
                        regionKeys.TryGetValue((gb.DeclaredBDB, string.Join(',', starts)), out int firstPos))
                    {
                        v2Agree = true;
                        clientPos = firstPos;
                        matchedPackets.Add(i);
                    }

                    // v3 per-bunch identity oracle.
                    bool windowObserved = false;
                    bool totalMatch = false;
                    int tailShift = -1;
                    int clientExportLen = -1;
                    int clientSnaLen = -1;
                    int clientSnaTail = -1;
                    bool seqCross = false;
                    bool v3Agree = false;
                    TraceBunchWindow? w = null;
                    if (v3 && windowByChanOrd.TryGetValue((gb.Channel, ord), out var hit)) w = hit;
                    if (w is not null)
                    {
                        windowObserved = true;
                        usedWindowKeys.Add((gb.Channel, ord));
                        result.WindowsMatched++;
                        totalMatch = w.HdrTotal.HasValue && w.HdrTotal.Value == (ulong)gb.DeclaredBDB;
                        if (totalMatch) result.TotalMatches++;

                        var cpos = w.RcpPos;
                        if (cpos.Count == starts.Length)
                        {
                            if (cpos.Count == 0)
                            {
                                tailShift = 0; // no blocks on either side — vacuously aligned
                            }
                            else
                            {
                                int delta = (int)(cpos[0] - (ulong)starts[0]);
                                if (delta == 0)
                                {
                                    if (cpos.Zip(starts).All(z => z.First == (ulong)z.Second))
                                    {
                                        tailShift = 0;
                                        if (clientPos < 0) clientPos = (int)cpos[0];
                                    }
                                }
                                else if (delta > 0 &&
                                         cpos.Zip(starts).All(z => z.First == (ulong)(z.Second + delta)))
                                {
                                    tailShift = delta; // constant prelude residual (e.g. PC +40 tail)
                                }
                            }
                        }

                        if (w.ExportEntryPos.HasValue && w.ExportExitPos.HasValue)
                        {
                            clientExportLen = (int)(w.ExportExitPos.Value - w.ExportEntryPos.Value);
                            result.ExportLenCompared++;
                            if (clientExportLen == gb.ExportBits) result.ExportLenMatches++;
                        }
                        if (w.SnaEntryPos.HasValue && w.SnaRetPos.HasValue)
                        {
                            clientSnaLen = (int)(w.SnaRetPos.Value - w.SnaEntryPos.Value);
                            result.SnaLenCompared++;
                            if (clientSnaLen == gb.SnaBits) result.SnaLenMatches++;
                        }
                        if (w.SnaRetPos.HasValue && cpos.Count > 0)
                            clientSnaTail = (int)(cpos[0] - w.SnaRetPos.Value);

                        if (gb.CheckSeq > 0)
                        {
                            result.SeqCrossCompared++;
                            if (w.Sequence == (uint)gb.CheckSeq) { seqCross = true; result.SeqCrossPass++; }
                        }

                        v3Agree = windowObserved && totalMatch && tailShift == 0;
                        if (v3Agree) matchedPackets.Add(i);
                    }

                    int clientTotal = w is { HdrTotal: not null }
                        ? (int)w.HdrTotal.Value
                        : (bdbSeen ? gb.DeclaredBDB : -1);

                    result.Bunches.Add(new ClientBunchAlignment(
                        ReplayPktIdx: i,
                        OriginalSeq: rp.OriginalSeq,
                        ClientPacketId: clientPacketId,
                        ReplayBunchIdx: bi,
                        Channel: gb.Channel,
                        ChSequence: gb.CheckSeq,
                        Ordinal: ord,
                        ContentStartBit: gb.ContentStartBit,
                        ContentBitCount: gb.DeclaredBDB,
                        ClientPos: clientPos,
                        ClientTotal: clientTotal,
                        BunchAgree: v3 ? v3Agree : v2Agree,
                        WindowObserved: windowObserved,
                        TotalMatch: totalMatch,
                        GtExportBits: gb.ExportBits,
                        ClientExportLen: clientExportLen,
                        GtSnaBits: gb.SnaBits,
                        ClientSnaLen: clientSnaLen,
                        ClientSnaTail: clientSnaTail,
                        TailShift: tailShift,
                        SeqCrossCheck: seqCross));
                }
            }
            result.UnmatchedWindows = windowByChanOrd.Count - usedWindowKeys.Count;
            result.MatchedPackets = matchedPackets.Count;

            // ── Region side: per-trace-region evidence. ──
            int bdbMatched = 0, blockMatched = 0;
            foreach (var r in regions)
            {
                bool bdbHit = candidatesByBdb.TryGetValue(r.Total, out var cands);
                int candCount = bdbHit ? cands!.Count : 0;
                (int PktIdx, int BunchIdx, int[] Starts)? match = null;
                if (bdbHit)
                {
                    foreach (var c in cands!)
                    {
                        if (c.Starts.Length == r.PosSeq.Count &&
                            c.Starts.Zip(r.PosSeq).All(z => z.First == z.Second))
                        {
                            match = c;
                            break;
                        }
                    }
                }
                if (bdbHit) bdbMatched++;
                if (match != null) blockMatched++;

                result.Regions.Add(new ClientRegionAlignment(
                    RegionTotal: r.Total,
                    ClientBlockCount: r.PosSeq.Count,
                    ClientPosSeq: TruncSeq(r.PosSeq),
                    BdbMatched: bdbHit,
                    CandidateBunches: candCount,
                    BlockMatched: match != null,
                    ExamplePktIdx: match?.PktIdx ?? -1,
                    ExampleBunchIdx: match?.BunchIdx ?? -1,
                    ExampleCsharpStarts: match != null
                        ? TruncSeq(match.Value.Starts)
                        : (bdbHit ? TruncSeq(cands![0].Starts) : "")));
            }
            result.BdbMatchedRegions = bdbMatched;
            result.BlockMatchedRegions = blockMatched;

            return result;
        }

        /// <summary>
        /// Group the parsed trace into per-HDR bunch windows. Each BunchHeader
        /// (direct "HDR" BP line) closes the current window and opens a new one;
        /// every other per-bunch event is attached to the open window. Events
        /// before the first HDR are attached to a synthetic window (Channel -1)
        /// so smoke fixtures with out-of-order lines still parse. Engine-mirrored
        /// kinds (EngineBunchHeader) do NOT open windows — in a real capture the
        /// direct BP line is the authoritative one.
        /// </summary>
        internal static List<TraceBunchWindow> BuildWindows(IEnumerable<ClientTraceEvent> events)
        {
            var windows = new List<TraceBunchWindow>();
            TraceBunchWindow? cur = null;
            foreach (var ev in events)
            {
                if (ev.Kind == ClientTraceKind.BunchHeader)
                {
                    cur = new TraceBunchWindow
                    {
                        Channel = ev.Channel.HasValue ? (int)ev.Channel.Value : -1,
                        Sequence = ev.Sequence ?? 0,
                        ParsedFlags = ev.Flags ?? 0,
                        BunchFlags = ev.BunchFlags ?? 0,
                        HdrPos = ev.Pos,
                        HdrTotal = ev.Total,
                        HdrLine = ev.LineNumber,
                    };
                    windows.Add(cur);
                    continue;
                }

                bool windowish = ev.IsPerRegion || ev.IsProcessBunch || ev.IsSnaEvent || ev.IsExportEvent
                                 || ev.Kind is ClientTraceKind.PbPreBlock or ClientTraceKind.SetChannelActor;
                if (cur is null)
                {
                    if (!windowish) continue;
                    cur = new TraceBunchWindow(); // synthetic orphan window
                    windows.Add(cur);
                }

                switch (ev.Kind)
                {
                    // Direct BP lines only: the engine JSON mirror (EngineRcpEntry)
                    // is a smoke-fixture artifact — counting it would double every
                    // block position. (v2 region building keeps the union, as before.)
                    case ClientTraceKind.RcpEntry:
                        if (ev.Pos.HasValue) cur.RcpPos.Add(ev.Pos.Value);
                        break;
                    case ClientTraceKind.ProcessBunchEntry:
                        cur.PbChannelPtr = ev.ChannelPtr;
                        cur.PbActor = ev.ActorAddress;
                        cur.PbPos = ev.Pos;
                        cur.PbTotal = ev.Total;
                        break;
                    case ClientTraceKind.SnaEntry:
                        cur.SnaEntryPos = ev.Pos;
                        break;
                    case ClientTraceKind.SnaPostVel:
                        cur.SnaPostVelPos = ev.Pos;
                        break;
                    case ClientTraceKind.SnaRet:
                        cur.SnaRetPos = ev.Pos;
                        cur.SnaActor = ev.ActorAddress;
                        break;
                    case ClientTraceKind.PbPreBlock:
                        if (ev.Pos.HasValue) cur.PreBlockPos.Add(ev.Pos.Value);
                        break;
                    case ClientTraceKind.ExportEntry:
                        cur.ExportEntryPos = ev.Pos;
                        break;
                    case ClientTraceKind.ExportExit:
                        cur.ExportExitPos = ev.Pos;
                        break;
                    default:
                        break;
                }
            }
            return windows;
        }

        private static string TruncSeq(IEnumerable<int> seq)
        {
            var it = seq.Take(24).ToList();
            string s = string.Join(',', it);
            return seq is List<int> l && l.Count > 24 ? s + ",…" : s;
        }
    }
}
