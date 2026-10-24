// Tmp diagnostic (round 24): the post-init inventory. The fixture's ch19 = THE PAWN's
// own channel (PlayerPawn_C, guid 10341538; the fixture's ch4/5 are world NPCs), and our
// ch19 replay covers only the open window (region 955) + the 959-983 tail - everything
// the genuine pawn channel sent AFTER chSeq 983 is unreplayed, and that ongoing
// replication is the prime suspect for the missing class/abilities (the 2026-10-20 live
// run: world + pawn render, the ability system never initializes - zero LogAoC_Ability
// lines, the action bar absent). This walk inventories the fixture's ch19 bunches
// beyond chSeq 983 and ch3's post-init RPC traffic: per-bunch chSeq/bits/flags + packet
// indices, so the next round can extract + decode the ability-data candidates.
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpPostInitInventory(ITestOutputHelper output)
    {
        [Fact]
        public void Inventory_Ch19_Beyond_983_And_Ch3_PostInit()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var ch19 = new List<(int Pkt, int ChSeq, int Bits, bool Open, bool Partial, bool PInit, bool PFinal)>();
            var ch3 = new List<(int Pkt, int ChSeq, int Bits, bool Open, bool Partial, bool PInit, bool PFinal)>();
            int[] chHist = new int[64];

            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel < 64) { chHist[c.Channel]++; }
                    if (c.Channel == 19 && c.ChSeq > 983)
                    {
                        ch19.Add((i, c.ChSeq, c.ContentBitCount, c.IsOpen, c.IsPartial, c.PartialInitial, c.PartialFinal));
                    }
                    else if (c.Channel == 3 && i > 118)
                    {
                        ch3.Add((i, c.ChSeq, c.ContentBitCount, c.IsOpen, c.IsPartial, c.PartialInitial, c.PartialFinal));
                    }
                }
            }

            output.WriteLine($"ch19 bunches with ChSeq > 983: {ch19.Count} (chSeq {ch19.First().ChSeq}..{ch19.Last().ChSeq}), " +
                             $"total {ch19.Sum(r => r.Bits)} bits over packets {ch19.First().Pkt}..{ch19.Last().Pkt}");
            foreach (var r in ch19.Take(60))
            {
                output.WriteLine($"  ch19 seq={r.ChSeq} pkt#{r.Pkt} bits={r.Bits} open={r.Open} partial={r.Partial} pInit={r.PInit} pFinal={r.PFinal}");
            }
            if (ch19.Count > 60) { output.WriteLine($"  ... {ch19.Count - 60} more"); }

            // The size histogram: the ability/class initial state would be a LARGE delta.
            var sizeBuckets = ch19.GroupBy(r => r.Bits switch
            {
                < 64 => "<64b",
                < 256 => "64-255b",
                < 1024 => "256-1Kb",
                < 4096 => "1-4Kb",
                < 16384 => "4-16Kb",
                _ => ">=16Kb",
            }).OrderBy(g => g.First().Bits);
            foreach (var g in sizeBuckets)
            {
                output.WriteLine($"  size {g.Key}: {g.Count()} bunches, e.g. seq={g.OrderBy(r => r.ChSeq).First().ChSeq} ({g.Max(r => r.Bits)}b max)");
            }

            output.WriteLine(string.Empty);
            output.WriteLine($"ch3 bunches after packet 118 (post-join): {ch3.Count}, " +
                             $"total {ch3.Sum(r => r.Bits)} bits");
            foreach (var r in ch3.Take(40))
            {
                output.WriteLine($"  ch3 seq={r.ChSeq} pkt#{r.Pkt} bits={r.Bits} open={r.Open} partial={r.Partial} pInit={r.PInit} pFinal={r.PFinal}");
            }
            if (ch3.Count > 40) { output.WriteLine($"  ... {ch3.Count - 40} more"); }

            output.WriteLine(string.Empty);
            output.WriteLine("per-channel bunch counts (top 24): " +
                string.Join(", ", Enumerable.Range(0, 64).Where(i => chHist[i] > 0)
                    .OrderByDescending(i => chHist[i]).Take(24).Select(i => $"ch{i}={chHist[i]}")));
        }
    }
}
