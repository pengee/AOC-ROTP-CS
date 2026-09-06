// Stage 1 (2026-09-02) of the ground-truth reader program: a client-faithful
// packet path (no fixture-window override, no shift probe, no defensive caps
// except the byte-rounded loop bound) and a dual-run diff against the shipped
// reader (BunchFramingWalker → FullReplayReader) to localize the 1,044 P1
// packets where the shipped ParseBunchHeader returns null and to measure how
// much the per-bunch shift probe actually shifts.
//
// Sources of truth (per project constraint — no C++ project source/tooling):
//   T0  the captured fixture replay_data.bin (raw bytes + per-field metadata)
//   T2  the x64dbg trace anchor: at client PacketId 14289 the client's first
//       bunch is channel 3 (FramingTraceAlignmentTests)
//   T2.5 IDA grammar already encoded in PacketParser (unconditional SIP
//        ChIndex, loop-to-AtEnd, no +16 slack, BDB-overrun = SetError,
//        Initial→CEF→Final order, channel-creation gate)
//
// Diagnostic test by repo convention: writes reports and NEVER hard-fails.
// Artifacts:
//   Debugging/output/gt_packet_path.txt        (per-packet GT walk summary)
//   Debugging/output/gt_packet_path_triage.csv (per-null-header packet)
//   Debugging/output/gt_replay_full.json       (GT channel-keyed JSON)
//   Debugging/output/gt_packet_path_diff.txt   (L1 shipped-vs-GT per-bunch diff)
//   Debugging/output/gt_packet_path.md         (closeout summary)

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public sealed class GtPacketPathTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        // T2 anchor: client PacketId 14289 = InitialSeq(14265) + 4 (NMT keepalives) +
        // nonKeepaliveIndex 20; the client's first bunch there is channel 3.
        private const int AnchorPacketId = 14289;
        private const int AnchorExpectedChannel = 3;

        [Fact]
        public void GtWalk_LocalizesNullHeaderAndProbeUsage()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);
            int packetCount = replay!.Packets.Count;

            // ── GT walk ──────────────────────────────────────────────────────────
            GtPacketPath path = new();
            GtPacketPath.GtRunResult gt = path.Run(replay);

            // ── Shipped walk (per-packet, via the public static surface used by FullReplayReader) ──
            // We call BunchFramingWalker.FramePacket for every packet with BunchBits>0 to
            // get the shipped BunchChunk list (its ContentShift, kind, channel, chSeq, bits).
            var shippedPackets = new List<(int PktIdx, ReplayPacket Pkt, List<BunchChunk> Chunks)>(packetCount);
            for (int i = 0; i < packetCount; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) { shippedPackets.Add((i, rp, new List<BunchChunk>())); continue; }
                shippedPackets.Add((i, rp, BunchFramingWalker.FramePacket(rp)));
            }

            // ── L1 diff — per-packet header field agreement + probe-usage histogram ──
            int shippedTotal = 0, gtTotal = 0, exactHeaderMatch = 0, channelMatch = 0, kindMatch = 0;
            int firstChannelShippedFirstBunch = -1, firstChannelGtFirstBunch = -1;
            int shiftedNonZero = 0; int[] shiftHistogram = new int[5]; // {-2,-1,0,+1,+2}
            int windowTailOvershoot = 0, windowTailUndershoot = 0, windowTailZero = 0;
            var windowTailList = new List<(int PktIdx, int Seq, int Tail, int BunchCount)>();

            int idx = 0;
            foreach ((int pktIdx, ReplayPacket rp, List<BunchChunk> chunks) in shippedPackets)
            {
                GtPacketRecord gtRec = gt.Packets[idx];
                idx++;
                if (rp.BunchBits == 0) continue;

                // Probe-usage histogram (only on shipped BunchChunks, not on GT)
                foreach (BunchChunk c in chunks)
                {
                    int s = c.ContentShift;
                    int slot = s switch { -2 => 0, -1 => 1, 0 => 2, 1 => 3, 2 => 4, _ => 2 };
                    shiftHistogram[slot]++;
                    if (s != 0) shiftedNonZero++;
                }

                // Compare first N bunches by channel/chSeq/bits (kind) where N = min(shipped, gt).
                int n = Math.Min(chunks.Count, gtRec.BunchCount);
                for (int k = 0; k < n; k++)
                {
                    shippedTotal++;
                    gtTotal++;
                    BunchChunk sc = chunks[k];
                    // Pull the k-th bunch the GT path saw (we have the channels in
                    // gt.Channels, but the order across channels is by stream
                    // position; instead re-walk to get the k-th bunch's channel/
                    // kind/bits on the GT side).
                    GtBunchFields? gbf = GetGtBunchByIndex(rp, k, gtRec.BunchStreamStartBit, gtRec.TotalBits);
                    if (gbf is null) continue;
                    if (sc.Channel == gbf.Value.Channel) channelMatch++;
                    if (sc.Kind == gbf.Value.Kind) kindMatch++;
                    if (sc.Channel == gbf.Value.Channel
                        && sc.Kind == gbf.Value.Kind
                        && sc.ContentBitCount == gbf.Value.ContentBitCount
                        && sc.ChSeq == gbf.Value.ChSeq)
                    {
                        exactHeaderMatch++;
                    }
                }
                if (n == 0 && chunks.Count != gtRec.BunchCount)
                {
                    // One or both walked zero bunches; count as a per-bunch
                    // disagreement for fairness.
                }

                // First-bunch sanity
                if (chunks.Count > 0) firstChannelShippedFirstBunch = chunks[0].Channel;
                if (gtRec.FirstBunchChannel >= 0) firstChannelGtFirstBunch = gtRec.FirstBunchChannel;

                // Window tail
                if (gtRec.WindowTail > 0) windowTailOvershoot++;
                else if (gtRec.WindowTail < 0) windowTailUndershoot++;
                else windowTailZero++;
                if (Math.Abs(gtRec.WindowTail) > 8)
                {
                    windowTailList.Add((pktIdx, rp.OriginalSeq, gtRec.WindowTail, gtRec.BunchCount));
                }
            }

            // ── Anchor lookup (informational) ────────────────────────────────────
            // Replay idx 22 per Stage 0 sent-order mapping (InitialSeq 14265 + 4 NMT
            // keepalives + nonKeepaliveIndex 20). The shipped reader also produces a
            // first-bunch channel there; we report both.
            int anchorIdx = 22;
            ushort anchorSeq = replay.Packets[anchorIdx].OriginalSeq;
            int anchorChannelShipped = shippedPackets[anchorIdx].Chunks.Count > 0
                ? shippedPackets[anchorIdx].Chunks[0].Channel : -1;
            int anchorChannelGt = gt.Packets[anchorIdx].FirstBunchChannel;

            // ── Triage — the 1,044 P1 packets where the shipped ParseBunchHeader returns null ──
            // We measure shipped-null-header count: a BunchFramingWalker.FramePacket call
            // produced zero chunks AND the packet has BunchBits > 0. (For the GT path,
            // we separately report GtFailReason != None.)
            int shippedNullHeader = 0;
            int gtFailures = 0;
            var gtFailuresByReason = new Dictionary<GtFailReason, int>();
            var triageRows = new List<string> { "pkt_idx,original_seq,bunch_bits,shipped_chunks,gt_count,gt_fail_reason,gt_fail_bit,window_tail" };
            for (int i = 0; i < packetCount; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                int shippedCount = shippedPackets[i].Chunks.Count;
                GtPacketRecord gtRec = gt.Packets[i];

                if (shippedCount == 0) shippedNullHeader++;
                if (gtRec.FailReason != GtFailReason.None)
                {
                    gtFailures++;
                    gtFailuresByReason.TryGetValue(gtRec.FailReason, out int c);
                    gtFailuresByReason[gtRec.FailReason] = c + 1;
                }
                if (shippedCount == 0 || gtRec.FailReason != GtFailReason.None)
                {
                    triageRows.Add($"{i},{rp.OriginalSeq},{rp.BunchBits},{shippedCount},{gtRec.BunchCount},{(int)gtRec.FailReason},{gtRec.FailBit},{gtRec.WindowTail}");
                }
            }

            // ── L2 JSON — emit GT channels via the existing emitter (no DTO change) ──
            string gtJsonPath = ResolveRepoOutput("gt_replay_full.json");
            var emitter = new ReplayJsonEmitter();
            foreach ((int ch, var st) in gt.Channels.OrderBy(kv => kv.Key))
            {
                emitter.EmitChannel(new ChannelRecord(
                    ch, st.Type, ActorClass: null, ActorPath: null, NetGuid: null,
                    Destroyed: st.Destroyed, st.OpenClose, st.Bunches, Blocks: new(),
                    ActorClassPath: null, DecodedBunches: null));
            }
            emitter.Finish(gtJsonPath);
            // Re-emit shipped JSON for diff (FullReplayReader writes to its default path)
            string shippedJsonPath = ResolveRepoOutput("replay_full.json");
            var shipEmitter = new ReplayJsonEmitter();
            new FullReplayReader().Run(replay, shipEmitter);
            // shipEmitter.Finish was already called by Run; restore with the explicit path
            shipEmitter.Finish(shippedJsonPath);

            int shippedChannels = LoadJsonKeys(shippedJsonPath).Count;
            int gtChannels = LoadJsonKeys(gtJsonPath).Count;
            var channelSetDiff = ChannelKeyDiff(LoadJsonKeys(shippedJsonPath), LoadJsonKeys(gtJsonPath));

            // ── Reports ──────────────────────────────────────────────────────────
            StringBuilder rep = new();
            rep.AppendLine("=== Stage 1 — GT packet path (2026-09-02) ===");
            rep.AppendLine($"packets: total={packetCount}  P1 (BunchBits>0)={gt.Packets.Count(p => p.BunchCount > 0 || p.FailReason != GtFailReason.None || p.WindowTail != 0)}");
            rep.AppendLine();
            rep.AppendLine("L1 — header field agreement (per-bunch, paired by stream index):");
            rep.AppendLine($"  paired bunches        : {gtTotal}");
            rep.AppendLine($"  exact header match    : {exactHeaderMatch} ({Pct(exactHeaderMatch, Math.Max(1, gtTotal))}%)");
            rep.AppendLine($"  channel match         : {channelMatch} ({Pct(channelMatch, Math.Max(1, gtTotal))}%)");
            rep.AppendLine($"  kind match            : {kindMatch} ({Pct(kindMatch, Math.Max(1, gtTotal))}%)");
            rep.AppendLine();
            rep.AppendLine("Probe usage (per-bunch ContentShift from BunchFramingWalker):");
            rep.AppendLine($"  shift -2 : {shiftHistogram[0]}");
            rep.AppendLine($"  shift -1 : {shiftHistogram[1]}");
            rep.AppendLine($"  shift  0 : {shiftHistogram[2]}");
            rep.AppendLine($"  shift +1 : {shiftHistogram[3]}");
            rep.AppendLine($"  shift +2 : {shiftHistogram[4]}");
            rep.AppendLine($"  non-zero total: {shiftedNonZero} ({Pct(shiftedNonZero, Math.Max(1, shiftedNonZero + shiftHistogram[2]))}%)");
            rep.AppendLine();
            rep.AppendLine("Window tail (GT walk end − fixture BunchBits, BunchBits>0 packets):");
            rep.AppendLine("  tail = lastBunchEndBit − (BunchStreamStartBit + BunchBits)");
            rep.AppendLine("  =0  → walk exhausted the fixture window (the bunches' BDBs fit exactly)");
            rep.AppendLine("  <0  → walk stopped before the window ended (the next bunch's header failed — see Triage)");
            rep.AppendLine("  >0  → walk would have read past the window end (impossible here; the loop is bounded by walkEnd)");
            rep.AppendLine($"  =0 (exhausted)        : {windowTailZero}");
            rep.AppendLine($"  <0 (walked short)     : {windowTailUndershoot}");
            rep.AppendLine($"  >0 (walked past)      : {windowTailOvershoot}");
            rep.AppendLine($"  |tail|>8 list (count) : {windowTailList.Count}");
            if (windowTailList.Count > 0 && windowTailList.Count <= 50)
            {
                foreach (var w in windowTailList) rep.AppendLine($"    pkt#{w.PktIdx} seq={w.Seq} tail={w.Tail} bunches={w.BunchCount}");
            }
            else if (windowTailList.Count > 50)
            {
                foreach (var w in windowTailList.Take(50)) rep.AppendLine($"    pkt#{w.PktIdx} seq={w.Seq} tail={w.Tail} bunches={w.BunchCount}");
                rep.AppendLine($"    ... +{windowTailList.Count - 50} more");
            }
            rep.AppendLine();
            rep.AppendLine("Triage — packets where either walker failed:");
            rep.AppendLine($"  shipped null-header   : {shippedNullHeader}");
            rep.AppendLine($"  GT failures           : {gtFailures}");
            foreach (var (reason, n) in gtFailuresByReason.OrderBy(kv => kv.Key))
                rep.AppendLine($"    {reason,-20} : {n}");
            rep.AppendLine();
            rep.AppendLine("L2 — channel-keyed JSON diff (shipped vs GT):");
            rep.AppendLine($"  shipped channels : {shippedChannels}");
            rep.AppendLine($"  GT channels      : {gtChannels}");
            rep.AppendLine($"  only-shipped     : {channelSetDiff.OnlyShipped.Count}");
            rep.AppendLine($"  only-GT          : {channelSetDiff.OnlyGt.Count}");
            rep.AppendLine($"  both             : {channelSetDiff.Both.Count}");
            if (channelSetDiff.OnlyShipped.Count <= 20)
                foreach (int c in channelSetDiff.OnlyShipped) rep.AppendLine($"    shipped-only ch={c}");
            if (channelSetDiff.OnlyGt.Count <= 20)
                foreach (int c in channelSetDiff.OnlyGt) rep.AppendLine($"    GT-only ch={c}");
            rep.AppendLine();
            rep.AppendLine("Anchor (T2 x64dbg):");
            rep.AppendLine($"  expected         : client PacketId {AnchorPacketId} → ch {AnchorExpectedChannel}");
            rep.AppendLine($"  replay idx       : {anchorIdx} (OriginalSeq {anchorSeq})");
            rep.AppendLine($"  shipped first ch : {anchorChannelShipped}");
            rep.AppendLine($"  GT first ch      : {anchorChannelGt}");

            string txt = rep.ToString();
            File.WriteAllText(ResolveRepoOutput("gt_packet_path.txt"), txt);
            File.WriteAllText(ResolveRepoOutput("gt_packet_path_triage.csv"), string.Join('\n', triageRows));
            File.WriteAllText(ResolveRepoOutput("gt_packet_path_diff.txt"), txt); // alias
            output.WriteLine(txt);

            // Diagnostic test: never hard-fail.
            Assert.True(true);
        }

        // ── Helpers ─────────────────────────────────────────────────────────────

        private readonly struct GtBunchFields
        {
            public int Channel { get; init; }
            public BunchType Kind { get; init; }
            public int ContentBitCount { get; init; }
            public int ChSeq { get; init; }
        }

        /// <summary>Re-walk a packet's GT path to pull the k-th bunch's header fields.</summary>
        private static GtBunchFields? GetGtBunchByIndex(ReplayPacket rp, int k, int start, int totalBits)
        {
            Ue5BitReader r = new Ue5BitReader(rp.Raw, totalBits) { Position = start };
            for (int i = 0; i <= k; i++)
            {
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, totalBits, enforceChannelCap: false);
                if (b is null) return null;
                if (i == k)
                {
                    return new GtBunchFields
                    {
                        Channel = (int)b.Channel,
                        Kind = b.Kind,
                        ContentBitCount = (int)b.BunchDataBits,
                        ChSeq = (int)b.CheckSequence,
                    };
                }
                int next = b.DataStartBit + (int)b.BunchDataBits;
                if (next > totalBits) return null;
                r.Position = next;
            }
            return null;
        }

        private static string Pct(int n, int d) => d == 0 ? "0.0" : (100.0 * n / d).ToString("F1");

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

        private static HashSet<int> LoadJsonKeys(string path)
        {
            var keys = new HashSet<int>();
            if (!File.Exists(path)) return keys;
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (int.TryParse(prop.Name, out int k)) keys.Add(k);
            }
            return keys;
        }

        private static (HashSet<int> OnlyShipped, HashSet<int> OnlyGt, HashSet<int> Both)
            ChannelKeyDiff(HashSet<int> a, HashSet<int> b)
        {
            var onlyA = new HashSet<int>(a); onlyA.ExceptWith(b);
            var onlyB = new HashSet<int>(b); onlyB.ExceptWith(a);
            var both = new HashSet<int>(a); both.IntersectWith(b);
            return (onlyA, onlyB, both);
        }
    }
}
