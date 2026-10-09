using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// P2 v3 (2026-10-08): the ch19 appearance chain. The v30-v33 x64dbg rounds + the SNA
/// decode proved the pawn-channel stably "Character Appearance" block is 0-payload
/// (v2b = final) and the morph data rides the ch19 bunch the genuine server opens
/// separately: region 955 = [SNA: actor 0x9DCCA2|60, archetype 0x817231B97E0AE84B|0|0,
/// level 0xE42F6AFE6AC5E219|0|0, the pawn's transform (487b)] + 9 content blocks ending
/// exactly at the region end (the actor's 332b property block, the RandomChar 337b block
/// 0x9DCCA4, a 90b block 0x9DCCA6, 5 empty dynamic sub-objects 0x9DCCA8..0x9DCCB0, and
/// THE MORPH BLOCK 0x9DCCB2 26950b with the 83 named morphs). The genuine ch19 = this
/// content in 4 fragments at exactly the 7616-bit boundaries. Flag-gated probe
/// (AOC_SEND_APPEARANCE_CHAIN): emit the content verbatim so the live run validates the
/// chain end-to-end; the synthetic-table emitter replaces it once verified.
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
        // The ch19 content = region 955 verbatim (the probe): the SNA (the actor
        // 0x9DCCA2|60 + the archetype 0x817231B97E0AE84B + the level 0xE42F6AFE6AC5E219 +
        // the pawn's transform, 487 bits) + the 9 content blocks (the actor's 332b property
        // block, the RandomChar block, the 90b block, 5 empty dynamic sub-objects, and the
        // 26950b morph block). All guids in the chain are self-consistent: the actor and
        // the 9 sub-objects are created by the SNA/blocks themselves, and the
        // archetype/level are STATIC guids (sid=0, rnd=0) the client resolves from its own
        // asset data (the same form the level was resolved by). The genuine ch19 = this
        // content in 4 fragments at exactly the 7616-bit boundaries (7616*3 + 6502).
        byte[] content = AppearanceChainRegionProbe.Content;
        int contentBits = AppearanceChainRegionProbe.ContentBits;

        var bunches = new List<byte[]>(5);

        // The open bunch: partial-initial with the archetype's export leaf. The 2026-10-08
        // live run proved the SNA's actor guid reads byte-exact but the ARCHETYPE guid
        // (0x817231B97E0AE84B) is "Guid not registered!" - it is NOT pre-known to the client
        // like the level guid is; the genuine session's leaf rode the lost bunch 954. The
        // archetype = the appearance component's class CDO, so the path follows the UE
        // /Script convention; outer = null (the /Script package is client-local).
        List<ExportEntry> chainExports = new(1);
        // The archetype = the component instance INSIDE the pawn's CDO (the UE component
        // archetype law; the decompiled PlayerPawn blueprint: "CharacterAppearanceComponent
        // 'PlayerPawn.Default__PlayerPawn_C:Character Appearance'" - the sub-object of the
        // pawn's CDO). The bare class CDO (/Script/GameSystemsPlugin.Default__...) resolved
        // NULL on the client (2026-10-09 runs). The pawn's BP package is loaded, so the
        // /Game path resolves client-side; the guid = 0x817231B97E0AE84B (the SNA's own
        // archetype read, byte-exact). noLoad: false = the pawn-archetype-leaf proven form.
        ExportEntry archetypeLeaf = ExportEntry.Asset(
            0x817231B97E0AE84B,
            "/Game/ThirdPersonCPP/Blueprints/PlayerPawn.Default__PlayerPawn_C.Character Appearance",
            0, noLoad: false);
        chainExports.Add(archetypeLeaf);
        Ue5BitWriter chainExportsW = new(1024);
        PackageMapExporter.WriteExportSection(chainExportsW, chainExports.ToArray());
        byte[] chainExportBytes = chainExportsW.ToArray();
        int chainExportBits = chainExportsW.BitPosition;

        // The 2026-10-08b live run: "Corrupt partial bunch. Initial partial bunches are
        // expected to be byte-aligned. BitsLeft = 841." - 841 % 8 = 1, so the client
        // rejected the open bunch before reading the exports (the ch14 open = 923B
        // exactly, which is why it passed). Pad the payload to a byte boundary; the
        // trailing pad bits sit after the export section and are ignored (the SNA rides
        // the next fragments).
        int padBits = (8 - chainExportBits % 8) % 8;
        byte[] openPayload = new byte[(chainExportBits + padBits + 7) / 8];
        for (int i = 0; i < chainExportBits; i++)
        {
            if ((chainExportBytes[i >> 3] >> (i & 7) & 1) != 0) { openPayload[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        // The exports must be DECLARED in the bunch header (pme=1) as well as carried in
        // the payload - the 2026-10-08c live run: with the header saying pme=0 the client
        // skipped ReceiveNetGUIDBunch entirely and read the SNA from the exports' bytes
        // (guid1 = garbage). Mirror the ch14 open exactly.
        AppendFragment(bunches, chSeqBase, openPayload, chainExportBits + padBits, initial: true, final: false, chainExports);

        // The content fragments at the genuine cap.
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
        // Mirror WorldStreamingEmitter.BuildCh14OpenBunch's context (the proven open):
        // the pme bit comes from PackageMapExports, BClose and PartialCustomExportsFinal
        // are explicit.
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
