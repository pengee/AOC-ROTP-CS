using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Generative emitters for the ch19 972-983 component-window blocks built as WALK CHAINS
/// (P6-c increment 2). Increment 2a = the CombatInfo block (157 bits), the first chain-framed
/// component converted. Gate AOC_CH19_COMBAT_GENERATIVE.
///
/// The walk-chain grammar (IDA sub_44E4A40 driver + sub_44E6570 walker, r41; live-proven by
/// the r47 open chain and the r72b config roots):
///   payload = [flag 0][SIP visit-ordinal][FProperty::SerializeItem value]
///             [SIP next-ordinal] ... [SIP 0]
/// — the walker's per-entry counter pre-increments, so ordinals strictly ascend; skipped
/// entries keep the CDO defaults (the minimal-chain precedent). The block header is the
/// standard stably-named shape [1 bHasRepLayout][0 bIsActor][128-bit guid][1 bStablyNamed]
/// [SIP NumPayloadBits].
///
/// The CombatInfo chain was solved OFFLINE to uniqueness (r91, Debugging solver: payload
/// 18 bits = flag(1) + SIP(1) + value + SIP(1) leaves exactly ONE parse with our type set):
///   [flag 0][SIP 5][bool false][SIP 0]
/// — visit 5 of the CombatInfo rep layout, one bool, false. (SIP wire layout note: our
/// WriteSip puts the continuation bit FIRST and the 7 value bits after it — an offline 7-bit
/// LSB-group reading double-shifts ordinals, i.e. the phantom "10" vs the true 5; the C#
/// bit-exact-vs-capture test is the arbiter.) The captured block's guid (10341542) maps to
/// block.CombatComponent in ApplyGuidRemaps, and that minted id is already registered by the
/// ch4 pawn opens (SpawnEmitters.BuildPawnExportEntries), so the generated header resolves on
/// the client exactly as the remapped capture does. The block is a SAME-SIZE, BIT-EXACT swap
/// (157 bits) — like the r90 Stats block, the wire is identical to the working replay except
/// the minted guid triple the remap produced anyway.
/// </summary>
public static class ComponentChainEmitter
{
    /// <summary>CombatInfo chain: visit ordinal 5, bool value false (the captured default
    /// character's value; r87's drop test left this block's symptom unassessed — conservatively
    /// re-asserted, never fabricated).</summary>
    public const uint CombatVisit = 5;

    /// <summary>Total generated CombatInfo block size in bits (139-bit header + 18-bit chain).</summary>
    public const int CombatBlockBits = 157;

    /// <summary>Write the complete CombatInfo component block (header + walk chain).</summary>
    public static void WriteCombatInfoBlock(Ue5BitWriter w, ulong combatObjId, uint serverId, uint randomizer)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        w.WriteUInt32((uint)(combatObjId & 0xFFFFFFFF)); // FGuid A = objLo
        w.WriteUInt32((uint)(combatObjId >> 32));        // FGuid B = objHi
        w.WriteUInt32(serverId);                         // FGuid C
        w.WriteUInt32(randomizer);                       // FGuid D
        w.WriteBit(1);                                   // bStablyNamed = 1 (pInit-registered path)
        w.WriteSip(18);                                  // NumPayloadBits

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(CombatVisit);                         // first visit
        w.WriteBit(0);                                   // visit 5: bool false
        w.WriteSip(0);                                   // walk terminator
    }

    /// <summary>ResourceStorage chain: visit ordinal 3 carrying a 5-bit field, value 0b01011
    /// (the r92 offline-unique solve of the captured 22-bit payload; semantics unnamed -
    /// conservatively re-asserted like the Combat bool).</summary>
    public const uint ResourceVisit = 3;
    public const uint ResourceFieldBits = 5;
    public const uint ResourceFieldValue = 0b01011;

    /// <summary>Total generated ResourceStorage block size in bits (269-bit header + 22-bit
    /// chain). The header is the DYNAMIC sub-object form (stably=0): sub-guid + class-guid +
    /// outer-is-actor.</summary>
    public const int ResourceBlockBits = 291;

    /// <summary>
    /// Write the complete ResourceStorage component block (P6-c increment 2b). The object
    /// identity is the cross-route bind contract triple (ResourceStorageBind.CapturedObjId
    /// 10341556|60|1860730596 - the value the ch3 bind creates, the 971 push and the ch3
    /// storage windows TargetStorage, and the OwnerInfo chain all reference; renaming it is
    /// a family task tracked separately). The class guid is ResourceStorageBind.ClassGuid()
    /// = the CLIENT'S deterministic guid for /Script/GameSystemsPlugin.ResourceStorageComponent
    /// (0x9AA9372C55719A2D|0|0 - identical to the captured header and to the 972 pInit
    /// export entry 7 registration), so the AOC_RESOURCE_CLASS_GUID override keeps this
    /// block and the fragA export entry consistent by construction. Same-size bit-exact swap
    /// (291 bits) of the captured block.
    /// </summary>
    public static void WriteResourceBlock(Ue5BitWriter w)
    {
        FIntrepidNetworkGUID cls = ResourceStorageBind.ClassGuid();
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        WriteTriple(w, ResourceStorageBind.CapturedObjId,
            ResourceStorageBind.CapturedServerId, ResourceStorageBind.CapturedRandomizer);
        w.WriteBit(0);                                   // bStablyNamed = 0 (dynamic sub-object)
        w.WriteBit(0);                                   // bDeleted = 0
        WriteTriple(w, cls.ObjectId, cls.ServerId, cls.Randomizer); // ClassNetGUID
        w.WriteBit(1);                                   // bOuterIsActor = 1 (the pawn)
        w.WriteSip(22);                                  // NumPayloadBits

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(ResourceVisit);                       // first visit
        w.WriteBits(ResourceFieldValue, (int)ResourceFieldBits);
        w.WriteSip(0);                                   // walk terminator
    }

    private static void WriteTriple(Ue5BitWriter w, ulong objId, uint serverId, uint randomizer)
    {
        w.WriteUInt32((uint)(objId & 0xFFFFFFFF));
        w.WriteUInt32((uint)(objId >> 32));
        w.WriteUInt32(serverId);
        w.WriteUInt32(randomizer);
    }

    /// <summary>Pawn root-chain constants (r93, increment 2c; structure r52-verified live as
    /// THE fix for the pawn-never-links-PlayerState bug, now re-derived bit-exactly offline:
    /// 477 bits consumed exactly). Visit 1 carries a 52-bit AActor state constant (five
    /// one-bits at offsets 33/34/40/45/50 - no session-dependent bits, verified by scan);
    /// visits 18/21/22 re-assert the pawn self / PlayerState / PlayerController references.</summary>
    public const uint RootVisitSelf = 18;
    public const uint RootVisitPlayerState = 21;
    public const uint RootVisitController = 22;
    public const ulong RootVisit1Value52 = 0x0004210600000000UL;

    /// <summary>Total generated pawn root-chain block size (2 header bits + SIP(477) = 16 +
    /// the 477-bit chain).</summary>
    public const int RootBlockBits = 495;

    /// <summary>
    /// Write the complete pawn root-chain block (the ch19 972 window's FIRST block, [1][1]
    /// actor-root). The three reference values are the minted session ids with their standard
    /// RandomHash construction - identical to what ApplyGuidRemaps produces for the captured
    /// 0x9DCCA2/0x9DCC98/0x9DCC9A family, so the swap is BIT-EXACT and same-size (495 bits).
    /// </summary>
    public static void WritePawnRootBlock(Ue5BitWriter w, ulong pawnObjId, ulong psObjId, ulong pcObjId)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1
        w.WriteBit(1);                                   // bIsActor = 1 (channel actor root)
        w.WriteSip(477);                                 // NumPayloadBits

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(1);                                   // visit 1
        w.WriteBits(RootVisit1Value52, 52);              // AActor state constant (r93)
        w.WriteSip(RootVisitSelf);
        WriteTriple(w, pawnObjId, 60, SpawnEmitters.RandomHash(pawnObjId));
        w.WriteSip(RootVisitPlayerState);
        WriteTriple(w, psObjId, 60, SpawnEmitters.RandomHash(psObjId));
        w.WriteSip(RootVisitController);
        WriteTriple(w, pcObjId, 60, SpawnEmitters.RandomHash(pcObjId));
        w.WriteSip(0);                                   // walk terminator
    }

    /// <summary>One default-character alignment record (r94): the design-encoded int64 key
    /// (0x5429E4xx family - session-independent per the r60/r89 record law) + a u32 flag (1)
    /// + a 128-bit instance guid value. Three of the four default records carry a zero guid;
    /// rec2 carries its captured instance guid (conservative re-assert, same epistemic status
    /// as the r90 stat op tables).</summary>
    public readonly record struct AlignmentRecord(ulong Key, uint Flag, ulong GuidLo, ulong GuidHi);

    /// <summary>The default character's 4 AlignmentInstanceMap records, extracted from the
    /// capture and re-encoded through our own writers (the r90 BaseCharacterStatOps pattern;
    /// r94 solver: keys sit at value bits 32/256/480/704 = exact stride 224, design-scan
    /// verified; 32 + 4x224 + 32 + 8 terminates the block EXACTLY).</summary>
    public static readonly AlignmentRecord[] DefaultAlignmentRecords =
    {
        new(0x5429E45921710000UL, 1, 0UL, 0UL),
        new(0x5429E458E6D70009UL, 1, 0UL, 0UL),
        new(0x5429E51308810000UL, 1, 0x95FB4DF9D8B2FE19UL, 0x6C2B2BD49B1E3958UL),
        new(0x5429E6A793E70000UL, 1, 0UL, 0UL),
    };

    /// <summary>AlignmentComponent rep-layout ordinal (r94 capture) of the serialized
    /// AlignmentInstanceMap. The component's two container properties are marked RepSkip in
    /// the SDK dump yet the map clearly rides the wire - the Dumper tag does not equal the
    /// cooked rep layout (the r89 lesson: cooked layouts, not tags, frame the wire).</summary>
    public const uint AlignmentVisit = 4;

    /// <summary>Total generated AlignmentComponent block size (147-bit header + 977-bit
    /// payload: flag + ordinal + [u32 added][4x224-bit records][u32 removed] + terminator).</summary>
    public const int AlignmentBlockBits = 1_124;

    /// <summary>
    /// Write the complete AlignmentComponent block (P6-c increment 2d). Stably-named header
    /// (the 972 pInit export entry registers this path; the minted id block.AlignmentComponent
    /// is already registered by the ch4 pawn opens); walk chain visit 4 = an FFMap/TMap delta:
    /// [u32 added=4] + 4 x [key64][u32 flag][FGuid 128] + [u32 removed=0]. Same-size bit-exact
    /// swap (1,124 bits).
    /// </summary>
    public static void WriteAlignmentBlock(Ue5BitWriter w, ulong alignmentObjId, uint serverId, uint randomizer)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        WriteTriple(w, alignmentObjId, serverId, randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1
        w.WriteSip(977);                                 // NumPayloadBits

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(AlignmentVisit);
        w.WriteUInt32((uint)DefaultAlignmentRecords.Length);
        foreach (AlignmentRecord r in DefaultAlignmentRecords)
        {
            w.WriteUInt64(r.Key);
            w.WriteUInt32(r.Flag);
            w.WriteUInt64(r.GuidLo);
            w.WriteUInt64(r.GuidHi);
        }
        w.WriteUInt32(0);                                // removed count
        w.WriteSip(0);                                   // walk terminator
    }

    // ---- P6-c increment 3a: the 972 pInit export head (window bits [0..4,209)) ----------------

    /// <summary>Export path checksums (per path, per class - the client verifies them at
    /// first guid resolution, 2026-10-10i CHECKSUM LAW; captured values ride the replay and
    /// are live-proven, so the emitter re-asserts them verbatim as named grammar constants).
    /// Full head decode r95: [bit0=0][NumGUIDs=8 u32][8 recursive entries], consuming
    /// EXACTLY 4,209 bits (entry 7's two-level outer chain runs to the boundary - no other
    /// content lives in the head).</summary>
    public const int PInitHeadBits = 4_209;

    /// <summary>The capture's shared sid/randomizer for the STATIC registration family
    /// (ApplyGuidRemaps keeps OwnerInfo on this triple - it is NOT session-minted; the ch19
    /// open's upfront Ch19StorageExports registration uses the same value).</summary>
    public const uint Ch19StaticServerId = 60;
    public const uint Ch19StaticRandomizer = 1_860_730_596;
    public const ulong OwnerInfoStaticObj = 10_341_544;

    /// <summary>The client's deterministic path-mint guid for /Script/GameSystemsPlugin
    /// (AssetStrings.GmCommandOuter - the same package object the GmCommands chain carries).</summary>
    public const ulong GameSystemsPluginObj = 158_953_490_572_197_689UL;

    private static ExportEntry StaticPluginEntry() => new()
    {
        Guid = FIntrepidNetworkGUID.FromU64(GameSystemsPluginObj),
        HasPath = true,
        NoLoad = false,
        HasChecksum = true, // wire flags byte 0x05 - checksum bit set, value 0
        Path = "/Script/GameSystemsPlugin",
        Checksum = 0,
        Outer = null, // explicit 128-bit null terminator
    };

    /// <summary>The pawn-as-outer entry: guid triple only, flags byte 0x06 (noLoad +
    /// checksum bits set, hasPath = 0 - nothing follows the flags byte). The triple is the
    /// MINTED pawn self-reference [block.Pawn | 60 | RandomHash(pawn)] - exactly the value
    /// ApplyGuidRemaps produces for the captured 10341538 family.</summary>
    public static ExportEntry PawnOuterEntry(ulong pawnObjId) => new()
    {
        Guid = new FIntrepidNetworkGUID
        {
            ObjectId = pawnObjId, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(pawnObjId),
        },
        HasPath = false,
        NoLoad = true,
        HasChecksum = true,
    };

    private static ExportEntry ComponentPathEntry(ulong objId, uint randomizer,
        string path, uint checksum, ExportEntry pawnOuter)
        => new()
        {
            Guid = new FIntrepidNetworkGUID
            {
                ObjectId = objId, ServerId = 60, Randomizer = randomizer,
            },
            HasPath = true,
            NoLoad = true,
            HasChecksum = true,
            Path = path,
            Checksum = checksum,
            Outer = pawnOuter,
        };

    /// <summary>
    /// Write the complete ch19 972 pInit export head (P6-c increment 3a): the eight recursive
    /// export entries registering the pawn's components under the MINTED session ids (sid 60,
    /// RandomHash randomizers - the exact values ApplyGuidRemaps writes into the replay), the
    /// static OwnerInfo triple (un-remapped by design), and entry 7's two-level class
    /// registration ResourceStorageComponent -> /Script/GameSystemsPlugin under the client's
    /// deterministic path-mint guids (sid/rnd 0). Same-size BIT-EXACT swap (4,209 bits): the
    /// replay's remapped head bytes are reproduced entry-for-entry by PackageMapExporter, the
    /// ch4-proven writer of this very grammar (IDA sub_42740F0).
    /// </summary>
    public static void WritePInitExportHead(Ue5BitWriter w, PlayerNetGuidBlock block)
    {
        ExportEntry pawn = PawnOuterEntry(block.Pawn);
        ExportEntry[] entries =
        {
            ComponentPathEntry(block.AlignmentComponent, SpawnEmitters.RandomHash(block.AlignmentComponent),
                "AlignmentComponent", 0x3FBD829C, pawn),
            ComponentPathEntry(block.BaseCharacterInfo, SpawnEmitters.RandomHash(block.BaseCharacterInfo),
                "BaseCharacterInfo", 0xAFF9746F, pawn),
            ComponentPathEntry(block.CombatComponent, SpawnEmitters.RandomHash(block.CombatComponent),
                "CombatInfo", 0xB9F1A7BC, pawn),
            ComponentPathEntry(block.AbilityComponent, SpawnEmitters.RandomHash(block.AbilityComponent),
                "AbilityComponent", 0x9E63AE5C, pawn),
            ComponentPathEntry(block.StatsComponent, SpawnEmitters.RandomHash(block.StatsComponent),
                "StatsComponent", 0xF04938D2, pawn),
            // OwnerInfo stays on the capture's static triple - ApplyGuidRemaps deliberately
            // does NOT rewrite it (the ch19 upfront registration owns this id).
            ComponentPathEntry(OwnerInfoStaticObj, Ch19StaticRandomizer,
                "OwnerInfo", 0xF05C630D, pawn),
            ComponentPathEntry(block.Appearance, SpawnEmitters.RandomHash(block.Appearance),
                "Character Appearance", 0x864DDE37, pawn),
            new()
            {
                Guid = ResourceStorageBind.ClassGuid(), // 0x9AA9372C55719A2D | 0 | 0
                HasPath = true,
                NoLoad = false,
                HasChecksum = true,
                Path = "ResourceStorageComponent",
                Checksum = 0xF3927CCD,
                Outer = StaticPluginEntry(),
            },
        };
        PackageMapExporter.WriteExportSection(w, entries);
    }
}
