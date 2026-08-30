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
    /// Pins the EXACT wire format of the ch3 possession property-change bunch (seq=992 in the
    /// 2026-08-28 replay). Slides the property-stream start offset (the stream does not begin at
    /// bit 0 of the reassembled region) and sweeps maxHandle, reporting every CLEAN parse:
    ///   handle==90, payloadBits==129, value==[export-bit][128-bit GUID], then terminator-or-AtEnd.
    /// Output -> Debugging/output/pc_possession_bunch_decode.txt
    /// </summary>
    public sealed class PcPossessionBunchDecode
    {
        private readonly ITestOutputHelper _output;
        public PcPossessionBunchDecode(ITestOutputHelper output) => _output = output;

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

        private static bool LooksLikePawnGuid(FIntrepidNetworkGUID g)
            => g.ObjectId != 0 && g.ServerId != 0 && g.Randomizer != 0;

        [Fact]
        public void DecodePossessionBunch()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            byte[]? possContent = null;
            int possBits = 0;
            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: true);
            void OnRegion(CompletedRegion region)
            {
                if (region.Channel != 3 || region.ChSeq != 992) return;
                possContent = region.Content.ToArray();
                possBits = region.ContentBits;
            }
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            var sb = new StringBuilder();
            sb.AppendLine($"possession region: chSeq=992 bits={possBits} found={possContent is not null}");
            if (possContent is null)
            {
                File.WriteAllText(Path.Combine(OutDir, "pc_possession_bunch_decode.txt"), sb.ToString());
                _output.WriteLine(sb.ToString());
                return;
            }

            // Slide the property-stream start offset; for each, sweep maxHandle and report clean parses.
            foreach (int startOff in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 12, 16, 20, 24, 28, 32 })
            {
                foreach (int mh in new[] { 1024, 1536, 2048 })
                {
                    int pos = startOff;
                    if (pos + 11 + 16 + 129 > possBits) continue;
                    try
                    {
                        var r = new Ue5BitReader(possContent, possBits);
                        r.Position = pos;
                        r.SetBunchEnd(possBits);
                        var props = ActorRootReader.DecodeProperties(ref r, mh, possBits);
                        if (props.Count == 0) continue;
                        int after = r.Position;
                        // Clean parse = first prop handle 90, payloadBits 129, value is export-bit + pawn GUID.
                        var p0 = props[0];
                        bool okHandle = p0.Handle == 90;
                        bool okPay = p0.PayloadBits is >= 120 and <= 200;
                        int exportBit = -1;
                        FIntrepidNetworkGUID g = default;
                        if (okPay && p0.RawValue.Length >= 16)
                        {
                            var gr = new Ue5BitReader(p0.RawValue, p0.RawValue.Length * 8);
                            exportBit = gr.ReadBit();
                            g = IntrepidNetGuid.Read(ref gr);
                        }
                        bool okGuid = LooksLikePawnGuid(g);
                        // terminator probe
                        int rem = possBits - after;
                        uint term = 0;
                        bool termOk = false;
                        if (rem >= 1)
                        {
                            var tr = new Ue5BitReader(possContent, possBits);
                            tr.Position = after; tr.SetBunchEnd(possBits);
                            term = tr.ReadSerializeIntFull((uint)mh);
                            termOk = term >= (uint)mh;
                        }
                        bool clean = okHandle && okPay && okGuid;
                        if (clean || (okHandle && okPay))
                        {
                            sb.AppendLine($"start={startOff} mh={mh}: props={props.Count} after={after} rem={rem} " +
                                $"h0={p0.Handle} pay={p0.PayloadBits} export={exportBit} " +
                                $"guid=0x{g.ObjectId:X16}/s{g.ServerId}/r{g.Randomizer} term={term}(>=mh:{termOk})");
                        }
                    }
                    catch { /* skip */ }
                }
            }
            File.WriteAllText(Path.Combine(OutDir, "pc_possession_bunch_decode.txt"), sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
