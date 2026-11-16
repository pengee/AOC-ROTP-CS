// r97 (P6-c increment 3c) oracles: the generative OwnerInfo + Character Appearance blocks
// inside the ch19 972-983 window.
//   OwnerInfo  (window [80,744..81,357), 613 bits): stably header on the STATIC triple + walk
//     chain visits 63 (u32 pair, design id 0x5429E6F8) / 65 (packed name "Weapon_1H_Scepter"
//     + zero tail) / 66 (ResourceContainers: NON-MINIMAL two-group SIP(1) 0x03 0x00, SIP(1),
//     bind-contract storage triple, inner+outer terminators).
//   Appearance (window [81,357..82,153), 796 bits): stably header on the MINTED
//     block.Appearance + walk chain visit 3, delta header (SIP 2, 0, 1), four 152-bit records
//     [key64][X32][designId32][3 x u8], SIP-0 terminator at the payload end EXACT (v81b).
// Both swaps are same-size BIT-EXACT: the full 82,444-bit window must stay base64-identical
// to the remapped replay (the r90/r94 pattern).
using System;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class OwnerAppearanceSwapTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("owner-appearance-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "OwnerAppearanceSwapTest" };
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
    public void WriteOwnerInfoBlock_DecodesFieldByField_ToTheExactEnd()
    {
        var w = new Ue5BitWriter(256);
        ComponentChainEmitter.WriteOwnerInfoBlock(w);
        Assert.Equal(ComponentChainEmitter.OwnerBlockBits, w.BitPosition);
        Assert.Equal(613, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(1, r.ReadBit());                                       // bHasRepLayout
        Assert.Equal(0, r.ReadBit());                                       // bIsActor
        Assert.Equal((uint)(ComponentChainEmitter.OwnerInfoStaticObj & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(ComponentChainEmitter.OwnerInfoStaticObj >> 32), r.ReadUInt32());
        Assert.Equal(ComponentChainEmitter.Ch19StaticServerId, r.ReadUInt32());
        Assert.Equal(ComponentChainEmitter.Ch19StaticRandomizer, r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());                                       // bStablyNamed
        Assert.Equal(466UL, ReadChainSip(ref r));
        Assert.Equal(0, r.ReadBit());                                       // chain flag
        Assert.Equal(ComponentChainEmitter.OwnerVisitSkillLineA, (uint)ReadChainSip(ref r));
        Assert.Equal(ComponentChainEmitter.SkillLineAField0, r.ReadUInt32());
        Assert.Equal(ComponentChainEmitter.SkillLineAId, r.ReadUInt32());
        Assert.Equal(ComponentChainEmitter.OwnerVisitSkillLineB, (uint)ReadChainSip(ref r));
        Assert.Equal(ComponentChainEmitter.SkillLineBNameLen, r.ReadUInt32());
        var name = new System.Text.StringBuilder();
        while (true)
        {
            ulong g = r.ReadBits(8);
            Assert.Equal(0UL, g & 1);                                       // single-group (cont = 0)
            char c = (char)((g >> 1) & 0x7F);
            if (c == '\0') { break; }
            name.Append(c);
        }
        Assert.Equal(ComponentChainEmitter.SkillLineBName, name.ToString());
        Assert.Equal(0UL, r.ReadBits(ComponentChainEmitter.OwnerSkillLineBZeroTailBits));
        Assert.Equal(ComponentChainEmitter.OwnerVisitResourceContainers, (uint)ReadChainSip(ref r));
        Assert.Equal(0x03UL, r.ReadBits(8));                                // NON-MINIMAL SIP(1)
        Assert.Equal(0x00UL, r.ReadBits(8));
        Assert.Equal(1UL, ReadChainSip(ref r));
        Assert.Equal(ResourceStorageBind.CapturedObjId, r.ReadUInt64());
        Assert.Equal(ResourceStorageBind.CapturedServerId, r.ReadUInt32());
        Assert.Equal(ResourceStorageBind.CapturedRandomizer, r.ReadUInt32());
        Assert.Equal(0UL, ReadChainSip(ref r));                             // inner terminator
        Assert.Equal(0UL, ReadChainSip(ref r));                             // outer terminator
        Assert.Equal(w.BitPosition, r.Position);                            // flush EXACT
    }

    [Fact]
    public void WriteAppearanceBlock_DecodesFieldByField_ToTheExactEnd()
    {
        (PlayerNetGuidBlock block, SpawnProfile _) = MakeSpawn();
        var w = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteAppearanceBlock(w, block.Appearance, 60,
            SpawnEmitters.RandomHash(block.Appearance));
        Assert.Equal(ComponentChainEmitter.AppearanceBlockBits, w.BitPosition);
        Assert.Equal(796, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(0, r.ReadBit());
        Assert.Equal((uint)(block.Appearance & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(block.Appearance >> 32), r.ReadUInt32());
        Assert.Equal(60u, r.ReadUInt32());
        Assert.Equal(SpawnEmitters.RandomHash(block.Appearance), r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(649UL, ReadChainSip(ref r));
        Assert.Equal(0, r.ReadBit());                                       // chain flag
        Assert.Equal(ComponentChainEmitter.AppearanceVisit, (uint)ReadChainSip(ref r));
        Assert.Equal(2UL, ReadChainSip(ref r));
        Assert.Equal(0UL, ReadChainSip(ref r));
        Assert.Equal(1UL, ReadChainSip(ref r));
        foreach (ComponentChainEmitter.AppearanceIdRecord rec in ComponentChainEmitter.DefaultAppearanceIdRecords)
        {
            Assert.Equal(rec.Key, r.ReadUInt64());
            Assert.Equal(rec.FieldA, r.ReadUInt32());
            Assert.Equal(rec.DesignId, r.ReadUInt32());
            Assert.Equal(rec.B0, (byte)r.ReadBits(8));
            Assert.Equal(rec.B1, (byte)r.ReadBits(8));
            Assert.Equal(rec.B2, (byte)r.ReadBits(8));
        }
        Assert.Equal(0UL, ReadChainSip(ref r));                             // terminator
        Assert.Equal(w.BitPosition, r.Position);                            // flush EXACT
    }

    [Fact]
    public void BuildChain_OwnerSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Owner: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        var gen = new Ue5BitWriter(256);
        ComponentChainEmitter.WriteOwnerInfoBlock(gen);
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 613)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.OwnerBlockStart, 613)));
    }

    [Fact]
    public void BuildChain_AppearanceSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Appearance: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        var gen = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteAppearanceBlock(gen, block.Appearance, 60,
            SpawnEmitters.RandomHash(block.Appearance));
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 796)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.AppearanceBlockStart, 796)));
    }

    [Fact]
    public void BuildChain_EightSwaps_WindowBitIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailRef) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailAll) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true, generativeCh19Combat: true,
            generativeCh19Resource: true, generativeCh19Root: true, generativeCh19Alignment: true,
            generativeCh19PInit: true, generativeCh19Owner: true, generativeCh19Appearance: true);

        byte[] refWin = MergeTail(tailRef, 12, tailRef.Count - 12, out _);
        byte[] allWin = MergeTail(tailAll, 12, tailAll.Count - 12, out _);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(allWin));
    }

    [Fact]
    public void BuildChain_OwnerAppearanceGatesOff_IsByteIdenticalToDefault()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false,
            generativeCh19Combat: false, generativeCh19Resource: false, generativeCh19Root: false,
            generativeCh19Alignment: false, generativeCh19PInit: false,
            generativeCh19Owner: false, generativeCh19Appearance: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }
}
