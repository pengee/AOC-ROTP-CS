// r134: the storage-window VALUE law, as a test-side reader (the mirror of
// StoragePayloadEmitter.WriteValueRegion). One place holds the r133 narration facts so the emitter
// tests do not each re-invent the (previously 1-bit-shifted) body layout:
//   [1b has][TargetStorage 4x32][1b ContainerName has][i32 len=0][f32 MaxWeight][i32 MaximumItems]
//   [1b][f32][f32][3x64][3x64][1b][u16 count][nodes][1b][2x64][u16 count]
//   node = [1b has-item]([1095b FItemInstance])[i32 Slot][FGuid 4x32][1b][u16 count]
// The tail Dimension is RETURNED, not asserted zero: the 24-slot ResourceStorage window carries the
// capture's only non-zero tail value (6,4). Helpers here take `ref Ue5BitReader` - it is a ref struct,
// so a by-value helper consumes its bits on a copy (that silently ate a 390-bit item tail once).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

internal static class StorageLawReader
{
    internal readonly record struct Node(int Slot, bool HasItem, ItemInstanceRow Item);

    internal readonly record struct Value(
        ulong Obj, uint ServerId, uint Randomizer, int SlotCount, int ValueBits, int StartBit,
        double DimX, double DimY, Node[] Nodes)
    {
        public Node[] Items => Nodes.Where(n => n.HasItem).ToArray();
    }

    /// <summary>Reads <paramref name="valueBits"/> bits starting at <c>r.Position</c> and asserts the
    /// law tiles every one of them (throws an xUnit assertion failure otherwise).</summary>
    internal static Value ReadValue(ref Ue5BitReader r, int valueBits)
    {
        int start = r.Position;
        Assert.Equal(1, r.ReadBit());                              // value presence
        ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32();
        uint srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        Assert.Equal(60u, srv);                                    // the captured server component
        Assert.Equal(1, r.ReadBit());                              // ContainerName presence
        Assert.Equal(0u, r.ReadUInt32());                          // "" - no chars are read
        Assert.Equal(0u, r.ReadUInt32());                          // MaximumWeight
        uint maximumItems = r.ReadUInt32();
        Assert.Equal(0, r.ReadBit());                              // bLootFountainOnDeath
        Assert.Equal(0u, r.ReadUInt32());                          // ItemDropOnDestructionPercent
        Assert.Equal(0u, r.ReadUInt32());                          // MaximumItemsToDropPercent
        for (int i = 0; i < 3; i++) { Assert.Equal(0UL, r.ReadUInt64()); }   // MinimumImpulse
        for (int i = 0; i < 3; i++) { Assert.Equal(0UL, r.ReadUInt64()); }   // MaximumImpulse
        Assert.Equal(0, r.ReadBit());                              // bRandomizeAngular
        ushort count = r.ReadUInt16();
        Assert.Equal(start + StoragePayloadEmitter.NodesStartValueBits, r.Position);
        Assert.Equal(maximumItems, count);                         // MaximumItems IS the node count

        var nodes = new Node[count];
        for (int i = 0; i < count; i++)
        {
            bool has = r.ReadBit() == 1;
            ItemInstanceRow row = default;
            if (has)
            {
                // interior offsets (r133 model): +0 record id | +64 format tag | +96 zero | +128 f32
                // | +160 zero | +192 FGuid | +320 FDateTime | +384 zero | +448 zero | +512 bit
                // | +513 the SAME FGuid | +641 the SAME FDateTime | +705..1094 all zero
                ulong recordId = r.ReadUInt64();
                uint tag = r.ReadUInt32();
                Assert.Equal(0u, r.ReadUInt32());
                float field128 = BitConverter.UInt32BitsToSingle(r.ReadUInt32());
                Assert.Equal(0u, r.ReadUInt32());
                uint guidA = r.ReadUInt32(), guidB = r.ReadUInt32(), guidC = r.ReadUInt32(), guidD = r.ReadUInt32();
                long ticks = unchecked((long)r.ReadUInt64());
                Assert.Equal(0UL, r.ReadUInt64());
                Assert.Equal(0UL, r.ReadUInt64());
                Assert.Equal(0, r.ReadBit());
                Assert.Equal(guidA, r.ReadUInt32());
                Assert.Equal(guidB, r.ReadUInt32());
                Assert.Equal(guidC, r.ReadUInt32());
                Assert.Equal(guidD, r.ReadUInt32());
                Assert.Equal(ticks, unchecked((long)r.ReadUInt64()));
                row = new ItemInstanceRow(recordId, tag, field128, guidA, guidB, guidC, guidD, ticks);
                ZeroTail(ref r, ItemStorageTable.ItemBits - 705);       // the all-zero interior tail
            }
            uint slot = r.ReadUInt32();
            Assert.Equal(has ? (uint)i : 0u, slot);                // Slot == the node index
            for (int g = 0; g < 4; g++) { Assert.Equal(0u, r.ReadUInt32()); }   // TransactionIDLock
            Assert.Equal(0, r.ReadBit());                          // bCheckItemLootPermission
            Assert.Equal((ushort)0, r.ReadUInt16());               // ItemLootPermission
            nodes[i] = new Node((int)slot, has, row);
        }

        Assert.Equal(0, r.ReadBit());                              // bClientRetrieveOnly
        double dimX = BitConverter.UInt64BitsToDouble(r.ReadUInt64());   // Dimension.X (6.0 = resource grid)
        double dimY = BitConverter.UInt64BitsToDouble(r.ReadUInt64());   // Dimension.Y (4.0 = resource grid)
        Assert.Equal((ushort)0, r.ReadUInt16());                   // OverrideMatrix
        Assert.Equal(start + valueBits, r.Position);               // tiles to the last bit
        return new Value(objLo | (objHi << 32), srv, rnd, count, valueBits, start, dimX, dimY, nodes);
    }

    private static void ZeroTail(ref Ue5BitReader r, int bits)
    {
        for (int i = 0; i < bits; i++) { Assert.Equal(0, r.ReadBit()); }
    }
}
