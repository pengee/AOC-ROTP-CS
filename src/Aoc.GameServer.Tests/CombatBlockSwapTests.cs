// r91 (P6-c increment 2a) oracles: the generative CombatInfo component block inside the ch19
// 972-983 window. Grammar = the walk chain (IDA sub_44E4A40/sub_44E6570, r41; live-proven by the
// r47 open chain + r72b roots):
//   block   = [1 bHasRepLayout][0 bIsActor][FGuid 128][1 bStablyNamed][SIP 18]
//   payload = [flag 0][SIP 10][bool false][SIP 0]
// The chain decode was solved OFFLINE to uniqueness (18-bit payload: flag+SIP+value+SIP admits
// exactly one parse); the block swap is SAME-SIZE and BIT-EXACT vs the remapped capture, so the
// strongest oracle applies: the swapped window must be bit-identical to the verbatim replay
// window (the r90 precedent, BuildChain_StatsSwap_ReplacesExactlyTheStatsBlock).
using System.Linq;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class CombatBlockSwapTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("combat-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "CombatSwapTest" };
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

    // ---- the emitter alone ----------------------------------------------------

    [Fact]
    public void WriteCombatInfoBlock_DecodesAsWalkChain_ToTheExactEnd()
    {
        (PlayerNetGuidBlock block, _) = MakeSpawn();
        var w = new Ue5BitWriter(256);
        ComponentChainEmitter.WriteCombatInfoBlock(w, block.CombatComponent, 60,
            SpawnEmitters.RandomHash(block.CombatComponent));
        int total = w.BitPosition;
        Assert.Equal(ComponentChainEmitter.CombatBlockBits, total);
        Assert.Equal(157, total);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, total);
        r.SetBunchEnd(total);
        Assert.Equal(1, r.ReadBit());                        // bHasRepLayout
        Assert.Equal(0, r.ReadBit());                        // bIsActor
        Assert.Equal((uint)(block.CombatComponent & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(block.CombatComponent >> 32), r.ReadUInt32());
        Assert.Equal(60u, r.ReadUInt32());
        Assert.Equal(SpawnEmitters.RandomHash(block.CombatComponent), r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());                        // bStablyNamed
        Assert.Equal(18UL, r.ReadSip()!.Value);              // NumPayloadBits
        // walk chain
        Assert.Equal(0, r.ReadBit());                        // flag
        Assert.Equal(ComponentChainEmitter.CombatVisit, (uint)r.ReadSip()!.Value);
        Assert.Equal(0, r.ReadBit());                        // the bool value (false)
        Assert.Equal(0UL, r.ReadSip()!.Value);               // terminator
        Assert.Equal(total, r.Position);                     // flush, no slack
    }

    // ---- the chain-level swap ---------------------------------------------------

    [Fact]
    public void BuildChain_CombatSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();

        // Same storage setting on both sides so ONLY the 972 window swap differs.
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Combat: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        // The r91 block is the captured 157 bits re-built from our own emitter + the minted id
        // the remap produced anyway: the whole window must be bit-identical.
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        // Cross-check the swapped region against an independently built block.
        var gen = new Ue5BitWriter(256);
        ComponentChainEmitter.WriteCombatInfoBlock(gen, block.CombatComponent, 60,
            SpawnEmitters.RandomHash(block.CombatComponent));
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 157)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.CombatBlockStart, 157)));

        // And the region carries the MINTED CombatInfo id, never the captured 10341542 triple.
        // (The guid fields start at region bit +2 — after the two header bits — so the word
        // stride is taken from there, not from the region start.)
        var guidWords = ReadU32s(swapWin, AppearanceChainEmitter.CombatBlockStart + 2, 128);
        Assert.DoesNotContain((uint)10341542, guidWords);
        Assert.Contains((uint)(block.CombatComponent & 0xFFFFFFFF), guidWords);
    }

    [Fact]
    public void BuildChain_StatsAndCombat_BothSwap_BitIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailRef) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailBoth) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true, generativeCh19Combat: true);

        byte[] refWin = MergeTail(tailRef, 12, tailRef.Count - 12, out _);
        byte[] bothWin = MergeTail(tailBoth, 12, tailBoth.Count - 12, out _);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(bothWin));
    }

    [Fact]
    public void BuildChain_CombatGateOff_IsByteIdenticalToDefault()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false,
            generativeCh19Combat: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }

    private static List<uint> ReadU32s(byte[] src, int startBit, int lenBits)
    {
        var r = new Ue5BitReader(src, src.Length * 8) { Position = startBit };
        var list = new List<uint>();
        for (int i = 0; i + 32 <= lenBits; i += 32)
        {
            list.Add(r.ReadUInt32());
        }
        return list;
    }
}
