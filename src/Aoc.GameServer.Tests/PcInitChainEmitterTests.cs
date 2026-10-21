using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// P2 round 32 (2026-10-12): the PC init-chain extension (AOC_SEND_PC_INIT_CHAIN, default on).
/// Round 30 proved the IntrepidInitialize dispatch NEVER runs in generative sessions (0
/// invoker-BP hits, 0 failure-branch logs, every client-side prerequisite valid live);
/// round 31's ch3 decode pass found the mechanism — the genuine PC open carries a
/// sub-object ecosystem our ch3 never sends. These tests pin the emitter side:
///   - the GlobalGMCommands CLASS chain in the open's export section (checksum 0 per the
///     2026-10-10i CHECKSUM LAW, the minted module outer = the live-proven component form);
///   - the [0][0] instantiation block RIGHT AFTER the root (the genuine position, sub guid
///     minted from the PC ObjectId, class = the registered identity constant, payload 0);
///   - the dedicated BP_AOCHUD exports-only bunch (asset + class pair, checksums 0).
/// </summary>
public class PcInitChainEmitterTests
{
    private const ulong PcObj = 16777216UL;
    private const ulong GmClassLeaf = 485698175673737329UL;

    private static SpawnProfile Profile() => new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };

    private static byte[] BuildPc(bool includeChain, out int payloadBits)
    {
        uint rnd = SpawnEmitters.RandomHash(PcObj);
        PlayerNetGuidBlock block = new()
        {
            PlayerController = PcObj,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };
        return PcV3BlockGenerator.Build(PcObj, 60, rnd, Profile(), block, out payloadBits, includeChain);
    }

    [Fact]
    public void Open_WithChain_CarriesGmCommandsExportAndInstantiation()
    {
        byte[] payload = BuildPc(true, out int payloadBits);

        // ── The export section: the GENUINE form — 3 top-level entries (the CDO chain, the
        // level triple, the GMCommands class chain; NO component chains — the genuine open
        // registers none, which is also what keeps it under the 8191-bit budget).
        var r = new Ue5BitReader(payload, payloadBits);
        Assert.Equal(0, r.ReadBit());      // bHasRepLayoutExport
        uint count = r.ReadUInt32();
        Assert.Equal(3u, count);
        var entries = new List<Entry>();
        for (int i = 0; i < count; i++)
        {
            entries.Add(ReadEntry(ref r));
        }
        Assert.False(r.Overflowed, "export section must parse cleanly (the SNA follows)");

        Assert.Equal(AssetStrings.Blueprints.PlayerController, entries[0].Path);
        Assert.Equal(AssetStrings.Assets.PersistentLevel, entries[1].Path);

        // The GMCommands chain (index 2 — the genuine position: right after the level triple):
        // the class leaf (the capture's identity constant) pathed onto the MINTED module
        // outer, NoLoad=false so the UClass binds eagerly, checksum 0.
        Entry gm = entries[2];
        Assert.Equal(AssetStrings.Assets.GmCommands, gm.Path);
        Assert.Equal(GmClassLeaf, gm.Guid.ObjectId);
        Assert.Equal(0u, gm.Guid.ServerId);
        Assert.Equal(0u, gm.Guid.Randomizer);
        Assert.True(gm.HasChecksum, "the genuine chain carries a checksum field");
        Assert.Equal(0u, gm.Checksum);   // declared checksum 0 (the CHECKSUM LAW — a declared nonzero mismatch disconnects)
        Assert.False(gm.NoLoad, "class exports must bind eagerly (the 2026-08-24 NoLoad lesson)");
        Assert.NotNull(gm.Outer);
        Assert.Equal(0x4753504C00000001UL, gm.Outer.Guid.ObjectId);   // the minted module package
        Assert.Equal(AssetStrings.AssetPaths.GameSystemsPlugins, gm.Outer.Path);
        Assert.True(gm.Outer.NoLoad, "the module UPackage is resident (the level-chain form)");

        // ── The V3 blocks: the GENUINE topology — [1][1 root] + [0][0 GMCommands] = 2 blocks,
        // EOF-exact (the genuine open carries exactly one dynamic sub-object; the legacy
        // SDK-component blocks are chain-off only).
        int v3Start = FindV3Start(payload, payloadBits);
        List<Block> blocks = WalkBlocks(payload, v3Start, payloadBits);
        Assert.Equal(2, blocks.Count);
        Assert.True(blocks[0].IsActor && blocks[0].HasRep, "the channel-actor root stays first");

        Block gmBlock = blocks[1];
        Assert.False(gmBlock.IsActor);
        Assert.False(gmBlock.Deleted);
        Assert.Equal(SpawnEmitters.DeriveGmCommandsObjId(PcObj), gmBlock.Sub.ObjectId);
        Assert.Equal(60u, gmBlock.Sub.ServerId);   // the sub-object rides the per-session family
        Assert.Equal(GmClassLeaf, gmBlock.Class.ObjectId);
        Assert.Equal(0u, gmBlock.Class.ServerId);
        Assert.Equal(0, gmBlock.PayloadBits);   // the genuine instantiates GMCommands with an EMPTY payload (its data follows in later bunches)

        // ── Budget: the open must stay under the BunchDataBits cap.
        Assert.InRange(payloadBits, 1, 8191);
    }

    [Fact]
    public void Open_WithoutChain_UnchangedFiveEntriesAndFourBlocks()
    {
        byte[] payload = BuildPc(false, out int payloadBits);

        var r = new Ue5BitReader(payload, payloadBits);
        r.ReadBit();
        Assert.Equal(5u, r.ReadUInt32());

        int v3Start = FindV3Start(payload, payloadBits);
        List<Block> blocks = WalkBlocks(payload, v3Start, payloadBits);
        Assert.Equal(4, blocks.Count);   // root + the 3 SDK components
        Assert.All(blocks.Skip(1), b => Assert.NotEqual(SpawnEmitters.DeriveGmCommandsObjId(PcObj), b.Sub.ObjectId));
    }

    [Fact]
    public void HudBunch_CarriesTheAoChudPair()
    {
        // ── The entries: the asset (full path, null outer) + the class (leaf path onto the asset).
        List<ExportEntry> entries = SpawnEmitters.BuildHudClassExportEntries();
        Assert.Equal(2, entries.Count);

        Assert.Equal(AssetStrings.AssetPaths.HudWidget, entries[0].Path);
        Assert.True(entries[0].HasPath);
        Assert.True(entries[0].NoLoad, "the UPackage asset registration form (the level-chain outer lesson)");
        Assert.Null(entries[0].Outer);
        Assert.Equal(0x51A9E2C701D0F010UL, entries[0].Guid.ObjectId);

        Assert.Equal(AssetStrings.Assets.HudClass, entries[1].Path);
        Assert.True(entries[1].HasPath);
        Assert.False(entries[1].NoLoad, "bind the BlueprintGeneratedClass eagerly (the component-class form)");
        Assert.Same(entries[0], entries[1].Outer);
        Assert.Equal(0x51A9E2C701D0F011UL, entries[1].Guid.ObjectId);

        Assert.All(entries, e =>
        {
            Assert.True(e.HasChecksum);
            Assert.Equal(0u, e.Checksum);   // the CHECKSUM LAW (the genuine's 2892960337 = its session's computed value)
        });

        // ── The bunch: the export section must be locatable and parseable from the wire bytes.
        // The bunch = [header][section bits][byte-pad]; the header length is variable, so scan
        // bit offsets for the [0][u32 2] section head + both entries consuming exactly the
        // section's bit count — and require exactly one such offset (no stray copies).
        byte[] bunch = PcV3BlockGenerator.BuildHudClassExportBunch(3, 232);
        Assert.NotEmpty(bunch);

        var w = new Ue5BitWriter(256);
        PackageMapExporter.WriteExportSection(w, entries.ToArray());
        int sectionBits = w.BitPosition;

        int bunchBits = bunch.Length * 8;
        Assert.True(bunchBits >= sectionBits, "the bunch must carry the section");
        int matches = 0;
        Entry? foundAsset = null;
        Entry? foundCls = null;
        for (int p = 0; p + sectionBits <= bunchBits; p++)
        {
            var br = new Ue5BitReader(bunch, bunchBits) { Position = p };
            try
            {
                if (br.ReadBit() != 0) continue;      // bHasRepLayoutExport
                if (br.ReadUInt32() != 2u) continue;  // NumGUIDs
                Entry a = ReadEntry(ref br);
                Entry c = ReadEntry(ref br);
                if (br.Overflowed) continue;
                if (br.Position - p != sectionBits) continue;
                matches++;
                foundAsset = a;
                foundCls = c;
            }
            catch { /* a non-offset just fails to parse; keep scanning */ }
        }
        Assert.Equal(1, matches);
        Assert.Equal(AssetStrings.AssetPaths.HudWidget, foundAsset!.Path);
        Assert.Equal(AssetStrings.Assets.HudClass, foundCls!.Path);
        Assert.Equal(entries[0].Guid.ObjectId, foundAsset.Guid.ObjectId);
        Assert.Equal(entries[1].Guid.ObjectId, foundCls.Guid.ObjectId);
        Assert.Equal(foundAsset.Guid.ObjectId, foundCls.Outer?.Guid.ObjectId);
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────────

    private sealed class Entry
    {
        public FIntrepidNetworkGUID Guid;
        public byte Flags;
        public string Path = "";
        public uint Checksum;
        public bool HasChecksum;
        public bool NoLoad => (Flags & 2) != 0;
        public Entry? Outer;
    }

    /// <summary>One export entry, the wire form (IDA sub_42740F0 / the reassembler's
    /// ReadExportEntry): [guid 128][flags u8][if hasPath: the recursive outer entry chain,
    /// then the FString path][if hasChecksum: u32].</summary>
    private static Entry ReadEntry(ref Ue5BitReader r)
    {
        Entry e = new() { Guid = IntrepidNetGuid.Read(ref r) };
        if (e.Guid.ObjectId == 0) return e;
        e.Flags = r.ReadUInt8();
        if ((e.Flags & 1) == 0) return e;
        e.Outer = ReadEntry(ref r);
        e.Path = r.ReadFString() ?? "";
        if ((e.Flags & 4) != 0)
        {
            e.HasChecksum = true;
            e.Checksum = r.ReadUInt32();
        }
        return e;
    }

    private sealed class Block
    {
        public bool IsActor;
        public bool HasRep;
        public bool Deleted;
        public int PayloadBits;
        public FIntrepidNetworkGUID Sub;
        public FIntrepidNetworkGUID Class;
    }

    private static List<Block> WalkBlocks(byte[] payload, int start, int totalBits)
    {
        var r = new Ue5BitReader(payload, totalBits) { Position = start };
        var blocks = new List<Block>();
        while (r.Position < totalBits && !r.Overflowed && blocks.Count < 16)
        {
            int bhr = r.ReadBit();
            int bia = r.ReadBit();
            Block b = new() { HasRep = bhr == 1, IsActor = bia == 1 };
            if (bia == 1)
            {
                ulong n = r.ReadSip() ?? 0;
                b.PayloadBits = (int)n;
                if (n > 0) r.ReadBits((int)n);
            }
            else
            {
                b.Sub = IntrepidNetGuid.Read(ref r);
                int stably = r.ReadBit();
                if (stably == 1)
                {
                    ulong n = r.ReadSip() ?? 0;
                    b.PayloadBits = (int)n;
                    if (n > 0) r.ReadBits((int)n);
                }
                else
                {
                    int deleted = r.ReadBit();
                    b.Deleted = deleted == 1;
                    if (deleted == 1)
                    {
                        r.ReadUInt8();   // CloseReason
                    }
                    else
                    {
                        b.Class = IntrepidNetGuid.Read(ref r);
                    }
                    int outerIsActor = r.ReadBit();
                    if (outerIsActor == 0)
                    {
                        IntrepidNetGuid.Read(ref r);   // OuterGuid
                    }
                    ulong npb = r.ReadSip() ?? 0;
                    b.PayloadBits = (int)npb;
                    if (npb > 0) r.ReadBits((int)npb);
                }
            }
            blocks.Add(b);
        }
        return blocks;
    }

    /// <summary>The V3 content-block start: skip [export section][SNA 3 guids][MAIN loc]
    /// [rot/scale/vel has-bits][the PC's 40-bit post-transform tail]. Mirrors the
    /// PcV3BlockGeneratorTests.FindV3Boundary walk.</summary>
    private static int FindV3Start(byte[] payload, int payloadBits)
    {
        var r = new Ue5BitReader(payload, payloadBits);

        r.ReadBit();               // bHasRepLayoutExport
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++)
        {
            SkipExport(ref r);
        }

        IntrepidNetGuid.Read(ref r);   // actor
        IntrepidNetGuid.Read(ref r);   // archetype
        IntrepidNetGuid.Read(ref r);   // level

        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint prefix = r.ReadSerializeInt(128);
            uint numBits = prefix & 0x3F;
            if (numBits > 0)
            {
                r.ReadBits((int)numBits * 3);
            }
            else
            {
                r.ReadBits(64 * 3);
            }
        }
        r.ReadBit();   // hasRot
        r.ReadBit();   // hasScale
        r.ReadBit();   // hasVel
        r.Position += PcV3BlockGenerator.PostTransformTailBits;

        return r.Position;
    }

    private static void SkipExport(ref Ue5BitReader r)
    {
        FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
        if (g.ObjectId == 0) return;
        int flags = r.ReadUInt8();
        if ((flags & 1) == 0) return;
        SkipExport(ref r);
        r.ReadFString();
        if ((flags & 4) != 0) r.ReadUInt32();
    }
}
