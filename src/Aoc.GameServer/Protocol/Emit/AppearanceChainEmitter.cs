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

    // The capture's ch19 actor + its 8 stably-named sub-objects (2026-10-09d, from the
    // genuine GUIDExport fragments chSeq 959/962/967/972). All sid=60 and share the
    // actor's Randomizer (the capture's stride-2 family).
    private const ulong Ch19ActorObj = 10341538;
    private const uint Ch19Randomizer = 1860730596;
    internal static readonly ulong[] Ch19SubObjIds =
        [10341540, 10341542, 10341544, 10341546, 10341548, 10341550, 10341552, 10341554];
    internal static readonly string[] Ch19SubObjPaths =
    [
        "BaseCharacterInfo", "CombatInfo", "OwnerInfo", "BackpackComponent",
        "EquipmentComponent", "QuestStorageComponent", "RewardStorageComponent",
        "Character Appearance",
    ];

    // The region's actor-root block carries the capture's PC (10341530) as the pawn's
    // Owner - the live 2026-10-09d run read it as an unregistered "ignore (2)" owner
    // miss. Our ch3 PC is block.PlayerController, so remap the guid in place.
    private static readonly ulong[] OwnerCapturedGuid = [10341530, 60, 1860730596];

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
        byte[] content = (byte[])AppearanceChainRegionProbe.Content.Clone();
        int contentBits = AppearanceChainRegionProbe.ContentBits;

        // The guid remaps. The 2026-10-09f discovery: the genuine ch19 chain = THE POSSESSED
        // PAWN's chain, not a separate appearance actor - the genuine session's log shows
        // ServerAcknowledgePossession sent immediately after the ch19 SNA resolves pawn
        // 10341538. Our possessed pawn = the ch4 chain's block.Pawn, whose components are
        // registered by BuildPawnExportEntries with the SAME paths ("BaseCharacterInfo",
        // "CombatInfo", "Character Appearance"), so the ch19 chain's data blocks remap
        // onto the possessed pawn's components - the morphs then land where the camera looks.
        // The 5 empty storage blocks have no ch4 counterparts and stay on the ch19 pawn.
        // Applied to BOTH the region-955 content and every tail fragment (the deltas
        // reference the same guid families).
        ApplyGuidRemaps(content, block);

        var bunches = new List<byte[]>(5);

        // The archetype = the PAWN'S CDO (guid 0x817231B97E0AE84B = 9327572450991073355 =
        // SpawnEmitters.PawnArchetypeObj - the same guid the ch4 exports carry; the
        // replay-fed session's log proved the genuine leaf form: "RegisterNetGUIDFromPath_
        // Client: ObjectId: 9327572450991073355, PathName: Default__PlayerPawn_C, OuterGUID:
        // ObjectId: 9839620482321143831" -> "InternalLoadObject loaded PlayerPawn_C /Game/
        // ThirdPersonCPP/Blueprints/PlayerPawn.Default__PlayerPawn_C"). The genuine leaf =
        // the SHORT package name + a REAL outer guid (the package object, whose registered
        // path composes the full resolution) - NOT the full path with a null outer (both of
        // which resolved NULL on the client). noLoad: false.
        List<ExportEntry> chainExports = new(10)
        {
            ExportEntry.Asset(SpawnEmitters.PawnArchetypeObj, "Default__PlayerPawn_C", 0, noLoad: false),
            ExportEntry.Asset(9839620482321143831UL, "/Game/ThirdPersonCPP/Blueprints/PlayerPawn", 0, noLoad: false),
        };
        chainExports[0].Outer = chainExports[1];

        // The 8 sub-object registrations (2026-10-09d): the genuine GUIDExport fragments
        // (chSeq 959/962/967/972) proved the paths and the outer = the ch19 actor. In the
        // capture they arrive AFTER the region's blocks (the client queues unresolved
        // bunches), but the ch4 chain's proven 7th-entry form resolves them UPFRONT - the
        // blocks' ReadContentBlockPayload then finds/creates the components instead of
        // failing NOT_IN_CACHE (the 2026-10-09d live run: the 8 guids were never registered
        // so nothing ever resolved them).
        ExportEntry actorRef = new()
        {
            Guid = new FIntrepidNetworkGUID { ObjectId = block.Pawn, ServerId = 60, Randomizer = SpawnEmitters.RandomHash(block.Pawn) },
        };
        for (int i = 0; i < Ch19SubObjIds.Length; i++)
        {
            chainExports.Add(new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = Ch19SubObjIds[i], ServerId = 60, Randomizer = Ch19Randomizer },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = Ch19SubObjPaths[i],
                Outer = actorRef,
            });
        }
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

        // The tail (chSeq 959-983 verbatim): the GUIDExport partial-initials (959/962/967/
        // 972 - the storage-component + the 8-bundle registrations), the content delta
        // regions between them, the full reliable bunch at 971, and the AppearanceIDs delta
        // at 983. The 2026-10-10b scan proved the 4 equip slots (the TypeId + the 4
        // RecordGuids) ride chSeq 983 ONLY - region 955 has zero bit-level hits - which is
        // why the scraped component had AppearanceIDs=[0] and SilhouetteMesh=NULL: the
        // genuine client received the arrays in these later deltas and we never sent them.
        // chSeq continues at chSeqBase+5; the same guid remaps apply per fragment.
        foreach (AppearanceChainTailProbe.TailFragment tail in AppearanceChainTailProbe.Fragments)
        {
            byte[] tailContent = (byte[])tail.Content.Clone();
            ApplyGuidRemaps(tailContent, block);
            AppendTailFragment(bunches, chSeq, tail, tailContent);
            chSeq++;
        }

        return bunches;
    }

    /// <summary>
    /// The guid remaps shared by the region-955 content and the tail fragments. The
    /// 2026-10-10d run added the ACTOR remap: the client's ReadContentBlockHeader
    /// rejects a sub-object block whose resolved component belongs to a different actor
    /// than the channel's ("Actor component not in parent actor") — with only the
    /// component guids remapped, the ch19 channel stayed bound to the capture's orphan
    /// pawn while the blocks resolved to the ch4 pawn's components. Remapping the SNA's
    /// actor guid (10341538, at bit 0 of the region content) onto block.Pawn rebinds the
    /// whole ch19 chain to the possessed pawn — matching the genuine semantics where ch19
    /// IS the pawn's own appearance channel — and the storage-component exports (outer =
    /// the actor) then create their components on the possessed pawn as well.
    /// Each captured guid occurs at most once per fragment; absence is fine.
    /// </summary>
    private static void ApplyGuidRemaps(byte[] content, PlayerNetGuidBlock block)
    {
        RemapGuid(content, [Ch19ActorObj, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.Pawn, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.Pawn),
        });
        RemapGuid(content, OwnerCapturedGuid, new FIntrepidNetworkGUID
        {
            ObjectId = block.PlayerController,
            ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.PlayerController),
        });
        RemapGuid(content, [10341540, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.BaseCharacterInfo, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.BaseCharacterInfo),
        });
        RemapGuid(content, [10341542, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.CombatComponent, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.CombatComponent),
        });
        RemapGuid(content, [10341554, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.Appearance, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.Appearance),
        });
    }

    /// <summary>
    /// Append one verbatim tail fragment: the header mirrors the extracted flags exactly
    /// (the GUIDExport partial-initials = init+pme with open=0; 971 = a FULL bunch; the
    /// content = PartialCont/PartialFinal). The exports ride the fragment's own content,
    /// so the header only needs the pme bit - ExplicitHasPme/HasPmeValue set it without
    /// duplicating the export section into the payload.
    /// </summary>
    private static void AppendTailFragment(List<byte[]> bunches, ushort chSeq,
        AppearanceChainTailProbe.TailFragment frag, byte[] content)
    {
        EmitContext context = new()
        {
            Channel = AppearanceChannel,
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

        Ue5BitWriter writer = new(content.Length + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)(frag.ContentBits));
        for (int i = 0; i < frag.ContentBits; i++)
        {
            writer.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        }
        bunches.Add(writer.ToArray());
    }

    /// <summary>
    /// Find the 128-bit captured guid [objLo][objHi=0][sid][rnd] (LSB-first bit order — the
    /// content guids sit at non-byte-aligned bit offsets, so byte-aligned LE searches miss
    /// them) and overwrite it in place with the replacement guid. The probe content is the
    /// fixed verbatim region, so each guid occurs exactly once.
    /// </summary>
    private static void RemapGuid(byte[] content, ulong[] captured, FIntrepidNetworkGUID replacement)
    {
        ulong[] captured32 = [captured[0], 0, captured[1], captured[2]];
        ulong[] repl32 =
        [
            replacement.ObjectId & 0xFFFFFFFFUL,
            replacement.ObjectId >> 32,
            replacement.ServerId,
            replacement.Randomizer,
        ];
        int totalBits = content.Length * 8;
        for (int start = 0; start + 128 <= totalBits; start++)
        {
            bool match = true;
            for (int w = 0; w < 4 && match; w++)
            {
                ulong v = 0;
                for (int i = 0; i < 32; i++)
                {
                    int bit = start + w * 32 + i;
                    v |= (ulong)((content[bit >> 3] >> (bit & 7)) & 1) << i;
                }
                if (v != captured32[w]) { match = false; }
            }
            if (!match) { continue; }
            for (int w = 0; w < 4; w++)
            {
                for (int i = 0; i < 32; i++)
                {
                    int bit = start + w * 32 + i;
                    int b = bit >> 3;
                    if (((repl32[w] >> i) & 1) != 0) { content[b] |= (byte)(1 << (bit & 7)); }
                    else { content[b] &= (byte)~(1 << (bit & 7)); }
                }
            }
            return; // each remapped guid occurs exactly once in the verbatim region
        }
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
