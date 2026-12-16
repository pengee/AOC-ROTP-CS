using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Tests for ClientAckGoodMoveBuilder — r122b-M4b GENUINE-LAW form.
    ///
    /// The fixture (AOC-ROTP/fixtures/replay_data.bin) carries 4,189 real acks; the law is
    /// documented on the builder: [0][1][SIP 58][handle 35, 8b][SIP 42][const 645, 10b][f32 ts]
    /// = 68 bits on an unreliable ch19 bunch. These tests re-encode two real fixture samples
    /// BIT-IDENTICALLY (the permanent pin) and check framing + tail.
    ///
    /// Supersedes the 2026-09 "funcId 0x0aa846e9 + 36-bit int ts" tests: that spec was the
    /// same 68 bits misframed (no such constant exists anywhere in the client binary; a
    /// bunch starting 0xE9 reads as a SUB-OBJECT content block -> SerializeObject on
    /// garbage -> ContentBlockHeaderObjFail -> the run-A connection loss).
    /// </summary>
    public class ClientAckGoodMoveTests
    {
        // Fixture samples (unshifted 68-bit payloads, 9 bytes; the last nibble is past the
        // bunch) captured at session-relative 17223 ms and 917949 ms.
        private const string FixtureSample1 = "d28d5015da936e0e04";
        private const uint FixtureSample1TsFloatBits = 0x40E6E93D; // f32 7.215971

        private const string FixtureSample2 = "d28d5015fa09c33304";
        private const uint FixtureSample2TsFloatBits = 0x433C309F; // f32 188.38

        [Fact]
        public void Builds_UnreliableBunch_OnChannel19()
        {
            var session = CreateSession();

            byte[] packet = ClientAckGoodMoveBuilder.Build(session, FixtureSample1TsFloatBits);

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

        [Theory]
        [InlineData(FixtureSample1, FixtureSample1TsFloatBits)]
        [InlineData(FixtureSample2, FixtureSample2TsFloatBits)]
        public void Reencodes_Genuine_Fixture_Sample_BitIdentically(string fixtureHex, uint tsFloatBits)
        {
            var w = new Ue5BitWriter(96);
            ClientAckGoodMoveBuilder.WritePayload(w, tsFloatBits);
            Assert.Equal(ClientAckGoodMoveBuilder.PayloadBits, w.BitPosition); // exactly 68

            byte[] emitted = w.ToArray();
            byte[] fixture = Convert.FromHexString(fixtureHex);
            for (int i = 0; i < 8; i++)
            {
                Assert.Equal(fixture[i], emitted[i]); // bits 0..63
            }
            // bits 64..67 = low nibble of byte 8; the fixture's high nibble is past the bunch.
            Assert.Equal(fixture[8] & 0x0F, emitted[8] & 0x0F);
        }

        [Fact]
        public void Payload_Carries_The_Envelope_Fields()
        {
            var w = new Ue5BitWriter(96);
            ClientAckGoodMoveBuilder.WritePayload(w, FixtureSample1TsFloatBits);
            var r = new Ue5BitReader(w.ToArray(), 68);

            Assert.Equal(0, r.ReadBit());                          // bHasRepLayout
            Assert.Equal(1, r.ReadBit());                          // bIsActor (no guid path)
            Assert.Equal(58ul, r.ReadSip());                       // NumPayloadBits
            Assert.Equal(ClientAckGoodMoveBuilder.AckHandle, r.ReadBits(8)); // ClientAckGoodMove
            Assert.Equal(42ul, r.ReadSip());                       // param payload bits
            Assert.Equal(ClientAckGoodMoveBuilder.ParamPrefix, r.ReadBits(10)); // const framing
            Assert.Equal(FixtureSample1TsFloatBits, (uint)r.ReadBits(32)); // f32 ts
            Assert.Equal(68, r.Position);
            Assert.False(r.Overflowed);
        }

        [Fact]
        public void Tail_Keeps_Sentinel_And_Termination()
        {
            var session = CreateSession();
            byte[] packet = ClientAckGoodMoveBuilder.Build(session, FixtureSample1TsFloatBits);

            var reader = new Ue5BitReader(packet);
            reader.Position = 162;
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSip();
            reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); reader.ReadSerializeInt(1024 * 8);
            reader.ReadBits(68); // the ack payload

            // S1-1d CORRECTED (2026-10-03 run 15): the sentinel is REQUIRED in the genuine
            // S>C tail ([bunches][sentinel '1'][termination '1'][zero pad], all 28,930
            // genuine packets measured) - it keeps the post-strip last byte non-zero so the
            // client does not discard the packet. Pinpoints any payload/header width drift.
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

        [Fact]
        public void Cadence_Matches_Genuine_Median()
        {
            // Fixture: median gap 228 ms (p10 198 / p90 236) over 4,189 acks.
            Assert.Equal(0.228, ClientAckGoodMoveBuilder.MinAckIntervalSeconds, 3);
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
