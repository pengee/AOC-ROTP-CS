// r92 (P6-c increment 2b) oracles: the generative ResourceStorage component block inside the
// ch19 972-983 window. Dynamic sub-object header (stably=0): bind-contract object
// 10341556|60|1860730596 (ResourceStorageBind.CapturedObjId - created by the ch3 bind, the
// TargetStorage of the ch3 storage windows and the 971 push, referenced by the OwnerInfo
// chain) + the CLIENT'S deterministic class guid (ResourceStorageBind.ClassGuid(), equal to
// the captured header's 0x9AA9372C55719A2D|0|0) + outer-is-actor. Chain (offline-unique):
//   [flag 0][SIP 3][5-bit 0b01011][SIP 0] = 22 bits; block total 291 bits.
// Same-size bit-exact swap: the full window must be bit-identical to the remapped replay.
using System.Linq;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class ResourceBlockSwapTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("resource-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "ResourceSwapTest" };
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

    [Fact]
    public void WriteResourceBlock_DecodesAsDynamicSubObjectChain_ToTheExactEnd()
    {
        var w = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteResourceBlock(w);
        Assert.Equal(ComponentChainEmitter.ResourceBlockBits, w.BitPosition);
        Assert.Equal(291, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(1, r.ReadBit());                                       // bHasRepLayout
        Assert.Equal(0, r.ReadBit());                                       // bIsActor
        Assert.Equal((uint)(ResourceStorageBind.CapturedObjId & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(ResourceStorageBind.CapturedObjId >> 32), r.ReadUInt32());
        Assert.Equal(ResourceStorageBind.CapturedServerId, r.ReadUInt32());
        Assert.Equal(ResourceStorageBind.CapturedRandomizer, r.ReadUInt32());
        Assert.Equal(0, r.ReadBit());                                       // bStablyNamed = 0
        Assert.Equal(0, r.ReadBit());                                       // bDeleted = 0
        FIntrepidNetworkGUID cls = ResourceStorageBind.ClassGuid();
        Assert.Equal((uint)(cls.ObjectId & 0xFFFFFFFF), r.ReadUInt32());
        Assert.Equal((uint)(cls.ObjectId >> 32), r.ReadUInt32());
        Assert.Equal(cls.ServerId, r.ReadUInt32());
        Assert.Equal(cls.Randomizer, r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());                                       // bOuterIsActor
        Assert.Equal(22UL, r.ReadSip()!.Value);                             // NumPayloadBits
        Assert.Equal(0, r.ReadBit());                                       // chain flag
        Assert.Equal(ComponentChainEmitter.ResourceVisit, (uint)r.ReadSip()!.Value);
        Assert.Equal(ComponentChainEmitter.ResourceFieldValue, r.ReadBits((int)ComponentChainEmitter.ResourceFieldBits));
        Assert.Equal(0UL, r.ReadSip()!.Value);                              // terminator
        Assert.Equal(w.BitPosition, r.Position);                            // flush
    }

    [Fact]
    public void BuildChain_ResourceSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Resource: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        var gen = new Ue5BitWriter(512);
        ComponentChainEmitter.WriteResourceBlock(gen);
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 291)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.ResourceBlockStart, 291)));
    }

    [Fact]
    public void BuildChain_AllThreeSwaps_WindowBitIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailRef) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailAll) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true,
            generativeCh19Combat: true, generativeCh19Resource: true);

        byte[] refWin = MergeTail(tailRef, 12, tailRef.Count - 12, out _);
        byte[] allWin = MergeTail(tailAll, 12, tailAll.Count - 12, out _);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(allWin));
    }

    [Fact]
    public void BuildChain_ResourceGateOff_IsByteIdenticalToDefault()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false,
            generativeCh19Combat: false, generativeCh19Resource: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }
}
