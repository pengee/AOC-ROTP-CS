using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// PHASE E (2026-10-15): the STRUCTURAL DECODE of the ch19 tail — replacing the
    /// verbatim-probe architecture (the capture bytes + guid remaps = splicing, which the
    /// project intent forbids). The tail = the chSeq 959-983 windows: the 4
    /// ClientReceiveStoragePayload pushes (h108: [1][TargetStorage guid][FItemStorageData]),
    /// the 972 window (the pawn's [1][1] root-chain + sub-object blocks + the 8-bundle),
    /// and the 983 equip delta. This test walks EVERY ch19 region: the export sections
    /// (guids + paths), every content block (type/sub-guid/class/payload), every [0][1]
    /// entry table (the r36 field grammar), the [1][1] root-chain preludes, and the h108
    /// bodies' leading fields (the FItemStorageData grammar: ContainerName etc.).
    /// Deliverable: Debugging/output/tail_structural_decode.txt = the emitter spec.
    /// </summary>
    public class TmpTailStructuralDecode(ITestOutputHelper output)
    {
        [Fact]
        public void Decode()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fixturePath);
            Assert.NotNull(replay);

            var regions = new List<(int ChSeq, byte[] Content, int Bits)>();
            int pktIndex = 0;
            var reasm = new PartialReassembler(
                region =>
                {
                    if (region.Channel == 19 && region.ContentBits > 0
                        && (pktIndex <= 200 || region.ChSeq is 985 or 986))
                    {
                        regions.Add((region.ChSeq, region.Content, region.ContentBits));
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
            regions.Sort((a, b) => a.ChSeq.CompareTo(b.ChSeq));

            var lines = new List<string>
            {
                "=== PHASE E - the ch19 tail STRUCTURAL decode (2026-10-15) ===",
                $"regions: {regions.Count} ({string.Join(", ", regions.Select(r => $"{r.ChSeq}({r.Bits}b)"))})",
            };

            // E-A: the FULL-session ch19 region list (the 983 hunt — the tail's last
            // fragment rides beyond the login window).
            var all = new List<(int ChSeq, int Bits)>();
            var reasmAll = new PartialReassembler(
                region =>
                {
                    if (region.Channel == 19 && region.ContentBits > 0)
                    {
                        all.Add((region.ChSeq, region.ContentBits));
                    }
                },
                filterNonActorChannels: true);
            foreach (ReplayPacket pkt in replay!.Packets)
            {
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reasmAll.Feed(chunk, pkt.Raw);
                }
            }
            reasmAll.AbandonAll();
            lines.Add("");
            lines.Add("--- the full-session ch19 region inventory (bits>100) ---");
            foreach ((int sq, int bts) in all.Where(r => r.Bits > 100).OrderBy(r => r.ChSeq))
            {
                lines.Add($"  chSeq={sq} bits={bts}");
            }

            // E-A: the probe fragment table (the emitted 25 bunches; the partial
            // continuations merge into the reassembled regions).
            lines.Add("");
            lines.Add("--- AppearanceChainTailProbe fragments (chSeq, content bits) ---");
            foreach (Aoc.GameServer.Protocol.Emit.AppearanceChainTailProbe.TailFragment f in
                     Aoc.GameServer.Protocol.Emit.AppearanceChainTailProbe.Fragments)
            {
                lines.Add($"  probe chSeq={f.ChSeq} bits={f.ContentBits}");
            }

            // E-A: the fragment-level EXPORT TABLES (the reassembler discards the per-bunch
            // export sections, so the merged regions never show them — but the probe
            // fragments carry their own content verbatim). The B8/BC/BE path hunt: their
            // guid->path registrations must live in one of these.
            lines.Add("");
            lines.Add("--- the probe fragments' export sections (the guid -> path tables) ---");
            foreach (Aoc.GameServer.Protocol.Emit.AppearanceChainTailProbe.TailFragment f in
                     Aoc.GameServer.Protocol.Emit.AppearanceChainTailProbe.Fragments)
            {
                if (!f.HasExports) continue;
                var fExports = new List<ContentBlockReader.NetworkGuid>();
                int fExportEnd = PartialReassembler.StripExportSection(
                    f.Content, 0, f.ContentBits, (ch, g) => fExports.Add(g), 19);
                lines.Add($"  probe chSeq={f.ChSeq} ({f.ContentBits}b): exportEnd={fExportEnd} entries={fExports.Count}");
                foreach (ContentBlockReader.NetworkGuid g in fExports)
                {
                    lines.Add($"    0x{g.ObjectId:X}/{g.ServerId}/{g.Randomizer} path='{g.Path ?? "(none)"}'");
                }
                if (fExportEnd == 0)
                {
                    // the strip failed: dump the head bits for manual reading
                    var headBits = new System.Text.StringBuilder();
                    for (int i = 0; i < 48 && i < f.ContentBits; i++)
                    {
                        headBits.Append((f.Content[i >> 3] >> (i & 7)) & 1);
                    }
                    lines.Add($"    head: {headBits}");
                }
            }

            foreach ((int chSeq, byte[] content, int bits) in regions)
            {
                lines.Add("");
                lines.Add($"── ch19 chSeq={chSeq} ({bits}b) ──");

                if (chSeq == 955)
                {
                    // E-A: the OPEN — the SNA (3 guids + the transform) precedes the blocks.
                    // Brute-scan the block-start offset: the true offset = the one where the
                    // block walk consumes the region to its end with a plausible block count.
                    var sna = new Ue5BitReader(content, bits);
                    sna.SetBunchEnd(bits);
                    FIntrepidNetworkGUID a1 = IntrepidNetGuid.Read(ref sna);
                    FIntrepidNetworkGUID a2 = IntrepidNetGuid.Read(ref sna);
                    FIntrepidNetworkGUID a3 = IntrepidNetGuid.Read(ref sna);
                    lines.Add($"  SNA: actor=0x{a1.ObjectId:X}/{a1.ServerId} arch=0x{a2.ObjectId:X}/{a2.ServerId} level=0x{a3.ObjectId:X}/{a3.ServerId} (post-gu @{sna.Position})");
                    int bestOff = -1, bestBlocks = 0;
                    for (int off = 487; off < sna.Position + 900; off++)  // the documented SNA total = 487b (the r30-33 work)
                    {
                        var scan = new Ue5BitReader(content, bits);
                        scan.SetBunchEnd(bits);
                        scan.Position = off;
                        int bn = 0;
                        bool familyOk = true;
                        while (scan.Position < bits && bn < 14)
                        {
                            ContentBlockReader.ContentBlock? b2;
                            try { b2 = ContentBlockReader.ReadBlock(ref scan, capturePayload: false, forceUnconditionalGuid: true); }
                            catch { break; }
                            if (b2 is null || b2.Value.HardOverflow) break;
                            if (bn == 0 && b2.Value.Type is ContentBlockReader.BlockType.DynamicSubObject or ContentBlockReader.BlockType.StablyNamedSubObject
                                && b2.Value.SubGuid.ServerId != 60)
                            {
                                familyOk = false;
                            }
                            bn++;
                        }
                        if (familyOk && scan.Position >= bits - 8 && bn is >= 8 and <= 11)
                        {
                            bestOff = off; bestBlocks = bn;
                            break;
                        }
                    }
                    lines.Add($"  block-start scan: best offset = {bestOff} ({bestBlocks} blocks to the end)");
                    if (bestOff > 0)
                    {
                        var w955 = new Ue5BitReader(content, bits);
                        w955.SetBunchEnd(bits);
                        w955.Position = bestOff;
                        int bn = 0;
                        while (w955.Position < bits && bn < 14)
                        {
                            int before2 = w955.Position;
                            ContentBlockReader.ContentBlock? nb;
                            try { nb = ContentBlockReader.ReadBlock(ref w955, capturePayload: true, forceUnconditionalGuid: true); }
                            catch (Exception ex2) { lines.Add($"  blk[{bn}] @+{before2} threw {ex2.GetType().Name}"); break; }
                            if (nb is null || nb.Value.HardOverflow) { lines.Add($"  blk[{bn}] @+{before2} = null/overflow (stop)"); break; }
                            ContentBlockReader.ContentBlock b2 = nb.Value;
                            string tag2 = b2.Type is ContentBlockReader.BlockType.DynamicSubObject or ContentBlockReader.BlockType.StablyNamedSubObject
                                ? $" sub=0x{b2.SubGuid.ObjectId:X}/{b2.SubGuid.ServerId}" : "";
                            lines.Add($"  blk[{bn}] @+{before2} {b2.Type} consumed={b2.ConsumedBits} payload={b2.PayloadBits}{tag2}");
                            bn++;
                        }
                        lines.Add($"  transform bits ({sna.Position}..{bestOff}): " + string.Join("", Enumerable.Range(sna.Position, bestOff - sna.Position).Select(i => (content[i >> 3] >> (i & 7)) & 1)));
                    }
                }

                // the export section (guids + paths)
                var exports = new List<ContentBlockReader.NetworkGuid>();
                int exportEnd = PartialReassembler.StripExportSection(content, 0, bits, (ch, g) => exports.Add(g), 19);
                if (exportEnd > 0)
                {
                    lines.Add($"  exports ({exportEnd}b):");
                    foreach (ContentBlockReader.NetworkGuid g in exports)
                    {
                        lines.Add($"    0x{g.ObjectId:X}/{g.ServerId}/{g.Randomizer} path='{g.Path ?? "(none)"}'");
                    }
                }

                // the blocks
                var w = new Ue5BitReader(content, bits);
                w.SetBunchEnd(bits);
                w.Position = exportEnd;
                int n = 0;
                while (w.Position < bits && n < 200)
                {
                    int before = w.Position;
                    ContentBlockReader.ContentBlock? blk;
                    try
                    {
                        blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
                    }
                    catch (Exception ex)
                    {
                        lines.Add($"  blk[{n}] @+{before} threw: {ex.GetType().Name}");
                        break;
                    }
                    if (blk is null) { break; }
                    ContentBlockReader.ContentBlock b = blk.Value;
                    string tag = b.Type switch
                    {
                        ContentBlockReader.BlockType.DynamicSubObject or ContentBlockReader.BlockType.StablyNamedSubObject
                            => $"sub=0x{b.SubGuid.ObjectId:X}/{b.SubGuid.ServerId} class=0x{b.ClassGuid.ObjectId:X}",
                        _ => "",
                    };
                    lines.Add($"  blk[{n}] @+{before} {b.Type} consumed={b.ConsumedBits} payload={b.PayloadBits} {tag}");
                    if (b.Type is ContentBlockReader.BlockType.StablyNamedSubObject or ContentBlockReader.BlockType.DynamicSubObject
                        && b.PayloadBits > 0 && b.PayloadBytes is not null && b.PayloadBytes.Length * 8 >= b.PayloadBits)
                    {
                        // E-B: the component state payloads — the DUAL-GRAMMAR decode (the
                        // root-chain form vs the [handle][len][value] field form); the winner
                        // = the synthetic emitter's per-component schema.
                        DecodeComponentPayload(b.PayloadBytes, b.PayloadBits, ComponentName(b.SubGuid.ObjectId), lines);
                    }
                    if (b.Type is ContentBlockReader.BlockType.ActorRootNoRepLayout && b.PayloadBits > 0 && b.PayloadBytes is not null && b.PayloadBytes.Length * 8 >= b.PayloadBits)
                    {
                        DecodeNoRepRoot(b.PayloadBytes, b.PayloadBits, lines);
                    }
                    if (b.Type is ContentBlockReader.BlockType.ActorRootRepLayout && b.PayloadBits > 0 && b.PayloadBytes is not null && b.PayloadBytes.Length * 8 >= b.PayloadBits)
                    {
                        // the [1][1] root-chain prelude
                        byte[] p = b.PayloadBytes;
                        int flag = (p[0] >> 0) & 1;
                        uint ord = 0; int shift = 0, pp = 1, ch2 = 0;
                        while (ch2 < 5 && pp + 8 <= b.PayloadBits)
                        {
                            uint bb = 0;
                            for (int i = 0; i < 8; i++) bb |= (uint)((p[(pp + i) >> 3] >> ((pp + i) & 7)) & 1) << i;
                            pp += 8;
                            ord |= (bb >> 1) << shift;
                            shift += 7;
                            ch2++;
                            if ((bb & 1) == 0) break;
                        }
                        lines.Add($"      ROOT-CHAIN prelude: flag={flag} ordinal={ord}");
                    }
                    if (b.HardOverflow) break;
                    n++;
                }
            }

            string outPath = RepoPath("Debugging/output/tail_structural_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines) output.WriteLine(line);
        }

        /// <summary>Walk one [0][1] root payload with the r36 field grammar (the ch19 Max
        /// plateau ~109..236; use 173) and decode the h108 bodies' leading fields.</summary>
        private static void DecodeNoRepRoot(byte[] payload, int payloadBits, List<string> lines)
        {
            uint[] bits = new uint[payloadBits];
            for (int i = 0; i < payloadBits; i++) bits[i] = (uint)((payload[i >> 3] >> (i & 7)) & 1);

            (uint, int, bool) ReadBounded(int pos, uint max)
            {
                uint mask = 1, val = 0;
                int p = pos;
                while (mask != 0)
                {
                    if (p >= payloadBits) return (val, p - pos, true);
                    uint candidate = (bits[p] == 1) ? val | mask : val;
                    mask <<= 1;
                    val = candidate;
                    p++;
                    if (mask + val >= max) break;
                }
                return (val, p - pos, false);
            }
            (uint, int, bool) ReadChunked(int pos)
            {
                uint val = 0;
                int shift = 0, p = pos, chunks = 0;
                while (chunks < 5)
                {
                    if (p + 8 > payloadBits) return (val, p - pos, true);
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

            int pos = 0;
            int idx = 0;
            while (pos < payloadBits)
            {
                (uint h, int hb, bool ovf) = ReadBounded(pos, 173);
                if (ovf) { lines.Add($"      entry[{idx}] handle-overflow @{pos}"); return; }
                pos += hb;
                (uint len, int lb, bool lov) = ReadChunked(pos);
                if (lov) { lines.Add($"      entry[{idx}] len-overflow @{pos}"); return; }
                pos += lb;
                if (len > (uint)(payloadBits - pos)) { lines.Add($"      entry[{idx}] h={h} len={len} OVERRUN"); return; }
                lines.Add($"      entry[{idx}] h={h} len={len} value@{pos}..{pos + (int)len}");
                if (h == 108 && len > 130)
                {
                    // E-B: the FItemStorageData head sweep — the four containers share the
                    // structural form and differ in the name/id field. Multi-interpretation dump.
                    int v = pos;
                    int f0 = (int)bits[v];
                    ulong tObj = 0; uint tSrv = 0, tRnd = 0;
                    for (int i = 0; i < 64; i++) tObj |= (ulong)bits[v + 1 + i] << i;
                    for (int i = 0; i < 32; i++) tSrv |= (uint)bits[v + 65 + i] << i;
                    for (int i = 0; i < 32; i++) tRnd |= (uint)bits[v + 97 + i] << i;
                    lines.Add($"        TargetStorage: flag={f0} guid=0x{tObj:X}/{tSrv}/{tRnd}");
                    int body = v + 129;
                    // (a) FString as [int32 len][bytes]
                    uint sl = 0;
                    for (int i = 0; i < 32; i++) sl |= (uint)bits[body + i] << i;
                    lines.Add($"        FItemStorageData head interpretations (body@{body}):");
                    lines.Add($"          (a) FString[int32 len]={sl}");
                    // (b) the first four u32 fields raw
                    for (int w2 = 0; w2 < 4; w2++)
                    {
                        uint fw = 0;
                        for (int i = 0; i < 32 && body + w2 * 32 + i < payloadBits; i++) fw |= (uint)bits[body + w2 * 32 + i] << i;
                        float ff = BitConverter.UInt32BitsToSingle(fw);
                        lines.Add($"          u32[{w2}] = {fw} (0x{fw:X8}) float={ff}");
                    }
                    var sb2b = new System.Text.StringBuilder();
                    for (int i = 0; i < 200 && body + i < payloadBits; i++) sb2b.Append(bits[body + i]);
                    lines.Add($"          head200: {sb2b}");
                }
                if (h == 108 && len > 130)
                {
                    // ClientReceiveStoragePayload: [flag 1][128-bit TargetStorage guid][FItemStorageData]
                    int v = pos;
                    int f = (int)bits[v];
                    ulong obj = 0; uint srv = 0, rnd = 0;
                    for (int i = 0; i < 64; i++) obj |= (ulong)bits[v + 1 + i] << i;
                    for (int i = 0; i < 32; i++) srv |= (uint)bits[v + 65 + i] << i;
                    for (int i = 0; i < 32; i++) rnd |= (uint)bits[v + 97 + i] << i;
                    lines.Add($"        TargetStorage: flag={f} guid=0x{obj:X}/{srv}/{rnd}");
                    // FItemStorageData.ContainerName = FString: try [int32 len][bytes] at the body start (v+129)
                    int body = v + 129;
                    uint strLen = 0;
                    for (int i = 0; i < 32 && body + i < payloadBits; i++) strLen |= (uint)bits[body + i] << i;
                    if (strLen is > 0 and < 256)
                    {
                        var sb = new System.Text.StringBuilder();
                        for (int i = 0; i < (int)strLen - 1 && body + 32 + i * 8 + 7 < payloadBits; i++)
                        {
                            byte c = 0;
                            for (int k = 0; k < 8; k++) c |= (byte)(bits[body + 32 + i * 8 + k] << k);
                            if (c is >= 32 and < 127) sb.Append((char)c);
                        }
                        lines.Add($"        ContainerName?: len={strLen} '{sb}'");
                    }
                    // dump the next 96 bits after the string candidate for the float fields
                    int after = body + 32 + Math.Max(0, (int)strLen - 1) * 8;
                    var rowBits = new System.Text.StringBuilder();
                    for (int i = 0; i + after < payloadBits && i < 128; i++) rowBits.Append(bits[after + i]);
                    lines.Add($"        body+ : {rowBits}");
                }
                pos += (int)len;
                idx++;
            }
        }


        /// <summary>The twelve-component tree (E-A: the 972 export bundle + the 955 blocks).</summary>
        private static string ComponentName(ulong objId) => objId switch
        {
            0x9DCCA4 => "BaseCharacterInfo",
            0x9DCCA6 => "CombatInfo",
            0x9DCCA8 => "OwnerInfo",
            0x9DCCAA => "BackpackComponent",
            0x9DCCAC => "EquipmentComponent",
            0x9DCCAE => "QuestStorageComponent",
            0x9DCCB0 => "RewardStorageComponent",
            0x9DCCB2 => "CharacterAppearance",
            0x9DCCB4 => "ResourceStorageComponent",
            0x9DCCB8 => "AlignmentComponent",
            0x9DCCBC => "AbilityComponent",
            0x9DCCBE => "StatsComponent",
            _ => $"guid-0x{objId:X}",
        };

        /// <summary>E-B: the dual-grammar decode of one component state payload —
        /// (a) the ROOT-CHAIN form ([flag][ordinal SIP][values][status SIPs]) and
        /// (b) the [handle][len][value] field form with a per-payload Max solve.
        /// The clean one = the component's schema form.</summary>
        private static void DecodeComponentPayload(byte[] payload, int payloadBits, string comp, List<string> lines)
        {
            lines.Add($"      [{comp} payload {payloadBits}b]");
            uint[] bits = new uint[payloadBits];
            for (int i = 0; i < payloadBits; i++) bits[i] = (uint)((payload[i >> 3] >> (i & 7)) & 1);

            (uint, int, bool) ReadBounded(int pos, uint max)
            {
                uint mask = 1, val = 0;
                int p = pos;
                while (mask != 0)
                {
                    if (p >= payloadBits) return (val, p - pos, true);
                    uint candidate = (bits[p] == 1) ? val | mask : val;
                    mask <<= 1;
                    val = candidate;
                    p++;
                    if (mask + val >= max) break;
                }
                return (val, p - pos, false);
            }
            (uint, int, bool) ReadChunked(int pos)
            {
                uint val = 0;
                int shift = 0, p = pos, chunks = 0;
                while (chunks < 5)
                {
                    if (p + 8 > payloadBits) return (val, p - pos, true);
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

            // (a) the ROOT-CHAIN prelude
            int flag = (int)bits[0];
            (uint ord, int ob, bool oovf) = ReadChunked(1);
            lines.Add($"        root-chain? flag={flag} ordinal={ord} ({ob}b SIP){(oovf ? " OVF" : "")}");

            // (ab) the ANCHORED+PRUNED DFS (payloads <= 3000b): statuses strictly increasing
            // with jumps <= 64 (the walk visits nearby entries), segments must FULLY contain
            // any session-family guid anchor they overlap, and the chain ends with the
            // verified status-0 terminator at the exact payload end.
            if (!oovf && payloadBits > 24 && payloadBits <= 3000)
            {
                int preludeEnd = 1 + ob;
                // the guid anchors (sid==60 windows)
                var anchors2 = new List<int>();
                for (int off = 0; off + 128 <= payloadBits; off++)
                {
                    uint s2 = 0; ulong o2 = 0; uint r2 = 0;
                    for (int i = 0; i < 32; i++) o2 |= (ulong)bits[off + i] << i;
                    for (int i = 0; i < 32; i++) s2 |= (uint)bits[off + 32 + i] << i;
                    for (int i = 0; i < 32; i++) r2 |= (uint)bits[off + 96 + i] << i;
                    if (s2 == 60 && o2 != 0 && r2 != 0) anchors2.Add(off);
                }
                var complete = new List<List<(int Pos, uint Val, int Len)>>();
                bool SegOk(int sStart, int sEnd)
                {
                    // width plausibility: a property value segment is small unless it
                    // contains an object-reference anchor (a guid) mid-segment.
                    bool containsAnchor = false;
                    foreach (int a in anchors2)
                    {
                        bool overlaps = a < sEnd && a + 128 > sStart;
                        if (overlaps && !(a >= sStart && a + 128 <= sEnd)) return false;
                        if (a >= sStart && a + 128 <= sEnd) containsAnchor = true;
                    }
                    return containsAnchor || (sEnd - sStart) <= 256;
                }
                void Dfs3(List<(int, uint, int)> cur, int lastEnd, uint lastVal)
                {
                    if (complete.Count >= 40 || cur.Count > 8) return;
                    // the terminator: status 0 ending exactly at the payload end, the segment before it must be anchor-consistent
                    if (payloadBits - 8 >= lastEnd && SegOk(lastEnd, payloadBits - 8))
                    {
                        (uint tv, int tl, bool tov) = ReadChunked(payloadBits - 8);
                        if (!tov && tv == 0)
                        {
                            complete.Add(new List<(int, uint, int)>(cur));
                        }
                    }
                    for (int q = lastEnd; q + 8 <= payloadBits - 8; q++)
                    {
                        (uint v2, int l2, bool ov2) = ReadChunked(q);
                        if (ov2 || v2 < 2 || v2 > 2000 || v2 <= lastVal || v2 > lastVal + 64) continue;
                        if (!SegOk(lastEnd, q)) continue;
                        cur.Add((q, v2, l2));
                        Dfs3(cur, q + l2, v2);
                        cur.RemoveAt(cur.Count - 1);
                    }
                }
                Dfs3(new List<(int, uint, int)>(), preludeEnd, ord);
                lines.Add($"        anchored-DFS (ord={ord}, anchors@{string.Join(",", anchors2)}): {complete.Count} complete chains");
                foreach (var ch2 in complete.Take(12))
                {
                    var parts2 = new List<string>();
                    int pos2 = preludeEnd;
                    foreach ((int q, uint v2, int l2) in ch2)
                    {
                        parts2.Add($"val[{pos2}..{q})={q - pos2}b");
                        parts2.Add($"s{v2}");
                        pos2 = q + l2;
                    }
                    parts2.Add($"val[{pos2}..{payloadBits - 8})={payloadBits - 8 - pos2}b");
                    lines.Add("          " + string.Join(" ", parts2));
                }
            }

            // (b) the field-grammar Max solve
            var clean = new List<(uint Max, int Entries)>();
            for (uint max = 8; max <= 4096; max++)
            {
                int pos = 0, entries = 0;
                bool ok = true;
                while (pos < payloadBits)
                {
                    (uint h, int hb, bool ovf) = ReadBounded(pos, max);
                    if (ovf) { ok = false; break; }
                    pos += hb;
                    (uint len, int lb, bool lov) = ReadChunked(pos);
                    if (lov) { ok = false; break; }
                    pos += lb;
                    if (len > (uint)(payloadBits - pos)) { ok = false; break; }
                    pos += (int)len;
                    entries++;
                }
                if (ok && pos == payloadBits) clean.Add((max, entries));
            }
            if (clean.Count > 0)
            {
                var plateau = clean.GroupBy(c => c.Entries).OrderByDescending(g => g.Key).First();
                uint chosen = plateau.OrderBy(c => c.Max).Skip(plateau.Count() / 2).First().Max;
                lines.Add($"        field-grammar? CLEAN at Max {plateau.Min().Max}..{plateau.Max().Max} ({plateau.Key} entries; chosen {chosen})");
                int pos = 0, idx = 0;
                while (pos < payloadBits && idx < 30)
                {
                    (uint h, int hb, _) = ReadBounded(pos, chosen);
                    pos += hb;
                    (uint len, int lb, _) = ReadChunked(pos);
                    pos += lb;
                    lines.Add($"          entry[{idx}] h={h} len={len} value@{pos}..{pos + (int)len}");
                    pos += (int)len;
                    idx++;
                }
            }
            else
            {
                lines.Add("        field-grammar? NO clean Max");
                // dump the first 96 bits for manual reading
                var sbp = new System.Text.StringBuilder();
                for (int i = 0; i < Math.Min(96, payloadBits); i++) sbp.Append(bits[i]);
                lines.Add($"        head: {sbp}");
            }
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
