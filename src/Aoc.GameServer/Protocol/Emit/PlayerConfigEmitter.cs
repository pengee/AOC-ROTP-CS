// ROUND 34 (2026-10-23b) -> G4 GENERATIVE WINDOWS (r70/r71) -> r72 GENERATIVE ROOT CHAINS
// (LIVE-PROVEN r72b) -> G5 (2026-11-21): THE CAPTURED REPLAY IS DELETED.
// This file now holds ONLY the generative law of the two ch3 player-config windows + the
// fragment-TOPOLOGY table we adopted as our own framing law (flags + sizes; the captured BYTES
// moved to the test oracle Oracle/PlayerConfigWindowProbe.cs). AOC_SEND_PLAYER_CONFIG stays as
// the route kill switch (suppresses emission entirely); there is no replay rollback.
//
// THE GENERATIVE LAW (per window): the pInit EXPORT SECTION via PackageMapExporter with MINTED
// component ids (salts 300..303) in the entry form reproduced structurally bit-size-exact, the
// per-class network checksums the CLIENT COMPUTES AND LOGS ITSELF (r63 NetChecksumMismatch law:
// build-pinned grammar constants), the XPTracker block (LevelingComponentEmitter), the sparse
// QuestConsumerComponent zero-write, the FTUE Component header + the 9-bit empty walk chain, and
// the MINIMAL ROOT CHAINS over the two proven anchors (visit 9 = pawn ref, visit 53 = design-name
// FString - the UI tag rides here directly; the r51 design-data rewrite is DELETED - it was a
// captured-bytes patch, a no-op on generative content). Windows split at the pInit export
// boundary (r39 split law) under the 7,616b S2C cap; per-fragment flags clone the topology.
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PlayerConfigEmitter
{
    public const uint Channel = 3;

    /// <summary>A config-window fragment TOPOLOGY row (the adopted framing law - no content).</summary>
    public sealed record ConfigFragment(int ChSeq, bool Reliable, bool Open, bool Close,
        bool Partial, bool PartialInitial, bool PartialFinal, bool HasExports, int ContentBits);

    /// <summary>The nine window fragments (wA chSeq 960..964, wB 993..996). Sizes assert against
    /// WaTotalBits/WbTotalBits below; PlayerConfigWindowWalkTests re-asserts the rows against the
    /// capture oracle (the swap fails fast on drift).</summary>
    public static readonly ConfigFragment[] WindowTopology =
    [
        new(960, true, false, false, true,  true,  false, true,  1009),
        new(961, true, false, false, true,  false, false, false, 7616),
        new(962, true, false, false, true,  false, false, false, 7616),
        new(963, true, false, false, true,  false, false, false, 7616),
        new(964, true, false, false, true,  false, true,  false, 2985),
        new(993, true, false, false, true,  true,  false, true,  1449),
        new(994, true, false, false, true,  false, false, false, 7616),
        new(995, true, false, false, true,  false, false, false, 7616),
        new(996, true, false, false, true,  false, true,  false, 6590),
    ];

    // Window topology geometry (sums; the generative content is shorter - the export sizes are
    // asserted against the writers).
    private const int WbExportsBits = 1449;
    private const int WaExportsBits = 1009;
    private const int FtueHeaderBits = 147;
    private const int WbTotalBits = 23271;
    private const int WaTotalBits = 26842;

    /// <summary>Build the two config windows GENERATIVE on ch3 (four partial fragments after the
    /// r72 re-fragmentation: [1009][304] + [1449][3189], wA completing at 1,315b and wB at
    /// 4,638b - the r72b live-proven law lengths), sequenced from <paramref name="baseSeq"/>.</summary>
    public static List<byte[]> BuildCh3(ushort baseSeq, ulong sessionPawnGuid, ulong sessionPcGuid,
        string sessionCharacterName, ulong sessionPsGuid = 0)
    {
        List<(ConfigFragment Frag, byte[] Content)> frags =
            ReplaceWindowsWithGenerativeBlock(sessionPawnGuid, sessionPcGuid, sessionCharacterName, sessionPsGuid);
        var bunches = new List<byte[]>(frags.Count);
        for (int i = 0; i < frags.Count; i++)
        {
            bunches.Add(BuildFragment((ushort)((baseSeq + i) & 0x3FF), frags[i].Frag, frags[i].Content));
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3Config, 46 + frags[i].Frag.ContentBits);
        }
        return bunches;
    }

    /// <summary>A partial fragment with the topology's header flags (the ExplicitHasPme +
    /// HasPmeValue pair carries the pInits' export-section bits, which ride inline).</summary>
    private static byte[] BuildFragment(ushort chSeq, ConfigFragment frag, byte[] content)
    {
        EmitContext context = new()
        {
            Channel = Channel,
            ChSequence = chSeq,
            IsReliable = frag.Reliable,
            IsControl = false,
            BOpen = frag.Open,
            BClose = frag.Close,
            IsPartial = frag.Partial,
            PartialInitial = frag.PartialInitial,
            PartialCustomExportsFinal = false,
            PartialFinal = frag.PartialFinal,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = frag.HasExports,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new((frag.ContentBits + 7) / 8 + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)frag.ContentBits);
        for (int i = 0; i < frag.ContentBits; i++)
        {
            writer.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        }
        return writer.ToArray();
    }

    // ── G4 GENERATIVE WINDOWS A+B (r71) ── the per-class network checksums: the client computes
    //    AND LOGS them ("QuestConsumerComponent has network checksum 11800912"); a wrong value is
    //    FATAL (r63 law), so these are build-pinned grammar constants.
    public const uint ChecksumCollisionCylinder = 3094778671;
    public const uint ChecksumXpTracker = 58091985;
    public const uint ChecksumQuestConsumer = 11800912;
    public const uint ChecksumFtueComponent = 852285457;

    // Minted component ids (deterministic; salts 300..303 are config-window-only).
    public static ulong CylinderObjId(ulong pawnObjId) => SpawnEmitters.DeriveComponentObjId(pawnObjId, 300);
    public static ulong XpTrackerObjId(ulong pcObjId) => SpawnEmitters.DeriveComponentObjId(pcObjId, 301);
    public static ulong QuestConsumerObjId(ulong pcObjId) => SpawnEmitters.DeriveComponentObjId(pcObjId, 302);
    public static ulong FtueObjId(ulong pcObjId) => SpawnEmitters.DeriveComponentObjId(pcObjId, 303);

    /// <summary>An instance export: [guid][flags=7][outer flags=6 no-path][ANSI path][checksum].</summary>
    private static ExportEntry ComponentExport(string path, uint checksum, ulong instObj, ulong outerObj)
        => new()
        {
            Guid = new FIntrepidNetworkGUID { ObjectId = instObj, ServerId = 60, Randomizer = SpawnEmitters.RandomHash(instObj) },
            HasPath = true,
            NoLoad = true,
            HasChecksum = true,
            Path = path,
            Checksum = checksum,
            Outer = new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = outerObj, ServerId = 60, Randomizer = SpawnEmitters.RandomHash(outerObj) },
                HasPath = false,
                NoLoad = true,
                HasChecksum = true,
            },
        };

    /// <summary>The full generative window streams: wA = [gen exports 1009][gen empty root 11][gen QC
    /// sparse 139][gen FTUE header 147 + empty chain 9] and wB = [gen exports 1449][gen root chain
    /// (pawn ref + design-name FString)][gen XPTracker 2,775][gen QC sparse 139], re-fragmented at
    /// the pInit export boundary + 7,616b caps with the topology's flags (the r70/r72 law). Returns
    /// the four (fragment, content) pairs in wire order.</summary>
    public static List<(ConfigFragment Frag, byte[] Content)> ReplaceWindowsWithGenerativeBlock(
        ulong sessionPawnObjId, ulong sessionPcObjId, string characterName = "", ulong sessionPsObjId = 0)
    {
        ConfigFragment[] wA = [.. WindowTopology.Where(f => f.ChSeq is >= 960 and <= 964)];
        ConfigFragment[] wB = [.. WindowTopology.Where(f => f.ChSeq is >= 993 and <= 996)];
        if (wA.Length != 5 || wB.Length != 4)
        {
            throw new InvalidOperationException($"window fragments unexpected (A={wA.Length}, B={wB.Length})");
        }
        if (wB.Sum(f => f.ContentBits) != WbTotalBits || wA.Sum(f => f.ContentBits) != WaTotalBits)
        {
            throw new InvalidOperationException("window topology moved");
        }

        ulong cyl = CylinderObjId(sessionPawnObjId), xp = XpTrackerObjId(sessionPcObjId),
            qc = QuestConsumerObjId(sessionPcObjId), ftue = FtueObjId(sessionPcObjId);

        Ue5BitWriter wbExports = new(2048);
        PackageMapExporter.WriteExportSection(wbExports,
        [
            ComponentExport("CollisionCylinder", ChecksumCollisionCylinder, cyl, sessionPawnObjId),
            ComponentExport("XPTracker", ChecksumXpTracker, xp, sessionPcObjId),
            ComponentExport("QuestConsumerComponent", ChecksumQuestConsumer, qc, sessionPcObjId),
        ]);
        Ue5BitWriter waExports = new(2048);
        PackageMapExporter.WriteExportSection(waExports,
        [
            ComponentExport("QuestConsumerComponent", ChecksumQuestConsumer, qc, sessionPcObjId),
            ComponentExport("FTUE Component", ChecksumFtueComponent, ftue, sessionPcObjId),
        ]);
        if (wbExports.BitPosition != WbExportsBits || waExports.BitPosition != WaExportsBits)
        {
            throw new InvalidOperationException(
                $"generative export size moved (wB {wbExports.BitPosition} vs {WbExportsBits}, wA {waExports.BitPosition} vs {WaExportsBits})");
        }

        Ue5BitWriter xpGen = new(4096);
        LevelingComponentEmitter.WriteXpTrackerBlock(xpGen, xp, 60, SpawnEmitters.RandomHash(xp),
            LevelingDesignMaps.ToEntries(World.ArchetypeProfile.Current.Progression));   // r122: active profile (B-pinned to Bard)
        Ue5BitWriter qcGen = new(64);
        QuestComponentEmitter.WriteQuestConsumerBlock(qcGen, qc, 60, SpawnEmitters.RandomHash(qc));
        int ftuePayloadBits = 9;   // the empty walk chain (r40 A1)
        Ue5BitWriter ftueHdr = new(64);
        QuestComponentEmitter.WriteFtueComponentHeader(ftueHdr, ftue, 60, SpawnEmitters.RandomHash(ftue), ftuePayloadBits);

        // The generative root CHAINS (r72): wB = the two-anchor minimal chain (ord9 pawn ref +
        // ord53 design-name FString - the UI tag), wA/FTUE = empty chains (omitted visits = CDO
        // defaults, the r47 sparse precedent).
        Ue5BitWriter chainWB = new(512);
        PcRootChainEmitter.WritePawnAndNameChain(chainWB, sessionPawnObjId, 60,
            SpawnEmitters.RandomHash(sessionPawnObjId), characterName,
            sessionPsObjId, sessionPsObjId != 0 ? SpawnEmitters.RandomHash(sessionPsObjId) : 0);
        Ue5BitWriter wbRootGen = new(640);
        wbRootGen.WriteBit(1);
        wbRootGen.WriteBit(1);                                   // ActorRootRepLayout
        wbRootGen.WriteSip((ulong)chainWB.BitPosition);
        CopyBits(chainWB, wbRootGen);

        Ue5BitWriter waRootGen = new(64);
        waRootGen.WriteBit(1);
        waRootGen.WriteBit(1);
        waRootGen.WriteSip(9);
        PcRootChainEmitter.WriteEmptyChain(waRootGen);

        Ue5BitWriter ftueChain = new(64);
        PcRootChainEmitter.WriteEmptyChain(ftueChain);

        List<(byte[] Bits, int Count)> segB =
        [
            (WriterBytes(wbExports), wbExports.BitPosition),
            (WriterBytes(wbRootGen), wbRootGen.BitPosition),
            (WriterBytes(xpGen), xpGen.BitPosition),
            (WriterBytes(qcGen), qcGen.BitPosition),
        ];
        List<(byte[] Bits, int Count)> segA =
        [
            (WriterBytes(waExports), waExports.BitPosition),
            (WriterBytes(waRootGen), waRootGen.BitPosition),
            (WriterBytes(qcGen), qcGen.BitPosition),
            (WriterBytes(ftueHdr), ftueHdr.BitPosition),
            (WriterBytes(ftueChain), ftueChain.BitPosition),
        ];

        return [.. Refragment(Merge(segA), wA), .. Refragment(Merge(segB), wB)];
    }

    private static byte[] WriterBytes(Ue5BitWriter w) => w.RawBytes[..((w.BitPosition + 7) / 8)].ToArray();

    private static void CopyBits(Ue5BitWriter src, Ue5BitWriter dst)
    {
        for (int i = 0; i < src.BitPosition; i++) { dst.WriteBit((src.RawBytes[i >> 3] >> (i & 7)) & 1); }
    }

    private static (byte[] Merged, int Total) Merge(List<(byte[] Bits, int Count)> segs)
    {
        int total = segs.Sum(s => s.Count);
        byte[] m = new byte[(total + 7) / 8];
        int pos = 0;
        foreach ((byte[] bits, int count) in segs)
        {
            for (int i = 0; i < count; i++)
            {
                if (((bits[i >> 3] >> (i & 7)) & 1) != 0) { m[(pos + i) >> 3] |= (byte)(1 << ((pos + i) & 7)); }
            }
            pos += count;
        }
        return (m, total);
    }

    private static List<(ConfigFragment, byte[])> Refragment((byte[] Merged, int Total) st, ConfigFragment[] src)
    {
        var sizes = new List<int> { src[0].ContentBits };   // split at the pInit export boundary
        int rem = st.Total - src[0].ContentBits;
        while (rem > 7616) { sizes.Add(7616); rem -= 7616; }
        if (rem <= 0) { throw new InvalidOperationException("re-fragment remainder empty"); }
        sizes.Add(rem);
        var fr = new List<(ConfigFragment, byte[])>();
        int pos = 0;
        for (int i = 0; i < sizes.Count; i++)
        {
            int len = sizes[i];
            byte[] content = new byte[(len + 7) / 8];
            for (int b = 0; b < len; b++)
            {
                if (((st.Merged[(pos + b) >> 3] >> ((pos + b) & 7)) & 1) != 0) { content[b >> 3] |= (byte)(1 << (b & 7)); }
            }
            ConfigFragment template = i == 0 ? src[0] : i == sizes.Count - 1 ? src[^1] : src[1];
            fr.Add((template with { ContentBits = len }, content));
            pos += len;
        }
        if (pos != st.Total) { throw new InvalidOperationException("re-fragment length mismatch"); }
        return fr;
    }
}
