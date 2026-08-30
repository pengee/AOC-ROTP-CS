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
    /// Decodes the RAW ch3/seq=992 chunk (not the reassembled region) by sliding the property-stream
    /// start offset, replicating ReplayPcPawnHandleConfirm's proven path. Prints the FULL property
    /// stream at every start offset that yields handle==90, so the exact prefix + trailer + terminator
    /// structure of the possession bunch is pinned. Output -> Debugging/output/pc_possession_raw.txt
    /// </summary>
    public sealed class PcPossessionRawDecode
    {
        private readonly ITestOutputHelper _output;
        public PcPossessionRawDecode(ITestOutputHelper output) => _output = output;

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
        public void DecodeRaw()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // Find the raw chunk: Channel==3, ChSeq==992. Capture its content bits.
            int foundPkt = -1, foundStart = -1, foundBits = -1;
            byte[]? chunkRaw = null;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                int pktBufBits = rpkt.Raw.Length * 8;
                try
                {
                    foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                    {
                        if (c.Channel != 3 || c.ChSeq != 992) continue;
                        foundPkt = rpkt.OriginalSeq;
                        foundStart = c.ContentStartBit;
                        foundBits = c.ContentBitCount;
                        chunkRaw = rpkt.Raw.ToArray();
                    }
                }
                catch { /* skip */ }
            }

            var sb = new StringBuilder();
            sb.AppendLine($"raw chunk: pkt={foundPkt} start={foundStart} bits={foundBits} found={chunkRaw is not null}");
            if (chunkRaw is null) { File.WriteAllText(Path.Combine(OutDir, "pc_possession_raw.txt"), sb.ToString()); return; }

            int chunkBufBits = chunkRaw.Length * 8;
            int contentStart = foundStart;
            int contentBits = foundBits;
            int contentEnd = contentStart + contentBits;

            // Slide the property-stream start offset within the chunk content.
            for (int off = 0; off <= contentBits; off++)
            {
                int pos = contentStart + off;
                if (pos + 11 + 16 + 129 > chunkBufBits) continue;
                try
                {
                    var r = new Ue5BitReader(chunkRaw, chunkBufBits);
                    r.Position = pos;
                    r.SetBunchEnd(contentEnd);
                    var props = ActorRootReader.DecodeProperties(ref r, 2048, contentEnd);
                    if (props.Count == 0) continue;
                    var p0 = props[0];
                    if (p0.Handle != 90) continue; // only report streams that begin with the possession handle
                    int after = r.Position;
                    int rem = contentEnd - after;
                    var line = new StringBuilder();
                    line.AppendLine($"--- start_off={off} (abs bit {pos}) ---");
                    line.AppendLine($"    props={props.Count} afterBits={after} remainingBits={rem}");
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
                        line.AppendLine($"    handle={p.Handle} payloadBits={p.PayloadBits} {valDesc}");
                    }
                    // terminator probe
                    if (rem >= 1)
                    {
                        var tr = new Ue5BitReader(chunkRaw, chunkBufBits);
                        tr.Position = after; tr.SetBunchEnd(contentEnd);
                        uint term = tr.ReadSerializeIntFull(2048);
                        line.AppendLine($"    terminatorAfter={term} (>=2048? {term >= 2048})");
                    }
                    sb.Append(line);
                }
                catch { /* skip misaligned */ }
            }

            File.WriteAllText(Path.Combine(OutDir, "pc_possession_raw.txt"), sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
