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
    /// Confirmed-target re-scan for the PC.Pawn possession handle.
    ///
    /// Ground truth (ClientLogs/AOC.log, frame 575): the local player pawn is
    /// PlayerPawn_C_2147476893 = NetGUID { ObjectId: 10341538 | ServerId: 60 | Randomizer: 1860730596 }.
    /// The server replicates PC.Pawn as a UObject* property (bare-128 FIntrepidNetworkGUID per
    /// object-ref-wire-format-verified); the client's SerializeObject resolves it and fires
    /// ServerAcknowledgePossession. So the possession wire handle = the property whose 128-bit value
    /// equals that GUID on the PC channel (ch3).
    ///
    /// Unlike ReplayPcPawnHandleFinder (which matched pawn ARCHETYPE GUIDs and missed the local pawn),
    /// this targets the exact confirmed ObjectId. Output -> Debugging/output/pc_pawn_handle_confirm.txt
    /// </summary>
    public sealed class ReplayPcPawnHandleConfirm
    {
        private readonly ITestOutputHelper _output;
        public ReplayPcPawnHandleConfirm(ITestOutputHelper output) => _output = output;

        private const ulong TargetObjectId = 10341538UL;   // 0x009DEF42
        private const uint TargetServerId = 60U;
        private const uint TargetRandomizer = 1860730596U; // 0x6EE6E804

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

        private static bool IsTarget(FIntrepidNetworkGUID g, bool full)
            => g.ObjectId == TargetObjectId && (!full || (g.ServerId == TargetServerId && g.Randomizer == TargetRandomizer));

        [Fact]
        public void ConfirmPcPawnHandle()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            string file = Path.Combine(OutDir, "pc_pawn_handle_confirm.txt");
            var sb = new StringBuilder();
            sb.AppendLine($"Target pawn GUID: ObjectId={TargetObjectId} (0x{TargetObjectId:X16}) ServerId={TargetServerId} Randomizer={TargetRandomizer} (0x{TargetRandomizer:X8})");

            // ── Pass 1: sliding 128-bit window over all non-open bunches → chunks carrying the pawn GUID ──
            var hitChunks = new HashSet<(int Pkt, int Ch)>();
            var hitList = new List<(int Pkt, int Ch, int Seq, BunchType Kind, int BitOffset, bool Full)>();
            int pktIdx = 0;
            foreach (var rpkt in replay!.Packets)
            {
                pktIdx++;
                if (rpkt.BunchBits == 0) continue;
                int bufBits = rpkt.Raw.Length * 8;
                IEnumerable<BunchChunk> chunks;
                try { chunks = BunchFramingWalker.FramePacket(rpkt); }
                catch { continue; }
                foreach (var c in chunks)
                {
                    if (c.Kind == BunchType.ActorOpen) continue;
                    if (c.ContentBitCount < 128 || c.ContentBitCount > 8192) continue;
                    int start = c.ContentStartBit;
                    int span = c.ContentBitCount;
                    if (start + span > bufBits) continue;
                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    for (int off = 0; off + 128 <= span; off++)
                    {
                        try
                        {
                            rr.Position = start + off;
                            var g = IntrepidNetGuid.Read(ref rr);
                            bool full = IsTarget(g, full: true);
                            if (full || IsTarget(g, full: false))
                            {
                                hitChunks.Add((pktIdx, c.Channel));
                                hitList.Add((pktIdx, c.Channel, c.ChSeq, c.Kind, off, full));
                            }
                        }
                        catch { /* past buffer */ }
                    }
                }
            }
            sb.AppendLine($"[sliding-window] chunks-with-pawn-guid={hitChunks.Count}; raw HITs={hitList.Count}");
            foreach (var h in hitList)
                sb.AppendLine($"  HIT pkt={h.Pkt} ch={h.Ch} seq={h.Seq} kind={h.Kind} bitOffset={h.BitOffset} full={h.Full}");

            // ── Pass 2: for each hit chunk, recover the property HANDLE whose value is the pawn GUID ──
            var found = new HashSet<string>();
            pktIdx = 0;
            foreach (var rpkt in replay.Packets)
            {
                pktIdx++;
                if (rpkt.BunchBits == 0) continue;
                if (!hitChunks.Contains((pktIdx, 0)) && !hitList.Any(x => x.Pkt == pktIdx)) continue;
                int bufBits = rpkt.Raw.Length * 8;
                IEnumerable<BunchChunk> chunks;
                try { chunks = BunchFramingWalker.FramePacket(rpkt); }
                catch { continue; }
                foreach (var c in chunks)
                {
                    if (!hitList.Any(x => x.Pkt == pktIdx && x.Ch == c.Channel)) continue;
                    if (c.Kind == BunchType.ActorOpen) continue;
                    int end = c.ContentStartBit + c.ContentBitCount;
                    if (end > bufBits) continue;
                    int guidPos = c.ContentStartBit + hitList.First(x => x.Pkt == pktIdx && x.Ch == c.Channel).BitOffset;
                    // handle + SIP(payloadBits) precede the 128-bit value; try a range of pre-offsets.
                    // The pawn ref may carry a 1-bit export-control prefix, so scan the RawValue at ANY
                    // intra-value bit offset (not just its start), and only accept GUID-SIZED payloads
                    // (120..200 bits) to exclude large structs that merely contain the GUID bytes.
                    for (int pre = 0; pre <= 400; pre++)
                    {
                        int s = guidPos - pre;
                        if (s < c.ContentStartBit || s < 0) continue;
                        try
                        {
                            var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                            rr.Position = s;
                            rr.SetBunchEnd(end);
                            var props = ActorRootReader.DecodeProperties(ref rr, 2048, end);
                            foreach (var p in props)
                            {
                                if (p.RawValue.Length < 16) continue;
                                if (p.PayloadBits < 120 || p.PayloadBits > 200) continue; // GUID-sized only
                                int rvBits = p.RawValue.Length * 8;
                                for (int rvOff = 0; rvOff + 128 <= rvBits; rvOff += 1)
                                {
                                    var gr = new Ue5BitReader(p.RawValue, rvBits);
                                    gr.Position = rvOff;
                                    var g = IntrepidNetGuid.Read(ref gr);
                                    if (!IsTarget(g, full: true)) continue;
                                    string key = $"{c.Channel}|{pktIdx}|{pre}|{p.Handle}";
                                    if (found.Add(key))
                                    {
                                        string line = $"HANDLE ch={c.Channel} kind={c.Kind} pkt={pktIdx} seq={c.ChSeq} " +
                                            $"preBits={pre} HANDLE={p.Handle} payloadBits={p.PayloadBits} " +
                                            $"guidIntraOffset={rvOff} full={IsTarget(g, full: true)}";
                                        sb.AppendLine(line);
                                    }
                                }
                            }
                        }
                        catch { /* misaligned pre */ }
                    }
                }
            }
            sb.AppendLine($"[handle-recovery] unique handles found: {found.Count}");

            File.WriteAllText(file, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
