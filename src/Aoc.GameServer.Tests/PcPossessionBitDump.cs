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
    /// Bit-level dump of the raw ch3/seq=992 possession chunk to understand the 17-bit prefix and the
    /// trailer around the [handle=90][129-bit value] property. Dumps: prefix bits, the handle/SIP/export/
    /// GUID fields, and attempts to decode the trailer as a continuation property stream (terminator?).
    /// Output -> Debugging/output/pc_possession_bitdump.txt
    /// </summary>
    public sealed class PcPossessionBitDump
    {
        private readonly ITestOutputHelper _output;
        public PcPossessionBitDump(ITestOutputHelper output) => _output = output;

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

        private static string Bits(byte[] buf, int from, int to)
        {
            var sb = new StringBuilder();
            for (int i = from; i < to; i++)
            {
                int bit = (buf[i >> 3] >> (i & 7)) & 1;
                sb.Append(bit);
                if ((i & 7) == 7) sb.Append(' ');
            }
            return sb.ToString();
        }

        [Fact]
        public void Dump()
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
            if (chunkRaw is null) { File.WriteAllText(Path.Combine(OutDir, "pc_possession_bitdump.txt"), "not found"); return; }
            int end = foundStart + foundBits;
            sb.AppendLine($"chunk start={foundStart} bits={foundBits} end={end}");
            sb.AppendLine($"PREFIX [0..17): {Bits(chunkRaw, foundStart, foundStart + 17)}");
            sb.AppendLine($"HANDLE [17..28): {Bits(chunkRaw, foundStart + 17, foundStart + 28)}");
            // SIP(129) is 16 bits
            sb.AppendLine($"SIP    [28..44): {Bits(chunkRaw, foundStart + 28, foundStart + 44)}");
            sb.AppendLine($"EXPORT [44):     {Bits(chunkRaw, foundStart + 44, foundStart + 45)}");
            sb.AppendLine($"GUID   [45..173):{Bits(chunkRaw, foundStart + 45, foundStart + 173)}");
            sb.AppendLine($"TRAILER[173..268):{Bits(chunkRaw, foundStart + 173, end)}");

            // Try to decode the trailer as a property stream (terminator / extra props).
            var r = new Ue5BitReader(chunkRaw, chunkRaw.Length * 8);
            r.Position = foundStart + 173;
            r.SetBunchEnd(end);
            try
            {
                var props = ActorRootReader.DecodeProperties(ref r, 2048, end);
                sb.AppendLine($"TRAILER decode: props={props.Count} after={r.Position}");
                foreach (var p in props)
                    sb.AppendLine($"   h={p.Handle} pay={p.PayloadBits}");
                if (props.Count == 0)
                {
                    // read raw handle bits
                    var t = new Ue5BitReader(chunkRaw, chunkRaw.Length * 8);
                    t.Position = foundStart + 173; t.SetBunchEnd(end);
                    uint h = t.ReadSerializeIntFull(2048);
                    ulong? sip = t.ReadSip();
                    sb.AppendLine($"   trailer-first-handle={h} nextSip={sip}");
                }
            }
            catch (Exception ex) { sb.AppendLine($"TRAILER decode exception: {ex.Message}"); }

            File.WriteAllText(Path.Combine(OutDir, "pc_possession_bitdump.txt"), sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
