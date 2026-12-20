using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Generative emitter for the StatsComponent content block inside the ch19 972-983 component
/// chunk (P6-c increment 1). r90 rewrote this against the TRUE fast-array delta grammar:
/// IDA (client sub_33BF980 + sub_33CD100) + the r89 live client trace ("Read NumChanged: 7",
/// "New. ID: 2/4/6/8/10/12/15. New Element!") — see <see cref="BaseCharacterStatOps"/>.
///
/// GRAMMAR (r90):
/// block  = [bHasRepLayout=0][bIsActor=0][FGuid 128 = [objLo][objHi][serverId][randomizer]]
///          [bStablyNamed=1][SIP(payloadBits)]                       (155 bits at the captured size)
/// payload= [SerializeInt(handle, 24)][SIP(windowBits)][window] x {h3, h5, h6, h10}, NO terminator
/// window = [u32 A][u32 0][u32 0][u32 D][1b 0]                       (129-bit header; A/D advisory)
///          + ops x [u32 NetId][u64 Record][f32 Value]               (h10: 112-bit special element)
///
/// The r89 model (161-bit header + "trailer" + changed=2N+2) was a byte-pattern fiction: the r89
/// run proved the reader takes the 33 stray bits as op0's NetId (=2) and consumed our six stats
/// correctly — the client-side stat state simply never became visible because the h5/h6 float
/// scopes and the rest of the h3 op stream (the captured character's full stat set) were absent.
/// r90 emits the complete default-character op tables bit-exactly (57,706-bit block identical to
/// the capture on the wire; verified offline against the v80 capture before shipping).
/// </summary>
public static class StatsStreamEmitter
{
    /// <summary>Member ordinals in payload order (the capture's member order: 3, 5, 6, 10).</summary>
    public const uint OrdH3 = 3;
    public const uint OrdH5 = 5;
    public const uint OrdH6 = 6;
    public const uint OrdH10 = 10;

    /// <summary>Captured header bookkeeping (advisory; preserved for capture fidelity).</summary>
    public const uint H3HeaderA = 835, H3HeaderD = 670;
    public const uint H5HeaderA = 339, H5HeaderD = 192;
    public const uint H6HeaderA = 43, H6HeaderD = 22;

    private static void WriteFloatBits(Ue5BitWriter w, uint valueBits)
        => w.WriteBits(valueBits, 32);

    /// <summary>Render one 128-bit-op member window ([u32 A][u32 0][u32 0][u32 D][1b 0] + ops).
    /// Exposed for tests; production writes members directly.
    /// r143: the optional <paramref name="startingStats"/> substitutes the f32 value bits of the
    /// six PRIMARY stat record ids (World/StartingStatsKit.TryValueBits) — geometry, NetIds and
    /// every other op stay verbatim. null (or a fixture-valued kit) = the captured bits unchanged
    /// = byte-identical output (the 57,706-bit capture pin guards this).</summary>
    public static byte[] RenderStatWindow((uint Id, ulong Record, uint ValueBits)[] ops,
        uint headerA, uint headerD, out int bits, World.StartingStatsKit? startingStats = null)
    {
        Ue5BitWriter window = new(1024);
        WriteWindowHeader(window, headerA, headerD);
        foreach ((uint id, ulong record, uint valueBits) in ops)
        {
            uint bitsOut = valueBits;
            if (startingStats is { } kit && kit.TryValueBits(record, out uint swapBits))
            {
                bitsOut = swapBits;
            }
            window.WriteUInt32(id);
            window.WriteUInt64(record);
            WriteFloatBits(window, bitsOut);
        }
        bits = window.BitPosition;
        return window.RawBytes[..((bits + 7) / 8)].ToArray();
    }

    private static void WriteWindowHeader(Ue5BitWriter w, uint headerA, uint headerD)
    {
        w.WriteUInt32(headerA);
        w.WriteUInt32(0);                       // B — zero in every captured member
        w.WriteUInt32(0);                       // C — rep-id table size (0 = pure adds)
        w.WriteUInt32(headerD);                 // D — op-count bookkeeping (advisory)
        w.WriteBit(0);                          // delta-kind bit (0 in every captured member)
    }

    /// <summary>Write one member's framed window: [SerializeInt(handle, 24)][SIP(bits)][window].</summary>
    private static void WriteMember(Ue5BitWriter w, uint handle, uint headerA, uint headerD,
        (uint Id, ulong Record, uint ValueBits)[] ops, World.StartingStatsKit? startingStats)
    {
        byte[] window = RenderStatWindow(ops, headerA, headerD, out int windowBits, startingStats);
        w.WriteSerializeInt(handle, BaseCharacterStatOps.OrdinalBound);
        w.WriteSip((ulong)windowBits);
        for (int i = 0; i < windowBits; i++)
        {
            w.WriteBit((window[i >> 3] >> (i & 7)) & 1);
        }
    }

    /// <summary>Write the complete Stats block property-stream payload: h3 + h5 + h6 + h10
    /// (the full default-character op tables — the r89 sparse h3-only form was live-proven
    /// insufficient: the client parsed it cleanly but the stat state never became visible).
    /// r143: optional per-archetype starting-stat kit (only the H3 head's six primary-stat f32s
    /// are record-keyed substitution points; null = the captured fixture bits).</summary>
    public static void WriteStatsPayload(Ue5BitWriter w, World.StartingStatsKit? startingStats = null)
    {
        WriteMember(w, OrdH3, H3HeaderA, H3HeaderD, BaseCharacterStatOps.H3, startingStats);
        WriteMember(w, OrdH5, H5HeaderA, H5HeaderD, BaseCharacterStatOps.H5, startingStats);
        WriteMember(w, OrdH6, H6HeaderA, H6HeaderD, BaseCharacterStatOps.H6, startingStats);

        // h10: 112-bit special element (NetId + Record + u16 tail) — no f32 value field.
        var (h10A, h10D, h10Id, h10Rec, h10Tail) = BaseCharacterStatOps.H10;
        Ue5BitWriter h10 = new(64);
        WriteWindowHeader(h10, h10A, h10D);
        h10.WriteUInt32(h10Id);
        h10.WriteUInt64(h10Rec);
        h10.WriteBits(h10Tail, 16);
        int h10Bits = h10.BitPosition;
        w.WriteSerializeInt(OrdH10, BaseCharacterStatOps.OrdinalBound);
        w.WriteSip((ulong)h10Bits);
        for (int i = 0; i < h10Bits; i++)
        {
            w.WriteBit((h10.RawBytes[i >> 3] >> (i & 7)) & 1);
        }
    }

    /// <summary>Write the complete StatsComponent content block (header + payload). The block
    /// guid = the session's MINTED StatsComponent id (the same value the verbatim path's
    /// ApplyGuidRemaps rewrites the captured triple to — stably-named, pre-registered by the
    /// 972 pInit exports). Total block size is constant: 57,706 bits (155 + 57,551) — the r143
    /// kit substitutes only 32-bit value fields, never geometry.</summary>
    public static void WriteStatsBlock(Ue5BitWriter w, ulong statsObjId, uint serverId, uint randomizer,
        World.StartingStatsKit? startingStats = null)
    {
        Ue5BitWriter payload = new(16384);
        WriteStatsPayload(payload, startingStats);

        w.WriteBit(0);                                   // bHasRepLayout = 0 -> property stream
        w.WriteBit(0);                                   // bIsActor = 0
        w.WriteUInt32((uint)(statsObjId & 0xFFFFFFFF));  // FGuid A = objLo
        w.WriteUInt32((uint)(statsObjId >> 32));         // FGuid B = objHi
        w.WriteUInt32(serverId);                         // FGuid C
        w.WriteUInt32(randomizer);                       // FGuid D
        w.WriteBit(1);                                   // bStablyNamed = 1 (pre-registered path)
        w.WriteSip((ulong)payload.BitPosition);
        for (int i = 0; i < payload.BitPosition; i++)
        {
            w.WriteBit((payload.RawBytes[i >> 3] >> (i & 7)) & 1);
        }
    }
}
