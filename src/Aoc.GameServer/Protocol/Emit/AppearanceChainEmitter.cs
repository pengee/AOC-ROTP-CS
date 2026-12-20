using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

//TODO: Consolidate object definitions
public sealed class AppearanceSubObjects(ulong id, string path, uint checksum = 0, bool noLoad = true)
{
    public readonly ulong  Id       = id;
    public readonly string Path     = path;
    public readonly uint   Checksum = checksum;
    public readonly bool   NoLoad   = noLoad;

    public bool HasPath() => !string.IsNullOrEmpty(Path);
    public bool HasChecksum() => checksum >= 0;

    // The 5 ch19-local sub-objects the ch19 open registers UPFRONT (the static captured
    // guids; the SIXTH registration - Character Appearance under the per-spawn
    // block.Appearance guid - is added dynamically in BuildChain). 2026-10-11a: the
    // component's creation OWNERSHIP moved to this chain: the live replay-vs-generative
    // comparison proved the ch4-pre-created component NEVER ACTIVATES (the
    // initial-section notify for SharedAppearanceInfoId is silent when the object
    // pre-exists), while the ch19 stably-named block creating the component FRESH makes
    // the notify fire, drive the setup copy, and activate it (the MergedMesh then
    // builds - proven in the replay session). The appearance registration = the NoLoad
    // path form (NOT a creation); the creation happens when the region's morph block
    // references the guid. The checksums = 0 per the 2026-10-10i CHECKSUM LAW (the
    // client verifies a declared checksum at FIRST guid resolution and disconnects on
    // mismatch; only the verbatim tail bytes carry real ones). BaseCharacterInfo
    // 10341540 / CombatInfo 10341542: the content blocks referencing them are remapped
    // onto the ch4 pawn's block guids, which THIS chain's export bunch registers (see
    // the blockComponents note in BuildChain) - their capture-form guids never appear
    // as exports here.
    public static AppearanceSubObjects[] GetAppearanceSubObjects = new[]
    {
        // The archetype = the PAWN'S CDO (guid 0x817231B97E0AE84B = 9327572450991073355 =
        // SpawnEmitters.PawnArchetypeObj - the same guid the ch4 exports carry; the
        // replay-fed session's log proved the genuine leaf form: "RegisterNetGUIDFromPath_
        // Client: ObjectId: 9327572450991073355, PathName: Default__PlayerPawn_C, OuterGUID:
        // ObjectId: 9839620482321143831" -> "InternalLoadObject loaded PlayerPawn_C /Game/
        // ThirdPersonCPP/Blueprints/PlayerPawn.Default__PlayerPawn_C"). The genuine leaf =
        // the SHORT package name + a REAL outer guid (the package object, whose registered
        // path composes the full resolution) - NOT the full path with a null outer (both of
        // which resolved NULL on the client). noLoad: false.
        new AppearanceSubObjects(SpawnEmitters.PawnArchetypeObj, "Default__PlayerPawn_C", 0, false),
        new AppearanceSubObjects(9839620482321143831UL, "/Game/ThirdPersonCPP/Blueprints/PlayerPawn", 0, false),
        //
        new AppearanceSubObjects(10341544, "OwnerInfo"),
        new AppearanceSubObjects(10341546, "BackpackComponent"),
        new AppearanceSubObjects(10341548, "EquipmentComponent"),
        new AppearanceSubObjects(10341550, "QuestStorageComponent"),
        new AppearanceSubObjects(10341552, "RewardStorageComponent"),
        // 2026-10-24 (r40): the r51 NoLoad entry for 10341556 REMOVED - see
        // Ch19StorageExports; ResourceStorageBind's creation block is the sole binder.
        // The SIXTH registration = "Character Appearance" under the per-spawn
        // block.Appearance guid (2026-10-11a: the creation-ownership move - see the
        // Ch19StorageExports note). NoLoad path registration only; the region's
        // stably-named morph block creates the component FRESH, which is what makes
        // the initial-section notify fire and the component activate. Checksum 0
        // (the 2026-10-10i law). The tail's verbatim 972-bundle re-registers the
        // same guid/path/outer - a consistent no-op.
        new AppearanceSubObjects(10341554, "Character Appearance"),
        //new AppearanceSubObjects(10341540, "BaseCharacterInfo", 0),
        //new AppearanceSubObjects(10341542, "CombatInfo", 0),
    };
}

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

    // The 5 ch19-local sub-objects the ch19 open registers UPFRONT (the static captured
    // guids; the SIXTH registration - Character Appearance under the per-spawn
    // block.Appearance guid - is added dynamically in BuildChain). 2026-10-11a: the
    // component's creation OWNERSHIP moved to this chain: the live replay-vs-generative
    // comparison proved the ch4-pre-created component NEVER ACTIVATES (the
    // initial-section notify for SharedAppearanceInfoId is silent when the object
    // pre-exists), while the ch19 stably-named block creating the component FRESH makes
    // the notify fire, drive the setup copy, and activate it (the MergedMesh then
    // builds - proven in the replay session). The appearance registration = the NoLoad
    // path form (NOT a creation); the creation happens when the region's morph block
    // references the guid. The checksums = 0 per the 2026-10-10i CHECKSUM LAW (the
    // client verifies a declared checksum at FIRST guid resolution and disconnects on
    // mismatch; only the verbatim tail bytes carry real ones). BaseCharacterInfo
    // 10341540 / CombatInfo 10341542: the content blocks referencing them are remapped
    // onto the ch4 pawn's block guids, which THIS chain's export bunch registers (see
    // the blockComponents note in BuildChain) - their capture-form guids never appear
    // as exports here.
    internal static readonly (ulong Obj, string Path, uint Checksum)[] Ch19StorageExports =
    [
        (10341544, "OwnerInfo", 0),
        (10341546, "BackpackComponent", 0),
        (10341548, "EquipmentComponent", 0),
        (10341550, "QuestStorageComponent", 0),
        (10341552, "RewardStorageComponent", 0),
        // 2026-10-24 (r40): the ResourceStorage guid 10341556 NO LONGER registers here -
        // the r51 NoLoad-path entry ("ResourceStorageComponent", an invented path) never
        // resolved (no native member of that name - "InternalLoadObject failed" -> the
        // 971/985 ClientReceiveStoragePayload drops, the r32 smoking gun), and a path
        // registration on the guid would shadow the real fix: ResourceStorageBind splices
        // a class-carrying CREATION block into the region content, and the fragA class
        // chain registers the UClass. The block is the sole binder of 10341556.
    ];

    /// <summary>THE DEFAULT APPEARANCE (G5, 2026-11-21): the rung-2 captured-struct carrier is
    /// RETIRED - Build(DefaultCustomization) via the M1 law writes a fully GENERATED sparse DIFF
    /// struct (every presence bit 0 = "no override" = the client's own template face; the ord-4
    /// design guid + the ord-7 record still fire the OnRep pipeline - the r104 finding that the
    /// 81-bit guid-only chain starts nothing). Reaches only json-less store rows (the XClient
    /// create flow always carries CustomizationJson); the M1 writer's well-formedness is pinned
    /// by the sparse-shape walk tests. Rung-2's bit-exactness vs the fixture lives on as the
    /// MorphStructLawTests oracle test (test assembly, capture bytes there).
    // THE CAPTURED ORD-4 (r122g): the default model's ord-4 = the v31-era in-memory value of the
    // captured account's pawn. NOT a per-race value and NOT fixture-resolvable: the genuine
    // capture's Chain-A morph guid is 0x5429E4D3D50D0000 (x8 retransmits, sip(4)/sip(7) framing
    // verified bit-level), and the client's shipped CacheDB holds the 16 SharedAppearanceInfo
    // NAMES in a key chain with NO id map - and no Vek row at all (the ids are 48-bit design ids,
    // wire form = id << 16). Per-(race,gender) values land in
    // AppearanceStoreMapper.RaceGenderOrd4 once the x64dbg design-provider readout ships.
    // Until then the constant stands as the byte-identical r122f default.
    private static AppearanceCustomization DefaultCustomization() => new()
    {
        SharedAppearanceInfoGuid = AppearanceStoreMapper.CapturedSharedAppearanceInfoGuid,
        GenerativeStruct = true,
    };

    /// <summary>r122g: the CLI differential knob (AOC_ORD4_OVERRIDE, hex, parsed at host start;
    /// null = unset). Highest precedence in the ord-4 policy below.</summary>
    public static ulong? Ord4Override;

    /// <summary>W10 (2026-12-13): the CLI repaint-trigger knob (AOC_W10_SAI2_DELTA, hex u64;
    /// null = OFF = bit-identical baseline). Appends a second Appearance block to the ch19
    /// component window writing SharedAppearanceInfoId (walk visit 4 = the Guid leaf, the r125
    /// live law) with THIS value; a value that differs from the initial 0x5429E4D51CE60000 is a
    /// real delta and fires OnRep_SharedAppearanceInfo -> the sub_5FF9160 mesh-set rebuild from
    /// the mirror bytes (initial writes never notify - the W6d inertness root cause). The
    /// candidate value rides the knob so a run can bisect shipped preset ids.</summary>
    public static ulong? W10Sai2Guid;

    /// <summary>r124 W8b: the CLI slot lever (AOC_PRESET_OVERRIDE, hex, parsed at host start;
    /// null = unset). Forces the morph struct's FIRST presence slot (PresetGuid).
    /// r125 W9 REFUTATION (IDA + the v31 genuine dump): the client repaint/keyBuilder
    /// (sub_5FE6AC0) reads ONLY @0x4E0 + the mirror bytes - the @0x690 struct is the repaint's
    /// OUTPUT (sub_642E650 stores the resolved record there), and the genuine pawn's PresetGuid
    /// = 0 even with a real body. The W6d run confirmed: the value landed (frame 673) with zero
    /// errors and zero RGA log lines - inert by design. KEPT as a diagnostic only.
    /// W10 (r125/W6e post-mortem): the follow-up "RgaOverride ord-6 lever" was ALSO refuted -
    /// RaceGenderAppearanceId has no wire cmd at all (not replicated; the ord-6 write hit
    /// SharedAppearanceInfoId's FName member = fatal). The component's full wire field-space is
    /// exhausted for the body; the real lever is client-side (sec76 archetype key - runbook W10).</summary>
    public static ulong? PresetOverride;

    /// <summary>r122g THE ORD-4 POLICY (applied to EVERY morph model - store or default):
    /// AOC_ORD4_OVERRIDE &gt; RaceGenderOrd4[(race, gender)] &gt; the captured constant
    /// (unset = byte-identical r122f). r124 W8b: the SAME pass also applies the PRESET policy -
    /// AOC_PRESET_OVERRIDE &gt; the model's own PresetGuid (store json, null when '0'). One
    /// [Sequencer] ORD4 + one PRESET line per spawn name the choices - the user-readable markers
    /// for the differential runs. The default model is a FRESH instance (the policy mutates it -
    /// never a shared singleton).</summary>
    internal static void ApplyOrd4Policy(AppearanceCustomization c, string? charName)
    {
        string source = "CAPTURED-CONSTANT";
        if (Ord4Override is { } ov)
        {
            c.SharedAppearanceInfoGuid = ov;
            source = "AOC_ORD4_OVERRIDE";
        }
        else if (AppearanceStoreMapper.TryRaceGenderOrd4(c.Race, c.Gender, out ulong tabled))
        {
            c.SharedAppearanceInfoGuid = tabled;
            source = "RACE-GENDER-TABLE";
        }
        Console.WriteLine($"[Sequencer] ORD4: '{charName ?? "?"}' race={c.Race?.ToString() ?? "-"} " +
                          $"gender={c.Gender?.ToString() ?? "-"} -> SharedAppearanceInfoId=0x{c.SharedAppearanceInfoGuid:X16} ({source})");
        string presetSource = c.PresetGuid is { } own ? "STORE-JSON" : "NONE(pres 0)";
        if (PresetOverride is { } pv)
        {
            c.PresetGuid = pv;
            presetSource = "AOC_PRESET_OVERRIDE";
        }
        Console.WriteLine($"[Sequencer] PRESET: '{charName ?? "?"}' -> PresetGuid=0x{c.PresetGuid?.ToString("X16") ?? "-"} ({presetSource})");
        // (W10 2026-12-13: the r125 RGA ord-6 policy lines are REMOVED - no wire slot exists for
        // RaceGenderAppearanceId; the write was fatal. See the PresetOverride doc for the law.)
    }

    /// <summary>The morph model for this spawn (G3c r105: extracted from the splice block so
    /// the wrapper path and the legacy splice path share it). Store json (armed by
    /// AOC_APPEARANCE_FROM_STORE) -> the M1-law model (fromStore = true); absent json or a
    /// parse failure -> the generative sparse-default model (fromStore = false, warning only).</summary>
    private static AppearanceCustomization BuildMorphModel(SpawnProfile profile, out bool fromStore)
    {
        fromStore = false;
        if (!string.IsNullOrEmpty(profile.AppearanceJson))
        {
            try
            {
                AppearanceCustomization synth = AppearanceStoreMapper.FromJson(profile.AppearanceJson);
                fromStore = synth.GenerativeStruct;
                Console.WriteLine($"[Sequencer] AOC_APPEARANCE_FROM_STORE: the morph block synthesized from the store's CustomizationJson " +
                                  $"(race={synth.Race} gender={synth.Gender} class={synth.Class} morphs={synth.FaceMorphWeightMaps.Count} decals={synth.Decals.Count})");
                ApplyOrd4Policy(synth, profile.CharacterName);   // r122g: OVERRIDE > table > constant
                return synth;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Sequencer] >> AOC_APPEARANCE_FROM_STORE json parse failed ({ex.Message}); falling back to the rung-2 captured struct");
            }
        }
        AppearanceCustomization def = DefaultCustomization();
        ApplyOrd4Policy(def, profile.CharacterName);   // r122g: json-less row - OVERRIDE still applies; table needs race
        return def;
    }

    /// <summary>
    /// Build the ch19 chain: fragA = the exports-only partial-initial open (the appearance
    /// leaf, the ch4 7th-entry form), then the content fragments carrying
    /// [hasRep=0][isActor=0][guid][stably=1][SIP 7442][the genuine payload bits],
    /// split under the cap, the last one partial-final.
    /// </summary>
    /// <returns>Open = the fragA exports partial-initial + the region-955 content fragments
    /// (ride BEFORE the first ch4 pawn bunch — the live-proven activation flow); Tail = the
    /// chSeq 959-983 delta fragments (the ClientReceiveStoragePayload pushes + the equip
    /// delta — ride LATE, AFTER the full spawn route, so the pawn's components exist before
    /// the payloads reference them; see the Phase D-2 note at the tail loop).</returns>
    public static (List<byte[]> Open, List<byte[]> Tail) BuildChain(PlayerNetGuidBlock block, SpawnProfile profile, ushort chSeqBase)
    {
        // THE ch19 REGION-955 CONTENT = the GENERATIVE WRAPPER end-to-end (G3c r105, LIVE-PROVEN +
        // FLIPPED DEFAULT ON r105b; G5 2026-11-21: the captured replay is DELETED - the probe bytes
        // live only in the test oracle Oracle/AppearanceChainRegionProbe.cs; W1 there keeps demanding
        // bit-identity). The wrapper (Ch19WrapperEmitter) writes from OUR session state: the SNA (the
        // actor/pawn-CDO-archetype/PersistentLevel triples + the spawn transform through the
        // reader-mirrored tail writer) + the actor-root/BCI/Combat walk chains + the five storage
        // marker blocks + the ResourceStorage bind creation block + the morph block (payload =
        // MorphBlockSynthesizer.Build: the M1 store struct, or the sparse generative default for a
        // json-less row). No guid remaps: the session triples are written directly; no name patch:
        // the profile name rides the BCI FString; no bind splice: the creation block is built in.
        AppearanceCustomization wSynth = BuildMorphModel(profile, out bool morphFromStore);
        byte[] wPayload = MorphBlockSynthesizer.Build(wSynth, out int synthBits);
        // r123 W5 THE WORLD CARRIER (D4.2): identity ordinals ride the BOUND ch19 BCI block when
        // the sequencer armed AOC_BCI_IDENTITY_WORLD (profile gate + resolved values). Defaults
        // (nulls) = byte-identical to the pre-r123 wrapper.
        // r139 D3.2: the class-display row rides the wrapper per-profile (with
        // AOC_ARCHETYPE_DRIVE off Current IS Bard = the captured constant = byte-identical).
        ulong primaryClassRow = World.ArchetypeProfile.Current.PrimaryClassDesignId;
        byte[] content = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            profile.CharacterName, wPayload, synthBits, includeBind: true, out int contentBits,
            bciRace: profile.BciIdentityInWorld ? profile.BciRace : null,
            bciGender: profile.BciIdentityInWorld ? profile.BciGender : null,
            raceOrdinal: profile.BciRaceOrdinal, genderOrdinal: profile.BciGenderOrdinal,
            primaryClassId: primaryClassRow);
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19AppearanceRegion, contentBits);
        Console.WriteLine($"[Sequencer] ch19 region-955 wrapper emitted GENERATIVE end-to-end " +
                          $"({contentBits}b; morph {synthBits}b {(morphFromStore ? "M1-STORE" : "M1-default-sparse")}; name '{profile.CharacterName}'" +
                          $"; CLASS-ROW 0x{primaryClassRow:X16} ({World.ArchetypeProfile.Current.ClassKey})" +
                          (profile.BciIdentityInWorld && (profile.BciRace is not null || profile.BciGender is not null)
                              ? $"; WORLD IDENTITY Race={profile.BciRace?.ToString() ?? "<skip>"} Gender={profile.BciGender?.ToString() ?? "<skip>"} on the bound BCI" : string.Empty) + ")");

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
        // r47 (v7): the archetype pair is GONE from fragA FOR GOOD - this time with the
        // warm-up covering its roles. The r47 live run pinned the final law: with the pair's
        // guids ALREADY CACHED (the warm-up's registration), the fragA walk of a
        // NoLoad=true pair STILL fired "Failed to load path name" x2 -> IsError (the
        // cached-guid + NoLoad walk fails on the null outer terminator), while the SAME
        // pair processes cleanly in the eager form on a FRESH context (the warm-up bunch,
        // ch4's open). The r44 evidence (14 entries = clean) + the r47 evidence (the
        // warm-up registers the CDO guid BEFORE the SNA walks) = the 14-entry form is the
        // only fragA shape that has ever processed cleanly, and the SNA's archetype
        // reference now resolves through the warm-up's registration.
        List<ExportEntry> chainExports = new(10);

        // The 5 ch19-local sub-object registrations (2026-10-09d): the genuine GUIDExport
        // fragments proved the paths and the outer = the ch19 actor, and the genuine
        // per-class checksums ride the same fragments. In the capture they arrive AFTER
        // the region's blocks (the client queues unresolved bunches), but the ch4 chain's
        // proven 7th-entry form resolves them UPFRONT - the blocks' ReadContentBlockPayload
        // then finds/creates the components instead of failing NOT_IN_CACHE (the
        // 2026-10-09d live run: the 8 guids were never registered so nothing ever resolved
        // them). The three ch4-counterpart components stay OUT (see Ch19StorageExports).
        ExportEntry actorRef = new()
        {
            Guid = new FIntrepidNetworkGUID { ObjectId = block.Pawn, ServerId = 60, Randomizer = SpawnEmitters.RandomHash(block.Pawn) },
        };
        const bool genStorage = true;   // G5: the storage windows are generative (r77); the replay rollback is DELETED (registration + remaps must stay consistent)
        foreach ((ulong obj, string path, uint checksum) in Ch19StorageExports)
        {
            // r76 (P4a): with the storage windows generative, the trio registers under the
            // MINTED block ids (the same ContainerObj map the windows + the content remaps use).
            ulong regObj = genStorage ? StoragePayloadEmitter.ContainerObj(block, obj) : obj;
            uint regRnd = genStorage && regObj != obj ? SpawnEmitters.RandomHash(regObj) : Ch19Randomizer;
            chainExports.Add(new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = regObj, ServerId = 60, Randomizer = regRnd },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Checksum = checksum,
                Path = path,
                Outer = actorRef,
            });
        }

        // The SIXTH registration = "Character Appearance" under the per-spawn
        // block.Appearance guid (2026-10-11a: the creation-ownership move - see the
        // Ch19StorageExports note). NoLoad path registration only; the region's
        // stably-named morph block creates the component FRESH, which is what makes
        // the initial-section notify fire and the component activate. Checksum 0
        // (the 2026-10-10i law). The tail's verbatim 972-bundle re-registers the
        // same guid/path/outer - a consistent no-op.
        chainExports.Add(new ExportEntry
        {
            Guid = new FIntrepidNetworkGUID { ObjectId = block.Appearance, ServerId = 60, Randomizer = SpawnEmitters.RandomHash(block.Appearance) },
            HasPath = true,
            NoLoad = true,
            HasChecksum = true,
            Checksum = 0,
            Path = "Character Appearance",
            Outer = actorRef,
        });

        // 2026-10-11d: the remapped component registrations. The region-955 content and
        // the tail fragments reference the ch4 pawn's components by their BLOCK guids
        // (the remap table maps 10341540->block.BaseCharacterInfo, 10341542->block.
        // CombatComponent, 10341560/64/66->Alignment/Ability/Stats), but only the ch4
        // export bunch registered those guids - and the chain now runs BEFORE the first
        // ch4 bunch (the spawn-order fix). Unregistered -> "Stably named sub-object not
        // found ... NOT_IN_CACHE" -> the RandomChar (BaseCharacterInfo, 337b) and
        // CombatInfo (90b) blocks were DISCARDED ("RepObj: NULL, Channel: 19", the
        // 2026-10-11d run) and the tail's Alignment reference loaded NULL. Register all
        // six under the same paths BuildPawnExportEntries uses so the pending-outer
        // machinery resolves them the moment the SNA binds the pawn guid. Checksum 0
        // (the 2026-10-10i law); the ch4 export bunch's later re-registration = a no-op.
        (ulong Obj, string Path)[] blockComponents =
        [
            (block.AlignmentComponent,  "AlignmentComponent"),
            (block.InteractInfo,        "InteractInfo"),
            (block.BaseCharacterInfo,   "BaseCharacterInfo"),
            (block.CombatComponent,     "CombatInfo"),
            (block.AbilityComponent,    "AbilityComponent"),
            (block.StatsComponent,      "StatsComponent"),
        ];
        foreach ((ulong obj, string path) in blockComponents)
        {
            chainExports.Add(new ExportEntry
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = obj, ServerId = 60, Randomizer = SpawnEmitters.RandomHash(obj) },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Checksum = 0,
                Path = path,
                Outer = actorRef,
            });
        }
        // THE BIND'S CLASS CHAIN (r40): register the minted UResourceStorageComponent class
        // guid BEFORE the content fragment carrying the creation block references it (the
        // GmCommands form - NoLoad=false so the UClass binds eagerly).
        chainExports.AddRange(ResourceStorageBind.ClassExportEntries());   // the bind rides the wrapper (G5)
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
        //
        // 2026-10-12 (Phase D-2): the tail is returned SEPARATELY from the open. The r49
        // live run proved the race: with the tail inside the chain (sent BEFORE the ch4
        // pawn open), the ClientReceiveStoragePayload pushes (h108, the TargetStorage
        // param = the pawn's BackpackComponent/EquipmentComponent/QuestStorage guids,
        // 0x9DCCAA/AC/AE/B4) arrived while their components were still PENDING - the
        // chain's export registrations hit "Missing outer" (the pawn guid unregistered)
        // and the pending-outer machinery resolved them a dozen frames LATE (r49: the
        // payloads at frame 622, OwnerInfoComponent only loaded at 623/634) -> "Target
        // Storage does not exist on client yet! Replication race condition!!!" and the
        // payloads discarded. The genuine itself sends these deltas LATE (pkt#84-#118,
        // far after the opens) - the open stays pre-ch4 (the activation flow is
        // live-proven: 0xB4 -> pending drained -> MergedMesh), the tail rides AFTER the
        // full spawn route so the components exist first.
        // r82 (P6-a, r83 scope): with the gate on, the Backpack + QuestStorage windows (chSeq
        // 959/967 + their conts/finals = 7 bunches, 33,090 content bits) ride GENERATIVE: the same
        // FItemStorageData grid the ch3 windows carry, pawn-space envelope (h108/128), TargetStorage
        // = the minted trio the ch19 open already registers (Ch19StorageExports). The probe's own
        // fragment flag pattern is kept per bunch (the topology the live runs proved - every
        // fragment reliable+partial, the window's initial/final flags), and the probe's own
        // split sizes are authoritative (asserted equal to the table). The pInit heads' pme bit is
        // suppressed: the heads are the client-dropped sacrificial fragments (r28b) and their
        // captured path registrations are exactly what Ch19StorageExports provides. The chSeq
        // allocation is UNCHANGED (all 25 tail slots keep their sequence) - the sequencer's
        // continue-from-the-tail logic and the r76c seed law are untouched. Equipment (962,
        // 30,424b), 971 (the ResourceStorage push onto the r40 bind's 10341556) and the 972+
        // component chunk stay verbatim — 962 until P6-b (its value length is content-shaped,
        // StoragePayloadEmitter.Ch19WindowIndex carries the full r83 rationale).
        // THE TAIL (chSeq 959-983): every fragment has a GENERATIVE source (G5: the verbatim
        // replay fall-through is DELETED; the role TOPOLOGY - flags + sizes - is ours now, the
        // captured bytes live only in the test oracle). Storage windows (959/962/967 + the 971
        // push) via StoragePayloadEmitter; the 972-983 component chunk via the eleven-block
        // generative concatenation (r89-r97b).
        List<byte[]> tailBunches = new(Ch19TailTopology.Fragments.Length);
        Ch19TailTopology.Fragment[] tailFrags = Ch19TailTopology.Fragments;
        int fi = 0;
        while (fi < tailFrags.Length)
        {
            Ch19TailTopology.Fragment tail = tailFrags[fi];
            int win = StoragePayloadEmitter.Ch19WindowIndex(tail.ChSeq);
            if (win < 0)
            {
                if (tail.ChSeq == 972)
                {
                    EmitComponentWindow(tailBunches, ref chSeq, tailFrags, ref fi, block);
                    continue;
                }
                throw new InvalidOperationException($"ch19 tail: fragment {tail.ChSeq} has no generative source (G5)");
            }
            // r85 (P6-b): the emitted splits follow the GRID LAW lengths (708+89*count); the
            // per-emit flags ride the role fragment (head = the window's PI bunch, final = the
            // pFinal pattern), the header BDB takes the emitted size. The tail's chSeq range
            // shrinks accordingly - contiguous (the r76c seed law intact).
            int span = StoragePayloadEmitter.Ch19CapturedSpan(win);
            if (fi + span > tailFrags.Length)
            {
                throw new InvalidOperationException($"ch19 storage window {tail.ChSeq}: span {span} overruns the tail");
            }
            // r141: the windows carry the ACTIVE PROFILE's starter kit (Bard kit when the
            // AOC_ARCHETYPE_DRIVE gate is off/unresolved - byte-identical to the pre-r141 emit).
            World.StarterGearKit gear = World.ArchetypeProfile.Current.StarterGear;
            byte[] window = StoragePayloadEmitter.BuildCh19Window(block, win, out int wBits, gear);
            int[] emit = StoragePayloadEmitter.Ch19WindowSplit(win, gear);
            int winOffset = 0;
            for (int s = 0; s < emit.Length; s++)
            {
                Ch19TailTopology.Fragment role = PickFragmentRole(tailFrags[fi],
                    span > 1 ? tailFrags[fi + 1] : tailFrags[fi], tailFrags[fi + span - 1], s, emit.Length);
                if (emit[s] > 7616)
                {
                    throw new InvalidOperationException($"ch19 window {tail.ChSeq} frag {s}: {emit[s]} > the 7616 cap");
                }
                if (s == 0 && emit.Length > 1)
                {
                    // THE INITIAL-PARTIAL LAW (r128, sub_3F32E00): odd-bit heads with no pme are
                    // dropped with "Corrupt partial bunch... BitsLeft = 513" + corrupted-packet (the
                    // chronic 6-per-session error, ch19 959/962/967 twins of the ch3 trio). The head
                    // span is sacrificial zeros; emit a 0-bit initial instead - bits <= 0 skips the
                    // check (the wrapper heads' proven "It only contained NetGUIDs" pattern).
                    AppendTailFragment(tailBunches, chSeq, role, [], generative: true,
                        bitsOverride: 0, genBitsOverride: 0);
                    winOffset += emit[0];
                    chSeq++;
                    continue;
                }
                byte[] frag = new byte[(emit[s] + 7) / 8];
                for (int b = 0; b < emit[s]; b++)
                {
                    if (((window[(winOffset + b) >> 3] >> ((winOffset + b) & 7)) & 1) != 0)
                    {
                        frag[b >> 3] |= (byte)(1 << (b & 7));
                    }
                }
                AppendTailFragment(tailBunches, chSeq, role, frag, generative: true, bitsOverride: emit[s]);
                winOffset += emit[s];
                chSeq++;
            }
            if (winOffset != wBits)
            {
                throw new InvalidOperationException($"ch19 storage window {tail.ChSeq}: emit {winOffset} != window {wBits}");
            }
            fi += span;
        }

        return (bunches, tailBunches);
    }

    /// <summary>THE ch19 972-983 COMPONENT WINDOW, GENERATIVE CONCATENATION (G5, 2026-11-21):
    /// the r89-r97b conversions made all regions same-size bit-exact re-encodes and the r97
    /// ELEVEN-SWAP identity proves this concatenation IS the window the live runs validated -
    /// the merged-capture splice mechanics are DELETED (the capture lives in the test oracle).
    /// Split: the pInit export head stays whole in the first bunch, then 7,616b units; roles
    /// clone the topology's flag pattern per position.</summary>
    /// <summary>v80 client-verified window-absolute bounds inside the ch19 972-983 component
    /// window (82,444 bits; the 4,209-bit pInit head occupies [0..4,209)).</summary>
    public const int CombatBlockStart = 8_843, CombatBlockEnd = 9_000;
    public const int ResourceBlockStart = 82_153, ResourceBlockEnd = 82_444;
    public const int RootBlockStart = 4_209, RootBlockEnd = 4_704;
    public const int AlignmentBlockStart = 4_704, AlignmentBlockEnd = 5_828;
    internal const int StatsStart = 23_038, StatsEnd = 80_744;
    public const int PInitHeadStart = 0, PInitHeadEnd = 4_209;
    public const int OwnerBlockStart = 80_744, OwnerBlockEnd = 81_357;
    public const int AppearanceBlockStart = 81_357, AppearanceBlockEnd = 82_153;
    public const int AbilityBlockStart = 9_000, AbilityBlockEnd = 23_038;
    public const int BaseCharBlockStart = 5_828, BaseCharBlockEnd = 8_843;

    private static void EmitComponentWindow(List<byte[]> bunches, ref ushort chSeq,
        Ch19TailTopology.Fragment[] tailFrags, ref int fi, PlayerNetGuidBlock block)
    {
        var win = new List<Ch19TailTopology.Fragment>();
        while (fi < tailFrags.Length && tailFrags[fi].ChSeq >= 972) { win.Add(tailFrags[fi]); fi++; }
        if (win.Count != 12 || win.Sum(f => f.ContentBits) != 82_444)
        {
            throw new InvalidOperationException(
                $"ch19 component window: {win.Count} frags / {win.Sum(f => f.ContentBits)} bits, expected 12 / 82,444");
        }

        Ue5BitWriter pinit = new(1024); ComponentChainEmitter.WritePInitExportHead(pinit, block);
        CheckSize(pinit, ComponentChainEmitter.PInitHeadBits, "pInit");
        Ue5BitWriter root = new(128); ComponentChainEmitter.WritePawnRootBlock(root, block.Pawn, block.PlayerState, block.PlayerController);
        CheckSize(root, ComponentChainEmitter.RootBlockBits, "root");
        Ue5BitWriter align = new(256); ComponentChainEmitter.WriteAlignmentBlock(align, block.AlignmentComponent, 60, SpawnEmitters.RandomHash(block.AlignmentComponent));
        CheckSize(align, ComponentChainEmitter.AlignmentBlockBits, "alignment");
        Ue5BitWriter baseChar = new(1024); ComponentChainEmitter.WriteBaseCharBlock(baseChar, block.BaseCharacterInfo, 60, SpawnEmitters.RandomHash(block.BaseCharacterInfo));
        CheckSize(baseChar, ComponentChainEmitter.BaseCharBlockBits, "basechar");
        Ue5BitWriter combat = new(64); ComponentChainEmitter.WriteCombatInfoBlock(combat, block.CombatComponent, 60, SpawnEmitters.RandomHash(block.CombatComponent));
        CheckSize(combat, ComponentChainEmitter.CombatBlockBits, "combat");
        Ue5BitWriter ability = new(4096); ComponentChainEmitter.WriteAbilityBlock(ability, block.AbilityComponent, 60, SpawnEmitters.RandomHash(block.AbilityComponent));
        CheckSize(ability, World.ArchetypeProfile.Current.AbilityBlockBits, "ability");   // r122 C2: profile shape (Bard = the 14,038 pin)
        Ue5BitWriter stats = new(8192); StatsStreamEmitter.WriteStatsBlock(stats, block.StatsComponent, 60, SpawnEmitters.RandomHash(block.StatsComponent), World.ArchetypeProfile.Current.StartingStats);   // r143: profile kit (fixture today = byte-identical)
        CheckSize(stats, StatsEnd - StatsStart, "stats");
        Ue5BitWriter owner = new(128); ComponentChainEmitter.WriteOwnerInfoBlock(owner);
        CheckSize(owner, ComponentChainEmitter.OwnerBlockBits, "owner");
        Ue5BitWriter appearance = new(256); ComponentChainEmitter.WriteAppearanceBlock(appearance, block.Appearance, 60, SpawnEmitters.RandomHash(block.Appearance));
        CheckSize(appearance, ComponentChainEmitter.AppearanceBlockBits, "appearance");
        Ue5BitWriter resource = new(128); ComponentChainEmitter.WriteResourceBlock(resource);
        CheckSize(resource, ComponentChainEmitter.ResourceBlockBits, "resource");
        // W10 (2026-12-13, gated AOC_W10_SAI2_DELTA): the optional SAII-repaint TRIGGER block
        // rides LAST in the concatenation (the component exists by then; a changed SAII value =
        // a real delta = OnRep_SharedAppearanceInfo -> sub_5FF9160 rebuild from mirror bytes).
        // Gate OFF = no block = the 82,444-bit window bit-identical to the certified baseline.
        Ue5BitWriter? saii = null;
        if (W10Sai2Guid is { } w10Guid)
        {
            saii = new Ue5BitWriter(128);
            ComponentChainEmitter.WriteAppearanceSai2Block(saii, w10Guid, block.Appearance, 60, SpawnEmitters.RandomHash(block.Appearance));
            Console.Error.WriteLine($"[Sequencer] W10 SAI2: repaint trigger block appended (SAII=0x{w10Guid:X16}, {saii.BitPosition} bits) - OnRep_SharedAppearanceInfo rebuild rides the mirror bytes");
        }
        Ue5BitWriter[] parts = saii is null
            ? [pinit, root, align, baseChar, combat, ability, stats, owner, appearance, resource]
            : [pinit, root, align, baseChar, combat, ability, stats, owner, appearance, resource, saii];

        // r122 C2/C4: the window total rides the ACTIVE profile - only the ability block is
        // archetype-shaped (stats stay the fixture values, assumption 5). Bard: the anchor
        // 82,444 EXACT; a gated non-Bard profile shifts the total (Mage: 92,989 = 13 fragments
        // vs the 12-row topology table) and the 7616b re-fragment below handles the new size.
        // r122c: the per-fragment flags come from PickFragmentRole (head/middle/final by
        // POSITION-IN-STREAM), NOT from positional table indexing - the run-B mage death was
        // the old clamp handing the PartialFinal flag to fragment 11 of 13 (chain closed early,
        // fragment 13 arrived on a closed chain = "Received corrupted packet data").
        int expectedTotal = 82_444 - ComponentChainEmitter.AbilityBlockBits
            + World.ArchetypeProfile.Current.AbilityBlockBits
            + (saii?.BitPosition ?? 0);   // W10: the gated trigger block extends the window (roles re-derive by position, r122c law)
        int total = (int)parts.Sum(p => p.BitPosition);
        if (total != expectedTotal)
        {
            throw new InvalidOperationException($"ch19 component window generative total {total} != {expectedTotal}");
        }
        byte[] merged = new byte[(total + 7) / 8];
        int bit = 0;
        foreach (Ue5BitWriter pw in parts)
        {
            for (int b = 0; b < pw.BitPosition; b++)
            {
                if (((pw.RawBytes[b >> 3] >> (b & 7)) & 1) != 0) { merged[(bit + b) >> 3] |= (byte)(1 << ((bit + b) & 7)); }
            }
            bit += (int)pw.BitPosition;
        }

        var sizes = new List<int> { win[0].ContentBits };   // the pInit export section stays whole
        for (int pos = win[0].ContentBits; pos < total;)
        {
            int n = Math.Min(7616, total - pos);
            sizes.Add(n);
            pos += n;
        }
        int dst = 0;
        for (int s = 0; s < sizes.Count; s++)
        {
            int len = sizes[s];
            byte[] frag = new byte[(len + 7) / 8];
            for (int b = 0; b < len; b++)
            {
                if (((merged[(dst + b) >> 3] >> ((dst + b) & 7)) & 1) != 0) { frag[b >> 3] |= (byte)(1 << (b & 7)); }
            }
            Ch19TailTopology.Fragment role =
                PickFragmentRole(win[0], win[1], win[win.Count - 1], s, sizes.Count);
            AppendTailFragment(bunches, chSeq, role, frag, bitsOverride: len, genBitsOverride: len);
            dst += len;
            chSeq++;
        }
    }

    /// <summary>THE FRAGMENT-ROLE LAW (r122c, run-B mage postmortem 2026-12-09): every ch19
    /// tail window carries exactly three flag roles - HEAD (PartialInitial + the pme bit),
    /// MIDDLE (plain partial), FINAL (PartialFinal). The roles bind to the STREAM'S ENDS,
    /// never to topology-table positions: a profile can re-fragment into MORE bunches than the
    /// captured 12-row component window (Mage: 92,989b = 13 frags; the storage grid law can
    /// outgrow its span too). The old positional clamp handed the FINAL flag to position 11 of
    /// 13: the client closed the partial chain at 87,985b, the parse died mid-stats
    /// (ReadContentBlockPayload FAILED on StatsComponent) and the next bunch arrived on a
    /// closed chain ("Received corrupted packet data", seq 15676+). Middle rows are
    /// flag-identical across the whole capture (960/963-965/968-969/973-982), so any one of
    /// them stands for the class; per-bunch sizes always ride the caller's bitsOverride.</summary>
    private static Ch19TailTopology.Fragment PickFragmentRole(Ch19TailTopology.Fragment head,
        Ch19TailTopology.Fragment middle, Ch19TailTopology.Fragment final, int s, int count)
        => s == 0 ? head
         : s == count - 1 ? final
         : middle;

    private static void CheckSize(Ue5BitWriter w, int expect, string what)
    {
        if (w.BitPosition != expect)
        {
            throw new InvalidOperationException($"ch19 component window {what}: {w.BitPosition} bits, expected {expect}");
        }
    }

    /// <summary>
    /// Append one verbatim tail fragment: the header mirrors the extracted flags exactly
    /// (the GUIDExport partial-initials = init+pme with open=0; 971 = a FULL bunch; the
    /// content = PartialCont/PartialFinal). The exports ride the fragment's own content,
    /// so the header only needs the pme bit - ExplicitHasPme/HasPmeValue set it without
    /// duplicating the export section into the payload.
    /// </summary>
    private static void AppendTailFragment(List<byte[]> bunches, ushort chSeq,
        Ch19TailTopology.Fragment frag, byte[] content, bool generative = false, int bitsOverride = -1,
        int genBitsOverride = -1)
    {
        int bits = bitsOverride >= 0 ? bitsOverride : frag.ContentBits;   // r85: law-length emits differ from the capture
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
            // r82 (P6-a): the generative heads carry no export section (the minted-trio path
            // registration rides the ch19 open's Ch19StorageExports) - the captured heads' pme
            // bit would point the client at a zero export parse.
            HasPmeValue = generative ? false : frag.HasExports,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new(content.Length + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        int tailHeaderBits = writer.BitPosition;
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        }
        bunches.Add(writer.ToArray());

        // The provenance metric: the tail fragments ride captured (r82: EXCEPT the generative
        // storage-window content; r89: the stats-swap fragments carry a per-bit split via
        // genBitsOverride — generated only where the swapped Stats block's bits land); the headers
        // are ours either way.
        if (generative)
        {
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19AppearanceTail, bits);
        }
        else if (genBitsOverride > 0)
        {
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19AppearanceTail, genBitsOverride);
            EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch19AppearanceTail, bits - genBitsOverride);
        }
        else
        {
            EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch19AppearanceTail, bits);
        }
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19AppearanceTail, tailHeaderBits);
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
        int headerBits = writer.BitPosition;
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((data[i >> 3] >> (i & 7)) & 1);
        }
        bunches.Add(writer.ToArray());

        // The provenance metric: the region content + the tail payload are tagged at
        // their copy sites; the fragment HEADERS are writer-built. The open bunch's
        // exports payload is generated too (the export section is written from the
        // entry list, not copied) - tag it here since AppendFragment is its only writer.
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19AppearanceRegion, headerBits + (exports == null ? 0 : bits));
    }
}

/// <summary>The ch19 tail fragment TOPOLOGY (G5, 2026-11-21): the 959-983 framing law adopted as
/// our own - flags + content sizes only. The captured BYTES moved to the test oracle
/// (Oracle/AppearanceChainTailProbe.cs); the walk/swap tests there keep re-asserting these rows
/// against the capture. Storage windows span + the component-window 12/82,444 geometry assert on
/// these sizes at runtime.</summary>
public static class Ch19TailTopology
{
    public sealed record Fragment(int ChSeq, bool Reliable, bool Open, bool Close,
        bool Partial, bool PartialInitial, bool PartialFinal, bool HasExports, int ContentBits);

    public static readonly Fragment[] Fragments =
    [
        new(959, true, false, false, true, true,  false, true,  513),
        new(960, true, false, false, true, false, false, false, 7616),
        new(961, true, false, false, true, false, true,  false, 5722),
        new(962, true, false, false, true, true,  false, true,  521),
        new(963, true, false, false, true, false, false, false, 7616),
        new(964, true, false, false, true, false, false, false, 7616),
        new(965, true, false, false, true, false, false, false, 7616),
        new(966, true, false, false, true, false, true,  false, 7055),
        new(967, true, false, false, true, true,  false, true,  545),
        new(968, true, false, false, true, false, false, false, 7616),
        new(969, true, false, false, true, false, false, false, 7616),
        new(970, true, false, false, true, false, true,  false, 3462),
        new(971, true, false, false, false, false, false, false, 5150),
        new(972, true, false, false, true, true,  false, true,  4209),
        new(973, true, false, false, true, false, false, false, 7616),
        new(974, true, false, false, true, false, false, false, 7616),
        new(975, true, false, false, true, false, false, false, 7616),
        new(976, true, false, false, true, false, false, false, 7616),
        new(977, true, false, false, true, false, false, false, 7616),
        new(978, true, false, false, true, false, false, false, 7616),
        new(979, true, false, false, true, false, false, false, 7616),
        new(980, true, false, false, true, false, false, false, 7616),
        new(981, true, false, false, true, false, false, false, 7616),
        new(982, true, false, false, true, false, false, false, 7616),
        new(983, true, false, false, true, false, true,  false, 2075),
    ];
}
