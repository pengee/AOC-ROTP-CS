// r111 GAMEPLAY REPLY G2-2 (2026-11-29): the GENERATIVE ch77 design-actor window — the identity
// half of content model (b) (docs/archive/PLAN - Gameplay Reply ch77.md, SIGNED OFF 2026-11-29).
// Opens channel 77 ("Actor", EName[102]) with OUR OWN design actor + its six replicated
// components, then a per-cast StatsComponent delta rides the open window (increment G2-3).
//
// ZERO captured bits: every byte is generated from GameplayActorRegistry mints + the live-proven
// block/writer grammar. The fixture (Tests/Oracle/Ch77ReplyProbe) supplied the STRUCTURE only —
// the r58-r63 replay of its bytes is DEAD (NetChecksumMismatch, PLAN §4) and nothing here reads it.
//
// THE WINDOW FORM (r58b v4, LIVE-PROVEN-COMPLETE at r63 — the window COMPLETED with these exact
// header flags; identical in shape to the ch19/ch14 open+final pairs already on the wire):
//   bunch 1  INIT   = reliable + IsControl + BOpen + partial-initial + PME; content = the export
//                     section ONLY (the genuine initial was exactly that — PINNED, law test 1).
//   bunch 2  CLOSER = reliable + partial-final; content = the SerializeNewActor header
//                     (actor/archetype/level raw-128 + spawn transform tail, the pawn's form) +
//                     the A1 actor-root empty changelist + the six component blocks.
//
// EVERY PIECE IS A LIVE-PROVEN FORM, re-composed:
//   export section       PackageMapExporter.WriteExportSection + the registry's six 0x07 leaves
//                        (the BuildPawnExportEntries shape, live on the pawn spawn)
//   SNA header           ActorBuilder.WriteSerializeNewActor + SpawnHeaderWriter full transform
//                        (the pawn's 296-bit shape; the archetype = the pawn CDO — the ONLY
//                        archetype live-proven to construct. r111d's raw-C++ BaseCharacter flip
//                        AV'd the client mid-construction; the meshless class carries no safe
//                        direct net-spawn (STABLY-NAMED BINDING LAW: owner must be BaseCharacter-
//                        derived). Ghost solved geometrically: 2 km altitude + ZERO SCALE (r111e))
//   A1 root block        [1][1][SIP 9][magic 0][SIP 0] — the v28-pinned 9-bit empty changelist
//                        (docs/wire/ReplicationGrammar.md §3.2b)
//   component blocks     5 x [1][0][guid][stably 1][SIP 0] + StatsComponent [0][0][guid][1][SIP 0]
//                        — the pawn channel's WriteBlocks roster verbatim in FORM (different ids)
// The genuine closer's ~3,000 bits between the SNA and the 602 delta (its property records,
// cooldowns, the 958 LevelingComponent) are SPARSE-OMITTED (r70 precedent): a fresh character
// has none of that state, and the client tolerates sparse content (r47/r70/r101).

using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Builds the two-bunch ch77 design-actor identity window (G2-2). The per-cast stat-effect
/// deltas (G2-3) ride the OPEN window as additional partial bunches — same emitter, next round.
/// </summary>
public static class GameplayActorEmitter
{
    /// <summary>The genuine gameplay-state channel (fixture: ch77, name EName[102] "Actor").</summary>
    public const uint Channel = 77;

    /// <summary>The A1 actor-root empty-changelist payload bits — the same 9-bit constant the
    /// pawn/PC actor-root blocks ship (PawnV3BlockGenerator.A1PayloadBits).</summary>
    public const int A1PayloadBits = 9;

    /// <summary>
    /// Build INIT + CLOSER as two bunches. Sequences come from the caller's session counter
    /// (<c>NextReliableChSeq(Channel)</c> per bunch — the WorldStreamingEmitter wiring form,
    /// satisfying the r46/r58 first-bunch base-seq law); <paramref name="baseSeq"/> documents
    /// the first one. NEVER re-sequence after build (baked-seq law).
    /// </summary>
    public static List<byte[]> Build(PlayerNetGuidBlock block, ushort baseSeq, uint serverId, SpawnProfile profile)
    {
        List<byte[]> bunches = new(2);

        // ── bunch 1: the open + export section (the genuine initial = exports, nothing else) ──
        // r111e: the six component leaves ONLY. (r111c/r111d appended a /Script class-registration
        // trio here; the ECHO-LAW findings are banked in PLAN section 2.7 but the registrations are
        // no longer load-bearing - the archetype reverted to the pawn CDO after the r111d client AV.)
        Ue5BitWriter initContent = new(1024);
        List<ExportEntry> initExports = GameplayActorRegistry.BuildInitExports(block, serverId);
        PackageMapExporter.WriteExportSection(initContent, initExports.ToArray());
        bunches.Add(BuildFragment(baseSeq, content: initContent.ToArray(), bits: initContent.BitPosition,
            initial: true, final: false, pme: true));
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch77GameplayActor, initContent.BitPosition);

        // ── bunch 2: partial-final — SNA + A1 + the six component creations ──
        Ue5BitWriter closerContent = new(2048);

        ActorRuntime runtime = new()
        {
            ActorNetGuid = GameplayActorRegistry.DesignActorObjectId(block),
            ActorServerId = serverId,
            ActorRandomizer = SpawnEmitters.RandomHash(block.GameplayActor),
            // r111e THE ARCHETYPE (reverted): the pawn CDO (Default__PlayerPawn_C), static 0|0 form
            // — the ONLY archetype live-proven to CONSTRUCT. The r111d flip to the raw C++
            // BaseCharacter (echo-law-registered) LOADED the class cleanly but the client then
            // ACCESS-VIOLATED mid-actor-construction (AV READ garbage+0x1B8 @ sub_269B8C0;
            // SerializeNewActor END never logged) — direct net-spawn of a bare native character
            // class is UNSUPPORTED (the genuine only spawns BP subclasses). Owner must be
            // BaseCharacter-derived anyway for the stably-named components to bind. Ghost solved
            // geometrically (altitude + ZERO SCALE), not by class. See PLAN section 2.8.
            ArchetypeNetGuid = SpawnEmitters.PawnArchetypeObj,
            ArchetypeServerId = 0,
            ArchetypeRandomizer = 0,
            LevelNetGuid = SpawnEmitters.PcLevelObj,
            // GHOST GEOMETRY (r111e = the r111c PROVEN state, restored): 2 km above the spawn point
            // (r111c was user-verified as "consistent with the expected normal state"; no movement
            // stream so the proxy stays put there) with the pawn's NORMAL scale. This is the exact
            // byte-shape that ran clean; r111d's changes (different class + ground coords) are what
            // crashed, so BOTH are reverted. ZERO WORLD SCALE was considered as a mesh-killer but is
            // DEFERRED (PLAN section 2.8): engine transform math can divide by scale, and shipping
            // an unverified geometry change risks another burned live-run for a purely cosmetic win
            // the 2 km altitude already delivers.
            Transform = new SpawnHeaderTransform(
                new OptionalVector3(true, profile.SpawnX, profile.SpawnY,
                    profile.SpawnZ + GameplayActorRegistry.GhostAltitudeOffset),
                new OptionalVector3(true, 0, profile.SpawnYawDegrees, 0),
                new OptionalVector3(true, 1.0, 1.0, 1.0),
                new OptionalVector3(false, 0, 0, 0)),
        };
        ActorBuilder.WriteSerializeNewActor(closerContent, runtime);

        // A1: the actor-root block with the empty change list (v28-pinned — NOT SIP(0), which is
        // the V3 terminator and would drop every later block).
        closerContent.WriteBit(1);
        closerContent.WriteBit(1);
        closerContent.WriteSip(A1PayloadBits);
        closerContent.WriteBit(0);   // PreInit magic = 0 (no 0xABADF00D dword)
        closerContent.WriteSip(0);   // firstDataNodeIdx = 0: empty-changelist terminator

        // The six component blocks in the genuine INIT export order. Five stably-named
        // ([1][0]...[stably 1][SIP 0]) + StatsComponent dynamic ([0][0]...[stably 1][SIP 0]) —
        // the pawn channel's exact roster form (PawnV3BlockGenerator.WriteBlocks); the G2-3
        // per-cast deltas will re-target the StatsComponent block payload / follow-on bunches.
        for (int i = 0; i < GameplayActorRegistry.ComponentNames.Length; i++)
        {
            FIntrepidNetworkGUID guid = GameplayActorRegistry.ComponentGuid(block, i, serverId);
            bool dynamicForm = i == GameplayActorRegistry.StatsComponentIndex;
            closerContent.WriteBit(dynamicForm ? 0 : 1);     // bHasRepLayout (pawn roster form)
            closerContent.WriteBit(0);                       // bIsActor = 0
            IntrepidNetGuid.Write(closerContent, guid);
            closerContent.WriteBit(1);                       // bStablyNamed = 1 (export-registered path)
            closerContent.WriteSip(0);                       // empty payload (identity only, G2-2)
        }

        bunches.Add(BuildFragment((ushort)((baseSeq + 1) & 0x3FF), closerContent.ToArray(),
            closerContent.BitPosition, initial: false, final: true, pme: false));
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch77GameplayActor, closerContent.BitPosition);

        return bunches;
    }

    /// <summary>One ch77 bunch: the r58b v4 header (control+open+partial-initial on the first,
    /// partial-final on the second; reliable, EName[102] "Actor", PME bit per bunch) + content.
    /// The AppendFragment form of AppearanceChainEmitter (which mirrors
    /// WorldStreamingEmitter.BuildCh14OpenBunch — the proven channel-open pair).</summary>
    private static byte[] BuildFragment(ushort chSeq, byte[] content, int bits,
        bool initial, bool final, bool pme)
    {
        EmitContext context = new()
        {
            Channel = Channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsControl = initial,
            BOpen = initial,
            BClose = false,
            IsPartial = true,
            PartialInitial = initial,
            PartialCustomExportsFinal = false,
            PartialFinal = final,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = pme,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new(content.Length + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch77GameplayActor, writer.BitPosition);
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        }
        return writer.ToArray();
    }
}
