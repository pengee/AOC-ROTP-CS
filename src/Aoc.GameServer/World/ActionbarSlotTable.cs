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
// The rows below are the BARD STARTING BAR as server-side design data (the same
// standing as World/LevelingDesignMaps.cs): semantically decoded from the capture
// oracle, transcribed as data, written generatively. e0 = the Quick Wit grant
// (design family 0x5429E586..., rank id low bits 0x02DA0005 - the same skill the
// r49 milestone casts); e1-e4 = bank-4 quick-slots with non-design ids (display
// payloads; the client stores them verbatim - their id semantics are an open item,
// they resolve no NetGUID and gate no subsystem).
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

    public static IReadOnlyList<ActionbarSlotRuntimeData> DefaultBardBar { get; } =
    [
        // e0: bank 0 slot 0 - Quick Wit (AbilityId 0x5429E58601CD0000, SkillRankId
        // 0x5429E58602DA0005; use=2 = the design-ability form).
        new(0, 0, 2, 0, 0x5429E58601CD0000UL, 0x5429E58602DA0005UL, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        // e1-e4: bank 4 quick-slots (use=1 / use=7 forms; ids ride verbatim - no NetGUID).
        new(4, 1, 1, 0, 0x0000621F69885678UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        new(4, 2, 1, 0, 0x5429E658A60B0054UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        new(4, 4, 1, 0, 0x0000618D1B8C5678UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        new(4, 3, 7, 0, 0x0000618D1B8C5678UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
    ];

    public static int DefaultValueBits => ValueBitsFor(DefaultBardBar.Count);   // 2493

    /// <summary>Writes the RPC value region exactly as the client reads it (r101b law):
    /// [has=1][u16 Num][rows x 495][ReturnValue=0].</summary>
    public static void WriteValue(Ue5BitWriter w, IReadOnlyList<ActionbarSlotRuntimeData>? slots = null)
    {
        slots ??= DefaultBardBar;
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
