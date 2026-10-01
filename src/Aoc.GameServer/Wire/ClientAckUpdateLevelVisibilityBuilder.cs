using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Builds the S&gt;C ClientAckUpdateLevelVisibility (SULV ACK) bunch.
    /// Reliable bunch on ch=3 with dispatch-byte encoding (0x0E) + soft FName parameter.
    /// See PLAN - Client Message Ack Handling.md Task 4.
    ///
    /// S1 (2026-09-30): the chSeq now comes from the session's single per-channel tracker
    /// (<see cref="ClientSession.NextReliableChSeq"/>) and the chSeq/BDB encodings use the same
    /// early-exit SerializeInt forms as ActorBuilder's live-proven bunch headers. Byte-identical
    /// to the previous fixed-width encoding for all realistic values (chSeq &lt; 512, bdb &lt; 4112);
    /// the old fixed WriteBits(10) form would have DESYNCED the client's read past chSeq 511.
    /// Callers send via <see cref="ReliableDelivery.SendReliable"/> (fresh OutSeq per packet +
    /// resend-until-acked registration).
    /// </summary>
    public static class ClientAckUpdateLevelVisibilityBuilder
    {
        // Dispatch byte for ClientAckUpdateLevelVisibility: wire_idx=7 → (7<<1)|0 = 0x0E.
        private const byte DispatchByte = 0x0E;

        /// <summary>
        /// Build the bare SULV ACK bunch (bunch header + payload, NO packet framing).
        /// </summary>
        /// <param name="session">The client session (provides chSeq tracking).</param>
        /// <param name="packageName">The package name from the SULV bunch (soft FName).</param>
        /// <returns>The complete bunch bytes and the per-channel chSeq used.</returns>
        public static (byte[] Bunch, ushort ChSeq) BuildBunch(ClientSession session, string packageName)
        {
            ushort chSeq = session.NextReliableChSeq(3);

            // BunchDataBits = 114 + 8 * packageName.Length (C++ RE game_server.h:7482).
            //   dispatchByte(8) + Param1(1+32+N*8+8+32) + Param2(32) + Param3(1) = 114 + 8N.
            int bunchDataBits = 114 + 8 * packageName.Length;

            var writer = new Ue5BitWriter(128);
            writer.WriteBit(0); // bControl
            writer.WriteBit(0); // bIsRepPaused
            writer.WriteBit(1); // bReliable
            writer.WriteSip(3u); // ChIndex
            writer.WriteBit(0); // bExports
            writer.WriteBit(0); // bGuids
            writer.WriteBit(0); // bPartial
            writer.WriteSerializeInt(chSeq, 1024); // ChSequence (same early-exit form as ActorBuilder)
            writer.WriteBit(1); // ChName.bHardcoded
            writer.WriteSip(102u); // ChName.EName = NAME_Actor
            writer.WriteSerializeInt((uint)bunchDataBits, PacketParser.MaxPktBits); // BunchDataBits (8224 bound, S→C)

            // Payload
            writer.WriteBits(DispatchByte, 8); // dispatch

            // Param 1: soft FName (package name)
            writer.WriteBit(0); // bHardcoded = 0 (soft)
            writer.WriteBits((uint)(packageName.Length + 1), 32); // length incl. NUL
            foreach (char c in packageName)
            {
                writer.WriteBits((byte)c, 8); // ASCII bytes
            }
            writer.WriteBits(0u, 8); // NUL terminator (8 bits, per C++ RE)
            writer.WriteBits(0u, 32); // number = 0

            // Param 2: transactionId (placeholder 0)
            writer.WriteBits(0u, 32);

            // Param 3: canMakeVisible = true (1 bit, NOT 8 bits)
            writer.WriteBit(1);

            return (writer.ToArray(), chSeq);
        }

        /// <summary>
        /// Build a complete SULV ACK game packet (test/diagnostic convenience). Production senders
        /// use <see cref="BuildBunch"/> + <see cref="ReliableDelivery.SendReliable"/> so the packet
        /// gets a fresh OutSeq and resend tracking.
        /// </summary>
        public static byte[] Build(ClientSession session, string packageName)
        {
            (byte[] bunch, _) = BuildBunch(session, packageName);
            return new GamePacketBuilder().BuildGamePacket(session, bunch);
        }
    }
}
