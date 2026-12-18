// r134 (track A) - THE STORAGE WINDOW LAW, pinned against the genuine wire.
//
// The v81d property-narration trace of the client's own RPC param deserializer
// (Debugging/v81d_parse_params.py, run 2026-11-19, re-read 2026-12-17) narrates every field width of
// the four captured ClientReceiveStoragePayload windows and the FItemStorageNode records inside them;
// Debugging/item_interior_model.py then proved the 1095-bit FItemInstance interior model covers EVERY
// set bit of all 13 captured items. This test turns both into permanent code pins:
//
//   value  = [1b has][TargetStorage 128][1b ContainerName has][i32 len][f32 MaxWeight]
//            [i32 MaximumItems][1b][f32][f32][FVector 3x64][FVector 3x64][1b][u16 Storage count]
//            [nodes][1b][FVector2D 2x64][u16 count]
//   node   = [1b has-item]([1095b FItemInstance])[i32 Slot][FGuid 4x32][1b][u16 count]
//            -> 178 bits empty / 1273 occupied; valueBits = 837 + 178 x SlotCount + 1095 x nItems
//
// The decisive assertion is the BIT-EXACT RE-ENCODE: parse a captured window, feed its own
// TargetStorage triple and item instance guids back through the production writer, and require the
// emitted value region to equal the captured bits (the r104 morph-law standard). The captured
// Equipment window (13 items, 29,846 value bits) re-encodes exactly, which also proves the geometry
// the r82 live verdict demands: the declared length and the client's walk consume the same bits.
using System.Text;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.World;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public sealed class ItemStorageLawTests(ITestOutputHelper output)
{
    private static readonly string FixturePath =
        Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

    private const int FixedValueBits = StoragePayloadEmitter.WindowFixedValueBits;   // 837
    private const int NodeBits = StoragePayloadEmitter.NodeBits;                     // 178
    private const int ItemBits = ItemStorageTable.ItemBits;                          // 1095

    private readonly record struct CapturedItem(int Slot, ItemInstanceRow Row);

    private readonly record struct CapturedWindow(
        int Channel, int ChSeq, int Kind, ulong Obj, uint Randomizer, int ValueBits,
        int ValueStart, byte[] Payload, CapturedItem[] Items)
    {
        public int SlotCount { get; init; }
    }

    // ── the reader side of the law (shared by the re-encode and the round-trip tests) ──────
    private static CapturedWindow? TryReadWindow(int channel, int chSeq, byte[] payload, int bits)
    {
        foreach (uint spaceMax in new uint[] { StoragePayloadEmitter.HandleSpaceMax,
                                               StoragePayloadEmitter.Ch19HandleSpaceMax })
        {
            var r = new Ue5BitReader(payload, bits);
            ulong handle = r.ReadSerializeInt(spaceMax);
            ulong? valueBits = r.ReadSip();
            if (valueBits is null || valueBits < 1_000 || valueBits > 200_000) continue;
            CapturedWindow? w = TryReadValue(channel, chSeq, (int)handle, payload, r.Position,
                (int)valueBits.Value);
            if (w is not null) return w;
        }
        return null;
    }

    private static CapturedWindow? TryReadValue(int channel, int chSeq, int handle,
        byte[] payload, int valueStart, int valueBits)
    {
        static int Bit(byte[] p, int i) => (p[i >> 3] >> (i & 7)) & 1;
        static ulong Rd(byte[] p, int pos, int n)
        {
            ulong v = 0;
            for (int k = 0; k < n; k++) v |= (ulong)Bit(p, pos + k) << k;
            return v;
        }
        int v = valueStart;
        if (v + valueBits > payload.Length * 8) return null;
        if (Bit(payload, v) != 1) return null;                       // value presence
        ulong objLo = Rd(payload, v + 1, 32), objHi = Rd(payload, v + 33, 32);
        uint srv = (uint)Rd(payload, v + 65, 32), rnd = (uint)Rd(payload, v + 97, 32);
        ulong obj = objLo | (objHi << 32);
        int kind = obj switch
        {
            10341546 => 0, 10341548 => 1, 10341550 => 2, 10341556 => 3, _ => -1,
        };
        if (kind < 0 || srv != 60) return null;
        if (Bit(payload, v + 129) != 1) return null;                 // ContainerName presence
        if (Rd(payload, v + 130, 32) != 0) return null;              // "" (no chars follow)
        uint maximumItems = (uint)Rd(payload, v + 194, 32);
        if (Bit(payload, v + 226) != 0) return null;                 // bLootFountainOnDeath
        uint count = (uint)Rd(payload, v + StoragePayloadEmitter.StorageCountValueBit, 16);
        long nodeBits = valueBits - FixedValueBits;
        if (count < 8 || count > 4096 || maximumItems != count) return null;
        long empty = (long)NodeBits * count;
        if (nodeBits < empty || (nodeBits - empty) % ItemBits != 0) return null;
        var items = new List<CapturedItem>();
        int p = v + StoragePayloadEmitter.NodesStartValueBits;
        for (int slot = 0; slot < count; slot++)
        {
            bool has = Bit(payload, p) == 1;
            p += 1;
            ItemInstanceRow row = default;
            if (has)
            {
                row = new ItemInstanceRow(
                    RecordId: Rd(payload, p, 64),
                    FormatTag: (uint)Rd(payload, p + 64, 32),
                    Field128: BitConverter.UInt32BitsToSingle((uint)Rd(payload, p + 128, 32)),
                    GuidA: (uint)Rd(payload, p + 192, 32),
                    GuidB: (uint)Rd(payload, p + 224, 32),
                    GuidC: (uint)Rd(payload, p + 256, 32),
                    GuidD: (uint)Rd(payload, p + 288, 32),
                    CreationTimeTicks: unchecked((long)Rd(payload, p + 320, 64)));
                // the wire repeats guid + creation stamp at +513/+641 - assert the repeat, it is part
                // of the law the writer duplicates.
                if (Rd(payload, p + 513, 128) != Rd(payload, p + 192, 128)) return null;
                if (Rd(payload, p + 641, 64) != Rd(payload, p + 320, 64)) return null;
                p += ItemBits;
                items.Add(new CapturedItem(slot, row));
            }
            uint nodeSlot = (uint)Rd(payload, p, 32);
            if (nodeSlot != (has ? (uint)slot : 0u)) return null;     // Slot == the node index
            p += 32 + 128 + 1 + 16;
        }
        // the window tail: [1b bClientRetrieveOnly][FVector2D Dimension 2x64][u16 OverrideMatrix count]
        if (Bit(payload, p) != 0) return null;
        p += 1 + 128 + 16;
        if (p - v != valueBits) return null;                          // tiles to the last bit
        return new CapturedWindow(channel, chSeq, kind, obj, rnd, valueBits, v, payload,
            items.ToArray())
        {
            SlotCount = (int)count,
        };
    }

    private static List<CapturedWindow> FindCapturedWindows()
    {
        ReplayData? replay = ReplayData.TryLoad(FixturePath);
        Assert.NotNull(replay);
        var found = new List<CapturedWindow>();
        var seen = new HashSet<(int, int, int)>();
        var reasm = new PartialReassembler(
            region =>
            {
                if (region.Channel is not (3 or 19) || region.ContentBits <= 0) return;
                var r = new Ue5BitReader(region.Content!, region.ContentBits);
                while (true)
                {
                    ContentBlockReader.ContentBlock? b =
                        ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
                    if (b is null) break;
                    ContentBlockReader.ContentBlock blk = b.Value;
                    if (blk.PayloadBits > 1_000 && blk.PayloadBytes is { Length: > 0 })
                    {
                        CapturedWindow? w = TryReadWindow(region.Channel, region.ChSeq,
                            blk.PayloadBytes!, blk.PayloadBits);
                        if (w is not null && seen.Add((w.Value.Channel, w.Value.ChSeq, w.Value.Kind)))
                            found.Add(w.Value);
                    }
                    if (blk.HardOverflow) break;
                }
            },
            filterNonActorChannels: true);
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) continue;
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                reasm.Feed(chunk, pkt.Raw);
        }
        reasm.AbandonAll();
        return found;
    }

    [Fact]
    public void Law_ReEncodes_Every_Captured_Window_BitExact()
    {
        List<CapturedWindow> windows = FindCapturedWindows();
        var sb = new StringBuilder();
        sb.AppendLine("=== r134 storage law re-encode (captured windows -> production writer -> diff) ===");
        Assert.NotEmpty(windows);
        Assert.Contains(windows, w => w.Kind == 1 && w.Items.Length == 13);   // the gear window
        foreach (CapturedWindow w in windows.OrderBy(w => w.Channel).ThenBy(w => w.ChSeq))
        {
            var rows = w.Items.Select(i => new StorageItem(i.Slot, i.Row)).ToArray();
            var ew = new Ue5BitWriter(w.ValueBits / 8 + 64);
            StoragePayloadEmitter.WriteValueRegion(ew, w.Obj, w.Randomizer, w.Kind, rows);
            Assert.Equal(w.ValueBits, ew.BitPosition);
            byte[] mine = ew.ToArray();
            int firstDiff = -1, diffs = 0;
            for (int i = 0; i < w.ValueBits; i++)
            {
                int a = ((w.Payload[(w.ValueStart + i) >> 3] >> ((w.ValueStart + i) & 7)) & 1);
                int b2 = ((mine[i >> 3] >> (i & 7)) & 1);
                if (a != b2)
                {
                    diffs++;
                    if (firstDiff < 0) firstDiff = i;
                }
            }
            sb.AppendLine($"ch{w.Channel,-3} chSeq {w.ChSeq,-6} kind {w.Kind} slots {w.SlotCount,-4} "
                          + $"items {w.Items.Length,-3} valueBits {w.ValueBits,-6} diffs {diffs} "
                          + (firstDiff < 0 ? "BIT-EXACT" : $"first diff at value bit {firstDiff}"));
            Assert.Equal(0, diffs);
        }
        output.WriteLine(sb.ToString());
    }

    [Fact]
    public void Emitted_Windows_ParseBack_Through_The_Same_Law()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("item-law-test");
        // the trio on the PC channel: parse the emitted value region (minted ids) with the capture's law
        foreach (int kind in new[] { 0, 1, 2 })
        {
            byte[] buffer = StoragePayloadEmitter.BuildWindow(block, kind, out int totalBits);
            int[] split = StoragePayloadEmitter.SplitFor(kind,
                StoragePayloadEmitter.StoragePayloadHandle, StoragePayloadEmitter.HandleSpaceMax);
            Assert.Equal(split.Sum(), totalBits);
            var stream = new byte[(totalBits - split[0] + 7) / 8];
            var src = new Ue5BitReader(buffer, totalBits) { Position = split[0] };
            for (int i = split[0]; i < totalBits; i++)
            {
                if (src.ReadBit() != 0) stream[(i - split[0]) >> 3] |= (byte)(1 << ((i - split[0]) & 7));
            }
            var r = new Ue5BitReader(stream, stream.Length * 8);
            Assert.Equal(0, r.ReadBit());                        // bHasRepLayout
            Assert.Equal(1, r.ReadBit());                        // bIsActor
            ulong blockBits = r.ReadSip()!.Value;
            int headerBits = r.Position;
            Assert.Equal(totalBits - split[0], headerBits + (long)blockBits);
            r.ReadSerializeInt(StoragePayloadEmitter.HandleSpaceMax);
            ulong valueBits = r.ReadSip()!.Value;
            Assert.Equal(StoragePayloadEmitter.ValueBitsFor(kind), (int)valueBits);

            // re-parse the value with the law (the obj is a minted block id, so only the structure
            // is checked: count/MaximumItems agreement + the node walk tiling to the last bit).
            int valueStart = r.Position;
            Assert.Equal(1, r.ReadBit());
            ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32(), srv = r.ReadUInt32();
            r.ReadUInt32();                                      // the guid randomizer
            Assert.Equal(60u, srv);
            Assert.Equal(kind == 0 ? block.BackpackComponent
                         : kind == 1 ? block.EquipmentComponent
                         : block.QuestStorageComponent, objLo | (objHi << 32));
            Assert.Equal(1, r.ReadBit());                        // ContainerName presence
            Assert.Equal(0u, r.ReadUInt32());                    // ""
            r.Position = valueStart + 194;
            Assert.Equal((uint)StoragePayloadEmitter.SlotCountFor(kind), r.ReadUInt32());
            r.Position = valueStart + StoragePayloadEmitter.StorageCountValueBit;
            Assert.Equal((ushort)StoragePayloadEmitter.SlotCountFor(kind), r.ReadUInt16());
            Assert.Equal(StoragePayloadEmitter.NodesStartValueBits, r.Position - valueStart);
            int occupied = 0;
            for (int slot = 0; slot < StoragePayloadEmitter.SlotCountFor(kind); slot++)
            {
                bool has = r.ReadBit() == 1;
                if (has)
                {
                    r.Position += ItemBits;
                    occupied++;
                    Assert.Equal((uint)slot, r.ReadUInt32());
                }
                else
                {
                    Assert.Equal(0u, r.ReadUInt32());
                }
                r.Position += 128;                               // TransactionIDLock
                Assert.Equal(0, r.ReadBit());
                Assert.Equal((ushort)0, r.ReadUInt16());
            }
            // the window tail: [1b bClientRetrieveOnly][FVector2D Dimension][u16 OverrideMatrix count]
            Assert.Equal(0, r.ReadBit());
            Assert.Equal(StoragePayloadEmitter.DimXFor(kind), BitConverter.UInt64BitsToDouble(r.ReadUInt64()));
            Assert.Equal(StoragePayloadEmitter.DimYFor(kind), BitConverter.UInt64BitsToDouble(r.ReadUInt64()));
            Assert.Equal((ushort)0, r.ReadUInt16());
            Assert.Equal(valueStart + (int)valueBits, r.Position);
            Assert.Equal(StoragePayloadEmitter.ItemCountFor(kind), occupied);
        }
    }

    [Fact]
    public void Minted_Item_Rows_Are_Stable_Per_Character_And_Unique_Per_Item()
    {
        // ONE allocator hands out distinct per-character id spaces; a fresh allocator replaying the same
        // name must land on the same block (the store replays a character through a new allocator).
        NetGuidAllocator alloc = new();
        PlayerNetGuidBlock b1 = alloc.AllocatePlayerBlock("mint-a");
        PlayerNetGuidBlock b1b = new NetGuidAllocator().AllocatePlayerBlock("mint-a");
        PlayerNetGuidBlock b2 = alloc.AllocatePlayerBlock("mint-b");

        StorageItem[] eq1 = StoragePayloadEmitter.MintItems(1, b1.EquipmentComponent);
        StorageItem[] eq1b = StoragePayloadEmitter.MintItems(1, b1b.EquipmentComponent);
        StorageItem[] eq2 = StoragePayloadEmitter.MintItems(1, b2.EquipmentComponent);
        Assert.Equal(13, eq1.Length);
        Assert.Equal(eq1, eq1b);                                  // deterministic per character
        Assert.NotEqual(eq1, eq2);                                // per-character guids differ
        Assert.Equal(13, eq1.Select(i => (i.Item.GuidA, i.Item.GuidB, i.Item.GuidC, i.Item.GuidD))
                            .Distinct().Count());
        Assert.All(eq1, i => Assert.Equal(ItemStorageTable.CapturedFormatTag, i.Item.FormatTag));
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(i => i.Slot), eq1.Select(i => i.Slot));
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(i => i.RecordId),
                     eq1.Select(i => i.Item.RecordId));
    }

    [Fact]
    public void Geometry_Matches_The_Captured_Window_Lengths()
    {
        // the EMPTY law per container = the captured window length (the law pins, from
        // Debugging/output/storage-value-index.tsv): 837 + 178 x nodes with no items.
        Assert.Equal(13_297, FixedValueBits + NodeBits * 70);      // Backpack  (captured, empty)
        Assert.Equal(15_611, FixedValueBits + NodeBits * 83);      // Equipment (law length, empty)
        Assert.Equal(18_637, FixedValueBits + NodeBits * 100);     // Quest     (captured, empty)
        Assert.Equal(5_109, FixedValueBits + NodeBits * 24);       // Resource  (captured, empty)
        // item-inflated Equipment == the captured 29,846 value bits, and with the genuine pInit head
        // the ch3 / ch19 window totals are the captured 29,906 / 29,903.
        Assert.Equal(29_846, StoragePayloadEmitter.ValueBitsFor(1));
        Assert.Equal(16_582, StoragePayloadEmitter.ValueBitsFor(0));   // 3 backpack items
        Assert.Equal(18_637, StoragePayloadEmitter.ValueBitsFor(2));
        Assert.Equal(5_109, StoragePayloadEmitter.ValueBitsFor(3));
        Assert.Equal(29_906, StoragePayloadEmitter.SplitFor(1, StoragePayloadEmitter.StoragePayloadHandle,
            StoragePayloadEmitter.HandleSpaceMax).Sum() - 521);     // ch3 Equipment processed stream
        Assert.Equal(29_903, StoragePayloadEmitter.SplitFor(1, StoragePayloadEmitter.Ch19StoragePayloadHandle,
            StoragePayloadEmitter.Ch19HandleSpaceMax).Sum() - 521);  // ch19 Equipment processed stream
        // every emitted fragment respects the 7616-bit bunch cap
        foreach (int kind in new[] { 0, 1, 2, 3 })
        {
            foreach (var (h, m) in new (uint, uint)[]
                     {
                         (StoragePayloadEmitter.StoragePayloadHandle, StoragePayloadEmitter.HandleSpaceMax),
                         (StoragePayloadEmitter.Ch19StoragePayloadHandle, StoragePayloadEmitter.Ch19HandleSpaceMax),
                     })
            {
                foreach (int frag in StoragePayloadEmitter.SplitFor(kind, h, m).Skip(1))
                {
                    Assert.True(frag <= 7616, $"kind {kind}: fragment {frag} exceeds the 7616 cap");
                }
            }
        }
    }
}
