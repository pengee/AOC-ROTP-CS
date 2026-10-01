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

        // SULV dispatch byte — (wire_idx 7 << 1) | 0, binary-RE-validated.
        private const byte SulvDispatchByte = 0x0E;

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

            // Finish() appends the single AoC sentinel + UE5 termination.
            return builder.Finish();
        }

        /// <summary>
        /// Build the S&gt;C ClientAckUpdateLevelVisibility (SULV) ACK reference
        /// (reliable ch=3, dispatch-byte encoding, soft FName).
        /// </summary>
        public static byte[] BuildSulvReference(ClientSession session, string packageName)
        {
            ushort chSeq = GetNextCh3Seq(session);

            // BunchDataBits = 114 + 8 * packageName.Length (C++ RE game_server.h:7482).
            //   dispatch(8) + softFName(1+32+N*8+8+32) + txnId(32) + canMakeVisible(1) = 114 + 8N.
            int bunchDataBits = 114 + 8 * packageName.Length;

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

            // Payload
            builder.Writer.WriteBits(SulvDispatchByte, 8); // dispatch

            // Param 1: soft FName (package name)
            builder.Writer.WriteBit(0); // bHardcoded = 0 (soft)
            builder.Writer.WriteBits((uint)(packageName.Length + 1), 32); // length incl. NUL
            foreach (char c in packageName)
            {
                builder.Writer.WriteBits((byte)c, 8); // ASCII bytes
            }
            builder.Writer.WriteBits(0u, 8); // NUL terminator (8 bits, per C++ RE)
            builder.Writer.WriteBits(0u, 32); // number = 0

            // Param 2: transactionId (placeholder 0)
            builder.Writer.WriteBits(0u, 32);

            // Param 3: canMakeVisible = true (1 bit, NOT 8 bits)
            builder.Writer.WriteBit(1);

            // Finish() appends the single AoC sentinel + UE5 termination (outside BunchDataBits).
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
