using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P2 round 36 (2026-10-12): the CLIENT-EXACT field-reader solver.
    ///
    /// The live r24 run proved the PS-link bunch reaches the client's property/RPC field
    /// reader (ReadFieldHeaderAndPayload) but fails at GetFromIndex — the wire handle does
    /// not resolve in the per-replicator segment list. IDA ground truth (this round):
    ///   sub_3F2F820 (the [0][1] delta-block field loop) calls sub_3F2DC60 per entry;
    ///   sub_3F2DC60 Mode B reads the handle via slot50 = sub_14F5520 (an EARLY-STOP
    ///   bounded SerializeInt: bits LSB-first, stops once mask+value >= Max, Max =
    ///   headSegment.start+count+1), then NumPayloadBits via slot51 = sub_14F5750
    ///   (8-bit chunks, 7 value bits + bit0 continuation, max 5 chunks).
    ///
    /// This test re-implements both reads bit-exactly and brute-forces the Max that makes
    /// EVERY genuine ch3 post-open window (chSeq 956, 958, 959, 992-possession, 997, 998)
    /// walk cleanly to exact exhaustion — the unique Max (if any) = the client's real
    /// handle-space bound, and the entry tables it yields = the true wire grammar.
    /// It then replays the same reader over OUR emitted possession + PS-link contents to
    /// print the handles the client actually read from our bytes.
    /// </summary>
    public class TmpPcFieldReaderSolve(ITestOutputHelper output)
    {
        [Fact]
        public void Solve()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fixturePath);
            Assert.NotNull(replay);

            // Target windows: (chSeq, pkt-hint-nullable). Only ch3 reliable non-open regions.
            var targets = new Dictionary<int, int>(); // chSeq -> region ordinal (filled during reassembly)
            // Round 40: add the OPEN window (954/955) — the [1][1] root block's 519-bit
            // initial-state payload = the biggest remaining content gap vs the genuine.
            var wanted = new HashSet<int> { 954, 956, 958, 959, 992, 997, 998 };
            var regions = new List<(int ChSeq, byte[] Content, int ContentBits, int Pkt)>();

            int pktIndex = 0;
            var reasm = new PartialReassembler(
                region =>
                {
                    if (region.Channel == 3 && region.ContentBits > 0 && wanted.Contains(region.ChSeq))
                    {
                        regions.Add((region.ChSeq, region.Content, region.ContentBits, pktIndex));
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

            var lines = new List<string>
            {
                "=== P2 round 36 — client-exact field-reader solve (2026-10-12) ===",
                $"target regions reassembled: {regions.Count} of {wanted.Count} wanted",
            };
            foreach ((int chSeq, byte[] content, int bits, int pkt) in regions)
            {
                lines.Add($"  chSeq={chSeq} pkt#{pkt} contentBits={bits}");
            }

            // Extract every actor-root block payload per region (the [x][1] blocks whose
            // payload = the field stream the client loops sub_3F2DC60 over).
            var blocksPerRegion = new List<(int ChSeq, string Tag, byte[] Payload, int PayloadBits)>();
            foreach ((int chSeq, byte[] content, int bits, int pkt) in regions)
            {
                var w = new Ue5BitReader(content, bits);
                w.SetBunchEnd(bits);

                // The OPEN regions (954) carry the SNA before the blocks: 3 raw GUIDs +
                // hasLoc (+ MAIN loc) + hasRot/hasScale/hasVel + the 40-bit tail. Skip it
                // (the TmpCh3PcChainDecode form) so the block walk starts at the [1][1] root.
                if (chSeq == 954)
                {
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
                    w.ReadBits(3);   // hasRot/hasScale/hasVel
                    w.ReadBits(40); // the PC-specific post-transform tail
                }

                int n = 0;
                while (w.Position < bits && n < 16)
                {
                    int before = w.Position;
                    ContentBlockReader.ContentBlock? blk;
                    try
                    {
                        blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
                    }
                    catch (Exception ex)
                    {
                        lines.Add($"  chSeq={chSeq} blk[{n}] @+{before} walk threw: {ex.GetType().Name}");
                        break;
                    }
                    if (blk is null) break;
                    ContentBlockReader.ContentBlock b = blk.Value;
                    if (b.Type is ContentBlockReader.BlockType.ActorRootRepLayout
                        or ContentBlockReader.BlockType.ActorRootNoRepLayout
                        && b.PayloadBits > 0 && b.PayloadBytes is not null)
                    {
                        blocksPerRegion.Add((chSeq, $"blk{n}@+{before}({b.Type})", b.PayloadBytes, b.PayloadBits));
                    }
                    if (b.HardOverflow) break;
                    n++;
                }
            }
            lines.Add("");
            lines.Add($"actor-root blocks collected: {blocksPerRegion.Count}");
            foreach (var (chSeq, tag, pay, pbits) in blocksPerRegion)
            {
                lines.Add($"  chSeq={chSeq} {tag} payload={pbits}b");
            }

            // ---- the client-exact readers ----
            // slot50 = sub_14F5520: bounded early-stop read. Bits LSB-first; after each
            // bit, candidate = value|mask if set; stop when (mask*2) + candidate >= Max.
            static (uint Handle, int Bits, bool Overflow) ReadBounded(uint[] bits, int pos, int end, uint max)
            {
                uint mask = 1, val = 0;
                int p = pos;
                while (mask != 0)
                {
                    if (p >= end) return (val, p - pos, true);
                    uint candidate = (bits[p] == 1) ? val | mask : val;
                    mask <<= 1;
                    val = candidate;
                    p++;
                    if (mask + val >= max) break;
                }
                return (val, p - pos, false);
            }

            // slot51 = sub_14F5750: chunked varint. 8-bit chunks: bit0 = continuation,
            // bits1..7 = 7 value bits (LSB-first). Max 5 chunks.
            static (uint Len, int Bits, bool Overflow) ReadChunked(uint[] bits, int pos, int end)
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

            // Materialize each payload as a bit array once.
            var blockBits = blocksPerRegion
                .Select(t => (t.ChSeq, t.Tag, Bits: ToBits(t.Payload, t.PayloadBits), t.PayloadBits))
                .ToList();

            // Walk one payload under a candidate Max. Clean = exact exhaustion, no overflow.
            static string Walk(uint[] bits, int end, uint max, List<string>? entryLog)
            {
                int pos = 0;
                int n = 0;
                while (pos < end)
                {
                    (uint handle, int hbits, bool ovf) = ReadBounded(bits, pos, end, max);
                    if (ovf) return $"FAIL@{n}(handle-overflow pos={pos})";
                    pos += hbits;
                    (uint len, int lbits, bool lovf) = ReadChunked(bits, pos, end);
                    if (lovf) return $"FAIL@{n}(len-overflow pos={pos})";
                    pos += lbits;
                    if (pos + (int)len > end) return $"FAIL@{n}(value-overrun pos={pos} len={len})";
                    entryLog?.Add($"    entry[{n}] h={handle} (handle {hbits}b) len={len} value@{pos}..{pos + (int)len}");
                    pos += (int)len;
                    n++;
                }
                return pos == end ? "CLEAN" : $"FAIL(pos={pos})";
            }

            // Brute-force Max: require every block in every wanted region to walk CLEAN.
            var goodMaxes = new List<uint>();
            for (uint max = 8; max <= 4000; max++)
            {
                bool all = true;
                foreach (var (chSeq, tag, bits, pbits) in blockBits)
                {
                    if (Walk(bits, pbits, max, null) != "CLEAN") { all = false; break; }
                }
                if (all) goodMaxes.Add(max);
            }
            lines.Add("");
            lines.Add($"brute-force result: {goodMaxes.Count} clean Max values" +
                      (goodMaxes.Count > 0 ? ": " + string.Join(", ", goodMaxes.Take(40)) : ""));
            if (goodMaxes.Count > 40) lines.Add("  (truncated)");

            // For each clean Max (or, if none, the best few), print the entry tables.
            uint showMax = goodMaxes.Count > 0 ? goodMaxes[0] : 64;
            lines.Add("");
            lines.Add($"--- entry tables under Max={showMax} ---");
            foreach (var (chSeq, tag, bits, pbits) in blockBits)
            {
                var log = new List<string>();
                string res = Walk(bits, pbits, showMax, log);
                lines.Add($"  chSeq={chSeq} {tag} ({pbits}b): {res}");
                lines.AddRange(log);
            }

            // ---- OUR emitted bytes under the same reader ----
            lines.Add("");
            lines.Add("--- our emitted bunch contents under the same reader ---");
            var profile = new SpawnProfile { PcChannel = 3, PcChSequence = 404, ServerId = 60 };
            var guidBlock = new PlayerNetGuidBlock
            {
                PlayerController = 16777216UL,
                Pawn = 16777218UL,
                PlayerState = 16777220UL,
            };

            // Our possession content (the live-proven form).
            (byte[] possContent, int possBits) = PossessionEmitter.BuildContent(guidBlock, profile);
            lines.Add($"our possession content: {possBits}b");
            lines.Add("  bits: " + FmtBits(possContent, possBits));
            for (uint max = 8; max <= 1200; max++)
            {
                // The client reads the field stream from the PAYLOAD window (content bit 18
                // onward) - slice it like the genuine block payloads, not from bit 0.
                uint[] bits = ToBits(possContent, possBits).Skip(18).ToArray();
                var log = new List<string>();
                string res = Walk(bits, possBits - 18, max, log);
                if (res == "CLEAN")
                {
                    lines.Add($"  Max={max}: {res} (block payload {BlockPayloadOf(possContent, possBits)}b)");
                    lines.AddRange(log.Take(8).Select(l => "  " + l));
                    break;
                }
            }

            // Our HUD-setup RPC content (the round-36 956 form).
            (byte[] psContent, int psBits) = PcPostOpenPropertyEmitter.BuildHudSetupRpcContent();
            lines.Add($"our HUD-setup RPC content: {psBits}b");
            lines.Add("  bits: " + FmtBits(psContent, psBits));
            foreach (uint max in new uint[] { 64, 117, 264, 593, 1077, 3373 })
            {
                uint[] bits = ToBits(psContent, psBits).Skip(18).ToArray();
                var log = new List<string>();
                string res = Walk(bits, psBits - 18, max, log);
                lines.Add($"  Max={max}: {res}");
                foreach (string l in log.Take(6)) lines.Add("    " + l);
            }

            // ---- decode the value payloads of the guid-param entries ----
            lines.Add("");
            lines.Add("--- value decodes (the guid-param entries) ---");
            foreach (var (chSeq, tag, bits, pbits) in blockBits)
            {
                var log = new List<string>();
                Walk(bits, pbits, showMax, log);
                foreach (string e in log)
                {
                    // entry[N] h=H (handle Nb) len=L value@S..E
                    var mh = System.Text.RegularExpressions.Regex.Match(e, @"h=(\d+).*len=(\d+) value@(\d+)\.\.(\d+)");
                    if (!mh.Success) continue;
                    uint h = uint.Parse(mh.Groups[1].Value);
                    uint len = uint.Parse(mh.Groups[2].Value);
                    int s = int.Parse(mh.Groups[3].Value);
                    if (len is not (>= 129 and <= 131)) continue;
                    // [flag bit][128-bit guid] (+ optional trailing bit)
                    uint[] v = bits.Skip(s).ToArray();
                    int flag = (int)v[0];
                    // FIntrepidNetworkGUID: ObjectId(64) + ServerId(32) + Randomizer(32) = 128 bits.
                    ulong objLo = 0, objHi = 0;
                    uint srv = 0, rnd = 0;
                    for (int i = 0; i < 32; i++) objLo |= (ulong)v[1 + i] << i;
                    for (int i = 0; i < 32; i++) objHi |= (ulong)v[33 + i] << i;
                    for (int i = 0; i < 32; i++) srv |= (uint)v[65 + i] << i;
                    for (int i = 0; i < 32; i++) rnd |= (uint)v[97 + i] << i;
                    lines.Add($"  chSeq={chSeq} {tag}: h={h} len={len} flag={flag} guid=0x{objHi:X16}{objLo:X16} obj={objLo} srv={srv} rnd={rnd}" +
                              (len == 130 ? $" trailing={v[129]}" : ""));
                }
            }

            // Alignment brute-force for the 959 h260 value (130b): find the bit offset where
            // the guid's ServerId lands on 60 (the session's server id — the anchor).
            lines.Add("");
            lines.Add("--- 959 blk2 h260 value alignment (anchor: srv=60) ---");
            foreach (var (chSeq, tag, bits, pbits) in blockBits)
            {
                if (chSeq != 959) continue;
                var log = new List<string>();
                Walk(bits, pbits, showMax, log);
                foreach (string e in log)
                {
                    var mh = System.Text.RegularExpressions.Regex.Match(e, @"h=(\d+).*len=(\d+) value@(\d+)\.\.(\d+)");
                    if (!mh.Success) continue;
                    uint len = uint.Parse(mh.Groups[2].Value);
                    if (len != 130) continue;
                    int s = int.Parse(mh.Groups[3].Value);
                    for (int off = 0; off <= 4; off++)
                    {
                        ulong objLo = 0, objHi = 0;
                        uint srv = 0, rnd = 0;
                        for (int i = 0; i < 32; i++) objLo |= (ulong)bits[s + off + i] << i;
                        for (int i = 0; i < 32; i++) objHi |= (ulong)bits[s + off + 32 + i] << i;
                        for (int i = 0; i < 32; i++) srv |= (uint)bits[s + off + 64 + i] << i;
                        for (int i = 0; i < 32 && s + off + 96 + i < pbits; i++) rnd |= (uint)bits[s + off + 96 + i] << i;
                        string mark = srv == 60 ? "  <<<< srv=60 ANCHOR" : "";
                        lines.Add($"  guidStart=+{off}: obj=0x{objHi:X8}{objLo:X8} ({objLo}) srv={srv} rnd={rnd}{mark}");
                    }
                    // also dump the first 40 bits raw
                    var raw = new System.Text.StringBuilder();
                    for (int i = 0; i < 40; i++) raw.Append(bits[s + i]);
                    lines.Add($"  first 40 value bits: {raw}");
                }
            }

            string outPath = RepoPath("Debugging/output/p2_field_reader_solve.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines.Take(90)) output.WriteLine(line);
        }

        /// <summary>The block payload bit count: [0][1] + chunked SIP consumed, remainder = payload.</summary>
        private static int BlockPayloadOf(byte[] content, int contentBits)
        {
            var r = new Ue5BitReader(content, contentBits);
            r.SetBunchEnd(contentBits);
            r.ReadBit();
            r.ReadBit();
            ulong sip = r.ReadSip() ?? 0;
            int header = r.Position;
            return Math.Min(contentBits - header, (int)sip);
        }

        private static uint[] ToBits(byte[] bytes, int bitCount)
        {
            var bits = new uint[bitCount];
            for (int i = 0; i < bitCount; i++) bits[i] = (uint)((bytes[i >> 3] >> (i & 7)) & 1);
            return bits;
        }

        private static string FmtBits(byte[] bytes, int bitCount)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Math.Min(bitCount, 176); i++)
            {
                sb.Append((bytes[i >> 3] >> (i & 7)) & 1);
                if ((i & 7) == 7 && i + 1 < bitCount) sb.Append(' ');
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
