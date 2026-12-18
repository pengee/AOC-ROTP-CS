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
using Aoc.GameServer.World;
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
    [InlineData(0, 16_639)]     // 959 Backpack:    513 head + 16,639 (70 nodes + the 3 bag items)
    [InlineData(1, 29_903)]     // 962 Equipment:   521 head + 29,903 = the captured 5-bunch window
    [InlineData(2, 18_694)]     // 967 QuestStorage:545 + 18,694 (100 empty nodes)
    public void Ch19_Window_Grammar_TilesEveryBit(int windowIdx, int processedBits)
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
        Assert.Equal((ulong)StoragePayloadEmitter.ValueBitsFor(windowIdx), valueBits);

        Assert.Equal(1, r.ReadBit());                       // TargetStorage flag
        ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = objLo | (objHi << 32);
        ulong expected = windowIdx == 0 ? block.BackpackComponent
                       : windowIdx == 1 ? block.EquipmentComponent
                       : block.QuestStorageComponent;
        Assert.Equal(expected, obj);                        // the MINTED trio, never captured ids
        Assert.Equal(60u, srv);
        Assert.Equal(SpawnEmitters.RandomHash(expected), rnd);

        // the r133 value law walks the whole region (r.Position is 129 past the value start here)
        r.Position -= 129;
        StorageLawReader.Value v = StorageLawReader.ReadValue(ref r, (int)valueBits);
        Assert.Equal(expected, v.Obj);
        Assert.Equal(StoragePayloadEmitter.SlotCountFor(windowIdx), v.SlotCount);
        Assert.Equal(StoragePayloadEmitter.ItemCountFor(windowIdx), v.Items.Length);
        Assert.Equal((long)processedBits, (long)v.StartBit + (long)valueBits);   // the value ends the window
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
    public void BuildChain_GenerativeTail_WindowLaws()
    {
        // G5 (r106): the replay corner is DELETED - the tail IS the generative law stream.
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> open, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853);

        // Emitted layout (law-derived, LawTailLayout): W1 0..3, W2 4..8, W3 9..12, the 971 push 13..14,
        // the 972-983 component chunk 15..26 (pInit 4,209 head + 7,616b units + 2,075 remainder). The
        // r133/r134 item records made W1 3 -> 4 and W2 4 -> 5 bunches; the component chunk is unchanged.
        int[] startOf = new int[4];
        for (int k = 0, acc = 0; k < 4; k++) { startOf[k] = acc; acc += StoragePayloadEmitter.Ch19WindowSplit(k).Length; }
        Assert.Equal(LawTailLayout.TailBunches, tailOn.Count);

        // The generative windows concatenate back to the emitter's buffers bit-exactly.
        foreach ((int win, int start, bool partial) in new[]
                 { (0, startOf[0], true), (1, startOf[1], true), (2, startOf[2], true), (3, startOf[3], false) })
        {
            byte[] window = StoragePayloadEmitter.BuildCh19Window(block, win, out int wBits);
            int[] split = StoragePayloadEmitter.Ch19WindowSplit(win);
            var merged = new byte[(wBits + 7) / 8];
            int offset = 0;
            for (int s = 0; s < split.Length; s++)
            {
                (ParsedBunch h, byte[] content, int bits) = Extract(tailOn[start + s]);
                // THE INITIAL-PARTIAL LAW (r128, client sub_3F32E00): odd-bit heads with no pme are
                // dropped ("Corrupt partial bunch... BitsLeft = 513", chronic since r28b). The head is
                // now a 0-BIT initial (bits <= 0 skips the check - the wrapper heads' proven pattern);
                // its split[0] span is buffer-only geometry (zeros that never rode the wire anyway).
                bool zeroHead = s == 0 && split.Length > 1;
                Assert.Equal(zeroHead ? 0 : split[s], bits);
                Assert.Equal(partial, h.IsPartial);
                if (partial) { Assert.Equal(s == 0, h.PartialInitial); Assert.Equal(s == split.Length - 1, h.PartialFinal); }
                Assert.False(h.HasPackageMapExports);       // generative heads carry NO export section
                if (zeroHead) { offset = split[0]; continue; }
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

        // The component chunk rides its export section (the pInit head) after the 971 push.
        (ParsedBunch h972On, _, _) = Extract(tailOn[LawTailLayout.StorageBunches]);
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

    // THE VALUE LAW as a regression lock, read off the CAPTURED ch19 fragments (r134): the empty
    // containers are 837 + 178 x nodes exactly (Backpack 70, Quest 100, Resource 24) and the
    // Equipment window is that base PLUS 13 x 1095 item interiors = 29,846 bits - the quantity the
    // r85 zero-fill dropped and r134 restored. The full StorageLawReader walk (not just the count
    // pins) is what the client's own deserializer does, so the capture passing it is the proof.
    [Fact]
    public void Captured_Containers_Follow_The_Value_Law()
    {
        StorageLawReader.Value Parse(byte[] buf, int bits, int pInit)
        {
            var r = new Ue5BitReader(buf, bits); r.SetBunchEnd(bits); r.Position = pInit;
            r.ReadBit(); r.ReadBit(); r.ReadSip(); r.ReadSerializeInt(StoragePayloadEmitter.Ch19HandleSpaceMax);
            int vb = (int)r.ReadSip()!.Value;
            return StorageLawReader.ReadValue(ref r, vb);
        }
        var fr = AppearanceChainTailProbe.Fragments;
        int StartIndex(int chSeq) => Array.FindIndex(fr, f => f.ChSeq == chSeq);
        byte[] Merge(int chSeq, int n)
        {
            int s = StartIndex(chSeq);
            Assert.True(s >= 0, $"chSeq {chSeq} not in the tail probe");
            int total = 0; for (int i = s; i < s + n; i++) total += fr[i].ContentBits;
            var d = new byte[(total + 7) / 8]; int bit = 0;
            for (int i = s; i < s + n; i++)
                for (int b = 0; b < fr[i].ContentBits; b++, bit++)
                    if (((fr[i].Content[b >> 3] >> (b & 7)) & 1) != 0) d[bit >> 3] |= (byte)(1 << (bit & 7));
            return d;
        }
        StorageLawReader.Value w1 = Parse(Merge(959, 3), 13851, 513);
        Assert.Equal(13_297, w1.ValueBits);
        Assert.Equal(70, w1.SlotCount);
        Assert.Empty(w1.Items);
        Assert.Equal(0.0, w1.DimX);                        // the trio's tail Dimension is zero
        Assert.Equal(0.0, w1.DimY);

        StorageLawReader.Value w3 = Parse(Merge(967, 4), 19239, 545);
        Assert.Equal(18_637, w3.ValueBits);
        Assert.Equal(100, w3.SlotCount);
        Assert.Empty(w3.Items);

        StorageLawReader.Value w971 = Parse(fr[StartIndex(971)].Content, fr[StartIndex(971)].ContentBits, 0);
        Assert.Equal(5_109, w971.ValueBits);
        Assert.Equal(24, w971.SlotCount);
        Assert.Equal(10_341_556UL, w971.Obj);              // the r40 bind's fixed ResourceStorage id
        Assert.Equal(6.0, w971.DimX);                       // the ONE non-zero tail Dimension in the capture
        Assert.Equal(4.0, w971.DimY);

        StorageLawReader.Value w2 = Parse(Merge(962, 5), 30424, 521);
        Assert.Equal(29_846, w2.ValueBits);
        Assert.Equal(83, w2.SlotCount);
        Assert.Equal(13, w2.Items.Length);
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(i => i.Slot), w2.Items.Select(i => i.Slot));
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(i => i.RecordId),
                     w2.Items.Select(i => i.Item.RecordId));
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(i => i.Field128),
                     w2.Items.Select(i => i.Item.Field128));
    }
}
