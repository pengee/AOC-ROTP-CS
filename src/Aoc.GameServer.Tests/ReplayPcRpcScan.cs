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
    /// Hunt the S->C leg of the possession handshake in the GENUINE capture:
    /// AAoCPlayerController.ClientInitializeCharacter() / RequestInitializeCharacter() are
    /// PARAMETERLESS RPCs (SDK: no params), so on the wire a call is [function-handle][SIP(~0)]
    /// — a SMALL ch3 bunch that parses cleanly under the property-change grammar with every
    /// entry carrying a near-zero payload and the parse consuming (almost) all content bits.
    ///
    /// Finding such bunches (a) proves/disproves that the real server sends the response,
    /// (b) grounds the TRUE function-handle numbering shared by both directions, and
    /// (c) dates the handshake relative to pawn spawn via packet positions.
    /// Output -> Debugging/output/pc_rpc_scan.txt
    /// </summary>
    public sealed class ReplayPcRpcScan
    {
        private readonly ITestOutputHelper _output;
        public ReplayPcRpcScan(ITestOutputHelper output) => _output = output;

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
        public void ScanSmallPcBunchesForParameterlessRpcs()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // locate the PC channel by archetype (reassembled opens carry the GUIDs)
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
                catch { /* malformed */ }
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
            int smallCount = 0;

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
                    if (c.ContentBitCount > MaxSmallBits) continue;
                    int end = c.ContentStartBit + c.ContentBitCount;
                    if (end > bufBits || c.ContentBitCount < 4) continue;
                    smallCount++;

                    // raw hex of the bunch content
                    byte[] raw = new byte[(c.ContentBitCount + 7) / 8];
                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    rr.Position = c.ContentStartBit;
                    rr.SetBunchEnd(end);
                    for (int i = 0; i < c.ContentBitCount; i++)
                        if (rr.ReadBit() != 0) raw[i / 8] |= (byte)(1 << (i % 8));

                    sb.AppendLine($"pkt={pktIdx} ch={c.Channel} kind={c.Kind} bits={c.ContentBitCount} " +
                        $"hex={Convert.ToHexString(raw).ToLowerInvariant()}");

                    // canonical grammar parse at plausible maxHandles
                    foreach (int mh in new[] { 256, 512 })
                    {
                        var pr = new Ue5BitReader(rpkt.Raw, bufBits);
                        pr.Position = c.ContentStartBit;
                        pr.SetBunchEnd(end);
                        var props = ActorRootReader.DecodeProperties(ref pr, mh, end);
                        int consumed = pr.Position - c.ContentStartBit;
                        sb.AppendLine($"  maxHandle={mh}: nProps={props.Count} consumed={consumed}/{c.ContentBitCount} :: " +
                            string.Join(" ", props.Take(12).Select(p => $"h{p.Handle}/{p.PayloadBits}b")) +
                            (consumed == c.ContentBitCount ? "   <<< CLEAN-TERMINATE" : ""));
                    }
                }
            }

            sb.AppendLine($"small (<={MaxSmallBits}b) post-open ch{pcChannel} bunches: {smallCount}");
            string file = Path.Combine(OutDir, "pc_rpc_scan.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine($"small bunches: {smallCount} -> {file}");
            Assert.True(true);
        }
    }
}
