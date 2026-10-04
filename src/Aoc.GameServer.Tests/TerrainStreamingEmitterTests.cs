using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// The ch114 LandscapeStreamingProxy terrain-cell emitter (2026-10-04, Phase B/C of the
    /// terrain plan). Ground truth: the genuine capture's ch114 open (pkt#680, chSeq 954,
    /// BDB 6985 bits) = an EXPORTS-ONLY partial-initial (zero leftover bits — the ch14
    /// shape), 8 entries decoded entry-by-entry by <see cref="Ch114OpenDecode"/> ->
    /// Debugging/output/ch114_open_decode.txt. The final fragment = the ch14-proven
    /// partial-FINAL SNA completion (the capture's own continuation fragments ride its
    /// PartialCont bunches; the channel actor must bind for the sub-level to resolve).
    /// </summary>
    public sealed class TerrainStreamingEmitterTests
    {
        private readonly ITestOutputHelper _output;
        public TerrainStreamingEmitterTests(ITestOutputHelper output) => _output = output;

        // Capture constants (pkt#680 of replay_data.bin, the first terrain-cell open).
        private const int CaptureRecordIndex = 680;
        private const int CaptureBunchStartBit = 162;
        private const int CaptureHeaderBits = 51;
        private const int CaptureExportBits = 6985; // the BDB = the export section exactly
        private const ushort CaptureChSeq = 954;

        private static byte[] LoadCaptureRecord(int recordIndex)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            byte[] raw = File.ReadAllBytes(path);
            int o = 34; // file header
            uint count = BitConverter.ToUInt32(raw, 8);
            for (uint i = 0; i < count; i++)
            {
                ushort size = BitConverter.ToUInt16(raw, o + 4);
                int datagramOff = o + 20; // 20B record metadata
                o += 20 + size;
                if (i == recordIndex)
                {
                    byte[] datagram = new byte[size];
                    Buffer.BlockCopy(raw, datagramOff, datagram, 0, size);
                    return datagram;
                }
            }
            throw new InvalidOperationException($"capture record {recordIndex} not found");
        }

        private static bool GetBit(byte[] data, int bit) => ((data[bit >> 3] >> (bit & 7)) & 1) != 0;

        [Fact]
        public void Ch114OpenBunch_BitDiff_VsCapture()
        {
            byte[] datagram = LoadCaptureRecord(CaptureRecordIndex);
            byte[] ours = Protocol.Emit.WorldStreamingEmitter.BuildCh114OpenBunch(CaptureChSeq);

            int captureBits = CaptureHeaderBits + CaptureExportBits;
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
        public void Ch114OpenBunch_RoundTrips_ThroughVerifiedParser()
        {
            byte[] bunch = Protocol.Emit.WorldStreamingEmitter.BuildCh114OpenBunch(CaptureChSeq);

            Ue5BitReader reader = new(bunch, bunch.Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);

            Assert.NotNull(parsed);
            Assert.True(parsed!.IsControl);
            Assert.True(parsed.IsOpen);
            Assert.True(parsed.IsReliable);
            Assert.Equal(114u, parsed.Channel);
            Assert.True(parsed.HasPackageMapExports);
            Assert.True(parsed.IsPartial);
            Assert.True(parsed.PartialInitial);
            Assert.False(parsed.PartialFinal);
            Assert.Equal(CaptureChSeq, parsed.CheckSequence);
            Assert.Equal("EName[102]", parsed.ChannelName);
            // The genuine open's BDB = the export section exactly (no SNA, zero leftover).
            Assert.Equal((uint)CaptureExportBits, parsed.BunchDataBits);
        }

        [Fact]
        public void Ch114FinalBunch_RoundTrips_ThroughVerifiedParser()
        {
            ushort chSeq = 955;
            byte[] bunch = Protocol.Emit.WorldStreamingEmitter.BuildCh114FinalBunch(chSeq);

            Ue5BitReader reader = new(bunch, bunch.Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);

            Assert.NotNull(parsed);
            Assert.False(parsed!.IsControl);
            Assert.False(parsed.IsOpen);
            Assert.True(parsed.IsReliable);
            Assert.Equal(114u, parsed.Channel);
            Assert.False(parsed.HasPackageMapExports);
            Assert.True(parsed.IsPartial);
            Assert.False(parsed.PartialInitial);
            Assert.True(parsed.PartialFinal);
            Assert.Equal(chSeq, parsed.CheckSequence);
            Assert.Equal("EName[102]", parsed.ChannelName);

            // The content = the SNA: actor 0xD16 (sid 60, rnd 1860730596) + the Guard_Soldier
            // CDO archetype + the terrain chain's PersistentLevel + a zero transform tail.
            var content = bunch;
            int p = (int)parsed.DataStartBit;
            ulong obj1 = 0;
            for (int i = 0; i < 64; i++) { obj1 |= (ulong)((content[(p + i) >> 3] >> ((p + i) & 7)) & 1) << i; }
            uint sid1 = 0;
            for (int i = 0; i < 32; i++) { sid1 |= (uint)((content[(p + 64 + i) >> 3] >> ((p + 64 + i) & 7)) & 1) << i; }
            Assert.Equal(0xD16UL, obj1);
            Assert.Equal(60u, sid1);
        }

        [Fact]
        public void Ch114ExportEntries_CaptureValues()
        {
            Aoc.GameServer.Wire.ExportEntry[] entries = Protocol.Emit.WorldStreamingEmitter.BuildCh114ExportEntries();

            // The capture: 8 entries, the terrain chain NoLoad=TRUE on every link,
            // the Guard_Soldier CDO pair NoLoad=FALSE, 6 components of actor 0xD16.
            Assert.Equal(8, entries.Length);

            Assert.Equal("Default__Guard_Soldier_C", entries[0].Path);
            Assert.False(entries[0].NoLoad);
            Assert.Equal(0x2CDC5B6u, entries[0].Checksum);
            Assert.Equal("/Game/DesignAssets/Population/NPC/PCRaces/Guards/Guard_Soldier", entries[0].Outer!.Path);

            Aoc.GameServer.Wire.ExportEntry heightfield = entries[1];
            Assert.Equal("LandscapeHeightfieldCollisionComponent_10584", heightfield.Path);
            Assert.True(heightfield.NoLoad);
            Aoc.GameServer.Wire.ExportEntry? link = heightfield.Outer;
            string[] expectedChain =
            {
                "LandscapeStreamingProxy_F031I1MYMUUQ78ZGOAN3J2L1U_1_12_26_0",
                "PersistentLevel",
                "Verra_World_Master",
                "/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/0SCCYK8PS0M23WC7XLY6GA1AX",
            };
            foreach (string expected in expectedChain)
            {
                Assert.NotNull(link);
                Assert.Equal(expected, link!.Path);
                Assert.True(link.NoLoad, $"chain link '{expected}' must be NoLoad (capture-faithful)");
                link = link.Outer;
            }
            // The root package's Outer = null: WriteExportEntry emits the explicit NULL
            // terminator (128 zero bits) on the wire for a path entry with no outer.
            Assert.Null(link);

            string[] componentPaths =
            {
                "AlignmentComponent", "InteractInfo", "BaseCharacterInfo",
                "CombatInfo", "AbilityComponent", "StatsComponent",
            };
            for (int i = 0; i < componentPaths.Length; i++)
            {
                Aoc.GameServer.Wire.ExportEntry c = entries[2 + i];
                Assert.Equal(componentPaths[i], c.Path);
                Assert.True(c.NoLoad);
                Assert.NotNull(c.Outer);
                Assert.False(c.Outer!.HasPath); // the no-path owner reference
                Assert.Equal(0xD16UL, c.Outer.Guid.ObjectId);
                Assert.Equal(60u, c.Outer.Guid.ServerId);
                Assert.Equal(1860730596u, c.Outer.Guid.Randomizer);
            }
        }
    }
}
