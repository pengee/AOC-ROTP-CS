using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// Reliable S&gt;C bunch delivery: send + register for resend-until-acked, and a bounded
    /// resend drain.
    ///
    /// Why this exists (2026-09-30 spawn ledger, Debugging/output/s1_spawn_ledger.txt): the
    /// client parks EVERY reliable bunch on a channel behind the first missing per-channel
    /// chSeq forever ("Queuing bunch with unreceived dependency", escalating to
    /// NetFaultState=PersistentFault) and the emulator previously never retransmitted — so one
    /// lost 25-byte nameplate packet froze the whole ch3 stream (SULV visibility acks included)
    /// and the world never streamed. The client dedups re-deliveries by chSeq ("Received
    /// outdated bunch" = graceful drop), so resending is safe.
    /// </summary>
    public static class ReliableDelivery
    {
        /// <summary>Min delay between resends of the same bunch.</summary>
        public const int ResendGraceMs = 300;

        /// <summary>Giving-up budget per bunch (the client is gone; keepalives will kill the session anyway).</summary>
        public const int MaxSendsPerBunch = 10;

        /// <summary>Bound per drain so a burst cannot flood the client.</summary>
        public const int MaxResendsPerDrain = 8;

        /// <summary>
        /// Wrap a pre-built reliable bunch into a fresh game packet (advancing OutSeq — the
        /// client discards any packet whose notify seq repeats), send it, and track it for
        /// resend until the client's cumulative ack covers the carrier packet.
        /// </summary>
        public static void SendReliable(ClientSession session, Action<byte[]> send,
            uint channel, ushort chSeq, byte[] bunchBytes, long nowMs)
        {
            ushort carrier = session.OutSeq; // BuildGamePacket stamps this seq, then increments
            byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunchBytes);
            send(packet);
            session.RegisterReliableBunch(channel, chSeq, bunchBytes, carrier, nowMs);
        }

        /// <summary>
        /// Resend unacked reliable bunches, oldest first, bounded. Call from the keepalive tick
        /// and after inbound packet processing (a busy client acks constantly, so every inbound
        /// packet is a resend opportunity).
        /// </summary>
        /// <returns>Number of packets resent.</returns>
        public static int DrainResends(ClientSession session, Action<byte[]> send, long nowMs)
        {
            int sent = 0;
            foreach (ClientSession.UnackedReliableBunch bunch in session.SnapshotUnackedReliable())
            {
                if (sent >= MaxResendsPerDrain) { break; }
                if (bunch.SendCount >= MaxSendsPerBunch)
                {
                    Console.Error.WriteLine(
                        $"[Reliable] !! bunch ch{bunch.Channel} seq={bunch.ChSeq} unacked after {bunch.SendCount} sends — dropping (client never acked our packets)");
                    session.RemoveUnackedReliable(bunch);
                    continue;
                }
                if (nowMs - bunch.LastSentMs < ResendGraceMs) { continue; }

                ushort carrier = session.OutSeq;
                byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunch.Bunch);
                send(packet);
                bunch.LastSentMs = nowMs;
                bunch.SendCount++;
                bunch.CarrierOutSeq = carrier;
                sent++;
            }
            return sent;
        }
    }
}
