// r133 (track A): the storage window's ITEM records - FItemInstance as the wire carries it.
//
// THE LAW (v81d property narration + re-encode proof, 2026-12-17):
// The client's RPC param deserializer reads FItemStorageNode as
//     [1b has-item]([1095b FItemInstance])[i32 Slot][FGuid TransactionIDLock 4x32][1b loot-perm][u16 count]
// i.e. 178 bits empty / 1273 bits occupied (Debugging/v81d_parse_params.py, the four captured
// storage windows tile dead-exact). The item interior is OPAQUE to that narration - one call
// consumes 1096 bits for every item - because FItemInstance serializes NATIVELY (no property walk,
// same family as the r104 morph block). Its content is therefore pinned the same way the action
// bar was: model + re-encode. Debugging/item_interior_model.py re-encodes all 13 occupied nodes of
// the captured Equipment window (Debugging/output/storage-value-ch19-962.bin) and reports
//     every set bit of every item is covered by the model below, and bits 705..1094 are ZERO
//     in all 13 rows.
// Widths are constant across rows (no internal length affects the total): the interior is a FIXED
// 1095-bit record, so an emitted item inflates the window by exactly ItemBits bits.
//
// FIELD SEMANTICS (what the bits mean):
//   RecordId      = the design-data record id of the item definition (the 0x5429E4..0x5429E9 family -
//                   the same id space as the action bar's AbilityId and LevelingDesignMaps).
//   F64           = 0x202 in all 13 rows of 7 distinct record families -> a format/version tag,
//                   not per-item data. Semantics OPEN; emitted verbatim.
//   F128          = f32, captured values 0.0 / 11.0 / 12.0 / 38.0 (durability-or-charges; OPEN).
//   Guid          = the per-instance FGuid, and the SAME 128 bits repeat at +513 (the wire carries
//                   the instance guid twice) with LockExpiration == CreationTime in every row.
//   CreationTime  = FDateTime ticks; identical in all rows (the fixture's character-creation stamp).
//   the +384/+448 u64s, the +512 bit and the 390-bit tail = zero in every captured row (the remaining
//                   FItemInstance leaves: Quality/EnchantmentLevel/TemperingValue/SocketedGems/
//                   bIsStolen/Persisted*/SynchronizedTimestamp - the exact per-field split of the
//                   zero tail is OPEN and irrelevant to emission: only the total is fixed).
//
// THE ROWS below are server-side design data on the same standing as ActionbarSlotTable /
// LevelingDesignMaps: semantically decoded from the capture oracle, transcribed as data, written
// generatively. NO captured guid is emitted - <see cref="MintItem"/> derives a per-character
// instance guid from the minted pawn object id.
namespace Aoc.GameServer.World;

using Aoc.Protocol.Wire;

/// <summary>One FItemInstance wire record (1,095 fixed bits; see the law above). The instance
/// guid is carried once and written twice, exactly as the genuine wire does.</summary>
public readonly record struct ItemInstanceRow(
    ulong RecordId,
    uint FormatTag,
    float Field128,
    uint GuidA, uint GuidB, uint GuidC, uint GuidD,
    long CreationTimeTicks);

/// <summary>An item placed in a container slot: the node's own <c>Slot</c> index plus its record.</summary>
public readonly record struct StorageItem(int Slot, ItemInstanceRow Item);

public static class ItemStorageTable
{
    /// <summary>The fixed interior width (narrated: presence bit + 1095 bits per occupied node).</summary>
    public const int ItemBits = 1095;

    /// <summary>[has 1] + interior.</summary>
    public const int OccupiedNodeBits = 1 + ItemBits + 32 + 128 + 1 + 16;   // 1273

    public const int EmptyNodeBits = 1 + 32 + 128 + 1 + 16;                 // 178

    /// <summary>The value every captured row carries at interior +64 (a format tag - OPEN).</summary>
    public const uint CapturedFormatTag = 0x202;

    /// <summary>The captured creation stamp (2026-02-17T03:37:54Z, identical in all 13 rows). The
    /// client only ever renders it as the item's creation date; per-character variation buys nothing
    /// observable, so it is a stable constant (OPEN: tie to the store's character creation time).</summary>
    public const long CreationTimeTicks = 639068962740000000L;

    /// <summary>The fixture's fresh-character EQUIPMENT (13 items at slots 1,2,5,6,15,16,17,23,26,
    /// 29,33,35,38 of the 83-slot EquipmentComponent). RecordId + Field128 are transcribed from the
    /// capture; the instance guids are NOT (they are minted per character).</summary>
    public static readonly (int Slot, ulong RecordId, float Field128)[] StartingEquipment =
    [
        (1,  0x5429E585D93F0004UL, 0.0f),
        (2,  0x5429E50C59040156UL, 11.0f),
        (5,  0x5429E50C5907017CUL, 11.0f),
        (6,  0x5429E50C590A01A2UL, 11.0f),
        (15, 0x5429E5E1EA100004UL, 11.0f),
        (16, 0x5429E57C5A600000UL, 11.0f),
        (17, 0x5429E65F79FE0081UL, 12.0f),
        (23, 0x5429E44AA9AA0326UL, 0.0f),
        (26, 0x5429E92B1B6F0143UL, 38.0f),
        (29, 0x5429E92B1B4C0142UL, 38.0f),
        (33, 0x5429E92B1B170140UL, 38.0f),
        (35, 0x5429E92B1AFA013FUL, 38.0f),
        (38, 0x5429E92B1B2D0141UL, 38.0f),
    ];

    /// <summary>The fresh-character backpack. The fixture's bag was EMPTY; these are the same
    /// genuine design records (real item definitions the client can resolve), placed in bag slots
    /// so the inventory grid is not blank. Slot indices must be &lt; the container's slot count.</summary>
    public static readonly (int Slot, ulong RecordId, float Field128)[] StartingBackpack =
    [
        (0, 0x5429E92B1B6F0143UL, 38.0f),
        (1, 0x5429E92B1B4C0142UL, 38.0f),
        (2, 0x5429E57C5A600000UL, 11.0f),
    ];

    /// <summary>Mints a per-character item instance row: the design record + a deterministic unique
    /// instance guid derived from <paramref name="seedObj"/> (the minted container object id) and the
    /// slot, so the same character always re-sends the same items and no two items collide.</summary>
    public static ItemInstanceRow Mint(ulong seedObj, int containerTag, int slot, ulong recordId, float field128)
    {
        ulong Mix(int k) => Protocol.Emit.SpawnEmitters.RandomHash(
            seedObj * 0x100000001B3UL ^ ((ulong)containerTag << 40) ^ ((ulong)slot << 8) ^ (uint)k);
        return new ItemInstanceRow(
            recordId, CapturedFormatTag, field128,
            (uint)Mix(1), (uint)Mix(2), (uint)Mix(3), (uint)Mix(4), CreationTimeTicks);
    }

    /// <summary>Writes one item interior: exactly <see cref="ItemBits"/> bits, the model above.</summary>
    public static void WriteInterior(Ue5BitWriter w, in ItemInstanceRow row)
    {
        int start = w.BitPosition;
        w.WriteUInt64(row.RecordId);                       // +0   design record id
        w.WriteUInt32(row.FormatTag);                      // +64  0x202 in every captured row
        w.WriteUInt32(0);                                  // +96
        w.WriteBits(BitConverter.SingleToUInt32Bits(row.Field128), 32);   // +128
        w.WriteUInt32(0);                                  // +160
        w.WriteUInt32(row.GuidA);                          // +192 FGuid
        w.WriteUInt32(row.GuidB);
        w.WriteUInt32(row.GuidC);
        w.WriteUInt32(row.GuidD);
        w.WriteUInt64(unchecked((ulong)row.CreationTimeTicks));   // +320 FDateTime
        w.WriteUInt64(0);                                  // +384
        w.WriteUInt64(0);                                  // +448
        w.WriteBit(0);                                     // +512
        w.WriteUInt32(row.GuidA);                          // +513 the SAME guid again
        w.WriteUInt32(row.GuidB);
        w.WriteUInt32(row.GuidC);
        w.WriteUInt32(row.GuidD);
        w.WriteUInt64(unchecked((ulong)row.CreationTimeTicks));   // +641 again
        while (w.BitPosition - start < ItemBits)           // +705..1094 zero tail
        {
            w.WriteBit(0);
        }
        if (w.BitPosition - start != ItemBits)
        {
            throw new InvalidOperationException($"item interior wrote {w.BitPosition - start} != {ItemBits}");
        }
    }
}
