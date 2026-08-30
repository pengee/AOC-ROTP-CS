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
    /// F1 prerequisite: recover the genuine AAoCPlayerController RepLayout handle width
    /// (maxHandle) and the possession handle(s) from the GENUINE capture.
    ///
    /// Prior scan only tried maxHandle=256/512 and produced garbage (13-14KB "properties"
    /// that cannot fit in 253-bit bunches). The genuine PC RepLayout has ~36 net props
    /// (PcSchema 1-36), so the real maxHandle is small. With a correct maxHandle the
    /// post-open ch3 possession bunches (NetGUID ~129b payloads) should clean-terminate
    /// with handles in [1,maxHandle) landing on PlayerState(14)/Pawn(15)/ControllersOriginalPawn(26).
    ///
    /// Sweep maxHandle 32..128; report clean-terminating (consumed==content) decodes that
    /// carry at least one NetGUID-shaped (120..140b) payload. Output -> Debugging/output/pc_handle_sweep.txt
    /// </summary>
    public sealed class PcPossessionHandleSweep
    {
        private readonly ITestOutputHelper _output;
        public PcPossessionHandleSweep(ITestOutputHelper output) => _output = output;

        private const ulong PcArchetype = 0x309FD7F5912A3C33;
        private const int MaxSmallBits = 480;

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
        public void SweepMaxHandleForPossession()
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

            // collect post-open ch3 small bunches
            var bunches = new List<(int pkt, BunchType kind, byte[] raw, int start, int bits)>();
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
                    if (c.ContentBitCount > MaxSmallBits || c.ContentBitCount < 4) continue;
                    int end = c.ContentStartBit + c.ContentBitCount;
                    if (end > bufBits) continue;
                    byte[] raw = new byte[(c.ContentBitCount + 7) / 8];
                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    rr.Position = c.ContentStartBit;
                    rr.SetBunchEnd(end);
                    for (int i = 0; i < c.ContentBitCount; i++)
                        if (rr.ReadBit() != 0) raw[i / 8] |= (byte)(1 << (i % 8));
                    bunches.Add((pktIdx, c.Kind, raw, c.ContentStartBit, c.ContentBitCount));
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine($"PC channel = {pcChannel}; small post-open bunches = {bunches.Count}");

            int[] trials = { 32, 33, 34, 35, 36, 37, 38, 40, 44, 48, 56, 64, 80, 96, 128 };
            foreach (var b in bunches)
            {
                foreach (int mh in trials)
                {
                    var pr = new Ue5BitReader(b.raw, b.bits);
                    pr.SetBunchEnd(b.bits);
                    var props = ActorRootReader.DecodeProperties(ref pr, mh, b.bits);
                    int consumed = pr.Position;
                    bool clean = consumed == b.bits;
                    if (!clean) continue;
                    bool okHandles = props.All(p => p.Handle < mh);
                    bool hasNetGuid = props.Any(p => p.PayloadBits is >= 120 and <= 140);
                    if (!okHandles) continue;
                    if (!hasNetGuid) continue;
                    sb.AppendLine($"pkt={b.pkt} kind={b.kind} bits={b.bits} maxHandle={mh}: " +
                        string.Join(" ", props.Select(p => $"h{p.Handle}/{p.PayloadBits}b")) +
                        "   <<< CLEAN + NetGUID");
                }
            }

            string file = Path.Combine(OutDir, "pc_handle_sweep.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine($"-> {file}");
            Assert.True(true);
        }
    }
}
