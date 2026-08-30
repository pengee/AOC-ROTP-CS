using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Deep-decode the early spawn-time ch3 bunches (pkt23/24/98) across maxHandle 40..56
    /// and print the FULL property list (handle + payloadBits) so we can see whether a
    /// ~129-bit NetGUID lands on handle 14 (PlayerState) or 15 (Pawn).
    /// Output -> Debugging/output/pc_deep_decode.txt
    /// </summary>
    public sealed class PcPossessionDeepDecode
    {
        private readonly ITestOutputHelper _output;
        public PcPossessionDeepDecode(ITestOutputHelper output) => _output = output;

        private const ulong PcArchetype = 0x309FD7F5912A3C33;

        private static string OutDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.GetTempPath();
            }
        }

        [Fact]
        public void DeepDecodeEarlyBunches()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            int pcChannel = 3;
            var reasm = new PartialReassembler(region =>
            {
                if (region.ContentBits < 192) return;
                try
                {
                    var r = new Ue5BitReader(region.Content, region.ContentBits);
                    r.SetBunchEnd(region.ContentBits);
                    IntrepidNetGuid.Read(ref r);
                    var arch = IntrepidNetGuid.Read(ref r);
                    if (arch.ObjectId == PcArchetype) pcChannel = region.Channel;
                }
                catch { }
            }, filterNonActorChannels: true);
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            // collect post-open ch3 small bunches < 480 bits with pkt index
            var bunches = new List<(int pkt, byte[] raw, int bits)>();
            int pktIdx = 0;
            foreach (var rpkt in replay.Packets)
            {
                pktIdx++;
                if (rpkt.BunchBits == 0) continue;
                int bufBits = rpkt.Raw.Length * 8;
                List<BunchChunk> chunks;
                try { chunks = BunchFramingWalker.FramePacket(rpkt).ToList(); }
                catch { continue; }
                foreach (var c in chunks)
                {
                    if (c.Channel != pcChannel || c.Kind == BunchType.ActorOpen) continue;
                    if (c.ContentBitCount > 480 || c.ContentBitCount < 4) continue;
                    int end = c.ContentStartBit + c.ContentBitCount;
                    if (end > bufBits) continue;
                    byte[] raw = new byte[(c.ContentBitCount + 7) / 8];
                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    rr.Position = c.ContentStartBit;
                    rr.SetBunchEnd(end);
                    for (int i = 0; i < c.ContentBitCount; i++)
                        if (rr.ReadBit() != 0) raw[i / 8] |= (byte)(1 << (i % 8));
                    bunches.Add((pktIdx, raw, c.ContentBitCount));
                }
            }

            var sb = new StringBuilder();
            // focus on earliest 12 bunches (spawn-time possession candidates)
            var early = bunches.Take(12).ToList();
            foreach (var b in early)
            {
                sb.AppendLine($"##### pkt={b.pkt} bits={b.bits} hex={Convert.ToHexString(b.raw).ToLowerInvariant()}");
                foreach (int mh in new[] { 40, 42, 44, 45, 46, 48, 50, 52, 56 })
                {
                    var pr = new Ue5BitReader(b.raw, b.bits);
                    pr.SetBunchEnd(b.bits);
                    var props = ActorRootReader.DecodeProperties(ref pr, mh, b.bits);
                    int consumed = pr.Position;
                    bool clean = consumed == b.bits;
                    bool ok = props.All(p => p.Handle < mh);
                    sb.AppendLine($"  maxHandle={mh} clean={clean} okHandles={ok}: " +
                        string.Join(" ", props.Select(p => $"h{p.Handle}/{p.PayloadBits}b")));
                }
            }

            string file = Path.Combine(OutDir, "pc_deep_decode.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine($"-> {file}");
            Assert.True(true);
        }
    }
}
