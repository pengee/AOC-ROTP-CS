// ROUND 28 (2026-10-21): the ch3 post-init window extraction - the action-bar candidates.
// The round-27 inventory found the genuine's post-init PC-channel pushes: THREE partial
// windows on the already-open ch3, arriving immediately after init (packets 597-606):
// chSeq 999-1001 (~13.9Kb), 1002-1006 (~23.4Kb), 1007-1010 (~19.2Kb) - the RPC-response/
// state pushes the client's unanswered ServerRequest* retries await. This test frames
// the 12 bunches (the walker's first occurrence per chSeq - later duplicates would be
// retransmissions, the ch19 lesson), reassembles each window by plain bit concatenation
// (the client's partial merge), dumps all three, first-pass decodes the record heads,
// and scans for session-family guids (the remap list).
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class PcPostInitWindowTests(ITestOutputHelper output)
    {
        private sealed record WindowBunch(int ChSeq, int Bits, byte[] Src, int StartBit, bool PInit, bool PFinal);

        [Fact]
        public void Carve_The_Three_PostInit_Windows()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // First occurrence per chSeq AFTER the join window (the join's ch3 bunches share
            // these chSeq numbers; the targets are the post-init sends at packets 597-606).
            var found = new Dictionary<int, List<WindowBunch>>();
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                if (i <= 118) { continue; }
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel == 3 && c.ChSeq is >= 999 and <= 1010)
                    {
                        found.TryAdd(c.ChSeq, []);
                        if (found[c.ChSeq].Count == 0)
                        {
                            found[c.ChSeq].Add(new WindowBunch(c.ChSeq, c.ContentBitCount, pkt.Raw, c.ContentStartBit, c.PartialInitial, c.PartialFinal));
                        }
                    }
                }
            }
            Assert.Equal(12, found.Count);
            foreach (int seq in Enumerable.Range(999, 12))
            {
                Assert.True(found.ContainsKey(seq), $"chSeq {seq} missing");
            }

            // The window shapes (the round-27 inventory's rows).
            Assert.Equal((513, true, false), (found[999][0].Bits, found[999][0].PInit, found[999][0].PFinal));
            Assert.Equal((7616, false, false), (found[1000][0].Bits, found[1000][0].PInit, found[1000][0].PFinal));
            Assert.Equal((5725, false, true), (found[1001][0].Bits, found[1001][0].PInit, found[1001][0].PFinal));
            Assert.Equal((521, true, false), (found[1002][0].Bits, found[1002][0].PInit, found[1002][0].PFinal));
            Assert.Equal((7058, false, true), (found[1006][0].Bits, found[1006][0].PInit, found[1006][0].PFinal));
            Assert.Equal((545, true, false), (found[1007][0].Bits, found[1007][0].PInit, found[1007][0].PFinal));
            Assert.Equal((3465, false, true), (found[1010][0].Bits, found[1010][0].PInit, found[1010][0].PFinal));

            // Reassemble the three windows (plain bit concat).
            var windows = new List<(string Name, int[] Seqs, byte[] Content, int Bits)>();
            foreach ((string name, int[] seqs) in new[]
                     {
                         ("window1", new[] { 999, 1000, 1001 }),
                         ("window2", new[] { 1002, 1003, 1004, 1005, 1006 }),
                         ("window3", new[] { 1007, 1008, 1009, 1010 }),
                     })
            {
                int bits = seqs.Sum(s => found[s][0].Bits);
                byte[] content = new byte[(bits + 7) / 8];
                int wpos = 0;
                foreach (int s in seqs)
                {
                    WindowBunch b = found[s][0];
                    for (int i = 0; i < b.Bits; i++)
                    {
                        if ((b.Src[(b.StartBit + i) >> 3] >> ((b.StartBit + i) & 7) & 1) != 0)
                        {
                            content[(wpos + i) >> 3] |= (byte)(1 << ((wpos + i) & 7));
                        }
                    }
                    wpos += b.Bits;
                }
                windows.Add((name, seqs, content, bits));
                string path = Path.Combine(DebugOut(), $"pc_postinit_{name}.bin");
                File.WriteAllBytes(path, content);
                output.WriteLine($"{name}: chSeq {seqs[0]}..{seqs[^1]} = {bits} bits -> {path}");
            }
            Assert.Equal(13854, windows[0].Bits);
            Assert.Equal(30427, windows[1].Bits);
            Assert.Equal(19242, windows[2].Bits);

            // The first-pass decode: the record heads + the RPC handles + the guid scan.
            foreach ((string name, int[] seqs, byte[] content, int bits) in windows)
            {
                output.WriteLine($"== {name} first bits:");
                string head = string.Concat(Enumerable.Range(0, Math.Min(160, bits)).Select(i => (content[i >> 3] >> (i & 7)) & 1));
                output.WriteLine($"   {head}");
                // The [x][1] record form: bit0 = the record kind, then the reads.
                Ue5BitReader r = new(content, bits);
                r.SetBunchEnd(bits);
                for (int q = 0; q < 6 && r.RemainingBunchBits > 32; q++)
                {
                    int at = r.Position;
                    int kind = r.ReadBit();
                    int one = r.ReadBit();
                    ulong? v = r.ReadSip();
                    int np = r.Position;
                    string next = string.Concat(Enumerable.Range(0, 32)
                        .Select(i => (content[(np + i) >> 3] >> ((np + i) & 7)) & 1));
                    output.WriteLine($"   rec[{q}] @{at}: [{kind}][{one}] sip={v} (next 32b: {next})");
                    if (v is null or > 100000) { break; }
                    r.Position = at + 2;   // re-read path: skip the [x][1], let the next loop try the raw SIP chain
                    ulong? len = r.ReadSip();
                    output.WriteLine($"      as [x][1][V=10+len]: v={v} -> if v>=10, len={v - 10} bits");
                    r.Position = at;
                    // advance by the presumed record: [kind][1][SIP V][len bits]
                    if (v >= 10 && (int)(v - 10) is var l && l >= 0 && l < 4096)
                    {
                        r.Position = at + 2;
                        int hdrEnd = r.Position;
                        r.Position = hdrEnd + l;
                    }
                    else break;
                }
            }

            // The session-guid scan (the remap list): every [u64 obj][u32 sid][u32 rnd] with
            // sid=60/rnd=1860730596 (the capture's family) at any bit alignment.
            foreach ((string name, int[] seqs, byte[] content, int bits) in windows)
            {
                var guids = new SortedSet<ulong>();
                for (int shift = 0; shift + 128 <= bits; shift++)
                {
                    ulong v0 = 0, v1 = 0;
                    for (int q = 0; q < 128; q++)
                    {
                        ulong bit = (ulong)((content[(shift + q) >> 3] >> ((shift + q) & 7)) & 1);
                        if (q < 64) { v0 |= bit << q; } else { v1 |= bit << (q - 64); }
                    }
                    if ((uint)(v1 & 0xFFFFFFFF) == 60 && (uint)(v1 >> 32) == 1860730596)
                    {
                        guids.Add(v0);
                    }
                }
                output.WriteLine($"== {name} session-family guids (sid=60 rnd=1860730596): {string.Join(", ", guids.Select(g => g))}");
            }
        }

        private static string DebugOut()
        {
            string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Debugging", "output"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>
        /// Round 28c: the post-init conversation's continuation - the 13 PLAIN reliable
        /// bunches chSeq 1011-1023 (packets 606-618, right after the three windows) and
        /// the wrapped-sequence set that follows (packets 619+: seq 0-8 windows). Extract,
        /// dump, guid-scan, and head-decode each.
        /// </summary>
        [Fact]
        public void Carve_The_Plain_PostInit_Bunches()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // All first occurrences after the join: chSeq 1011..1023 (the pre-wrap plain
            // bunches) and the wrapped seq 0..12 at packets 619+ (the seq wrapped at
            // pkt#619 - disambiguate by packet order: collect ch3 rows in packet order
            // past packet 600, then slice).
            var rows = new List<(int Pkt, int ChSeq, int Bits, byte[] Src, int Start, bool PInit, bool PFinal, bool Partial)>();
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                if (i <= 600) { continue; }
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel == 3)
                    {
                        rows.Add((i, c.ChSeq, c.ContentBitCount, pkt.Raw, c.ContentStartBit, c.PartialInitial, c.PartialFinal, c.IsPartial));
                    }
                }
            }
            // Deduplicate retransmissions: the FIRST row per (chSeq, bits, partial-shape) in packet order,
            // and cap the collection at the first ~30 rows (the immediate continuation only).
            var seen = new HashSet<int>();
            var uniq = new List<(int Pkt, int ChSeq, int Bits, byte[] Src, int Start, bool PInit, bool PFinal, bool Partial)>();
            foreach (var r in rows)
            {
                if (seen.Contains(r.ChSeq) || uniq.Count >= 30) { continue; }
                seen.Add(r.ChSeq);
                uniq.Add(r);
            }
            output.WriteLine($"post-600 ch3 rows (first occurrence per chSeq, first 30): {uniq.Count}");
            foreach (var r in uniq)
            {
                output.WriteLine($"  pkt#{r.Pkt} seq={r.ChSeq} bits={r.Bits} partial={r.Partial} pInit={r.PInit} pFinal={r.PFinal}");
            }

            // The plain bunches 1011-1023 + the wrapped-seq plains 0/1/2 (before window1)
            // and 6 (between the windows): the full continuation in SEND order.
            (int Seq, int Bits)[] plainSpecs =
            [
                (1011, 3064), (1012, 5153), (1013, 3026), (1014, 6020), (1015, 3066),
                (1016, 6036), (1017, 3082), (1018, 6084), (1019, 3226), (1020, 6100),
                (1021, 3122), (1022, 6380), (1023, 1649),
                (0, 7589), (1, 1521), (2, 1557),
                (6, 1860),
            ];
            var plains = new List<byte[]>();
            foreach ((int seq, int wantBits) in plainSpecs)
            {
                var r = uniq.FirstOrDefault(u => u.ChSeq == seq && !u.Partial);
                Assert.True(r != default, $"plain chSeq {seq} missing");
                Assert.Equal(wantBits, r.Bits);
                byte[] content = new byte[(r.Bits + 7) / 8];
                for (int b = 0; b < r.Bits; b++)
                {
                    if ((r.Src[(r.Start + b) >> 3] >> ((r.Start + b) & 7) & 1) != 0)
                    {
                        content[b >> 3] |= (byte)(1 << (b & 7));
                    }
                }
                plains.Add(content);
                File.WriteAllBytes(Path.Combine(DebugOut(), $"pc_postinit_plain_{seq}.bin"), content);

                var guids = new SortedSet<ulong>();
                for (int shift = 0; shift + 128 <= r.Bits; shift++)
                {
                    ulong v0 = 0, v1 = 0;
                    for (int b = 0; b < 128; b++)
                    {
                        ulong bit = (ulong)((content[(shift + b) >> 3] >> ((shift + b) & 7)) & 1);
                        if (b < 64) { v0 |= bit << b; } else { v1 |= bit << (b - 64); }
                    }
                    if ((uint)(v1 & 0xFFFFFFFF) == 60 && (uint)(v1 >> 32) == 1860730596) { guids.Add(v0); }
                }
                if (guids.Count > 0)
                {
                    output.WriteLine($"  seq={seq}: bits={r.Bits} guids={{{string.Join(",", guids)}}}");
                }
            }
            output.WriteLine($"plain total: {plains.Sum(p => p.Length * 8)} bits ({plains.Sum(p => p.Length)}B) across {plains.Count} bunches");

            // The two wrapped-seq windows (seq 3-5 @pkts 623-625, seq 7-9 @pkts 626-628):
            // reassemble + guid-scan (the remap list).
            foreach ((string name, int[] seqs) in new[] { ("wrapped1", new[] { 3, 4, 5 }), ("wrapped2", new[] { 7, 8, 9 }) })
            {
                int bits = seqs.Sum(s => uniq.First(u => u.ChSeq == s && u.Partial).Bits);
                byte[] content = new byte[(bits + 7) / 8];
                int wpos = 0;
                foreach (int s in seqs)
                {
                    var b = uniq.First(u => u.ChSeq == s && u.Partial);
                    for (int i = 0; i < b.Bits; i++)
                    {
                        if ((b.Src[(b.Start + i) >> 3] >> ((b.Start + i) & 7) & 1) != 0)
                        {
                            content[(wpos + i) >> 3] |= (byte)(1 << ((wpos + i) & 7));
                        }
                    }
                    wpos += b.Bits;
                }
                File.WriteAllBytes(Path.Combine(DebugOut(), $"pc_postinit_{name}.bin"), content);
                var guids = new SortedSet<ulong>();
                for (int shift = 0; shift + 128 <= bits; shift++)
                {
                    ulong v0 = 0, v1 = 0;
                    for (int b = 0; b < 128; b++)
                    {
                        ulong bit = (ulong)((content[(shift + b) >> 3] >> ((shift + b) & 7)) & 1);
                        if (b < 64) { v0 |= bit << b; } else { v1 |= bit << (b - 64); }
                    }
                    if ((uint)(v1 & 0xFFFFFFFF) == 60 && (uint)(v1 >> 32) == 1860730596) { guids.Add(v0); }
                }
                output.WriteLine($"{name}: {bits} bits, guids={{{string.Join(",", guids)}}}");
            }
        }
    }
}
