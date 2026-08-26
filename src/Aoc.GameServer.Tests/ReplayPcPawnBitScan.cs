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
    /// Encoding-agnostic ground-truth scan: find EVERY bit position in the replay where one of
    /// the pawn ObjectIds appears as the low half of a 128-bit FIntrepidNetworkGUID
    /// (ObjectId(64) + ServerId(32) + Randomizer(32), 4×uint32 LSB-first).
    ///
    /// Unlike the DecodeProperties sweep this makes NO grammar assumptions — if the possession
    /// link exists anywhere on the wire (any channel, any bunch kind, any property framing),
    /// this finds it and reports the owning packet/channel/bunch-kind/bit-offset so the local
    /// grammar can be hand-decoded.
    ///
    /// All 54 collected pawn ObjectIds have a zero high word, so the scan prefilters on
    /// objHi==0 and confirms against the full ObjectId set. Hits inside ActorOpen bunches are
    /// expected (each pawn's own SNA header/export carries its own GUID); the interesting hits
    /// are in post-open bunches.
    /// Output -> Debugging/output/pc_pawn_bitscan.txt
    /// </summary>
    public sealed class ReplayPcPawnBitScan
    {
        private readonly ITestOutputHelper _output;
        public ReplayPcPawnBitScan(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;
        private const ulong PcArchetype = 0x309FD7F5912A3C33;   // AoCPlayerControllerBP_C
        private const ulong PsArchetype = 0xC3E8EE6168429C0D;   // AoCPlayerStateBP_C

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

        /// <summary>Read 64 bits LSB-first starting at an arbitrary bit offset.</summary>
        private static ulong ReadU64(byte[] d, int bitPos)
        {
            int b = bitPos >> 3;
            int sh = bitPos & 7;
            ulong lo = BitConverter.ToUInt64(d, b);
            if (sh == 0) return lo;
            ulong hi = BitConverter.ToUInt64(d, b + 1);
            return (lo >> sh) | (hi << (64 - sh));
        }

        [Fact]
        public void BitScanForPawnObjectIds()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // ── Pass 1: collect pawn/PC/PS ObjectIds from reassembled actor-opens ──
            var pawnGuids = new HashSet<ulong>();
            var pcGuids = new HashSet<ulong>();
            var psGuids = new HashSet<ulong>();
            var reasm = new PartialReassembler(region =>
            {
                if (region.ContentBits < 192) return;
                try
                {
                    var r = new Ue5BitReader(region.Content, region.ContentBits);
                    r.SetBunchEnd(region.ContentBits);
                    var actor = IntrepidNetGuid.Read(ref r);
                    var arch = IntrepidNetGuid.Read(ref r);
                    if (arch.ObjectId == PawnArchetype) pawnGuids.Add(actor.ObjectId);
                    else if (arch.ObjectId == PcArchetype) pcGuids.Add(actor.ObjectId);
                    else if (arch.ObjectId == PsArchetype) psGuids.Add(actor.ObjectId);
                }
                catch { /* malformed region */ }
            }, filterNonActorChannels: true);
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            _output.WriteLine($"pawns={pawnGuids.Count} pcs={pcGuids.Count} pss={psGuids.Count}");
            Assert.True(pawnGuids.Count > 0 || pcGuids.Count > 0 || psGuids.Count > 0,
                "no target ObjectIds collected");

            var allGuids = new HashSet<ulong>();
            foreach (var g in pawnGuids) allGuids.Add(g);
            foreach (var g in pcGuids) allGuids.Add(g);
            foreach (var g in psGuids) allGuids.Add(g);

            // All observed ObjectIds have a zero high word → cheap 32-bit prefilter.
            var loSet = new HashSet<uint>();
            bool allHiZero = true;
            foreach (ulong g in allGuids)
            {
                loSet.Add((uint)g);
                if ((g >> 32) != 0) allHiZero = false;
            }
            string ClassOf(ulong id) =>
                pawnGuids.Contains(id) ? "PAWN" : pcGuids.Contains(id) ? "PC" :
                psGuids.Contains(id) ? "PS" : "?";
            _output.WriteLine($"target ObjectIds: {allGuids.Count} (allHiZero={allHiZero})");

            // ── Pass 2: bit-level scan ──
            // hit := (pktIdx, bitPos, serverId, randomizer); confirmed against full ObjectId.
            var hitPkts = new List<(int Pkt, int BitPos, ulong ObjId, uint ServerId, uint Rand)>();
            int pktIdx = 0;
            foreach (var rpkt in replay.Packets)
            {
                pktIdx++;
                if (rpkt.BunchBits == 0) continue;
                byte[] data = rpkt.Raw;
                int bufBits = data.Length * 8;
                int last = bufBits - 135; // keep both unaligned 64-bit loads in bounds
                for (int pos = 0; pos < last; pos++)
                {
                    ulong v = ReadU64(data, pos);
                    uint hi = (uint)(v >> 32);
                    if (allHiZero)
                    {
                        if (hi != 0) continue;
                        uint lo = (uint)v;
                        if (!loSet.Contains(lo)) continue;
                        if (!pawnGuids.Contains(v)) continue;
                        ulong v2 = ReadU64(data, pos + 64);
                        hitPkts.Add((pktIdx, pos, v, (uint)v2, (uint)(v2 >> 32)));
                    }
                    else
                    {
                        if (!loSet.Contains((uint)v)) continue;
                        if (!pawnGuids.Contains(v)) continue;
                        ulong v2 = ReadU64(data, pos + 64);
                        hitPkts.Add((pktIdx, pos, v, (uint)v2, (uint)(v2 >> 32)));
                    }
                }
            }

            // ── Map hits to their bunch context ──
            var sb = new StringBuilder();
            sb.AppendLine($"pawns={pawnGuids.Count} pcs={pcGuids.Count} pss={psGuids.Count} (allHiZero={allHiZero})");
            sb.AppendLine($"TOTAL 128-bit target-GUID occurrences: {hitPkts.Count}");

            var byPkt = hitPkts.GroupBy(h => h.Pkt).ToDictionary(g => g.Key, g => g.ToList());
            var ctxCache = new Dictionary<int, List<(BunchChunk Chunk, int Start, int End)>>();

            var perChannelOpen = new Dictionary<(string, int), int>();
            var perChannelPost = new Dictionary<(string, int), int>();
            var perKindPost = new Dictionary<(string, BunchType), int>();

            foreach (var (pkt, _) in byPkt)
            {
                var rpkt = replay.Packets[pkt - 1];
                var list = new List<(BunchChunk, int, int)>();
                try
                {
                    foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                        list.Add((c, c.ContentStartBit, c.ContentStartBit + c.ContentBitCount));
                }
                catch { /* leave partial */ }
                ctxCache[pkt] = list;
            }

            var detail = new StringBuilder();
            int shown = 0;
            foreach (var h in hitPkts)
            {
                if (!ctxCache.TryGetValue(h.Pkt, out var chunks)) continue;
                foreach (var (c, start, end) in chunks)
                {
                    if (h.BitPos < start || h.BitPos >= end) continue;
                    bool isOpen = c.Kind == BunchType.ActorOpen;
                    string cls = ClassOf(h.ObjId);
                    if (isOpen) perChannelOpen[(cls, c.Channel)] = perChannelOpen.GetValueOrDefault((cls, c.Channel)) + 1;
                    else
                    {
                        perChannelPost[(cls, c.Channel)] = perChannelPost.GetValueOrDefault((cls, c.Channel)) + 1;
                        perKindPost[(cls, c.Kind)] = perKindPost.GetValueOrDefault((cls, c.Kind)) + 1;
                    }
                    if (shown++ < 500)
                        detail.AppendLine($"hit pkt={h.Pkt} ch={c.Channel} kind={c.Kind} {cls} " +
                            $"bitInBunch={h.BitPos - start}/{c.ContentBitCount} " +
                            $"obj=0x{h.ObjId:X16} srv=0x{h.ServerId:X8} rnd=0x{h.Rand:X8}" +
                            (isOpen ? "  [SNA-self]" : ""));
                    break;
                }
            }

            sb.AppendLine();
            sb.AppendLine("── hits INSIDE ActorOpen bunches (expected: own SNA/export) ──");
            foreach (var ((cls, ch), n) in perChannelOpen.OrderBy(kv => kv.Key))
                sb.AppendLine($"  {cls} ch{ch}: {n}");
            sb.AppendLine();
            sb.AppendLine("── hits in POST-OPEN bunches, by class+channel ──");
            foreach (var ((cls, ch), n) in perChannelPost.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"  {cls} ch{ch}: {n}");
            sb.AppendLine();
            sb.AppendLine("── post-open hits by class+bunch kind ──");
            foreach (var ((cls, k), n) in perKindPost.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"  {cls} {k}: {n}");
            sb.AppendLine();
            sb.AppendLine("── first 400 hits with context ──");
            sb.Append(detail);

            string file = Path.Combine(OutDir, "pc_pawn_bitscan.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine(string.Join('\n', sb.ToString().Split('\n').Take(40)));
            _output.WriteLine($"-> {file}");
            Assert.True(true);
        }
    }
}
