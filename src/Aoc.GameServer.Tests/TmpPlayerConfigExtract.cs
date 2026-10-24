// Tmp diagnostic (round 33): extract the genuine's PLAYER-CONFIGURATION bunches - the
// fully-configured player's data we never replay (the r32 finding: Quick Wit blocked
// client-side by the missing resource/stat state):
//   ch19 seq=983  - the pawn's stats (StatInt32InstRep changed=11, StatFloatArrayInstRep
//                   changed=1) + the 23-entry held-item map - THE BUNCH RIGHT BEFORE the
//                   984/985/986 deltas we already send
//   ch4  seq=955  - the ch4 pawn's stats (9 StatInt32 + 1 StatFloatArray + EffectInst cnt=22)
//   ch5  seq=955  - the second stats set (9 StatInt32 + 1 StatFloatArray)
//   ch3  seq=996  - the 22-entry FDesignDataObjectId map + THE PURCHASED SKILL RANKS (6)
//   ch3  seq=964  - the quest/narrative + the 32-entry objective markers
// Dump each to Debugging/output + print the framing so the emitter wiring follows.
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpPlayerConfigExtract(ITestOutputHelper output)
    {
        [Fact]
        public void Extract_The_Player_Configuration_Bunches()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // (channel, chSeq) -> the first occurrence = the original send.
            var wanted = new HashSet<(int Ch, int Seq)> { (19, 983), (4, 955), (5, 955), (3, 996), (3, 964) };
            var found = new Dictionary<(int Ch, int Seq), (int Pkt, int Start, int Bits, byte[] Bytes)>();
            var FoundChunks = new Dictionary<(int Ch, int Seq), BunchChunk>();
            for (int i = 0; i < replay!.Packets.Count && found.Count < wanted.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    var key = (c.Channel, c.ChSeq);
                    if (wanted.Contains(key) && !found.ContainsKey(key))
                    {
                        byte[] bytes = new byte[(c.ContentBitCount + 7) / 8];
                        for (int b = 0; b < c.ContentBitCount; b++)
                        {
                            if ((pkt.Raw[(c.ContentStartBit + b) >> 3] >> ((c.ContentStartBit + b) & 7) & 1) != 0)
                            {
                                bytes[b >> 3] |= (byte)(1 << (b & 7));
                            }
                        }
                        found[key] = (i, c.ContentStartBit, c.ContentBitCount, bytes);
                        FoundChunks[key] = c;
                    }
                }
            }
            Assert.Equal(wanted.Count, found.Count);

            foreach (((int ch, int seq), (int pkt, int start, int bits, byte[] bytes)) in found.OrderBy(k => k.Key.Ch).ThenBy(k => k.Key.Seq))
            {
                output.WriteLine(string.Empty);
                output.WriteLine($"== ch{ch} seq={seq} @pkt#{pkt} start={start} contentBits={bits} ({bits + 7 >> 3}B) ==");
                // print the ORIGINAL header flags for the framing-faithful replay
                {
                    var ch2 = FoundChunks[(ch, seq)];
                    output.WriteLine($"   flags: reliable={ch2.IsReliable} open={ch2.IsOpen} close={ch2.IsClose} partial={ch2.IsPartial} pInit={ch2.PartialInitial} pFinal={ch2.PartialFinal} hasExports={ch2.HasExports} mustMap={ch2.HasMustMap} kind={ch2.Kind} chName={ch2.ChannelName ?? "?"}");
                }
                foreach (BunchChunk cc in BunchFramingWalker.FramePacket(replay!.Packets[pkt]))
                {
                    if (cc.Channel == ch && cc.ChSeq == seq)
                    {
                        output.WriteLine($"   framing: rel={cc.IsReliable} open={cc.IsOpen} close={cc.IsClose} partial={cc.IsPartial} pInit={cc.PartialInitial} pFinal={cc.PartialFinal} exports={cc.HasExports} mustMap={cc.HasMustMap} kind={cc.Kind} idx={cc.Index}");
                    }
                }
                string file = $"playerconfig_ch{ch}_seq{seq}.bin";
                string path = Path.Combine(DebugOut(), file);
                File.WriteAllBytes(path, bytes);
                output.WriteLine($"   dumped: {path}");
                // head bits for the shape check
                var sb = new System.Text.StringBuilder();
                for (int b = 0; b < Math.Min(64, bits); b++)
                {
                    sb.Append((bytes[b >> 3] >> (b & 7)) & 1);
                }
                output.WriteLine($"   head: {sb}");
                // the reliable-bunch flags via the standard header parse (informational)
                output.WriteLine($"   file: {Convert.ToHexString(bytes.AsSpan(0, Math.Min(24, bytes.Length)))}");
            }
        }

        [Fact]
        public void Dump_The_Window_Fragments_Around_The_Config_Bunches()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);
            for (int i = 0; i < 700 && i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c is { Channel: 3 or 4 or 5, IsPartial: true })
                    {
                        output.WriteLine($"pkt#{i} ch{c.Channel} seq={c.ChSeq} bits={c.ContentBitCount} reliable={c.IsReliable} open={c.IsOpen} pInit={c.PartialInitial} pFinal={c.PartialFinal} hasExports={c.HasExports} kind={c.Kind}");
                    }
                }
            }
        }

        [Fact]
        public void Extract_The_Two_Ch3_Config_Windows()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);
            // window A = seqs 960..964 (the quest/objectives); window B = 993..996 (the progression)
            var wanted = new HashSet<int> { 960, 961, 962, 963, 964, 993, 994, 995, 996 };
            var found = new Dictionary<int, BunchChunk>();
            var payloads = new Dictionary<int, byte[]>();
            for (int i = 0; i < 700 && found.Count < wanted.Count; i++)
            {
                ReplayPacket pkt = replay!.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel == 3 && wanted.Contains(c.ChSeq) && !found.ContainsKey(c.ChSeq))
                    {
                        byte[] bytes = new byte[(c.ContentBitCount + 7) / 8];
                        for (int b = 0; b < c.ContentBitCount; b++)
                        {
                            if ((pkt.Raw[(c.ContentStartBit + b) >> 3] >> ((c.ContentStartBit + b) & 7) & 1) != 0)
                            {
                                bytes[b >> 3] |= (byte)(1 << (b & 7));
                            }
                        }
                        found[c.ChSeq] = c;
                        payloads[c.ChSeq] = bytes;
                    }
                }
            }
            Assert.Equal(9, found.Count);
            foreach (int seq in wanted.OrderBy(x => x))
            {
                BunchChunk c = found[seq];
                string path = Path.Combine(DebugOut(), $"ch3window_{seq}.bin");
                File.WriteAllBytes(path, payloads[seq]);
                output.WriteLine($"seq={seq} bits={c.ContentBitCount} reliable={c.IsReliable} open={c.IsOpen} close={c.IsClose} partial={c.IsPartial} pInit={c.PartialInitial} pFinal={c.PartialFinal} hasExports={c.HasExports} -> {path} ({payloads[seq].Length}B)");
            }
        }

        private static string DebugOut()
        {
            // repo-root Debugging/output (the standing dump location)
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
