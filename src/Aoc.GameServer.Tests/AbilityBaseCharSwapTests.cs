// r97 (P6-c increments 3e + 3d) oracles: the generative AbilityComponent and BaseCharacterInfo
// blocks inside the ch19 972-983 window.
//   Ability (window [9,000..23,038), 14,038 bits): stably header on the MINTED
//     block.AbilityComponent; payload = the KnownAbilities delta walk (v81b-anchored: all 235
//     count reads + 231 leaf positions) - [S3][NON-MINIMAL SIP(28) = 0x39 0x00] + counts 1..57
//     each followed by its design id + S0 + [S6][u16 58] + [S1][root design id] + 58 tagged
//     groups ([tag64][9-bit flag 1][design id64] x57, then [tag64][flag9]) + S0 S0.
//   BaseChar (window [5,828..8,843), 3,015 bits): stably header on the MINTED
//     block.BaseCharacterInfo; Frames(12)=60 + four phase/state bools (19/20/22/25) +
//     WorldAttunements(58) head [u16 1][S1][u16 1][S1][u8 1] + three SIP(0) terminators +
//     the 2,703-bit attunement blob (sparse one-bit index table).
// Both models reproduce the capture payload with ZERO bit diff (r97 offline); the swaps are
// same-size BIT-EXACT - the full 82,444-bit window must stay base64-identical to the remapped
// replay (the r90/r94 pattern).
using System;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class AbilityBaseCharSwapTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("ability-basechar-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "AbilityBaseCharSwapTest" };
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
    public void WriteAbilityBlock_DecodesFieldByField_ToTheExactEnd()
    {
        (PlayerNetGuidBlock block, _) = MakeSpawn();
        var w = new Ue5BitWriter(2048);
        ComponentChainEmitter.WriteAbilityBlock(w, block.AbilityComponent, 60,
            SpawnEmitters.RandomHash(block.AbilityComponent));
        Assert.Equal(ComponentChainEmitter.AbilityBlockBits, w.BitPosition);
        Assert.Equal(14_038, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(1, r.ReadBit());                                       // bHasRepLayout
        Assert.Equal(0, r.ReadBit());                                       // bIsActor
        Assert.Equal((uint)(block.AbilityComponent & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(block.AbilityComponent >> 32), r.ReadUInt32());
        Assert.Equal(60u, r.ReadUInt32());
        Assert.Equal(SpawnEmitters.RandomHash(block.AbilityComponent), r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());                                       // bStablyNamed
        Assert.Equal(13_891UL, ReadChainSip(ref r));                         // NumPayloadBits
        Assert.Equal(0, r.ReadBit());                                       // chain flag
        Assert.Equal(ComponentChainEmitter.AbilityVisitKnownAbilities, (uint)ReadChainSip(ref r));
        Assert.Equal(0x39UL, r.ReadBits(8));                                // NON-MINIMAL SIP(28)
        Assert.Equal(0x00UL, r.ReadBits(8));
        for (int k = 0; k < ComponentChainEmitter.AbilityKnownDesignIds.Length; k++)
        {
            Assert.Equal((ulong)(k + 1), ReadChainSip(ref r));
            Assert.Equal(ComponentChainEmitter.AbilityKnownDesignIds[k], r.ReadUInt64());
        }

        Assert.Equal(0UL, ReadChainSip(ref r));                             // KnownAbilities terminator
        Assert.Equal(6UL, ReadChainSip(ref r));                             // node-4 outer count
        Assert.Equal(58UL, r.ReadBits(16));                                 // group count
        Assert.Equal(1UL, ReadChainSip(ref r));                             // node-38 anchor
        Assert.Equal(ComponentChainEmitter.AbilityGroupRootDesignId, r.ReadUInt64());
        ulong c = 2;
        for (int k = 0; k < ComponentChainEmitter.AbilityGroupDesignIds.Length; k++)
        {
            Assert.Equal(c++, ReadChainSip(ref r));
            Assert.Equal(ComponentChainEmitter.AbilityGroupTag, r.ReadUInt64());
            Assert.Equal(c++, ReadChainSip(ref r));
            Assert.Equal(1UL, r.ReadBits(9));
            Assert.Equal(c++, ReadChainSip(ref r));
            Assert.Equal(ComponentChainEmitter.AbilityGroupDesignIds[k], r.ReadUInt64());
        }

        Assert.Equal(173UL, ReadChainSip(ref r));                           // 58th group tag
        Assert.Equal(ComponentChainEmitter.AbilityGroupTag, r.ReadUInt64());
        Assert.Equal(174UL, ReadChainSip(ref r));
        Assert.Equal(1UL, r.ReadBits(9));
        Assert.Equal(0UL, ReadChainSip(ref r));                             // node-41 terminator
        Assert.Equal(0UL, ReadChainSip(ref r));                             // node-42 terminator
        Assert.Equal(w.BitPosition, r.Position);                            // flush EXACT
    }

    [Fact]
    public void WriteBaseCharBlock_DecodesFieldByField_ToTheExactEnd()
    {
        (PlayerNetGuidBlock block, _) = MakeSpawn();
        var w = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteBaseCharBlock(w, block.BaseCharacterInfo, 60,
            SpawnEmitters.RandomHash(block.BaseCharacterInfo));
        Assert.Equal(ComponentChainEmitter.BaseCharBlockBits, w.BitPosition);
        Assert.Equal(3_015, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(0, r.ReadBit());
        Assert.Equal((uint)(block.BaseCharacterInfo & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(block.BaseCharacterInfo >> 32), r.ReadUInt32());
        Assert.Equal(60u, r.ReadUInt32());
        Assert.Equal(SpawnEmitters.RandomHash(block.BaseCharacterInfo), r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(2_868UL, ReadChainSip(ref r));                          // NumPayloadBits
        Assert.Equal(0, r.ReadBit());                                        // chain flag
        Assert.Equal(ComponentChainEmitter.BaseCharVisitFrames, (uint)ReadChainSip(ref r));
        Assert.Equal(ComponentChainEmitter.BaseCharFramesValue, r.ReadUInt32());
        Assert.Equal(ComponentChainEmitter.BaseCharVisitIsPhasedOut, (uint)ReadChainSip(ref r));
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(ComponentChainEmitter.BaseCharVisitReadyToPhaseIn, (uint)ReadChainSip(ref r));
        Assert.Equal(0, r.ReadBit());
        Assert.Equal(ComponentChainEmitter.BaseCharVisitHasBeenPossessed, (uint)ReadChainSip(ref r));
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(ComponentChainEmitter.BaseCharVisitOrgsAtWarToast, (uint)ReadChainSip(ref r));
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(ComponentChainEmitter.BaseCharVisitWorldAttunements, (uint)ReadChainSip(ref r));
        Assert.Equal(0x0001UL, r.ReadBits(16));
        Assert.Equal(1UL, ReadChainSip(ref r));
        Assert.Equal(0x0001UL, r.ReadBits(16));
        Assert.Equal(1UL, ReadChainSip(ref r));
        Assert.Equal(1UL, r.ReadBits(8));
        Assert.Equal(0UL, ReadChainSip(ref r));
        Assert.Equal(0UL, ReadChainSip(ref r));
        Assert.Equal(0UL, ReadChainSip(ref r));

        // The 2,703-bit attunement blob must present EXACTLY the table's one-bit indices.
        var ones = new List<int>();
        for (int i = 0; i < ComponentChainEmitter.BaseCharAttunementBlobBits; i++)
        {
            if (r.ReadBit() != 0) { ones.Add(i); }
        }

        Assert.Equal(ComponentChainEmitter.BaseCharAttunementOneBits.Length, ones.Count);
        for (int i = 0; i < ones.Count; i++)
        {
            Assert.Equal(ComponentChainEmitter.BaseCharAttunementOneBits[i], ones[i]);
        }

        Assert.Equal(w.BitPosition, r.Position);                            // flush EXACT
    }

    [Fact]
    public void BuildChain_AbilitySwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Ability: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        var gen = new Ue5BitWriter(2048);
        ComponentChainEmitter.WriteAbilityBlock(gen, block.AbilityComponent, 60,
            SpawnEmitters.RandomHash(block.AbilityComponent));
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 14_038)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.AbilityBlockStart, 14_038)));
    }

    [Fact]
    public void BuildChain_BaseCharSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19BaseChar: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        var gen = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteBaseCharBlock(gen, block.BaseCharacterInfo, 60,
            SpawnEmitters.RandomHash(block.BaseCharacterInfo));
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 3_015)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.BaseCharBlockStart, 3_015)));
    }

    [Fact]
    public void BuildChain_ElevenSwaps_WindowBitIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailRef) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailAll) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true, generativeCh19Combat: true,
            generativeCh19Resource: true, generativeCh19Root: true, generativeCh19Alignment: true,
            generativeCh19PInit: true, generativeCh19Owner: true, generativeCh19Appearance: true,
            generativeCh19Ability: true, generativeCh19BaseChar: true);

        byte[] refWin = MergeTail(tailRef, 12, tailRef.Count - 12, out _);
        byte[] allWin = MergeTail(tailAll, 12, tailAll.Count - 12, out _);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(allWin));
    }

    [Fact]
    public void BuildChain_AbilityBaseCharGatesOff_IsByteIdenticalToDefault()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false,
            generativeCh19Combat: false, generativeCh19Resource: false, generativeCh19Root: false,
            generativeCh19Alignment: false, generativeCh19PInit: false,
            generativeCh19Owner: false, generativeCh19Appearance: false,
            generativeCh19Ability: false, generativeCh19BaseChar: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }
}
