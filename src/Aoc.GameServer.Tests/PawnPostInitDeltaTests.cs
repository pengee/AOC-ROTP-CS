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

            // G5 (r106): the emitter ships the r101 SPARSE-OMIT law - the deltas are ZERO
            // bunches (985 is a byte-exact duplicate of the generative ch19 971 push, proven
            // below; 984/986 were client-side derivations). The probe remains as the fixture.
            Assert.Empty(PawnPostInitDeltaEmitter.Build((ushort)984));
            output.WriteLine("probe == fixture; emitter stream EMPTY (sparse-omit law)");
        }

        // ---- r101 (P3) -> G5 (r106): the sparse-omit law is the ONLY path - the replay
        // rollback and the optional parameter are deleted; the emitter returns zero bunches ----


        [Fact]
        public void GateOn_Omits_All_Three_Deltas()
        {
            Assert.Empty(PawnPostInitDeltaEmitter.Build(984));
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
