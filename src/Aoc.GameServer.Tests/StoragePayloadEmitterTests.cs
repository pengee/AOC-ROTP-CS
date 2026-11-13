// r76 (P4a) walk oracle: the generative storage windows must parse back through the PRODUCTION
// grammar (the r75b envelope: ActorRootNoRepLayout [0][1] + SIP blockBits + SerializeInt(237,
// max 1040) + SIP valueBits + [1][minted TargetStorage triple] + the FItemStorageData body grid
// with the u32 pins at body+64 / body+546) and tile EVERY bit; the fragment geometry must equal
// the genuine splits; and ZERO captured session ids may survive anywhere in the output.
using Aoc.GameServer.Wire;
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
    [InlineData(0, 140u, 140u, 13341)]
    [InlineData(1, 166u, 166u, 15655)]      // r85 P6-b: the LAW length (837+89x166), not the captured 29,906
    [InlineData(2, 200u, 200u, 18697)]
    public void Window_Grammar_TilesEveryBit(int windowIdx, uint f1, uint f2, int totalBits)
    {
        PlayerNetGuidBlock block = TestBlock();
        byte[] buffer = StoragePayloadEmitter.BuildWindow(block, windowIdx, out int bits);
        int[] split = windowIdx == 0 ? new[] { 513, 7616, 5725 }
                   : windowIdx == 1 ? new[] { 521, 7616, 7616, 423 }
                   : new[] { 545, 7616, 7616, 3465 };
        Assert.Equal(split.Sum(), bits);
        // the sacrificial pInit head is zero; the grammar lives in the processed tail
        for (int i = 0; i < split[0]; i++) { Assert.Equal(0, (buffer[i >> 3] >> (i & 7)) & 1); }
        byte[] stream = TailBits(buffer, split[0]);
        bits = totalBits;                                   // the processed length (pInit dropped)
        Assert.True(stream.Length * 8 >= bits);

        var r = new Ue5BitReader(stream, bits);
        r.SetBunchEnd(bits);
        Assert.Equal(0, r.ReadBit());                       // bHasRepLayout
        Assert.Equal(1, r.ReadBit());                       // bIsActor (ActorRootNoRepLayout)
        ulong blockBits = r.ReadSip()!.Value;
        int headerBits = r.Position;
        Assert.Equal(totalBits, headerBits + (long)blockBits);   // tiles to the last bit

        uint handle = r.ReadSerializeInt(StoragePayloadEmitter.HandleSpaceMax);
        Assert.Equal(StoragePayloadEmitter.StoragePayloadHandle, handle);
        ulong valueBits = r.ReadSip()!.Value;

        Assert.Equal(1, r.ReadBit());                       // TargetStorage flag
        ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = objLo | (objHi << 32);
        ulong expected = windowIdx == 0 ? block.BackpackComponent
                       : windowIdx == 1 ? block.EquipmentComponent
                       : block.QuestStorageComponent;
        Assert.Equal(expected, obj);
        Assert.Equal(60u, srv);
        Assert.Equal(SpawnEmitters.RandomHash(expected), rnd);

        int body = r.Position;
        Assert.Equal(1u, r.ReadUInt32());                   // ContainerName len ("" incl NUL)
        Assert.Equal(0u, r.ReadUInt8());                    // the NUL
        r.Position = body + StoragePayloadEmitter.F1Offset;
        Assert.Equal(f1, r.ReadUInt32());
        r.Position = body + StoragePayloadEmitter.F2Offset;
        Assert.Equal(f2, r.ReadUInt32());

        // every other body bit is zero (empty containers - the fresh-character grid); the declared
        // value bits reach exactly the block end.
        Assert.Equal(body - 129 + (long)valueBits, (long)totalBits);   // valueStart = body - (flag+guid)
        for (int i = body + 40; i < totalBits; i++)
        {
            bool isPin = (i >= body + StoragePayloadEmitter.F1Offset && i < body + StoragePayloadEmitter.F1Offset + 32)
                      || (i >= body + StoragePayloadEmitter.F2Offset && i < body + StoragePayloadEmitter.F2Offset + 32);
            if (isPin) { continue; }
            Assert.Equal(0, (stream[i >> 3] >> (i & 7)) & 1);   // all-zero capacity/item region
        }
    }

    [Fact]
    public void BuildWindows_Emits_Twelve_Fragments_And_Advances_Seq()
    {
        PlayerNetGuidBlock block = TestBlock();
        ushort seq = 900;
        List<byte[]> bunches = StoragePayloadEmitter.BuildWindows(block, ref seq);
        Assert.Equal(11, bunches.Count);                     // 3 + 4 + 4 (r85: the Equipment law window is one bunch shorter)
        Assert.Equal((ushort)(900 + 11), seq);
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
