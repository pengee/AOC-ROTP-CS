using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// S2 probe: run the VERIFIED PacketParser over a real captured C>S SULV datagram
    /// (Debugging/output/s2_c2s_sulv_pkt.bin, extracted from replay_data.bin pkt#29)
    /// and print the parsed bunch fields, to calibrate the python capture walk.
    /// Temporary diagnostic — not a regression gate.
    /// </summary>
    public class S2CaptureProbe
    {
        private readonly ITestOutputHelper _out;
        public S2CaptureProbe(ITestOutputHelper o) { _out = o; }

        [Fact]
        public void Parse_RealC2sSulvPacket()
        {
            ParseCapturePacket("s2_pkt62.bin");
        }

        [Fact]
        public void Sweep_ForcedBunchStarts()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
                "Debugging", "output", "s2_pkt62.bin");
            byte[] data = File.ReadAllBytes(path);
            _out.WriteLine($"packet {data.Length}B = {data.Length * 8} bits");

            // Sweep forced bunch-header starts; the strict parser (restore-on-fail, name
            // required when reliable/open) returns null for garbage, so any valid parse is real.
            for (int start = 150; start < 600; start++)
            {
                var reader = new Ue5BitReader(data, data.Length * 8);
                reader.Position = start;
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref reader, data.Length * 8);
                if (b == null) { continue; }
                _out.WriteLine($"  header@{start}: ch={b.Channel} rel={b.IsReliable} ctrl={b.IsControl} " +
                               $"paused={b.IsPaused} partial={b.IsPartial} chSeq={b.CheckSequence} " +
                               $"name={b.ChannelName} bdb={b.BunchDataBits} dstart={b.DataStartBit} hdr={b.HeaderBits}");
            }
        }

        [Fact]
        public void Parse_Pkt29()
        {
            ParseCapturePacket("s2_c2s_sulv_pkt.bin");
        }

        private void ParseCapturePacket(string name)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
                "Debugging", "output", name);
            byte[] data = File.ReadAllBytes(path);
            _out.WriteLine($"packet {name} {data.Length}B");

            ParsedPacket? packet = PacketParser.ParsePacket(data, PacketDirection.ClientToServer);
            if (packet == null)
            {
                _out.WriteLine("C2S ParsePacket returned NULL");
                packet = PacketParser.ParsePacket(data, PacketDirection.ServerToClient);
                _out.WriteLine($"S2C direction: {(packet == null ? "NULL" : $"{packet.Bunches.Count} bunches")}");
            }
            if (packet == null) { return; }

            _out.WriteLine($"bunches: {packet.Bunches.Count}");
            foreach (ParsedBunch b in packet.Bunches)
            {
                _out.WriteLine($"  ch={b.Channel} rel={b.IsReliable} ctrl={b.IsControl} paused={b.IsPaused} " +
                               $"partial={b.IsPartial} chSeq={b.CheckSequence} name={b.ChannelName} " +
                               $"bdb={b.BunchDataBits} dataStart={b.DataStartBit} hdrBits={b.HeaderBits}");
            }
        }
    }
}
