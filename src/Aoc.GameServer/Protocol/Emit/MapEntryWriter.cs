using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// The two ULevelingComponent design-FastMap entry groups (r53-D SDK pin: the maps are
/// <c>SkillPointFastMap</c> (uint16 values) and <c>SkillTreePurchasesFastMap</c>
/// (key-only/32-bit values), delivered inside the PC root block of the ch3 window B
/// (993-996)). The r53-G2.1 re-derivation (<c>Debugging/extract_map_prefixes_g2.py</c>)
/// walked the bard fixture as a CONTIGUOUS 16-entry chain — bit-contiguous window bits
/// <b>8751-11199</b>, flush with the host block's payload end (the G4 window-B walk 2026-11-08
/// corrected the 11231 claim: the host is the XPTracker/ULevelingComponent DynamicSubObject,
/// payload 3148..11199; the extra 32 bits were the next block's header misread as the final
/// entry's value — see <see cref="ReadChain"/>'s region-end law; the python tool's byte-joined
/// stream further reports +7 pad) — with each group's 73-bit prefix a per-group CONSTANT
/// (6x A + 10x B, zero variance).
/// Shared by the G2 ch77 generative emitter and the G4 window-B rebuild.
/// </summary>
public enum DesignMapGroup : byte
{
    /// <summary>Type A (fixture 01100101...): the entry carries a 16-bit value (skill rank).</summary>
    SkillRank16 = 0,

    /// <summary>Type B (fixture 00110111...): key-only, or a 32-bit value.</summary>
    SkillTreePurchase = 1,
}

/// <summary>
/// One design-map entry: <c>[guid 64 raw LSB-first][group][value tail 0/16/32 bits]</c>.
/// The key guids are design-data ids (the 0x5429E4xx family — <see
/// cref="MapEntryWriter.IsDesignIdFamily"/>); entry 0 of the bard chain is Quick Wit
/// (<c>0x5429E4BFDB512A84</c> — the exact id from its GetSkillPurchased dbc expression, r53).
/// A null value = the key-only form, legal for group B only (the fixture's 4 key-only
/// entries are all B; an A width-0 entry would be reader-ambiguous and is rejected).
/// </summary>
/// <param name="Guid">The design-data id key (raw 64-bit, NOT the bit-shifted scan form).</param>
/// <param name="Group">The type group — selects the 73-bit prefix constant and the tail width.</param>
/// <param name="Value">The value tail; null = key-only (group B only).</param>
public readonly record struct DesignMapEntry(ulong Guid, DesignMapGroup Group, uint? Value)
{
    /// <summary>Total wire bits: 64 key + 73 prefix + 0/16/32 tail (fixture widths 137/153/169).</summary>
    public readonly int BitCount => 64 + 73 + (Value is null ? 0 : Group == DesignMapGroup.SkillRank16 ? 16 : 32);
}

/// <summary>
/// The design-map entry grammar writer/reader (G2 step 1, 2026-11-08). The entry form and
/// the two 73-bit group-prefix constants are GRAMMAR (IDA/fixture-pinned encoding constants
/// per the grammar-vs-state boundary in archive/PLAN - Generative Emission Conversion.md);
/// the per-archetype entry VALUES (guids/ranks) are STATE and come from the caller's
/// semantic table — this class carries none.
/// </summary>
public static class MapEntryWriter
{
    /// <summary>The raw key width (LSB-first int64 design-data id, NOT shifted).</summary>
    public const int GuidBits = 64;

    /// <summary>The constant per-group prefix width: [TypeId low 64][1-bit flag = 1][8 zero bits].</summary>
    public const int PrefixBits = 73;

    // The two 73-bit constants, split low64 + high9 (the flag byte rides bit 64 only;
    // observed IDENTICAL 0x001 in both groups — G2.1 extraction, 16/16 entries).
    // G2.2 (2026-11-08): the low64 = the design-data TABLE type id, CONFIRMED from the
    // CacheDB inline reference form $#<typeId>:<objectId>$ (GetSkillPurchased guards):
    // A = 297887639323616934 (the Skill table), B = 4847957796014348780 (the SkillRank
    // table). The entry = FDesignDataObjectId{ObjectId, TypeId} + value tail; the [1][8
    // zero bits] = the FName tail (name = none on the wire, the client resolves by id).
    internal const ulong PrefixALow64 = 0x04224F3ACCDD26A6UL;
    internal const ulong PrefixBLow64 = 0x434767EE0D8559ECUL;
    internal const uint PrefixHigh9 = 0x001;

    public static ulong PrefixLow64(DesignMapGroup group) => group switch
    {
        DesignMapGroup.SkillRank16 => PrefixALow64,
        DesignMapGroup.SkillTreePurchase => PrefixBLow64,
        _ => throw new ArgumentOutOfRangeException(nameof(group)),
    };

    /// <summary>Write one entry: [guid 64][prefix low64][prefix high9][tail per group/value].</summary>
    public static void WriteEntry(Ue5BitWriter w, in DesignMapEntry e)
    {
        if (e.Group == DesignMapGroup.SkillRank16)
        {
            if (e.Value is null)
            {
                throw new InvalidOperationException("group A (skill rank) entries always carry the 16-bit value (fixture-observed; key-only would be reader-ambiguous).");
            }
            if (e.Value.Value > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(e), $"skill rank value {e.Value.Value} exceeds the 16-bit tail");
            }
        }

        w.WriteUInt64(e.Guid);
        w.WriteUInt64(PrefixLow64(e.Group));
        w.WriteBits(PrefixHigh9, PrefixBits - 64);
        if (e.Value is uint v)
        {
            w.WriteBits(v, e.Group == DesignMapGroup.SkillRank16 ? 16 : 32);
        }
    }

    /// <summary>Write a contiguous entry chain (no per-entry framing — the fixture chain
    /// abuts its 137/153/169-bit entries exactly; any head/count form is the CALLER's
    /// framing, still open per the G2 plan-doc framing blockers).</summary>
    public static void WriteChain(Ue5BitWriter w, IReadOnlyList<DesignMapEntry> chain)
    {
        foreach (DesignMapEntry e in chain) { WriteEntry(w, e); }
    }

    /// <summary>Total bits of <see cref="WriteChain"/>.</summary>
    public static int ChainBits(IReadOnlyList<DesignMapEntry> chain)
    {
        int bits = 0;
        foreach (DesignMapEntry e in chain) { bits += e.BitCount; }
        return bits;
    }

    /// <summary>Design-data id family test: the 0x5429E4xx/0x5429E5xx/... top (r53-E). The
    /// reader uses it to disambiguate the key-only B entry (next guid follows immediately)
    /// from the 32-bit-value one (the next guid starts 32 bits later).</summary>
    public static bool IsDesignIdFamily(ulong guid) => (guid >> 48) is 0x5429 or 0x542A;

    /// <summary>The 73-bit prefix at <paramref name="bitPos"/> as (low64, high9).</summary>
    public static (ulong Low64, uint High9) ReadPrefix(byte[] content, int bitPos)
    {
        var lo = new Ue5BitReader(content) { Position = bitPos };
        ulong low = lo.ReadUInt64();
        uint high = (uint)lo.ReadBits(PrefixBits - 64);
        return (low, high);
    }

    /// <summary>Match the prefix at <paramref name="bitPos"/> to a group (null = no group
    /// constant there — a chain boundary or foreign record).</summary>
    public static DesignMapGroup? MatchGroup(byte[] content, int bitPos)
    {
        if (bitPos + PrefixBits > content.Length * 8) { return null; }
        (ulong low, uint high) = ReadPrefix(content, bitPos);
        if (high != PrefixHigh9) { return null; }
        return low switch
        {
            PrefixALow64 => DesignMapGroup.SkillRank16,
            PrefixBLow64 => DesignMapGroup.SkillTreePurchase,
            _ => null,
        };
    }

    /// <summary>
    /// Walk a contiguous entry chain over <paramref name="content"/> from
    /// <paramref name="startBit"/> up to <paramref name="endBit"/> (content-length clamped) —
    /// <paramref name="endBit"/> MUST be the map region's true end (the host block's payload
    /// end; for the bard window B that is 11199, G4 geometry 2026-11-08). Stops at the first
    /// position whose 73-bit follower matches neither group prefix, or whose key is outside
    /// the design-id family. B width disambiguation: key-only iff the +137 lookahead is a
    /// family guid OR the 169-bit window would cross <paramref name="endBit"/> (the
    /// REGION-END LAW, G4: without it a trailing key-only entry swallows 32 bits of the
    /// following block header and fabricates a value — the exact artifact that made entry 16
    /// of the bard chain read as 41366136 = 10341534 &lt;&lt; 2, the QuestConsumer block's type
    /// bits + guid low30).
    /// </summary>
    public static List<DesignMapEntry> ReadChain(byte[] content, int startBit, int endBit)
    {
        var entries = new List<DesignMapEntry>();
        var r = new Ue5BitReader(content);
        int p = startBit;
        int stop = Math.Min(endBit, content.Length * 8);
        while (p + GuidBits + PrefixBits <= stop)
        {
            r.Position = p;
            ulong guid = r.ReadUInt64();
            if (!IsDesignIdFamily(guid)) { break; }
            DesignMapGroup? group = MatchGroup(content, p + GuidBits);
            if (group is null) { break; }
            if (group == DesignMapGroup.SkillRank16)
            {
                r.Position = p + GuidBits + PrefixBits;
                entries.Add(new DesignMapEntry(guid, group.Value, (uint)r.ReadUInt16()));
                p += 153;
            }
            else if ((p + GuidBits + PrefixBits + 64 <= stop &&
                      IsDesignIdFamily(LookupGuidAt(content, p + GuidBits + PrefixBits))) ||
                     p + 169 > stop)
            {
                entries.Add(new DesignMapEntry(guid, group.Value, null));
                p += 137;
            }
            else
            {
                r.Position = p + GuidBits + PrefixBits;
                entries.Add(new DesignMapEntry(guid, group.Value, r.ReadUInt32()));
                p += 169;
            }
        }
        return entries;
    }

    private static ulong LookupGuidAt(byte[] content, int bitPos)
    {
        var r = new Ue5BitReader(content) { Position = bitPos };
        return r.ReadUInt64();
    }
}
