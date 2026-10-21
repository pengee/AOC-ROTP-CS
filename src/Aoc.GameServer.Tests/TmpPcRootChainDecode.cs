using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P2 Phase A (2026-10-12): decode the genuine ch3 OPEN root blob as a WALK CHAIN.
    ///
    /// IDA model (r47, sub_44E4A40 + sub_44E6570 + sub_44E6B90 decompiled this round):
    ///   [1 flag bit]                       (v30; 1 -> a 32-bit 0xABADF00D magic follows)
    ///   [slot51 SIP -> v47]                v47 = the VISIT-COUNT of the first entry to process
    ///   then per PROCESSED entry:
    ///     [the entry's FProperty::SerializeItem value bits]  (vtable+200; the object
    ///      serializer reads a RAW 128-bit FIntrepidNetworkGUID — proven by the anchor)
    ///     [slot51 SIP -> v47 = the visit-count of the NEXT entry to process]
    ///   terminating status 0 (no further entry matches; walker returns 1; the driver
    ///   checks v47 == 0 -> PreInit success). Our 9-bit [0][SIP(0)] = "walk zero nodes".
    ///
    /// Bit-anchored facts in the genuine 519-bit payload (TmpPcRootChangelistDecode r41):
    ///   status@63..70  = 19   (byte 0x26) -> the 19th visited entry = PlayerState
    ///   guid@71..198   = 128-bit raw guid 0x9DCC98/60/1860730596 (the session's PS)
    ///   status@199..206 = 22  (byte 0x2C)
    ///   status@511..518 = 0  (terminator; the payload ends EXACTLY at 519)
    ///
    /// This test enumerates EVERY strictly-increasing status chain that spans the blob
    /// (visit counts only increase — the walk counter pre-increments per entry), then
    /// decodes the canonical chain's value segments against PcSchema/SDK property types.
    /// </summary>
    public class TmpPcRootChainDecode(ITestOutputHelper output)
    {
        [Fact]
        public void DecodeChain()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fixturePath);
            Assert.NotNull(replay);

            var wanted = new HashSet<int> { 954 };
            var regions = new List<(int ChSeq, byte[] Content, int ContentBits)>();
            var reasm = new PartialReassembler(
                region =>
                {
                    if (region.Channel == 3 && region.ContentBits > 0 && wanted.Contains(region.ChSeq))
                    {
                        regions.Add((region.ChSeq, region.Content, region.ContentBits));
                    }
                },
                filterNonActorChannels: true);
            foreach (ReplayPacket pkt in replay!.Packets)
            {
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reasm.Feed(chunk, pkt.Raw);
                }
            }
            reasm.AbandonAll();
            Assert.True(regions.Count == 1, $"expected exactly 1 region 954, got {regions.Count}");

            (_, byte[] content, int contentBits) = regions[0];
            var w = new Ue5BitReader(content, contentBits);
            w.SetBunchEnd(contentBits);
            IntrepidNetGuid.Read(ref w);
            IntrepidNetGuid.Read(ref w);
            IntrepidNetGuid.Read(ref w);
            if (w.ReadBit() == 1)
            {
                if (w.ReadBit() == 1)
                {
                    uint prefix = w.ReadSerializeInt(128);
                    uint numBits = prefix & 0x3F;
                    w.ReadBits(numBits > 0 ? (int)numBits * 3 : 64 * 3);
                }
                else
                {
                    w.ReadBits(96);
                }
            }
            w.ReadBits(3);
            w.ReadBits(40);

            byte[]? rootPayload = null;
            int rootPayloadBits = 0;
            int n = 0;
            while (w.Position < contentBits && n < 16)
            {
                int before = w.Position;
                ContentBlockReader.ContentBlock? blk;
                try
                {
                    blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
                }
                catch (Exception ex)
                {
                    output.WriteLine($"  blk[{n}] @+{before} walk threw: {ex.GetType().Name}: {ex.Message}");
                    break;
                }
                if (blk is null) break;
                ContentBlockReader.ContentBlock b = blk.Value;
                if (b.Type == ContentBlockReader.BlockType.ActorRootRepLayout && b.PayloadBits > 0 && b.PayloadBytes is not null)
                {
                    rootPayload = b.PayloadBytes;
                    rootPayloadBits = b.PayloadBits;
                }
                if (b.HardOverflow) break;
                n++;
            }
            Assert.NotNull(rootPayload);
            Assert.Equal(519, rootPayloadBits);

            uint[] bits = ToBits(rootPayload!, rootPayloadBits);
            var lines = new List<string>
            {
                "=== P2 Phase A - genuine ch3 root WALK-CHAIN decode (2026-10-12) ===",
                $"root payload: {rootPayloadBits}b",
                ""
            };

            // ---- prelude ----
            int flag = (int)bits[0];
            (uint ordinal, int ob, _) = ReadSip(bits, 1, rootPayloadBits);
            lines.Add($"flag@0 = {flag}; ordinal SIP@1..{1 + ob} = {ordinal}");
            Assert.Equal(0, flag);
            Assert.Equal(1u, ordinal);

            // ---- anchors (the chain model's fixed points) ----
            (uint s19, int l19, _) = ReadSip(bits, 63, rootPayloadBits);
            (uint s22, int l22, _) = ReadSip(bits, 199, rootPayloadBits);
            (uint s0, int l0, _) = ReadSip(bits, 511, rootPayloadBits);
            ulong psObj = 0, psHi = 0; uint psSrv = 0, psRnd = 0;
            for (int i = 0; i < 32; i++) psObj |= (ulong)bits[71 + i] << i;
            for (int i = 0; i < 32; i++) psHi |= (ulong)bits[103 + i] << i;
            for (int i = 0; i < 32; i++) psSrv |= (uint)bits[135 + i] << i;
            for (int i = 0; i < 32; i++) psRnd |= (uint)bits[167 + i] << i;
            lines.Add($"ANCHOR status@63 = {s19} ({l19}b)   [names PlayerState]");
            lines.Add($"ANCHOR guid@71..198 = 0x{psHi:X16}{psObj:X16}/{psSrv}/{psRnd} (128b raw)");
            lines.Add($"ANCHOR status@199 = {s22} ({l22}b)");
            lines.Add($"ANCHOR status@511 = {s0} ({l0}b)   [terminator]");
            Assert.Equal(19u, s19);
            Assert.Equal(8, l19);
            Assert.Equal(22u, s22);
            Assert.Equal(8, l22);
            Assert.Equal(0u, s0);
            Assert.Equal(8, l0);
            Assert.Equal(10341528UL, psObj);
            Assert.Equal(60u, psSrv);

            // ---- candidate status SIPs ----
            // A mid-chain status must satisfy: v >= 2 (0 terminates; 1 can never match again
            // because the visit counter already passed 1), v <= 2000, and the SIP is 8..40 bits.
            List<(int Pos, uint Val, int Len)> Candidates(int from, int toExclusive)
            {
                var list = new List<(int, uint, int)>();
                for (int p = from; p + 8 <= toExclusive; p++)
                {
                    (uint v, int len, bool ovf) = ReadSip(bits, p, Math.Min(toExclusive, p + 40));
                    if (ovf || v < 2 || v > 2000) continue;
                    if (p + len > toExclusive) continue;
                    list.Add((p, v, len));
                }
                return list;
            }

            // ---- DFS: all strictly-increasing chains over a region ----
            // A chain is a sequence of statuses (pos, val, len) with increasing pos and val.
            int regionEnd = 63;
            // Segments: [regionStart, c1.Pos) = the value of the ORDINAL-named entry;
            // between consecutive statuses = the value of the status-named entry;
            // [lastEnd, regionEnd) = the value of the last status-named entry.
            var chains = new List<List<(int Pos, uint Val, int Len)>>();
            void Dfs(List<(int Pos, uint Val, int Len)> cur, int lastEnd, uint lastVal)
            {
                if (chains.Count > 5000) return;
                chains.Add(new List<(int, uint, int)>(cur));
                foreach (var (p, v, len) in Candidates(lastEnd, regionEnd))
                {
                    if (p < lastEnd || v <= lastVal) continue;
                    cur.Add((p, v, len));
                    Dfs(cur, p + len, v);
                    cur.RemoveAt(cur.Count - 1);
                }
            }

            // Pre-region [9, 63): statuses in (1, 19) — they must be < the anchor 19.
            regionEnd = 63;
            chains.Clear();
            Dfs(new(), 9, 1);
            var preChains = chains.Where(c => c.All(x => x.Val < 19)).ToList();
            lines.Add("");
            lines.Add($"--- pre-region [9,63): {preChains.Count} increasing chains (visit-1 value = 9..first) ---");
            int shown = 0;
            foreach (var c in preChains.OrderBy(c => c.Count))
            {
                if (shown++ >= 12) { lines.Add("  ... (truncated)"); break; }
                lines.Add("  " + DescribeChain(c, 9, 63));
            }

            // Post-region [207, 511): statuses in (22, ...) — must be > the anchor 22.
            regionEnd = 511;
            chains.Clear();
            Dfs(new(), 207, 22);
            var postChains = chains.Where(c => c.All(x => x.Val > 22)).ToList();
            lines.Add("");
            lines.Add($"--- post-region [207,511): {postChains.Count} increasing chains (visit-22 value = 207..first) ---");
            shown = 0;
            foreach (var c in postChains.OrderBy(c => c.Count))
            {
                if (shown++ >= 12) { lines.Add("  ... (truncated)"); break; }
                lines.Add("  " + DescribeChain(c, 207, 511));
            }

            // ---- the CANONICAL chain (the semantic widths: 192 = 3 doubles, 64, 32) ----
            lines.Add("");
            lines.Add("--- canonical chain (segment widths match FProperty serializer sizes) ---");
            // Pre-region candidates: prefer the SIMPLEST (single 54-bit visit-1 value).
            // Post-region: 24@399 (visit-22 value = 192b = FVector 3 doubles), 52@471
            // (visit-24 value = 64b all-zero), then visit-52 value = 479..510 = 32b.
            (uint v399, int l399, _) = ReadSip(bits, 399, rootPayloadBits);
            (uint v471, int l471, _) = ReadSip(bits, 471, rootPayloadBits);
            lines.Add($"candidate status@399 = {v399} ({l399}b); status@471 = {v471} ({l471}b)");
            Assert.Equal(24u, v399);
            Assert.Equal(8, l399);
            Assert.Equal(52u, v471);
            Assert.Equal(8, l471);

            lines.Add("");
            lines.Add("CHAIN (canonical):");
            lines.Add($"  [flag 0][ordinal 1]");
            lines.Add($"  [visit-1 value: bits 9..62 = 54b]  {HexOfBits(bits, 9, 54)}");
            lines.Add($"  [status 19 -> PlayerState]");
            lines.Add($"  [PS guid: bits 71..198 = 128b]  0x{psHi:X16}{psObj:X16}/{psSrv}/{psRnd}");
            lines.Add($"  [status 22 -> visit-22 = APlayerController SpawnLocation?]");
            lines.Add($"  [visit-22 value: bits 207..398 = 192b (FVector = 3 doubles?)]");
            double d1 = ReadDouble(bits, 207), d2 = ReadDouble(bits, 271), d3 = ReadDouble(bits, 335);
            lines.Add($"      double[0] = {d1:R}");
            lines.Add($"      double[1] = {d2:R}");
            lines.Add($"      double[2] = {d3:R}");
            lines.Add($"  [status 24 -> visit-24 = u64 property?]");
            lines.Add($"  [visit-24 value: bits 407..470 = 64b]  {HexOfBits(bits, 407, 64)}");
            lines.Add($"  [status 52 -> visit-52 = u32/float property?]");
            lines.Add($"  [visit-52 value: bits 479..510 = 32b]  {HexOfBits(bits, 479, 32)}");
            uint tail32 = 0;
            for (int i = 0; i < 32; i++) tail32 |= (uint)bits[479 + i] << i;
            lines.Add($"      u32 = {tail32} (0x{tail32:X8}), float = {BitConverter.UInt32BitsToSingle(tail32):R}");
            lines.Add($"  [status 0: END]");

            // Total consumed check for the canonical chain:
            // 1 + 8 + 54 + 8 + 128 + 8 + 192 + 8 + 64 + 8 + 32 + 8 = 519.
            int total = 1 + 8 + 54 + 8 + 128 + 8 + 192 + 8 + 64 + 8 + 32 + 8;
            lines.Add("");
            lines.Add($"canonical chain consumes {total} bits (payload = {rootPayloadBits})");
            Assert.Equal(rootPayloadBits, total);

            // ---- visit-1's 54-bit value: try the alternative sub-chains too ----
            lines.Add("");
            lines.Add("--- visit-1's 54-bit value: plausible sub-chains ---");
            foreach (var c in preChains)
            {
                // Reconstruct segments for this sub-chain and print them.
                int pos = 9;
                var segs = new List<string>();
                foreach (var (p, v, len) in c)
                {
                    segs.Add($"value[{pos}..{p}) = {p - pos}b {HexOfBits(bits, pos, p - pos)}");
                    segs.Add($"status {v}@{p} ({len}b)");
                    pos = p + len;
                }
                segs.Add($"value[{pos}..63) = {63 - pos}b {HexOfBits(bits, pos, 63 - pos)}");
                lines.Add("  chain: " + string.Join(" | ", segs));
            }

            string outPath = RepoPath("Debugging/output/p2_root_chain_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines) output.WriteLine(line);
        }

        private static string DescribeChain(List<(int Pos, uint Val, int Len)> chain, int regionStart, int regionEnd)
        {
            if (chain.Count == 0) return $"(no mid-status) visit-1 value = {regionEnd - regionStart}b";
            var parts = new List<string>();
            int pos = regionStart;
            foreach (var (p, v, len) in chain)
            {
                parts.Add($"value[{pos}..{p}) = {p - pos}b");
                parts.Add($"s{v}@{p}");
                pos = p + len;
            }
            parts.Add($"value[{pos}..{regionEnd}) = {regionEnd - pos}b");
            return string.Join(" ", parts);
        }

        private static double ReadDouble(uint[] bits, int pos)
        {
            ulong v = 0;
            for (int i = 0; i < 64; i++) v |= (ulong)bits[pos + i] << i;
            return BitConverter.Int64BitsToDouble((long)v);
        }

        // slot51 = sub_14F5750: chunked SIP. 8-bit chunks: bit0 = continuation, bits1..7 =
        // 7 value bits LSB-first, max 5 chunks.
        private static (uint Val, int Bits, bool Overflow) ReadSip(uint[] bits, int pos, int end)
        {
            uint val = 0;
            int shift = 0, p = pos, chunks = 0;
            while (chunks < 5)
            {
                if (p + 8 > end) return (val, p - pos, true);
                uint b = 0;
                for (int i = 0; i < 8; i++) b |= bits[p + i] << i;
                p += 8;
                val |= (b >> 1) << shift;
                shift += 7;
                chunks++;
                if ((b & 1) == 0) return (val, p - pos, false);
            }
            return (val, p - pos, true);
        }

        private static uint[] ToBits(byte[] bytes, int bitCount)
        {
            var bits = new uint[bitCount];
            for (int i = 0; i < bitCount; i++) bits[i] = (uint)((bytes[i >> 3] >> (i & 7)) & 1);
            return bits;
        }

        private static string HexOfBits(uint[] bits, int start, int len)
        {
            if (len <= 0) return "(0b)";
            byte[] buf = new byte[(len + 7) / 8];
            for (int i = 0; i < len; i++)
            {
                if (bits[start + i] == 1) buf[i >> 3] |= (byte)(1 << (i & 7));
            }
            return Convert.ToHexString(buf);
        }

        private static string RepoPath(string relative)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 6; i++)
            {
                string probe = Path.GetFullPath(Path.Combine(dir, relative));
                if (File.Exists(Path.GetFullPath(Path.Combine(dir, "AOC-ROTP-CS.sln")))) return probe;
                dir = Path.GetFullPath(Path.Combine(dir, ".."));
            }
            return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, relative));
        }
    }
}
