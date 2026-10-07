using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// P2 v3 probe (2026-10-07): the ch19 appearance chain. The v30-v32 x64dbg rounds proved
/// the pawn-channel stably "Character Appearance" block is 0-payload (v2b = final), and
/// the morph data rides the ch19 block chain the genuine server opens separately:
/// region 955 = [128b guid][stably=1][SIP 7442][payload] — the SAME sub-object block form
/// as ch4's, on its own channel, with the 7442-bit payload. This emitter reproduces that
/// chain flag-gated (AOC_SEND_APPEARANCE_CHAIN) so the x64dbg read-site BPs can capture
/// which client path consumes the payload (the v31/v32 rounds proved both the initial
/// section and the plain change loop reject it when applied as ch4 data — the ch19
/// context is the missing variable).
/// </summary>
public static class AppearanceChainEmitter
{
    // The capture's appearance-streaming channel index.
    public const uint AppearanceChannel = 19;

    // The genuine region-955 middle-fragment BDB (the live 2026-10-05 MTU lesson).
    private const int Cap = 7616;

    /// <summary>
    /// Build the ch19 chain: fragA = the exports-only partial-initial open (the appearance
    /// leaf, the ch4 7th-entry form), then the content fragments carrying
    /// [hasRep=0][isActor=0][guid][stably=1][SIP 7442][the genuine payload bits],
    /// split under the cap, the last one partial-final.
    /// </summary>
    public static List<byte[]> BuildChain(PlayerNetGuidBlock block, SpawnProfile profile, ushort chSeqBase)
    {
        // The export section: the single "Character Appearance" leaf (the ch4 7th-entry form:
        // HasPath + NoLoad + checksum, outer = the pawn actor reference, flags 0x06).
        FIntrepidNetworkGUID pawnGuid = new()
        {
            ObjectId = block.Pawn,
            ServerId = profile.ServerId,
            Randomizer = SpawnEmitters.RandomHash(block.Pawn),
        };
        List<ExportEntry> exports = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, profile.ServerId, includeAppearance: true);
        Ue5BitWriter exportsW = new(1024);
        PackageMapExporter.WriteExportSection(exportsW, exports.ToArray());
        byte[] exportBytes = exportsW.ToArray();
        int exportBits = exportsW.BitPosition;

        // The content: the same sub-object block form the region carries, with the
        // genuine 7442-bit payload verbatim (probe; the synthetic-table emitter replaces
        // it once the client's consumption path is pinned).
        Ue5BitWriter contentW = new(4096);
        contentW.WriteBit(0);   // hasRep = 0: the initial section stays skipped
        contentW.WriteBit(0);   // isActor = 0
        IntrepidNetGuid.Write(contentW, new FIntrepidNetworkGUID
        {
            ObjectId = block.Appearance,
            ServerId = profile.ServerId,
            Randomizer = SpawnEmitters.RandomHash(block.Appearance),
        });
        contentW.WriteBit(1);   // bStablyNamed = 1
        contentW.WriteSip((ulong)AppearanceGenuinePayloadProbe.PayloadBits);
        for (int i = 0; i < AppearanceGenuinePayloadProbe.PayloadBits; i++)
        {
            contentW.WriteBit((AppearanceGenuinePayloadProbe.Payload[i >> 3] >> (i & 7)) & 1);
        }
        byte[] content = contentW.ToArray();
        int contentBits = contentW.BitPosition;

        var bunches = new List<byte[]>(5);

        // fragA: the exports-only partial-initial open (the ch14 pattern, byte-for-byte
        // the same context shape - the v33 round's NumGUIDsInBunch(33554468) misread was
        // the header pme/BClose encoding diverging from it).
        AppendFragment(bunches, chSeqBase, exportBytes, exportBits, initial: true, final: false, exports);

        // The content fragments.
        int offset = 0;
        ushort chSeq = (ushort)(chSeqBase + 1);
        while (offset < contentBits)
        {
            int chunk = Math.Min(Cap, contentBits - offset);
            bool final = offset + chunk >= contentBits;
            byte[] frag = new byte[(chunk + 7) / 8];
            for (int b = 0; b < chunk; b++)
            {
                if ((content[(offset + b) >> 3] >> ((offset + b) & 7) & 1) != 0) { frag[b >> 3] |= (byte)(1 << (b & 7)); }
            }
            AppendFragment(bunches, chSeq, frag, chunk, initial: false, final, null);
            offset += chunk;
            chSeq++;
        }

        return bunches;
    }

    private static void AppendFragment(List<byte[]> bunches, ushort chSeq,
        byte[] data, int bits, bool initial, bool final, List<ExportEntry>? exports)
    {
        // Mirror WorldStreamingEmitter.BuildCh14OpenBunch's context exactly (the proven
        // export-carrying open): the pme bit comes from PackageMapExports, BClose and
        // PartialCustomExportsFinal are explicit.
        EmitContext context = new()
        {
            Channel = AppearanceChannel,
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
            PackageMapExports = exports == null ? [] : [.. exports],
        };

        Ue5BitWriter writer = new(data.Length + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((data[i >> 3] >> (i & 7)) & 1);
        }
        bunches.Add(writer.ToArray());
    }
}
