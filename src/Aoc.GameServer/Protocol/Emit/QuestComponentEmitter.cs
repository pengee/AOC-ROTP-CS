using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Generative emitter for the QuestConsumerComponent object-channel block — the quest/objective
/// surface that rides BOTH ch3 config windows (plan G4, 2026-11-09 round 71).
///
/// GRAMMAR (fixture walk PlayerConfigWindowWalkTests + v55 capture): the same
/// DynamicSubObject header as <see cref="LevelingComponentEmitter"/> — [0][0][raw-128 sub-guid]
/// [bStablyNamed=1][SIP(payloadBits)] — the instance pre-registered by the window's own pInit
/// export section (path 'QuestConsumerComponent' + class network checksum 11800912, verified
/// against the client's own log line "QuestConsumerComponent has network checksum 11800912").
///
/// SPARSE FRESH-CHARACTER WRITE (payload 0): the captured component wrote, per v55, property-
/// stream entries window A = [h2:5643][h3:11905][h4:6753] and window B = [h3:11905]. h3 is the
/// ObjectiveMarkerItem fast array — the client's own r70 log names it
/// ("FastArrayDeltaSerialize for ObjectiveMarkerItem") — header
/// [u32 alloc=129][u32 num=64][u32 changed=64][1b=0][u32=1] + 11,744 bits of VARIABLE-width
/// elements (183.5b average — the 64 markers the captured character carried, structs embedding
/// ObjectiveIndicatorCluster: QuestLocationId Int64 + MapMarkerOverride OptionalProperty, per
/// the client's AddPropertyCmd fallback lines). h2/h4 (NarrativeQuestInstance-family arrays)
/// carry the captured character's quest state. A fresh character has ZERO quests and ZERO
/// objective markers: per the r47 sparse-chain law only properties WITH state are written, and
/// the r70 live proof already showed the client tolerates ordinal skips inside these very
/// streams (the XPTracker sparse ord-6 write applied clean). So the emission is the registration
/// block with an EMPTY payload: the component instantiates (the CreateReplicator path runs) and
/// keeps its CDO-default empty state — the honest server-side truth, no fabricated markers.
///
/// The sub-guid triple must be OUR OWN registration for the component instance (the generative
/// pInit export section — PlayerConfigEmitter.ReplaceWindowsWithGenerativeBlock); never a
/// captured value on the default path.
/// </summary>
public static class QuestComponentEmitter
{
    /// <summary>Write the QuestConsumerComponent DynamicSubObject block as the sparse fresh-
    /// character write (no property entries — payload 0, total 139 bits = 2 + 128 + 1 + SIP(0)).</summary>
    public static void WriteQuestConsumerBlock(Ue5BitWriter w, ulong subObjectId, uint serverId, uint randomizer)
    {
        w.WriteBit(0);                                   // bHasRepLayout = 0 -> DynamicSubObject
        w.WriteBit(0);                                   // bIsActor = 0
        w.WriteUInt32((uint)(subObjectId & 0xFFFFFFFF)); // raw-128 sub-guid
        w.WriteUInt32((uint)(subObjectId >> 32));
        w.WriteUInt32(serverId);
        w.WriteUInt32(randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1 (pre-registered by pInit exports)
        w.WriteSip(0);                                   // fresh character: no quest state to write
    }

    /// <summary>Write the FTUE Component block HEADER (StablyNamedSubObject [1][0] — the window-A
    /// captured form, header 147 bits), with our minted sub-guid. The payload stays whatever the
    /// caller appends (r71: the captured 329b FTUE state remains a listed spliced region — its
    /// content has no component-guid references, scan-verified).</summary>
    public static void WriteFtueComponentHeader(Ue5BitWriter w, ulong subObjectId, uint serverId,
        uint randomizer, int payloadBits)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1
        w.WriteBit(0);                                   // bIsActor = 0 -> StablyNamedSubObject
        w.WriteUInt32((uint)(subObjectId & 0xFFFFFFFF)); // raw-128 sub-guid
        w.WriteUInt32((uint)(subObjectId >> 32));
        w.WriteUInt32(serverId);
        w.WriteUInt32(randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1
        w.WriteSip((ulong)payloadBits);
    }
}
