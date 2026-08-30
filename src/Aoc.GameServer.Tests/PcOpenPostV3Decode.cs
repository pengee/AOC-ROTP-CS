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
    /// F1 decisive decode: parse the PC ACTOR-OPEN bunch end-to-end (SNA -> V3 content blocks
    /// -> post-V3 property stream) and decode the post-V3 property stream across maxHandle 40..56
    /// to find the Pawn(14/15)/PlayerState NetGUID handle(s).
    /// Output -> Debugging/output/pc_open_postv3.txt
    /// </summary>
    public sealed class PcOpenPostV3Decode
    {
        private readonly ITestOutputHelper _output;
        public PcOpenPostV3Decode(ITestOutputHelper output) => _output = output;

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
        public void DecodePcOpenPostV3()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            byte[]? pcContent = null;
            int pcContentBits = 0;
            var reasm = new PartialReassembler(region =>
            {
                if (region.ContentBits < 192) return;
                try
                {
                    var r = new Ue5BitReader(region.Content, region.ContentBits);
                    r.SetBunchEnd(region.ContentBits);
                    var actor = IntrepidNetGuid.Read(ref r);
                    var arch = IntrepidNetGuid.Read(ref r);
                    if (arch.ObjectId == PcArchetype)
                    {
                        pcContent = region.Content;
                        pcContentBits = region.ContentBits;
                    }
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

            var sb = new StringBuilder();
            if (pcContent == null) { sb.AppendLine("PC OPEN NOT FOUND"); File.WriteAllText(Path.Combine(OutDir, "pc_open_postv3.txt"), sb.ToString()); _output.WriteLine(sb.ToString()); return; }

            var r = new Ue5BitReader(pcContent, pcContentBits);
            r.SetBunchEnd(pcContentBits);
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
            sb.AppendLine($"SNA: actor={sna.Actor.ObjectId:X16} archetype={sna.Archetype.ObjectId:X16} level={sna.Level.ObjectId:X16}");
            sb.AppendLine($"post-SNA position = bit {r.Position} of {pcContentBits}");

            int v3Start = r.Position;
            var blocks = V3BlockDump.WalkContentBlocks(pcContent, v3Start, pcContentBits - v3Start, 0, 0, 3);
            int postV3 = v3Start;
            foreach (var b in blocks)
            {
                sb.AppendLine($"  V3 block: type={b.Type} start={b.StartBit} consumed={b.ConsumedBits} payloadBits={b.PayloadBits}");
                int end = b.StartBit + b.ConsumedBits;
                if (end > postV3) postV3 = end;
            }
            sb.AppendLine($"post-V3 property-stream start = bit {postV3} of {pcContentBits} (remaining {pcContentBits - postV3} bits)");

            // decode the post-V3 property stream across candidate maxHandles
            for (int mh = 40; mh <= 56; mh++)
            {
                var pr = new Ue5BitReader(pcContent, pcContentBits);
                pr.Position = postV3;
                pr.SetBunchEnd(pcContentBits);
                var props = ActorRootReader.DecodeProperties(ref pr, mh, pcContentBits);
                int consumed = pr.Position;
                bool clean = consumed == pcContentBits;
                if (!props.Any()) continue;
                bool ok = props.All(p => p.Handle < mh);
                bool hasNetGuid = props.Any(p => p.PayloadBits is >= 120 and <= 140);
                sb.AppendLine($"  maxHandle={mh} clean={clean} okHandles={ok} hasNetGuid={hasNetGuid}: " +
                    string.Join(" ", props.Select(p => $"h{p.Handle}/{p.PayloadBits}b")));
            }

            string file = Path.Combine(OutDir, "pc_open_postv3.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine($"-> {file}");
            Assert.True(true);
        }
    }
}
