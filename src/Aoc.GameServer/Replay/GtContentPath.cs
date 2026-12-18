using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Why a content block's strict walk produced the result it did. Distinct
    /// from <see cref="GtFailReason"/> (which is per-packet-header). Block-level
    /// failures are about the BDB cursor and the V3 grammar, not the bunch-header.
    /// </summary>
    public enum GtBlockFailReason
    {
        /// <summary>Block parsed cleanly within the declared BDB.</summary>
        None = 0,
        /// <summary>Block's payload SIP read 0 (legitimate, but flagged for histogram).</summary>
        PayloadZero = 1,
        /// <summary>ReadBlock returned null mid-walk: 2-bit header couldn't be read, terminator, or underflow.</summary>
        HeaderUnderflow = 2,
        /// <summary>SIP read overflowed the reader (BDB ended inside a SIP byte).</summary>
        BdbOverflow = 3,
        /// <summary>ReadBlock returned null because bIsActor=1 + PayloadBits=0 (V3 terminator — legitimate end of stream).</summary>
        V3Terminator = 4,
        /// <summary>Block's declared payload extends past the BDB end — the over-declared-BDB signature.</summary>
        PayloadOverrun = 5,
    }

    /// <summary>
    /// Whether this fail reason is a REAL decode failure. PayloadZero and V3Terminator are
    /// legitimate constructs, not failures (the enum's own doc comments; P6.1b 2026-09-28):
    /// a property-less DynamicSubObject block ([header][SIP(0)]) is exactly the shape the PC
    /// emitter writes and the live client accepted (2026-08-28), and the V3 terminator is the
    /// stream's legitimate end. The per-bunch/merged FailCount now counts REAL fails only —
    /// the m7 scan's 75 accepted-group "fails" were the PayloadZero histogram flag on such
    /// legitimate blocks (block dumps: every other block clean), and the client's FH layer
    /// simply logs no property headers for property-less blocks (the P2.1 "extra 0-payload
    /// block" reading was never a parse divergence).
    /// </summary>
    public static class GtBlockFailReasonExtensions
    {
        public static bool IsRealFail(this GtBlockFailReason reason) =>
            reason is GtBlockFailReason.BdbOverflow
                or GtBlockFailReason.HeaderUnderflow
                or GtBlockFailReason.PayloadOverrun;
    }

    /// <summary>
    /// One V3 content block as walked by the strict GT content path.
    /// </summary>
    /// <param name="PktIdx">Index of the delivering packet within the replay fixture.</param>
    /// <param name="BunchIdx">Bunch index within the packet's bunch stream.</param>
    /// <param name="BlockIdx">Block index within the bunch's content.</param>
    /// <param name="Type">Block type (one of the four V3 block kinds).</param>
    /// <param name="SubGuidObjectId">The sub-object's ObjectId (0 for actor-root blocks).</param>
    /// <param name="StablyNamed">Whether the sub-object is stably-named.</param>
    /// <param name="ObjectDeleted">Whether the header's bDeleted path fired.</param>
    /// <param name="CloseReason">Populated only when ObjectDeleted is true.</param>
    /// <param name="PayloadBits">The SIP-decoded payload size in bits (0 for terminator or deleted).</param>
    /// <param name="ConsumedBits">Total bits consumed by this block (header + sub-guid + payload).</param>
    /// <param name="FailReason">Why the strict walk produced this result.</param>
    /// <param name="FailBit">Bit position at which the failure was recorded (or end of block).</param>
    public readonly record struct GtBlockRecord(
        int PktIdx,
        int BunchIdx,
        int BlockIdx,
        ContentBlockReader.BlockType Type,
        ulong SubGuidObjectId,
        bool StablyNamed,
        bool ObjectDeleted,
        int CloseReason,
        int PayloadBits,
        int ConsumedBits,
        GtBlockFailReason FailReason,
        int FailBit);

    /// <summary>
    /// Per-bunch summary of the strict GT content walk. The single most important
    /// field is <see cref="GapToNext"/>: the bit distance from the current bunch's
    /// declared end (<c>ContentStartBit + DeclaredBDB</c>) to the next bunch's
    /// content start. For a well-formed bunch stream, this is just the next
    /// bunch's header size (a few dozen bits, consistent across the channel's
    /// bunches). A varying gap is the signature of real misalignment.
    /// </summary>
    /// <param name="PktIdx">Index of the delivering packet within the replay fixture.</param>
    /// <param name="BunchIdx">Bunch index within the packet's bunch stream.</param>
    /// <param name="Channel">The bunch's channel index.</param>
    /// <param name="ContentStartBit">Where the bunch's content begins (from the strict header walk).</param>
    /// <param name="DeclaredBDB">BunchDataBits as parsed from the bunch header.</param>
    /// <param name="GapToNext">Bit distance from <c>ContentStartBit + DeclaredBDB</c> to the next
    /// bunch's <c>ContentStartBit</c>. For the last bunch, this is
    /// <c>walkEnd - (ContentStartBit + DeclaredBDB)</c> (positive = declared ends
    /// before walkEnd, negative = declared runs past walkEnd). For non-last bunches,
    /// the gap should be the next bunch's header size — a small positive number.</param>
    /// <param name="BlockCount">Number of blocks successfully walked in the bunch's content.</param>
    /// <param name="FailCount">Number of blocks that had a non-None fail reason.</param>
    /// <param name="FirstFailReason">The first block's failure (or None if all clean).</param>
    /// <param name="ContentBunchEndBit">Where the strict walk ended (last walked block's end, or contentStartBit if zero blocks).</param>
    /// <param name="ExportBits">Bits the client spends in the NetGUID export section
    /// (ReceiveNetGUIDBunch, sub_427E810) before the content walk — the
    /// <c>StripExportSection</c> count for this bunch (0 when the header has no
    /// exports). Compared against the client's ExportEntry→ExportExit Pos span
    /// in the Stage 6 v3 identity join.</param>
    /// <param name="SnaBits">Bits the client spends in the SerializeNewActor
    /// prelude (sub_4285F10) on actor-creation bunches — 0 when the bunch does
    /// not carry a SNA. Compared against the client's SNA-entry→SNA-ret Pos span.</param>
    /// <param name="CheckSeq">The header's reliable CheckSequence SIP (0 for
    /// non-reliable bunches). Cross-checked against the client's logged Sequence.</param>
    public readonly record struct GtBunchRecord(
        int PktIdx,
        int BunchIdx,
        int Channel,
        int ContentStartBit,
        int DeclaredBDB,
        int GapToNext,
        int BlockCount,
        int FailCount,
        GtBlockFailReason FirstFailReason,
        int ContentBunchEndBit,
        int ExportBits,
        int SnaBits,
        int CheckSeq,
        bool PartialInit, bool PartialFinal);

    /// <summary>
    /// One packet's walk output, keyed by packet index — the unit the full-corpus
    /// walk cache (WalkReplay) shares with consumers like ClientTraceAligner so the
    /// 451k-header corpus walk happens once per process instead of once per Align
    /// call (P1.4q-1 suite-stability fix; the walk result is deterministic given the
    /// replay because WalkPacket's actorChannels state starts empty and threads
    /// replay-wide in both paths).
    /// </summary>
    public sealed record GtPacketWalk(int PktIdx, List<GtBunchRecord> Bunches, List<GtBlockRecord> Blocks);

    /// <summary>
    /// Stage 2 (2026-09-02) ground-truth content path. Extends the Stage 1 strict
    /// packet walk with a strict V3 content-block walk over every bunch's content.
    /// The key measurement: each bunch's <c>ActualBDB</c> is derived from the next
    /// bunch's <c>DataStartBit</c> (or the window end if last), and compared against
    /// the bunch's declared <c>BunchDataBits</c>. A positive <c>OverBy</c> means the
    /// declared BDB is over-declared — the next bunch's header starts before the
    /// declared BDB ends, so the strict walk reads into garbage at the next header.
    /// </summary>
    public sealed class GtContentPath
    {
        /// <summary>4096-block safety cap per bunch. Real bunches have <100 blocks; the cap is a runaway guard.</summary>
        public const int SafetyMaxBlocks = 4096;

        /// <summary>
        /// Walk one packet's content: re-walk the headers (same as GtPacketPath's re-walk),
        /// then walk each bunch's content strictly. Returns the per-bunch summaries and
        /// the per-block records.
        /// </summary>
        /// <param name="actorChannels">
        /// Replay-wide set of channel indices that currently have an established actor.
        /// When non-null, actor-creation bunches (channel has no actor yet) get their
        /// SerializeNewActor prelude consumed before the content-block walk — see the
        /// Stage 6 note in the body. Pass null (the default) to walk the raw span, as
        /// before the SNA fix.
        /// </param>
        /// <param name="actorBeforeOut">
        /// When non-null, receives per-bunch (channel, bunchIdx) → "channel had an
        /// established actor BEFORE this bunch was walked" — the state the SNA gate
        /// saw, captured before this call's own Add/Remove mutations. The fragment
        /// group-open gate (WalkReplay) needs exactly this: the post-walk set already
        /// reflects actor roots created by the group's OWN final bunch, which would
        /// wrongly suppress the SNA trial for single-packet groups.
        /// </param>
        /// <param name="exportSink">
        /// When non-null, receives every NetGUID export entry the client registers for this bunch
        /// (the <c>ReceiveNetGUIDBunch</c> section, in wire order): once per entry with its GUID, and
        /// again for <c>hasPath</c> entries with <c>Path</c> resolved (the client's own
        /// <c>RegisterNetGUIDFromPath_Client</c> pair, entry-before-outer). Sweep S1b (2026-12-17) uses
        /// this to name channels straight from the capture bytes and cross-check against the client's
        /// logged paths (<c>Debugging/output/s1-log-channel-map.tsv</c>).
        /// </param>
        public static (List<GtBunchRecord> Bunches, List<GtBlockRecord> Blocks) WalkPacket(
            ReplayPacket pkt, HashSet<int>? actorChannels = null,
            Dictionary<(int Channel, int BunchIdx), bool>? actorBeforeOut = null,
            Action<int, ContentBlockReader.NetworkGuid>? exportSink = null)
        {
            var bunches = new List<GtBunchRecord>();
            var blocks = new List<GtBlockRecord>();

            ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt.Raw, PacketDirection.ServerToClient);
            if (!outer.Ok) return (bunches, blocks);
            if (pkt.BunchBits == 0) return (bunches, blocks);

            // 2026-09-13 (P1.4q-3): the client's packet reader covers [38, TotalBits−1)
            // (verified: pkt22 client NumBits 6227 = 6266−39, pkt23 4018 = 4057−39 — the
            // 38-bit AoC transport prefix + the UE termination bit). The bunch window ends
            // at TotalBits−1; the old start+BunchBits bound trusted the fixture's legacy
            // metadata which carries the same off-by-N the outer model had.
            int walkEnd = outer.TotalBits - 1;

            // Pass 1 — re-walk headers to get the per-bunch content-start-bit list.
            var headers = new List<(int Channel, int ContentStartBit, int DeclaredBDB, bool HasExports, bool IsClose, int CheckSeq, bool PartialInit, bool PartialFinal)>();
            {
                Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
                while (r.Position < walkEnd)
                {
                    int before = r.Position;
                    ParsedBunch? b = PacketParser.ParseBunchHeader(
                        ref r, walkEnd, enforceChannelCap: false);
                    if (b is null) break;
                    if (b.Channel > GtPacketPath.SaneChannelMax) break; // misread into garbage
                    headers.Add(((int)b.Channel, b.DataStartBit, (int)b.BunchDataBits, b.HasPackageMapExports, b.IsClose, (int)b.CheckSequence, b.PartialInitial, b.PartialFinal));
                    int next = b.DataStartBit + (int)b.BunchDataBits;
                    if (next > walkEnd) break;
                    r.Position = next;
                }
            }

            // Pass 2 — per-bunch content walk + gap-to-next-bunch derivation.
            for (int bi = 0; bi < headers.Count; bi++)
            {
                (int ch, int contentStart, int declaredBDB, bool hasExports, bool isClose, int checkSeq, bool partialInit, bool partialFinal) = headers[bi];
                int exportBits = 0;
                int snaBits = 0;

                // Gap = (contentStart + declaredBDB) → nextBunch.contentStart. For
                // non-last bunches, this should be the next bunch's header size
                // (a few dozen bits, consistent across the channel's bunches).
                // For the last bunch, this is the trailing bits up to walkEnd.
                int declaredEnd = contentStart + declaredBDB;
                int nextBunchStart = bi + 1 < headers.Count
                    ? headers[bi + 1].ContentStartBit
                    : walkEnd;
                int gapToNext = nextBunchStart - declaredEnd;

                // Walk the bunch's content strictly. Bound is contentStart + declaredBDB
                // (i.e. trust the declared BDB, like the shipped reader does). If the
                // walker reaches the declared BDB end and there are leftover bits up to
                // the next bunch's start, those bits were "wasted" on a malformed final
                // block or on a trailing terminator. Either way, the overBy metric
                // captures the gap.
                int contentBound = contentStart + declaredBDB;
                if (contentBound > walkEnd) contentBound = walkEnd;

                // Stage 6 (2026-09-06) — the client consumes the NetGUID export
                // section (gated by the header's HasPackageMapExports bit) BEFORE
                // walking the content blocks (ReceiveNetGUIDBunch; IDA
                // sub_427E810/sub_42740F0, bit-exact on this capture via
                // PartialReassembler.StripExportSection). Without the strip the
                // block walk starts at the export bits and desyncs — the 30%
                // BdbOverflow population. The recorded ContentStartBit stays the
                // PRE-strip span start so per-block offsets remain relative to
                // the bunch data span (matching the client's reader Pos).
                int spanStart = contentStart;
                if (hasExports)
                {
                    int stripped = PartialReassembler.StripExportSection(
                        pkt.Raw, contentStart, contentStart + declaredBDB, exportSink, ch);
                    if (stripped > 0)
                    {
                        contentStart += stripped;
                        exportBits = stripped;
                    }
                }

                if (actorChannels is not null && actorBeforeOut is not null)
                    actorBeforeOut[(ch, bi)] = actorChannels.Contains(ch);

                // Stage 6 (2026-09-06) — actor-creation SNA prelude. When a channel has no
                // established actor yet, its actor-creation bunch carries a SerializeNewActor
                // prelude (3x 128b IntrepidNetGUIDs + spawn transform; SpawnHeaderReader, IDA
                // sub_4285F10) at the head of the bunch data, BEFORE the content blocks. The
                // client's channel actor-resolution (sub_3F2A2A0) consumes it, so the client's
                // reader Pos at the first content block is the SNA length — the ~468..680-bit
                // "prelude" the Stage 6 client-trace desync population showed. The gate is the
                // IDA condition "channel has no actor", NOT the header's open bit (the open
                // b0 bunch is an export-only comp-class package map; the SNA lives on the
                // export-less b1 that creates the actor). Skipping it both fixes the Stage 2
                // BdbOverflow (blocks no longer parse the SNA bytes) and aligns the per-block
                // start offsets with the client's reader Pos. The recorded spanStart stays the
                // pre-SNA span start, so block offsets remain relative to the bunch data span.
                if (ch >= 3 && actorChannels is not null)
                {
                    if (isClose)
                    {
                        actorChannels.Remove(ch); // channel torn down; a later open carries a fresh SNA
                    }
                    else if (!actorChannels.Contains(ch))
                    {
                        // Trial-parse the SNA from the (post-strip) content start and confirm
                        // the following block is an actor-root — that pair is the actor-creation
                        // signature. GUIDs alone always "parse" (fixed 384 bits), so the read
                        // must VALIDATE (archetype ∈ the surveyed set + all GUIDs valid,
                        // 2026-09-20) — block-stream bits can coincidentally produce an
                        // actor-root confirming block.
                        Ue5BitReader tr = new(pkt.Raw, outer.TotalBits) { Position = contentStart };
                        tr.SetBunchEnd(contentBound);
                        try
                        {
                            SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref tr);
                            if (!tr.Overflowed && tr.Position < contentBound)
                            {
                                int snaEnd = tr.Position;
                                ContentBlockReader.ContentBlock? cb = ContentBlockReader.ReadBlock(
                                    ref tr, capturePayload: false, forceUnconditionalGuid: true);
                                // P6.1c (2026-09-28): the confirming-block requirement STAYS —
                                // dropping it (set-membership only) was tried and reverted as a
                                // net regression (see WalkMerged's comment).
                                if (cb is not null && cb.Value.Type is
                                    ContentBlockReader.BlockType.ActorRootRepLayout or
                                    ContentBlockReader.BlockType.ActorRootNoRepLayout &&
                                    SpawnHeaderReader.IsValidSpawnHeader(sna))
                                {
                                    snaBits = snaEnd - contentStart;
                                    contentStart = snaEnd;
                                    actorChannels.Add(ch);
                                }
                            }
                        }
                        catch
                        {
                            // Not an actor-creation bunch; walk from contentStart as before.
                        }
                    }
                }

                Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = contentStart };
                r.SetBunchEnd(contentBound);

                int blockCount = 0;
                int failCount = 0;
                GtBlockFailReason firstFail = GtBlockFailReason.None;
                int contentEnd = contentStart;

                while (r.Position < contentBound && blockCount < SafetyMaxBlocks)
                {
                    int beforeBlock = r.Position;
                    int posBefore = r.Position;
                    // capturePayload:false — GtBlockRecord keeps no payload bytes; the per-block
                    // payload copy was pure allocation across the ~452k-block corpus walk
                    // (P1.4q suite-runtime fix, 2026-09-13). Consumers needing payloads
                    // (FullReplayReader's property post-pass) run their own capture walk.
                    ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                        ref r, capturePayload: false, forceUnconditionalGuid: true);
                    if (bn is null)
                    {
                        // ReadBlock returns null on stream end (remaining < 2). Legitimate
                        // exhaustion of the bunch's content — not a failure.
                        break;
                    }
                    ContentBlockReader.ContentBlock b = bn.Value;

                    // An actor-root block establishes the channel's actor (covers the
                    // non-SNA path and any channel whose actor is created without a parseable
                    // SNA prelude), so later bunches on this channel skip the SNA trial.
                    if (ch >= 3 && actorChannels is not null && b.Type is
                        ContentBlockReader.BlockType.ActorRootRepLayout or
                        ContentBlockReader.BlockType.ActorRootNoRepLayout)
                    {
                        actorChannels.Add(ch);
                    }

                    // Classify the block's outcome. The Stage 2.5 fix sets b.HardOverflow
                    // when the read hit a hard overflow; the reader's cursor was snapped to
                    // the bunch end so the walker advances cleanly. We count this as a
                    // BdbOverflow so the malformed histogram still surfaces the issue.
                    GtBlockFailReason reason = GtBlockFailReason.None;
                    if (b.HardOverflow)
                    {
                        reason = GtBlockFailReason.BdbOverflow;
                    }
                    else if (b.ObjectDeleted)
                    {
                        reason = GtBlockFailReason.None; // legitimate, no payload
                    }
                    else if (b.PayloadBits == 0 && b.Type is ContentBlockReader.BlockType.ActorRootRepLayout
                                                  or ContentBlockReader.BlockType.ActorRootNoRepLayout)
                    {
                        reason = GtBlockFailReason.V3Terminator; // legitimate end of V3 stream
                    }
                    else if (b.PayloadBits == 0)
                    {
                        reason = GtBlockFailReason.PayloadZero; // SIP(0) — flagged for histogram
                    }
                    else
                    {
                        int expectedEnd = posBefore + b.ConsumedBits;
                        if (expectedEnd > contentBound)
                        {
                            reason = GtBlockFailReason.PayloadOverrun;
                        }
                    }

                    int consumed = b.ConsumedBits > 0 ? b.ConsumedBits : (r.Position - posBefore);
                    contentEnd = posBefore + consumed;

                    if (reason.IsRealFail())
                    {
                        if (firstFail == GtBlockFailReason.None) firstFail = reason;
                        failCount++;
                    }

                    blocks.Add(new GtBlockRecord(
                        PktIdx: 0,                 // caller sets
                        BunchIdx: bi,
                        BlockIdx: blockCount,
                        Type: b.Type,
                        SubGuidObjectId: b.SubGuid.ObjectId,
                        StablyNamed: b.StablyNamed,
                        ObjectDeleted: b.ObjectDeleted,
                        CloseReason: b.CloseReason,
                        PayloadBits: b.PayloadBits,
                        ConsumedBits: consumed,
                        FailReason: reason,
                        FailBit: posBefore));

                    blockCount++;
                }

                bunches.Add(new GtBunchRecord(
                    PktIdx: 0, BunchIdx: bi, Channel: ch,
                    ContentStartBit: spanStart, DeclaredBDB: declaredBDB, GapToNext: gapToNext,
                    BlockCount: blockCount, FailCount: failCount,
                    FirstFailReason: firstFail, ContentBunchEndBit: contentEnd,
                    ExportBits: exportBits, SnaBits: snaBits, CheckSeq: checkSeq,
                    PartialInit: partialInit, PartialFinal: partialFinal));
            }

            return (bunches, blocks);
        }

        /// <summary>Walk the full replay. Returns per-packet bunch and block records, with PktIdx filled in.</summary>
        public GtContentRunResult Run(ReplayData replay)
        {
            GtContentRunResult result = new();
            // Replay-wide actor-established state so the SNA-skip gate ("channel has no actor
            // yet") is correct across packet boundaries.
            var actorChannels = new HashSet<int>();
            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) continue;
                (List<GtBunchRecord> bs, List<GtBlockRecord> bks) = WalkPacket(pkt, actorChannels);
                for (int j = 0; j < bs.Count; j++)
                    result.Bunches.Add(bs[j] with { PktIdx = i });
                for (int j = 0; j < bks.Count; j++)
                    result.Blocks.Add(bks[j] with { PktIdx = i });
            }
            return result;
        }

        /// <summary>Result of a full-replay GT content walk.</summary>
        public sealed class GtContentRunResult
        {
            public List<GtBunchRecord> Bunches { get; } = new();
            public List<GtBlockRecord> Blocks { get; } = new();
        }

        /// <summary>
        /// One reassembled partial-fragment group (P1.4q-4, M7 re-decode). Mirrors the
        /// client's channel+128 buffer: fragment content bits (BDB − exportBits, since the
        /// client consumes the export section instead of buffering it — export-only initials
        /// contribute 0) concatenate across packets; the merged content is walked ONCE when
        /// the final fragment closes the group. Block FailBits are merged-buffer-relative.
        /// </summary>
        public sealed record GtMergedBunch(
            int Ch,
            int FinalPktIdx,
            int FinalBunchIdx,
            int ChSeq,
            int TotalBits,
            int InitCount,
            int MiddleCount,
            int ExportBitsTotal,
            List<GtBlockRecord> Blocks,
            int FailCount)
        {
            /// <summary>Cumulative content-bit offset where each fragment's contribution begins (P2.0b boundary analysis).</summary>
            public List<int> FragmentOffsets { get; init; } = new();
            /// <summary>Per-fragment (pktIdx, chSeq, bits, exportBits) in group order.</summary>
            public List<(int Pkt, int ChSeq, int Bits, int Export)> Fragments { get; init; } = new();
            /// <summary>P2.0b: SNA prelude skip diagnostics.</summary>
            public bool SnaSkipAttempted { get; init; }
            public bool SnaSkipAccepted { get; init; }
            public int SnaBits { get; init; }
            /// <summary>P2.3: per-block payload bytes, aligned with Blocks (null = not captured/empty).</summary>
            public List<byte[]?> BlockPayloads { get; init; } = new();
            /// <summary>Stage 2 (2026-09-19): the merged content bytes (LSB-first packed, TotalBits bits)
            /// — the update-group post-V3 property-stream decode input (the fh-verified grammar).</summary>
            public byte[]? MergedBytes { get; init; }
        }

        /// <summary>Result of the fragment-aware re-decode pass over the full replay.</summary>
        public sealed class GtMergedResult
        {
            public List<GtMergedBunch> Merged { get; } = new();
            public int FragmentBunches { get; set; }
            public int UnclosedGroups { get; set; }
            public int DroppedOverCap { get; set; }
        }

        /// <summary>Client's MaxPartialBunchBytes — a reassembled bunch larger than this is dropped (sub_3F32E00 @0x3f3387d).</summary>
        public const int MaxPartialBunchBytes = 65536;

        /// <summary>Copy <paramref name="bitCount"/> bits starting at bit <paramref name="startBit"/> into a fresh LSB-first packed buffer.</summary>
        private static byte[] CopyBits(byte[] raw, int startBit, int bitCount)
        {
            byte[] outBytes = new byte[(bitCount + 7) >> 3];
            for (int i = 0; i < bitCount; i++)
            {
                int src = startBit + i;
                if ((raw[src >> 3] >> (src & 7) & 1) != 0)
                {
                    outBytes[i >> 3] |= (byte)(1 << (i & 7));
                }
            }
            return outBytes;
        }

        /// <summary>Walk a merged (reassembled) fragment buffer's content blocks once — the M7 re-decode form.</summary>
        private static GtMergedBunch? WalkMerged(
            int ch, int finalPktIdx, int finalBunchIdx, int chSeq,
            List<byte[]> parts, List<int> partBits, int exportBitsTotal,
            int initCount, int middleCount,
            List<int> offsets, List<(int, int, int, int)> fragments,
            bool groupOpenedWithoutActor, HashSet<int> actorChannels)
        {
            int totalBits = 0;
            foreach (int b in partBits) totalBits += b;
            if (totalBits <= 0) return null;
            if ((totalBits + 7) >> 3 > MaxPartialBunchBytes) return null; // client drops over-cap groups

            byte[] merged = new byte[(totalBits + 7) >> 3];
            int off = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                for (int b = 0; b < partBits[i]; b++)
                {
                    if ((parts[i][b >> 3] >> (b & 7) & 1) != 0)
                    {
                        int dst = off + b;
                        merged[dst >> 3] |= (byte)(1 << (dst & 7));
                    }
                }
                off += partBits[i];
            }

            Ue5BitReader r = new Ue5BitReader(merged, totalBits);
            r.SetBunchEnd(totalBits);
            var blocks = new List<GtBlockRecord>();
            var blockPayloads = new List<byte[]?>();
            int failCount = 0, blockCount = 0;
            int snaBits = 0;
            bool snaAttempted = false, snaAccepted = false;

            // P2.0b / Stage 2 (2026-09-19): attempt the SerializeNewActor prelude for
            // EVERY group, not only no-actor ones. ch117 seq955 (the re-delivered
            // content on a re-established channel) shows the client reads the SNA on
            // EVERY group: SNA entry/postVel fire with Total=5188 = the merged content
            // exactly — the established-actor state does NOT suppress the SNA read
            // client-side. The trial is harmless for groups whose content does not
            // start with the SNA (the GUIDs/transform fail to parse → the walk starts
            // raw at bit 0, the previous update-group behavior).
            snaAttempted = true;
            try
            {
                    SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                    if (!r.Overflowed && r.Position < totalBits)
                    {
                        int snaEnd = r.Position;
                        ContentBlockReader.ContentBlock? cb = ContentBlockReader.ReadBlock(
                            ref r, capturePayload: false, forceUnconditionalGuid: true);
                        // Stage 2 (2026-09-20): the read must VALIDATE (archetype ∈ the
                        // surveyed set + all GUIDs valid) — ReadSerializeNewActor decodes
                        // garbage happily (3 fixed-384-bit reads), and block-stream bits
                        // can coincidentally produce an actor-root confirming block
                        // (ch13 ord4: the trial consumed 581 bits and broke 16 oracle
                        // windows). Rejected trials walk raw from bit 0.
                        //
                        // P6.1c (2026-09-28): dropping the confirming-block requirement
                        // (set-membership only) was TRIED and REVERTED — net regression on
                        // this corpus (total failing 113 → 119, fully-clean 959 → 953; the
                        // actorChannels cascade re-walks other groups). The 2-group
                        // valid-SNA sub-family it was meant to recover (ch3 seq955 = the
                        // PC's own GUID + archetype + the dominant level; ch220 seq955)
                        // stays trial-rejected = the NAMED residual: their post-SNA content
                        // starts with a non-actor-root block (the re-delivery/update
                        // structure) — root-causing it needs the re-delivery content's
                        // structure (P6.3's fh re-ground).
                        if (cb is not null && cb.Value.Type is
                            ContentBlockReader.BlockType.ActorRootRepLayout or
                            ContentBlockReader.BlockType.ActorRootNoRepLayout &&
                            SpawnHeaderReader.IsValidSpawnHeader(sna))
                        {
                            snaAccepted = true;
                            snaBits = snaEnd;
                            actorChannels.Add(ch);
                            r.Position = snaEnd;
                            // re-walk the confirming actor-root block from snaEnd.
                            // capturePayload:true — BlockPayloads must stay 1:1 with
                            // Blocks (the oracle joins per-block payloads by index; the
                            // earlier false here left this block payload-less and
                            // shifted every later payload one block left).
                            ContentBlockReader.ContentBlock? root = ContentBlockReader.ReadBlock(
                                ref r, capturePayload: true, forceUnconditionalGuid: true);
                            if (root is not null)
                            {
                                blocks.Add(new GtBlockRecord(
                                    PktIdx: finalPktIdx, BunchIdx: finalBunchIdx, BlockIdx: blockCount++,
                                    Type: root.Value.Type, SubGuidObjectId: root.Value.SubGuid.ObjectId,
                                    StablyNamed: root.Value.StablyNamed, ObjectDeleted: root.Value.ObjectDeleted,
                                    CloseReason: root.Value.CloseReason, PayloadBits: root.Value.PayloadBits,
                                    ConsumedBits: root.Value.ConsumedBits,
                                    FailReason: GtBlockFailReason.None, FailBit: snaEnd));
                                blockPayloads.Add(root.Value.PayloadBytes);
                            }
                        }
                        else
                        {
                            // Walk raw — and CLEAR the overflow flag the trial's 384-bit
                            // GUID read left set (the content may be far shorter than the
                            // trial's fixed reads; a stale Overflowed makes the block walk's
                            // ReadBlock fail immediately → zero blocks recorded, the
                            // ch3 ord3 gt-block-missing signature).
                            r.Restore(new Ue5BitReader.Snapshot(0, false));
                        }
                    }
                    else
                    {
                        r.Restore(new Ue5BitReader.Snapshot(0, false));
                    }
                }
                catch
                {
                    r.Restore(new Ue5BitReader.Snapshot(0, false));
                }
            while (r.Position < totalBits && blockCount < SafetyMaxBlocks)
            {
                int posBefore = r.Position;
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: true, forceUnconditionalGuid: true);
                if (bn is null) break;
                ContentBlockReader.ContentBlock b = bn.Value;
                blockPayloads.Add(b.PayloadBytes);
                GtBlockFailReason reason = GtBlockFailReason.None;
                if (b.HardOverflow) reason = GtBlockFailReason.BdbOverflow;
                else if (b.PayloadBits == 0 && b.Type is ContentBlockReader.BlockType.ActorRootRepLayout
                                              or ContentBlockReader.BlockType.ActorRootNoRepLayout)
                    reason = GtBlockFailReason.V3Terminator;
                else if (b.PayloadBits == 0) reason = GtBlockFailReason.PayloadZero;
                else
                {
                    int expectedEnd = posBefore + b.ConsumedBits;
                    if (expectedEnd > totalBits) reason = GtBlockFailReason.PayloadOverrun;
                }
                if (reason.IsRealFail()) failCount++;
                blocks.Add(new GtBlockRecord(
                    PktIdx: finalPktIdx, BunchIdx: finalBunchIdx, BlockIdx: blockCount,
                    Type: b.Type, SubGuidObjectId: b.SubGuid.ObjectId, StablyNamed: b.StablyNamed,
                    ObjectDeleted: b.ObjectDeleted, CloseReason: b.CloseReason,
                    PayloadBits: b.PayloadBits, ConsumedBits: b.ConsumedBits,
                    FailReason: reason, FailBit: posBefore));
                blockCount++;
            }

            return new GtMergedBunch(ch, finalPktIdx, finalBunchIdx, chSeq, totalBits,
                initCount, middleCount, exportBitsTotal, blocks, failCount)
            {
                FragmentOffsets = offsets,
                Fragments = fragments,
                SnaSkipAttempted = snaAttempted,
                SnaSkipAccepted = snaAccepted,
                SnaBits = snaBits,
                BlockPayloads = blockPayloads,
                MergedBytes = merged,
            };
        }

        /// <summary>
        /// Walk every BunchBits&gt;0 packet once, threading a replay-wide actor-established
        /// set exactly like <see cref="Run"/> and like each per-Align pass — the cached form
        /// tests share. Packets are emitted in fixture order, skipping keepalives (BunchBits==0),
        /// so a consumer can replay the same loop bounds as its own packet walk.
        /// When <paramref name="merged"/> is non-null, also performs the fragment-aware
        /// re-decode: partial fragments' content (BDB − exportBits) is buffered per channel
        /// and each closed group's merged content is walked once (client sub_3F32E00 model).
        /// </summary>
        public static List<GtPacketWalk> WalkReplay(
            ReplayData replay, GtMergedResult? merged = null,
            Action<int, ContentBlockReader.NetworkGuid>? exportSink = null)
        {
            var walks = new List<GtPacketWalk>();
            var actorChannels = new HashSet<int>();
            // Fragment-group assembly state (per channel), client sub_3F32E00 model.
            var fragParts = new Dictionary<int, List<byte[]>>();
            var fragBits = new Dictionary<int, List<int>>();
            var fragMeta = new Dictionary<int, (int InitCount, int MiddleCount, int ExportBits)>();
            var fragFrags = new Dictionary<int, List<(int Pkt, int ChSeq, int Bits, int Export)>>();
            var fragNoActor = new Dictionary<int, bool>();
            // Per-bunch snapshot of actor-established state AS SEEN BY the SNA gate
            // (before this call's own Add/Remove mutations). The group-open gate must
            // use this, not the post-walk set: a single-packet group's own final bunch
            // creates the actor during WalkPacket, so the post-walk set would wrongly
            // say the channel already had an actor and suppress the SNA trial.
            var actorBefore = new Dictionary<(int Channel, int BunchIdx), bool>();
            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) continue;
                (List<GtBunchRecord> bs, List<GtBlockRecord> bks) = WalkPacket(pkt, actorChannels, actorBefore, exportSink);
                walks.Add(new GtPacketWalk(i, bs, bks));

                if (merged is null) continue;
                foreach (GtBunchRecord gb in bs)
                {
                    bool isFragment = gb.PartialInit || gb.PartialFinal || fragParts.ContainsKey(gb.Channel);
                    if (!isFragment) continue;
                    merged.FragmentBunches++;
                    if (!gb.PartialInit && !fragParts.ContainsKey(gb.Channel))
                    {
                        continue; // orphan continuation/final — the client drops these too
                    }
                    if (gb.PartialInit)
                    {
                        if (fragParts.ContainsKey(gb.Channel))
                        {
                            // A second initial REPLACES the open group (client model: a new
                            // partial bunch resets the buffered reassembly at channel+128).
                            // ch126 ord26 evidence: the client's final buffer = 7838 bits =
                            // frag3+frag4 content ONLY (clientTotal=7838, 7 applied blocks,
                            // RCP spans sum to 7838); the first group's 7616-bit content was
                            // re-parsed by the client at the last fragment's arrival
                            // (identical to the plain per-bunch walk) and then discarded, so
                            // merging it into the closed group double-counts 7616 bits the
                            // client never had (GT TotalBits=15454 = 7838+7616, merged walk
                            // parses frag1's content where the client parsed frag3's).
                            fragParts.Remove(gb.Channel);
                            fragBits.Remove(gb.Channel);
                            fragMeta.Remove(gb.Channel);
                            fragFrags.Remove(gb.Channel);
                            fragNoActor.Remove(gb.Channel);
                        }
                        // An export-only initial (0 content bits) still opens the group.
                        fragParts[gb.Channel] = new List<byte[]>();
                        fragBits[gb.Channel] = new List<int>();
                        fragMeta[gb.Channel] = (0, 0, 0);
                        // The client's ProcessBunch consumes the SNA prelude only when the
                        // channel had no established actor at group open (an OPEN group).
                        // Use the pre-walk snapshot: actorChannels here already reflects
                        // the actor root this packet's own bunches just created (e.g. the
                        // group's final bunch on a single-packet group), which is NOT the
                        // state the client saw when the group opened.
                        fragNoActor[gb.Channel] = !(actorBefore.TryGetValue((gb.Channel, gb.BunchIdx), out bool hadActor) && hadActor);
                    }
                    int contentBits = gb.DeclaredBDB - gb.ExportBits;
                    if (contentBits > 0 && fragParts.ContainsKey(gb.Channel))
                    {
                        // post-strip content start = span start + exportBits
                        byte[] part = CopyBits(pkt.Raw, gb.ContentStartBit + gb.ExportBits, contentBits);
                        var parts = fragParts[gb.Channel];
                        parts.Add(part);
                        fragBits[gb.Channel].Add(contentBits);
                    }
                    if (!fragFrags.TryGetValue(gb.Channel, out var frags))
                    {
                        fragFrags[gb.Channel] = frags = new List<(int, int, int, int)>();
                    }
                    frags.Add((i, gb.CheckSeq, gb.DeclaredBDB, gb.ExportBits));
                    var meta = fragMeta[gb.Channel];
                    meta.ExportBits += gb.ExportBits;
                    if (gb.PartialInit) meta.InitCount++;
                    else if (!gb.PartialFinal) meta.MiddleCount++;
                    fragMeta[gb.Channel] = meta;

                    if (gb.PartialFinal)
                    {
                        var offs = new List<int>();
                        int acc = 0;
                        foreach (int b in fragBits[gb.Channel]) { offs.Add(acc); acc += b; }
                        GtMergedBunch? m = WalkMerged(gb.Channel, i, gb.BunchIdx, gb.CheckSeq,
                            fragParts[gb.Channel], fragBits[gb.Channel],
                            meta.ExportBits, meta.InitCount, meta.MiddleCount,
                            offs, fragFrags.TryGetValue(gb.Channel, out var fr) ? fr : new List<(int, int, int, int)>(),
                            fragNoActor.TryGetValue(gb.Channel, out bool noActor) && noActor, actorChannels);
                        if (m is not null) merged.Merged.Add(m);
                        else if ((fragBits[gb.Channel].Sum() + 7) >> 3 > MaxPartialBunchBytes) merged.DroppedOverCap++;
                        fragParts.Remove(gb.Channel);
                        fragBits.Remove(gb.Channel);
                        fragMeta.Remove(gb.Channel);
                        fragFrags.Remove(gb.Channel);
                        fragNoActor.Remove(gb.Channel);
                    }
                }
            }
            if (merged is not null) merged.UnclosedGroups = fragParts.Count;
            return walks;
        }
    }
}
