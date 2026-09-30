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
        public uint? HdrBdb0;
        public uint? HdrBdb1;
        public uint? HdrBdb2;
        public uint? HdrBdb3;
        public uint? HdrBdb4;
        public uint? HdrBdb5;
        public uint? HdrFb0;
        public uint? HdrFb1;
        public long HdrLine = -1;
        public ulong? PbChannelPtr;
        public ulong? PbActor;
        public ulong? PbPos;
        public ulong? PbTotal;
        public uint? PbPreBlockBdb;
        public ulong? ExportEntryPos;
        public ulong? ExportExitPos;
        public ulong? SnaEntryPos;
        public ulong? SnaPostVelPos;
        public ulong? SnaRetPos;
        public ulong? SnaActor;
        public List<ulong> RcpPos = new();
        // 2026-09-13 (P2.3): the client's per-property sequence from the v4 FH BPs —
        // (wire handle, rangeStart, rangeCount, payloadBits, valueStart pos, resolved
        // FProperty*), paired in event order (handle line → payload line). Block
        // membership = the payload line's Total (the block's payload bits).
        // 2026-09-16: rangeStart/rangeCount = the first range node ([rbx]/[rbx+0x28]);
        // the client's bounded-read Max = rangeStart + 1 + rangeCount (IDA sub_3F2DC60
        // Mode B: slot50(a5, &a6, *a3 + 1 + a3[10])).
        public List<(ulong Handle, uint RangeStart, uint RangeCount, ulong PayloadBits, ulong PosAfterHandle, ulong ValuePos, ulong Prop)> FhProps = new();
        public List<ulong> FhTotals = new();
        internal ulong? _fhPendingHandle;
        internal ulong _fhPendingPos;
        internal uint? _fhPendingRangeStart;
        internal uint? _fhPendingRangeCount;
        // 2026-09-12 (Phase 0.1): distinct RCP-entry Totals seen in this window.
        // The RCP BP (ReadContentBlockPayload entry) reads the FInBunch itself, so
        // its TotalBits is the per-bunch BunchDataBits AFTER SetData — one of the
        // two valid per-bunch BDB sources (the other is the PB entry Total). The
        // merge-point HDR Total is the channel buffer size and is diagnostic-only.
        public List<ulong> RcpTotals = new();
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
        // 2026-09-12 (Phase 0.1) — per-bunch BDB oracle split by source:
        // PbTotalMatch  = the window's PB entry Total ([r13+0xA0] at ProcessBunch
        //                 entry, after SetData) == GT DeclaredBDB.
        // RcpTotalMatch = some RCP entry Total in the window == GT DeclaredBDB.
        // TotalMatch    = PbTotalMatch || RcpTotalMatch || PbPreBlockBdb match.
        // The HDR merge-point candidates (MatchedBdbOffset 0..7) are diagnostics
        // only — sess_3e428573 proved [r12+0xA0] there is the channel buffer size
        // (stale previous-bunch reader state), 0/465 match on the 2026-09-07 trace.
        bool PbTotalMatch,
        bool RcpTotalMatch,
        // The window's PB entry Total ([r13+0xA0] at ProcessBunch entry) — null when
        // the window has no PB event. This (not the HDR merge-point Total) is the
        // client-side per-bunch BunchDataBits reported in the CSV.
        ulong? PbTotal,
        int MatchedBdbOffset, // -1 = none, 0..5 = which HdrBdb candidate matched GT DeclaredBDB, 6/7 = FB0/FB1, 8 = PB preBlock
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
        // 2026-09-12 (Phase 0.1) — per-source per-bunch BDB match counters. The
        // primary TotalMatches is now sourced from these (post-SetData) fields,
        // not the HDR merge-point candidates.
        public int PbTotalMatches { get; set; }
        public int RcpTotalMatches { get; set; }
        // P2.0a (2026-09-13): the BDB oracle's real denominator — windows that carry a PB
        // Total (fragment initials/middles never fire ProcessBunch and have no verdict).
        public int PbBearingWindows { get; set; }
        public int PbBearingMatched { get; set; }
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
        /// <param name="precomputedWalks">
        /// Optional cached full-corpus walk (from <see cref="GtContentPath.WalkReplay"/>).
        /// When provided, the GT content walk is NOT redone — the cache must have been
        /// produced from the same <paramref name="replay"/> instance, in fixture order,
        /// skipping keepalives. The GT walk is deterministic, so results are identical
        /// to walking per call; this exists so multiple Align passes (the four
        /// ClientTraceDiffTests calls) share one 451k-header walk (P1.4q-1).
        /// </param>
        public static ClientTraceAlignment Align(
            ReplayData replay,
            IEnumerable<ClientTraceEvent> events,
            IReadOnlyList<GtPacketWalk>? precomputedWalks = null)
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
            // 2026-09-12 (Phase 1.3) — partial-fragment accumulation: the client's
            // ProcessBunch TotalBits is the REASSEMBLED span (sum of the fragment group's
            // BDBs; measured: seq-964 window PB=25833 with the packet reader at end), while
            // some windows match the single fragment's BDB (spawn finals 1314/173). Track
            // the open group's accumulated sum per channel and offer BOTH candidates.
            var openGroupSum = new Dictionary<int, int>();
            // P1.4q-1: cursor into the cached walk stream (one entry per BunchBits>0 packet,
            // fixture order) — must stay in lockstep with the packet loop below.
            int walkCursor = 0;

            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                result.AlignedPackets++;
                int clientPacketId = clientPacketBase + nonKeepaliveIndex;
                nonKeepaliveIndex++;

                List<GtBunchRecord> bunches;
                List<GtBlockRecord> blocks;
                if (precomputedWalks is not null)
                {
                    GtPacketWalk w = precomputedWalks[walkCursor++];
                    bunches = w.Bunches;
                    blocks = w.Blocks;
                }
                else
                {
                    (bunches, blocks) = GtContentPath.WalkPacket(rp, actorChannels);
                }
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
                    bool pbTotalMatch = false;
                    bool rcpTotalMatch = false;
                    int matchedBdbOffset = -1;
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
                        // P2.0a: the oracle's real denominator — only windows that carry a
                        // PB Total can have a BDB verdict (fragment initials/middles never
                        // fire ProcessBunch, so they have no client-side total by design).
                        if (w.PbTotal.HasValue) result.PbBearingWindows++;

                        // Per-bunch BDB oracle (Phase 0.1, 2026-09-12): the valid
                        // sources are the post-SetData reader totals — the PB entry
                        // Total (FInBunch @ ProcessBunch entry) and the RCP entry
                        // Totals (FInBunch @ ReadContentBlockPayload entry). The HDR
                        // merge-point candidates below are stale channel-buffer
                        // state (sess_3e428573) and are kept as diagnostics only.
                        pbTotalMatch = w.PbTotal.HasValue && w.PbTotal.Value == (ulong)gb.DeclaredBDB;
                        rcpTotalMatch = w.RcpTotals.Contains((ulong)gb.DeclaredBDB);
                        totalMatch = pbTotalMatch || rcpTotalMatch ||
                                     (w.PbPreBlockBdb.HasValue && w.PbPreBlockBdb.Value == (ulong)gb.DeclaredBDB);
                        if (totalMatch)
                        {
                            result.TotalMatches++;
                            result.PbTotalMatches += pbTotalMatch ? 1 : 0;
                            result.RcpTotalMatches += rcpTotalMatch ? 1 : 0;
                        }

                        // Accumulated group candidate (Phase 1.3, corrected 2026-09-13 per
                        // sub_3F32E00 + bit-exact wire decode): the client buffers each
                        // fragment's content AFTER the export strip (an export-only initial
                        // fragment buffers 0 — "It only contained NetGUIDs"), so a fragment's
                        // contribution = DeclaredBDB − ExportBits. The reassembled bunch's
                        // TotalBits = Σ contributions, and ProcessBunch fires ONCE per group
                        // on the final fragment's window (PB Total = accumulated span:
                        // 960-964 group = 7616×3+2985 = 25833 ✓; 966-989 pairs = 1965 ✓).
                        openGroupSum.TryGetValue(gb.Channel, out int groupAcc);
                        int contribution = gb.DeclaredBDB - gb.ExportBits;
                        int groupTotal = 0;
                        // "group open" = the channel has a group entry — an export-only
                        // initial opens it with sum 0, so the VALUE must never be the test
                        // (P2.0a: the 25833/8331 windows regressed through the value check).
                        bool groupOpen = openGroupSum.ContainsKey(gb.Channel);
                        if (gb.PartialInit)
                        {
                            groupTotal = contribution;
                            openGroupSum[gb.Channel] = contribution;
                        }
                        else if (groupOpen)
                        {
                            groupTotal = groupAcc + contribution;
                            openGroupSum[gb.Channel] = groupTotal;
                        }
                        else
                        {
                            groupTotal = contribution; // standalone: PB Total = own BDB
                        }
                        if (gb.PartialFinal)
                        {
                            openGroupSum.Remove(gb.Channel);
                        }
                        if (w.PbTotal.HasValue && !pbTotalMatch && groupTotal > 0 &&
                            w.PbTotal.Value == (ulong)groupTotal)
                        {
                            pbTotalMatch = true;
                            totalMatch = true;
                            result.TotalMatches++;
                            result.PbTotalMatches++;
                        }
                        if (w.PbTotal.HasValue && totalMatch) result.PbBearingMatched++;

                        // HDR merge-point candidate diagnostics (offsets 0..8) —
                        // NOT part of the oracle. Kept to track whether any merge-
                        // point field ever carries the true BDB on future captures.
                        if (w.HdrBdb0.HasValue && w.HdrBdb0.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 0;
                        else if (w.HdrBdb1.HasValue && w.HdrBdb1.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 1;
                        else if (w.HdrBdb2.HasValue && w.HdrBdb2.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 2;
                        else if (w.HdrBdb3.HasValue && w.HdrBdb3.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 3;
                        else if (w.HdrBdb4.HasValue && w.HdrBdb4.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 4;
                        else if (w.HdrBdb5.HasValue && w.HdrBdb5.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 5;
                        else if (w.HdrFb0.HasValue && w.HdrFb0.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 6;
                        else if (w.HdrFb1.HasValue && w.HdrFb1.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 7;
                        else if (w.PbPreBlockBdb.HasValue && w.PbPreBlockBdb.Value == (ulong)gb.DeclaredBDB) matchedBdbOffset = 8;
                        if (matchedBdbOffset >= 0)
                        {
                            result.Bdb0Matches += matchedBdbOffset == 0 ? 1 : 0;
                            result.Bdb1Matches += matchedBdbOffset == 1 ? 1 : 0;
                            result.Bdb2Matches += matchedBdbOffset == 2 ? 1 : 0;
                            result.Bdb3Matches += matchedBdbOffset == 3 ? 1 : 0;
                            result.Bdb4Matches += matchedBdbOffset == 4 ? 1 : 0;
                            result.Bdb5Matches += matchedBdbOffset == 5 ? 1 : 0;
                            result.Fb0Matches += matchedBdbOffset == 6 ? 1 : 0;
                            result.Fb1Matches += matchedBdbOffset == 7 ? 1 : 0;
                            result.PbPreBlockMatches += matchedBdbOffset == 8 ? 1 : 0;
                        }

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

                    int clientTotal = w is { PbTotal: not null }
                        ? (int)w.PbTotal.Value
                        : w is { HdrTotal: not null }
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
                        PbTotalMatch: pbTotalMatch,
                        RcpTotalMatch: rcpTotalMatch,
                        PbTotal: w?.PbTotal,
                        MatchedBdbOffset: matchedBdbOffset,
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
                    HdrBdb0 = ev.Channel.HasValue ? ev.HdrBdb0 : null,
                    HdrBdb1 = ev.Channel.HasValue ? ev.HdrBdb1 : null,
                    HdrBdb2 = ev.Channel.HasValue ? ev.HdrBdb2 : null,
                    HdrBdb3 = ev.Channel.HasValue ? ev.HdrBdb3 : null,
                    HdrBdb4 = ev.Channel.HasValue ? ev.HdrBdb4 : null,
                    HdrBdb5 = ev.Channel.HasValue ? ev.HdrBdb5 : null,
                    HdrFb0 = ev.Channel.HasValue ? ev.HdrFb0 : null,
                    HdrFb1 = ev.Channel.HasValue ? ev.HdrFb1 : null,
                    HdrLine = ev.LineNumber,
                };
                    windows.Add(cur);
                    continue;
                }

                bool windowish = ev.IsPerRegion || ev.IsProcessBunch || ev.IsSnaEvent || ev.IsExportEvent
                                 || ev.Kind is ClientTraceKind.PbPreBlock or ClientTraceKind.SetChannelActor
                                 or ClientTraceKind.FhHandle or ClientTraceKind.FhPayload;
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
                        if (ev.Total.HasValue) cur.RcpTotals.Add(ev.Total.Value);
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
                        cur.PbPreBlockBdb = ev.PbPreBlockBdb;
                        break;
                    case ClientTraceKind.ExportEntry:
                        cur.ExportEntryPos = ev.Pos;
                        break;
                    case ClientTraceKind.ExportExit:
                        cur.ExportExitPos = ev.Pos;
                        break;
                    case ClientTraceKind.FhHandle:
                        cur._fhPendingHandle = ev.Handle;
                        cur._fhPendingPos = ev.Pos ?? 0;
                        cur._fhPendingRangeStart = ev.RangeStart;
                        cur._fhPendingRangeCount = ev.RangeCount;
                        break;
                    case ClientTraceKind.FhPayload:
                        if (cur._fhPendingHandle.HasValue)
                        {
                            cur.FhProps.Add((cur._fhPendingHandle.Value,
                                cur._fhPendingRangeStart ?? 0, cur._fhPendingRangeCount ?? 0,
                                ev.NumBits ?? 0, cur._fhPendingPos, ev.Pos ?? 0, ev.Prop ?? 0));
                            cur.FhTotals.Add(ev.Total ?? 0);
                            cur._fhPendingHandle = null;
                        }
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
