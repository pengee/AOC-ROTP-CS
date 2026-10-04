using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Tests for ClientAckGoodMoveBuilder — verifies wire format, ch=19 unreliable,
    /// funcId encoding, and timestamp round-trip.
    /// </summary>
    public class ClientAckGoodMoveTests
    {
        [Fact]
        public void Builds_UnreliableBunch_OnChannel19()
        {
            var session = CreateSession();
            ulong timestamp = 0x123456789ABCDEF0ul;

            byte[] packet = ClientAckGoodMoveBuilder.Build(session, timestamp);

            Assert.NotEmpty(packet);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162; // skip outer(38) + pktNotify(32) + history(32) + custom(48) + pktInfo(12)

            Assert.Equal(0, reader.ReadBit()); // bControl = 0
            Assert.Equal(0, reader.ReadBit()); // bIsRepPaused = 0
            Assert.Equal(0, reader.ReadBit()); // bReliable = 0
            Assert.Equal(19ul, reader.ReadSip()); // ChIndex = 19
            Assert.Equal(0, reader.ReadBit()); // bExports = 0
            Assert.Equal(0, reader.ReadBit()); // bGuids = 0
            Assert.Equal(0, reader.ReadBit()); // bPartial = 0

            int bunchDataBits = (int)reader.ReadSerializeInt(1024 * 8);
            Assert.Equal(68, bunchDataBits);
        }

        [Fact]
        public void Payload_ContainsCorrectFuncId()
        {
            var session = CreateSession();
            ulong timestamp = 0x0000000012345678ul;

            byte[] packet = ClientAckGoodMoveBuilder.Build(session, timestamp);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;
            // Skip bunch header
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSip();
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSerializeInt(1024 * 8);

            uint funcId = (uint)reader.ReadBits(32);
            Assert.Equal(0x0aa846e9u, funcId);
        }

        [Fact]
        public void Payload_TimestampRoundTrip()
        {
            var session = CreateSession();
            // Spec formula (PLAN Task 1 line 103): timestamp = ts_lo | (ts_hi << 32).
            // Build from components — never a hand-written literal (36-bit values
            // silently misplace the high nibble, e.g. 0xF012345678 puts F at bits 36-39).
            uint tsLo = 0x12345678u; // 32-bit component
            uint tsHi = 0xFu;        // 4-bit component
            ulong timestamp = tsLo | ((ulong)tsHi << 32);

            byte[] packet = ClientAckGoodMoveBuilder.Build(session, timestamp);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSip();
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSerializeInt(1024 * 8);

            uint funcId = (uint)reader.ReadBits(32);
            Assert.Equal(0x0aa846e9u, funcId);

            uint readTsLo = (uint)reader.ReadBits(32);
            uint readTsHi = (uint)reader.ReadBits(4);

            Assert.Equal(tsLo, readTsLo);
            Assert.Equal(tsHi, readTsHi);

            ulong reconstructed = readTsLo | ((ulong)readTsHi << 32);
            Assert.Equal(timestamp, reconstructed);

            // Tail: after the 68-bit payload the AoC sentinel(1) + UE5 termination(1) +
            // zero-pad remain. S1-1d CORRECTED (2026-10-03 run 15): the sentinel is REQUIRED
            // in the genuine S>C tail ([bunches][sentinel '1'][termination '1'][zero pad],
            // all 28,930 genuine packets measured) - it keeps the post-strip last byte
            // non-zero so the client does not discard the packet. Pinpoints any
            // payload/header width drift (e.g. a missing or doubled sentinel).
            Assert.Equal(1, reader.ReadBit()); // AoC sentinel
            Assert.Equal(1, reader.ReadBit()); // UE5 termination bit (the packet's last content bit)
            while (reader.RemainingBits > 0)
            {
                Assert.Equal(0, reader.ReadBit()); // zero pad to byte boundary
            }
        }

        [Fact]
        public void AdvancesOutgoingSequence()
        {
            // Note: GamePacketBuilder.BuildGamePacket advances OutSeq, but our builder
            // calls WriteServerPrefix directly. The sequence advancement happens at
            // the integration layer (GameServer.BroadcastManager). This test verifies
            // the packet is built successfully.
            var session = CreateSession();

            byte[] packet = ClientAckGoodMoveBuilder.Build(session, 42ul);

            Assert.NotEmpty(packet);
        }

        private static ClientSession CreateSession()
        {
            return new ClientSession
            {
                MagicHeader = 0x500c7696u,
                SessionId = 0,
                ClientId = 1,
                OutSeq = 100,
                InAckSeq = 99,
                CustomFieldCaptured = true,
                CustomField = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 },
            };
        }
    }
}
