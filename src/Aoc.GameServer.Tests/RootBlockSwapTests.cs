// r93 (P6-c increment 2c) oracles: the generative pawn ROOT-CHAIN block inside the ch19
// 972-983 window - the window's FIRST content block, right after the 4,209-bit pInit head.
// [1][1] actor-root header + walk chain
//   [flag 0][SIP 1][52-bit AActor constant][SIP 18][pawn triple][SIP 21][PS triple]
//   [SIP 22][PC triple][SIP 0] = 477 payload bits; block total 495 bits.
// The offline decode consumed 477/477 exactly; the three guid fields are exactly what
// ApplyGuidRemaps rewrites (0x9DCCA2->block.Pawn, 0x9DCC98->block.PlayerState,
// 0x9DCC9A->block.PlayerController), so the swap is BIT-EXACT and same-size: the full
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

public class RootBlockSwapTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("root-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "RootSwapTest" };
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

    // Ue5BitReader is a STRUCT - helpers must take it by ref or the caller's position freezes.
    private static void ReadTriple(ref Ue5BitReader r, ulong objId)
    {
        Assert.Equal((uint)(objId & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(objId >> 32), r.ReadUInt32());
        Assert.Equal(60u, r.ReadUInt32());
        Assert.Equal(SpawnEmitters.RandomHash(objId), r.ReadUInt32());
    }

    // The chain walk uses our SIP wire layout: 8-bit groups, continuation bit FIRST (bit 0),
    // then 7 value bits LSB-first (the r91 SIP trap; see memory sip-wire-bit-order-trap).
    // This helper is a byte-explicit inverse kept for readability; ReadSip round-trips the
    // same layout. (The r93 test failure here was the OTHER trap: Ue5BitReader is a struct -
    // these helpers must take it by ref or the caller's Position freezes.)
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
    public void WritePawnRootBlock_DecodesAsActorRootChain_ToTheExactEnd()
    {
        (PlayerNetGuidBlock block, SpawnProfile _) = MakeSpawn();
        var w = new Ue5BitWriter(256);
        ComponentChainEmitter.WritePawnRootBlock(w, block.Pawn, block.PlayerState, block.PlayerController);
        Assert.Equal(ComponentChainEmitter.RootBlockBits, w.BitPosition);
        Assert.Equal(495, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(1, r.ReadBit());                                       // bHasRepLayout
        Assert.Equal(1, r.ReadBit());                                       // bIsActor (root)
        // Chain ordinals decoded via ReadChainSip (byte-explicit inverse of WriteSip's
        // cont-bit-first 8-bit groups; identical result to ReadSip).
        Assert.Equal(477UL, ReadChainSip(ref r));                            // NumPayloadBits
        Assert.Equal(0, r.ReadBit());                                       // chain flag
        Assert.Equal(1UL, ReadChainSip(ref r));                                 // visit 1
        Assert.Equal(ComponentChainEmitter.RootVisit1Value52, r.ReadBits(52));
        Assert.Equal(ComponentChainEmitter.RootVisitSelf, (uint)ReadChainSip(ref r));
        ReadTriple(ref r, block.Pawn);
        Assert.Equal(ComponentChainEmitter.RootVisitPlayerState, (uint)ReadChainSip(ref r));
        ReadTriple(ref r, block.PlayerState);
        Assert.Equal(ComponentChainEmitter.RootVisitController, (uint)ReadChainSip(ref r));
        ReadTriple(ref r, block.PlayerController);
        Assert.Equal(0UL, ReadChainSip(ref r));                                 // terminator
        Assert.Equal(w.BitPosition, r.Position);                            // flush 477/477
    }

    [Fact]
    public void BuildChain_RootSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Root: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        // Cross-check: the region is OUR generated bits (independent rebuild), and the three
        // minted guid fields land where the decode placed them (chain flag + SIP(1) + 52b +
        // SIP ordinal precede the first triple: region bit 2+16+1+8+52+8 = 87).
        var gen = new Ue5BitWriter(256);
        ComponentChainEmitter.WritePawnRootBlock(gen, block.Pawn, block.PlayerState, block.PlayerController);
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 495)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.RootBlockStart, 495)));
        var rr = new Ue5BitReader(swapWin, swapWin.Length * 8) { Position = AppearanceChainEmitter.RootBlockStart + 87 };
        ReadTriple(ref rr, block.Pawn);
    }

    [Fact]
    public void BuildChain_AllFourSwaps_WindowBitIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailRef) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailAll) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true, generativeCh19Combat: true,
            generativeCh19Resource: true, generativeCh19Root: true);

        byte[] refWin = MergeTail(tailRef, 12, tailRef.Count - 12, out _);
        byte[] allWin = MergeTail(tailAll, 12, tailAll.Count - 12, out _);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(allWin));
    }

    [Fact]
    public void BuildChain_RootGateOff_IsByteIdenticalToDefault()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false,
            generativeCh19Combat: false, generativeCh19Resource: false, generativeCh19Root: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }
}
