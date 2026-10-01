using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// S1 reliable-delivery tests (2026-09-30 spawn ledger): per-channel chSeq allocation seeded
    /// from the client's mirrored InReliableBase, and resend-until-acked for reliable bunches.
    /// The live failure this guards: one lost 25-byte ch3 bunch (seq 335) parked every later ch3
    /// bunch behind "Queuing bunch with unreceived dependency" forever → PersistentFault → the
    /// SULV visibility acks never applied → world streaming never started.
    /// </summary>
    public class ReliableDeliveryTests
    {
        private static ClientSession CreateSession(ushort outSeq = 200)
        {
            return new ClientSession
            {
                MagicHeader = 0x500c7696u,
                SessionId = 0,
                ClientId = 1,
                OutSeq = outSeq,
                InAckSeq = (ushort)((outSeq - 1) & 0x3FFF),
                CustomFieldCaptured = true,
                CustomField = [0x01, 0x02, 0x03, 0x04, 0x05, 0x06],
            };
        }

        [Fact]
        public void NextReliableChSeq_SeedsEveryFreshChannelFromInReliableBase()
        {
            ClientSession session = CreateSession();
            session.InReliableBase = 332;

            Assert.Equal(333, session.NextReliableChSeq(3));
            Assert.Equal(333, session.NextReliableChSeq(4));
            Assert.Equal(333, session.NextReliableChSeq(5));
            // ...and each channel advances independently from there.
            Assert.Equal(334, session.NextReliableChSeq(3));
            Assert.Equal(334, session.NextReliableChSeq(4));
        }

        [Fact]
        public void NextReliableChSeq_WrapSkipsZero()
        {
            ClientSession session = CreateSession();
            session.SeedReliableChSeq(3, 1023);

            Assert.Equal(1, session.NextReliableChSeq(3));
        }

        [Fact]
        public void SeedReliableChSeq_LetsPostSpawnSendersContinueWithoutGap()
        {
            ClientSession session = CreateSession();
            session.InReliableBase = 332;

            // The spawn burst consumed ch3 333..335 (PC/possession/name) — the ledger's gap.
            session.SeedReliableChSeq(3, 335);

            Assert.Equal(336, session.NextReliableChSeq(3));
        }

        [Fact]
        public void SendReliable_AdvancesOutSeq_AndRegistersCarrier()
        {
            ClientSession session = CreateSession(outSeq: 500);
            byte[] bunch = [0xAB, 0xCD, 0xEF];
            List<byte[]> sent = [];

            ReliableDelivery.SendReliable(session, sent.Add, 3, 336, bunch, nowMs: 1000);

            Assert.Single(sent);
            Assert.Equal(501, session.OutSeq);
            List<ClientSession.UnackedReliableBunch> unacked = session.SnapshotUnackedReliable();
            Assert.Single(unacked);
            Assert.Equal(3u, unacked[0].Channel);
            Assert.Equal(336, unacked[0].ChSeq);
            Assert.Equal(500, unacked[0].CarrierOutSeq);
            Assert.Equal(bunch, unacked[0].Bunch);
            Assert.Equal(1, unacked[0].SendCount);
        }

        [Fact]
        public void RetireAckedReliable_RetiresCoveredCarriersOnly()
        {
            ClientSession session = CreateSession(outSeq: 500);
            ReliableDelivery.SendReliable(session, _ => { }, 3, 336, [1], nowMs: 1000);
            ReliableDelivery.SendReliable(session, _ => { }, 3, 337, [2], nowMs: 1000);
            ReliableDelivery.SendReliable(session, _ => { }, 3, 338, [3], nowMs: 1000);

            // Carriers 500, 501, 502: cumulative ack 501 covers the first two only.
            Assert.Equal(2, session.RetireAckedReliable(501));
            List<ClientSession.UnackedReliableBunch> unacked = session.SnapshotUnackedReliable();
            Assert.Single(unacked);
            Assert.Equal(338, unacked[0].ChSeq);
        }

        [Fact]
        public void RetireAckedReliable_HandlesFourteenBitWrap()
        {
            ClientSession session = CreateSession(outSeq: 0x3FFF);
            ReliableDelivery.SendReliable(session, _ => { }, 3, 10, [1], nowMs: 1000);

            // Carrier 0x3FFF, ack wrapped to 0x0001 → covered.
            Assert.Equal(1, session.RetireAckedReliable(0x0001));
            Assert.Empty(session.SnapshotUnackedReliable());
        }

        [Fact]
        public void DrainResends_RespectsGraceWindow()
        {
            ClientSession session = CreateSession();
            List<byte[]> sent = [];
            ReliableDelivery.SendReliable(session, sent.Add, 3, 336, [1], nowMs: 1000);

            Assert.Equal(0, ReliableDelivery.DrainResends(session, sent.Add, nowMs: 1100));
            Assert.Single(sent); // only the original

            Assert.Equal(1, ReliableDelivery.DrainResends(session, sent.Add, nowMs: 1400));
            Assert.Equal(2, sent.Count);
            Assert.Equal(2, session.SnapshotUnackedReliable()[0].SendCount);
        }

        [Fact]
        public void DrainResends_IsBoundedPerDrain()
        {
            ClientSession session = CreateSession();
            for (int i = 0; i < ReliableDelivery.MaxResendsPerDrain + 3; i++)
            {
                ReliableDelivery.SendReliable(session, _ => { }, 3, (ushort)(336 + i), [(byte)i], nowMs: 1000);
            }

            Assert.Equal(ReliableDelivery.MaxResendsPerDrain,
                ReliableDelivery.DrainResends(session, _ => { }, nowMs: 2000));
        }

        [Fact]
        public void DrainResends_DropsBunchesPastSendBudget()
        {
            ClientSession session = CreateSession();
            ReliableDelivery.SendReliable(session, _ => { }, 3, 336, [1], nowMs: 1000);
            ClientSession.UnackedReliableBunch stuck = session.SnapshotUnackedReliable()[0];
            stuck.SendCount = ReliableDelivery.MaxSendsPerBunch;

            ReliableDelivery.DrainResends(session, _ => { }, nowMs: 2000);

            Assert.Empty(session.SnapshotUnackedReliable());
        }

        [Fact]
        public void ResentBunch_PreservesBunchBytes()
        {
            ClientSession session = CreateSession();
            byte[] bunch = ClientAckUpdateLevelVisibilityBuilder.BuildBunch(session, "Test_Pkg").Bunch;
            ReliableDelivery.SendReliable(session, _ => { }, 3, 336, bunch, nowMs: 1000);

            byte[] stored = session.SnapshotUnackedReliable()[0].Bunch;
            Assert.Equal(bunch, stored);
        }
    }
}
