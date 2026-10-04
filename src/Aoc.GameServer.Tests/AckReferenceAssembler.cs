using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// First-principles reference assembler for the M4 ACK bunches.
    ///
    /// This is an INDEPENDENT re-implementation of the wire format documented in the
    /// C++ reverse-engineering ground truth (<c>AOC-ROTP/src/net/game_server.h</c>,
    /// <c>send_client_ack_good_move</c> ~7251-7306 and
    /// <c>send_client_ack_update_level_visibility</c> ~7349-7538). It deliberately does
    /// NOT call <c>ClientAckGoodMoveBuilder</c> / <c>ClientAckUpdateLevelVisibilityBuilder</c>;
    /// it re-derives every field width from the spec so that a BitDiff against the real
    /// builder output catches wire-level bugs (wrong bit count, extra/missing sentinel).
    ///
    /// Used by <see cref="AckBitDiffTests"/> as the capture-side oracle.
    /// </summary>
    internal static class AckReferenceAssembler
    {
        // GoodMove funcId — 32-bit literal per C++ RE (UNVALIDATED against the real server;
        // the C++ source itself disclaims it. Kept identical to the builder so the BitDiff
        // proves C# == C++ RE; the live re-test is the only true confirmation).
        private const uint GoodMoveFuncId = 0x0aa846e9u;

        // The wire handle for ClientAckUpdateLevelVisibility — GROUND TRUTH + the dispatch
        // 1-off (runs 8/9: written N dispatches to the (N-1) entry inside the function range;
        // the first property range resolves exactly, run 7). The ack = table slot 20 ->
        // wire handle 21.
        private const uint SulvWireHandle = 21;

        // The handle-read bound: the PC's range-list head [1025..1031) -> Max = 1032
        // (TRACE-GROUNDED, v18/v19) -> a 10-bit read for the handle idx.
        private const uint SulvHandleMax = 1032;

        /// <summary>Bit count of the chunked-varint encoding (sub_14F5750 form).</summary>
        private static int VarintBitCount(uint value)
        {
            int bits = 0;
            do
            {
                bits += 8;
                value >>= 7;
            }
            while (value > 0);
            return bits;
        }

        /// <summary>
        /// Build the S&gt;C ClientAckGoodMove ACK reference (ch=19 unreliable, 68-bit payload).
        /// </summary>
        public static byte[] BuildGoodMoveReference(ClientSession session, ulong serverMoveTimestamp)
        {
            var builder = new GamePacketBuilder();
            builder.WriteServerPrefix(session, false);
            builder.WritePacketInfo(true, 1023, false);

            // Bunch header (unreliable, ch=19)
            builder.Writer.WriteBit(0); // bControl
            builder.Writer.WriteBit(0); // bIsRepPaused
            builder.Writer.WriteBit(0); // bReliable
            builder.Writer.WriteSip(19u); // ChIndex = 19
            builder.Writer.WriteBit(0); // bExports
            builder.Writer.WriteBit(0); // bGuids
            builder.Writer.WriteBit(0); // bPartial
            builder.Writer.WriteSerializeInt(68u, 1024 * 8); // BunchDataBits = 68

            // Payload: funcId(32) + ts_lo(32) + ts_hi(4) = 68 bits
            builder.Writer.WriteBits(GoodMoveFuncId, 32);
            builder.Writer.WriteBits((uint)(serverMoveTimestamp & 0xFFFFFFFFul), 32);
            builder.Writer.WriteBits((uint)((serverMoveTimestamp >> 32) & 0x0Fu), 4);

            // Finish() appends the AoC sentinel '1' + the UE5 termination (S1-1d CORRECTED
            // 2026-10-03 run 15: all 28,930 genuine S>C packets carry [sentinel '1']
            // [termination '1'] between the bunch data end and the packet end; the sentinel
            // keeps the post-strip last byte non-zero so the client does not discard the
            // packet, and sits outside the bunch window so it feeds no phantom-ch0 warnings).
            return builder.Finish();
        }

        /// <summary>
        /// Build the S&gt;C ClientAckUpdateLevelVisibility (SULV) ACK reference
        /// (reliable ch=3, tagged-handle field call, soft FName).
        /// S2 FINAL FORM v2 (2026-10-02, v21 trace): [0][1][SIP(numPayloadBits) UNTAGGED]
        /// [SI(7,1032)][SIP(paramBits)][soft FName][txnId u32][canMakeVisible 1 bit].
        /// The possession byte-decode proves the envelope SIP is the UNTAGGED NumPayloadBits
        /// (SIP(155) with 155 = 10 + 16 + 129 exactly); the earlier (N<<1)|1 tagged form was
        /// a misdecode that doubled the count and died at the client's payload-bounds check.
        /// </summary>
        public static byte[] BuildSulvReference(ClientSession session, string packageName)
        {
            ushort chSeq = GetNextCh3Seq(session);

            // Parameter payload: per-param has-payload flags (sub_44E4D20, IDA-confirmed
            // 2026-10-03) + soft FName (1+32+8L+32) + txnId(32) + canMakeVisible(1).
            int strLen = packageName.Length + 1; // length incl. NUL
            int paramBits = 3 + 1 + 32 + strLen * 8 + 32 + 8 + 1; // the txn = 8 bits (v27)
            int numPayloadBits = Ue5BitWriter.SerializeIntBitCount(SulvWireHandle, SulvHandleMax)
                                 + VarintBitCount((uint)paramBits)
                                 + paramBits;
            int bunchDataBits = 2
                                + VarintBitCount((uint)numPayloadBits)
                                + numPayloadBits;

            var builder = new GamePacketBuilder();
            builder.WriteServerPrefix(session, false);
            builder.WritePacketInfo(true, 1023, false);

            // Bunch header (reliable, ch=3)
            builder.Writer.WriteBit(0); // bControl
            builder.Writer.WriteBit(0); // bIsRepPaused
            builder.Writer.WriteBit(1); // bReliable
            builder.Writer.WriteSip(3u); // ChIndex = 3
            builder.Writer.WriteBit(0); // bExports
            builder.Writer.WriteBit(0); // bGuids
            builder.Writer.WriteBit(0); // bPartial
            builder.Writer.WriteBits(chSeq, 10); // ChSequence (10 bits)
            builder.Writer.WriteBit(1); // ChName.bHardcoded
            builder.Writer.WriteSip(102u); // ChName.EName = NAME_Actor
            builder.Writer.WriteSerializeInt((uint)bunchDataBits, 1024 * 8); // BunchDataBits

            // Content: the length-dependent content-block envelope
            builder.Writer.WriteBit(0); // hasRepLayout = 0
            builder.Writer.WriteBit(1); // bIsActor = 1
            builder.Writer.WriteSip((uint)numPayloadBits); // NumPayloadBits (UNTAGGED count)
            builder.Writer.WriteSerializeInt(SulvWireHandle, SulvHandleMax); // handle idx 7 (10-bit read)
            builder.Writer.WriteSip((uint)paramBits); // the value length (chunked varint)

            // Param 1: PackageName — has-payload flag, then the soft FName
            builder.Writer.WriteBit(1); // param 1 has payload
            builder.Writer.WriteBit(0); // bHardcoded = 0 (soft)
            builder.Writer.WriteBits((uint)strLen, 32); // length incl. NUL
            foreach (char c in packageName)
            {
                builder.Writer.WriteBits((byte)c, 8); // ASCII bytes
            }
            builder.Writer.WriteBits(0u, 8); // NUL terminator (8 bits, per C++ RE)
            builder.Writer.WriteBits(0u, 32); // number = 0

            // Param 2: FNetLevelVisibilityTransactionId.Data (u32; the capture's request
            // footers carry 0, echoed back)
            builder.Writer.WriteBit(1); // param 2 has payload
            builder.Writer.WriteBits(0u, 8); // the txn = ONE BYTE on the wire (v27)

            // Param 3: bClientAckCanMakeVisible = true (1 bit, NOT 8 bits)
            builder.Writer.WriteBit(1); // param 3 has payload
            builder.Writer.WriteBit(1);

            // NO byte-pad after the content (S1-1d, 2026-10-03): the production path delivers
            // the bunch BIT-EXACT (BuildGamePacket writes only header+BunchDataBits, not the
            // byte-rounded array), so the client's bunch window = [header][BDB] exactly -
            // matching the genuine packets (zero leftover bits, zero phantom-ch0 warnings).
            // Finish() appends the AoC sentinel '1' + the UE5 termination '1' + zero pad
            // (outside the window; the sentinel keeps the post-strip last byte non-zero).
            return builder.Finish();
        }

        /// <summary>
        /// Per-channel ch=3 sequence derivation, mirrored from the production tracker
        /// (<see cref="ClientSession.NextReliableChSeq"/>) so this assembler stays byte-exact with
        /// the builder. S1 (2026-09-30): the old fallback to <c>ReliableSeq</c> was the root cause
        /// of the live ch3 sequence gap (the client expected the spawn burst's last ch3 seq + 1,
        /// the fallback counter was already past it) — the tracker now seeds from InReliableBase+1
        /// and post-spawn senders continue from the spawn burst's last consumed seq.
        /// The wire ENCODING here remains the C++ RE ground truth (fixed 10-bit WriteBits) and is
        /// what the BitDiff gate actually verifies.
        /// </summary>
        private static ushort GetNextCh3Seq(ClientSession session)
        {
            return session.NextReliableChSeq(3);
        }
    }
}
