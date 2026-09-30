using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Builds the S&gt;C ClientAckUpdateLevelVisibility (SULV ACK) packet.
    /// Reliable bunch on ch=3 with dispatch-byte encoding (0x0E) + soft FName parameter.
    /// See PLAN - Client Message Ack Handling.md Task 4.
    /// </summary>
    public static class ClientAckUpdateLevelVisibilityBuilder
    {
        // Dispatch byte for ClientAckUpdateLevelVisibility: wire_idx=7 → (7<<1)|0 = 0x0E.
        private const byte DispatchByte = 0x0E;

        /// <summary>
        /// Build a ClientAckUpdateLevelVisibility packet acknowledging a SULV package.
        /// </summary>
        /// <param name="session">The client session (provides seq numbers, custom field, chSeq tracking).</param>
        /// <param name="packageName">The package name from the SULV bunch (soft FName).</param>
        /// <returns>Complete game packet bytes ready for transmission.</returns>
        public static byte[] Build(ClientSession session, string packageName)
        {
            // Determine next ch=3 sequence
            ushort chSeq = GetNextCh3Seq(session);

            // BunchDataBits = 114 + 8 * packageName.Length (C++ RE game_server.h:7482).
            //   dispatchByte(8) + Param1(1+32+N*8+8+32) + Param2(32) + Param3(1) = 114 + 8N.
            // The AoC sentinel is written by Finish() OUTSIDE BunchDataBits (one bit, after the
            // bunch payload) — do NOT write an in-bunch sentinel here (that double-counts).
            int bunchDataBits = 114 + 8 * packageName.Length;

            var builder = new GamePacketBuilder();
            builder.WriteServerPrefix(session, false);
            builder.WritePacketInfo(true, 1023, false);

            // Reliable bunch on ch=3
            builder.Writer.WriteBit(0); // bControl
            builder.Writer.WriteBit(0); // bIsRepPaused
            builder.Writer.WriteBit(1); // bReliable
            builder.Writer.WriteSip(3u); // ChIndex
            builder.Writer.WriteBit(0); // bExports
            builder.Writer.WriteBit(0); // bGuids
            builder.Writer.WriteBit(0); // bPartial
            builder.Writer.WriteBits(chSeq, 10); // ChSequence
            builder.Writer.WriteBit(1); // ChName.bHardcoded
            builder.Writer.WriteSip(102u); // ChName.EName = NAME_Actor
            builder.Writer.WriteSerializeInt((uint)bunchDataBits, 1024 * 8); // BunchDataBits (C->S fixed-13)

            // Payload
            builder.Writer.WriteBits(DispatchByte, 8); // dispatch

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

            // Sentinel + termination supplied by Finish() (single AoC sentinel, outside BunchDataBits).
            return builder.Finish();
        }

        /// <summary>
        /// Get the next ch=3 sequence number, incrementing the tracker.
        /// Falls back to ReliableSeq if ch=3 hasn't been tracked yet.
        /// </summary>
        private static ushort GetNextCh3Seq(ClientSession session)
        {
            ushort chSeq;

            if (session.LastOutgoingReliableChSeq.TryGetValue(3u, out ushort lastCh3))
            {
                chSeq = (ushort)((lastCh3 + 1) & 0x3FF);
                if (chSeq == 0) chSeq = 1;
                session.LastOutgoingReliableChSeq[3u] = chSeq;
                return chSeq;
            }

            // Fallback: use ReliableSeq
            chSeq = (ushort)(session.ReliableSeq & 0x3FF);
            if (chSeq == 0) chSeq = 1;
            session.ReliableSeq = (ushort)((session.ReliableSeq + 1) & 0x3FF);
            return chSeq;
        }
    }
}
