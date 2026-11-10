using Aoc.GameServer.World;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Generative emitter for the ULevelingComponent ("XPTracker") object-channel content block —
/// the window-B design-map delivery surface (plan G4, 2026-11-09 rounds 66-69).
///
/// GRAMMAR (all pinned by the v55 LIVE capture 2026-11-09, ClientLogs/
/// x64dbg_TraceExecLogger_v55_leveling_ordinal.txt, + the fixture walk in
/// PlayerConfigWindowWalkTests): the block is a DynamicSubObject ([0][0][raw-128 sub-guid]
/// [bStablyNamed=1][SIP(payloadBits)] — stably=1 because the object is pre-registered by the
/// pInit export section, no class/outer fields follow). Its payload is the SAME property-stream
/// grammar as <see cref="PostV3PropertyStream"/>: per entry [SerializeInt(handle, bound)]
/// [SIP(payloadBits)] [payload], NO terminator — the stream ends flush with the block payload.
///
/// ORDINALS: the client's RepLayout builder assigns the five Net *FastMap members of
/// ULevelingComponent handles 2..6 in SDK declaration order (v55: the builder node pointer
/// EQUALS the wire head pointer; exactly five properties built). A fresh character is a SPARSE
/// write — the genuine stream skipped SkillPoint(3)/ExperienceDebt(4) too, and per the r47
/// sparse-chain precedent only the properties with state are written at all.
///
/// FFMap DELTA HEADER (v55): [u32 AllocCount][u64 0][u32 NumChanged][1b][u32] then the
/// MapEntryWriter elements. The SkillTreePurchases constants below reproduce the named bard grant
/// (LevelingDesignMaps.BardFixtureState -> the capture's 25/0/12/0/1 + 2,448-bit chain flush at
/// 11199). The exact alloc/changed semantics for ARBITRARY tables remain open (see plan G4);
/// for the bard grant this is bit-exact — asserted against the capture by
/// LevelingComponentEmitterTests.BardGrant_ReproducesTheCaptureChainRegionBitExact.
/// </summary>
public static class LevelingComponentEmitter
{
    // ULevelingComponent field-space ordinals (v55 capture, SDK declaration order).
    public const uint OrdExperienceFastMap = 2;
    public const uint OrdSkillPointFastMap = 3;
    public const uint OrdExperienceDebtFastMap = 4;
    public const uint OrdLevelingCertificationsFastMap = 5;
    public const uint OrdSkillTreePurchasesFastMap = 6;

    /// <summary>SerializeInt bound for the component's ordinal stream. The capture admits any
    /// bound in {11,12,13} (each reproduces every observed width: 2->4b, 3->4b, 4->4b, 5->3b,
    /// 6->3b); 13 is used for emission.</summary>
    public const uint OrdinalBound = 13;

    // The named bard grant's SkillTreePurchases delta header (v55: 25/0/12/0/1 before the
    // 16-entry chain at window-B bit 8751, flush with the 8,051-bit payload end at 11199).
    public const uint SkillTreePurchasesAllocCount = 25;
    public const uint SkillTreePurchasesNumChanged = 12;
    public const uint SkillTreePurchasesTailField = 1;

    /// <summary>Write the SkillTreePurchasesFastMap (ord 6) property write: the delta header +
    /// the entry chain. The caller frames it with the block header + payload SIP.</summary>
    public static void WriteSkillTreePurchasesProperty(Ue5BitWriter w, IReadOnlyList<DesignMapEntry> chain)
    {
        byte[] mapBits = RenderSkillTreePurchasesMap(chain, out int mapBitsLen);

        w.WriteSerializeInt(OrdSkillTreePurchasesFastMap, OrdinalBound);
        w.WriteSip((ulong)mapBitsLen);
        for (int i = 0; i < mapBitsLen; i++)
        {
            w.WriteBit((mapBits[i >> 3] >> (i & 7)) & 1);
        }
    }

    /// <summary>Render the FFMap delta payload alone: [u32 alloc][u64 0][u32 changed][1b 0][u32 tail]
    /// + <see cref="MapEntryWriter.WriteChain"/>. Returns the packed bits and their count.</summary>
    public static byte[] RenderSkillTreePurchasesMap(IReadOnlyList<DesignMapEntry> chain, out int bits)
    {
        Ue5BitWriter map = new(4096);
        map.WriteUInt32(SkillTreePurchasesAllocCount);
        map.WriteUInt64(0);
        map.WriteUInt32(SkillTreePurchasesNumChanged);
        map.WriteBit(0);
        map.WriteUInt32(SkillTreePurchasesTailField);
        MapEntryWriter.WriteChain(map, chain);
        bits = map.BitPosition;
        return map.RawBytes[..((bits + 7) / 8)].ToArray();
    }

    /// <summary>Write the complete XPTracker DynamicSubObject content block carrying a SPARSE
    /// fresh-character stream (SkillTreePurchasesFastMap only — Experience/Certifications hold
    /// the live character's own XP history and are legitimately absent for a fresh grant).
    /// The sub-guid triple must be the session's OWN registration for the component instance
    /// (pInit export section first — the NoLoad/lazy registration law; never a captured value
    /// on the default path).</summary>
    public static void WriteXpTrackerBlock(Ue5BitWriter w, ulong subObjectId, uint serverId,
        uint randomizer, IReadOnlyList<DesignMapEntry> skillTreePurchases)
    {
        Ue5BitWriter stream = new(4096);
        WriteSkillTreePurchasesProperty(stream, skillTreePurchases);

        w.WriteBit(0);                                   // bHasRepLayout = 0 -> DynamicSubObject
        w.WriteBit(0);                                   // bIsActor = 0
        w.WriteUInt32((uint)(subObjectId & 0xFFFFFFFF)); // raw-128 guid (sub_42740F0 -> sub_141E960)
        w.WriteUInt32((uint)(subObjectId >> 32));
        w.WriteUInt32(serverId);
        w.WriteUInt32(randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1 -> no class/outer
        w.WriteSip((ulong)stream.BitPosition);
        for (int i = 0; i < stream.BitPosition; i++)
        {
            w.WriteBit((stream.RawBytes[i >> 3] >> (i & 7)) & 1);
        }
    }
}
