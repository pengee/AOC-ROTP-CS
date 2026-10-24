// Tmp diagnostic (round 36c): the property-block header hunt. The genuine's ch114
// (the terrain/NPC channel) carries ORDINARY PROPERTY DELTAS (the s2-era decode: "the
// ordinary Guard NPC deltas") - their block headers = the PROPERTY-record block type,
// vs the ch19-986's 18-bit header = the RPC-CALL type (the r36b law, learned fatally).
// Extract a few mid-session ch114 non-open bunches + print their head bits for the
// comparison.
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpCh114HeaderHunt(ITestOutputHelper output)
    {
        [Fact]
        public void Dump_Ch114_Delta_Head_Bits()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            int shown = 0;
            for (int i = 600; i < replay!.Packets.Count && shown < 8; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel == 114 && !c.IsOpen && c.ContentBitCount > 100 && shown < 8)
                    {
                        var sb = new System.Text.StringBuilder();
                        for (int b = 0; b < Math.Min(40, c.ContentBitCount); b++)
                        {
                            sb.Append((pkt.Raw[(c.ContentStartBit + b) >> 3] >> ((c.ContentStartBit + b) & 7) & 1));
                        }
                        output.WriteLine($"pkt#{i} ch114 seq={c.ChSeq} bits={c.ContentBitCount} head: {sb}");
                        byte[] bytes = new byte[(c.ContentBitCount + 7) / 8];
                        for (int b = 0; b < c.ContentBitCount; b++)
                        {
                            if ((pkt.Raw[(c.ContentStartBit + b) >> 3] >> ((c.ContentStartBit + b) & 7) & 1) != 0)
                            {
                                bytes[b >> 3] |= (byte)(1 << (b & 7));
                            }
                        }
                        string path = Path.Combine(DebugOut(), $"ch114_delta_{c.ChSeq}.bin");
                        File.WriteAllBytes(path, bytes);
                        shown++;
                    }
                }
            }
            Assert.True(shown > 0, "no ch114 delta bunches found");
        }

        private static string DebugOut()
        {
            string? d = Directory.GetCurrentDirectory();
            while (d is not null && !File.Exists(Path.Combine(d, "AOC-ROTP-CS.sln")))
            {
                d = Directory.GetParent(d)?.FullName;
            }
            d = Path.Combine(d ?? ".", "Debugging", "output");
            Directory.CreateDirectory(d);
            return d;
        }
    }
}
