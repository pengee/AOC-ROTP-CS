// r111 GAMEPLAY REPLY G2-1 TESTS: the ch77 design-actor MINT TABLE
// (src/Aoc.GameServer/World/GameplayActorRegistry.cs). Pins:
//   1. the slot discipline — the seven new ObjectIds live inside the player's 256-slot block,
//      are pairwise distinct, never collide with the live +0..+24 slots, and differ per player;
//   2. the mint law — every GUID rides OUR serverId with the RandomHash(obj) randomizer
//      (never the genuine 60|0x6EE87EE4 session family — the dead-replay root cause);
//   3. the checksum law — the flag is SET with VALUE ZERO on every entry (the client skip
//      sentinel; nonzero minted checksums = NetChecksumMismatch fatal, 2026-10-10i);
//   4. the export section ROUND-TRIPS through the production writer + the client-side reader
//      (PartialReassembler.StripExportSection): six components, genuine INSTANCE NAMES in the
//      genuine ORDER (592..602 fixture order), each outer-chained to the design actor.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class GameplayActorRegistryTests
{
    private const uint Srv = 60;   // the session ServerId (SpawnProfile default — legal for OURS)

    [Fact]
    public void Slots_Are_Distinct_Inside_The_Block_And_Never_Touch_The_Live_Range()
    {
        var alloc = new NetGuidAllocator();
        PlayerNetGuidBlock b = alloc.AllocatePlayerBlock("p1");

        ulong[] fresh =
        [
            b.GameplayActor, b.GameplayAlignmentComponent, b.GameplayInteractInfo,
            b.GameplayBaseCharacterInfo, b.GameplayCombatInfo, b.GameplayAbilityComponent,
            b.GameplayStatsComponent,
        ];
        ulong[] live =
        [
            b.Base, b.PlayerController, b.Pawn, b.PlayerState, b.AbilityComponent,
            b.StatsComponent, b.AlignmentComponent, b.CombatComponent, b.BaseCharacterInfo,
            b.InteractInfo, b.Appearance, b.BackpackComponent, b.EquipmentComponent,
            b.QuestStorageComponent,
        ];

        Assert.Equal(fresh.Length, fresh.Distinct().Count());          // pairwise distinct
        Assert.Empty(fresh.Intersect(live));                            // no collision with +0..+24
        foreach (ulong g in fresh)
        {
            Assert.InRange(g, b.Base, b.Base + NetGuidAllocator.KBlockSize - 1);   // inside the block
            Assert.Equal(0UL, g & 1);                                   // stride-2: bit0 clear
        }

        // per-player distinctness (two players must never mint the same design actor)
        PlayerNetGuidBlock b2 = alloc.AllocatePlayerBlock("p2");
        Assert.NotEqual(b.GameplayActor, b2.GameplayActor);
        Assert.NotEqual(b.GameplayStatsComponent, b2.GameplayStatsComponent);
    }

    [Fact]
    public void Mints_Ride_Our_ServerId_And_The_RandomHash_Randomizer_Law()
    {
        var alloc = new NetGuidAllocator();
        PlayerNetGuidBlock b = alloc.AllocatePlayerBlock("p1");

        FIntrepidNetworkGUID actor = GameplayActorRegistry.DesignActorGuid(b, Srv);
        Assert.Equal(b.GameplayActor, actor.ObjectId);
        Assert.Equal(Srv, actor.ServerId);
        Assert.Equal(SpawnEmitters.RandomHash(b.GameplayActor), actor.Randomizer);

        for (int i = 0; i < GameplayActorRegistry.ComponentNames.Length; i++)
        {
            FIntrepidNetworkGUID g = GameplayActorRegistry.ComponentGuid(b, i, Srv);
            Assert.Equal(SpawnEmitters.RandomHash(g.ObjectId), g.Randomizer);
            Assert.NotEqual(0x6EE87EE4u, g.Randomizer);   // the GENUINE session family is FORBIDDEN
        }

        // the StatsComponent convenience points at the sixth slot (the G2-3 delta target)
        Assert.Equal(b.GameplayStatsComponent,
                     GameplayActorRegistry.StatsComponentGuid(b, Srv).ObjectId);
        Assert.Equal("StatsComponent", GameplayActorRegistry.ComponentNames[GameplayActorRegistry.StatsComponentIndex]);
    }

    [Fact]
    public void Archetype_Is_The_Pawn_Cdo_In_The_Static_Class_Constant_Form()
    {
        // THE ARCHETYPE (r111e, reverted): the pawn CDO in the static 0|0 class-constant form. The
        // r111d flip to a raw-C++ /Script class (BaseCharacter, echo-law-registered) LOADED but the
        // client ACCESS-VIOLATED mid-actor-construction (the genuine only ever net-spawns BP
        // subclasses). The pawn CDO is the ONLY archetype live-proven to CONSTRUCT, and the owner
        // must be BaseCharacter-derived for the stably-named components to bind by name anyway
        // (STABLY-NAMED BINDING LAW). Ghost solved by geometry (2 km altitude), not by class.
        FIntrepidNetworkGUID arch = GameplayActorRegistry.ArchetypeGuid;
        Assert.Equal(SpawnEmitters.PawnArchetypeObj, arch.ObjectId);
        Assert.Equal(0u, arch.ServerId);
        Assert.Equal(0u, arch.Randomizer);
    }

    [Fact]
    public void InitExports_RoundTrip_Through_The_Writer_And_The_Client_Section_Reader()
    {
        var alloc = new NetGuidAllocator();
        PlayerNetGuidBlock b = alloc.AllocatePlayerBlock("p1");
        List<ExportEntry> entries = GameplayActorRegistry.BuildInitExports(b, Srv);

        // entry-level law checks before writing
        Assert.Equal(6, entries.Count);
        foreach (ExportEntry e in entries)
        {
            Assert.True(e.HasPath);
            Assert.True(e.NoLoad);
            Assert.True(e.HasChecksum);           // flag SET...
            Assert.Equal(0u, e.Checksum);         // ...VALUE ZERO (the skip sentinel)
            Assert.NotNull(e.Outer);
            Assert.Equal(b.GameplayActor, e.Outer!.Guid.ObjectId);
            Assert.False(e.Outer!.HasPath);       // actor outer is pathless (0x06 flags)
        }

        Ue5BitWriter w = new(1024);
        PackageMapExporter.WriteExportSection(w, entries.ToArray());
        byte[] bytes = w.ToArray();
        int bits = w.BitPosition;

        var seen = new List<(ulong Obj, string? Path)>();
        int consumed = PartialReassembler.StripExportSection(
            bytes, 0, bits, (_, g) => seen.Add((g.ObjectId, g.Path)), 77);
        Assert.Equal(bits, consumed);             // the reader consumes EXACTLY our section

        var withPath = seen.Where(x => x.Path is not null)
                           .GroupBy(x => x.Obj)
                           .Select(g => (Obj: g.Key, Path: g.Last().Path)).ToList();
        Assert.Equal(6, withPath.Count);

        // the genuine order + instance names (fixture 592..602): Alignment, InteractInfo,
        // BaseCharacterInfo, CombatInfo, Ability, Stats — OUR ids, the layout is the law.
        string[] names = withPath.Select(x => x.Path!).ToArray();
        Assert.Equal(GameplayActorRegistry.ComponentNames, names);
        Assert.Equal(
            GameplayActorRegistry.ComponentNames.Select((_, i) => GameplayActorRegistry.ComponentGuid(b, i, Srv).ObjectId),
            withPath.Select(x => x.Obj));
    }
}
