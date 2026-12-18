// r76 (P4a) walk oracle: the generative storage windows must parse back through the PRODUCTION
// grammar (the r75b envelope: ActorRootNoRepLayout [0][1] + SIP blockBits + SerializeInt(237,
// max 1040) + SIP valueBits + [1][minted TargetStorage triple] + the FItemStorageData body grid
// with the u32 pins at body+64 / body+546) and tile EVERY bit; the fragment geometry must equal
// the genuine splits; and ZERO captured session ids may survive anywhere in the output.
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class StoragePayloadEmitterTests
{
    private const ulong Base = 0x01000000UL;

    private static byte[] TailBits(byte[] src, int startBit)
    {
        int len = src.Length * 8 - startBit;
        var dst = new byte[(len + 7) / 8];
        var r = new Ue5BitReader(src, src.Length * 8) { Position = startBit };
        for (int i = 0; i < len; i++)
        {
            if (r.ReadBit() != 0) { dst[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return dst;
    }


    private static PlayerNetGuidBlock TestBlock() => new()
    {
        Base = Base,
        PlayerController = Base + 0,
        Pawn = Base + 2,
        PlayerState = Base + 4,
        AbilityComponent = Base + 6,
        StatsComponent = Base + 8,
        AlignmentComponent = Base + 10,
        CombatComponent = Base + 12,
        BaseCharacterInfo = Base + 14,
        InteractInfo = Base + 16,
        Appearance = Base + 18,
        BackpackComponent = Base + 20,
        EquipmentComponent = Base + 22,
        QuestStorageComponent = Base + 24,
    };

    [Theory]
    [InlineData(0, 17_155)]    // 513 head + 16,642 processed: 70 nodes + the 3 backpack items
    [InlineData(1, 30_427)]    // 521 + 29,906: 83 nodes + 13 items = the CAPTURED ch3 1002 geometry
    [InlineData(2, 19_242)]    // 545 + 18,697: 100 empty nodes = the captured ch3 1007 geometry
    public void Window_Grammar_TilesEveryBit(int windowIdx, int totalBits)
    {
        PlayerNetGuidBlock block = TestBlock();
        byte[] buffer = StoragePayloadEmitter.BuildWindow(block, windowIdx, out int bits);
        Assert.Equal(totalBits, bits);
        int[] split = StoragePayloadEmitter.SplitFor(windowIdx,
            StoragePayloadEmitter.StoragePayloadHandle, StoragePayloadEmitter.HandleSpaceMax);
        Assert.Equal(split.Sum(), bits);
        // the sacrificial pInit head is zero; the grammar lives in the processed tail
        for (int i = 0; i < split[0]; i++) { Assert.Equal(0, (buffer[i >> 3] >> (i & 7)) & 1); }
        byte[] stream = TailBits(buffer, split[0]);
        int processed = totalBits - split[0];
        Assert.True(stream.Length * 8 >= processed);

        var r = new Ue5BitReader(stream, processed);
        r.SetBunchEnd(processed);
        Assert.Equal(0, r.ReadBit());                       // bHasRepLayout
        Assert.Equal(1, r.ReadBit());                       // bIsActor (ActorRootNoRepLayout)
        ulong blockBits = r.ReadSip()!.Value;
        int headerBits = r.Position;
        Assert.Equal(processed, headerBits + (long)blockBits);   // tiles to the last bit

        uint handle = r.ReadSerializeInt(StoragePayloadEmitter.HandleSpaceMax);
        Assert.Equal(StoragePayloadEmitter.StoragePayloadHandle, handle);
        ulong valueBits = r.ReadSip()!.Value;
        Assert.Equal((ulong)StoragePayloadEmitter.ValueBitsFor(windowIdx), valueBits);

        // the r133 value law walks the whole region - header, every node, the 145-bit tail
        StorageLawReader.Value v = StorageLawReader.ReadValue(ref r, (int)valueBits);
        ulong expected = windowIdx == 0 ? block.BackpackComponent
                       : windowIdx == 1 ? block.EquipmentComponent
                       : block.QuestStorageComponent;
        Assert.Equal(expected, v.Obj);                       // the MINTED container, never a captured id
        Assert.Equal(SpawnEmitters.RandomHash(expected), v.Randomizer);
        Assert.Equal(StoragePayloadEmitter.SlotCountFor(windowIdx), v.SlotCount);
        Assert.Equal(StoragePayloadEmitter.ItemCountFor(windowIdx), v.Items.Length);
        // and the rows are exactly this character's minted items, in the right slots
        StorageItem[] minted = StoragePayloadEmitter.MintItems(windowIdx, expected);
        Assert.Equal(minted.Select(m => m.Slot), v.Items.Select(n => n.Slot));
        Assert.Equal(minted.Select(m => m.Item), v.Items.Select(n => n.Item));
    }

    [Fact]
    public void BuildWindows_Emits_The_Genuine_Fragment_Counts_And_Advances_Seq()
    {
        PlayerNetGuidBlock block = TestBlock();
        ushort seq = 900;
        List<byte[]> bunches = StoragePayloadEmitter.BuildWindows(block, ref seq);
        // r134: with the items back in, the trio is 4 + 5 + 4 bunches - the captured ch3 topology
        // (999 = 3+1 role slots... see Ch19CapturedSpan) and every fragment within the 7616 cap.
        Assert.Equal(13, bunches.Count);
        Assert.Equal((ushort)(900 + 13), seq);
    }

    [Fact]
    public void Windows_CarryNo_CapturedSessionIds()
    {
        PlayerNetGuidBlock block = TestBlock();
        ushort seq = 900;
        List<byte[]> bunches = StoragePayloadEmitter.BuildWindows(block, ref seq);
        foreach (byte[] bunch in bunches)
        {
            int total = bunch.Length * 8;
            for (int i = 0; i + 128 <= total; i++)
            {
                var r = new Ue5BitReader(bunch, total) { Position = i };
                ulong lo = r.ReadUInt32(), hi = r.ReadUInt32();
                ulong obj = lo | (hi << 32);
                Assert.False(obj is >= 10341538 and <= 10341556, $"captured-family guid {obj} at bit {i}");
            }
        }
    }

    [Fact]
    public void ContainerObj_Map_Is_Exact_For_The_Trio_And_Identity_Elsewhere()
    {
        PlayerNetGuidBlock block = TestBlock();
        Assert.Equal(block.BackpackComponent, StoragePayloadEmitter.ContainerObj(block, 10341546));
        Assert.Equal(block.EquipmentComponent, StoragePayloadEmitter.ContainerObj(block, 10341548));
        Assert.Equal(block.QuestStorageComponent, StoragePayloadEmitter.ContainerObj(block, 10341550));
        Assert.Equal(10341552UL, StoragePayloadEmitter.ContainerObj(block, 10341552));   // Reward untouched (P4b/P6)
        Assert.Equal(10341556UL, StoragePayloadEmitter.ContainerObj(block, 10341556));   // Resource untouched (bind)
    }
}
