// Fixture-free integration test: build a full AoC outer packet with
// Ue5BitWriter, then parse it back with PacketParser. Proves the C# port is
// byte-faithful to the C++ algorithm (packet_parser.cpp) without external
// captures. Mirrors the structural assertions in tools/test_packet_parser.cpp.

using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.Protocol.Tests;

public class PacketParserRoundTripTests
{
    public static byte[] BuildSamplePacket(out ushort seq, out ushort ackSeq,
        out ulong customField, out uint channel)
    {
        seq = 500;
        ackSeq = 100;
        customField = 0x123456789ABCul;
        channel = 7;

        var w = new Ue5BitWriter();
        // Outer header (38 bits) — not read by the parser, just padding.
        w.WriteBits(0u, PacketParser.OuterHdrBits);

        // Packed header (32 bits): hist=(0)+1, ack=100, seq=500
        uint packed = (uint)((seq << 18) | (ackSeq << 4) | 0);
        w.WriteUInt32(packed);

        // History words: hist_word_count derived from low nibble (0 => 1 word)
        w.WriteUInt32(0xDEADBEEF);

        // AoC custom field (48 bits)
        w.WriteBits(customField, PacketParser.CustomFieldBits);

        // PacketInfo: has_pkt_info=1, jitter=42; has_srv_frame=1, frame byte
        w.WriteBit(1);
        w.WriteSerializeInt(42, 1024);
        w.WriteBit(1);
        w.WriteUInt8(0x7A);

        // Bunch #1: control + open + reliable, hardcoded name EName[102]
        w.WriteBit(1);              // is_control
        w.WriteBit(1);              // is_open
        w.WriteBit(0);              // is_close
        w.WriteBit(0);              // is_paused
        w.WriteBit(1);              // is_reliable
        w.WriteSip(channel);        // ch_idx
        w.WriteBit(0);              // has_package_map_exports
        w.WriteBit(0);              // has_must_map_guids
        w.WriteBit(0);              // is_partial
        w.WriteSerializeInt(9, PacketParser.MaxChSeq); // ch_sequence (reliable)
        w.WriteBit(1);              // static_name: is_hardcoded
        w.WriteSip(102);            // EName index
        w.WriteSerializeInt(16, PacketParser.MaxPktBits); // bunch_data_bits
        // payload (16 bits) so data_start + bunch_data_bits fits
        w.WriteBits(0xBEEFu, 16);

        // Termination
        w.AddTermination();
        return w.ToArray();
    }

    [Fact]
    public void ParsePacket_Reconstructs_OuterHeader_And_CustomField()
    {
        byte[] buf = BuildSamplePacket(out ushort seq, out ushort ackSeq,
            out ulong customField, out uint channel);
        var pkt = PacketParser.ParsePacket(buf, Direction.ServerToClient);

        Assert.NotNull(pkt);
        Assert.Equal(seq, pkt!.Seq);
        Assert.Equal(ackSeq, pkt.AckSeq);
        Assert.Equal(1u, pkt.HistWordCount);
        Assert.Equal(0xDEADBEEFu, pkt.History[0]);
        Assert.Equal(customField, pkt.CustomField);
        Assert.True(pkt.HasPktInfo);
        Assert.Equal(42u, pkt.JitterMs);
        Assert.True(pkt.HasSrvFrame);
        Assert.Equal(0x7Au, pkt.FrameTimeByte);
    }

    [Fact]
    public void ParsePacket_Reconstructs_Bunch()
    {
        byte[] buf = BuildSamplePacket(out _, out _, out _, out uint channel);
        var pkt = PacketParser.ParsePacket(buf, Direction.ServerToClient);

        Assert.NotNull(pkt);
        Assert.Single(pkt!.Bunches);
        var b = pkt.Bunches[0];
        Assert.True(b.IsControl);
        Assert.True(b.IsOpen);
        Assert.False(b.IsClose);
        Assert.False(b.IsPaused);
        Assert.True(b.IsReliable);
        Assert.Equal(channel, b.Channel);
        Assert.Equal("EName[102]", b.ChannelName);
        Assert.Equal(16u, b.BunchDataBits);
        Assert.True(b.HeaderBits > 0);
        Assert.True(b.IsCompleteBunch());
    }

    [Fact]
    public void ParsePacket_TooShort_ReturnsNull()
    {
        Assert.Null(PacketParser.ParsePacket(new byte[] { 0x00, 0x01 }, Direction.ServerToClient));
    }
}
