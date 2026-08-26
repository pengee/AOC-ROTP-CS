// Probe: find the POSSESSION sequence in the genuine capture. After the three opens +
// SULV phase, the real server must send something on ch3 (or ch4) that possesses the pawn.
// Strategy: walk ALL ch3/ch4 bunches in replay order past the opens, flag any whose payload
// contains the PAWN's NetGUID bits (the possession RPC references the pawn), and dump
// candidates with hex. Output -> Debugging/output/genuine_possession_probe.txt

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Aoc.GameServer.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class GenuinePossessionProbe
    {
        private readonly ITestOutputHelper _o;
        public GenuinePossessionProbe(ITestOutputHelper o) => _o = o;

        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void FindGenuinePossessionBunches()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // Collect every ch3/ch4 bunch in stream order with payload bytes.
            var entries = new List<(int pktIdx, int ch, int seq, bool open, bool reliable,
                                    byte[] payload)>();
            foreach (var (pkt, pktIdx) in replay.Packets.Select((p, i) => (p, i)))
            {
                foreach (var b in BunchFramingWalker.FramePacket(pkt))
                {
                    if (b.Channel != 3 && b.Channel != 4) continue;
                    int bits = b.ContentBitCount;
                    var payload = new byte[(bits + 7) / 8];
                    var src = pkt.Raw;
                    for (int i = 0; i < bits; i++)
                        if (((src[(b.ContentStartBit + i) >> 3] >> ((b.ContentStartBit + i) & 7)) & 1) != 0)
                            payload[i >> 3] |= (byte)(1 << (i & 7));
                    entries.Add((pktIdx, b.Channel, b.ChSeq, b.IsOpen, b.IsReliable, payload));
                }
            }
            _o.WriteLine($"total ch3+ch4 bunches: {entries.Count}");

            // ── LOCAL vs REMOTE discipline (user directive 2026-08-25) ──
            // The capture contains MULTIPLE pawns (autonomous headless workers / remote players).
            // The LOCAL player is identified by the ch3 open (the connection's own controller);
            // the local pawn is whichever pawn-archetype actor the LOCAL PC's channel (ch3)
            // references as its Pawn. Remote pawns' possessions ride other channels and must be
            // ignored here.

            // 1. Local PC identity from the ch3 open SNA.
            var allByCh = new Dictionary<int, List<(BunchChunk chunk, byte[] raw)>>();
            foreach (var (pkt, pktIdx) in replay.Packets.Select((p, i) => (p, i)))
                foreach (var b in BunchFramingWalker.FramePacket(pkt))
                {
                    if (!allByCh.TryGetValue(b.Channel, out var l))
                        allByCh[b.Channel] = l = new();
                    l.Add((b, pkt.Raw));
                }

            ulong localPcObj = 0;
            if (allByCh.TryGetValue(3, out var ch3All))
            {
                int oi = ch3All.FindIndex(x => x.chunk.IsOpen);
                Assert.True(oi >= 0, "no ch3 open");
                CompletedRegion? pcReg = null;
                var pr = new PartialReassembler(r => pcReg = r, filterNonActorChannels: false);
                for (int i = oi; i < ch3All.Count; i++)
                {
                    pr.Feed(ch3All[i].chunk, ch3All[i].raw);
                    if (ch3All[i].chunk.PartialFinal || !ch3All[i].chunk.IsPartial) break;
                }
                pr.AbandonAll();
                Assert.True(pcReg.HasValue);
                var rr = new Ue5BitReader(pcReg.Value.Content, pcReg.Value.Content.Length * 8);
                rr.SetBunchEnd(pcReg.Value.ContentBits);
                // PartialReassembler output is ALREADY export-stripped: content begins at the
                // SerializeNewActor header (GenuinePcTopologyTests contract). No skip needed.
                var sna = SpawnHeaderReader.ReadSerializeNewActor(ref rr);
                localPcObj = sna.Actor.ObjectId;
                _o.WriteLine($"LOCAL PC (ch3 open): {sna.Actor.ObjectId}|{sna.Actor.ServerId}|{sna.Actor.Randomizer}");
            }
            Assert.NotEqual(0UL, localPcObj);

            // 2. Enumerate ALL pawn-archetype opens → candidate pawn identities per channel.
            //    Genuine pawn archetype 0x6D5B8B6E7A3DDD97 (survey); accept any channel whose
            //    open SNA carries that archetype. Each may be local OR remote.
            const ulong PawnArchetypeObjId = 0x6D5B8B6E7A3DDD97UL;
            var candidates = new List<(int channel, ulong obj, uint srv, uint rnd)>();
            foreach (var (ch, list) in allByCh.OrderBy(kv => kv.Key))
            {
                int oi = list.FindIndex(x => x.chunk.IsOpen);
                if (oi < 0) continue;
                CompletedRegion? reg = null;
                try
                {
                    var reasm = new PartialReassembler(r => reg = r, filterNonActorChannels: false);
                    for (int i = oi; i < list.Count; i++)
                    {
                        reasm.Feed(list[i].chunk, list[i].raw);
                        if (list[i].chunk.PartialFinal || !list[i].chunk.IsPartial) break;
                    }
                    reasm.AbandonAll();
                    if (!reg.HasValue) continue;
                    var rr = new Ue5BitReader(reg.Value.Content, reg.Value.Content.Length * 8);
                    rr.SetBunchEnd(reg.Value.ContentBits);
                    // Export-stripped by PartialReassembler — SNA starts at bit 0.
                    var sna = SpawnHeaderReader.ReadSerializeNewActor(ref rr);
                    // Record EVERY open's archetype+location; flag the local-spawn match
                    // (fixture ground truth: [-777664.5, 616578.7, 15952.0]).
                    bool archMatch = sna.Archetype.ObjectId == PawnArchetypeObjId
                                     && sna.Archetype.ServerId == 0 && sna.Archetype.Randomizer == 0;
                    bool locMatch = Math.Abs(sna.Transform.Location.X - (-777664.5)) < 1.0
                                    && Math.Abs(sna.Transform.Location.Y - 616578.7) < 1.0;
                    _o.WriteLine($"open ch={ch}: actor={sna.Actor.ObjectId}|{sna.Actor.ServerId}|{sna.Actor.Randomizer} " +
                                 $"arch={sna.Archetype.ObjectId:X16} loc=({sna.Transform.Location.X:F1},{sna.Transform.Location.Y:F1},{sna.Transform.Location.Z:F1})" +
                                 $"{(archMatch ? " [pawn-arch]" : "")}{(locMatch ? " <<< LOCAL SPAWN LOC" : "")}");
                    if (archMatch)
                        candidates.Add((ch, sna.Actor.ObjectId, sna.Actor.ServerId, sna.Actor.Randomizer));
                }
                catch { /* non-pawn or unparseable open — skip */ }
            }
            _o.WriteLine($"pawn-archetype candidates: {candidates.Count}");

            // 3. Which candidate does the LOCAL PC's channel (ch3) reference? Scan ch3 delta
            //    bunches for FULL 128-bit matches of each candidate identity (object-ref wire
            //    format memory: match all 128 bits to avoid false positives).
            var sb = new StringBuilder();
            sb.AppendLine($"localPcObj={localPcObj}");
            foreach (var (channel, obj, srvId, rnd) in candidates)
                sb.AppendLine($"candidate ch={channel} obj={obj} srv={srvId} rnd={rnd}");

            var localPawnHits = new List<(int pktIdx, int seq, List<int> bitsAt, byte[] payload, string who)>();
            foreach (var (pktIdx, ch, seq, open, _, payload) in entries)
            {
                if (open || ch != 3 || payload.Length < 8) continue;
                foreach (var (candCh, obj, srvId, rnd) in candidates)
                {
                    // 128-bit needle = ObjectId(64) | ServerId(32) | Randomizer(32), LSB-first.
                    var needle = new byte[16];
                    for (int i = 0; i < 8; i++) needle[i] = (byte)(obj >> (i * 8));
                    for (int i = 0; i < 4; i++) needle[8 + i] = (byte)(srvId >> (i * 8));
                    for (int i = 0; i < 4; i++) needle[12 + i] = (byte)(rnd >> (i * 8));

                    var bitsAt = new List<int>();
                    for (int off = 0; off + 128 <= payload.Length * 8 && bitsAt.Count < 4; off++)
                    {
                        bool m = true;
                        for (int i = 0; i < 128 && m; i++)
                        {
                            if (((payload[(off + i) >> 3] >> ((off + i) & 7)) & 1)
                                != ((needle[i >> 3] >> (i & 7)) & 1)) m = false;
                        }
                        if (m) bitsAt.Add(off);
                    }
                    if (bitsAt.Count > 0)
                    {
                        string who = $"pawn-cand-ch{candCh}-obj{obj}";
                        localPawnHits.Add((pktIdx, seq, bitsAt, payload, who));
                        break; // one candidate hit per bunch is enough to log it once
                    }
                }
            }

            sb.AppendLine($"ch3 bunches referencing a pawn candidate: {localPawnHits.Count}");
            foreach (var (pktIdx, seq, bitsAt, payload, who) in localPawnHits.Take(30))
            {
                sb.AppendLine($"pkt#{pktIdx} seq={seq} len={payload.Length}B who={who} bitsAt=[{string.Join(",", bitsAt)}]");
                sb.AppendLine("   hex=" + Convert.ToHexString(payload, 0, Math.Min(payload.Length, 128)));
            }

            string outPath = Path.Combine(FindRoot(), "Debugging", "output", "genuine_possession_probe.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllText(outPath, sb.ToString());
        }

        private static string FindRoot()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                        return d.FullName;
            return AppContext.BaseDirectory;
        }

        private static void SkipExportProbe(ref Ue5BitReader r)
        {
            ulong lo = r.ReadUInt32(); ulong hi = r.ReadUInt32();
            if ((lo | hi) == 0) return; // null terminator
            r.ReadUInt32(); r.ReadUInt32(); // srv, rnd
            byte flags = r.ReadUInt8();
            if ((flags & 1) == 0) return;
            SkipExportProbe(ref r); // outer chain
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }
    }
}
