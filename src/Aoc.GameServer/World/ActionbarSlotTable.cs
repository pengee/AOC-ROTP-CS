// ROUND 102 (2026-11-19): the server-side action bar - the data half of the r102
// LAW-FORM for ClientReceiveActionbarSlotPayload (ch3 PC channel; RPC handle 213,
// fn FName 119250 - both runtime-verified by v81c/v81d).
//
// THE v81d DECODE (trace run 2026-11-19, Debugging/v81d_parse_params.py, re-encode
// identity BIT-EXACT vs the capture): the client's own param deserializer narrated the
// wire value region as
//     [1b param has][u16 LE Num][Num x 495-bit FActionbarSlotRuntimeData][1b ReturnValue]
// and per element (fixed-width fields - constant widths across all elements):
//     BankIndex i32(32) | SlotIndex i32(32) | UseType enum(4) | Instigator enum(3) |
//     AbilityId i64(64) | SkillRankId i64(64) | PetCommandId i64(64) | ItemRecordId i64(64) |
//     FGuid 4x32 | Rarity enum(4) | Quality i32(32) | ComboButton enum(4)   = 495 bits
// (PetCommandId is NOT in the Dumper-7 struct dump - the 64-bit field between
// SkillRankId and ItemRecordId is wire-real; the client's EF550 cache reads it.)
//
// The BAR ROWS are server-side design data (the same standing as
// World/LevelingDesignMaps.cs): semantically decoded from the capture oracle,
// transcribed as data, written generatively. r122: the rows MOVED to
// World/ArchetypeProfile.cs (ArchetypeProfile.Bard.BarSlots) - this class keeps the
// wire law (widths + writer) and the DefaultBardBar compatibility view.
//
// THE LOAD-BEARING LAW (r101 batch 2026-11-18): omitting this push kills the spell bar
// (Quick Wit uncastable - the client's ServerSetActionbarSlotUseData uplinks wait for
// the echo). It is the ONLY registry-track RPC that is; the other 20 blocks stay
// sparse-omit. See docs/RUNBOOK-batch-r100.md + docs/RUNBOOK-trace-v81d.md.
namespace Aoc.GameServer.World;

using Aoc.Protocol.Wire;

/// <summary>One FActionbarSlotRuntimeData row (SDK GameSystemsPlugin_structs.hpp:12327
/// + the wire-real PetCommandId). Widths per field are fixed by the r102 law.</summary>
public readonly record struct ActionbarSlotRuntimeData(
    int BankIndex,
    int SlotIndex,
    int UseType,
    int Instigator,
    ulong AbilityId,
    ulong SkillRankId,
    ulong PetCommandId,
    ulong ItemRecordId,
    uint GuidA, uint GuidB, uint GuidC, uint GuidD,
    int Rarity,
    int Quality,
    int ComboButton);

public static class ActionbarSlotTable
{
    /// <summary>The narrated fixed widths (r102 law).</summary>
    public const int ElementBits = 32 + 32 + 4 + 3 + 64 + 64 + 64 + 64 + 32 * 4 + 4 + 32 + 4;   // 495

    /// <summary>has(1) + Num(u16) + rows + ReturnValue(1).</summary>
    public static int ValueBitsFor(int slotCount) => 1 + 16 + slotCount * ElementBits + 1;

    /// <summary>The default bard bar rows (r122: MOVED to <see cref="ArchetypeProfile.Bard"/>;
    /// this property is the compatibility view - e0 = the Quick Wit grant (AbilityId
    /// 0x5429E58601CD0000, SkillRankId 0x5429E58602DA0005; use=2 = the design-ability form),
    /// e1-e4 = bank-4 quick-slots (use=1 / use=7 forms; ids ride verbatim - no NetGUID).</summary>
    public static IReadOnlyList<ActionbarSlotRuntimeData> DefaultBardBar => ArchetypeProfile.Bard.BarSlots;

    public static int DefaultValueBits => ValueBitsFor(DefaultBardBar.Count);   // 2493

    /// <summary>Writes the RPC value region exactly as the client reads it (r101b law):
    /// [has=1][u16 Num][rows x 495][ReturnValue=0].</summary>
    public static void WriteValue(Ue5BitWriter w, IReadOnlyList<ActionbarSlotRuntimeData>? slots = null)
    {
        slots ??= ArchetypeProfile.Current.BarSlots;   // r122: the active profile (B-pinned to Bard)
        w.WriteBit(1);                          // the TArray param presence bit
        w.WriteBits((ulong)slots.Count, 16);    // raw u16 LE count (narrated: 16 bits for Num=5)
        foreach (ActionbarSlotRuntimeData s in slots)
        {
            WriteSlot(w, in s);
        }
        w.WriteBit(0);                          // the RPC ReturnValue bit (bool - 0 in the capture)
    }

    public static void WriteSlot(Ue5BitWriter w, in ActionbarSlotRuntimeData s)
    {
        w.WriteBits((ulong)s.BankIndex, 32);
        w.WriteBits((ulong)s.SlotIndex, 32);
        w.WriteBits((ulong)s.UseType, 4);
        w.WriteBits((ulong)s.Instigator, 3);
        w.WriteUInt64(s.AbilityId);
        w.WriteUInt64(s.SkillRankId);
        w.WriteUInt64(s.PetCommandId);
        w.WriteUInt64(s.ItemRecordId);
        w.WriteUInt32(s.GuidA);
        w.WriteUInt32(s.GuidB);
        w.WriteUInt32(s.GuidC);
        w.WriteUInt32(s.GuidD);
        w.WriteBits((ulong)s.Rarity, 4);
        w.WriteBits((ulong)s.Quality, 32);
        w.WriteBits((ulong)s.ComboButton, 4);
    }
}
