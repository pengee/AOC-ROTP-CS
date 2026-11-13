// P6-b step 1 (scratch): structural ground truth of the CAPTURED storage grids.
// (a) All six captures (ch3 PcPostInitWindowProbe W1/W2/W3 at h237/1040; ch19 tail 959/962/967 at
//     h108/128): the u32s at body+0 (ContainerName FString len), +64 (f1), +546 (f2); then the typed
//     read of 578..739 as the r69 FastArray-delta header form [u32 alloc][u64 0][u32 changed][1b][u32]
//     and the non-zero map of 578..780 (is the header region all-zero in the EMPTY W1/W3?).
// (b) The Equipment bodies (ch3 + ch19): design-id scan (0x5429E4xx/0x5429E5xx family, every bit
//     offset, lo/hi halves), set-bit GAP histogram (record stride), and the first cluster starts
//     dumped as 12 u32 words each.
// Goal: what an EMPTY-BUT-VALID Equipment must write (which fields are load-bearing for the client's
// consumption length) - the r82/r84b zero-fill under-consumed and Mismatch-read. Scratch: prints.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6bGrid(ITestOutputHelper output)
{
    private static byte[] MergeTail(int fragStart, int fragCount)
    {
        var frags = AppearanceChainTailProbe.Fragments;
        int total = 0; for (int i = fragStart; i < fragStart + fragCount; i++) total += frags[i].ContentBits;
        var dst = new byte[(total + 7) / 8]; int bit = 0;
        for (int i = fragStart; i < fragStart + fragCount; i++)
            for (int b = 0; b < frags[i].ContentBits; b++, bit++)
                if (((frags[i].Content[b >> 3] >> (b & 7)) & 1) != 0)
                    dst[bit >> 3] |= (byte)(1 << (bit & 7));
        return dst;
    }

    private (int body, uint f1, uint f2, ulong valueBits, uint handle) ParseEnv(
        byte[] buf, int bits, int pInit, uint max)
    {
        var r = new Ue5BitReader(buf, bits); r.SetBunchEnd(bits); r.Position = pInit;
        Assert.Equal(0, r.ReadBit()); Assert.Equal(1, r.ReadBit());
        r.ReadSip();
        uint handle = r.ReadSerializeInt(max);
        ulong valueBits = r.ReadSip()!.Value;
        Assert.Equal(1, r.ReadBit());                       // TargetStorage flag
        r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();
        int body = r.Position;
        var rr = new Ue5BitReader(buf, bits); rr.Position = body; uint len = rr.ReadUInt32();
        rr.Position = body + 64; uint f1 = rr.ReadUInt32();
        rr.Position = body + 546; uint f2 = rr.ReadUInt32();
        output.WriteLine($"  FString len u32@0 = {len}; f1 u32@64 = {f1}; f2 u32@546 = {f2}; h={handle} valueBits={valueBits}");
        return (body, f1, f2, valueBits, handle);
    }

    private void HeaderRegion(byte[] buf, int bits, int body, int bodyLen, string tag)
    {
        // the r69 FastArray-delta header form at body+578: [u32][u64][u32][1b][u32]
        var r = new Ue5BitReader(buf, bits); r.Position = body + 578;
        uint a0 = r.ReadUInt32();
        ulong a1 = ((ulong)r.ReadUInt32()) | (((ulong)r.ReadUInt32()) << 32);
        uint a2 = r.ReadUInt32();
        int a3 = r.ReadBit();
        uint a4 = r.ReadUInt32();
        output.WriteLine($"  {tag} header@578: u32={a0} u64=0x{a1:X} u32={a2} bit={a3} u32={a4} (ends @{578 + 161})");
        // nonzero map of 578..780
        var nz = new List<int>();
        for (int i = 578; i < Math.Min(780, bodyLen); i++)
            if (((buf[(body + i) >> 3] >> ((body + i) & 7)) & 1) != 0) nz.Add(i);
        output.WriteLine($"  {tag} nonzero 578..780: {nz.Count}{(nz.Count <= 40 ? " [" + string.Join(",", nz) + "]" : "")}");
    }

    private void IdScanAndClusters(byte[] buf, int bits, int body, int bodyLen, string tag)
    {
        var hits = new List<(int off, ulong v)>();
        for (int i = 0; i + 64 <= bodyLen; i++)
        {
            var r = new Ue5BitReader(buf, bits); r.Position = body + i;
            ulong lo = r.ReadUInt32(), hi = r.ReadUInt32();
            ulong v = lo | (hi << 32);
            foreach (ulong half in new[] { lo, hi })
                if ((half & 0xFFFFFF00) is >= 0x5429E400 and <= 0x5429E5FF) { hits.Add((i, v)); break; }
        }
        output.WriteLine($"  {tag} design-id-family hits: {hits.Count}");
        foreach ((int off, ulong v) in hits.Take(30)) output.WriteLine($"    @{off} u64=0x{v:X16}");
        // stride histogram between successive hits
        if (hits.Count > 2)
        {
            var gaps = new System.Collections.Generic.SortedDictionary<int, int>();
            for (int k = 1; k < hits.Count; k++) gaps[hits[k].off - hits[k - 1].off] = gaps.GetValueOrDefault(hits[k].off - hits[k - 1].off) + 1;
            output.WriteLine($"  {tag} hit-gap hist (top): {string.Join(" ", gaps.OrderByDescending(g => g.Value).Take(8).Select(g => $"{g.Key}x{g.Value}"))}");
        }
        // first three cluster starts: runs of nonzero separated by >=64 zero bits
        var starts = new List<int>(); int inRun = -1, zeros = 0;
        for (int i = 0; i < bodyLen; i++)
        {
            int b = (buf[(body + i) >> 3] >> ((body + i) & 7)) & 1;
            if (b != 0) { if (inRun < 0 && i > 578) { starts.Add(i); inRun = i; } zeros = 0; }
            else if (inRun >= 0 && ++zeros >= 64) { inRun = -1; zeros = 0; }
            else if (inRun >= 0) { }
        }
        output.WriteLine($"  {tag} post-header clusters (>=64z gap): {starts.Count} first12=[{string.Join(",", starts.Take(12))}]");
        foreach (int s in starts.Take(4))
        {
            var rr = new Ue5BitReader(buf, bits); rr.Position = body + s;
            var w = new ulong[8]; for (int k = 0; k < 8; k++) w[k] = ((ulong)rr.ReadUInt32()) | (((ulong)rr.ReadUInt32()) << 32);
            output.WriteLine($"    cluster@{s}: {string.Join(" ", w.Select(x => $"0x{x:X8}"))}");
        }
    }

    [Fact]
    public void Ch3_Windows_Structure()
    {
        (byte[] c, int bits, int pInit, string tag)[] ws =
        [
            (PcPostInitWindowProbe.Window1Content, PcPostInitWindowProbe.Window1Bits, 513, "ch3-W1 Backpack"),
            (PcPostInitWindowProbe.Window2Content, PcPostInitWindowProbe.Window2Bits, 521, "ch3-W2 Equipment"),
            (PcPostInitWindowProbe.Window3Content, PcPostInitWindowProbe.Window3Bits, 545, "ch3-W3 Quest"),
        ];
        foreach ((byte[] c, int bits, int pInit, string tag) in ws)
        {
            var (body, f1, f2, valueBits, _) = ParseEnv(c, bits, pInit, StoragePayloadEmitter.HandleSpaceMax);
            int bodyLen = (int)valueBits - 129;
            HeaderRegion(c, bits, body, bodyLen, tag);
            if (tag.Contains("Equipment")) IdScanAndClusters(c, bits, body, bodyLen, tag);
            else
            {
                int nz = 0; for (int i = 0; i < bodyLen; i++) if (((c[(body + i) >> 3] >> ((body + i) & 7)) & 1) != 0) nz++;
                output.WriteLine($"  {tag} body total nonzero BITS: {nz} (f1={f1} f2={f2})");
            }
        }
    }

    [Fact]
    public void Ch19_Windows_Structure()
    {
        (byte[] c, int pInit, int[] split, string tag)[] ws =
        [
            (MergeTail(0, 3), 513, StoragePayloadEmitter.Ch19WindowSplit(0), "ch19-W1 Backpack"),
            (MergeTail(3, 5), 521, StoragePayloadEmitter.Ch19WindowSplit(1), "ch19-W2 Equipment"),
            (MergeTail(8, 4), 545, StoragePayloadEmitter.Ch19WindowSplit(2), "ch19-W3 Quest"),
        ];
        foreach ((byte[] c, int pInit, int[] split, string tag) in ws)
        {
            int bits = split.Sum();
            var (body, f1, f2, valueBits, _) = ParseEnv(c, bits, pInit, StoragePayloadEmitter.Ch19HandleSpaceMax);
            int bodyLen = (int)valueBits - 129;
            HeaderRegion(c, bits, body, bodyLen, tag);
            if (tag.Contains("Equipment")) IdScanAndClusters(c, bits, body, bodyLen, tag);
            else
            {
                int nz = 0; for (int i = 0; i < bodyLen; i++) if (((c[(body + i) >> 3] >> ((body + i) & 7)) & 1) != 0) nz++;
                output.WriteLine($"  {tag} body total nonzero BITS: {nz} (f1={f1} f2={f2})");
            }
        }
    }
}
