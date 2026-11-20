// ROUND 29 (2026-10-21d) + ROUND 33 (2026-10-22c): the pawn post-init stream tests. The
// probe must match the fixture's ch19 chSeq 983/984/985/986 extraction (first occurrences
// after packet 600) and Build must emit four plain reliable ch19 bunches that parse back
// and re-concatenate bit-exact. The 983 = the player's stat/held-item configuration (the
// r33 addition); 984-986 = the original deltas.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class PawnPostInitDeltaTests(ITestOutputHelper output)
    {
        [Fact]
        public void Probe_Matches_The_Fixture_And_Build_Round_Trips()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // The first occurrence per chSeq after packet 600 (the join bound; the
            // retransmissions land later).
            var found = new Dictionary<int, (int Bits, byte[] Src, int Start)>();
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                if (i <= 600) { continue; }
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel == 19 && c.ChSeq is >= 984 and <= 986 && !found.ContainsKey(c.ChSeq))
                    {
                        found[c.ChSeq] = (c.ContentBitCount, pkt.Raw, c.ContentStartBit);
                    }
                }
            }
            Assert.Equal(3, found.Count);
            Assert.Equal(67, found[984].Bits);
            Assert.Equal(5150, found[985].Bits);
            Assert.Equal(1508, found[986].Bits);

            // The probe's merged stream = the four bunches' bits concatenated in send order.
            byte[] expected = new byte[(PawnPostInitDeltaProbe.TotalBits + 7) / 8];
            int wpos = 0;
            foreach (int seq in new[] { 984, 985, 986 })
            {
                (int bits, byte[] src, int start) = found[seq];
                for (int i = 0; i < bits; i++)
                {
                    if ((src[(start + i) >> 3] >> ((start + i) & 7) & 1) != 0)
                    {
                        expected[(wpos + i) >> 3] |= (byte)(1 << ((wpos + i) & 7));
                    }
                }
                wpos += bits;
            }
            Assert.Equal(PawnPostInitDeltaProbe.TotalBits, wpos);
            Assert.Equal(expected, PawnPostInitDeltaProbe.Content);

            // Build: four plain reliable bunches on ch19; headers parse back; the
            // fragments re-concatenate bit-exact to the probe.
            const ushort baseSeq = 984;
            List<byte[]> bunches = PawnPostInitDeltaEmitter.Build(baseSeq);
            Assert.Equal(3, bunches.Count);

            byte[] merged = new byte[(PawnPostInitDeltaProbe.TotalBits + 7) / 8];
            int mpos = 0;
            for (int i = 0; i < PawnPostInitDeltaProbe.Bits.Length; i++)
            {
                Ue5BitReader r = new(bunches[i], bunches[i].Length * 8);
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunches[i].Length * 8, enforceChannelCap: false);
                Assert.NotNull(b);
                Assert.Equal(19u, b!.Channel);
                Assert.True(b.IsReliable);
                Assert.False(b.IsPartial);
                Assert.False(b.IsOpen);
                Assert.Equal((uint)((baseSeq + i) & 0x3FF), b.CheckSequence);
                Assert.Equal((uint)PawnPostInitDeltaProbe.Bits[i], b.BunchDataBits);
                int dataStart = (int)b.DataStartBit;
                for (int q = 0; q < PawnPostInitDeltaProbe.Bits[i]; q++)
                {
                    if ((bunches[i][(dataStart + q) >> 3] >> ((dataStart + q) & 7) & 1) != 0)
                    {
                        merged[(mpos + q) >> 3] |= (byte)(1 << ((mpos + q) & 7));
                    }
                }
                mpos += PawnPostInitDeltaProbe.Bits[i];
            }
            Assert.Equal(PawnPostInitDeltaProbe.TotalBits, mpos);
            Assert.Equal(PawnPostInitDeltaProbe.Content, merged);
            output.WriteLine($"{bunches.Count} bunches OK, {mpos} bits round-trip bit-exact");
        }

        // ---- r101 (P3): the sparse-omit twin (flipped default-ON at r101b; the emitter's
        // optional parameter stays false = explicit rollback path, the SEQUENCER supplies true) ----

        [Fact]
        public void GateOff_ByteIdentical_To_Replay_Path()
        {
            List<byte[]> legacy = PawnPostInitDeltaEmitter.Build(984);
            List<byte[]> twinOff = PawnPostInitDeltaEmitter.Build(984, generative: false);
            Assert.Equal(3, legacy.Count);
            Assert.Equal(legacy.Count, twinOff.Count);
            for (int i = 0; i < legacy.Count; i++)
            {
                Assert.Equal(legacy[i], twinOff[i]);
            }
        }

        [Fact]
        public void GateOn_Omits_All_Three_Deltas()
        {
            Assert.Empty(PawnPostInitDeltaEmitter.Build(984, generative: true));
        }

        [Fact]
        public void Delta985_Is_A_ByteExact_Duplicate_Of_TailFragment_971()
        {
            // The r101 omission proof for 985: the captured 5,150-bit delta equals the ch19
            // tail's 971 fragment (which ships GENERATIVE since r85) byte-for-byte, so the
            // client receives this exact payload already - the replayed 985 is redundant.
            var tail971 = AppearanceChainTailProbe.Fragments.Single(f => f.ChSeq == 971);
            Assert.Equal(5150, tail971.ContentBits);

            byte[] slice = new byte[(5150 + 7) / 8];
            int bitOffset = PawnPostInitDeltaProbe.Bits[0];   // 985 starts after the 67b of 984
            for (int q = 0; q < 5150; q++)
            {
                if ((PawnPostInitDeltaProbe.Content[(bitOffset + q) >> 3] >> ((bitOffset + q) & 7) & 1) != 0)
                {
                    slice[q >> 3] |= (byte)(1 << (q & 7));
                }
            }
            Assert.Equal(tail971.Content, slice);
        }
    }
}
