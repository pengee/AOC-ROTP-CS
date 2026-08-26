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
    /// Focused probe of the channel-0 control bunch that carries a pawn GUID at pkt=27
    /// (bitOffset 1283). Goal: characterize the wire structure around that GUID — is it a
    /// property stream (handle+SIP+128 value), an NMT control message, or an export? — so we
    /// can tell whether PC→Pawn possession uses a bare-128 property ref, a compact NetGUID,
    /// or was established before the capture window.
    /// Output -> Debugging/output/pc_ch0_probe.txt
    /// </summary>
    public sealed class ReplayPcCh0Probe
    {
        private readonly ITestOutputHelper _output;
        public ReplayPcCh0Probe(ITestOutputHelper output) => _output = output;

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
        public void ProbeCh0Pkt27()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            int targetPkt = 27;
            int targetCh = 0;
            var sb = new StringBuilder();

            int pktIdx = 0;
            foreach (var rpkt in replay!.Packets)
            {
                pktIdx++;
                if (pktIdx != targetPkt) continue;
                if (rpkt.BunchBits == 0) continue;
                int bufBits = rpkt.Raw.Length * 8;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Channel != targetCh) continue;
                    sb.AppendLine($"chunk ch={chunk.Channel} kind={chunk.Kind} " +
                        $"start={chunk.ContentStartBit} bits={chunk.ContentBitCount} end={chunk.ContentStartBit + chunk.ContentBitCount}");
                    int end = chunk.ContentStartBit + chunk.ContentBitCount;
                    if (end > bufBits) end = bufBits;

                    // Hex dump of the chunk's raw bytes (bit-aligned region).
                    int byteStart = chunk.ContentStartBit / 8;
                    int byteLen = (chunk.ContentBitCount + 7) / 8 + 1;
                    byteLen = System.Math.Min(byteLen, rpkt.Raw.Length - byteStart);
                    sb.AppendLine("raw (first 64 bytes): " +
                        Convert.ToHexString(rpkt.Raw, byteStart, System.Math.Min(64, byteLen)).ToLowerInvariant());

                    // Find the pawn-guid bitOffset via sliding window on this chunk.
                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    int guidOff = -1;
                    for (int off = 0; off + 128 <= chunk.ContentBitCount; off++)
                    {
                        rr.Position = chunk.ContentStartBit + off;
                        var g = IntrepidNetGuid.Read(ref rr);
                        if (g.ObjectId == 0x000000000009262A) { guidOff = off; break; }
                    }
                    sb.AppendLine($"pawn-guid (0x9262A) bitOffset within chunk = {guidOff}");

                    // Decode property stream from several pre-offsets relative to the guid, and also
                    // from the chunk start. Print handles + payloadBits + value hex.
                    int[] tries = { 0, 4, 8, 12, 16, 20, 24, 28, 32, guidOff };
                    foreach (int pre in tries)
                    {
                        int s = (guidOff >= 0 ? chunk.ContentStartBit + guidOff : chunk.ContentStartBit) - pre;
                        if (s < chunk.ContentStartBit) continue;
                        if (s < 0) continue;
                        try
                        {
                            var dr = new Ue5BitReader(rpkt.Raw, bufBits);
                            dr.Position = s;
                            dr.SetBunchEnd(end);
                            var props = ActorRootReader.DecodeProperties(ref dr, 2048, end);
                            if (props.Count == 0) continue;
                            sb.AppendLine($"-- pre={pre} startBit={s}: {props.Count} props --");
                            int shown = 0;
                            foreach (var p in props)
                            {
                                if (shown++ >= 24) { sb.AppendLine("   ...truncated"); break; }
                                string hex = p.RawValue.Length <= 16
                                    ? Convert.ToHexString(p.RawValue).ToLowerInvariant()
                                    : Convert.ToHexString(p.RawValue, 0, 16).ToLowerInvariant() + "...";
                                sb.AppendLine($"   h{p.Handle} bits={p.PayloadBits} {hex}");
                            }
                        }
                        catch (System.Exception ex)
                        {
                            sb.AppendLine($"-- pre={pre}: decode error {ex.GetType().Name}: {ex.Message}");
                        }
                    }
                }
            }

            string file = Path.Combine(OutDir, "pc_ch0_probe.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
