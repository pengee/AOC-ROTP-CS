// Fixture-free integration test: build a full AoC outer packet with
// Ue5BitWriter, then parse it back with PacketParser. Proves the C# port is
// byte-faithful to the C++ algorithm (packet_parser.cpp) without external
// captures. Mirrors the structural assertions in tools/test_packet_parser.cpp.

using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Tests
{
    public class PacketParserRoundTripTests
    {
        public static byte[] BuildSamplePacket(out ushort sequence, out ushort ackSequence, out ulong customField, out uint channel)
        {
            sequence = 500;
            ackSequence = 100;
            customField = 0x123456789ABCul;
            channel = 7;

            Ue5BitWriter writer = new Ue5BitWriter();
        
            // Outer header (38 bits) — not read by the parser, just padding.
            writer.WriteBits(0u, PacketParser.OuterHdrBits);

            // Packed header (32 bits): hist=(0)+1, ack=100, seq=500
            uint packed = (uint)((sequence << 18) | (ackSequence << 4) | 0);
            writer.WriteUInt32(packed);

            // History words: hist_word_count derived from low nibble (0 => 1 word)
            writer.WriteUInt32(0xDEADBEEF);

            // AoC custom field (48 bits)
            writer.WriteBits(customField, PacketParser.CustomFieldBits);

            // PacketInfo:
        
            // has_pkt_info=1
            writer.WriteBit(1);
            // jitter=42
            writer.WriteSerializeInt(42, 1024);
            // has_srv_frame=1
            writer.WriteBit(1);
            // frame byte
            writer.WriteUInt8(0x7A);

            // Bunch #1: control + open + reliable, hardcoded name EName[102]
        
            // is_control
            writer.WriteBit(1);              
            // is_open
            writer.WriteBit(1);              
            // is_close
            writer.WriteBit(0);              
            // is_paused
            writer.WriteBit(0);              
            // is_reliable
            writer.WriteBit(1);              
            // ch_idx
            writer.WriteSip(channel);        
            // has_package_map_exports
            writer.WriteBit(0);              
            // has_must_map_guids
            writer.WriteBit(0);              
            // is_partial
            writer.WriteBit(0);              
            // ch_sequence (reliable)
            writer.WriteSerializeInt(9, PacketParser.MaxChSeq);
            // static_name: is_hardcoded
            writer.WriteBit(1);              
            // EName index
            writer.WriteSip(102);           
            // bunch_data_bits
            writer.WriteSerializeInt(16, PacketParser.MaxPktBits);
        
            // payload (16 bits) so data_start + bunch_data_bits fits
            writer.WriteBits(0xBEEFu, 16);

            // Termination
            writer.AddTermination();
            return writer.ToArray();
        }

        [Fact]
        public void ParsePacketReconstructsOuterHeaderAndCustomField()
        {
            byte[] buffer = BuildSamplePacket(out ushort seq, out ushort ackSeq, out ulong customField, out uint channel);
            ParsedPacket? packet = PacketParser.ParsePacket(buffer, PacketDirection.ServerToClient);

            Assert.NotNull(packet);
            Assert.Equal(seq, packet!.Sequence);
            Assert.Equal(ackSeq, packet.AckSeq);
            Assert.Equal(1u, packet.HistWordCount);
            Assert.Equal(0xDEADBEEF, packet.History[0]);
            Assert.Equal(customField, packet.CustomField);
            Assert.True(packet.HasPacketInfo);
            Assert.Equal(42u, packet.JitterMs);
            Assert.True(packet.HasServerFrame);
            Assert.Equal(0x7Au, packet.FrameTimeByte);
        }

        [Fact]
        public void ParsePacketReconstructsBunch()
        {
            byte[] packetBuffer = BuildSamplePacket(out _, out _, out _, out uint channel);
            ParsedPacket? packet = PacketParser.ParsePacket(packetBuffer, PacketDirection.ServerToClient);

            Assert.NotNull(packet);
            Assert.Single(packet!.Bunches);
            ParsedBunch bunch = packet.Bunches[0];
            Assert.True(bunch.IsControl);
            Assert.True(bunch.IsOpen);
            Assert.False(bunch.IsClose);
            Assert.False(bunch.IsPaused);
            Assert.True(bunch.IsReliable);
            Assert.Equal(channel, bunch.Channel);
            Assert.Equal("EName[102]", bunch.ChannelName);
            Assert.Equal(16u, bunch.BunchDataBits);
            Assert.True(bunch.HeaderBits > 0);
            Assert.True(bunch.IsCompleteBunch());
        }

        [Fact]
        public void ParsePacket_TooShort_ReturnsNull() => Assert.Null(PacketParser.ParsePacket(new byte[] { 0x00, 0x01 }, PacketDirection.ServerToClient));
    }
}
