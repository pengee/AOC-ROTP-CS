// G2-3 r111f (2026-11-29): the GENERATIVE per-cast stat-effect pulse on the OPEN ch77 window —
// docs/archive/PLAN - Gameplay Reply ch77.md, content model (b) second half. One PLAIN reliable
// bunch per detected ServerTriggerAbility carrying a single content block that re-targets the
// session's OWN StatsComponent (the GameplayActorRegistry mint, already created by the r111
// closer) with one h6 float-stat delta window.
//
// THE 602 DELTA LAW (Q2 CLOSED 2026-11-29, fixture Ch77ReplyProbe.Final walk, pinned by
// Ch77GameplayReplyLawTests.Payload_of_the_602_block_is_the_r90_property_stream_to_the_block_end):
//   block   = [bHasRepLayout 0][bIsActor 0][raw-128 StatsComponent guid][bStablyNamed 1]
//             [SIP(payloadBits)][payload]                      (fixture @3095..3242)
//   payload = [SerializeInt(handle, 24)][SIP(windowBits)][window] x entries, NO terminator
//             (fixture: handle 6 -> window 3263..4544, handle 10 -> window 4564..4805 = flush
//             with the block end; the SAME property-stream grammar StatsStreamEmitter ships on
//             the ch19 pawn channel — BaseCharacterStatOps r90).
//   window  = [1b =1][u32 AllocCount][u32 0][u32 0][u32 NumChanged]
//             + NumChanged x [u32 key][u64 design-record][f32 value]    (h10 form: u16 tail)
//   The leading 1b is r90's "trailing delta-kind bit" seen at the CORRECT end: the fixture
//   dword alignment (alloc@3264, ops@3392, 1+32x4 header = 129) forces it FIRST. Both readings
//   produce the identical 129-bit header length, so the shipped ch19 wire (byte-identical to its
//   capture) is untouched — this only fixes WHERE the bit sits when building fresh windows.
//   The client reader (sub_5C59110 family, IntrepidRepKeyComponent wrapper) reads the four u32s
//   against GetMaxNumberOfAllowedChangesPerUpdate cvar bounds; the ops loop consumes to the
//   SIP-bounded window end (window-exhaustion, r90).
//
// THE PULSE (the semantics recommendation, first cut): the genuine closer's own spell pair —
// APPLY +1.0f at record 0x5429E7C0562F018E (key 24) then REMOVE -1.0f at record
// 0x5429E594439B0079 (key 25) — emitted per detected cast. Net-zero state, zero fabricated
// durations or cooldown authority: exactly the genuine window's observable apply/remove pair,
// indistinguishable from the fixture form. The pair rides ONE window in the genuine order.
//
// ZERO captured bits: every byte is written from these constants + the minted guid; the fixture
// is the reader-side oracle only (G5 law). The bunch form is the r110-live-proven plain-reliable
// shape (PawnPostInitDeltaEmitter.BuildPlainFragment grammar).

using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Builds the per-cast ch77 stat-effect pulse bunch (G2-3). The caller owns sequencing
/// (<c>NextReliableChSeq(Channel)</c>) and must only fire after the r111 window opened the
/// channel (the StatsComponent mint must already be client-registered — the closer created it).
/// </summary>
public static class GameplayStatDeltaEmitter
{
    /// <summary>The gameplay-state channel — the same open window as <see cref="GameplayActorEmitter"/>.</summary>
    public const uint Channel = GameplayActorEmitter.Channel;

    /// <summary>The h6 float-stat member handle (fixture SI bit string 01100 = 6 under bound 24;
    /// the member whose op records carry the design-id family + the spell pair, r53-E/r90).</summary>
    public const uint StatsHandle = 6;

    /// <summary>SerializeInt bound of the StatsComponent flattened field space (r90, v80 LIST nodes).</summary>
    public const uint OrdinalBound = BaseCharacterStatOps.OrdinalBound; // 24

    /// <summary>The genuine closer window's h6 alloc bookkeeping (advisory to the client; the
    /// fixture value preserved so our fresh windows carry a proven-plausible capacity).</summary>
    public const uint WindowAllocCount = 25;

    // THE SPELL APPLY/REMOVE PAIR — the genuine ch77 closer h6 window's last two ops (law-tested
    // anchors in Ch77GameplayReplyLawTests). +1.0f applies the effect, -1.0f removes it.
    public const uint EffectApplyKey = 24;
    public const ulong EffectApplyRecord = 0x5429E7C0562F018EUL;
    public const uint EffectApplyValueBits = 0x3F800000;   // +1.0f
    public const uint EffectRemoveKey = 25;
    public const ulong EffectRemoveRecord = 0x5429E594439B0079UL;
    public const uint EffectRemoveValueBits = 0xBF800000;  // -1.0f

    /// <summary>The one op pair of the per-cast pulse, in the genuine order.</summary>
    public static readonly (uint Key, ulong Record, uint ValueBits)[] CastPulseOps =
    [
        (EffectApplyKey, EffectApplyRecord, EffectApplyValueBits),
        (EffectRemoveKey, EffectRemoveRecord, EffectRemoveValueBits),
    ];

    /// <summary>Build the complete pulse bunch: plain reliable header on the open ch77 + the one
    /// StatsComponent delta block. NEVER re-sequence after build (baked-seq law).</summary>
    public static byte[] BuildCastPulseBunch(ulong statsObjectId, uint serverId, uint randomizer, ushort chSeq)
    {
        Ue5BitWriter content = new(128);
        WriteStatsDeltaBlock(content, statsObjectId, serverId, randomizer, CastPulseOps);
        byte[] bunch = BuildBunch(chSeq, content.ToArray(), content.BitPosition);
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch77GameplayActor,
            content.BitPosition + 49);   // + the header (the r111 window header = 49-51 bits)
        return bunch;
    }

    /// <summary>Write the StatsComponent delta content block (fixture form: dynamic [0][0] +
    /// raw-128 guid + stably-named + SIP'd property-stream payload).</summary>
    public static void WriteStatsDeltaBlock(Ue5BitWriter w, ulong statsObjectId, uint serverId,
        uint randomizer, IReadOnlyList<(uint Key, ulong Record, uint ValueBits)> ops)
    {
        Ue5BitWriter payload = new(256);
        WriteStatsDeltaPayload(payload, ops);

        w.WriteBit(0);                       // bHasRepLayout = 0 -> property stream
        w.WriteBit(0);                       // bIsActor = 0
        w.WriteUInt32((uint)(statsObjectId & 0xFFFFFFFF));   // raw-128 guid (sub_141E960 form)
        w.WriteUInt32((uint)(statsObjectId >> 32));
        w.WriteUInt32(serverId);
        w.WriteUInt32(randomizer);
        w.WriteBit(1);                       // bStablyNamed = 1 (export-registered path, G2-2)
        w.WriteSip((ulong)payload.BitPosition);
        CopyBits(payload, w);
    }

    /// <summary>Write the payload stream (currently always ONE h6 entry; shaped like
    /// StatsStreamEmitter.WriteMember so extra members can join without a format change).</summary>
    public static void WriteStatsDeltaPayload(Ue5BitWriter w,
        IReadOnlyList<(uint Key, ulong Record, uint ValueBits)> ops)
    {
        Ue5BitWriter window = new(256);
        WriteWindow(window, ops);

        w.WriteSerializeInt(StatsHandle, OrdinalBound);
        w.WriteSip((ulong)window.BitPosition);
        CopyBits(window, w);
    }

    /// <summary>[1b 1][u32 alloc][u32 0][u32 0][u32 changed] + ops x [u32 key][u64 record][f32].</summary>
    public static void WriteWindow(Ue5BitWriter w,
        IReadOnlyList<(uint Key, ulong Record, uint ValueBits)> ops)
    {
        w.WriteBit(1);                                   // THE LEADING WINDOW BIT (G2-3 law above)
        w.WriteUInt32(WindowAllocCount);                 // A — alloc bookkeeping (advisory)
        w.WriteUInt32(0);                                // B — zero in every captured window
        w.WriteUInt32(0);                                // C — rep-id table size (0 = pure adds)
        w.WriteUInt32((uint)ops.Count);                  // D — NumChanged
        foreach ((uint key, ulong record, uint valueBits) in ops)
        {
            w.WriteUInt32(key);
            w.WriteUInt64(record);
            w.WriteBits(valueBits, 32);
        }
    }

    /// <summary>A PLAIN reliable bunch on the open ch77 window (the r110-live-proven
    /// PawnPostInitDeltaEmitter.BuildPlainFragment grammar, channel 77, EName[102] "Actor").</summary>
    private static byte[] BuildBunch(ushort chSeq, byte[] frag, int bits)
    {
        EmitContext context = new()
        {
            Channel = Channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsControl = false,
            BOpen = false,
            BClose = false,
            IsPartial = false,
            PartialInitial = false,
            PartialCustomExportsFinal = false,
            PartialFinal = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = false,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new((bits + 7) / 8 + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch77GameplayActor, writer.BitPosition);
        CopyBitsRaw(frag, bits, writer);
        return writer.ToArray();
    }

    private static void CopyBits(Ue5BitWriter src, Ue5BitWriter dst) => CopyBitsRaw(src.RawBytes, src.BitPosition, dst);

    private static void CopyBitsRaw(ReadOnlySpan<byte> src, int bits, Ue5BitWriter dst)
    {
        for (int i = 0; i < bits; i++)
        {
            dst.WriteBit((src[i >> 3] >> (i & 7)) & 1);
        }
    }
}
