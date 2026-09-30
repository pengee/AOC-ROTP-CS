// P1.4 diagnostic (Grammar Completion plan) — field-by-field dump of the C# PacketParser's
// bunch-header parse for the spawn packet (pkt22), to reconcile the 51-bit first header
// against the grammar's 46-bit reconstruction and locate every field's bit position.
// Report → Debugging/output/replay_header_field_dump.txt. Never hard-fails.

using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class ReplayHeaderFieldDump(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Dump_Pkt22_Header_Fields()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();

            // PacketId↔fixture mapping for the client's ch3 gap (client: 958-959@14290,
            // 960-965@14339-14344, 966-991@14351-14356, 992-996@14364-14373).
            lines.Add("=== outer-seq map pkts 22..140 (non-keepalive, ch3-rel count) ===");
            for (int i = 22; i <= 140 && i < replay!.Packets.Count; i++)
            {
                ReplayPacket p = replay.Packets[i];
                if (p.BunchBits == 0) continue;
                ParsedOuterHeader o = PacketParser.ParseOuterHeader(p.Raw, PacketDirection.ServerToClient);
                int ch3rel = CountCh3Reliable(p, o);
                lines.Add($"pkt{i}: outerSeq={o.Sequence} bbits={p.BunchBits} ch3rel={ch3rel}");
            }

            foreach (int pktIdx in new[] { 22, 23, 24, 25, 26, 29, 30, 77 })
            {
              DumpPacket(replay!, pktIdx, lines);
              File.WriteAllBytes(ResolveRepoOutput($"replay_pkt{pktIdx}_raw.bin"), replay!.Packets[pktIdx].Raw);
            }
            string outPath = ResolveRepoOutput("replay_header_field_dump.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(60)) output.WriteLine(l);
            Assert.True(true);
        }

        private static int CountCh3Reliable(ReplayPacket pkt, ParsedOuterHeader outer)
        {
            int walkEnd = outer.TotalBits - 1; // client's bunch window end (P1.4q-3)
            Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
            int count = 0;
            while (r.Position < walkEnd)
            {
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, walkEnd, enforceChannelCap: false);
                if (b is null) break;
                if (b.Channel == 3 && b.IsReliable) count++;
                int next = b.DataStartBit + (int)b.BunchDataBits;
                if (next > walkEnd) break;
                r.Position = next;
            }
            return count;
        }

        private static void DumpPacket(ReplayData replay, int pktIdx, List<string> lines)
        {
            ReplayPacket pkt = replay.Packets[pktIdx];
            ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt.Raw, PacketDirection.ServerToClient);
            lines.Add($"pkt{pktIdx}: file bstart={pkt.BunchStartBit} bbits={pkt.BunchBits} hist={pkt.HistCount} hpi={pkt.HasPktInfo} hsf={pkt.HasSrvFrame} outer: ok={outer.Ok} totalBits={outer.TotalBits} streamStart={outer.BunchStreamStartBit} seq={outer.Sequence} ack={outer.AckSeq} histWords={outer.HistWordCount}");

            int walkEnd = outer.TotalBits - 1; // client's bunch window end (P1.4q-3)
            Ue5BitReader r = new Ue5BitReader(pkt.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
            for (int n = 0; n < 16 && r.Position < walkEnd; n++)
            {
                int startPos = r.Position;
                // Manual field-by-field mirror of ParseBunchHeader, logging bit positions.
                var f = new List<string>();
                int bControl = ReadBit(ref r, f, "bControl");
                int bOpen = 0, bClose = 0, reason = -1;
                if (bControl != 0)
                {
                    bOpen = ReadBit(ref r, f, "bOpen");
                    bClose = ReadBit(ref r, f, "bClose");
                    if (bClose != 0) reason = (int)ReadSerInt(ref r, f, 15, "CloseReason");
                }
                int paused = ReadBit(ref r, f, "bPaused");
                int reliable = ReadBit(ref r, f, "bReliable");
                ulong ch = ReadSip(ref r, f, "ChIndex");
                int exports = ReadBit(ref r, f, "bExports");
                int guids = ReadBit(ref r, f, "bGuids");
                int partial = ReadBit(ref r, f, "bPartial");
                int seqPos = r.Position;
                uint? seq = reliable != 0 ? ReadSerInt(ref r, f, 1024, "CheckSeq") : null;
                if (partial != 0) { ReadBit(ref r, f, "pInit"); ReadBit(ref r, f, "pCEF"); ReadBit(ref r, f, "pFinal"); }
                string? name = null;
                int namePos = r.Position;
                if (reliable != 0 || bControl != 0)
                {
                    int hard = ReadBit(ref r, f, "name.hardcoded");
                    if (hard != 0) name = "EName[" + ReadSip(ref r, f, "name.index") + "]";
                    else name = "<fstring>";
                }
                int bdbPos = r.Position;
                uint bdb = ReadSerInt(ref r, f, 8224, "BDB");
                int endPos = r.Position;
                lines.Add($"bunch#{n} @{startPos}: hdr={endPos - startPos}b ctrl={bControl} open={bOpen} close={bClose} reason={reason} paused={paused} rel={reliable} ch={ch} exp={exports} guids={guids} partial={partial} seq={seq}(pos{seqPos}) name={name}(pos{namePos}) BDB={bdb}(pos{bdbPos}) end={endPos}");
                lines.Add("   fields: " + string.Join(" | ", f));
                if (endPos - startPos > startPos - endPos + 1000) break;
                r.Position = startPos + (endPos - startPos); // re-advance by parsed header
                // advance past bunch data using the parsed BDB
                r.Position = endPos + (int)bdb;
                if (r.Position > walkEnd) { lines.Add($"   (bunch data overruns walkEnd {walkEnd})"); break; }
            }

            // Abort diagnosis: where the GT walk stopped vs walkEnd, and the bits there.
            if (r.Position < walkEnd)
            {
                int remain = walkEnd - r.Position;
                var hex = new List<string>();
                for (int b = r.Position >> 3; b < (walkEnd >> 3) + 1 && b < pkt.Raw.Length && hex.Count < 24; b++)
                    hex.Add(pkt.Raw[b].ToString("X2"));
                lines.Add($"   ABORT-DIAG: stopped@{r.Position} walkEnd={walkEnd} remain={remain}b next-bytes: {string.Join(' ', hex)}");
            }
        }

        private static int ReadBit(ref Ue5BitReader r, List<string> f, string name)
        {
            int p = r.Position;
            int v = (int)r.ReadBits(1);
            f.Add($"{name}={v}@{p}");
            return v;
        }

        private static uint ReadSerInt(ref Ue5BitReader r, List<string> f, uint max, string name)
        {
            int p = r.Position;
            uint v = r.ReadSerializeInt(max);
            f.Add($"{name}={v}(max{max})@{p}..{r.Position}");
            return v;
        }

        private static ulong ReadSip(ref Ue5BitReader r, List<string> f, string name)
        {
            int p = r.Position;
            ulong v = r.ReadSip() ?? 0;
            f.Add($"{name}={v}@{p}..{r.Position}");
            return v;
        }

        private static string ResolveRepoOutput(string fileName)
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        string outDir = Path.Combine(d.FullName, "Debugging", "output");
                        Directory.CreateDirectory(outDir);
                        return Path.Combine(outDir, fileName);
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }
    }
}
