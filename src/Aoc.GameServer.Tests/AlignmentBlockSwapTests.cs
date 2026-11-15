// r94 (P6-c increment 2d) oracles: the generative AlignmentComponent block inside the ch19
// 972-983 window. Stably-named header (the 972 pInit entry registers "AlignmentComponent";
// the minted block.AlignmentComponent is registered by the ch4 pawn opens) + walk chain
// visit 4 = a TMap delta: [u32 added=4] + 4 x [design key 64][u32 flag=1][FGuid 128]
// + [u32 removed=0] = 960 value bits; block total 1,124 bits. The r94 solver framed it:
// keys at value bits 32/256/480/704 (design-id scan), stride 224, and 32+4x224+32+8
// terminates the payload EXACTLY at the block boundary. Same-size bit-exact swap: the full
// window must be bit-identical to the remapped replay.
using System;
using System.Linq;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class AlignmentBlockSwapTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("alignment-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "AlignmentSwapTest" };
        return (block, profile);
    }

    private static byte[] CopyBits(byte[] src, int startBit, int lenBits)
    {
        byte[] dst = new byte[(lenBits + 7) / 8];
        var r = new Ue5BitReader(src, src.Length * 8) { Position = startBit };
        for (int i = 0; i < lenBits; i++)
        {
            if (r.ReadBit() != 0) { dst[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return dst;
    }

    private static (ParsedBunch Header, byte[] Content, int Bits) Extract(byte[] bunch)
    {
        var r = new Ue5BitReader(bunch, bunch.Length * 8);
        ParsedBunch? p = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(p);
        int bits = (int)p!.BunchDataBits;
        byte[] c = new byte[(bits + 7) / 8];
        for (int i = 0; i < bits; i++)
        {
            if (r.ReadBit() != 0) { c[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return (p, c, bits);
    }

    private static byte[] MergeTail(List<byte[]> tail, int start, int count, out int totalBits)
    {
        int[] bits = new int[count];
        totalBits = 0;
        for (int i = 0; i < count; i++)
        {
            (_, _, bits[i]) = Extract(tail[start + i]);
            totalBits += bits[i];
        }
        byte[] merged = new byte[(totalBits + 7) / 8];
        int pos = 0;
        for (int i = 0; i < count; i++)
        {
            (_, byte[] content, int n) = Extract(tail[start + i]);
            for (int b = 0; b < n; b++)
            {
                if (((content[b >> 3] >> (b & 7)) & 1) != 0) { merged[(pos + b) >> 3] |= (byte)(1 << ((pos + b) & 7)); }
            }
            pos += n;
        }
        return merged;
    }

    // Ue5BitReader is a STRUCT - take it by ref (the r93 frozen-position trap).
    private static ulong ReadChainSip(ref Ue5BitReader r)
    {
        ulong v = 0;
        int sh = 0;
        while (true)
        {
            ulong grp = r.ReadBits(8);
            v |= ((grp >> 1) & 0x7F) << sh;
            sh += 7;
            if ((grp & 1) == 0) { return v; }
        }
    }

    [Fact]
    public void WriteAlignmentBlock_DecodesAsMapDeltaChain_ToTheExactEnd()
    {
        (PlayerNetGuidBlock block, SpawnProfile _) = MakeSpawn();
        var w = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteAlignmentBlock(w, block.AlignmentComponent, 60,
            SpawnEmitters.RandomHash(block.AlignmentComponent));
        Assert.Equal(ComponentChainEmitter.AlignmentBlockBits, w.BitPosition);
        Assert.Equal(1_124, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(1, r.ReadBit());                                       // bHasRepLayout
        Assert.Equal(0, r.ReadBit());                                       // bIsActor
        Assert.Equal((uint)(block.AlignmentComponent & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(block.AlignmentComponent >> 32), r.ReadUInt32());
        Assert.Equal(60u, r.ReadUInt32());
        Assert.Equal(SpawnEmitters.RandomHash(block.AlignmentComponent), r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());                                       // bStablyNamed
        Assert.Equal(977UL, ReadChainSip(ref r));                           // NumPayloadBits
        Assert.Equal(0, r.ReadBit());                                       // chain flag
        Assert.Equal(ComponentChainEmitter.AlignmentVisit, (uint)ReadChainSip(ref r));
        Assert.Equal((ulong)ComponentChainEmitter.DefaultAlignmentRecords.Length, r.ReadUInt32());
        foreach (ComponentChainEmitter.AlignmentRecord rec in ComponentChainEmitter.DefaultAlignmentRecords)
        {
            Assert.Equal(rec.Key, r.ReadUInt64());
            Assert.Equal(rec.Flag, r.ReadUInt32());
            Assert.Equal(rec.GuidLo, r.ReadUInt64());
            Assert.Equal(rec.GuidHi, r.ReadUInt64());
        }
        Assert.Equal(0u, r.ReadUInt32());                                   // removed
        Assert.Equal(0UL, ReadChainSip(ref r));                             // terminator
        Assert.Equal(w.BitPosition, r.Position);                            // flush
    }

    [Fact]
    public void BuildChain_AlignmentSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Alignment: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        var gen = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteAlignmentBlock(gen, block.AlignmentComponent, 60,
            SpawnEmitters.RandomHash(block.AlignmentComponent));
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 1_124)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.AlignmentBlockStart, 1_124)));
    }

    [Fact]
    public void BuildChain_AllFiveSwaps_WindowBitIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailRef) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailAll) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true, generativeCh19Combat: true,
            generativeCh19Resource: true, generativeCh19Root: true, generativeCh19Alignment: true);

        byte[] refWin = MergeTail(tailRef, 12, tailRef.Count - 12, out _);
        byte[] allWin = MergeTail(tailAll, 12, tailAll.Count - 12, out _);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(allWin));
    }

    [Fact]
    public void BuildChain_AlignmentGateOff_IsByteIdenticalToDefault()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false,
            generativeCh19Combat: false, generativeCh19Resource: false, generativeCh19Root: false,
            generativeCh19Alignment: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }
}
