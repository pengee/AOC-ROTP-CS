// r83 scratch: why does Equipment (W2) Mismatch-read on BOTH channels while Backpack/QuestStorage
// parse clean? Diff the CAPTURED ch19 W2 value region vs our generative zero grid (and W1 as the
// control). Print the non-zero run map of the captured value payload.
using Aoc.GameServer.Wire;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpW2Diff(ITestOutputHelper output)
{
    private static byte[] Merge(AppearanceChainTailProbe.TailFragment[] frags, int start, int count)
    {
        int total = 0; for (int i = start; i < start + count; i++) total += frags[i].ContentBits;
        var dst = new byte[(total + 7) / 8]; int bit = 0;
        for (int i = start; i < start + count; i++)
            for (int b = 0; b < frags[i].ContentBits; b++, bit++)
                if (((frags[i].Content[b >> 3] >> (b & 7)) & 1) != 0)
                    dst[bit >> 3] |= (byte)(1 << (bit & 7));
        return dst;
    }

    [Theory]
    [InlineData(0, 0, 3)]    // W1: probe frags 0..2 (959-961)
    [InlineData(1, 3, 5)]    // W2: frags 3..7 (962-966)
    [InlineData(2, 8, 4)]    // W3: frags 8..11 (967-970)
    public void CapturedVsGenerative(int win, int fragStart, int fragCount)
    {
        var frags = AppearanceChainTailProbe.Fragments;
        int[] split = StoragePayloadEmitter.Ch19WindowSplit(win);
        byte[] cap = Merge(frags, fragStart, fragCount);
        int capBits = split.Sum();
        int pInit = split[0];

        // parse the captured envelope from the processed start
        var r = new Ue5BitReader(cap, capBits); r.SetBunchEnd(capBits); r.Position = pInit;
        Assert.Equal(0, r.ReadBit()); Assert.Equal(1, r.ReadBit());
        ulong blockBits = r.ReadSip()!.Value;
        uint handle = r.ReadSerializeInt(StoragePayloadEmitter.Ch19HandleSpaceMax);
        ulong valueBits = r.ReadSip()!.Value;
        output.WriteLine($"W{win + 1}: h={handle} blockBits={blockBits} valueBits={valueBits} envelopeEnd={r.Position}");
        Assert.Equal(1, r.ReadBit());                       // flag
        var r2 = new Ue5BitReader(cap, capBits); r2.Position = r.Position;
        ulong objLo = r2.ReadUInt32(), objHi = r2.ReadUInt32(), srv = r2.ReadUInt32(), rnd = r2.ReadUInt32();
        output.WriteLine($"  target {objLo | (objHi << 32)}|{srv}|{rnd}");
        int valueStart = r.Position;                        // = guid start; value = flag+guid+body

        // non-zero run map of the CAPTURED body (valueBits from after the 129-bit flag+guid)
        int body = valueStart + 128;                        // valueStart is AFTER the flag; guid = 128
        var runs = new List<(int, int)>();                  // (bit, lenBits) non-zero runs
        int runStart = -1;
        int bodyLen = (int)valueBits - 129;                 // valueBits spans [flag][guid][body]
        for (int i = 0; i < bodyLen; i++)
        {
            int b = (cap[(body + i) >> 3] >> ((body + i) & 7)) & 1;
            if (b != 0 && runStart < 0) runStart = i;
            if (b == 0 && runStart >= 0) { runs.Add((runStart, i - runStart)); runStart = -1; }
        }
        if (runStart >= 0) runs.Add((runStart, bodyLen - runStart));
        output.WriteLine($"  captured nonzero runs in body: {runs.Count}");
        foreach ((int off, int len) in runs.Take(60))
        {
            int nb = Math.Min(len, 64);
            ulong v = 0; var rr = new Ue5BitReader(cap, capBits) { Position = body + off };
            for (int k = 0; k < nb && k < 64; k++) v |= (ulong)rr.ReadBit() << k;
            output.WriteLine($"    @{off,6} len={len,4} first{nb}b=0x{v:X}");
        }

        // control: our generative buffer for the same window - nonzero runs (expect: envelope + pins only)
        byte[] gen = StoragePayloadEmitter.BuildCh19Window(new PlayerNetGuidBlock
        {
            Base = 0x01000000, BackpackComponent = 0x01000014, EquipmentComponent = 0x01000016,
            QuestStorageComponent = 0x01000018,
        }, win, out int genBits);
        var gruns = new List<(int, int)>(); int grs = -1;
        for (int i = pInit; i < genBits; i++)
        {
            int b = (gen[i >> 3] >> (i & 7)) & 1;
            if (b != 0 && grs < 0) grs = i;
            if (b == 0 && grs >= 0) { gruns.Add((grs, i - grs)); grs = -1; }
        }
        if (grs >= 0) gruns.Add((grs, genBits - grs));
        output.WriteLine($"  generative nonzero runs (from pInit end): {gruns.Count}");
        foreach ((int off, int len) in gruns.Take(20)) output.WriteLine($"    @{off,6} len={len}");
    }
}
