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

    // ---- P6-c increment 3c: the OwnerInfo + Appearance component blocks ---------------------
    //
    // Geometry from the v80/v81b client-verified window (window-absolute):
    //   OwnerInfo   [80,744 .. 81,357)  = 147-bit stably header + 466-bit walk chain
    //   Appearance  [81,357 .. 82,153)  = 147-bit stably header + 649-bit walk chain
    // Both are same-size BIT-EXACT swaps of the remapped replay (the r90/r94 discipline:
    // offline decode re-encoded through our own writers, arbitrated by the window bit-identity
    // test). Leaf tables from the v81b walk capture (r96): Owner = WeaponSkillLineId x2
    // (rep ordinals 63/65) + ResourceContainers (66, first true visit ordinal 63 - the
    // phantom-126 reading halved); Appearance = AppearanceIDs (rep ordinal 3, v81b WALK
    // exp=3) with four 152-bit elements @payload 33/185/337/489, CNT chain 2..4, SIP-0
    // terminator @641..649 = payload end EXACT.

    /// <summary>OwnerInfo chain constants (r96 decode of the 466-bit payload). Visit 63 is a
    /// pair of u32 design-family values; visit 65 a packed name record ("Weapon_1H_Scepter"
    /// as one 8-bit group per char: bit0 = SIP continuation, bits 1..7 = char; the capture's
    /// length field says 36, the body carries 17 chars + NUL); visit 66 = ResourceContainers,
    /// an FFMap-delta-shaped header (two count reads, the first in the client's NON-MINIMAL
    /// two-group SIP form 0x03 0x00 - a bare minimal SIP(1) = 0x02 lands ONE BIT early and
    /// desyncs everything after, verified offline) followed by the bind-contract storage
    /// triple [10341556|60|1860730596] (the same static value WriteResourceBlock's header and
    /// the ch3 bind use - never remapped) and the inner/outer walk terminators.</summary>
    public const uint OwnerVisitSkillLineA = 63;
    public const uint OwnerVisitSkillLineB = 65;
    public const uint OwnerVisitResourceContainers = 66;
    public const uint SkillLineAField0 = 0xB7FF0E43;
    public const uint SkillLineAId = 0x5429E6F8;              // design family (r60 record law)
    public const uint SkillLineBNameLen = 36;                 // capture's name-slot length
    public const string SkillLineBName = "Weapon_1H_Scepter"; // the possessed weapon's line
    public const int OwnerSkillLineBZeroTailBits = 33;        // conservative zero tail (r92 epistemic status)

    /// <summary>Total generated OwnerInfo block size (147-bit header + 466-bit chain).</summary>
    public const int OwnerBlockBits = 613;

    /// <summary>
    /// Write the complete OwnerInfo component block (P6-c increment 3c). Stably-named header
    /// on the STATIC triple (the pInit head entry 5 registers "OwnerInfo" on 10341544 and
    /// ApplyGuidRemaps deliberately never rewrites it - the ch19 upfront registration owns
    /// the id). Same-size bit-exact swap (613 bits).
    /// </summary>
    public static void WriteOwnerInfoBlock(Ue5BitWriter w)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        WriteTriple(w, OwnerInfoStaticObj, Ch19StaticServerId, Ch19StaticRandomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1
        w.WriteSip(466);                                 // NumPayloadBits

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(OwnerVisitSkillLineA);
        w.WriteUInt32(SkillLineAField0);
        w.WriteUInt32(SkillLineAId);
        w.WriteSip(OwnerVisitSkillLineB);
        w.WriteUInt32(SkillLineBNameLen);
        foreach (char c in SkillLineBName)               // packed-char groups (cont=0)
        {
            w.WriteBits((uint)c << 1, 8);
        }
        w.WriteBits(0, 8);                               // NUL group
        w.WriteBits(0, OwnerSkillLineBZeroTailBits);     // zero tail (conservative re-assert)
        w.WriteSip(OwnerVisitResourceContainers);
        w.WriteBits(0x03, 8);                            // count 1, NON-MINIMAL two-group SIP
        w.WriteBits(0x00, 8);                            //   (0x03: cont=1, val bit0=1) + 0x00
        w.WriteSip(1);                                   // second delta count read
        WriteTriple(w, ResourceStorageBind.CapturedObjId,
            ResourceStorageBind.CapturedServerId, ResourceStorageBind.CapturedRandomizer);
        w.WriteSip(0);                                   // containers inner-walk terminator
        w.WriteSip(0);                                   // outer walk terminator
    }

    /// <summary>One default-character AppearanceIDs record (r96): the shared 64-bit table key
    /// + an opaque 32-bit field (the capture's per-record value X) + the design id
    /// (0x5429E5xx family, r53-E) + three 8-bit trailing fields. Semantics conservatively
    /// re-asserted per the r90/r94 precedent; the bit-identity test is the arbiter.</summary>
    public readonly record struct AppearanceIdRecord(
        ulong Key, uint FieldA, uint DesignId, byte B0, byte B1, byte B2);

    /// <summary>The default character's four AppearanceIDs records, decoded from the capture
    /// (elements @payload 33/185/337/489, stride 152) and re-encoded through our writers.</summary>
    public static readonly AppearanceIdRecord[] DefaultAppearanceIdRecords =
    {
        new(0x244FC238C1D3A8B5UL, 0xD93F0004, 0x5429E585, 0x00, 0x01, 0x04),
        new(0x244FC238C1D3A8B5UL, 0x59040156, 0x5429E50C, 0x00, 0x02, 0x06),
        new(0x244FC238C1D3A8B5UL, 0x5907017C, 0x5429E50C, 0x00, 0x05, 0x08),
        new(0x244FC238C1D3A8B5UL, 0x590A01A2, 0x5429E50C, 0x00, 0x06, 0x00),
    };

    /// <summary>AppearanceComponent rep-layout ordinal (v81b WALK exp) of the AppearanceIDs
    /// fast-array.</summary>
    public const uint AppearanceVisit = 3;

    /// <summary>Total generated Character Appearance block size (147-bit header + 649-bit
    /// chain: flag + ordinal + [SIP 2][SIP 0][SIP 1] delta header + 4 x 152-bit records + SIP 0).</summary>
    public const int AppearanceBlockBits = 796;

    /// <summary>
    /// Write the complete Character Appearance component block (P6-c increment 3c).
    /// Stably-named header (the 972 pInit entry registers "Character Appearance"; the minted
    /// block.Appearance is registered by the ch4 pawn opens - exactly what ApplyGuidRemaps
    /// produces for the captured 10341554 family). Same-size bit-exact swap (796 bits).
    /// </summary>
    public static void WriteAppearanceBlock(Ue5BitWriter w, ulong appearanceObjId, uint serverId, uint randomizer)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        WriteTriple(w, appearanceObjId, serverId, randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1
        w.WriteSip(649);                                 // NumPayloadBits

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(AppearanceVisit);
        w.WriteSip(2); w.WriteSip(0); w.WriteSip(1);     // fast-array delta header (v81b CNT)
        foreach (AppearanceIdRecord r in DefaultAppearanceIdRecords)
        {
            w.WriteUInt64(r.Key);
            w.WriteUInt32(r.FieldA);
            w.WriteUInt32(r.DesignId);
            w.WriteBits(r.B0, 8);
            w.WriteBits(r.B1, 8);
            w.WriteBits(r.B2, 8);
        }
        w.WriteSip(0);                                   // walk terminator (payload end EXACT)
    }

    /// <summary>W10 (2026-12-13) THE REPINT TRIGGER BLOCK (gated, AOC_W10_SAI2_DELTA): a second
    /// Appearance-targeted content block writing SharedAppearanceInfoId via the walk chain:
    /// [1][0][triple][1][SIP 81][flag 0][SIP 4][u64 guid][SIP 0]. Visit 4 = the SAII Guid leaf
    /// (r125 LIVE law: handle 4 = SAII.Guid 64b; handle 6 = its FName third member - FATAL to
    /// write raw). When the value DIFFERS from the component's current SAII guid the client fires
    /// OnRep_SharedAppearanceInfo (exec stub sub_474E330 -> vtbl+1376 = sub_5FF2F10): gate
    /// sub_56F0E70 roles {3,0} sets the +0x200 flag, then sub_5FF9160 rebuilds from the 64-byte
    /// @0x4E0 struct - design table 0x30FB117541C5ABD -> embedded map -> slot by the MIRROR bytes
    /// (comp+0x782 gender / +0x783 race) -> mesh-set rebuild (sub_5F54A00). THE INITIAL-STATE LAW
    /// this exploits: initial property writes apply SILENTLY (no OnRep - the r124/W6d preset rode
    /// the initial bunch and was inert BY DESIGN); a second write of a CHANGED value is a real
    /// delta and DOES notify. Rider: the rebuild re-logs 'found for MeshSet' lines - the W6
    /// discriminator - so this block doubles as the proof the OnRep->rebuild chain runs in our
    /// client at all.</summary>
    public static void WriteAppearanceSai2Block(Ue5BitWriter w, ulong sai2Guid, ulong appearanceObjId, uint serverId, uint randomizer)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        WriteTriple(w, appearanceObjId, serverId, randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1
        w.WriteSip(81);                                  // NumPayloadBits = 1 + 8 + 64 + 8
        w.WriteBit(0);                                   // chain flag
        w.WriteSip(4);                                   // SAII Guid leaf (walk visit 4)
        w.WriteUInt64(sai2Guid);
        w.WriteSip(0);                                   // walk terminator (payload end EXACT)
    }

    // ---- P6-c increment 3e: AbilityComponent block (window [9,000..23,038)) -------------------

    /// <summary>AbilityComponent rep-layout ordinal (v81b WALK) of the KnownAbilities
    /// fast-array delta.</summary>
    public const uint AbilityVisitKnownAbilities = 3;

    /// <summary>THE KNOWN-COUNT FIELD (r122b - the Mage live run's correction). A RAW 16-bit
    /// little-endian count of the KnownAbilities entries, written right after the visit ordinal
    /// (payload bits 9..24). The v81b trace shows the walk entering at bit 9 and the first
    /// element ordinal read at bit 25 - a 16-bit NON-SIP read consumed bits 9..24 at a site the
    /// count-BPs don't cover, and the client then read EXACTLY 57 [ordinal][guid] pairs:
    /// 0x39 0x00 = u16 57 = the Bard known count. r97 misread the transcribed bytes as a
    /// "non-minimal two-group SIP(28)" (the same misread as the OwnerInfo "SIP(1)" over its
    /// u16 2); re-emitting the constant for a 98-entry Mage stream made the client consume 57
    /// of 98 entries and die with "ReceiveProperties_r: ... Array Property Improperly
    /// Terminated - Property=KnownAbilities" (run 2, 2026-12-09). The mid-section group count
    /// is the same raw-u16 shape in the second array (already profile-parameterized).
    /// Geometry is UNCHANGED (16 bits either way) - only the VALUE is now profile-derived.</summary>
    public static uint AbilityKnownCount => (uint)World.ArchetypeProfile.Current.KnownAbilitiesIds.Count;

    /// <summary>Phase 1: the 57 KnownAbilities design ids (v81b walk nodes 2/3; 0x5429E4xx-
    /// E8xx design family per the r53-E rule, plus four 52-bit foreign-domain entries).
    /// r122: the data MOVED to World.ArchetypeProfile.Bard (KnownAbilitiesIds); this is the
    /// Bard compatibility view - the writer reads ArchetypeProfile.Current.</summary>
    public static IReadOnlyList<ulong> AbilityKnownDesignIds => World.ArchetypeProfile.Bard.KnownAbilitiesIds;

    /// <summary>Phase 2 anchor (v81b node 38): the keyed-walk root design id; in the default
    /// bard state this equals AbilityKnownDesignIds[0].</summary>
    public static ulong AbilityGroupRootDesignId => World.ArchetypeProfile.Current.GroupRootDesignId;

    /// <summary>Phase 2 (v81b nodes 39/40/41): the shared 64-bit group tag written before
    /// every group's nine-bit flag (constant, 58 occurrences).</summary>
    public const ulong AbilityGroupTag = 0x198CB7F1DD552CB7UL;

    /// <summary>Phase 2: the nine-bit per-group flag value (constant 1).</summary>
    public const uint AbilityGroupFlag = 1;

    /// <summary>Phase 2: the 57 per-group design-id values (= KnownAbilitiesIds[1..] plus the
    /// inserted 0x5429E5C62C110001; written group_k after the k-th group tag). r122: the data
    /// MOVED to World.ArchetypeProfile.Bard (GroupAbilityIds); Bard compatibility view.</summary>
    public static IReadOnlyList<ulong> AbilityGroupDesignIds => World.ArchetypeProfile.Bard.GroupAbilityIds;

    /// <summary>Total generated AbilityComponent block size: 147-bit header + 13,891-bit
    /// counted-walk payload (57 known ids, S0, S6 + 16-bit group count 58, S1 root, 58 tagged
    /// groups, S0 S0 terminators). v81b-anchored: all 235 count reads + 231 leaf positions
    /// verified against the capture; the model reproduces the payload with ZERO bit diff.
    /// r122 C2: the BARD PIN - equals <see cref="KnownAbilityBlockBits"/>(57, 57) exactly.</summary>
    public const int AbilityBlockBits = 14_038;

    /// <summary>Width of a <see cref="Aoc.Protocol.Wire.Ue5BitWriter.WriteSip"/> encoding:
    /// 8-bit groups, 7 value bits, continuation = LSB.</summary>
    public static int SipBitWidth(ulong value)
    {
        int bits = 8;
        while ((value >>= 7) > 0) { bits += 8; }
        return bits;
    }

    /// <summary>
    /// r122 C2 THE ABILITY BLOCK GEOMETRY LAW - counted-walk payload bits for N KnownAbilities
    /// ids and M tagged group ids, exactly as <see cref="WriteAbilityBlock"/> emits:
    /// [chain flag 1][SIP visit][16-bit RAW u16 knownCount N (r122b; Bard 57)]
    /// + per known k: [SIP(k)][u64]
    /// + [SIP(0)][SIP(6)][16 group-count M+1][SIP(1)][u64 root]
    /// + per group: [SIP(3k+2)][tag64][SIP(3k+3)][flag9][SIP(3k+4)][u64]  (counts ascend by 3,
    ///   crossing 128 at group 42 - 15 groups pay 16-bit counts)
    /// + tail group: [SIP][tag64][SIP][flag9] (no id) + [SIP(0)][SIP(0)].
    /// Bard (57,57): 25 + 4104 + 104 + 9537 + 105 + 16 = 13,891 - the v81b anchor EXACT.
    /// </summary>
    public static int KnownAbilitiesPayloadBits(int knownCount, int groupCount)
    {
        long bits = 1 + SipBitWidth(AbilityVisitKnownAbilities) + 16;
        for (int k = 1; k <= knownCount; k++) { bits += SipBitWidth((ulong)k) + 64; }
        bits += SipBitWidth(0) + SipBitWidth(6) + 16 + SipBitWidth(1) + 64;
        ulong c = 2;
        for (int k = 0; k < groupCount; k++)
        {
            bits += SipBitWidth(c++) + 64 + SipBitWidth(c++) + 9 + SipBitWidth(c++) + 64;
        }
        bits += SipBitWidth(c++) + 64 + SipBitWidth(c++) + 9;    // the no-id tail group
        bits += SipBitWidth(0) + SipBitWidth(0);
        return (int)bits;
    }

    /// <summary>Whole AbilityComponent block size for a shape: 2 flags + 128 triple +
    /// 1 stablyNamed + SIP(payload) + payload. Bard: 131 + 16 + 13,891 = 14,038.</summary>
    public static int KnownAbilityBlockBits(int knownCount, int groupCount)
    {
        int payload = KnownAbilitiesPayloadBits(knownCount, groupCount);
        return 131 + SipBitWidth((ulong)payload) + payload;
    }

    /// <summary>
    /// Write the complete AbilityComponent block (P6-c increment 3e). Stably-named header on
    /// the minted block.AbilityComponent (ApplyGuidRemaps' captured 10341564 -> minted form);
    /// payload = the KnownAbilities delta walk re-encoded through our writers from the named
    /// design-id tables. Same-size bit-exact swap (14,038 bits).
    /// </summary>
    public static void WriteAbilityBlock(Ue5BitWriter w, ulong abilityObjId, uint serverId, uint randomizer)
    {
        // r122: the active archetype profile (B-pinned to Bard; bind once for stability mid-write).
        World.ArchetypeProfile p = World.ArchetypeProfile.Current;
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        WriteTriple(w, abilityObjId, serverId, randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1
        // r122 C2: NumPayloadBits COMPUTED from the profile shape (law-form; Bard = 13,891)
        w.WriteSip((ulong)KnownAbilitiesPayloadBits(p.KnownAbilitiesIds.Count, p.GroupAbilityIds.Count));

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(AbilityVisitKnownAbilities);
        w.WriteBits(AbilityKnownCount, 16);              // r122b: RAW u16 known count (Bard 0x0039 = 57)

        // Phase 1: KnownAbilities delta - counts 1..57, each followed by its design id.
        for (int k = 0; k < p.KnownAbilitiesIds.Count; k++)
        {
            w.WriteSip((uint)(k + 1));
            w.WriteUInt64(p.KnownAbilitiesIds[k]);
        }

        w.WriteSip(0);                                   // S0: KnownAbilities terminator
        w.WriteSip(6);                                   // node-4 outer count
        w.WriteBits((uint)p.GroupAbilityIds.Count + 1, 16); // group count (58)
        w.WriteSip(1);                                   // node-38 anchor count
        w.WriteUInt64(AbilityGroupRootDesignId);

        // Phase 2: tagged groups. Counts ascend 2..174; each full group writes
        // [tag64][flag9][designId64]; the 58th group = [tag64][flag9] (no design id).
        ulong c = 2;
        for (int k = 0; k < p.GroupAbilityIds.Count; k++)
        {
            w.WriteSip(c++);
            w.WriteUInt64(AbilityGroupTag);
            w.WriteSip(c++);
            w.WriteBits(AbilityGroupFlag, 9);
            w.WriteSip(c++);
            w.WriteUInt64(p.GroupAbilityIds[k]);
        }

        w.WriteSip(c++);                                 // 58th group: tag + flag only
        w.WriteUInt64(AbilityGroupTag);
        w.WriteSip(c++);
        w.WriteBits(AbilityGroupFlag, 9);
        w.WriteSip(0);                                   // node-41 terminator
        w.WriteSip(0);                                   // node-42 terminator (payload end EXACT)
    }

    // ---- P6-c increment 3d: BaseCharacterInfo block (window [5,828..8,843)) --------------------

    /// <summary>v81b-named visit ordinals of the replicated UCharacterInfo-family properties
    /// (walk table rows 1-6). The bool values are the capture's spawn-time state.</summary>
    public const uint BaseCharVisitFrames = 12;
    public const uint BaseCharFramesValue = 60;
    public const uint BaseCharVisitIsPhasedOut = 19;
    public const uint BaseCharVisitReadyToPhaseIn = 20;
    public const uint BaseCharVisitHasBeenPossessed = 22;
    public const uint BaseCharVisitOrgsAtWarToast = 25;
    public const uint BaseCharVisitWorldAttunements = 58;
    public const bool BaseCharIsPhasedOut = true;
    public const bool BaseCharReadyToPhaseIn = false;
    public const bool BaseCharHasBeenPossessed = true;
    public const bool BaseCharOrgsAtWarToast = true;

    /// <summary>WorldAttunements prelude: [u16 1][SIP 1][u16 1][SIP 1][u8 1] + three nested
    /// walk-terminating SIP(0)s (v81b CNTA idx=71/72, WALK exp=1 pair, terminators @141..165).
    /// The native struct's exact semantics stay a documented open item; the wire form is
    /// v81b-anchored and bit-exact.</summary>
    public const ushort BaseCharAttunementStructMask = 0x0001;
    public const uint BaseCharAttunementMemberOrdinal = 1;
    public const byte BaseCharAttunementIndex0 = 1;

    /// <summary>Bit width of the WorldAttunements opaque state blob that follows the nested
    /// terminators (payload 165..2,868).</summary>
    public const int BaseCharAttunementBlobBits = 2_703;

    /// <summary>WorldAttunements opaque state blob (increment 3d): the 2,703-bit region
    /// after the nested-walk terminators, consumed by the client's native struct serialize
    /// (the v81b-instrumented reads end at 165). Stored as the set of one-bit indices
    /// (353 entries, r70b sparse precedent); semantics = the default character's per-block
    /// attunement state (documented open semantic item; the indices show a ~92-bit periodic
    /// record structure).</summary>
    public static readonly ushort[] BaseCharAttunementOneBits =
    {
        2, 3, 4, 5, 7, 9, 10, 11, 12, 16, 18, 21,
        23, 24, 25, 27, 118, 119, 120, 122, 150, 182, 183, 184,
        185, 191, 209, 214, 216, 218, 219, 220, 221, 226, 227, 228,
        229, 231, 234, 235, 236, 237, 240, 242, 247, 249, 251, 262,
        297, 321, 322, 325, 327, 328, 330, 334, 335, 336, 337, 338,
        340, 342, 345, 346, 347, 348, 351, 353, 358, 360, 362, 372,
        373, 404, 408, 411, 418, 428, 429, 430, 431, 432, 433, 434,
        435, 438, 439, 440, 441, 443, 444, 445, 446, 447, 449, 452,
        453, 456, 457, 458, 459, 462, 464, 469, 471, 473, 485, 516,
        519, 594, 596, 627, 629, 630, 633, 634, 639, 641, 649, 650,
        651, 652, 654, 655, 657, 658, 660, 661, 665, 666, 668, 670,
        673, 676, 678, 679, 680, 681, 684, 686, 691, 693, 695, 706,
        707, 737, 738, 740, 741, 816, 817, 818, 850, 851, 852, 930,
        959, 961, 962, 963, 967, 972, 974, 984, 985, 988, 990, 991,
        993, 994, 998, 999, 1001, 1003, 1006, 1009, 1011, 1012, 1013, 1014,
        1017, 1019, 1024, 1026, 1028, 1038, 1041, 1071, 1072, 1073, 1074, 1150,
        1152, 1181, 1182, 1183, 1184, 1185, 1260, 1261, 1263, 1297, 1373, 1374,
        1403, 1408, 1416, 1418, 1426, 1427, 1428, 1430, 1434, 1435, 1437, 1438,
        1442, 1443, 1445, 1447, 1450, 1453, 1455, 1456, 1457, 1458, 1461, 1463,
        1468, 1470, 1472, 1482, 1484, 1485, 1515, 1519, 1594, 1595, 1596, 1625,
        1626, 1630, 1632, 1633, 1634, 1635, 1636, 1637, 1640, 1649, 1651, 1652,
        1653, 1654, 1655, 1657, 1659, 1660, 1664, 1665, 1667, 1669, 1672, 1675,
        1677, 1678, 1679, 1680, 1683, 1685, 1690, 1692, 1694, 1704, 1705, 1706,
        1707, 1738, 1741, 1819, 1847, 1849, 1852, 1926, 1930, 1959, 1960, 1963,
        1965, 1971, 1973, 1981, 1983, 1984, 1986, 1989, 1990, 1992, 1993, 1997,
        1998, 2000, 2002, 2005, 2008, 2010, 2011, 2012, 2013, 2016, 2018, 2023,
        2025, 2027, 2038, 2041, 2069, 2070, 2071, 2074, 2148, 2149, 2152, 2180,
        2183, 2185, 2261, 2263, 2291, 2292, 2294, 2297, 2370, 2372, 2374, 2404,
        2405, 2408, 2482, 2483, 2485, 2513, 2515, 2516, 2519, 2592, 2593, 2594,
        2596, 2625, 2626, 2627, 2630,
    };

    /// <summary>Total generated BaseCharacterInfo block size: 147-bit header + 2,868-bit
    /// chain (Frames u32 + four bools + the WorldAttunements struct head + terminators + the
    /// 2,703-bit attunement blob). Verified ZERO bit diff against the capture payload.</summary>
    public const int BaseCharBlockBits = 3_015;

    /// <summary>
    /// Write the complete BaseCharacterInfo block (P6-c increment 3d). Stably-named header on
    /// the minted block.BaseCharacterInfo (ApplyGuidRemaps' captured 10341540 -> minted form);
    /// payload = the v81b-anchored walk chain re-encoded through our writers. Same-size
    /// bit-exact swap (3,015 bits).
    /// </summary>
    public static void WriteBaseCharBlock(Ue5BitWriter w, ulong baseCharObjId, uint serverId, uint randomizer)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(0);                                   // bIsActor = 0
        WriteTriple(w, baseCharObjId, serverId, randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1
        w.WriteSip(2_868);                               // NumPayloadBits

        w.WriteBit(0);                                   // chain flag
        w.WriteSip(BaseCharVisitFrames);
        w.WriteUInt32(BaseCharFramesValue);
        w.WriteSip(BaseCharVisitIsPhasedOut);
        w.WriteBit(BaseCharIsPhasedOut ? 1 : 0);
        w.WriteSip(BaseCharVisitReadyToPhaseIn);
        w.WriteBit(BaseCharReadyToPhaseIn ? 1 : 0);
        w.WriteSip(BaseCharVisitHasBeenPossessed);
        w.WriteBit(BaseCharHasBeenPossessed ? 1 : 0);
        w.WriteSip(BaseCharVisitOrgsAtWarToast);
        w.WriteBit(BaseCharOrgsAtWarToast ? 1 : 0);

        w.WriteSip(BaseCharVisitWorldAttunements);
        w.WriteBits(BaseCharAttunementStructMask, 16);
        w.WriteSip(BaseCharAttunementMemberOrdinal);
        w.WriteBits(BaseCharAttunementStructMask, 16);
        w.WriteSip(BaseCharAttunementMemberOrdinal);
        w.WriteBits(BaseCharAttunementIndex0, 8);
        w.WriteSip(0);                                   // nested terminators x3
        w.WriteSip(0);
        w.WriteSip(0);

        // WorldAttunements opaque state blob from the sparse one-bit index table.
        int written = 0;
        foreach (int idx in BaseCharAttunementOneBits)
        {
            for (; written < idx; written++)
            {
                w.WriteBit(0);
            }

            w.WriteBit(1);
            written++;
        }

        for (; written < BaseCharAttunementBlobBits; written++)
        {
            w.WriteBit(0);
        }
    }
}
