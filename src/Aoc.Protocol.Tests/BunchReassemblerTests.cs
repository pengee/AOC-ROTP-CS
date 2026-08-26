using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.Protocol.Tests
{
    /// <summary>
    /// Tests for BunchReassembler two-pass algorithm.
    ///
    /// Ground truth: bunch_reassembler.cpp (128 lines) in AOC-ROTP/src/protocol/wire/.
    /// </summary>
    public class BunchReassemblerTests
    {
        private readonly ITestOutputHelper _output;

        public BunchReassemblerTests(ITestOutputHelper output) => _output = output;

        /// <summary>
        /// Verify that Reassemble() returns empty result on empty packet list.
        /// </summary>
        [Fact]
        public void Reassemble_EmptyPacketList()
        {
            var result = BunchReassembler.Reassemble(Array.Empty<ParsedPacket>(), Array.Empty<ReadOnlyMemory<byte>>());

            Assert.Empty(result.Bunches);
            Assert.Empty(result.SkipSet);
        }

        /// <summary>
        /// Verify that Reassemble() returns empty result when no bunches are partial.
        /// </summary>
        [Fact]
        public void Reassemble_NoPartialBunches()
        {
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: false, partialInitial: false, partialFinal: false, channel: 0, dataBits: 8),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[] { new byte[64] };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Empty(result.Bunches);
            Assert.Empty(result.SkipSet);
        }

        /// <summary>
        /// Verify that a self-contained partial bunch (initial+final in one bunch)
        /// is NOT treated as a chain (C++ lines 102-106).
        /// </summary>
        [Fact]
        public void Reassemble_SelfContainedPartial()
        {
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: true, channel: 0, dataBits: 8),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[] { new byte[64] };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Empty(result.Bunches);
            Assert.Empty(result.SkipSet);
        }

        /// <summary>
        /// Verify that a 2-fragment chain (initial + final) is reassembled correctly.
        /// </summary>
        [Fact]
        public void Reassemble_SimpleChain()
        {
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 0, dataBits: 16),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: true, channel: 0, dataBits: 8),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[] { new byte[64], new byte[64] };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Single(result.Bunches);
            Assert.Equal(24, result.Bunches[0].TotalBits);  // 16 + 8
            Assert.Equal(0, result.Bunches[0].SourcePktFirst);
            Assert.Equal(1, result.Bunches[0].SourcePktLast);

            // Skip set should have both fragments
            Assert.Contains(new BunchReassembler.FragmentKey(0, 0), result.SkipSet);
            Assert.Contains(new BunchReassembler.FragmentKey(1, 0), result.SkipSet);
        }

        /// <summary>
        /// Verify that a 3-fragment chain (initial + middle + final) is reassembled.
        /// </summary>
        [Fact]
        public void Reassemble_ThreeFragmentChain()
        {
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 1, dataBits: 8),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: false, channel: 1, dataBits: 16),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: true, channel: 1, dataBits: 8),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[]
            {
                new byte[64],
                new byte[64],
                new byte[64],
            };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Single(result.Bunches);
            Assert.Equal(32, result.Bunches[0].TotalBits);  // 8 + 16 + 8
            Assert.Equal(0, result.Bunches[0].SourcePktFirst);
            Assert.Equal(2, result.Bunches[0].SourcePktLast);
            Assert.Equal(3, result.SkipSet.Count);
        }

        /// <summary>
        /// Verify that an incomplete chain (initial + middle, no final) is dropped.
        /// </summary>
        [Fact]
        public void Reassemble_IncompleteChainDropped()
        {
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 0, dataBits: 8),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: false, channel: 0, dataBits: 8),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[] { new byte[64], new byte[64] };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Empty(result.Bunches);
            Assert.Empty(result.SkipSet);
        }

        /// <summary>
        /// Verify that the skip set contains exactly the fragment keys from the chain.
        /// </summary>
        [Fact]
        public void Reassemble_SkipSetPopulated()
        {
            // Channel 0: complete chain across packets 0, 1, 2
            // Channel 0: second chain starts at packet 3, ends at packet 4
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 0, dataBits: 8),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: true, channel: 0, dataBits: 8),
                }),
                MakePacket(new[]
                {
                    // Non-partial bunch on channel 0 — should not be in skip set
                    MakeBunch(isPartial: false, partialInitial: false, partialFinal: false, channel: 0, dataBits: 8),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 0, dataBits: 8),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: true, channel: 0, dataBits: 8),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[]
            {
                new byte[64], new byte[64], new byte[64], new byte[64], new byte[64],
            };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Equal(2, result.Bunches.Count);
            Assert.Equal(4, result.SkipSet.Count);  // (0,0), (1,0), (3,0), (4,0)

            Assert.Contains(new BunchReassembler.FragmentKey(0, 0), result.SkipSet);
            Assert.Contains(new BunchReassembler.FragmentKey(1, 0), result.SkipSet);
            Assert.Contains(new BunchReassembler.FragmentKey(3, 0), result.SkipSet);
            Assert.Contains(new BunchReassembler.FragmentKey(4, 0), result.SkipSet);
            Assert.DoesNotContain(new BunchReassembler.FragmentKey(2, 0), result.SkipSet);
        }

        /// <summary>
        /// Verify that two independent chains on different channels are both reassembled.
        /// </summary>
        [Fact]
        public void Reassemble_MultipleChannels()
        {
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 0, dataBits: 8),
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 1, dataBits: 16),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: true, channel: 0, dataBits: 8),
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: true, channel: 1, dataBits: 8),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[] { new byte[64], new byte[64] };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Equal(2, result.Bunches.Count);

            // Find each channel's reassembled bunch
            var ch0 = result.Bunches.First(b => b.Header.Channel == 0);
            var ch1 = result.Bunches.First(b => b.Header.Channel == 1);

            Assert.Equal(16, ch0.TotalBits);  // 8 + 8
            Assert.Equal(24, ch1.TotalBits);  // 16 + 8
        }

        /// <summary>
        /// Verify that payload bits are concatenated LSB-first across fragments.
        /// Uses non-zero data in the raw buffers to verify bit extraction.
        /// </summary>
        [Fact]
        public void Reassemble_BitConcatenationCorrect()
        {
            // Fragment 1: 8 bits of data at DataStartBit=0, all 1s
            byte[] buf0 = { 0xFF };  // 8 bits set
            var bunch0 = MakeBunch(isPartial: true, partialInitial: true, partialFinal: false,
                channel: 0, dataBits: 8, dataStartBit: 0);

            // Fragment 2: 8 bits of data at DataStartBit=0, 0b10101010
            byte[] buf1 = { 0xAA };  // bits 0,2,4,6 set
            var bunch1 = MakeBunch(isPartial: true, partialInitial: false, partialFinal: true,
                channel: 0, dataBits: 8, dataStartBit: 0);

            var packets = new[]
            {
                MakePacket(new[] { bunch0 }),
                MakePacket(new[] { bunch1 }),
            };
            var buffers = new ReadOnlyMemory<byte>[] { buf0, buf1 };

            var result = BunchReassembler.Reassemble(packets, buffers);

            Assert.Single(result.Bunches);
            Assert.Equal(16, result.Bunches[0].TotalBits);

            // First 8 bits should be 0xFF (all 1s from fragment 1)
            // Next 8 bits should be 0xAA (from fragment 2)
            Assert.Equal(0xFF, result.Bunches[0].Data[0]);
            Assert.Equal(0xAA, result.Bunches[0].Data[1]);
        }

        /// <summary>
        /// Real-fixture chain from captured_pkt22_actoropen.meta.txt:
        ///   channel 3 (PC channel actor)
        ///   bunch[0]: PARTIAL_INIT  (open=1) 3545 bits = 444 bytes
        ///   bunch[1]: PARTIAL_FINAL         1314 bits = 165 bytes
        ///   combined = 4859 bits = 609 bytes
        ///
        /// The raw buffers are the captured bunch payloads
        /// (captured_pkt22_b0_init.bin / captured_pkt22_b1_final.bin), whose byte
        /// sizes exactly match the documented fragment sizes. The partial flags and
        /// bit counts come from the metadata, not synthesis.
        /// </summary>
        [Fact]
        public void Reassemble_Pkt22RealChain()
        {
            byte[] b0 = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pkt22_b0_init.bin"));
            byte[] b1 = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pkt22_b1_final.bin"));

            // Channel 3, per metadata.
            var packets = new[]
            {
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: true, partialFinal: false, channel: 3, dataBits: 3545, dataStartBit: 0),
                }),
                MakePacket(new[]
                {
                    MakeBunch(isPartial: true, partialInitial: false, partialFinal: true, channel: 3, dataBits: 1314, dataStartBit: 0),
                }),
            };
            var buffers = new ReadOnlyMemory<byte>[] { b0, b1 };

            var result = BunchReassembler.Reassemble(packets, buffers);

            // Exactly one chain reassembled on channel 3 with the documented total.
            var b = Assert.Single(result.Bunches);
            Assert.Equal(3u, b.Header.Channel);
            Assert.Equal(4859, b.TotalBits);           // 3545 + 1314
            Assert.Equal(608, b.Data.Length);          // ceil(4859/8)

            // Skip set covers both fragments.
            Assert.Contains(new BunchReassembler.FragmentKey(0, 0), result.SkipSet);
            Assert.Contains(new BunchReassembler.FragmentKey(1, 0), result.SkipSet);

            // Bit concatenation against the real fragment bytes: fragment 0 supplies
            // the first 3545 bits (DataStartBit 0), so data[0..442] equals b0[0..442].
            for (int i = 0; i < 443; i++)
                Assert.Equal(b0[i], result.Bunches[0].Data[i]);
            Assert.Equal(0xFF & b0[0], result.Bunches[0].Data[0]);
        }

        // ─── Helpers ───

        private static ParsedBunch MakeBunch(
            bool isPartial, bool partialInitial, bool partialFinal,
            uint channel, uint dataBits, int dataStartBit = 0)
        {
            return new ParsedBunch
            {
                IsPartial = isPartial,
                PartialInitial = partialInitial,
                PartialFinal = partialFinal,
                Channel = channel,
                BunchDataBits = dataBits,
                DataStartBit = dataStartBit,
            };
        }

        private static ParsedPacket MakePacket(IEnumerable<ParsedBunch> bunches)
        {
            return new ParsedPacket
            {
                Bunches = new List<ParsedBunch>(bunches),
            };
        }
    }
}
