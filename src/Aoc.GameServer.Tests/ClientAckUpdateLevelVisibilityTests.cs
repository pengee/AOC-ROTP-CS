using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Tests for ClientAckUpdateLevelVisibilityBuilder — verifies dispatch byte,
    /// reliable ch=3, soft FName encoding, and chSeq tracking.
    /// </summary>
    public class ClientAckUpdateLevelVisibilityTests
    {
        [Fact]
        public void Builds_ReliableBunch_OnChannel3()
        {
            var session = CreateSession();

            byte[] packet = ClientAckUpdateLevelVisibilityBuilder.Build(session, "TestPackage");

            Assert.NotEmpty(packet);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;

            Assert.Equal(0, reader.ReadBit()); // bControl
            Assert.Equal(0, reader.ReadBit()); // bIsRepPaused
            Assert.Equal(1, reader.ReadBit()); // bReliable = 1
            Assert.Equal(3ul, reader.ReadSip()); // ChIndex = 3
            Assert.Equal(0, reader.ReadBit()); // bExports
            Assert.Equal(0, reader.ReadBit()); // bGuids
            Assert.Equal(0, reader.ReadBit()); // bPartial
        }

        [Fact]
        public void Payload_CorrectDispatchByte()
        {
            var session = CreateSession();

            byte[] packet = ClientAckUpdateLevelVisibilityBuilder.Build(session, "TestPackage");

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;
            // Skip bunch header
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSip();
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit();
            reader.Position += 10; // ChSeq
            reader.ReadBit(); // ChName.bHardcoded
            reader.ReadSip(); // ChName.EName
            reader.ReadSerializeInt(1024 * 8); // BunchDataBits

            byte dispatch = (byte)reader.ReadBits(8);
            Assert.Equal(0x0E, dispatch);
        }

        [Fact]
        public void Payload_SoftFName_EncodesPackageName()
        {
            var session = CreateSession();
            string packageName = "MyLevel";

            byte[] packet = ClientAckUpdateLevelVisibilityBuilder.Build(session, packageName);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;
            // Skip bunch header
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSip();
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit();
            reader.Position += 10; // ChSeq
            reader.ReadBit(); reader.ReadSip(); // ChName
            reader.ReadSerializeInt(1024 * 8); // BunchDataBits
            reader.Position += 8; // dispatch

            // Soft FName
            Assert.Equal(0, reader.ReadBit()); // bHardcoded = 0
            uint length = (uint)reader.ReadBits(32);
            Assert.Equal((uint)(packageName.Length + 1), length);

            string decoded = "";
            for (int i = 0; i < packageName.Length; i++)
            {
                byte b = (byte)reader.ReadBits(8);
                decoded += (char)b;
            }
            Assert.Equal(packageName, decoded);
        }

        [Fact]
        public void BunchDataBits_MatchesPackageNameLength()
        {
            var session = CreateSession();
            string packageName = "Short";

            byte[] packet = ClientAckUpdateLevelVisibilityBuilder.Build(session, packageName);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSip();
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit();
            reader.Position += 10; // ChSeq
            reader.ReadBit(); reader.ReadSip(); // ChName

            int bunchDataBits = (int)reader.ReadSerializeInt(1024 * 8);
            int expected = 114 + 8 * packageName.Length;
            Assert.Equal(expected, bunchDataBits);
        }

        [Fact]
        public void Payload_TerminatesWithSingleSentinel()
        {
            // Locks the fix for the double-sentinel bug: the SULV builder must NOT write an
            // in-bunch sentinel — the single AoC sentinel comes from Finish() (after BunchDataBits).
            var session = CreateSession();
            string packageName = "MyLevel";

            byte[] packet = ClientAckUpdateLevelVisibilityBuilder.Build(session, packageName);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;
            // Skip bunch header (bControl, bRepPaused, bReliable, ChIndex SIP, bExports,
            // bGuids, bPartial, ChSeq(10), ChName.bHardcoded, ChName.EName SIP, BunchDataBits)
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSip();
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit();
            reader.Position += 10; // ChSeq
            reader.ReadBit(); reader.ReadSip(); // ChName
            int bunchDataBits = (int)reader.ReadSerializeInt(1024 * 8);

            // Skip the entire bunch payload (BunchDataBits), then the only sentinel + termination
            // must follow (no second in-bunch sentinel inside the payload).
            reader.Position += bunchDataBits;

            Assert.Equal(1, reader.ReadBit()); // AoC sentinel (from Finish)
            Assert.Equal(1, reader.ReadBit()); // UE5 termination bit
            while (reader.RemainingBits > 0)
            {
                Assert.Equal(0, reader.ReadBit()); // zero pad to byte boundary
            }
        }

        [Fact]
        public void UpdatesCh3SequenceTracking()
        {
            var session = CreateSession();
            session.LastOutgoingReliableChSeq[3u] = 100;

            ClientAckUpdateLevelVisibilityBuilder.Build(session, "Test");

            Assert.True(session.LastOutgoingReliableChSeq.TryGetValue(3u, out ushort chSeq));
            Assert.Equal(101, chSeq);
        }

        [Fact]
        public void ChSeq_WrapsAt1024()
        {
            var session = CreateSession();
            session.LastOutgoingReliableChSeq[3u] = 1023;

            ClientAckUpdateLevelVisibilityBuilder.Build(session, "Test");

            Assert.True(session.LastOutgoingReliableChSeq.TryGetValue(3u, out ushort chSeq));
            Assert.Equal(1, chSeq);
        }

        private static ClientSession CreateSession()
        {
            return new ClientSession
            {
                MagicHeader = 0x500c7696u,
                SessionId = 0,
                ClientId = 1,
                OutSeq = 200,
                InAckSeq = 199,
                ReliableSeq = 50,
                CustomFieldCaptured = true,
                CustomField = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 },
            };
        }
    }
}
