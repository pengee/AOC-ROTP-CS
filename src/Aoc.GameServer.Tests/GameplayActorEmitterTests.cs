// r111 GAMEPLAY REPLY G2-2 TESTS: the GENERATIVE ch77 design-actor window
// (src/Aoc.GameServer/Protocol/Emit/GameplayActorEmitter.cs). The r70 arbitration pattern:
// walk the emitted stream EXACTLY with the production client-side readers (PacketParser header,
// PartialReassembler export stripper, SpawnHeaderReader SNA, ContentBlockReader blocks) so one
// offline run resolves the framing before the user's live A/B. Gate (r120): the sequencer
// route is behind AOC_CH77_GENERATIVE (DEFAULT ON since G2-4 CLOSED; =0 restores baseline) -
// untouched baseline streams are covered by the existing window tests; here we pin the GATE-ON artifact.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class GameplayActorEmitterTests
{
    private const uint Srv = 60;
    private const ushort BaseSeq = 1;

    private static (List<byte[]> Bunches, PlayerNetGuidBlock Block) BuildWindow()
    {
        var alloc = new NetGuidAllocator();
        PlayerNetGuidBlock block = alloc.AllocatePlayerBlock("p1");
        SpawnProfile profile = new();
        return (GameplayActorEmitter.Build(block, BaseSeq, Srv, profile), block);
    }

    private static ParsedBunch ParseHeader(byte[] bunch)
    {
        Ue5BitReader r = new(bunch, bunch.Length * 8);
        ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(b);
        Assert.Equal(r.Position, b.DataStartBit);
        return b!;
    }

    [Fact]
    public void Window_Is_The_Two_Bunch_R58b_v4_Pair_On_Channel_77()
    {
        (List<byte[]> bunches, _) = BuildWindow();
        Assert.Equal(2, bunches.Count);

        ParsedBunch init = ParseHeader(bunches[0]);
        Assert.Equal(77u, init.Channel);
        Assert.True(init.IsReliable);
        Assert.True(init.IsControl);          // control+open rides the initial (r58b v4)
        Assert.True(init.IsOpen);
        Assert.True(init.IsPartial);
        Assert.True(init.PartialInitial);
        Assert.False(init.PartialFinal);
        Assert.True(init.HasPackageMapExports);
        Assert.Equal((uint)BaseSeq, init.CheckSequence);

        ParsedBunch closer = ParseHeader(bunches[1]);
        Assert.Equal(77u, closer.Channel);
        Assert.True(closer.IsReliable);
        Assert.False(closer.IsControl);
        Assert.True(closer.IsPartial);
        Assert.False(closer.PartialInitial);
        Assert.True(closer.PartialFinal);
        Assert.False(closer.HasPackageMapExports);
        Assert.Equal((uint)(BaseSeq + 1), closer.CheckSequence);

        // THE 7616-BIT FRAGMENT CAP (S->C law): neither bunch's content may exceed it.
        Assert.True(init.BunchDataBits <= 7616, $"INIT content {init.BunchDataBits} b");
        Assert.True(closer.BunchDataBits <= 7616, $"CLOSER content {closer.BunchDataBits} b");
    }

    [Fact]
    public void Init_Content_Is_The_Complete_Export_Section_Of_Our_Six_Minted_Components()
    {
        (List<byte[]> bunches, PlayerNetGuidBlock block) = BuildWindow();
        byte[] buf = bunches[0];
        ParsedBunch init = ParseHeader(buf);

        var seen = new List<(ulong Obj, string? Path)>();
        int consumed = PartialReassembler.StripExportSection(
            buf, init.DataStartBit, buf.Length * 8,
            (_, g) => seen.Add((g.ObjectId, g.Path)), 77);

        // consumed is measured from startBit: the section = the ENTIRE bunch content (the
        // genuine initial was exactly this - law test 1).
        Assert.Equal((int)init.BunchDataBits, consumed);
        var withPath = seen.Where(x => x.Path is not null)
                           .GroupBy(x => x.Obj)
                           .Select(g => (Obj: g.Key, Path: g.Last().Path)).ToList();
        // r111e: the six minted components ONLY (genuine order). The r111c/d CLASS-REGISTRATION
        // trio is GONE (the BaseCharacter archetype it existed for crashed the client at r111d;
        // the archetype reverted to the pawn CDO, which needs no new registration).
        Assert.Equal(6, withPath.Count);
        Assert.Equal(GameplayActorRegistry.ComponentNames, withPath.Select(x => x.Path!).ToArray());
        Assert.Equal(
            Enumerable.Range(0, 6).Select(i => GameplayActorRegistry.ComponentGuid(block, i, Srv).ObjectId),
            withPath.Select(x => x.Obj));
        // our OWN session family - never the genuine 60|0x6EE87EE4 ids (dead-replay law)
        Assert.All(seen, x => Assert.NotEqual(586UL, x.Obj));
    }

    [Fact]
    public void Closer_Content_Is_Sna_Plus_A1_Plus_Six_Component_Blocks_Ending_At_The_Bunch_End()
    {
        (List<byte[]> bunches, PlayerNetGuidBlock block) = BuildWindow();
        byte[] buf = bunches[1];
        ParsedBunch closer = ParseHeader(buf);
        int contentEnd = closer.DataStartBit + (int)closer.BunchDataBits;

        Ue5BitReader r = new(buf, buf.Length * 8);
        r.SetBunchEnd(contentEnd);
        r.Position = closer.DataStartBit;

        // ── the SNA: actor = our mint, archetype = pawn CDO, level = Verra PersistentLevel ──
        SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
        Assert.Equal(block.GameplayActor, sna.Actor.ObjectId);
        Assert.Equal(Srv, sna.Actor.ServerId);
        Assert.Equal(SpawnEmitters.RandomHash(block.GameplayActor), sna.Actor.Randomizer);
        // r111e: archetype reverted to the pawn CDO (the r111d raw-C++ BaseCharacter flip AV'd the
        // client mid-construction - the ONLY archetype live-proven to CONSTRUCT is the pawn CDO).
        Assert.Equal(SpawnEmitters.PawnArchetypeObj, sna.Archetype.ObjectId);
        Assert.Equal(0u, sna.Archetype.ServerId);
        Assert.Equal(0u, sna.Archetype.Randomizer);
        Assert.Equal(SpawnEmitters.PcLevelObj, sna.Level.ObjectId);
        // r111e ghost geometry = the r111c PROVEN state: 2 km altitude + normal (1,1,1) scale
        Assert.True(sna.Transform.Location.Has);
        Assert.Equal(new SpawnProfile().SpawnZ + GameplayActorRegistry.GhostAltitudeOffset,
                     sna.Transform.Location.Z, 3);
        Assert.True(sna.Transform.Scale.Has);
        Assert.Equal(1.0, sna.Transform.Scale.X, 3);
        Assert.Equal(1.0, sna.Transform.Scale.Y, 3);
        Assert.Equal(1.0, sna.Transform.Scale.Z, 3);

        // ── the block stream: A1 root + the six components, walking EXACT to the bunch end ──
        var blocks = new List<ContentBlockReader.ContentBlock>();
        while (r.Position < contentEnd)
        {
            // forceUnconditionalGuid = the client's REAL SerializeObject (raw 128, sub_141E960) —
            // the same reader model the ch3/ch77 fixture walks use (default SIP-peek is oracle-only).
            ContentBlockReader.ContentBlock? b = ContentBlockReader.ReadBlock(ref r, capturePayload: false,
                forceUnconditionalGuid: true);
            Assert.True(b.HasValue, $"block reader stopped at {r.Position} (overflow={r.Overflowed})");
            blocks.Add(b!.Value);
            Assert.False(b!.Value.HardOverflow);
            Assert.True(blocks.Count < 16);   // safety
        }
        Assert.Equal(contentEnd, r.Position);              // EXACT consumption, no stragglers
        Assert.Equal(7, blocks.Count);                     // A1 + 6

        // components 2..7 carry our six minted component guids IN THE GENUINE ORDER, each fully
        // inside the bunch; the six component payloads are SIP(0) (G2-2 = identity only; the
        // 9-bit A1 payload is the actor-root, blocks[0]).
        var components = blocks.Skip(1).ToList();
        Assert.Equal(
            Enumerable.Range(0, 6).Select(i => GameplayActorRegistry.ComponentGuid(block, i, Srv).ObjectId),
            components.Select(b => b.SubGuid.ObjectId).ToList());
        Assert.All(blocks, b => Assert.True(b.StartBit + b.ConsumedBits <= contentEnd));
        Assert.All(components, b => Assert.Equal(0, b.PayloadBits));
    }
}
