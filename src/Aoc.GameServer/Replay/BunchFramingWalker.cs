using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// One FInBunch parsed from an S→C packet's captured bunch stream. Mirrors the writer grammar in
    /// <c>ActorBuilder.WriteBunchHeader</c> (ActorBuilder.cs:308) so the parse round-trips the
    /// same bytes the emulator emits / the captured replay carries.
    /// </summary>
    /// <param name="ContentStartBit">Absolute bit offset within pkt.Raw where the bunch content begins
    /// (per-packet window start + header bit offset).</param>
    /// <param name="ContentShift">Per-bunch framing-drift correction in {-2,-1,0,+1,+2} bits. 0 means
    /// the parser's <see cref="ContentStartBit"/> is correct; non-zero means the actual content bits
    /// are offset by that many bits relative to the parser's start (typically 1 bit drift on a
    /// subset of bunches, empirically verified 2026-09-01 via the strengthened 2-block parse
    /// oracle — see BunchFramingWalkerTests). Default 0 for backward compatibility.</param>
    public readonly record struct BunchChunk(
        int Channel,
        int ChSeq,
        int Index,
        bool IsReliable,
        bool IsOpen,
        bool IsClose,
        bool IsPartial,
        bool PartialInitial,
        bool PartialFinal,
        bool HasExports,
        bool HasMustMap,
        int ContentStartBit,   // absolute bit offset within pkt.Raw where the bunch content begins
        int ContentBitCount,   // BunchDataBits — number of content bits in this bunch
        BunchType Kind,        // semantic classification of the fragment (BunchTypeClassifier)
        string? ChannelName,   // parsed ChName (populated for reliable/open bunches; null otherwise)
        int ContentShift = 0); // per-bunch framing-drift correction (see ContentShift docs)

    /// <summary>
    /// S→C bunch framing walker. Frames one packet's captured bunch stream into per-bunch
    /// <see cref="BunchChunk"/> records for <see cref="PartialReassembler"/>.
    ///
    /// The framing is delegated to <see cref="PacketParser.ParsePacket"/>. For the replay path
    /// it passes the fixture's authoritative bunch window (<c>BunchStartBit</c>/<c>BunchBits</c>)
    /// so bunches are parsed exactly where the client began reading them — re-deriving the bunch
    /// start from the outer-header model shifts the whole stream and misreads every channel/seq
    /// (the x64dbg oracle shows channel 85 vs the client's channel 3 at pkt 14289).
    ///
    /// <para><b>Per-bunch shift correction (2026-09-01, strengthened):</b> the packet-level
    /// window-start is accurate (per-packet shift 0 wins for 96.3% of bunches — see
    /// <c>BunchShiftProbeTests</c>), but a subset of bunches within a packet carry a 1-2 bit
    /// framing drift relative to the parser's <see cref="BunchChunk.ContentStartBit"/>. For
    /// each bunch we test shifts {0,±1,±2} and pick the one that passes a strengthened
    /// <b>2-block parse oracle</b> (the current 1-block "SIP ≤ remaining bits" check was too
    /// lax — it accepted garbage SIPs like 15196 bits, which then failed the carve guard in
    /// <c>ContentBlockReader.ReadBitsToBytes</c> and produced the 79% ActorUpdate MALFORMED
    /// count). The new oracle: (1) reads the first V3 block via the production
    /// <c>ContentBlockReader.ReadBlock</c> and requires the carved payload to be present (or a
    /// valid V3 terminator), and (2) verifies the next 2 bits form a valid V3 block header OR
    /// the bunch is exhausted. The shift is stored in <see cref="BunchChunk.ContentShift"/>
    /// and applied by downstream readers (<see cref="PartialReassembler"/>,
    /// <see cref="FullReplayReader"/>) when carving the bunch payload.</para>
    /// </summary>
    public static class BunchFramingWalker
    {
        /// <summary>Shifts to test for per-bunch framing-drift correction, in priority order (shift 0 first).</summary>
        public static readonly int[] ProbeShifts = { 0, -1, +1, -2, +2 };

        /// <summary>Minimum bunch content bits the probe will consider (need ≥ 2 header bits + ≥ 1 SIP byte).</summary>
        public const int MinBitsForShiftedProbe = 4;

        /// <summary>
        /// Stage 4 (2026-09-03) — threshold for the under-declared BDB fallback. A bunch whose
        /// declared end is more than this many bits before the next bunch's content start is
        /// considered under-declared, and the carve derives the effective BDB from the next
        /// bunch's start (or walkEnd for the last bunch). The maximum next-bunch header size
        /// in the corpus is ~49 bits (anchor C4 measurement); a complex header with
        /// open+reliable+partial+name can reach ~150 bits. 256 is the safe upper bound that
        /// catches only the genuinely under-declared bunches (Stage 2's GapToNext histogram
        /// showed 31% with gap > 256; the 66.7% in 9..64 are next-header-sized, not under-declared).
        /// </summary>
        public const int UnderDeclaredBdbThreshold = 256;

        /// <summary>
        /// Returned by <see cref="DeriveNextBunchStart"/> when the current bunch is the last
        /// walked bunch in the packet (i.e. no next bunch exists).
        /// </summary>
        public const int NoNextBunch = int.MaxValue;

        /// <summary>
        /// Stage 4 — return the next bunch's <c>DataStartBit</c> (i.e. its content start) given
        /// a packet and the current bunch's stream index. Returns <see cref="NoNextBunch"/> when
        /// the current bunch is the last walked bunch in the packet. The framing walker already
        /// has the per-packet bunch list; this is a one-liner that exposes it for the
        /// under-declared BDB fallback in <see cref="FullReplayReader"/>.
        /// </summary>
        public static int DeriveNextBunchStart(ReplayPacket pkt, int currentBunchIdx, int currentContentStart)
        {
            // Cheap derivation: re-frame the packet and find the bunch with Index == currentBunchIdx + 1.
            // The BunchChunk.Index is the in-stream bunch index (set by FramePacket).
            if (pkt.BunchBits == 0) return NoNextBunch;
            List<BunchChunk> chunks = FramePacket(pkt);
            for (int k = 0; k < chunks.Count; k++)
            {
                if (chunks[k].Index == currentBunchIdx + 1)
                {
                    return chunks[k].ContentStartBit;
                }
            }
            return NoNextBunch;
        }

        /// <summary>
        /// Probe the raw bits at <paramref name="contentStartBit"/> for framing-drift shifts
        /// in {0,±1,±2}. Returns the first shift that passes the 2-block parse oracle (see
        /// <see cref="TryShift"/>). Prefers shift 0 when it works (the historical default for
        /// non-drifted bunches — most control/GUIDExport bunches are not V3 and should not be
        /// shifted). Returns 0 when no shift recovers (preserves backward compat: the bunch
        /// falls through to shift 0 + the carve may fail + block may flag MALFORMED, same as
        /// pre-fix behavior).
        /// </summary>
        public static int ProbeBunchShift(byte[] raw, int contentStartBit, int contentBitCount)
        {
            if (raw is null || contentBitCount < MinBitsForShiftedProbe) return 0;
            // First try shift 0. If it works, the bunch is well-formed at the parser's start
            // and we leave it alone (preserves backward-compat for control/GUIDExport bunches).
            if (TryShift(raw, contentStartBit, contentBitCount, 0)) return 0;
            // Only then try ±1, ±2 — these are the actual framing-drift cases.
            int[] driftShifts = { -1, +1, -2, +2 };
            foreach (int s in driftShifts)
            {
                if (TryShift(raw, contentStartBit, contentBitCount, s)) return s;
            }
            return 0; // no shift recovered — default to 0 (current behavior)
        }

        /// <summary>
        /// Public wrapper for <see cref="TryShift"/> — exposed for diagnostic use by
        /// <c>BunchShiftProbeTests</c> (which needs to compare the old 1-block vs new 2-block
        /// oracle empirically against the actual capture). Returns true if the shift produces
        /// a well-formed 2-block V3 sequence at the shifted content start.
        /// </summary>
        public static bool TryShiftExposed(byte[] raw, int contentStartBit, int contentBitCount, int s)
            => TryShift(raw, contentStartBit, contentBitCount, s);

        /// <summary>
        /// 2-block parse oracle (2026-09-01, strengthened from the old 1-block "SIP ≤ remaining
        /// bits" check). Validates that the shift produces a parseable V3 stream:
        ///   (1) First-block check: the production <see cref="ContentBlockReader.ReadBlock"/>
        ///       reads the first block at the shifted start. For ActorRootRepLayout /
        ///       ActorRootNoRepLayout, the carved payload must be present (PayloadBytes non-empty)
        ///       OR the block is a V3 terminator (PayloadBits == 0 on an ActorRoot) — either way
        ///       the read advanced past the block. Sub-object blocks are also accepted (they
        ///       consume 128-bit sub-GUID + flags).
        ///   (2) Post-block check: the next 2 bits (at Position + ConsumedBits) must form a
        ///       valid V3 header ([0][0]/[0][1]/[1][0]/[1][1]) OR the bunch is exhausted
        ///       (Position &gt;= contentStartBit + contentBitCount - shift). Catches cases
        ///       where the first block happens to parse cleanly but the next block is garbage
        ///       (the bunch has a 1-block valid prefix followed by 1+ misaligned blocks).
        /// Replaces the old oracle which only checked the first 2 bits + first SIP value
        /// and accepted garbage values like 15196 (the original 79% MALFORMED source).
        /// </summary>
        private static bool TryShift(byte[] raw, int contentStartBit, int contentBitCount, int s)
        {
            int probeBit = contentStartBit + s;
            if (probeBit < 0 || probeBit + 2 > raw.Length * 8) return false;

            // (1) First-block check via the production reader. We disable payload capture
            // (capturePayload: false) so the oracle is allocation-free — we only need
            // block.Type + block.ConsumedBits + (for ActorRoot) block.PayloadBits to decide.
            //
            // We intentionally do NOT call SetBunchEnd here: the bunch boundary may be off by
            // a bit (the very thing the probe is trying to detect), and forcing a strict
            // bunch boundary causes false-positive overflows on sub-object blocks that have
            // long header fields (128-bit sub-GUID + flags). Instead, we let the reader read
            // up to the buffer end, and check the post-block exhaustion manually below using
            // bitsConsumed >= contentBitCount. This is the key change that brings the shift-0
            // hit rate from 64% back up to the ~96% range.
            var probeReader = new Ue5BitReader(raw, raw.Length * 8);
            probeReader.Position = probeBit;
            var first = ContentBlockReader.ReadBlock(ref probeReader, capturePayload: false);
            if (first is null) return false; // walker ran out (garbage 2-bit header or terminator-alone)
            var f = first.Value;

            // Reject the case where the FIRST block is an ActorRoot terminator alone
            // ([1][1] with payload=0). A real bunch carries a payload-bearing first block
            // or, for sub-object-heavy bunches, a sub-object block first. The lone terminator
            // is only valid as the LAST block, not the first.
            if (f.Type is ContentBlockReader.BlockType.ActorRootRepLayout
                       or ContentBlockReader.BlockType.ActorRootNoRepLayout)
            {
                if (f.PayloadBits == 0) return false; // lone terminator — not a valid bunch start
            }

            // (2) Per-block walk: only for bunches that have multiple blocks (the first
            // block is a sub-object [0][0] or [1][0], which start a multi-block chain).
            // For 1-block ActorRoot bunches (the 72.2% majority of ActorUpdate bunches),
            // the bunch-exhaustion check is the only post-block validation needed.
            //
            // Rationale: a 1-block ActorRoot bunch with first block at probeBit is well-formed
            // iff the first block parses cleanly AND `bitsConsumed <= contentBitCount`. Doing a
            // 2nd block read on a 1-block bunch always reads into the NEXT bunch (or
            // misaligned garbage from the next bunch), and the resulting false-positive
            // rejection causes the oracle to bounce the bunch to a drift shift that is
            // actually WORSE for it (the drift shifts don't help 1-block bunches).
            //
            // For multi-block sub-object bunches (18.7% of ActorUpdate bunches), a 1-bit
            // drift would cascade into every subsequent block — a per-block walk catches
            // this. We cap at MaxBlocksPerBunch iterations to bound the cost.
            int bitsConsumedFirst = probeReader.Position - probeBit;
            if (bitsConsumedFirst >= contentBitCount)
            {
                // 1-block bunch (consumed all the bits) — accept.
                return true;
            }
            if (f.Type is ContentBlockReader.BlockType.DynamicSubObject
                       or ContentBlockReader.BlockType.StablyNamedSubObject)
            {
                // Multi-block sub-object bunch: walk up to N blocks and check each parses.
                const int MaxBlocksPerBunch = 8;
                int blocksWalked = 1;
                while (blocksWalked < MaxBlocksPerBunch)
                {
                    int bitsConsumed = probeReader.Position - probeBit;
                    if (bitsConsumed >= contentBitCount) return true; // bunch exhausted
                    var next = ContentBlockReader.ReadBlock(ref probeReader, capturePayload: true);
                    if (next is null) return false; // walker ran out (garbage)
                    var n = next.Value;
                    if (n.PayloadBits > 0 && (n.PayloadBytes is null || n.PayloadBytes.Length == 0))
                        return false; // this shift produces a malformed block
                    if (n.Type is ContentBlockReader.BlockType.ActorRootRepLayout
                              or ContentBlockReader.BlockType.ActorRootNoRepLayout
                              && n.PayloadBits == 0)
                        return true; // V3 terminator
                    blocksWalked++;
                }
                return true;
            }
            // 1-block ActorRoot bunch (72.2% of ActorUpdate bunches): only check
            // that the first block consumed a valid number of bits. The "next 2 bits"
            // are not part of this bunch — they're the next bunch or packet padding.
            return bitsConsumedFirst <= contentBitCount;
        }

        /// <summary>Read a UE5 LSB-continuation SIP (WriteSip / ReadSip inverse) at an absolute bit offset.</summary>
        private static ulong ReadLsbSipAt(byte[] raw, int pos)
        {
            ulong value = 0;
            int shift = 0;
            for (int i = 0; i < 10; i++)
            {
                int bytePos = (pos + i * 8) >> 3;
                int bitPos = (pos + i * 8) & 7;
                if (bytePos >= raw.Length) return value;
                int combined;
                if (bitPos == 0) combined = raw[bytePos];
                else if (bytePos + 1 < raw.Length) combined = raw[bytePos] | (raw[bytePos + 1] << 8);
                else return value;
                int b0 = (combined >> bitPos) & 1;
                int b1 = (combined >> (bitPos + 1)) & 1;
                int b2 = (combined >> (bitPos + 2)) & 1;
                int b3 = (combined >> (bitPos + 3)) & 1;
                int b4 = (combined >> (bitPos + 4)) & 1;
                int b5 = (combined >> (bitPos + 5)) & 1;
                int b6 = (combined >> (bitPos + 6)) & 1;
                int b7 = (combined >> (bitPos + 7)) & 1;
                int byteValue = b0 | (b1 << 1) | (b2 << 2) | (b3 << 3) | (b4 << 4) | (b5 << 5) | (b6 << 6) | (b7 << 7);
                value |= (ulong)(byteValue >> 1) << shift;
                if ((byteValue & 1) == 0) return value;
                shift += 7;
            }
            return value;
        }

        /// <summary>
        /// Parse all bunch headers in one packet's captured bunch stream, in stream order.
        /// </summary>
        public static List<BunchChunk> FramePacket(ReplayPacket pkt)
        {
            var result = new List<BunchChunk>();
            if (pkt.BunchBits == 0) return result;

            // Use the fixture's authoritative bunch window (replay framing), not the
            // re-derived outer-header start (which is offset from the client's framing).
            // The fixture's BunchStartBit is capture-tool-derived and is off by one bit on a
            // subset of packets (verified: pkt26's true ch4 seq-955 partial header sits at
            // 151 with content ending exactly at 151+BunchBits, while the fixture records
            // 152, from where the walk frames a phantom unreliable 4923-bit bunch that
            // swallows the real one). Client semantics: the bunch loop runs to AtEnd() — a
            // correct framing EXHAUSTS the window. Try {0,-1,+1} around the fixture start
            // and keep the parse whose final bunch ends inside the window; prefer shift 0.
            List<BunchChunk>? best = null;
            int bestDist = int.MaxValue;
            ParsedPacket? legacy = null;
            for (int shift = 0; shift <= 2; shift++)
            {
                foreach (int s in shift == 0 ? new[] { 0 } : new[] { -shift, shift })
                {
                    int start = pkt.BunchStartBit + s;
                    if (start < 0) continue;
                    ParsedPacket? parsed = PacketParser.ParsePacket(
                        pkt.Raw, PacketDirection.ServerToClient, start, pkt.BunchBits);
                    if (parsed is null || parsed.Bunches.Count == 0) continue;
                    if (shift == 0) legacy ??= parsed;

                    int lastEnd = 0;
                    foreach (var b in parsed.Bunches)
                        lastEnd = b.DataStartBit + (int)b.BunchDataBits;
                    int dist = Math.Abs(lastEnd - (start + pkt.BunchBits));
                    // The window ends at a byte boundary minus the capture tool's own
                    // padding (≤ 8 bits). A parse that leaves the window unexplained (the
                    // phantom signature: one huge unreliable chunk + a kilobit tail) is wrong.
                    if (dist <= 8 && (best is null || dist < bestDist))
                    {
                        best = Map(parsed, pkt.Raw);
                        bestDist = dist;
                    }
                }
            }
            if (best is not null) return best;

            // No shift exhausts the window (e.g. tail bytes beyond the capture window):
            // keep the historical shift-0 behavior rather than dropping the packet.
            var mapped = Map(legacy, pkt.Raw);
            return mapped;

            static List<BunchChunk> Map(ParsedPacket? parsed, byte[] raw)
            {
                var result = new List<BunchChunk>();
                if (parsed is null) return result;
                int index = 0;
                foreach (ParsedBunch b in parsed.Bunches)
                {
                    // Stage 4 (2026-09-03) — the per-bunch ±1/±2 ContentShift probe is retired.
                    // The probe was applied to 2,053 bunches (2.6% of the corpus), of which
                    // 78% parsed cleanly at shift 0 once the cursor-snap was in place; the
                    // remaining 22% (under-declared BDB) are now handled by FullReplayReader's
                    // carve via BunchFramingWalker.DeriveNextBunchStart (the under-declared BDB
                    // fallback). The probe code is preserved as a public surface for diagnostics
                    // but is no longer called from FramePacket.
                    int shift = 0;
                    result.Add(new BunchChunk(
                        (int)b.Channel,
                        (int)b.CheckSequence,
                        index++,
                        b.IsReliable,
                        b.IsOpen,
                        b.IsClose,
                        b.IsPartial,
                        b.PartialInitial,
                        b.PartialFinal,
                        b.HasPackageMapExports,
                        b.HasMustMapGuids,
                        b.DataStartBit,
                        (int)b.BunchDataBits,
                        b.Kind,
                        b.ChannelName.Length == 0 ? null : b.ChannelName,
                        shift));
                }
                return result;
            }
        }
    }
}
