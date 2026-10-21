using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// PHASE D (2026-10-12): decode the GENUINE server's responses to the client's login
    /// semantic chain. The r48 live run proved the client completes its whole chain —
    /// ServerRequestStorageData -> ServerAcknowledgePossession -> ServerRequestClientLoad
    /// -> ServerClientIsReadyToPhaseIn -> ServerSetPvpFlag — and we answer none of them.
    /// The capture (RPLY) is S→C only, so the client's REQUESTS are not in it, but the
    /// server's RESPONSES are: every post-open [0][1] delta block carries the RPC
    /// entries ([handle][NumPayloadBits][value], the r36 field-reader grammar), and the
    /// v45 field-space map names every handle in the pawn/PC chains
    /// (ServerClientIsReadyToPhaseIn=h77, ServerRequestStorageData=h177,
    /// ClientReceiveStoragePayload=h108, ReliableClientMoveResponsePacked=h76...).
    ///
    /// This test: (1) reassembles EVERY region of EVERY channel, (2) strips each
    /// bunch's export section, (3) walks the content blocks, harvesting the [x][1]
    /// root-block payloads from post-open delta regions, (4) brute-forces the per-channel
    /// handle Max (the r36 early-stop solver), (5) prints the full entry tables
    /// (handle/len/value) + name candidates from the v45 map.
    /// </summary>
    public class TmpPhaseDResponsesDecode(ITestOutputHelper output)
    {
        [Fact]
        public void Decode()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fixturePath);
            Assert.NotNull(replay);

            // ---- 1. reassemble every region of every channel ----
            var all = new List<(int Ch, int ChSeq, byte[] Content, int Bits, int Pkt)>();
            int pktIndex = 0;
            var reasm = new PartialReassembler(
                region =>
                {
                    if (region.ContentBits > 0)
                    {
                        all.Add((region.Channel, region.ChSeq, region.Content, region.ContentBits, pktIndex));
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
            all.Sort((a, b) => a.Pkt != b.Pkt ? a.Pkt.CompareTo(b.Pkt) : a.Ch != b.Ch ? a.Ch.CompareTo(b.Ch) : a.ChSeq.CompareTo(b.ChSeq));

            var lines = new List<string>
            {
                "=== PHASE D - the genuine server's response inventory (2026-10-12) ===",
                $"regions reassembled: {all.Count}",
                ""
            };

            // ---- 2/3. strip exports, walk blocks, harvest root-block payloads ----
            // A region is a DELTA candidate when the block walk (from the export-stripped
            // start) consumes the content without throwing; the channel's OPEN windows
            // (SNA-carrying) will fail or produce garbage — they're tagged and skipped.
            var deltas = new List<(int Ch, int ChSeq, string Tag, uint[] Bits, int BitCount, int Pkt)>();
            var rootChains = new List<(int Ch, int ChSeq, string Tag, uint[] Bits, int BitCount, int Pkt)>();
            var regionSummary = new List<string>();
            foreach ((int ch, int chSeq, byte[] content, int bits, int pkt) in all)
            {
                int exportEnd = PartialReassembler.StripExportSection(content, 0, bits, null, ch);
                var blocks = new List<(ContentBlockReader.BlockType Type, int PayloadBits, byte[]? PayloadBytes, int At)>();
                string status = "delta";
                var w = new Ue5BitReader(content, bits);
                w.SetBunchEnd(bits);
                w.Position = exportEnd;
                int n = 0;
                while (w.Position < bits && n < 24)
                {
                    int before = w.Position;
                    ContentBlockReader.ContentBlock? blk;
                    try
                    {
                        blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
                    }
                    catch (Exception ex)
                    {
                        status = $"THROW@blk{n}({ex.GetType().Name})";
                        break;
                    }
                    if (blk is null) { status = $"null@blk{n}"; break; }
                    ContentBlockReader.ContentBlock b = blk.Value;
                    blocks.Add((b.Type, b.PayloadBits, b.PayloadBytes, before));
                    if (b.HardOverflow) { status = $"overflow@blk{n}"; break; }
                    n++;
                }
                int consumed = w.Position - exportEnd;
                if (consumed < bits - exportEnd - 8) status = $"incomplete({consumed}/{bits - exportEnd})";

                int rootPayloads = 0;
                // Harvest only TRUE delta regions: the walk consumed the whole content
                // (opens are SNA-carrying and always throw/overflow/misalign — their
                // harvested "root" payloads would be SNA-misread garbage that breaks
                // the Max solve; the r36 ch3 regions are the shape we want).
                // [0][1] ActorRootNoRepLayout blocks carry the [handle][len][value]
                // delta entries; [1][1] ActorRootRepLayout blocks carry the ROOT
                // WALK-CHAIN form (mid-session PreInit re-runs) — separate lists.
                if (status == "delta")
                {
                    foreach ((ContentBlockReader.BlockType type, int payloadBits, byte[]? payloadBytes, int at) in blocks)
                    {
                        if (payloadBits > 0 && payloadBytes is not null && payloadBytes.Length * 8 >= payloadBits
                            && (type == ContentBlockReader.BlockType.ActorRootNoRepLayout
                                || type == ContentBlockReader.BlockType.ActorRootRepLayout))
                        {
                            rootPayloads++;
                            var list = type == ContentBlockReader.BlockType.ActorRootNoRepLayout ? deltas : rootChains;
                            list.Add((ch, chSeq, $"blk@+{at}({type})", ToBits(payloadBytes, payloadBits), payloadBits, pkt));
                        }
                    }
                }
                if (regionSummary.Count < 130)
                {
                    regionSummary.Add($"  ch{ch} chSeq={chSeq} pkt#{pkt} bits={bits} exportEnd={exportEnd} blocks={blocks.Count} rootPayloads={rootPayloads} [{status}] " +
                        string.Join(",", blocks.Select(b => b.Type.ToString()[..8])));
                }
                else if (regionSummary.Count == 130)
                {
                    regionSummary.Add($"  ... ({all.Count - 130} more regions; delta payloads harvested from {deltas.Count} regions so far)");
                }
            }
            lines.AddRange(regionSummary);
            lines.Add("");
            lines.Add($"root-block payloads harvested: {deltas.Count}");

            // ---- 4. per-channel Max solve over all harvested payloads ----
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
                    if (len > (uint)(end - pos)) return $"FAIL@{n}(value-overrun pos={pos} len={len})";
                    entryLog?.Add($"    entry[{n}] h={handle} (handle {hbits}b) len={len} value@{pos}..{pos + (int)len}");
                    pos += (int)len;
                    n++;
                }
                return pos == end ? "CLEAN" : $"FAIL(pos={pos})";
            }

            var byChannel = deltas.GroupBy(d => d.Ch).OrderBy(g => g.Key).ToList();
            lines.Add("");
            lines.Add("--- per-channel Max solve (login window pkt#<=200; best clean-count plateau) ---");
            var solvedMax = new Dictionary<int, uint>();
            foreach (var group in byChannel)
            {
                var login = group.Where(d => d.Pkt <= 200).ToList();
                if (login.Count == 0)
                {
                    lines.Add($"  ch{group.Key}: no login-window delta payloads (total {group.Count()})");
                    continue;
                }
                int bestClean = 0;
                var bestMaxes = new List<uint>();
                for (uint max = 8; max <= 4096; max++)
                {
                    int clean = 0;
                    foreach ((_, _, _, uint[] b, int end, _) in login)
                    {
                        if (Walk(b, end, max, null) == "CLEAN") clean++;
                    }
                    if (clean > bestClean) { bestClean = clean; bestMaxes = new List<uint> { max }; }
                    else if (clean == bestClean && clean > 0) bestMaxes.Add(max);
                }
                if (bestClean == 0)
                {
                    lines.Add($"  ch{group.Key}: login payloads={login.Count} — NO Max walks any cleanly");
                    continue;
                }
                uint chosen = bestMaxes[bestMaxes.Count / 2];
                solvedMax[group.Key] = chosen;
                lines.Add($"  ch{group.Key}: login payloads={login.Count}, best clean={bestClean} at Max={bestMaxes[0]}..{bestMaxes[^1]} ({bestMaxes.Count} values; chosen {chosen})");
            }

            // ---- 5. entry tables under the solved Max ----
            lines.Add("");
            lines.Add("--- entry tables (handle/len/value) — the login window (pkt#<=200) ---");
            foreach ((int ch, int chSeq, string tag, uint[] bits, int end, int pkt) in deltas.OrderBy(d => d.Pkt))
            {
                if (pkt > 200) continue;
                if (!solvedMax.TryGetValue(ch, out uint max))
                {
                    lines.Add($"  ch{ch} chSeq={chSeq} pkt#{pkt} {tag} ({end}b): NO SOLVED MAX");
                    continue;
                }
                var entries = new List<string>();
                string result = Walk(bits, end, max, entries);
                lines.Add($"  ch{ch} chSeq={chSeq} pkt#{pkt} {tag} ({end}b) max={max}: {result}");
                foreach (string e in entries)
                {
                    // extract the value bits for hex
                    var m = System.Text.RegularExpressions.Regex.Match(e, @"h=(\d+) \(handle (\d+)b\) len=(\d+) value@(\d+)\.\.(\d+)");
                    if (!m.Success) { lines.Add(e); continue; }
                    uint h = uint.Parse(m.Groups[1].Value);
                    int s = int.Parse(m.Groups[4].Value), e2 = int.Parse(m.Groups[5].Value);
                    string hex = e2 > s ? HexOfBits(bits, s, e2 - s) : "(0b)";
                    lines.Add($"{e}  [{NamesFor(ch, h)}]  value={hex}");
                }
            }

            // ---- 6. name candidates + per-channel handle frequencies ----
            var freq = new Dictionary<(int Ch, uint H), int>();
            foreach ((int ch, _, _, uint[] bits, int end, _) in deltas)
            {
                if (!solvedMax.TryGetValue(ch, out uint max)) continue;
                int pos = 0;
                while (pos < end)
                {
                    (uint h, int hb, bool ovf) = ReadBounded(bits, pos, end, max);
                    if (ovf) break;
                    pos += hb;
                    (uint len, int lb, bool lov) = ReadChunked(bits, pos, end);
                    if (lov) break;
                    pos += lb + (int)len;
                    var key = (ch, h);
                    freq[key] = freq.TryGetValue(key, out int c) ? c + 1 : 1;
                }
            }
            lines.Add("");
            lines.Add("--- per-channel handle frequencies (+ name candidates from the v45 map) ---");
            foreach (var group in freq.GroupBy(k => k.Key.Ch).OrderBy(g => g.Key))
            {
                lines.Add($"  ch{group.Key}:");
                foreach (((_, uint h), int count) in group.OrderByDescending(k => k.Value))
                {
                    lines.Add($"    h={h,-4} x{count,-3} {NamesFor(group.Key, h)}");
                }
            }

            // ---- 7. the mid-session [1][1] ROOT-CHAIN payloads (the walk-chain form) ----
            lines.Add("");
            lines.Add($"--- mid-session [1][1] ROOT-CHAIN payloads (login window): {rootChains.Count(r => r.Pkt <= 200)} of {rootChains.Count} ---");
            foreach ((int ch, int chSeq, string tag, uint[] bits, int end, int pkt) in rootChains.OrderBy(r => r.Pkt))
            {
                if (pkt > 200) continue;
                int flag = (int)bits[0];
                (uint ord, int ob, bool ovf) = ReadChunked(bits, 1, Math.Min(end, 41));
                lines.Add($"  ch{ch} chSeq={chSeq} pkt#{pkt} {tag} ({end}b): flag={flag} ordinal={ord} ({ob}b SIP){(ovf ? " OVF" : "")}");
            }

            string outPath = RepoPath("Debugging/output/phased_responses_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines) output.WriteLine(line);
        }

        /// <summary>Every FN name in the v45 map registered at handle h (any node — the
        /// map spans several actors' chains, so a handle may have multiple candidates).</summary>
        private static readonly Dictionary<uint, List<string>> MapNames = LoadMapNames();

        private static Dictionary<uint, List<string>> LoadMapNames()
        {
            var map = new Dictionary<uint, List<string>>();
            string? path = null;
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 6; i++)
            {
                string probe = Path.GetFullPath(Path.Combine(dir, "Debugging/output/v45_field_space_map.txt"));
                if (File.Exists(Path.GetFullPath(Path.Combine(dir, "AOC-ROTP-CS.sln")))) { path = probe; break; }
                dir = Path.GetFullPath(Path.Combine(dir, ".."));
            }
            if (path is null || !File.Exists(path)) return map;
            foreach (string line in File.ReadAllLines(path))
            {
                var m = System.Text.RegularExpressions.Regex.Match(line, @"^\s*h=(\d+)\s+FN\s+(\S+)");
                if (!m.Success) continue;
                uint h = uint.Parse(m.Groups[1].Value);
                if (!map.TryGetValue(h, out List<string>? names)) map[h] = names = new List<string>();
                if (!names.Contains(m.Groups[2].Value)) names.Add(m.Groups[2].Value);
            }
            return map;
        }

        private static string NamesFor(int ch, uint h)
        {
            if (!MapNames.TryGetValue(h, out List<string>? names) || names.Count == 0) return "(?)";
            string all = string.Join("/", names);
            return all.Length > 100 ? all[..100] : all;
        }

        private static uint[] ToBits(byte[] bytes, int bitCount)
        {
            var bits = new uint[bitCount];
            for (int i = 0; i < bitCount; i++) bits[i] = (uint)((bytes[i >> 3] >> (i & 7)) & 1);
            return bits;
        }

        private static string HexOfBits(uint[] bits, int start, int len)
        {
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
