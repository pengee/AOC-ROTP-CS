// r111 GAMEPLAY REPLY G2-1 (2026-11-29): the MINT TABLE for the ch77 design actor — the
// server-authoritative gameplay entity of the genuine's channel 77, and the identity foundation
// of the whole Gameplay Reply program (docs/archive/PLAN - Gameplay Reply ch77.md, content model
// (b) SIGNED OFF by the user 2026-11-29: identity window + per-cast stat deltas).
//
// THE GENUINE SHAPE (fixture = Tests/Oracle/Ch77ReplyProbe; every fact bit-pinned in
// src/Aoc.GameServer.Tests/Ch77GameplayReplyLawTests.cs): the ch77 initial bunch is the COMPLETE
// NetGUID export section — six stably-named components (AlignmentComponent / InteractInfo /
// BaseCharacterInfo / CombatInfo / AbilityComponent / StatsComponent) outer-chained to a design
// actor — all riding the GENUINE session family 60|0x6EE87EE4. Replaying that family was the
// r58-r63 dead-replay territory; per the mint law ([[guid-registration-sid-law]]) EVERY id here
// is OURS: fresh ObjectIds from the player's NetGUID block (slots +26..+38), our session
// ServerId, RandomHash(obj) randomizers.
//
// WHY A SEPARATE OBJECT SET FROM THE PAWN'S SAME-NAMED SUB-OBJECTS: one NetGUID resolves to one
// client object. The pawn's components (block slots +6..+16) belong to the pawn actor; the ch77
// actor is a SECOND, pawn-shaped authoritative entity whose StatsComponent is the target of the
// per-cast FastArray deltas (G2-3).
//
// THE ARCHETYPE SAGA (r111 -> r111e, PLAN section 2.5-2.8) - read before touching this constant:
//   r111  pawn CDO (Default__PlayerPawn_C) -> STABLE but VISIBLE: the design actor rendered as a
//         ghost pawn beside the avatar.
//   r111d raw C++ /Script/GameSystemsPlugin.BaseCharacter (echo-law-registered) -> class LOADED
//         fine, then the client ACCESS-VIOLATED mid-actor-construction (AV READ of garbage+0x1B8
//         at sub_269B8C0, SerializeNewActor END never logged): direct net-spawn of bare native
//         character classes is UNSUPPORTED by this client build - the genuine game only ever
//         spawns BP subclasses.
//   STABLY-NAMED BINDING LAW (r111e forensics): the six component blocks are bStablyNamed=1 -
//         they carry NO class and BIND TO THE OWNER CLASS'S CDO SUBOBJECTS by name. The owner
//         must therefore be BaseCharacter-derived (its CDO declares the six names) - a plain
//         /Script/Engine.Actor CANNOT host them without converting every block to the dynamic
//         class-carrying form (the r61 LevelingComponent form; a future increment if ever needed).
//   r111e (SHIPPED STATE) = pawn CDO + 2 km altitude (the r111c-verified-stable combination) +
//         ZERO WORLD SCALE on the SNA transform as the mesh-killer: a simulated proxy with scale
//         (0,0,0) renders nothing (degenerate render state; no physics, no CMC self-tick on a
//         proxy). The genuine archetype is IDENTIFIED (0x1CB486316E8BBB21 =
//         Default__Node_Villager_F_C, a population villager BP CDO) and deliberately NOT copied.
//
// THE CHECKSUM LAW (2026-10-10i, live-proven M6 -> r17 and every window since; PLAN §4 Q-CHECK):
// minted exports declare the checksum FLAG with VALUE ZERO — zero is the client's
// skip-validation sentinel. The r63 fatal came from NON-ZERO captured checksums; nothing here
// ever carries a non-zero value.

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.World;

/// <summary>
/// The ch77 design-actor identity table: mints the design actor + its six replicated components
/// from the player's <see cref="PlayerNetGuidBlock"/> and builds the INIT export section
/// (the live-proven <c>SpawnEmitters.BuildPawnExportEntries</c> leaf shape: component leaf flags
/// 0x07 hasPath|noLoad|hasChecksum, actor outer flags 0x06 noLoad|hasChecksum, checksum 0).
/// Same standing as <see cref="WorldStateRegistry"/> / <c>LevelingDesignMaps</c>: a constants +
/// record table consumed by the emitters, authored from the decoded genuine window — zero
/// captured bits.
/// </summary>
public static class GameplayActorRegistry
{
    /// <summary>
    /// The six component INSTANCE names in the genuine INIT export-section order
    /// (592/594/596/598/600/602 in the fixture — the ids we mint are ours, the ORDER is the law).
    /// </summary>
    public static readonly string[] ComponentNames =
    [
        "AlignmentComponent",
        "InteractInfo",
        "BaseCharacterInfo",
        "CombatInfo",
        "AbilityComponent",
        "StatsComponent",
    ];

    /// <summary>Index of StatsComponent in <see cref="ComponentNames"/> — the per-cast delta
    /// target of increment G2-3 (the 128-bit FastArray element law, PINNED @3264).</summary>
    public const int StatsComponentIndex = 5;

    /// <summary>
    /// THE ARCHETYPE (r111e): the pawn CDO (Default__PlayerPawn_C) in the static 0|0 class-constant
    /// form - the r59/r63-proven registration AND the only archetype live-proven to CONSTRUCT
    /// without crashing (the r111d BaseCharacter flip AV'd client-side mid-construction; see the
    /// header saga). The visibility problem it creates is solved geometrically instead of by class:
    /// <see cref="GhostAltitudeOffset"/> (r111c-verified "normal state") + ZERO SCALE on the SNA
    /// transform (r111e) - the proxy renders nothing and the six stably-named CDO subobjects still
    /// bind (STABLY-NAMED BINDING LAW: the component blocks carry no class; they bind to the owner
    /// class's CDO subobjects by name, so the owner MUST be BaseCharacter-derived).
    /// </summary>
    public static FIntrepidNetworkGUID ArchetypeGuid => new()
    {
        ObjectId = SpawnEmitters.PawnArchetypeObj,
        ServerId = 0,
        Randomizer = 0,
    };

    /// <summary>r111c-VERIFIED mitigation (user: "consistent with the expected 'normal' state"):
    /// the design actor spawns 2 km above the character's spawn point; with no movement stream on
    /// the channel the simulated proxy never moves (the r111 run proved it stands still). The
    /// r111d ground-return died on the client AV; do not lower the actor until the invisibility is
    /// PROVEN on the wire (scale-zero + altitude ships together for that reason - PLAN section 2.8).</summary>
    public const double GhostAltitudeOffset = 200_000;   // 2 km up, quantized 24-bit safe

    /// <summary>The design actor's minted ObjectId for this player (block slot +26).</summary>
    public static ulong DesignActorObjectId(PlayerNetGuidBlock block) => block.GameplayActor;

    /// <summary>The design actor's fully-formed GUID (RandomHash randomizer law, session ServerId).</summary>
    public static FIntrepidNetworkGUID DesignActorGuid(PlayerNetGuidBlock block, uint serverId)
        => MakeGuid(block.GameplayActor, serverId);

    /// <summary>The i-th component's fully-formed GUID (order = <see cref="ComponentNames"/>).</summary>
    public static FIntrepidNetworkGUID ComponentGuid(PlayerNetGuidBlock block, int index, uint serverId)
        => MakeGuid(ComponentSlot(block, index), serverId);

    /// <summary>Convenience for G2-3: the per-player StatsComponent identity of the design actor.</summary>
    public static FIntrepidNetworkGUID StatsComponentGuid(PlayerNetGuidBlock block, uint serverId)
        => ComponentGuid(block, StatsComponentIndex, serverId);

    /// <summary>
    /// The INIT export section: the six component leaves (instance-name paths, checksum flag set
    /// with value 0) each outer-chained to the pathless design-actor reference — the exact leaf
    /// shape of <c>BuildPawnExportEntries</c>, the live-proven generator for these same six names
    /// on the pawn spawn. The design actor itself is NOT exported here: like the pawn actor, it
    /// binds client-side at the SNA (whose archetype slot is <see cref="ArchetypeGuid"/>).
    /// </summary>
    public static List<ExportEntry> BuildInitExports(PlayerNetGuidBlock block, uint serverId)
    {
        FIntrepidNetworkGUID actor = DesignActorGuid(block, serverId);

        // The actor outer reference mirrors the capture's 0x06 flags (noLoad, hasChecksum; no
        // path) — the actor GUID binds client-side at the SNA before these resolve
        // (the SpawnEmitters.BuildPawnExportEntries actorRef law).
        ExportEntry actorRef = new() { Guid = actor, NoLoad = true, HasChecksum = true };

        List<ExportEntry> entries = new(ComponentNames.Length);
        for (int i = 0; i < ComponentNames.Length; i++)
        {
            entries.Add(new ExportEntry
            {
                Guid = ComponentGuid(block, i, serverId),
                HasPath = true,
                NoLoad = true,
                Path = ComponentNames[i],
                HasChecksum = true,
                Checksum = 0,   // the skip sentinel — NEVER nonzero for minted entries (2026-10-10i)
                Outer = actorRef,
            });
        }
        return entries;
    }

    private static ulong ComponentSlot(PlayerNetGuidBlock block, int index) => index switch
    {
        0 => block.GameplayAlignmentComponent,
        1 => block.GameplayInteractInfo,
        2 => block.GameplayBaseCharacterInfo,
        3 => block.GameplayCombatInfo,
        4 => block.GameplayAbilityComponent,
        5 => block.GameplayStatsComponent,
        _ => throw new ArgumentOutOfRangeException(nameof(index),
            $"design-actor component index must be 0..{ComponentNames.Length - 1}"),
    };

    private static FIntrepidNetworkGUID MakeGuid(ulong objectId, uint serverId) => new()
    {
        ObjectId = objectId,
        ServerId = serverId,
        Randomizer = SpawnEmitters.RandomHash(objectId),
    };
}
