using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// PHASE D-2 (2026-10-12): identify + decode the genuine's ch6 actor — the 123,841-bit
    /// open at pkt#45, the leading candidate for the STORAGE CONTAINER the client's
    /// "TargetStorage does not exist on client yet! Replication race condition!!!" warning
    /// is about (the r49 live run: the ch19 tail's ClientReceiveStoragePayload pushes
    /// ARRIVE — h108 on the pawn's own chain — but their target container never spawns).
    /// This test reassembles the ch6 region, dumps its export section (guids + PATHS via
    /// StripExportSection's onExport), the SNA triple, and the content-block inventory.
    /// </summary>
    public class TmpCh6StorageDecode(ITestOutputHelper output)
    {
        [Fact]
        public void Decode()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fixturePath);
            Assert.NotNull(replay);

            byte[]? content = null;
            int contentBits = 0;
            int pktIndex = 0;
            var reasm = new PartialReassembler(
                region =>
                {
                    if (region.Channel == 6 && region.ChSeq == 955 && region.ContentBits > 0)
                    {
                        content = region.Content;
                        contentBits = region.ContentBits;
                    }
                },
                filterNonActorChannels: true);
            foreach (ReplayPacket pkt in replay!.Packets)
            {
                if (pkt.BunchBits == 0) { pktIndex++; continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reasm.Feed(chunk, pkt.Raw);
                }
                pktIndex++;
            }
            reasm.AbandonAll();
            Assert.NotNull(content);
            var lines = new List<string>
            {
                "=== PHASE D-2 - the genuine ch6 actor decode (2026-10-12) ===",
                $"region: contentBits={contentBits}",
            };

            // head bits (what does the content start with?)
            var head = new List<char>();
            for (int i = 0; i < 64 && i < contentBits; i++)
            {
                head.Add((char)('0' + ((content![i >> 3] >> (i & 7)) & 1)));
            }
            lines.Add($"head bits: {string.Join("", head)}");

            // ---- the export section: guids + paths ----
            var exports = new List<ContentBlockReader.NetworkGuid>();
            int exportEnd = PartialReassembler.StripExportSection(content!, 0, contentBits,
                (ch, g) => exports.Add(g), 6);
            lines.Add($"exportEnd={exportEnd} exports={exports.Count}");
            foreach (ContentBlockReader.NetworkGuid g in exports)
            {
                lines.Add($"  export 0x{g.ObjectId:X}/{g.ServerId}/{g.Randomizer} path='{g.Path ?? "(none)"}'");
            }

            // ---- the SNA + the block inventory from the export end ----
            int start = exportEnd > 0 ? exportEnd : 0;
            var w = new Ue5BitReader(content!, contentBits);
            w.SetBunchEnd(contentBits);
            w.Position = start;
            if (exportEnd > 0)
            {
                FIntrepidNetworkGUID actor = IntrepidNetGuid.Read(ref w);
                FIntrepidNetworkGUID arch = IntrepidNetGuid.Read(ref w);
                FIntrepidNetworkGUID level = IntrepidNetGuid.Read(ref w);
                lines.Add($"SNA: actor=0x{actor.ObjectId:X}/{actor.ServerId}/{actor.Randomizer}" +
                          $" arch=0x{arch.ObjectId:X}/{arch.ServerId}/{arch.Randomizer}" +
                          $" level=0x{level.ObjectId:X}/{level.ServerId}/{level.Randomizer} (post-SNA @{w.Position})");
                // the transform tail (the generic form; the pawn 296-bit variant differs)
                lines.Add($"post-SNA 48 bits: {BitsStr(content!, w.Position, 48)}");
            }

            int n = 0;
            byte[]? rootPayload = null;
            int rootPayloadBits = 0;
            while (w.Position < contentBits && n < 40)
            {
                int before = w.Position;
                ContentBlockReader.ContentBlock? blk;
                try
                {
                    blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
                }
                catch (Exception ex)
                {
                    lines.Add($"  blk[{n}] @+{before} threw: {ex.GetType().Name}: {ex.Message}");
                    break;
                }
                if (blk is null) { lines.Add($"  blk[{n}] @+{before} = null (terminator)"); break; }
                ContentBlockReader.ContentBlock b = blk.Value;
                string extra = b.Type is ContentBlockReader.BlockType.DynamicSubObject or ContentBlockReader.BlockType.StablyNamedSubObject
                    ? $" sub=0x{b.SubGuid.ObjectId:X}/{b.SubGuid.ServerId}/{b.SubGuid.Randomizer} class=0x{b.ClassGuid.ObjectId:X}/{b.ClassGuid.ServerId}/{b.ClassGuid.Randomizer}"
                    : "";
                lines.Add($"  blk[{n}] @+{before} type={b.Type} consumed={b.ConsumedBits} payload={b.PayloadBits}{extra}");
                if (b.Type == ContentBlockReader.BlockType.ActorRootNoRepLayout && b.PayloadBits > rootPayloadBits
                    && b.PayloadBytes is not null && b.PayloadBytes.Length * 8 >= b.PayloadBits)
                {
                    rootPayload = b.PayloadBytes;
                    rootPayloadBits = b.PayloadBits;
                }
                if (b.HardOverflow) { lines.Add("  (hard overflow — stopping)"); break; }
                n++;
            }

            // ---- the root payload's handle inventory: the actor's field vocabulary -> its class ----
            if (rootPayload is not null)
            {
                uint[] bits = new uint[rootPayloadBits];
                for (int i = 0; i < rootPayloadBits; i++) bits[i] = (uint)((rootPayload[i >> 3] >> (i & 7)) & 1);

                (uint, int, bool) ReadBounded(uint[] b2, int pos, int end, uint max)
                {
                    uint mask = 1, val = 0;
                    int p = pos;
                    while (mask != 0)
                    {
                        if (p >= end) return (val, p - pos, true);
                        uint candidate = (b2[p] == 1) ? val | mask : val;
                        mask <<= 1;
                        val = candidate;
                        p++;
                        if (mask + val >= max) break;
                    }
                    return (val, p - pos, false);
                }
                (uint, int, bool) ReadChunked(uint[] b2, int pos, int end)
                {
                    uint val = 0;
                    int shift = 0, p = pos, chunks = 0;
                    while (chunks < 5)
                    {
                        if (p + 8 > end) return (val, p - pos, true);
                        uint b3 = 0;
                        for (int i = 0; i < 8; i++) b3 |= b2[p + i] << i;
                        p += 8;
                        val |= (b3 >> 1) << shift;
                        shift += 7;
                        chunks++;
                        if ((b3 & 1) == 0) return (val, p - pos, false);
                    }
                    return (val, p - pos, true);
                }

                lines.Add("");
                lines.Add($"--- the {rootPayloadBits}b root payload: Max solve + entries ---");
                var best = new List<(uint Max, int Entries)>();
                for (uint max = 8; max <= 4096; max++)
                {
                    int pos = 0, entries = 0;
                    bool ok = true;
                    while (pos < rootPayloadBits)
                    {
                        (uint h, int hb, bool ovf) = ReadBounded(bits, pos, rootPayloadBits, max);
                        if (ovf) { ok = false; break; }
                        pos += hb;
                        (uint len, int lb, bool lov) = ReadChunked(bits, pos, rootPayloadBits);
                        if (lov) { ok = false; break; }
                        pos += lb;
                        if (len > (uint)(rootPayloadBits - pos)) { ok = false; break; }
                        pos += (int)len;
                        entries++;
                    }
                    if (ok && pos == rootPayloadBits) best.Add((max, entries));
                }
                if (best.Count > 0)
                {
                    var plateau = best.GroupBy(b => b.Entries).OrderByDescending(g => g.Key).First();
                    uint chosen = plateau.OrderBy(b => b.Max).Skip(plateau.Count() / 2).First().Max;
                    lines.Add($"clean Maxes={best.Count} (best entry count {plateau.Key} at Max {plateau.Min().Max}..{plateau.Max().Max}); chosen {chosen}");
                    int pos = 0, i2 = 0;
                    var freq = new Dictionary<uint, int>();
                    while (pos < rootPayloadBits)
                    {
                        (uint h, int hb, _) = ReadBounded(bits, pos, rootPayloadBits, chosen);
                        pos += hb;
                        (uint len, int lb, _) = ReadChunked(bits, pos, rootPayloadBits);
                        pos += lb + (int)len;
                        freq[h] = freq.TryGetValue(h, out int c) ? c + 1 : 1;
                        if (i2 < 24) lines.Add($"  entry[{i2}] h={h} len={len}");
                        i2++;
                    }
                    lines.Add($"total entries={i2}");
                    foreach (var g in freq.OrderByDescending(f => f.Value))
                    {
                        lines.Add($"  FREQ h={g.Key} x{g.Value}");
                    }
                }
                else
                {
                    lines.Add("NO clean Max (the payload is not the [handle][len][value] delta form)");
                }
            }

            // ---- the ch19 tail's ClientReceiveStoragePayload (h108) value heads: the TargetStorage guids ----
            // ClientReceiveStoragePayload(UItemStorageComponent* TargetStorage, FItemStorageData) — the
            // param's object ref names the storage component the client says does not exist.
            lines.Add("");
            lines.Add("--- the ch19 h108 (ClientReceiveStoragePayload) value heads ---");
            foreach (int ch19Seq in new[] { 959, 962, 967, 971, 972 })
            {
                byte[]? c19 = null;
                int c19Bits = 0;
                var reasm2 = new PartialReassembler(
                    region =>
                    {
                        if (region.Channel == 19 && region.ChSeq == ch19Seq && region.ContentBits > 0)
                        {
                            c19 = region.Content;
                            c19Bits = region.ContentBits;
                        }
                    },
                    filterNonActorChannels: true);
                foreach (ReplayPacket pkt in replay!.Packets)
                {
                    foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                    {
                        reasm2.Feed(chunk, pkt.Raw);
                    }
                }
                reasm2.AbandonAll();
                if (c19 is null) { lines.Add($"  ch19 chSeq={ch19Seq}: NOT REASSEMBLED"); continue; }

                // The 972 region's FIRST block = a [1][1] ROOT-CHAIN payload (477b) — the
                // mid-session PreInit property-write mechanism (the r47 Phase-A walk chain,
                // on the PAWN's own channel = the leading bIsPhasedOut/phase-in candidate).
                if (ch19Seq == 972)
                {
                    var rRoot = new Ue5BitReader(c19, c19Bits);
                    rRoot.SetBunchEnd(c19Bits);
                    try
                    {
                        ContentBlockReader.ContentBlock rootBlk = ContentBlockReader.ReadBlock(ref rRoot, capturePayload: true, forceUnconditionalGuid: true)!.Value;
                        if (rootBlk.Type == ContentBlockReader.BlockType.ActorRootRepLayout && rootBlk.PayloadBytes is not null)
                        {
                            int rp = rootBlk.PayloadBits;
                            uint[] rbits = new uint[rp];
                            for (int i = 0; i < rp; i++) rbits[i] = (uint)((rootBlk.PayloadBytes[i >> 3] >> (i & 7)) & 1);
                            lines.Add($"  >> ch19 972 [1][1] ROOT-CHAIN payload = {rp}b (the mid-session property-write form)");
                            int rootFlag = (int)rbits[0];
                            // the ordinal SIP (slot51, 8-bit chunks)
                            uint ord = 0; int shift2 = 0, p2 = 1, ch2 = 0;
                            while (ch2 < 5 && p2 + 8 <= rp)
                            {
                                uint b3 = 0;
                                for (int i = 0; i < 8; i++) b3 |= rbits[p2 + i] << i;
                                p2 += 8;
                                ord |= (b3 >> 1) << shift2;
                                shift2 += 7;
                                ch2++;
                                if ((b3 & 1) == 0) break;
                            }
                            lines.Add($"     flag={rootFlag} ordinal SIP={ord} (ends @{p2})");
                            // the raw bit rows + the one-bit positions (for chain reading)
                            var ones = new List<int>();
                            for (int i = 0; i < rp; i++) if (rbits[i] == 1) ones.Add(i);
                            lines.Add($"     1-bit positions ({ones.Count}): " + string.Join(" ", ones));
                            for (int row = 0; row < rp; row += 40)
                            {
                                int len2 = Math.Min(40, rp - row);
                                var sb2 = new System.Text.StringBuilder();
                                for (int i = 0; i < len2; i++) sb2.Append(rbits[row + i]);
                                lines.Add($"     {row,4}..{row + len2,4}: {sb2}");
                            }
                            // guid-anchor sweep (any 128-bit window matching the session family)
                            for (int off = 0; off + 128 <= rp; off++)
                            {
                                ulong o2 = 0; uint s2 = 0, r2 = 0;
                                for (int i = 0; i < 64; i++) o2 |= (ulong)rbits[off + i] << i;
                                for (int i = 0; i < 32; i++) s2 |= (uint)rbits[off + 64 + i] << i;
                                for (int i = 0; i < 32; i++) r2 |= (uint)rbits[off + 96 + i] << i;
                                if (s2 == 60 && o2 != 0 && r2 != 0)
                                {
                                    lines.Add($"     guid@{off}: 0x{o2:X}/{s2}/{r2} (session family)");
                                }
                            }
                        }
                        else
                        {
                            lines.Add($"  >> ch19 972 first block = {rootBlk.Type} (payload {rootBlk.PayloadBits}b) — NOT the root-chain form");
                        }
                    }
                    catch (Exception ex)
                    {
                        lines.Add($"  >> ch19 972 root walk threw: {ex.GetType().Name}");
                    }
                }

                var r19 = new Ue5BitReader(c19, c19Bits);
                r19.SetBunchEnd(c19Bits);
                int walked = 0;
                ContentBlockReader.ContentBlock? b19;
                try { b19 = ContentBlockReader.ReadBlock(ref r19, capturePayload: true, forceUnconditionalGuid: true); }
                catch (Exception ex) { lines.Add($"  ch19 chSeq={ch19Seq}: block walk threw {ex.GetType().Name}"); continue; }
                if (b19 is null || b19.Value.Type != ContentBlockReader.BlockType.ActorRootNoRepLayout || b19.Value.PayloadBytes is null)
                {
                    lines.Add($"  ch19 chSeq={ch19Seq}: first block = {(b19?.Type.ToString() ?? "null")}, not a [0][1] root");
                    continue;
                }
                byte[] p19 = b19.Value.PayloadBytes;
                int p19Bits = b19.Value.PayloadBits;
                uint[] bts = new uint[p19Bits];
                for (int i = 0; i < p19Bits; i++) bts[i] = (uint)((p19[i >> 3] >> (i & 7)) & 1);
                // handle under the ch19 Max ~173 (7-bit read for h=108), then the len SIP, then the value head.
                uint mask = 1, hVal = 0; int p = 0;
                while (mask != 0 && p < p19Bits)
                {
                    uint cand = (bts[p] == 1) ? hVal | mask : hVal;
                    mask <<= 1; hVal = cand; p++;
                    if (mask + hVal >= 173) break;
                }
                // len SIP
                uint len = 0; int shift = 0, chunks = 0;
                while (chunks < 5 && p + 8 <= p19Bits)
                {
                    uint b3 = 0;
                    for (int i = 0; i < 8; i++) b3 |= bts[p + i] << i;
                    p += 8;
                    len |= (b3 >> 1) << shift;
                    shift += 7;
                    chunks++;
                    if ((b3 & 1) == 0) break;
                }
                // the value head: [flag][128-bit guid]?
                int flag = (int)bts[p];
                ulong obj = 0; uint srv = 0, rnd = 0;
                for (int i = 0; i < 64 && p + 1 + i < p19Bits; i++) obj |= (ulong)bts[p + 1 + i] << i;
                for (int i = 0; i < 32 && p + 65 + i < p19Bits; i++) srv |= (uint)bts[p + 65 + i] << i;
                for (int i = 0; i < 32 && p + 97 + i < p19Bits; i++) rnd |= (uint)bts[p + 97 + i] << i;
                lines.Add($"  ch19 chSeq={ch19Seq}: block payload={p19Bits}b, h={hVal} len={len}, value head: flag={flag} guid=0x{obj:X}/{srv}/{rnd}");
            }

            string outPath = RepoPath("Debugging/output/ch6_storage_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines) output.WriteLine(line);
        }

        private static string BitsStr(byte[] content, int pos, int count)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < count && pos + i < content.Length * 8; i++)
            {
                sb.Append((content[(pos + i) >> 3] >> ((pos + i) & 7)) & 1);
            }
            return sb.ToString();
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
