// r76 (P4a) + r85 (P6-b) + r133 (track A: THE ITEMS) - the storage payload windows, GENERATIVE,
// on BOTH channels.
//
// Grammar (rounds 75/75b, T15/T16 + docs/wire/ReplicationGrammar.md §2.8): each window is an
// ActorRootNoRepLayout block
//   [0][1] + SIP(blockBits) + [SerializeInt(h, max) = ClientReceiveStoragePayload: h237/max1040 in
//   the PC-channel flattened command space, h108/max128 in the PAWN space (7-bit read - bound
//   pinned [109,236])] + SIP(valueBits) + value.
//
// THE VALUE LAW, field by field (r133 - the v81d property narration of the client's own param
// deserializer, Debugging/v81d_parse_params.py, cross-checked against the SDK's
// FItemStorageData/FItemStorageNode member offsets and tile-exact on all four captured windows;
// the r85 "837 + 89 x SlotCount" grid was the same TOTAL geometry read through a 1-bit-shifted
// lens - a u32 straddling [1b flag][u16 count], which is why it worked):
//   [1b value has][TargetStorage 128b guid]                        = 129
//   [1b ContainerName has][i32 len=0]                              -> "" (0 chars read)
//   [f32 MaximumWeight][i32 MaximumItems][1b bool]
//   [f32][f32][FVector 3x64][FVector 3x64][1b bool]                (FVector/FVector2D are LWC = doubles)
//   [u16 Storage count]                                            -> nodes start at value bit 692
//   [SlotCount x FItemStorageNode]
//   [1b bClientRetrieveOnly][FVector2D 2x64][u16 OverrideMatrix count] = 145 tail
//   => valueBits = 837 + 178 x SlotCount + 1095 x nItems.
// Node law (narrated at the client's reader positions - empty node 178, occupied 1273):
//   [1b has-item]([1095b FItemInstance - ItemStorageTable.WriteInterior])
//   [i32 Slot][FGuid TransactionIDLock 4x32][1b bCheckItemLootPermission][u16 ItemLootPermission=0]
// Captured slot counts (the MaximumItems + count pair): Backpack 70, Equipment 83, Quest 100,
// Resource 24; the captured Equipment window carries 13 items (slots 1,2,5,6,15,16,17,23,26,29,
// 33,35,38) -> 837 + 178x83 + 1095x13 = 29,846 = the captured value length EXACTLY, so the item
// windows are back to the genuine bunch geometry (ch3 29,906 / ch19 29,903 bits). The whole capture
// walks at ZERO surplus (Debugging/output/storage-value-index.tsv), and the ONLY non-zero tail field
// anywhere is the 24-slot ResourceStorage window's Dimension = (6,4) - its grid size, carried by
// Kinds[].DimX/DimY (the re-encode test requires it: writing zeros there breaks bit equality).
// THE LENGTH IS LOAD-BEARING, NOT COSMETIC (the r82 live verdict): declare a value length the
// client's walk cannot consume and ReceivePropertiesForRPC mismatches -> the actor's
// ClientReceiveStoragePayload field cache goes bIncompatible -> every later storage RPC is
// silently skipped. Hence the geometry asserts below.
// The TargetStorage triple is the MINTED block id (r76: block.BackpackComponent/Equipment/
// QuestStorageComponent + base+20/22/24) EXCEPT ResourceStorage 10341556 - the r40 bind contract's
// fixed id (ResourceStorageBind.CapturedObjId/CapturedRandomizer). AppearanceChainEmitter registers
// the trio paths (Ch19StorageExports) so every reference session-wide lands on one minted object.
// Unconditional-generative since G5 (r106; was AOC_STORAGE_GENERATIVE ch3 r77 /
// AOC_STORAGE_CH19_GENERATIVE ch19 r84).
using Aoc.GameServer.Net;
using Aoc.GameServer.World;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class StoragePayloadEmitter
{
    public const uint Channel = 3;

    /// <summary>Changelist ordinal of ClientReceiveStoragePayload on the PC channel (T16: the
    /// bounded-1040 read yields 237 in all three windows; 971's ch19 counterpart = 108).</summary>
    public const uint StoragePayloadHandle = 237;

    /// <summary>The PC-channel flattened command-space bound for the bounded SerializeInt read
    /// (T16 matrix: max=1040 is the unique value that splits header/len and tiles len-to-end in
    /// all three windows; the r45 PC field-space map = 1032 handles + slack).</summary>
    public const uint HandleSpaceMax = 1040;

    /// <summary>P6-a (r82): the same RPC in the PAWN's flattened command space (the ch19 tail's
    /// four pushes decode h=108 - Debugging/output/tail_structural_decode.txt, 959/962/967/971).</summary>
    public const uint Ch19StoragePayloadHandle = 108;

    /// <summary>Changelist bound used for the h108 read (the identical-7-bits argument in
    /// Ch19StorageWindowsTests; vs the PC space hBits(237,1040) = 10 - the source of the 3-bit
    /// ch3-vs-ch19 window deltas).</summary>
    public const uint Ch19HandleSpaceMax = 128;

    // ── the value law (see the header) ──
    /// <summary>[flag 1][guid 128] + the 562-bit FItemStorageData header + its u16 count + the
    /// 145-bit tail: everything that is not a node.</summary>
    public const int WindowFixedValueBits = 837;

    /// <summary>An empty FItemStorageNode (r133 narration): [1b][i32 Slot][128b guid][1b][u16].</summary>
    public const int NodeBits = 178;

    /// <summary>What an occupied node adds on top of the empty record (the interior width).</summary>
    public const int ItemBits = ItemStorageTable.ItemBits;         // 1095

    /// <summary>Value bit offset of the first node and of the Storage u16 count.</summary>
    public const int NodesStartValueBits = 692;
    public const int StorageCountValueBit = 676;

    public const int SourceNone = 0, SourceBackpack = 1, SourceEquipment = 2;

    internal readonly record struct Container(
        ulong CapturedObj, string Name, int SlotCount, int ItemSource, int HeadBits,
        double DimX, double DimY);

    /// <summary>The four container kinds (window index == kind index; kind 3 is the ch19-only 971
    /// ResourceStorage push). HeadBits = the captured sacrificial pInit-head size, kept so the
    /// window topology matches the capture. DimX/DimY = the captured tail <c>Dimension</c> FVector2D:
    /// zero for the three minted containers, (6,4) for the resource grid (the one non-zero tail
    /// field anywhere in the capture - Debugging/output/storage-value-ch3-1012.bin / -ch19-971.bin).</summary>
    private static readonly Container[] Kinds =
    [
        new(10341546, "BackpackComponent",         70, SourceBackpack,  513, 0.0, 0.0),
        new(10341548, "EquipmentComponent",        83, SourceEquipment, 521, 0.0, 0.0),
        new(10341550, "QuestStorageComponent",    100, SourceNone,      545, 0.0, 0.0),
        new(10341556, "ResourceStorageComponent",  24, SourceNone,        0, 6.0, 4.0),
    ];

    public static int KindCount => Kinds.Length;
    public static int SlotCountFor(int kind) => Kinds[kind].SlotCount;

    /// <summary>The captured tail <c>Dimension</c> FVector2D a kind carries (0/0 for the minted trio,
    /// 6x4 for the resource grid) - the only non-zero tail field anywhere in the capture.</summary>
    public static double DimXFor(int kind) => Kinds[kind].DimX;
    public static double DimYFor(int kind) => Kinds[kind].DimY;

    /// <summary>The items this container carries (fresh-character design rows - see
    /// ItemStorageTable / StarterGearKit). Instance guids are minted per character in
    /// <see cref="ItemsFor"/>. r141: the optional kit is the PER-CLASS gear
    /// (ArchetypeProfile.Current.StarterGear at the production call sites); null = the captured
    /// Bard fixture - byte-identical to the pre-r141 reading (StarterGearKit.Bard IS those arrays).</summary>
    public static int ItemCountFor(int kind, StarterGearKit? gear = null)
    {
        StarterGearKit kit = gear ?? StarterGearKit.Bard;
        return Kinds[kind].ItemSource switch
        {
            SourceBackpack => kit.Backpack.Count,
            SourceEquipment => kit.Equipment.Count,
            _ => 0,
        };
    }

    /// <summary>The window's value-region length for a container kind (r141: kit-aware - the law
    /// counts the kit's rows, it never pins 13).</summary>
    public static int ValueBitsFor(int kind, StarterGearKit? gear = null)
        => WindowFixedValueBits + NodeBits * Kinds[kind].SlotCount + ItemBits * ItemCountFor(kind, gear);

    private static StorageItem[] ItemsFor(Container c, ulong obj, StarterGearKit? gear = null)
    {
        StarterGearKit kit = gear ?? StarterGearKit.Bard;
        IReadOnlyList<GearRow> table = c.ItemSource switch
        {
            SourceBackpack => kit.Backpack,
            SourceEquipment => kit.Equipment,
            _ => [],
        };
        var rows = new StorageItem[table.Count];
        for (int i = 0; i < table.Count; i++)
        {
            GearRow r = table[i];
            rows[i] = new StorageItem(r.Slot, ItemStorageTable.Mint(obj, Array.IndexOf(Kinds, c), r.Slot, r.RecordId, r.Field128));
        }
        return rows;
    }

    /// <summary>Splits for a window: the genuine pInit head size, then 7616-bit conts and the
    /// remainder at the LAW length of THIS container (items included - the geometry follows the
    /// content, never a captured byte count).</summary>
    private static int[] LawSplit(int pInitBits, int processedBits)
    {
        var parts = new List<int> { pInitBits };
        int left = processedBits;
        while (left > 7616) { parts.Add(7616); left -= 7616; }
        parts.Add(left);
        return parts.ToArray();
    }

    /// <summary>Window processed length = 2 + SIP(blockBits) + blockBits with
    /// blockBits = hBits + SipBitCount(valueBits) + valueBits.</summary>
    private static int ProcessedBits(uint handle, uint spaceMax, int valueBits)
    {
        int blockBits = Ue5BitWriter.SerializeIntBitCount(handle, spaceMax) + SipBitCount((ulong)valueBits) + valueBits;
        return 2 + SipBitCount((ulong)blockBits) + blockBits;
    }

    /// <summary>The emit split for a kind on a channel (index 0 = the sacrificial head span).
    /// r141: kit-aware (geometry follows the kit's content - LawSplit is already count-free).</summary>
    public static int[] SplitFor(int kind, uint handle, uint spaceMax, StarterGearKit? gear = null)
        => LawSplit(Kinds[kind].HeadBits, ProcessedBits(handle, spaceMax, ValueBitsFor(kind, gear)));

    // ── ch3 (PC channel): the trio windows, kinds 0..2 ──
    private static readonly uint[] PcKinds = [0, 1, 2];

    /// <summary>The CAPTURED fragment count a generative ch19 window replaces in the probe stream
    /// (the capture: 959 = 3 bunches, 962 = 5, 967 = 4, 971 = 1; the emit count follows the law and
    /// may differ - with the 13 items the Equipment window is back to the genuine 5. The sequencer
    /// continues from the tail's LAST emitted chSeq so the stream stays gap-free - the r76c seed law
    /// is honored by construction.)</summary>
    public static int Ch19CapturedSpan(int windowIdx) => windowIdx switch
    {
        0 => 3, 1 => 5, 2 => 4, 3 => 1, _ => 0,
    };

    /// <summary>The ch19 tail generative emission kinds by captured chSeq: 0..2 = the trio windows
    /// (959/962/967), 3 = the 971 single-bunch ResourceStorage push. -1 = not a generative
    /// initial fragment.</summary>
    public static int Ch19WindowIndex(int capturedChSeq) => capturedChSeq switch
    {
        959 => 0, 962 => 1, 967 => 2, 971 => 3, _ => -1,
    };

    public static int[] Ch19WindowSplit(int windowIdx, StarterGearKit? gear = null)
        => SplitFor(windowIdx, Ch19StoragePayloadHandle, Ch19HandleSpaceMax, gear);

    /// <summary>Build one ch19 window's bit stream (sacrificial pInit head + processed stream),
    /// pawn-space envelope h108/128. Same shape as <see cref="BuildWindow"/>. Kind 3 (971) has NO
    /// head - it is the full reliable single bunch, and its TargetStorage stays at the captured
    /// bind id (ResourceStorageBind), not a minted block id.</summary>
    public static byte[] BuildCh19Window(PlayerNetGuidBlock block, int windowIdx, out int totalBits,
        StarterGearKit? gear = null)
    {
        if (windowIdx == 3)
        {
            return BuildCh19ResourceWindow(out totalBits);
        }
        return BuildWindowFrom(windowIdx, ContainerObj(block, Kinds[windowIdx].CapturedObj),
            Ch19StoragePayloadHandle, Ch19HandleSpaceMax, out totalBits, gear);
    }

    /// <summary>The ch19 ResourceStorage window content (the 971 push = 5,150 bits, bind triple,
    /// no head). ALSO the reply to the client's <c>ServerRequestStorageData</c>: the genuine
    /// capture's chSeq-985 re-push (t=+7268 ms, 3.35 s after the 959-971 burst, 1.4 s after the
    /// client's request per the log) is BYTE-EXACT EQUAL to the 971 fragment (r101 oracle proof,
    /// Oracle/PawnPostInitDeltaProbe.cs) - the server answers the request by re-pushing the
    /// resource window verbatim. Delivered as a plain reliable ch19 bunch by
    /// <see cref="PawnPostInitDeltaEmitter.BuildStorageReplyBunch"/>.</summary>
    public static byte[] BuildCh19ResourceWindow(out int totalBits)
    {
        byte[] single = BuildProcessed(ResourceStorageBind.CapturedObjId,
            ResourceStorageBind.CapturedRandomizer, Kinds[3], [],
            Ch19StoragePayloadHandle, Ch19HandleSpaceMax, out totalBits);
        if (totalBits != 5150)
        {
            throw new InvalidOperationException($"971 geometry {totalBits} != 5150");
        }
        return single;
    }

    /// <summary>Build the fragments (3 + 5 + 4 bunches at the genuine geometry) sequenced from
    /// <paramref name="seq"/> (incremented per bunch). Header/writer forms = the proven
    /// PcPostInitWindowEmitter ones.</summary>
    public static List<byte[]> BuildWindows(PlayerNetGuidBlock block, ref ushort seq, StarterGearKit? gear = null)
    {
        var bunches = new List<byte[]>(12);
        foreach (uint kind in PcKinds)
        {
            Container c = Kinds[(int)kind];
            byte[] window = BuildWindow(block, (int)kind, out int bits, gear);
            int[] split = SplitFor((int)kind, StoragePayloadHandle, HandleSpaceMax, gear);
            int offset = 0;
            for (int i = 0; i < split.Length; i++)
            {
                int chunk = split[i];
                if (i == 0 && split.Length > 1)
                {
                    // THE INITIAL-PARTIAL LAW (r128, decoded from the client binary, sub_3F32E00):
                    // an initial partial with bits > 0 and no package-map exports is DROPPED unless
                    // its declared size is byte-aligned ("Corrupt partial bunch... BitsLeft = 513" +
                    // "Received corrupted packet data", one pair per window head, chronic since r28b).
                    // The chain SURVIVED because the engine creates the pending bunch BEFORE the
                    // check - the head bits died, the conts assembled clean (13338 = Completed, live-
                    // proven). The head content was always sacrificial ZEROS, so the zero-warning form
                    // is a 0-bit initial: bits <= 0 skips the check entirely (the engine's "It only
                    // contained NetGUIDs" path - the pattern our ch19 wrapper heads already run).
                    bunches.Add(PcPostInitWindowEmitter.BuildFragment(seq++, [], 0, true, false));
                    offset += chunk;   // skip the sacrificial zeros - the client discarded them anyway
                    continue;
                }
                byte[] frag = new byte[(chunk + 7) / 8];
                for (int b = 0; b < chunk; b++)
                {
                    if (((window[(offset + b) >> 3] >> ((offset + b) & 7)) & 1) != 0)
                    {
                        frag[b >> 3] |= (byte)(1 << (b & 7));
                    }
                }
                bunches.Add(PcPostInitWindowEmitter.BuildFragment(
                    seq++, frag, chunk, i == 0, i == split.Length - 1));
                offset += chunk;
            }
            if (offset != bits)
            {
                throw new InvalidOperationException($"window {c.Name}: split {offset} != stream {bits}");
            }
        }
        return bunches;
    }

    /// <summary>Assemble one window's bit buffer: the sacrificial pInit head (zeros - the wire head
    /// bunch is a 0-bit initial, r128; these bits exist only so split[0] keeps the captured
    /// geometry) followed by the processed stream (envelope + block).</summary>
    public static byte[] BuildWindow(PlayerNetGuidBlock block, int containerIdx, out int totalBits,
        StarterGearKit? gear = null)
        => BuildWindowFrom(containerIdx, ContainerObj(block, Kinds[containerIdx].CapturedObj),
            StoragePayloadHandle, HandleSpaceMax, out totalBits, gear);

    private static byte[] BuildWindowFrom(int kind, ulong obj, uint handle, uint spaceMax, out int totalBits,
        StarterGearKit? gear = null)
    {
        Container c = Kinds[kind];
        byte[] processed = BuildProcessed(obj, SpawnEmitters.RandomHash(obj), c, ItemsFor(c, obj, gear),
            handle, spaceMax, out int processedBits, gear);
        int pInit = c.HeadBits;
        totalBits = pInit + processedBits;
        var w = new Ue5BitWriter(totalBits / 8 + 64);
        WriteZeros(w, pInit);
        for (int i = 0; i < processedBits; i++)
        {
            w.WriteBit((processed[i >> 3] >> (i & 7)) & 1);
        }
        return w.ToArray();
    }

    /// <summary>The window core: envelope + [flag][TargetStorage triple][the FItemStorageData
    /// value]. Tiles the declared value to the last bit.</summary>
    private static byte[] BuildProcessed(ulong obj, uint guidRandomizer, Container c,
        StorageItem[] items, uint handle, uint spaceMax, out int totalBits, StarterGearKit? gear = null)
    {
        int valueBits = WindowFixedValueBits + NodeBits * c.SlotCount + ItemBits * items.Length;
        if (valueBits != ValueBitsFor(Array.IndexOf(Kinds, c), gear))
        {
            throw new InvalidOperationException(
                $"{c.Name}: valueBits {valueBits} violates the window law for this kind");
        }
        foreach (StorageItem item in items)
        {
            if (item.Slot < 0 || item.Slot >= c.SlotCount)
            {
                throw new InvalidOperationException(
                    $"{c.Name}: item slot {item.Slot} outside the {c.SlotCount}-node container");
            }
        }

        int hBits = Ue5BitWriter.SerializeIntBitCount(handle, spaceMax);
        int lenBits = SipBitCount((ulong)valueBits);
        int blockBits = hBits + lenBits + valueBits;
        totalBits = 2 + SipBitCount((ulong)blockBits) + blockBits;

        var w = new Ue5BitWriter(totalBits / 8 + 64);
        w.WriteBit(0);                                     // bHasRepLayout = 0
        w.WriteBit(1);                                     // bIsActor = 1  (ActorRootNoRepLayout)
        w.WriteSip((ulong)blockBits);
        w.WriteSerializeInt(handle, spaceMax);
        w.WriteSip((ulong)valueBits);
        WriteValueRegion(w, obj, guidRandomizer, Array.IndexOf(Kinds, c), items);

        if (w.BitPosition != totalBits)
        {
            throw new InvalidOperationException($"{c.Name}: wrote {w.BitPosition} != {totalBits}");
        }
        return w.ToArray();
    }

    /// <summary>The FItemStorageData value region: appends
    /// 837 + 178 x SlotCount + 1095 x items.Length bits (= <see cref="ValueBitsFor"/> for the
    /// production item set). Public so the law test can re-encode the CAPTURED windows with their own
    /// TargetStorage and item instance guids and diff every bit (the r134 proof standard = the r104
    /// morph law test).</summary>
    public static void WriteValueRegion(Ue5BitWriter w, ulong obj, uint guidRandomizer,
        int kind, StorageItem[] items)
    {
        Container c = Kinds[kind];
        // The law is a slot RANGE, not a fixed item count: re-encoding a captured container that
        // carried a different number of items must work (ItemStorageLawTests). The production
        // windows still pin their own length - BuildProcessed rejects any value that does not equal
        // ValueBitsFor(kind), i.e. exactly ItemCountFor(kind) rows.
        var usedSlots = new HashSet<int>();
        foreach (StorageItem item in items)
        {
            if (item.Slot < 0 || item.Slot >= c.SlotCount)
            {
                throw new InvalidOperationException(
                    $"{c.Name}: item slot {item.Slot} outside the {c.SlotCount}-node container");
            }
            if (!usedSlots.Add(item.Slot))
            {
                throw new InvalidOperationException($"{c.Name}: duplicate item slot {item.Slot}");
            }
        }

        // value: [flag 1][TargetStorage triple]
        w.WriteBit(1);
        w.WriteUInt32((uint)(obj & 0xFFFFFFFF));
        w.WriteUInt32((uint)(obj >> 32));
        w.WriteUInt32(60);
        w.WriteUInt32(guidRandomizer);

        // FItemStorageData header (narration order; every scalar zero except MaximumItems)
        w.WriteBit(1);                                     // ContainerName presence
        w.WriteUInt32(0);                                  // FString len 0 = "" (no chars read)
        w.WriteBits(0, 32);                                // MaximumWeight f32
        w.WriteUInt32((uint)c.SlotCount);                  // MaximumItems = the node count
        w.WriteBit(0);                                     // bLootFountainOnDeath
        w.WriteBits(0, 32);                                // ItemDropOnDestructionPercent f32
        w.WriteBits(0, 32);                                // MaximumItemsToDropPercent f32
        WriteZeros(w, 192);                                // MinimumImpulse FVector (3 x double)
        WriteZeros(w, 192);                                // MaximumImpulse FVector (3 x double)
        w.WriteBit(0);                                     // bRandomizeAngular
        w.WriteUInt16((ushort)c.SlotCount);                // Storage array count

        // the node array: one node per slot, the container's items at their own slots
        for (int slot = 0; slot < c.SlotCount; slot++)
        {
            StorageItem found = default;
            bool has = false;
            foreach (StorageItem item in items)
            {
                if (item.Slot == slot) { found = item; has = true; break; }
            }
            w.WriteBit(has ? 1 : 0);
            if (has)
            {
                ItemInstanceRow interior = found.Item;
                ItemStorageTable.WriteInterior(w, in interior);
            }
            w.WriteUInt32(has ? (uint)slot : 0);           // Slot (0 = the empty-node default)
            WriteZeros(w, 128);                            // TransactionIDLock (zero in the capture)
            w.WriteBit(0);                                 // bCheckItemLootPermission
            w.WriteUInt16(0);                              // ItemLootPermission count
        }

        // tail: [1b bClientRetrieveOnly][FVector2D Dimension 2 x double][u16 OverrideMatrix count]
        w.WriteBit(0);
        w.WriteBits(BitConverter.DoubleToUInt64Bits(c.DimX), 64);
        w.WriteBits(BitConverter.DoubleToUInt64Bits(c.DimY), 64);
        w.WriteUInt16(0);
    }

    /// <summary>The per-character item rows for a container kind (instance guids minted from the
    /// minted container object id, so a character always re-sends the same items).</summary>
    public static StorageItem[] MintItems(int kind, ulong obj, StarterGearKit? gear = null) => ItemsFor(Kinds[kind], obj, gear);

    /// <summary>Mapped minted container object id: captured 10341546/48/50 -> block +20/+22/+24.
    /// The same map the AppearanceChainEmitter registration + remaps use (kept consistent).
    /// Resource 10341556 / Reward 10341552 stay at their captured ids (the bind contract / unused).</summary>
    public static ulong ContainerObj(PlayerNetGuidBlock block, ulong capturedObj) => capturedObj switch
    {
        10341546 => block.BackpackComponent,
        10341548 => block.EquipmentComponent,
        10341550 => block.QuestStorageComponent,
        _ => capturedObj,
    };

    /// <summary>Bits consumed by <see cref="Ue5BitWriter.WriteSip"/> for the value (8 per
    /// 7-value-bit chunk).</summary>
    public static int SipBitCount(ulong value)
    {
        int chunks = 1;
        value >>= 7;
        while (value != 0 && chunks < 5) { chunks++; value >>= 7; }
        return chunks * 8;
    }

    private static void WriteZeros(Ue5BitWriter w, int bits)
    {
        while (bits > 0)
        {
            int n = Math.Min(bits, 64);
            w.WriteBits(0, n);
            bits -= n;
        }
    }
}
