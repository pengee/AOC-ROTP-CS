using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Builds the S&gt;C ClientAckGoodMove ACK packet.
    /// Unreliable bunch on ch=19 with a 68-bit payload: funcId(32) + ts_lo(32) + ts_hi(4).
    /// See PLAN - Client Message Ack Handling.md Task 2.
    /// </summary>
    public static class ClientAckGoodMoveBuilder
    {
        // funcId for ClientAckGoodMove (32-bit RPC-style encoding, NOT a dispatch byte).
        private const uint FuncId = 0x0aa846e9u;

        /// <summary>
        /// Build a ClientAckGoodMove packet acknowledging a ServerMove timestamp.
        /// </summary>
        /// <param name="session">The client session (provides seq numbers, custom field).</param>
        /// <param name="serverMoveTimestamp">The 36-bit ServerMove timestamp to acknowledge.</param>
        /// <returns>Complete game packet bytes ready for transmission.</returns>
        public static byte[] Build(ClientSession session, ulong serverMoveTimestamp)
        {
            var builder = new GamePacketBuilder();
            builder.WriteServerPrefix(session, false);
            builder.WritePacketInfo(true, 1023, false);

            // Unreliable bunch on ch=19
            builder.Writer.WriteBit(0); // bControl
            builder.Writer.WriteBit(0); // bIsRepPaused
            builder.Writer.WriteBit(0); // bReliable
            builder.Writer.WriteSip(19u); // ChIndex
            builder.Writer.WriteBit(0); // bExports
            builder.Writer.WriteBit(0); // bGuids
            builder.Writer.WriteBit(0); // bPartial
            builder.Writer.WriteSerializeInt(68u, 1024 * 8); // BunchDataBits = 68 (C->S fixed-13; see PacketParser.MaxBunchDataBits_CS)

            // Payload: funcId + timestamp (68 bits, matching BunchDataBits above).
            // The AoC sentinel bit is appended by Finish() — the spec snippet
            // (PLAN Task 2 lines 264-270) writes NO in-bunch sentinel.
            builder.Writer.WriteBits(FuncId, 32);
            builder.Writer.WriteBits((uint)(serverMoveTimestamp & 0xFFFFFFFFul), 32);
            builder.Writer.WriteBits((uint)((serverMoveTimestamp >> 32) & 0x0Fu), 4);

            return builder.Finish();
        }
    }
}
