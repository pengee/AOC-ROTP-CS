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
    /// Decodes the raw ch3/seq=992 possession chunk from OFFSET 0 (no filter) to see every property and
    /// how the stream is bounded (terminator vs bunch-end). Also tries maxHandle candidates 1024/2048 to
    /// see if handle=90 is the only property or if a structural header precedes it.
    /// Output -> Debugging/output/pc_possession_full.txt
    /// </summary>
    public sealed class PcPossessionFullDecode
    {
        private readonly ITestOutputHelper _output;
        public PcPossessionFullDecode(ITestOutputHelper output) => _output = output;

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
        public void DecodeFull()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            int foundStart = -1, foundBits = -1;
            byte[]? chunkRaw = null;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                try
                {
                    foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                    {
                        if (c.Channel != 3 || c.ChSeq != 992) continue;
                        foundStart = c.ContentStartBit; foundBits = c.ContentBitCount;
                        chunkRaw = rpkt.Raw.ToArray();
                    }
                }
                catch { }
            }

            var sb = new StringBuilder();
            if (chunkRaw is null) { File.WriteAllText(Path.Combine(OutDir, "pc_possession_full.txt"), "not found"); return; }
            int end = foundStart + foundBits;

            foreach (int mh in new[] { 1024, 2048 })
            {
                sb.AppendLine($"=== maxHandle={mh} ===");
                var r = new Ue5BitReader(chunkRaw, chunkRaw.Length * 8);
                r.Position = foundStart;
                r.SetBunchEnd(end);
                var props = ActorRootReader.DecodeProperties(ref r, mh, end);
                sb.AppendLine($"props={props.Count} afterBits={r.Position} remaining={end - r.Position}");
                foreach (var p in props)
                {
                    string valDesc = "?";
                    if (p.RawValue.Length >= 16)
                    {
                        var gr = new Ue5BitReader(p.RawValue, p.RawValue.Length * 8);
                        int eb = gr.ReadBit();
                        var g = IntrepidNetGuid.Read(ref gr);
                        valDesc = $"export={eb} guid=0x{g.ObjectId:X16}/s{g.ServerId}/r{g.Randomizer}";
                    }
                    sb.AppendLine($"  handle={p.Handle} payloadBits={p.PayloadBits} {valDesc}");
                }
                // Raw dump of bits consumed vs remaining
                sb.AppendLine($"  consumedBits={r.Position - foundStart} trailerBits={end - r.Position}");
            }

            File.WriteAllText(Path.Combine(OutDir, "pc_possession_full.txt"), sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
