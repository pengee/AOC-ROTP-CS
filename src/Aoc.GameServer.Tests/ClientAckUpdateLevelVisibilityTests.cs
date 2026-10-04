using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Tests for ClientAckUpdateLevelVisibilityBuilder — verifies the S2 corrected form:
    /// the possession's 17-bit V3 envelope + the tagged handle 14 (SI(14,2048)) + the
    /// NumPayloadBits varint + the soft FName parameter, reliable ch=3, chSeq tracking.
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

            // S2 FINAL FORM v2: [0][1][SIP(numPayloadBits) UNTAGGED] then the handle idx
            // (bound 1032 - TRACE-GROUNDED; the possession's handle field reads as 45:
            // the wire carries the idx directly). The possession byte-decode (2026-10-02)
            // proves the envelope SIP is the UNTAGGED NumPayloadBits.
            Assert.Equal(0, reader.ReadBit()); // hasRepLayout
            Assert.Equal(1, reader.ReadBit()); // bIsActor
            uint numPayload = (uint)reader.ReadSip(); // the UNTAGGED count
            int strLen0 = "TestPackage".Length + 1;
            int paramBits0 = 3 + 1 + 32 + strLen0 * 8 + 32 + 8 + 1; // the txn = 8 bits (v27) // +3 per-param flags
            int varintBits0 = (paramBits0 < 128) ? 8 : 16;
            uint expectedNumPayload = (uint)(10 + varintBits0 + paramBits0); // handle 21 = 10 bits
            Assert.Equal(expectedNumPayload, numPayload);
            uint handle = reader.ReadSerializeInt(1032);
            Assert.Equal(21u, handle); // wire handle 21 = the ack's table slot 20 + the dispatch 1-off
            uint payloadBits = (uint)reader.ReadSip(); // NumPayloadBits (chunked varint)
            int strLen = "TestPackage".Length + 1;
            Assert.Equal((uint)(3 + 1 + 32 + strLen * 8 + 32 + 8 + 1), payloadBits);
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
            Assert.Equal(0, reader.ReadBit()); // hasRepLayout
            Assert.Equal(1, reader.ReadBit()); // bIsActor
            reader.ReadSip(); // the UNTAGGED NumPayloadBits
            Assert.Equal(21u, reader.ReadSerializeInt(1032)); // the wire handle (slot 20 + the dispatch 1-off)
            reader.ReadSip(); // the value length

            // Per-param has-payload flag, then the soft FName
            Assert.Equal(1, reader.ReadBit()); // param 1 has payload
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
            // S2 FINAL form: 2 ([0][1]) + varintBits(numPayloadBits) + numPayloadBits;
            // numPayloadBits = 10 (handle idx 19 = SI(19,1032): 19 >= max-1024 = 8 -> 10 bits)
            // + varintBits(paramBits) + paramBits; paramBits = 98 + 8L (L = chars+1).
            int strLen = packageName.Length + 1;
            int paramBits = 3 + 1 + 32 + strLen * 8 + 32 + 8 + 1; // the txn = 8 bits (v27) // +3 per-param flags
            int varintBits = (paramBits < 128) ? 8 : 16;
            int numPayloadBits = 10 + varintBits + paramBits;
            int countVarintBits = (numPayloadBits < 128) ? 8 : 16;
            int expected = 2 + countVarintBits + numPayloadBits;
            Assert.Equal(expected, bunchDataBits);
        }

        [Fact]
        public void Payload_TerminatesWithSingleSentinel()
        {
            // S1-1d CORRECTED (2026-10-03 run 15): the AoC sentinel '1' is REQUIRED in the
            // genuine S>C tail = [bunches][sentinel '1'][UE5 termination '1'][zero pad] - all
            // 28,930 genuine packets with bunches have exactly that 2-bit gap. The sentinel
            // sits OUTSIDE the client's bunch window (which ends exactly at the bunch data
            // end), so it never triggers a phantom-bunch parse; it keeps the post-strip last
            // byte non-zero (IDA: ReceivedPacket discards the whole packet on a zero last
            // byte - run 15: the Challenge's FString NUL was the last byte, packet dropped).
            // The bunch is still delivered BIT-EXACT: BuildGamePacket writes only
            // header+BunchDataBits (not the byte-rounded array).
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

            // Right after the bunch payload: the AoC sentinel '1', then the UE5
            // termination '1', then the zero pad. Nothing else.
            reader.Position += bunchDataBits;

            Assert.Equal(1, reader.ReadBit()); // AoC sentinel
            Assert.Equal(1, reader.ReadBit()); // UE5 termination bit (the packet's last content bit)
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
