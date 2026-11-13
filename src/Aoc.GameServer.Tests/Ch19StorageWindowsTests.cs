// r82 (P6-a) walk oracle: the three ch19 PAWN-channel storage windows (tail chSeq 959/962/967)
// generative. Grammar = the P4a envelope in PAWN space: ActorRootNoRepLayout [0][1] + SIP(blockBits)
// + SerializeInt(108, 128) + SIP(valueBits) + [1][minted TargetStorage triple][FItemStorageData grid]
// with the value lenses/pins IDENTICAL to ch3. The handle read tiles 7 bits (vs the PC h237's 10) -
// the sole source of the captured 3-bit-per-window deltas (13,338/29,903/18,694 vs 13,341/29,906/
// 18,697). Tests: the grammar re-parses and tiles EVERY bit; the stream walks ONE ActorRootNoRepLayout
// block through ContentBlockReader to the exact window end; the BuildChain generative tail keeps the
// probe topology (same 25 bunches, same splits), swaps EXACTLY the window bunches (12), leaves 971+
// byte-identical, suppresses the heads' pme (registration rides Ch19StorageExports), and the whole
// chain carries zero captured session ids in the window range.
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class Ch19StorageWindowsTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("ch19-storage-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "Ch19StorageTest" };
        return (block, profile);
    }

    private static byte[] TailBits(byte[] src, int startBit, int lenBits)
    {
        var dst = new byte[(lenBits + 7) / 8];
        var r = new Ue5BitReader(src, src.Length * 8) { Position = startBit };
        for (int i = 0; i < lenBits; i++)
        {
            if (r.ReadBit() != 0) { dst[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return dst;
    }

    // ---- the pawn-space SerializeInt law: 7 bits for h108 at any bound in [127,254],
    // vs 10 for the PC h237 at 1040 - the whole 3-bit ch3-vs-ch19 window delta.
    [Theory]
    [InlineData(108u, 109u, 7)]
    [InlineData(108u, 128u, 7)]
    [InlineData(108u, 236u, 7)]
    [InlineData(108u, 237u, 8)]
    [InlineData(237u, 1040u, 10)]
    public void SerializeInt_Widths_Match_The_Captured_Tiling(uint handle, uint max, int bits)
        => Assert.Equal(bits, Ue5BitWriter.SerializeIntBitCount(handle, max));

    [Theory]
    [InlineData(0, 140u, 140u, 13338)]     // 959 Backpack:    513 + 7616 + 5722
    [InlineData(1, 166u, 166u, 15652)]     // 962 Equipment:   r85 LAW length (837+89x166), 4 bunches
    [InlineData(2, 200u, 200u, 18694)]     // 967 QuestStorage:545 + 7616*2 + 3462
    public void Ch19_Window_Grammar_TilesEveryBit(int windowIdx, uint f1, uint f2, int processedBits)
    {
        PlayerNetGuidBlock block = MakeSpawn().Block;
        byte[] buffer = StoragePayloadEmitter.BuildCh19Window(block, windowIdx, out int bits);
        int[] split = StoragePayloadEmitter.Ch19WindowSplit(windowIdx);
        Assert.Equal(split.Sum(), bits);
        // the sacrificial pInit head is zero (r28b); the grammar lives in the processed tail
        for (int i = 0; i < split[0]; i++) { Assert.Equal(0, (buffer[i >> 3] >> (i & 7)) & 1); }
        byte[] stream = TailBits(buffer, split[0], processedBits);

        var r = new Ue5BitReader(stream, processedBits);
        r.SetBunchEnd(processedBits);
        Assert.Equal(0, r.ReadBit());                       // bHasRepLayout
        Assert.Equal(1, r.ReadBit());                       // bIsActor (ActorRootNoRepLayout)
        ulong blockBits = r.ReadSip()!.Value;
        Assert.Equal(processedBits, r.Position + (long)blockBits);   // tiles to the last bit

        uint handle = r.ReadSerializeInt(StoragePayloadEmitter.Ch19HandleSpaceMax);
        Assert.Equal(StoragePayloadEmitter.Ch19StoragePayloadHandle, handle);   // h108, 7 bits
        ulong valueBits = r.ReadSip()!.Value;
        Assert.Equal(windowIdx == 0 ? 13297u : windowIdx == 1 ? 15611u : 18637u, valueBits);

        Assert.Equal(1, r.ReadBit());                       // TargetStorage flag
        ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = objLo | (objHi << 32);
        ulong expected = windowIdx == 0 ? block.BackpackComponent
                       : windowIdx == 1 ? block.EquipmentComponent
                       : block.QuestStorageComponent;
        Assert.Equal(expected, obj);                        // the MINTED trio, never captured ids
        Assert.Equal(60u, srv);
        Assert.Equal(SpawnEmitters.RandomHash(expected), rnd);

        int body = r.Position;
        Assert.Equal(1u, r.ReadUInt32());                   // ContainerName len ("" incl NUL)
        Assert.Equal(0u, r.ReadUInt8());
        r.Position = body + StoragePayloadEmitter.F1Offset;
        Assert.Equal(f1, r.ReadUInt32());
        r.Position = body + StoragePayloadEmitter.F2Offset;
        Assert.Equal(f2, r.ReadUInt32());

        Assert.Equal(body - 129 + (long)valueBits, (long)processedBits);
        for (int i = body + 40; i < processedBits; i++)     // the fresh-character zero grid
        {
            bool isPin = (i >= body + StoragePayloadEmitter.F1Offset && i < body + StoragePayloadEmitter.F1Offset + 32)
                      || (i >= body + StoragePayloadEmitter.F2Offset && i < body + StoragePayloadEmitter.F2Offset + 32);
            if (isPin) { continue; }
            Assert.Equal(0, (stream[i >> 3] >> (i & 7)) & 1);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Ch19_Window_Walks_ContentBlockReader_ToTheExactEnd(int windowIdx)
    {
        PlayerNetGuidBlock block = MakeSpawn().Block;
        byte[] buffer = StoragePayloadEmitter.BuildCh19Window(block, windowIdx, out int bits);
        int[] split = StoragePayloadEmitter.Ch19WindowSplit(windowIdx);
        var w = new Ue5BitReader(buffer, bits);
        w.SetBunchEnd(bits);
        w.Position = split[0];                              // skip the sacrificial head
        ContentBlockReader.ContentBlock? blk =
            ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
        Assert.NotNull(blk);
        Assert.Equal("ActorRootNoRepLayout", blk!.Value.Type.ToString());
        Assert.False(blk.Value.HardOverflow);
        Assert.Equal(bits, w.Position);                     // ONE block, consumed to the last bit
        // and nothing remains
        Assert.Null(ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true));
    }

    [Fact]
    public void Ch19_Windows_CarryNo_CapturedSessionIds()
    {
        PlayerNetGuidBlock block = MakeSpawn().Block;
        for (int i = 0; i < 3; i++)
        {
            byte[] buffer = StoragePayloadEmitter.BuildCh19Window(block, i, out int bits);
            for (int b = 0; b + 128 <= bits; b++)
            {
                var r = new Ue5BitReader(buffer, bits) { Position = b };
                ulong lo = r.ReadUInt32(), hi = r.ReadUInt32();
                ulong obj = lo | (hi << 32);
                Assert.False(obj is >= 10341538 and <= 10341556, $"captured-family guid {obj} at bit {b}");
            }
        }
    }

    // ================= the chain-level swap =================

    private static (ParsedBunch Header, byte[] Content, int Bits) Extract(byte[] bunch)
    {
        var r = new Ue5BitReader(bunch, bunch.Length * 8);
        ParsedBunch? p = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(p);
        int bits = (int)p!.BunchDataBits;
        var c = new byte[(bits + 7) / 8];
        for (int i = 0; i < bits; i++)
        {
            if (r.ReadBit() != 0) { c[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return (p, c, bits);
    }

    [Fact]
    public void BuildChain_GenerativeTail_SwapsExactlyTheWindows()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853, false);
        (List<byte[]> openOn, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853, true);

        // Same open; the gate-ON tail is ONE bunch shorter (r85: the Equipment law window is 4
        // bunches vs the captured 5; W1/W3/971 keep their sizes).
        Assert.Equal(openOff.Count, openOn.Count);
        Assert.Equal(25, tailOff.Count);
        Assert.Equal(24, tailOn.Count);

        // Emitted ON layout: W1 0..2, W2 3..6, W3 7..10, 971 11, then the 972-983 chunk 12..23 -
        // CONTENT + flags identical to the replay's 13..24 (the untouched verbatim tail; the header
        // chSeqs shift by one with the shorter tail BY DESIGN - the range stays contiguous).
        for (int i = 0; i < 12; i++)
        {
            (ParsedBunch ho, byte[] co, int bo) = Extract(tailOff[13 + i]);
            (ParsedBunch hn, byte[] cn, int bn) = Extract(tailOn[12 + i]);
            Assert.Equal(Convert.ToBase64String(co, 0, (bo + 7) / 8), Convert.ToBase64String(cn, 0, (bn + 7) / 8));
            Assert.Equal(bo, bn);
            Assert.Equal(ho.IsPartial, hn.IsPartial);
            Assert.Equal(ho.PartialInitial, hn.PartialInitial);
            Assert.Equal(ho.PartialFinal, hn.PartialFinal);
            Assert.Equal(ho.HasPackageMapExports, hn.HasPackageMapExports);
            Assert.Equal((uint)((ushort)((ushort)ho.CheckSequence - 1)), hn.CheckSequence);   // exactly one slot lower
        }

        // The generative windows concatenate back to the emitter's buffers bit-exactly.
        foreach ((int win, int start, bool partial) in new[] { (0, 0, true), (1, 3, true), (2, 7, true), (3, 11, false) })
        {
            byte[] window = StoragePayloadEmitter.BuildCh19Window(block, win, out int wBits);
            int[] split = StoragePayloadEmitter.Ch19WindowSplit(win);
            var merged = new byte[(wBits + 7) / 8];
            int offset = 0;
            for (int s = 0; s < split.Length; s++)
            {
                (ParsedBunch h, byte[] content, int bits) = Extract(tailOn[start + s]);
                Assert.Equal(split[s], bits);
                Assert.Equal(partial, h.IsPartial);
                if (partial) { Assert.Equal(s == 0, h.PartialInitial); Assert.Equal(s == split.Length - 1, h.PartialFinal); }
                Assert.False(h.HasPackageMapExports);       // generative heads carry NO export section
                for (int b = 0; b < bits; b++)
                {
                    if (((content[b >> 3] >> (b & 7)) & 1) != 0) { merged[(offset + b) >> 3] |= (byte)(1 << ((offset + b) & 7)); }
                }
                offset += bits;
            }
            Assert.Equal(wBits, offset);
            string winB64 = Convert.ToBase64String(window, 0, (wBits + 7) / 8);
            string mergedB64 = Convert.ToBase64String(merged);
            Assert.Equal(winB64, mergedB64);
        }

        // The gate-OFF heads DO carry exports (unchanged replay) - the discriminator; the 972
        // bundle keeps its export section in BOTH modes.
        (ParsedBunch h0, _, _) = Extract(tailOff[0]);
        Assert.True(h0.HasPackageMapExports);
        (ParsedBunch h972On, _, _) = Extract(tailOn[12]);
        Assert.True(h972On.HasPackageMapExports);

        // r85 index map: the trio + 971 are the generative kinds.
        Assert.Equal(0, StoragePayloadEmitter.Ch19WindowIndex(959));
        Assert.Equal(1, StoragePayloadEmitter.Ch19WindowIndex(962));
        Assert.Equal(2, StoragePayloadEmitter.Ch19WindowIndex(967));
        Assert.Equal(3, StoragePayloadEmitter.Ch19WindowIndex(971));
        Assert.Equal(-1, StoragePayloadEmitter.Ch19WindowIndex(972));
    }

    // r86 TRIAGE gate: with AOC_DROP_CH19_COMPONENTS semantics (the dropCh19Components parameter),
    // the 972-983 chunk emits NOTHING - no bunch, no chSeq slot - and everything before it is
    // byte-identical to the shipped path. The live A/B reads the scope; this test locks the wiring.
    [Fact]
    public void BuildChain_DropComponentsTriage_RemovesThe972Chunk()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openGen, List<byte[]> tailGen) = AppearanceChainEmitter.BuildChain(block, profile, 853, true);
        (List<byte[]> _, List<byte[]> tailGenDrop) = AppearanceChainEmitter.BuildChain(block, profile, 853, true, dropCh19Components: true);
        (List<byte[]> _, List<byte[]> tailReplayDrop) = AppearanceChainEmitter.BuildChain(block, profile, 853, false, dropCh19Components: true);

        Assert.Equal(24, tailGen.Count);        // shipped r85 default (storage generative)
        Assert.Equal(12, tailGenDrop.Count);    // W1 3 + W2 4 + W3 4 + 971 1, nothing after
        Assert.Equal(13, tailReplayDrop.Count); // rollback mode: 959(3)+962(5)+967(4)+971(1)

        // The 12 dropped-generative bunches are EXACTLY the ON path's window bunches (unchanged content).
        for (int i = 0; i < 12; i++)
        {
            (ParsedBunch ha, byte[] ca, int ba) = Extract(tailGen[i]);
            (ParsedBunch hb, byte[] cb, int bb) = Extract(tailGenDrop[i]);
            Assert.Equal(ba, bb);
            Assert.Equal(Convert.ToBase64String(ca, 0, (ba + 7) / 8), Convert.ToBase64String(cb, 0, (bb + 7) / 8));
        }

        // The last emitted tail bunch is the 971 push (full reliable, non-partial) in both drop modes.
        (ParsedBunch lastGen, _, int lastGenBits) = Extract(tailGenDrop[^1]);
        Assert.Equal(5150, lastGenBits);
        Assert.False(lastGen.IsPartial);
        (ParsedBunch lastReplay, _, _) = Extract(tailReplayDrop[^1]);
        Assert.False(lastReplay.IsPartial);
    }

    // THE P6-b GRID LAW as a regression lock: the captured EMPTY containers (W1/W3/971) satisfy
    // valueBits = 837 + 89 x count exactly; the captured Equipment carries the same fixed+empty-node
    // base PLUS 14,235 bits of item payload (14 records) - the quantity our zero-fill must NOT keep.
    [Fact]
    public void Captured_Containers_Follow_The_Grid_Law()
    {
        (int valueBits, uint f2) Parse(byte[] buf, int bits, int pInit, uint max)
        {
            var r = new Ue5BitReader(buf, bits); r.SetBunchEnd(bits); r.Position = pInit;
            r.ReadBit(); r.ReadBit(); r.ReadSip(); r.ReadSerializeInt(max);
            int vb = (int)r.ReadSip()!.Value;
            r.ReadBit();                                   // flag
            r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();
            r.Position += 546;
            return (vb, r.ReadUInt32());
        }
        var fr = AppearanceChainTailProbe.Fragments;
        byte[] Merge(int s, int n)
        {
            int total = 0; for (int i = s; i < s + n; i++) total += fr[i].ContentBits;
            var d = new byte[(total + 7) / 8]; int bit = 0;
            for (int i = s; i < s + n; i++)
                for (int b = 0; b < fr[i].ContentBits; b++, bit++)
                    if (((fr[i].Content[b >> 3] >> (b & 7)) & 1) != 0) d[bit >> 3] |= (byte)(1 << (bit & 7));
            return d;
        }
        var (v1, f1) = Parse(Merge(0, 3), 13851, 513, StoragePayloadEmitter.Ch19HandleSpaceMax);
        var (v3, f3) = Parse(Merge(8, 4), 19239, 545, StoragePayloadEmitter.Ch19HandleSpaceMax);
        var (v971, f971) = Parse(fr[12].Content, fr[12].ContentBits, 0, StoragePayloadEmitter.Ch19HandleSpaceMax);
        Assert.Equal(StoragePayloadEmitter.GridFixedValueBits + StoragePayloadEmitter.GridSlotBits * (int)f1, v1);
        Assert.Equal(StoragePayloadEmitter.GridFixedValueBits + StoragePayloadEmitter.GridSlotBits * (int)f3, v3);
        Assert.Equal(StoragePayloadEmitter.GridFixedValueBits + StoragePayloadEmitter.GridSlotBits * (int)f971, v971);
        Assert.Equal(48u, f971);
        var (v2, f2) = Parse(Merge(3, 5), 30424, 521, StoragePayloadEmitter.Ch19HandleSpaceMax);
        Assert.Equal(166u, f2);
        Assert.True(v2 > StoragePayloadEmitter.GridFixedValueBits + StoragePayloadEmitter.GridSlotBits * 166);
    }
}
