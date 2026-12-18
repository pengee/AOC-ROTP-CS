// r122c (run-B mage postmortem, 2026-12-09): THE FRAGMENT-ROLE LAW regression.
// The mage profile grows the ch19 972-983 component window from the Bard anchor 82,444b
// (12 fragments = the captured topology's row count) to 92,989b = 13 fragments. The old
// role lookup indexed the 12-row table POSITIONALLY (win[s == last ? 11 : min(s, 11)]),
// which stamped PartialFinal on fragment 11 of 13: the client closed the partial chain at
// 87,985b (mid-Stats block -> ReadContentBlockPayload FAILED on StatsComponent, Channel 19)
// and the real final bunch arrived on a closed chain -> "Received corrupted packet data"
// (seq 15676/15679/15683) -> ConnectionLost. The law (PickFragmentRole): flags bind to the
// STREAM ENDS - head = PartialInitial + pme, middles = plain partial, last = PartialFinal -
// never to table positions. Bard (12/12) stays byte-identical: the existing swap/walk suite
// is the bit arbiter; the Bard case here locks the flag pattern at the chain level.
//
// The mage profile is built from the REAL shipped SeedData/abilities.json through the
// production seam (AbilityCatalogImport -> AbilityCatalog -> ArchetypeProfile.FromCatalog),
// so the geometry pins are the live host's own numbers (run B 2026-12-09:
// "class=Mage known=98 groups=98 blockBits=24583").
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public class MageComponentWindowRoleLawTests : IDisposable
{
    private readonly string _dbFile = Path.GetTempFileName();
    private readonly IEmulatorStore _store;

    public MageComponentWindowRoleLawTests()
    {
        _store = new CharacterStore($"Data Source={_dbFile}");
        _store.Initialize();
    }

    public void Dispose()
    {
        ArchetypeProfile.Current = ArchetypeProfile.Bard;   // never leak a swapped profile
        // The AbilityCatalog is an EAGER snapshot; SQLite opens with FILE_SHARE_DELETE, so the
        // temp db deletes fine while the handle lives (the ArchetypeProfileTests harness pattern).
        try { File.Delete(_dbFile); } catch (IOException) { /* temp file, best effort */ }
    }

    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("mage-role-law-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "MageRoleLaw" };
        return (block, profile);
    }

    private static ParsedBunch Header(byte[] bunch)
    {
        var r = new Aoc.Protocol.Wire.Ue5BitReader(bunch, bunch.Length * 8);
        ParsedBunch? p = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(p);
        return p!;
    }

    /// <summary>The shipped SeedData/abilities.json imported into the throwaway store - the
    /// production seam (the same loader the one-shot import-abilities command runs).</summary>
    private AbilityCatalog RealCatalog()
    {
        string? dir = AppContext.BaseDirectory;
        string artifact = "";
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir, "AOC-ROTP-CS.sln")))
            {
                artifact = Path.Combine(dir, "src", "Aoc.Server", "SeedData", "abilities.json");
                break;
            }
            dir = Path.GetDirectoryName(dir);
        }
        Assert.True(File.Exists(artifact), "real artifact missing: " + artifact);
        Assert.True(AbilityCatalogImport.Run(_store, artifact).Found);
        return AbilityCatalog.FromStore(_store);
    }

    /// <summary>THE run-B regression: with the real-catalog mage profile active the component
    /// window emits 13 fragments whose flags follow the stream ends, NOT the 12-row table.</summary>
    [Fact]
    public void Mage_Window_Thirteen_Fragments_End_Anchor_Flags()
    {
        ArchetypeProfile mage = ArchetypeProfile.FromCatalog(RealCatalog(), "Mage")
            ?? throw new InvalidOperationException("mage profile missing from the shipped catalog");
        Assert.Equal("Mage", mage.ClassKey);

        // THE LIVE PIN (run B host marker): the geometry the host itself printed.
        Assert.Equal(98, mage.KnownAbilitiesIds.Count);
        Assert.Equal(98, mage.GroupAbilityIds.Count);
        Assert.Equal(24_583, mage.AbilityBlockBits);

        try
        {
            ArchetypeProfile.Current = mage;
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
            (List<byte[]> _, List<byte[]> tail) = AppearanceChainEmitter.BuildChain(block, profile, 853);

            // Bard: 27 tail bunches (4+5+4+2+12); mage: the component chunk grows to 13.
            Assert.Equal(28, tail.Count);

            var chunk = tail.Skip(LawTailLayout.StorageBunches).Select(Header).ToList();
            Assert.Equal(13, chunk.Count);

            int expectedTotal = 82_444 - ComponentChainEmitter.AbilityBlockBits + mage.AbilityBlockBits;
            Assert.Equal(92_989, expectedTotal);

            int sum = 0;
            for (int s = 0; s < chunk.Count; s++)
            {
                ParsedBunch h = chunk[s];
                int bits = (int)h.BunchDataBits;
                sum += bits;
                Assert.True(h.IsPartial, $"frag {s}: the component chunk is a partial chain");
                if (s == 0)
                {
                    Assert.True(h.PartialInitial, "frag 0 = the pInit HEAD (PartialInitial)");
                    Assert.False(h.PartialFinal);
                    Assert.True(h.HasPackageMapExports, "frag 0 carries the export section (pme)");
                    Assert.Equal(4_209, bits);                  // the head stays whole
                }
                else if (s == chunk.Count - 1)
                {
                    Assert.True(h.PartialFinal, "the LAST frag carries PartialFinal");
                    Assert.False(h.PartialInitial);
                    Assert.False(h.HasPackageMapExports);
                    Assert.Equal(expectedTotal - 4_209 - 11 * 7_616, bits);  // 5,004
                }
                else
                {
                    // THE run-B bug: this position (s=11 of 12) is where the old positional
                    // table clamp stamped PartialFinal while the chain still had a bunch to go.
                    Assert.False(h.PartialInitial, $"frag {s}: MIDDLE bunches carry no chain flags");
                    Assert.False(h.PartialFinal, $"frag {s}: MIDDLE bunches carry no chain flags");
                    Assert.False(h.HasPackageMapExports);
                    Assert.Equal(7_616, bits);                  // the cap unit
                }
            }
            Assert.Equal(expectedTotal, sum);   // 4,209 + 11x7,616 + 5,004
        }
        finally
        {
            ArchetypeProfile.Current = ArchetypeProfile.Bard;
        }
    }

    /// <summary>The arbiter: with the profile untouched (Bard) the chunk is the proven 12
    /// fragments [4,209 + 10x7,616 + 2,075] and the flag law reproduces the captured topology
    /// row-for-row - the r122c refactor is wire-zero for the shipped path.</summary>
    [Fact]
    public void Bard_Window_Flag_Pattern_Unchanged_By_The_Role_Law()
    {
        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.Current);
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tail) = AppearanceChainEmitter.BuildChain(block, profile, 853);

        Assert.Equal(LawTailLayout.TailBunches, tail.Count);
        var chunk = tail.Skip(LawTailLayout.StorageBunches).Select(Header).ToList();
        Assert.Equal(12, chunk.Count);

        int sum = 0;
        for (int s = 0; s < chunk.Count; s++)
        {
            ParsedBunch h = chunk[s];
            int bits = (int)h.BunchDataBits;
            sum += bits;
            Assert.True(h.IsPartial);
            // The captured rows: 972 (initial+pme, 4,209), 973-982 (plain, 7,616),
            // 983 (final, 2,075) - exactly what the end-anchored law yields at 12/12.
            Assert.Equal(s == 0, h.PartialInitial);
            Assert.Equal(s == chunk.Count - 1, h.PartialFinal);
            Assert.Equal(s == 0, h.HasPackageMapExports);
            Assert.Equal(s == 0 ? 4_209 : s == chunk.Count - 1 ? 2_075 : 7_616, bits);
        }
        Assert.Equal(LawTailLayout.ComponentRegionBits, sum);
    }
}
