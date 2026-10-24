// ROUND 36 (2026-10-23d): the stat-write tests. (1) The probe's delta must equal the
// genuine ch4-955 region located by our own FastArrayDeltaReader (the ground-truth
// keys) and re-encode bit-exact through the FastArrayDeltaWriter. (2) The bunch must
// parse back as a plain reliable ch4 fragment whose content = [the 986's 18-bit block
// header][packed handle][packed len][the delta] with the SIP values readable.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class StatArrayWriteTests(ITestOutputHelper output)
    {
        [Fact]
        public void Probe_Matches_The_Genuine_Region_And_Writer_Round_Trips()
        {
            // the corpus bunch dump: the genuine's ch4 seq-955 (the full 887B content)
            string? root = Directory.GetCurrentDirectory();
            while (root is not null && !File.Exists(Path.Combine(root, "AOC-ROTP-CS.sln")))
            {
                root = Directory.GetParent(root)?.FullName;
            }
            string bunch = Path.Combine(root!, "Debugging", "output", "fastarray_delta", "StatInt32InstRep_ch4_seq955.bin");
            Assert.True(File.Exists(bunch), $"missing corpus bunch: {bunch}");
            byte[] content = File.ReadAllBytes(bunch);
            uint[] keys = [17, 19, 18, 20, 21, 22, 23, 24, 25];
            FastArrayDelta? d = FastArrayDeltaReader.LocateAndDecode(content, keys, 9);
            Assert.NotNull(d);
            Assert.Equal(1280, d!.BitsConsumed);
            Assert.Equal(9u, d.NumChanged);
            Assert.Equal(17u, d.Elements[0].RepKey);

            // the probe bits = the located region, bit-exact
            for (int i = 0; i < d.BitsConsumed; i++)
            {
                int expect = (content[(d.RegionStartBit + i) >> 3] >> ((d.RegionStartBit + i) & 7)) & 1;
                int got = (StatArrayWriteProbe.Ch4Int32Delta[i >> 3] >> (i & 7)) & 1;
                Assert.Equal(expect, got);
            }

            // the writer re-encodes the model bit-exact (the Option-2 rule)
            byte[] reencoded = FastArrayDeltaWriter.Write(d);
            Assert.Equal(StatArrayWriteProbe.Ch4Int32Delta, reencoded);
            output.WriteLine($"delta OK: {d.BitsConsumed}b, values 17={BitConverter.Int32BitsToSingle((int)d.Elements[0].ValueRaw):F2} ..");
        }

        [Fact]
        public void Build_Produces_The_Record_Form()
        {
            const ushort seq = 700;
            const int handle = 59;
            byte[] bunch = StatArrayWriteEmitter.Build(seq, handle);
            Assert.NotEmpty(bunch);

            Ue5BitReader r = new(bunch, bunch.Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
            Assert.NotNull(b);
            Assert.Equal(4u, b!.Channel);
            Assert.True(b.IsReliable);
            Assert.False(b.IsPartial);
            Assert.Equal(seq, (ushort)b.CheckSequence);

            // content: [18-bit block hdr][SIP handle][SIP len][delta]
            Ue5BitReader c = new(bunch, bunch.Length * 8);
            c.Position = (int)b.DataStartBit;
            int hdr = 0;
            for (int i = 0; i < 18; i++)
            {
                hdr |= c.ReadBit() << i;
            }
            Assert.Equal(0b000010100010000110, hdr); // the 986's head, LSB-first

            uint h = ReadPacked(ref c);
            uint len = ReadPacked(ref c);
            Assert.Equal((uint)handle, h);
            Assert.Equal((uint)StatArrayWriteProbe.DeltaBits, len);

            for (int i = 0; i < StatArrayWriteProbe.DeltaBits; i++)
            {
                Assert.Equal((StatArrayWriteProbe.Ch4Int32Delta[i >> 3] >> (i & 7)) & 1, c.ReadBit());
            }
            output.WriteLine($"record OK: hdr=0x{hdr:X} handle={h} len={len}");
        }

        private static uint ReadPacked(ref Ue5BitReader r)
        {
            uint v = 0;
            for (int shift = 0; ; shift += 7)
            {
                uint b = r.ReadUInt8();
                v |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    return v;
                }
            }
        }
    }
}
