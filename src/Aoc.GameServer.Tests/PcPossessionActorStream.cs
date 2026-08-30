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
    /// F1: locate the PC ACTOR's own post-open property stream (the one carrying
    /// Pawn/PlayerState NetGUIDs at handles 14/15) which is likely a LARGER bunch
    /// than the 480-bit cap used previously. Sweep early post-open ch3 bunches
    /// (pkt 22..400, up to 4000 bits) at maxHandle 44..48 (genuine ~45-handle count)
    /// and report clean-terminating decodes whose payloads are all "small" (no oversized
    /// garbage) and that carry at least one NetGUID-shaped (120..140b) payload.
    /// Output -> Debugging/output/pc_actor_stream.txt
    /// </summary>
    public sealed class PcPossessionActorStream
    {
        private readonly ITestOutputHelper _output;
        public PcPossessionActorStream(ITestOutputHelper output) => _output = output;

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
        public void SweepEarlyLargeBunches()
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

            var sb = new StringBuilder();
            sb.AppendLine($"PC channel = {pcChannel}");
            int pktIdx = 0;
            int found = 0;
            foreach (var rpkt in replay.Packets)
            {
                pktIdx++;
                if (pktIdx < 22 || pktIdx > 400) continue;
                if (rpkt.BunchBits == 0) continue;
                int bufBits = rpkt.Raw.Length * 8;
                List<BunchChunk> chunks;
                try { chunks = BunchFramingWalker.FramePacket(rpkt).ToList(); }
                catch { continue; }
                foreach (var c in chunks)
                {
                    if (c.Channel != pcChannel || c.Kind == BunchType.ActorOpen) continue;
                    if (c.ContentBitCount > 4000 || c.ContentBitCount < 4) continue;
                    int end = c.ContentStartBit + c.ContentBitCount;
                    if (end > bufBits) continue;
                    byte[] raw = new byte[(c.ContentBitCount + 7) / 8];
                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    rr.Position = c.ContentStartBit;
                    rr.SetBunchEnd(end);
                    for (int i = 0; i < c.ContentBitCount; i++)
                        if (rr.ReadBit() != 0) raw[i / 8] |= (byte)(1 << (i % 8));

                    foreach (int mh in new[] { 44, 45, 46, 47, 48 })
                    {
                        var pr = new Ue5BitReader(raw, c.ContentBitCount);
                        pr.SetBunchEnd(c.ContentBitCount);
                        var props = ActorRootReader.DecodeProperties(ref pr, mh, c.ContentBitCount);
                        int consumed = pr.Position;
                        bool clean = consumed == c.ContentBitCount;
                        if (!clean) continue;
                        if (!props.All(p => p.Handle < mh)) continue;
                        if (props.Any(p => p.PayloadBits > 2000)) continue; // exclude garbage oversize
                        bool hasNetGuid = props.Any(p => p.PayloadBits is >= 120 and <= 140);
                        if (!hasNetGuid) continue;
                        found++;
                        sb.AppendLine($"pkt={pktIdx} kind={c.Kind} bits={c.ContentBitCount} maxHandle={mh}: " +
                            string.Join(" ", props.Select(p => $"h{p.Handle}/{p.PayloadBits}b")));
                    }
                }
            }
            sb.AppendLine($"found = {found}");
            string file = Path.Combine(OutDir, "pc_actor_stream.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine($"-> {file} (found={found})");
            Assert.True(true);
        }
    }
}
