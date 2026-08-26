using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schemas;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// M2 topology oracle: decode pawn_open_pkt1152_ch167.bin to recover the real
    /// player-pawn actor-open wire structure — export class path, V3 content-block
    /// stream, the true post-V3 boundary, and the post-V3 property handle sequence.
    /// This is the empirical authority that validates APlayerPawnSchema's handle
    /// order (the SDK gives the set; the capture gives the true ordering).
    /// </summary>
    public class PawnCaptureTopologyTests
    {
        private readonly ITestOutputHelper _output;
        public PawnCaptureTopologyTests(ITestOutputHelper output) => _output = output;

        private static string ResourcesDir =>
            Path.Combine(AppContext.BaseDirectory, "Resources");

        private static byte[] Load(string name) =>
            File.ReadAllBytes(Path.Combine(ResourcesDir, name));

        [Fact]
        public void Ch167_TopologyDump()
        {
            byte[] data = Load("pawn_open_pkt1152_ch167.bin");
            var sb = new StringBuilder();
            sb.AppendLine($"=== pawn_open_pkt1152_ch167.bin : {data.Length}B ({data.Length * 8} bits) ===");
            sb.AppendLine();

            // Try both export-section leading-bit conventions (the reassembled PC fixture
            // has NO leading bit; the raw pawn_actor_open.bin has a leading bHasRepLayoutExport bit).
            foreach (bool leading in new[] { false, true })
            {
                sb.AppendLine($"########## interpretation: leadingBit={leading} ##########");
                Decode(data, leading, sb);
                sb.AppendLine();
            }

            var path = Path.Combine(
                Path.GetDirectoryName(AppContext.BaseDirectory)!,
                "Debugging", "output", "pawn_ch167_topology.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine(sb.ToString());
            _output.WriteLine($"[dump] wrote {path}");
        }

        private static void Decode(byte[] data, bool leading, StringBuilder sb)
        {
            int totalBits = data.Length * 8;
            var r = new Ue5BitReader(data, totalBits);

            int startBit = 0;
            if (leading)
            {
                int b = r.ReadBit();
                sb.AppendLine($"  leading bHasRepLayoutExport = {b}");
            }

            uint num = r.ReadUInt32();
            sb.AppendLine($"  numGuids(export count) = {num}  (at bit {startBit})");
            if (num == 0 || num > 64) { sb.AppendLine("  !! implausible export count — wrong leading-bit convention"); return; }

            // Exports
            var exports = new List<(ulong Obj, uint Srv, uint Rnd, byte Flags, bool HasPath, string? Path, uint? Checksum)>();
            for (int i = 0; i < (int)num; i++)
            {
                var g = IntrepidNetGuid.Read(ref r);
                if (g.ObjectId == 0)
                {
                    exports.Add((g.ObjectId, g.ServerId, g.Randomizer, 0, false, null, null));
                    continue;
                }
                byte flags = (byte)r.ReadUInt8();
                bool hasPath = (flags & 1) != 0;
                string? p = null;
                uint? cks = null;
                if (hasPath)
                {
                    ReadOuterChain(ref r);
                    p = r.ReadFString();
                    if ((flags & 4) != 0) cks = r.ReadUInt32();
                }
                exports.Add((g.ObjectId, g.ServerId, g.Randomizer, flags, hasPath, p, cks));
            }
            sb.AppendLine($"  After exports: bit {r.Position}");
            foreach (var e in exports)
                sb.AppendLine($"    export Obj={e.Obj} Srv={e.Srv} Rnd=0x{e.Rnd:X8} flags=0x{e.Flags:X2} path={e.Path ?? "<none>"} cks={e.Checksum?.ToString("X8") ?? "-"}");

            // SNA: 3 GUIDs + transform
            var actor = IntrepidNetGuid.Read(ref r);
            var arch = IntrepidNetGuid.Read(ref r);
            var lvl = IntrepidNetGuid.Read(ref r);
            sb.AppendLine($"  SNA actor Obj={actor.ObjectId} Srv={actor.ServerId} Rnd=0x{actor.Randomizer:X8}");
            sb.AppendLine($"  SNA arch  Obj={arch.ObjectId}");
            sb.AppendLine($"  SNA level Obj={lvl.ObjectId}");

            bool hasLoc = r.ReadBit() == 1;
            if (hasLoc)
            {
                bool q = r.ReadBit() == 1;
                if (q)
                {
                    uint prefix = r.ReadSerializeInt(128);
                    uint nbits = prefix & 0x3F;
                    sb.AppendLine($"  SNA loc: quantized, prefix={prefix}, nbits={nbits}");
                    if (nbits > 0) r.ReadBits((int)nbits * 3);
                    else r.ReadBits(64 * 3);
                }
                else { r.ReadBits(64); r.ReadBits(64); r.ReadBits(64); }
            }
            sb.AppendLine($"  After SNA: bit {r.Position}");
            int v3Start = r.Position;

            // V3 content blocks via stock reader
            sb.AppendLine($"  --- V3 content blocks (from bit {v3Start}) ---");
            int idx = 0;
            int postV3Bit = -1;
            while (!r.Overflowed && r.RemainingBits > 2)
            {
                int bs = r.Position;
                var blk = ContentBlockReader.ReadBlock(ref r, capturePayload: true);
                if (blk == null) { sb.AppendLine($"  [block {idx}] ReadBlock returned null @bit {bs}"); break; }
                var b = blk.Value;
                string tag = $"[{(b.Type is ContentBlockReader.BlockType.ActorRootRepLayout or ContentBlockReader.BlockType.ActorRootNoRepLayout ? '1' : '0')}{(b.Type is ContentBlockReader.BlockType.ActorRootRepLayout or ContentBlockReader.BlockType.StablyNamedSubObject ? '1' : '0')}]";
                sb.AppendLine($"  [block {idx}] {tag} type={b.Type} @bit {b.StartBit} payloadBits={b.PayloadBits} consumed={b.ConsumedBits} objDel={b.ObjectDeleted} close=0x{b.CloseReason:X2} subObj={b.SubGuid.ObjectId} cls={b.ClassGuid.ObjectId}");
                if (b.PayloadBytes != null && b.PayloadBytes.Length > 0)
                {
                    int show = Math.Min(b.PayloadBytes.Length, 16);
                    sb.AppendLine($"      payload: {Convert.ToHexString(b.PayloadBytes, 0, show)}");
                }
                idx++;
                if (b.Type is ContentBlockReader.BlockType.ActorRootNoRepLayout or ContentBlockReader.BlockType.ActorRootRepLayout && b.PayloadBits == 0)
                {
                    postV3Bit = r.Position;
                    sb.AppendLine($"  *** V3 terminator (actor-root SIP(0)) @bit {bs}; post-V3 starts @bit {postV3Bit} ***");
                    break;
                }
                if (idx > 40) { sb.AppendLine("  safety limit"); break; }
            }

            if (postV3Bit < 0) postV3Bit = r.Position;
            sb.AppendLine($"  Post-V3 region: bit {postV3Bit} .. {totalBits} ({totalBits - postV3Bit} bits)");

            // Post-V3 handle stream — try Form A (SIP(payloadBits) between handle and value)
            if (postV3Bit <= totalBits)
            {
                var r2 = new Ue5BitReader(data, totalBits);
                r2.Position = postV3Bit;
                int maxHandle = APlayerPawnSchema.Properties.Count + 1; // 32
                sb.AppendLine($"  --- Post-V3 Form A: SerializeIntFull(handle,{maxHandle}) + SIP(payloadBits) + value ---");
                int cnt = 0;
                while (!r2.Overflowed && r2.RemainingBits > 4)
                {
                    int posH = r2.Position;
                    uint handle = r2.ReadSerializeIntFull((uint)maxHandle);
                    if (handle >= (uint)maxHandle) { sb.AppendLine($"    terminator handle={handle} @bit {posH}"); break; }
                    ulong? pb = r2.ReadSip();
                    if (pb == null) { sb.AppendLine($"    SIP(null) after handle={handle}"); break; }
                    int payloadBits = (int)pb.Value;
                    var prop = APlayerPawnSchema.Properties.FirstOrDefault(p => p.Handle == (int)handle);
                    string name = prop?.Name ?? $"?h{handle}";
                    string hex = "";
                    if (payloadBits > 0 && payloadBits <= r2.RemainingBits)
                    {
                        var vb = new byte[(payloadBits + 7) / 8];
                        for (int i = 0; i < payloadBits; i++)
                        {
                            int bit = r2.ReadBit();
                            if (bit == 1) vb[i >> 3] |= (byte)(1 << (i & 7));
                        }
                        hex = Convert.ToHexString(vb, 0, Math.Min(vb.Length, 12));
                    }
                    else r2.ReadBits(payloadBits);
                    sb.AppendLine($"    h={handle} ({name}) payloadBits={payloadBits} val={hex}");
                    if (++cnt > 40) break;
                }
            }
        }

        [Fact]
        public void PlayerPawnBunchesRaw_DecodeAsPostV3()
        {
            byte[] data = Load("captured_player_pawn_bunches_raw.bin");
            var sb = new StringBuilder();
            sb.AppendLine($"=== captured_player_pawn_bunches_raw.bin : {data.Length}B ({data.Length * 8} bits) ===");
            int totalBits = data.Length * 8;
            int maxHandle = APlayerPawnSchema.Properties.Count + 1; // 32

            // Try three region starts: 0 (raw), skip 1 leading bit, skip first byte.
            foreach (int skipBits in new[] { 0, 1, 8 })
            {
                sb.AppendLine($"########## skipBits={skipBits} ##########");
                foreach (bool withSip in new[] { true, false })
                {
                    var r2 = new Ue5BitReader(data, totalBits);
                    r2.Position = skipBits;
                    sb.AppendLine($"  --- Form {(withSip ? "A: handle+SIP(payloadBits)+value" : "B: handle+value (no SIP)")} ---");
                    int cnt = 0;
                    while (!r2.Overflowed && r2.RemainingBits > 4)
                    {
                        int posH = r2.Position;
                        uint handle = r2.ReadSerializeIntFull((uint)maxHandle);
                        if (handle >= (uint)maxHandle) { sb.AppendLine($"    terminator handle={handle} @bit {posH}"); break; }
                        int payloadBits;
                        if (withSip)
                        {
                            ulong? pb = r2.ReadSip();
                            if (pb == null) { sb.AppendLine($"    SIP(null) after handle={handle}"); break; }
                            payloadBits = (int)pb.Value;
                        }
                        else payloadBits = 0;
                        var prop = APlayerPawnSchema.Properties.FirstOrDefault(p => p.Handle == (int)handle);
                        string name = prop?.Name ?? $"?h{handle}";
                        if (withSip)
                        {
                            string hex = "";
                            if (payloadBits > 0 && payloadBits <= r2.RemainingBits)
                            {
                                var vb = new byte[(payloadBits + 7) / 8];
                                for (int i = 0; i < payloadBits; i++)
                                {
                                    int bit = r2.ReadBit();
                                    if (bit == 1) vb[i >> 3] |= (byte)(1 << (i & 7));
                                }
                                hex = Convert.ToHexString(vb, 0, Math.Min(vb.Length, 12));
                            }
                            else r2.ReadBits(payloadBits);
                            sb.AppendLine($"    h={handle} ({name}) payloadBits={payloadBits} val={hex}");
                        }
                        else
                        {
                            // no-SIP: read a fixed probe of up to 64 bits as hex, then continue
                            int probe = Math.Min(64, r2.RemainingBits);
                            var vb = new byte[(probe + 7) / 8];
                            for (int i = 0; i < probe; i++)
                            {
                                int bit = r2.ReadBit();
                                if (bit == 1) vb[i >> 3] |= (byte)(1 << (i & 7));
                            }
                            sb.AppendLine($"    h={handle} ({name}) [noSIP probe {probe}b]={Convert.ToHexString(vb, 0, Math.Min(vb.Length, 8))}");
                        }
                        if (++cnt > 60) break;
                    }
                }
            }

            var path = Path.Combine(
                Path.GetDirectoryName(AppContext.BaseDirectory)!,
                "Debugging", "output", "player_pawn_raw_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine(sb.ToString());
            _output.WriteLine($"[dump] wrote {path}");
        }

        private static void ReadOuterChain(ref Ue5BitReader r)
        {
            var g = IntrepidNetGuid.Read(ref r);
            if (g.ObjectId == 0) return;
            int flags = r.ReadUInt8();
            if ((flags & 1) != 0) ReadOuterChain(ref r);
        }
    }
}
