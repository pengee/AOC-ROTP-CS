// ROUND 100 (2026-11-18): the P4b registry sparse-omit twin. The v81c live decode proved
// every content block of the ch3 post-init continuation (17 plains + 2 wrapped windows,
// 105,145 captured bits) is an S->C RPC DISPLAY push - ClientReceiveSiegeSummary x38,
// ClientReceiveNodeSummary x5, ClientUpdateGroup, ClientReceiveActionbarSlotPayload,
// ClientReceiveStoragePayload, RequestRegisterWithEACServer
// (Debugging/output/v81c_ch3_registry_tables.md) - so gate ON omits the whole continuation
// and the generative storage trio remains the only post-init emission. These tests pin:
//   1. gate OFF = today's default path, byte-identical per bunch;
//   2. gate ON = the storage-trio stream exactly (byte-identity vs StoragePayloadEmitter)
//      + the r102 actionbar LAW-FORM trailer (the one load-bearing push), zero registry
//      replay on the wire (no plain/wrapped fragment size survives);
//   3. chSeq continuity: the emitted headers run baseSeq..baseSeq+count-1 contiguously,
//      so the sequencer's SeedReliableChSeq(LAST USED) leaves the counter gap-free for
//      everything downstream (the r76c law).
// Global provenance counters are deliberately NOT asserted here - xUnit runs classes in
// parallel and the counters are process-global (ConversionLedgerTests covers the tagging
// statically; the byte-level assertions below prove content absence deterministically).
using Aoc.GameServer.Wire;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class PcPostInitRegistryTwinTests(ITestOutputHelper output)
    {
        private static PlayerNetGuidBlock MakeBlock()
        {
            return new NetGuidAllocator().AllocatePlayerBlock("ch3-registry-twin-test");
        }

        [Fact]
        public void GateOff_ByteIdentical_To_Today_Default_Path()
        {
            PlayerNetGuidBlock block = MakeBlock();
            List<byte[]> legacy = PcPostInitWindowEmitter.Build(block, 900);
            List<byte[]> twinOff = PcPostInitWindowEmitter.Build(block, 900, generativeWindows: false, registryGenerative: false);
            Assert.Equal(35, legacy.Count);   // 12 storage fragments + 17 plains + 6 wrapped
            Assert.Equal(legacy.Count, twinOff.Count);
            for (int i = 0; i < legacy.Count; i++)
            {
                Assert.Equal(legacy[i], twinOff[i]);
            }
        }

        [Fact]
        public void GateOff_With_Generative_Windows_Keeps_All_23_Registry_Bunches()
        {
            PlayerNetGuidBlock block = MakeBlock();
            ushort seq = 900;
            List<byte[]> trio = StoragePayloadEmitter.BuildWindows(block, ref seq);
            List<byte[]> stream = PcPostInitWindowEmitter.Build(block, 900, generativeWindows: true, registryGenerative: false);
            Assert.Equal(trio.Count + 23, stream.Count);   // 17 plains + 3+3 wrapped fragments
        }

        [Fact]
        public void GateOn_Ships_The_Storage_Trio_Plus_The_Actionbar_LawForm()
        {
            // r102: the gate-ON stream grew by ONE bunch - the generative
            // ClientReceiveActionbarSlotPayload law-form (the r101 A/B found it
            // load-bearing for the spell bar); everything else stays omitted.
            PlayerNetGuidBlock block = MakeBlock();
            ushort seq = 900;
            List<byte[]> trio = StoragePayloadEmitter.BuildWindows(block, ref seq);
            List<byte[]> gateOn = PcPostInitWindowEmitter.Build(block, 900, generativeWindows: true, registryGenerative: true);
            Assert.Equal(trio.Count + 1, gateOn.Count);
            for (int i = 0; i < trio.Count; i++)
            {
                Assert.Equal(trio[i], gateOn[i]);
            }

            // the trailer = the actionbar bunch: ch3 plain reliable, bdb = the whole block
            Ue5BitReader ab = new(gateOn[^1], gateOn[^1].Length * 8);
            ParsedBunch? abB = PacketParser.ParseBunchHeader(ref ab, gateOn[^1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(abB);
            Assert.Equal(3u, abB!.Channel);
            Assert.True(abB.IsReliable);
            Assert.False(abB.IsPartial);
            Assert.Equal((uint)ActionbarRpcEmitter.BlockBitsFor(ActionbarRpcEmitter.ValueBits), abB.BunchDataBits);

            // Captured-replay windows + registry omitted (the orthogonal corner): the 12
            // replayed window fragments + the law-form trailer, no continuation replay.
            List<byte[]> replayOnly = PcPostInitWindowEmitter.Build(block, 900, generativeWindows: false, registryGenerative: true);
            Assert.Equal(13, replayOnly.Count);

            // Content equality (the raw bytes differ: the generative trio's BuildWindows
            // consumption of the chSeq range is its own r76 business - compare POST-HEADER).
            Ue5BitReader hg = new(gateOn[^1], gateOn[^1].Length * 8);
            ParsedBunch? bg = PacketParser.ParseBunchHeader(ref hg, gateOn[^1].Length * 8, enforceChannelCap: false);
            Ue5BitReader hr = new(replayOnly[^1], replayOnly[^1].Length * 8);
            ParsedBunch? br = PacketParser.ParseBunchHeader(ref hr, replayOnly[^1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(bg);
            Assert.NotNull(br);
            Assert.Equal(bg!.BunchDataBits, br!.BunchDataBits);
            Assert.Equal((int)bg.BunchDataBits, (int)ActionbarRpcEmitter.BlockBitsFor(ActionbarRpcEmitter.ValueBits));
            byte[] cg = gateOn[^1], cr = replayOnly[^1];
            for (int i = 0; i < bg.BunchDataBits; i++)
            {
                int g = (cg[((int)bg.DataStartBit + i) >> 3] >> (((int)bg.DataStartBit + i) & 7)) & 1;
                int r = (cr[((int)br.DataStartBit + i) >> 3] >> (((int)br.DataStartBit + i) & 7)) & 1;
                Assert.True(g == r, $"trailer content bit {i} differs between the gate corners");
            }
        }

        [Fact]
        public void GateOn_No_Registry_Bunch_Survives_On_The_Wire()
        {
            PlayerNetGuidBlock block = MakeBlock();
            const ushort baseSeq = 900;
            List<byte[]> gateOn = PcPostInitWindowEmitter.Build(block, baseSeq, generativeWindows: true, registryGenerative: true);

            // Registry-UNIQUE fragment sizes: the 17 plain bits + the two wrapped FINAL
            // fragments. NOT the 7616 fragments - that is the global S->C fragment cap
            // shared by every window family (the generative trio re-splits at it too).
            var registrySizes = new HashSet<uint>();
            foreach (int p in PcPostInitWindowProbe.PlainBits) { registrySizes.Add((uint)p); }
            registrySizes.Add((uint)PcPostInitWindowProbe.Wrapped1Split[^1]);
            registrySizes.Add((uint)PcPostInitWindowProbe.Wrapped2Split[^1]);

            foreach (byte[] bunch in gateOn)
            {
                Ue5BitReader r = new(bunch, bunch.Length * 8);
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
                Assert.NotNull(b);
                Assert.Equal(3u, b!.Channel);
                Assert.True(b.IsReliable);
                Assert.DoesNotContain(b.BunchDataBits, registrySizes);
                // The captured pawn guid never appears on the all-generative stream.
                Assert.True(!ContainsGuid(bunch, 10341538, 60, 1860730596), "no captured pawn guid may ride the gate-ON stream");
            }
            output.WriteLine($"gate-ON stream: {gateOn.Count} bunches, zero registry sizes, zero captured pawns");
        }

        [Fact]
        public void GateOn_ChSeqs_Are_Contiguous_From_BaseSeq()
        {
            PlayerNetGuidBlock block = MakeBlock();
            const ushort baseSeq = 900;
            List<byte[]> gateOn = PcPostInitWindowEmitter.Build(block, baseSeq, generativeWindows: true, registryGenerative: true);
            for (int i = 0; i < gateOn.Count; i++)
            {
                Ue5BitReader r = new(gateOn[i], gateOn[i].Length * 8);
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, gateOn[i].Length * 8, enforceChannelCap: false);
                Assert.NotNull(b);
                Assert.Equal((uint)((baseSeq + i) & 0x3FF), b!.CheckSequence);
            }
            // The sequencer seeds SeedReliableChSeq(channel, (piSeq + count - 1) & 0x3FF) -
            // with contiguous headers the post-init region consumes exactly count seqs and
            // every later ch3 bunch (e.g. the pawn-postinit stream on its own channel) is
            // unaffected; on ch3 itself the next allocation follows gap-free.
            ushort last = (ushort)((baseSeq + gateOn.Count - 1) & 0x3FF);
            Assert.Equal((ushort)((last + 1) & 0x3FF), (ushort)((baseSeq + gateOn.Count) & 0x3FF));
        }

        private static bool ContainsGuid(byte[] content, ulong obj, uint sid, uint rnd)
        {
            ulong[] want = [obj & 0xFFFFFFFFUL, obj >> 32, sid, rnd];
            int totalBits = content.Length * 8;
            for (int start = 0; start + 128 <= totalBits; start++)
            {
                bool match = true;
                for (int q = 0; q < 128; q++)
                {
                    if ((content[(start + q) >> 3] >> ((start + q) & 7) & 1) != (int)((want[q >> 5] >> (q & 31)) & 1)) { match = false; break; }
                }
                if (match) { return true; }
            }
            return false;
        }
    }
}
