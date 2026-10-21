using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P2 round 41 (2026-10-12): decode the genuine ch3 OPEN's [1][1] ROOT BLOCK — the
    /// 519-bit payload in the chSeq 954/955 window, the last big unexplored content piece
    /// of the open (ours is 9 bits; the 510-bit difference is the isolated BeginPlay
    /// suspect).
    ///
    /// IDA-grounded model (r41, decompiled sub_44E4A40 / sub_44E6570 / sub_44E6B90 /
    /// sub_44E0900 / sub_3F2F820 / sub_3F2DC60):
    ///   [1 flag bit]                     (v30; if 1 -> a raw 32-bit 0xABADF00D magic follows)
    ///   [slot51 chunked SIP -> v47]      the 1-based ORDINAL of the FRepLayout parent node
    ///                                     the walker (sub_44E6570) must process
    ///   walker: in-memory parent-node walk; sub_44E6B90 (compact) and sub_44E0900
    ///   (non-compact) read NO wire bits (property comparator / data resolver). The only
    ///   wire reads are per-node status SIPs, and EACH STATUS OVERWRITES v47 — PreInit
    ///   returns success iff the FINAL status == 0. Per-node wire cost:
    ///     compact node:    [status SIP]                          => prelude = 17 bits
    ///     non-compact:     [1-bit v56][status SIP][status SIP]  => prelude = 26 bits
    ///   (our live-proven 9-bit form = [flag 0][ordinal 0]: "walk zero nodes", v47 stays 0)
    ///   THEN sub_3F2F820 runs the SAME sub_3F2DC60 field loop as the [0][1] delta blocks:
    ///   [handle][NumPayloadBits][value] entries to exhaustion — the PC's INITIAL
    ///   PROPERTY STATE, handles resolving through the same per-replicator segment list
    ///   (Max ~= 773..1040 per the r36 post-open solve).
    /// Round 40's "0 clean Max" is explained: it walked the field grammar from bit 25
    /// (a misread prelude end under the retired sub_44E55B0 changelist model).
    /// </summary>
    public class TmpPcRootChangelistDecode(ITestOutputHelper output)
    {
        [Fact]
        public void Decode()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fixturePath);
            Assert.NotNull(replay);

            // Reassemble the genuine ch3 open window (chSeq 954 initial + 955 final).
            var wanted = new HashSet<int> { 954 };
            var regions = new List<(int ChSeq, byte[] Content, int ContentBits)>();
            var allRegions = new List<(int Channel, int ChSeq, byte[] Content, int ContentBits)>();
            var reasm = new PartialReassembler(
                region =>
                {
                    allRegions.Add((region.Channel, region.ChSeq, region.Content, region.ContentBits));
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
            var lines = new List<string>
            {
                "=== P2 round 41 - genuine ch3 OPEN root-block decode (2026-10-12) ===",
                $"region 954 reassembled: contentBits={contentBits}",
            };

            // SNA + PC tail skip (the genuine form, same as TmpPcFieldReaderSolve).
            // CAPTURE the 3 SNA guids (actor/archetype/level) — the anchor set for the
            // value-blob guid sweep below.
            var w = new Ue5BitReader(content, contentBits);
            w.SetBunchEnd(contentBits);
            FIntrepidNetworkGUID snaActor = IntrepidNetGuid.Read(ref w);
            FIntrepidNetworkGUID snaArchetype = IntrepidNetGuid.Read(ref w);
            FIntrepidNetworkGUID snaLevel = IntrepidNetGuid.Read(ref w);
            lines.Add($"SNA guids: actor=0x{snaActor.ObjectId:X}/{snaActor.ServerId}/{snaActor.Randomizer}" +
                      $" archetype=0x{snaArchetype.ObjectId:X}/{snaArchetype.ServerId}/{snaArchetype.Randomizer}" +
                      $" level=0x{snaLevel.ObjectId:X}/{snaLevel.ServerId}/{snaLevel.Randomizer}");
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
            w.ReadBits(3);   // hasRot / hasScale / hasVel
            w.ReadBits(40);  // PC-specific post-transform tail
            lines.Add($"SNA + tail skipped; blocks start @+{w.Position}");

            // ---- inventory: walk ALL blocks of the genuine open ----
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
                    lines.Add($"  blk[{n}] @+{before} walk threw: {ex.GetType().Name}: {ex.Message}");
                    break;
                }
                if (blk is null) break;
                ContentBlockReader.ContentBlock b = blk.Value;
                string extra = b.Type is ContentBlockReader.BlockType.DynamicSubObject
                                        or ContentBlockReader.BlockType.StablyNamedSubObject
                    ? $" sub=0x{b.SubGuid.ObjectId:X}/{b.SubGuid.ServerId}/{b.SubGuid.Randomizer}"
                      + $" class=0x{b.ClassGuid.ObjectId:X}/{b.ClassGuid.ServerId}/{b.ClassGuid.Randomizer}"
                    : "";
                lines.Add($"  blk[{n}] @+{before} type={b.Type} consumed={b.ConsumedBits} payloadBits={b.PayloadBits}{extra}");
                if (b.Type == ContentBlockReader.BlockType.ActorRootRepLayout && b.PayloadBits > 0 && b.PayloadBytes is not null)
                {
                    rootPayload = b.PayloadBytes;
                    rootPayloadBits = b.PayloadBits;
                }
                if (b.HardOverflow) break;
                n++;
            }
            Assert.NotNull(rootPayload);
            Assert.True(rootPayloadBits > 100, $"root payload unexpectedly small: {rootPayloadBits}");

            uint[] bits = ToBits(rootPayload!, rootPayloadBits);
            lines.Add("");
            lines.Add($"root payload: {rootPayloadBits}b raw hex: {HexOfBits(bits, 0, rootPayloadBits)}");

            // ---- prelude (IDA r41: the sub_44E4A40 Mode B ordinal chain) ----
            lines.Add("");
            lines.Add("--- prelude (sub_44E4A40 Mode B: [flag][ordinal SIP][status SIPs]) ---");
            int p = 0;
            int flag = (int)bits[p++];
            lines.Add($"flag bit @0 = {flag}" + (flag == 1 ? " (-> 32-bit 0xABADF00D magic follows)" : ""));
            (uint ordinal, int ob, bool oovf) = ReadSip(bits, p, rootPayloadBits);
            p += ob;
            lines.Add($"ordinal SIP @{1}..{p} = {ordinal}" + (oovf ? " (OVERFLOW)" : " (0 = walk zero nodes)"));
            if (flag == 1) p += 32;
            lines.Add($"post-ordinal status-window bits {p}..{p + 32}: "
                      + BitsStr(bits, p, Math.Min(32, rootPayloadBits - p)));

            // ---- value-blob guid-anchor sweep (r41b) ----
            // IDA: the root's remainder = node 0's serialized initial state, read by the
            // per-property serializers (vtable+200 on the node's FProperty, called from
            // sub_44E6B90). Object-reference values serialize as raw 128-bit
            // FIntrepidNetworkGUID (objLo, objHi, srv, rnd) — the wire-proven order for
            // SNA / sub-object / RPC-param guids. Anchors: exact matches against the SNA
            // guid set, or srv == the session's ServerId.
            lines.Add("");
            lines.Add("--- guid-anchor sweep over the root payload ---");
            uint sessionSrv = snaActor.ServerId != 0 ? snaActor.ServerId
                : snaArchetype.ServerId != 0 ? snaArchetype.ServerId : snaLevel.ServerId;
            lines.Add($"session ServerId = {sessionSrv}");
            var anchors = new List<(int Off, ulong Obj, uint Srv, uint Rnd, string Why)>();
            for (int off = 0; off + 128 <= rootPayloadBits; off++)
            {
                ulong objLo = 0, objHi = 0;
                uint srv = 0, rnd = 0;
                for (int i = 0; i < 32; i++) objLo |= (ulong)bits[off + i] << i;
                for (int i = 0; i < 32; i++) objHi |= (ulong)bits[off + 32 + i] << i;
                for (int i = 0; i < 32; i++) srv |= (uint)bits[off + 64 + i] << i;
                for (int i = 0; i < 32; i++) rnd |= (uint)bits[off + 96 + i] << i;
                ulong obj = objLo | (objHi << 32);
                string? why = null;
                if (obj == snaActor.ObjectId && srv == snaActor.ServerId && rnd == snaActor.Randomizer) why = "SNA-ACTOR";
                else if (obj == snaArchetype.ObjectId && srv == snaArchetype.ServerId && rnd == snaArchetype.Randomizer) why = "SNA-ARCH";
                else if (obj == snaLevel.ObjectId && srv == snaLevel.ServerId && rnd == snaLevel.Randomizer) why = "SNA-LEVEL";
                else if (sessionSrv != 0 && srv == sessionSrv && obj != 0 && rnd != 0) why = "srv==session";
                if (why != null) anchors.Add((off, obj, srv, rnd, why));
            }
            foreach (var (off, obj, srv, rnd, why) in anchors)
            {
                lines.Add($"  guid@{off}: obj=0x{obj:X} ({obj}) srv={srv} rnd={rnd}  ({why})");
            }
            // Secondary sweeps: remote-session refs (srv 53/61 with their randomizers) and
            // asset-class refs (srv=0/rnd=0 with a 64-bit obj — the SNA-archetype shape).
            lines.Add("  -- secondary: remote-session + asset-class ref sweep --");
            for (int off = 0; off + 128 <= rootPayloadBits; off++)
            {
                ulong objLo = 0, objHi = 0;
                uint srv = 0, rnd = 0;
                for (int i = 0; i < 32; i++) objLo |= (ulong)bits[off + i] << i;
                for (int i = 0; i < 32; i++) objHi |= (ulong)bits[off + 32 + i] << i;
                for (int i = 0; i < 32; i++) srv |= (uint)bits[off + 64 + i] << i;
                for (int i = 0; i < 32; i++) rnd |= (uint)bits[off + 96 + i] << i;
                ulong obj = objLo | (objHi << 32);
                if (srv == 0 && rnd == 0 && objHi != 0 && (objLo & 1) == 1)
                {
                    lines.Add($"  asset-class-ref?@{off}: obj=0x{obj:X}");
                }
                else if (srv is 53 or 61 && rnd != 0)
                {
                    lines.Add($"  remote-ref?@{off}: obj=0x{obj:X} srv={srv} rnd={rnd}");
                }
            }

            // ---- full bit dump for manual structure reading ----
            lines.Add("");
            lines.Add("--- root payload bit map (40-bit rows) ---");
            for (int rowStart = 0; rowStart < rootPayloadBits; rowStart += 40)
            {
                int len = Math.Min(40, rootPayloadBits - rowStart);
                lines.Add($"{rowStart,4}..{rowStart + len,4}: " + BitsStr(bits, rowStart, len));
            }

            // one-hot positions (where the 1 bits live) for gap analysis
            var ones = new List<int>();
            for (int i = 0; i < rootPayloadBits; i++) if (bits[i] == 1) ones.Add(i);
            lines.Add("");
            lines.Add("1-bit positions: " + string.Join(" ", ones));

            // ---- the genuine session's guid family: every open window's SNA guids ----
            // Confirms the 0x9DCC98 hypothesis: the ch5 (PlayerState) / ch4 (pawn) opens
            // carry their own actor guids in the SNA — the root blob's ref should match one.
            lines.Add("");
            lines.Add("--- every reassembled window's SNA guid triple (first 384 content bits) ---");
            foreach ((int ch, int seq, byte[] c, int cbits) in allRegions)
            {
                if (cbits < 384) continue;
                var r2 = new Ue5BitReader(c, cbits);
                FIntrepidNetworkGUID g1 = IntrepidNetGuid.Read(ref r2);
                FIntrepidNetworkGUID g2 = IntrepidNetGuid.Read(ref r2);
                FIntrepidNetworkGUID g3 = IntrepidNetGuid.Read(ref r2);
                // Plausibility: at least one guid with a nonzero object id.
                if (g1.ObjectId == 0 && g2.ObjectId == 0 && g3.ObjectId == 0) continue;
                lines.Add($"  ch{ch} chSeq={seq} bits={cbits}: actor=0x{g1.ObjectId:X}/{g1.ServerId}/{g1.Randomizer}" +
                          $" arch=0x{g2.ObjectId:X}/{g2.ServerId}/{g2.Randomizer}" +
                          $" level=0x{g3.ObjectId:X}/{g3.ServerId}/{g3.Randomizer}");
            }

            string outPath = RepoPath("Debugging/output/p2_root_changelist_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines) output.WriteLine(line);
        }

        // slot50 = sub_14F5520: bounded early-stop SerializeInt (bits LSB-first; stop when
        // mask*2 + candidate >= Max). Copied bit-exact from TmpPcFieldReaderSolve (r36).
        private static (uint Handle, int Bits, bool Overflow) ReadBounded(uint[] bits, int pos, int end, uint max)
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

        private static string Walk(uint[] bits, int start, int end, uint max, List<string>? entryLog)
        {
            int pos = start;
            int n = 0;
            while (pos < end)
            {
                (uint handle, int hbits, bool ovf) = ReadBounded(bits, pos, end, max);
                if (ovf) return $"FAIL@{n}(handle-overflow pos={pos})";
                pos += hbits;
                (uint len, int lbits, bool lovf) = ReadSip(bits, pos, end);
                if (lovf) return $"FAIL@{n}(len-overflow pos={pos})";
                pos += lbits;
                if (pos + (int)len > end) return $"FAIL@{n}(value-overrun pos={pos} len={len})";
                entryLog?.Add($"    entry[{n}] h={handle} (handle {hbits}b) len={len} value@{pos}..{pos + (int)len}");
                pos += (int)len;
                n++;
            }
            return pos == end ? "CLEAN" : $"FAIL(pos={pos})";
        }

        private static string Interpret(uint[] bits, int s, int len)
        {
            if (len == 0) return "(0 bits)";
            string raw = "raw=" + HexOfBits(bits, s, len);
            if (len == 1) return $"bool={bits[s]} ({raw})";
            if (len == 8) return $"u8={bits[s] | (bits[s + 1] << 1) | (bits[s + 2] << 2) | (bits[s + 3] << 3) | (bits[s + 4] << 4) | (bits[s + 5] << 5) | (bits[s + 6] << 6) | (bits[s + 7] << 7)} ({raw})";
            if (len is >= 129 and <= 131)
            {
                int flag = (int)bits[s];
                ulong objLo = 0, objHi = 0;
                uint srv = 0, rnd = 0;
                for (int i = 0; i < 32; i++) objLo |= (ulong)bits[s + 1 + i] << i;
                for (int i = 0; i < 32; i++) objHi |= (ulong)bits[s + 33 + i] << i;
                for (int i = 0; i < 32; i++) srv |= (uint)bits[s + 65 + i] << i;
                for (int i = 0; i < 32 && s + 97 + i < s + len; i++) rnd |= (uint)bits[s + 97 + i] << i;
                return $"[flag={flag}][guid obj=0x{objHi:X16}{objLo:X16} ({objLo}) srv={srv} rnd={rnd}] ({raw})";
            }
            if (len == 32)
            {
                uint v = 0;
                for (int i = 0; i < 32; i++) v |= (uint)bits[s + i] << i;
                float f = BitConverter.UInt32BitsToSingle(v);
                return $"u32={v} (0x{v:X8}) float={f} ({raw})";
            }
            if (len == 64)
            {
                ulong v = 0;
                for (int i = 0; i < 64; i++) v |= (ulong)bits[s + i] << i;
                return $"u64={v} (0x{v:X16}) ({raw})";
            }
            return raw + " bits=" + BitsStr(bits, s, Math.Min(len, 64));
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

        private static string BitsStr(uint[] bits, int start, int len)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < len; i++)
            {
                sb.Append(bits[start + i]);
                if ((i & 7) == 7 && i + 1 < len) sb.Append(' ');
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
