using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// S2 (2026-10-01): the world-streaming channel (ch14) open bunch — THE streaming gate.
    ///
    /// Ground truth: the July capture's ch14 open (pkt#62) — actor-open, partial-initial,
    /// pme=1, EName[102], chSeq=954, bdb=7329 — whose ENTIRE payload is the package-map
    /// export section (7 entries, IDA-confirmed UPackageMapClient::InternalLoadObject
    /// grammar; see Debugging/sulv_s2c_capture_notes.md pass 4-5).
    ///
    /// Capture framing (corrected 2026-10-01): record = [19B header][marker 0x01][datagram,
    /// size bytes]; bsb is in datagram bit coordinates; the bunch region = [bsb, bsb+7380)
    /// (51-bit header + 7329-bit export section).
    /// </summary>
    public sealed class WorldStreamingEmitterTests
    {
        private readonly ITestOutputHelper _output;
        public WorldStreamingEmitterTests(ITestOutputHelper output) => _output = output;

        // Capture constants (pkt#62 of replay_data.bin, corrected framing).
        private const int CaptureRecordIndex = 62;
        private const int CaptureBunchStartBit = 162;
        private const int CaptureBunchBitCount = 51 + 7329; // header + export section
        private const ushort CaptureChSeq = 954;

        private static byte[] LoadCaptureRecord62()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            byte[] raw = File.ReadAllBytes(path);
            int o = 34; // file header
            uint count = BitConverter.ToUInt32(raw, 8);
            for (uint i = 0; i < count; i++)
            {
                ushort size = BitConverter.ToUInt16(raw, o + 4);
                int datagramOff = o + 19 + 1; // 19B record header + 1 marker byte
                o += 19 + size + 1;
                if (i == CaptureRecordIndex)
                {
                    byte[] datagram = new byte[size];
                    Buffer.BlockCopy(raw, datagramOff, datagram, 0, size);
                    return datagram;
                }
            }
            throw new InvalidOperationException($"capture record {CaptureRecordIndex} not found");
        }

        private static bool GetBit(byte[] data, int bit) => ((data[bit >> 3] >> (bit & 7)) & 1) != 0;

        [Fact]
        public void Ch14OpenBunch_BitDiff_VsCapture()
        {
            byte[] datagram = LoadCaptureRecord62();
            byte[] ours = Protocol.Emit.WorldStreamingEmitter.BuildCh14OpenBunch(CaptureChSeq);

            int captureBits = CaptureBunchBitCount;
            int ourBits = ours.Length * 8;
            Assert.True(ourBits >= captureBits, $"emitted bunch too short: {ourBits} < {captureBits}");

            int firstDiff = -1;
            int diffCount = 0;
            for (int i = 0; i < captureBits; i++)
            {
                if (GetBit(datagram, CaptureBunchStartBit + i) != GetBit(ours, i))
                {
                    if (firstDiff < 0) { firstDiff = i; }
                    diffCount++;
                }
            }

            _output.WriteLine($"capture bunch bits: {captureBits}; emitted: {ourBits}; " +
                              $"firstDiff={firstDiff}; diffs={diffCount}");
            Assert.Equal(-1, firstDiff);
        }

        [Fact]
        public void Ch14OpenBunch_RoundTrips_ThroughVerifiedParser()
        {
            byte[] bunch = Protocol.Emit.WorldStreamingEmitter.BuildCh14OpenBunch(CaptureChSeq);

            Ue5BitReader reader = new(bunch, bunch.Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);

            Assert.NotNull(parsed);
            Assert.True(parsed!.IsControl);
            Assert.True(parsed.IsOpen);
            Assert.True(parsed.IsReliable);
            Assert.Equal(14u, parsed.Channel);
            Assert.True(parsed.HasPackageMapExports);
            Assert.True(parsed.IsPartial);
            Assert.True(parsed.PartialInitial);
            Assert.False(parsed.PartialFinal);
            Assert.Equal(CaptureChSeq, parsed.CheckSequence);
            Assert.Equal("EName[102]", parsed.ChannelName);
            Assert.Equal(7329u, parsed.BunchDataBits);
        }

        /// <summary>
        /// The partial-FINAL continuation: ch14, reliable, non-open, final (no initial),
        /// EName[102], carrying the SNA of the channel actor (no exports — those rode the
        /// initial fragment). The 2026-10-01 live run proved the client parks the chain
        /// without it.
        /// </summary>
        [Fact]
        public void Ch14FinalBunch_RoundTrips_ThroughVerifiedParser()
        {
            ushort chSeq = 955;
            byte[] bunch = Protocol.Emit.WorldStreamingEmitter.BuildCh14FinalBunch(chSeq);

            Ue5BitReader reader = new(bunch, bunch.Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);

            Assert.NotNull(parsed);
            Assert.False(parsed!.IsControl);
            Assert.False(parsed.IsOpen);
            Assert.True(parsed.IsReliable);
            Assert.Equal(14u, parsed.Channel);
            Assert.False(parsed.HasPackageMapExports);
            Assert.True(parsed.IsPartial);
            Assert.False(parsed.PartialInitial);
            Assert.True(parsed.PartialFinal);
            Assert.Equal(chSeq, parsed.CheckSequence);
            Assert.Equal("EName[102]", parsed.ChannelName);

            // The content = the SNA: 3 x 128-bit GUIDs (actor 0x92610 sid61, Goblin CDO,
            // PersistentLevel) + a zero transform tail. Parse the actor GUID back.
            var content = bunch;
            int p = (int)parsed.DataStartBit;
            ulong obj1 = 0;
            for (int i = 0; i < 64; i++) { obj1 |= (ulong)((content[(p + i) >> 3] >> ((p + i) & 7)) & 1) << i; }
            Assert.Equal(0x92610UL, obj1);
        }
    }
}
