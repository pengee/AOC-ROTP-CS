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
        int CheckSeq);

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
        public static (List<GtBunchRecord> Bunches, List<GtBlockRecord> Blocks) WalkPacket(
            ReplayPacket pkt, HashSet<int>? actorChannels = null)
        {
            var bunches = new List<GtBunchRecord>();
            var blocks = new List<GtBlockRecord>();

            ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt.Raw, PacketDirection.ServerToClient);
            if (!outer.Ok) return (bunches, blocks);
            if (pkt.BunchBits == 0) return (bunches, blocks);

            int walkEnd = Math.Min(outer.BunchStreamStartBit + pkt.BunchBits, outer.TotalBits);

            // Pass 1 — re-walk headers to get the per-bunch content-start-bit list.
            var headers = new List<(int Channel, int ContentStartBit, int DeclaredBDB, bool HasExports, bool IsClose, int CheckSeq)>();
            {
                Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
                while (r.Position < walkEnd)
                {
                    int before = r.Position;
                    ParsedBunch? b = PacketParser.ParseBunchHeader(
                        ref r, walkEnd, enforceChannelCap: false);
                    if (b is null) break;
                    if (b.Channel > GtPacketPath.SaneChannelMax) break; // misread into garbage
                    headers.Add(((int)b.Channel, b.DataStartBit, (int)b.BunchDataBits, b.HasPackageMapExports, b.IsClose, (int)b.CheckSequence));
                    int next = b.DataStartBit + (int)b.BunchDataBits;
                    if (next > walkEnd) break;
                    r.Position = next;
                }
            }

            // Pass 2 — per-bunch content walk + gap-to-next-bunch derivation.
            for (int bi = 0; bi < headers.Count; bi++)
            {
                (int ch, int contentStart, int declaredBDB, bool hasExports, bool isClose, int checkSeq) = headers[bi];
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
                        pkt.Raw, contentStart, contentStart + declaredBDB, null, ch);
                    if (stripped > 0)
                    {
                        contentStart += stripped;
                        exportBits = stripped;
                    }
                }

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
                        // signature. GUIDs alone always "parse" (fixed 384 bits), so the
                        // actor-root confirmation is what keeps non-creation bunches honest.
                        Ue5BitReader tr = new(pkt.Raw, outer.TotalBits) { Position = contentStart };
                        tr.SetBunchEnd(contentBound);
                        try
                        {
                            SpawnHeaderReader.ReadSerializeNewActor(ref tr);
                            if (!tr.Overflowed && tr.Position < contentBound)
                            {
                                int snaEnd = tr.Position;
                                ContentBlockReader.ContentBlock? cb = ContentBlockReader.ReadBlock(
                                    ref tr, capturePayload: false, forceUnconditionalGuid: true);
                                if (cb is not null && cb.Value.Type is
                                    ContentBlockReader.BlockType.ActorRootRepLayout or
                                    ContentBlockReader.BlockType.ActorRootNoRepLayout)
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
                    ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                        ref r, capturePayload: true, forceUnconditionalGuid: true);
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

                    if (reason != GtBlockFailReason.None)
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
                    ExportBits: exportBits, SnaBits: snaBits, CheckSeq: checkSeq));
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
    }
}
