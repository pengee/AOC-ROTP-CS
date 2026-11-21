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

    // The region's actor-root block carries the capture's PC (10341530) as the pawn's
    // Owner - the live 2026-10-09d run read it as an unregistered "ignore (2)" owner
    // miss. Our ch3 PC is block.PlayerController, so remap the guid in place.
    private static readonly ulong[] OwnerCapturedGuid = [10341530, 60, 1860730596];

    /// <summary>
    /// The E-C default appearance: the capture's own SharedAppearanceInfoId (a real
    /// 0x5429E4-family design ID the client resolves from its asset data) plus a minimal
    /// sane member set. The full 83-name FaceMorphWeightMaps set rides the fixture-derived
    /// name list once harvested (the names are the asset's slider names, not player data);
    /// until then a representative sample proves the wire path live.
    /// </summary>
    private static AppearanceCustomization? _rung2Default;

    private static AppearanceCustomization DefaultCustomization()
    {
        // RUNG-2 (2026-10-19): the v46 live trace proved the block payload =
        // [flag 0][ord 4][the 64-bit guid][ord 7][THE WHOLE CharacterCustomization struct
        // as one 0x202 bulk-leaf value][ord 0], with the ord-0 ending exactly at the
        // payload limit. This default = the bit-exact reconstruction of the genuine
        // 26950-bit payload: our chain head + the genuine's struct value (the fixture
        // slice) + the ord-0. The run-4 81-bit rung (the guid record alone) was ACCEPTED
        // live (no walker error, no fatal, in-world) but delivered no CC data — the
        // OnRep never fires without the ord-7 record, so the appearance pipeline never
        // starts. This rung delivers the capture's struct; rung-3 replaces it with the
        // synthesized native member forms.
        if (_rung2Default is null)
        {
            byte[] structBits = MorphBlockSynthesizer.ExtractGenuineStructBits(out int structLen);
            _rung2Default = new AppearanceCustomization
            {
                SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
                GenuineStructBits = structBits,
                GenuineStructBitsLen = structLen,
            };
        }
        return _rung2Default;
    }

    /// <summary>The morph model for this spawn (G3c r105: extracted from the splice block so
    /// the wrapper path and the legacy splice path share it). Store json (armed by
    /// AOC_APPEARANCE_FROM_STORE) -> the M1-law model (fromStore = true); absent json or a
    /// parse failure -> the rung-2 DefaultCustomization (fromStore = false, warning only).</summary>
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
                return synth;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Sequencer] >> AOC_APPEARANCE_FROM_STORE json parse failed ({ex.Message}); falling back to the rung-2 captured struct");
            }
        }
        return DefaultCustomization();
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
    public static (List<byte[]> Open, List<byte[]> Tail) BuildChain(PlayerNetGuidBlock block, SpawnProfile profile, ushort chSeqBase,
        bool generativeCh19Storage = false, bool dropCh19Components = false, bool generativeCh19Stats = false,
        bool generativeCh19Combat = false, bool generativeCh19Resource = false, bool generativeCh19Root = false,
        bool generativeCh19Alignment = false, bool generativeCh19PInit = false,
        bool generativeCh19Owner = false, bool generativeCh19Appearance = false,
        bool generativeCh19Ability = false, bool generativeCh19BaseChar = false)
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
        // G3c (r105, 2026-11-20): THE GENERATIVE WRAPPER (docs/plans G3c) - the last captured
        // emission on the live path. When armed, the region-955 content is built END-TO-END
        // from OUR session state by Ch19WrapperEmitter (the SNA + all 9 blocks; law:
        // G3cWrapperLawTests + Debugging/output/v81b_walk_table_ch19_region.md + the tile in
        // Debugging/output/g3c_wrapper_tile.md); the probe is never read and ApplyGuidRemaps
        // is skipped (the wrapper writes the session triples directly). The morph splice,
        // the name patch and the bind splice below are all skipped - the wrapper emits the
        // profile name and includes the bind block. FLIPPED DEFAULT ON r105b (the live A/B
        // PASSED 2026-11-21: in-world on-par with the r104d baseline, zero BunchIsError /
        // ReceiveProperties / ConnectionLost hits in ClientLogs/AOC.log). 0 = the r104d replay.
        bool wrapper = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH19_WRAPPER_GENERATIVE, true);
        byte[] content;
        int contentBits;
        bool morphFromStore = false;
        int synthBits = 0;
        if (wrapper)
        {
            AppearanceCustomization wSynth = BuildMorphModel(profile, out morphFromStore);
            byte[] wPayload = MorphBlockSynthesizer.Build(wSynth, out synthBits);
            content = Ch19WrapperEmitter.Build(
                Ch19WrapperEmitter.ForSession(block, GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_STORAGE_GENERATIVE, true)),
                profile.CharacterName, wPayload, synthBits,
                GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BIND_RESOURCE_STORAGE, true), out contentBits);
            // Provenance: everything the wrapper wrote is generated EXCEPT the rung-2 struct
            // window when the store json was absent (the chain head's 89 bits are ours).
            int wrapperCaptured = morphFromStore ? 0 : Math.Max(0, synthBits - 89);
            EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch19AppearanceRegion, wrapperCaptured);
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19AppearanceRegion, contentBits - wrapperCaptured);
            Console.WriteLine($"[Sequencer] AOC_CH19_WRAPPER_GENERATIVE: the ch19 region-955 wrapper emitted GENERATIVE end-to-end " +
                              $"({contentBits}b; morph {synthBits}b {(morphFromStore ? "M1-STORE" : "rung-2 struct window")}; name '{profile.CharacterName}')");
        }
        else
        {
            content = (byte[])AppearanceChainRegionProbe.Content.Clone();
            contentBits = AppearanceChainRegionProbe.ContentBits;
        }

        // 2026-10-12 (E-C, round 10); RUNG-3 GENERATIVE FLIPPED DEFAULT ON r104d
        // (2026-11-20): replaces the region's captured morph-block payload with the
        // synthesized one - the r104c live run completed ch19 (29,638b) with ZERO errors
        // on the M1-law store emission (MorphBlockSynthesizer; MorphStructLawTests pin the
        // bit-exactness). AOC_SYNTH_MORPH=0 is the rollback; a store row without json
        // falls back to the rung-2 captured slice (warning, never a throw). Skipped in
        // wrapper mode (the wrapper carries the same morph payload in its own block 8).
        if (!wrapper && GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SYNTH_MORPH, true))   // FLIPPED DEFAULT ON r104d (2026-11-20 live PROOF)
        {
            // RUNG-3 (2026-10-20i; the generative struct 2026-11-20): when the sequencer
            // loaded the selected character's CustomizationJson (AOC_APPEARANCE_FROM_STORE
            // armed), the mapper model carries GenerativeStruct = true and Build writes
            // the ord-7 struct value with the M1 law (WriteStructValue) - NO captured bits
            // anywhere in the morph block on this path. Without store json (or on a parse
            // failure) the rung-2 DefaultCustomization rides the captured struct slice
            // (a warning, never a throw - the live-proven appearance must not die on a
            // bad store row).
            AppearanceCustomization synth = BuildMorphModel(profile, out morphFromStore);
            byte[] synthPayload = MorphBlockSynthesizer.Build(synth, out synthBits);
            content = MorphBlockSynthesizer.ReplaceMorphBlockPayload(content, contentBits, synthPayload, synthBits, out contentBits);
            // The rung marker: proves which form went out (the fixture-validated
            // chain-1 leaves only — see DefaultCustomization).
            Console.WriteLine($"[Sequencer] AOC_SYNTH_MORPH: the synthetic morph block ({synthBits}b, " +
                              $"{(morphFromStore ? "GENERATIVE M1 struct" : "rung-2 captured struct slice")}) spliced into the ch19 region ({contentBits}b)");
        }

        // 2026-10-20 (round 24): patch the BaseCharacterInfo block's name field (the
        // captured "RandomChar") to the spawn profile's CharacterName - the live run
        // proved the client's nameplate displays THIS field, not the PC's Name property
        // delta (NameUpdateBunch). Runs before ApplyGuidRemaps so the block walk anchors
        // on the capture-form guid 0x9DCCA4. Gated AOC_PATCH_CHAR_NAME (default on);
        // an anchor mismatch inside returns the content verbatim (a warning, never a
        // throw - the spawn must not die on a moved anchor).
        if (!wrapper && GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_PATCH_CHAR_NAME, true))
        {
            content = MorphBlockSynthesizer.ReplaceCharacterName(content, contentBits, profile.CharacterName, out contentBits, out bool namePatched);
            Console.WriteLine(namePatched
                ? $"[Sequencer] AOC_PATCH_CHAR_NAME: the BaseCharacterInfo name patched to '{profile.CharacterName}' (the region is now {contentBits}b)"
                : "[Sequencer] >> AOC_PATCH_CHAR_NAME: the name anchor did not match; the captured name rides verbatim");
        }

        // THE RESOURCESTORAGE BIND (r40, 2026-10-24, gated AOC_BIND_RESOURCE_STORAGE
        // default ON): splice a class-carrying DynamicSubObject creation block for the
        // captured guid 10341556 right after the five storage marker blocks, so the
        // client CONSTRUCTS a UResourceStorageComponent on the pawn instead of dropping
        // the 971/985 ClientReceiveStoragePayload on a NULL TargetStorage (the r32
        // smoking gun - see ResourceStorageBind). Runs before ApplyGuidRemaps: the bind's
        // guid is not in the remap table (it must stay 10341556 to match the verbatim
        // TargetStorage references), and the walk anchor is content-based, so the
        // upstream name/morph splices cannot desync it.
        int resourceStorageBindBits = 0;
        if (!wrapper && GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BIND_RESOURCE_STORAGE, true))
        {
            content = ResourceStorageBind.Splice(content, contentBits, out resourceStorageBindBits);
            // r48 FIX (2026-10-24g): contentBits MUST follow - the r40 edit updated `content`
            // but left `contentBits` at the pre-splice size, so the fragment split truncated
            // the SPLICED content by exactly the creation block's 269 bits (the console line
            // printed the correct sum while the split used the stale value). The morph block's
            // payload lost its final 269 bits -> "ReadContentBlockPayload FAILED" ->
            // ConnectionLost (the r48 run's fatal; latent since r40 - the r44-era runs never
            // reached the block walk because the SNA failed first).
            contentBits += resourceStorageBindBits;
            Console.WriteLine($"[Sequencer] AOC_BIND_RESOURCE_STORAGE: the ResourceStorage creation block ({resourceStorageBindBits}b) spliced into the ch19 region ({contentBits - resourceStorageBindBits} -> {contentBits}b)");
        }

        // The provenance metric (2026-10-20i; rung-3 2026-11-20): the region rides captured
        // from the probe, with generated carve-outs - the name field the patch rewrote,
        // and the morph block. Rung-2 counts only the 89-bit chain head (its struct window
        // is a fixture slice); on the store path the WHOLE synthesized payload counts —
        // the ord-7 struct value is the M1-law WriteStructValue emission, zero captured bits
        // (proven bit-exact against the genuine payload by MorphStructLawTests). The
        // DEFAULT path (no AOC_SYNTH_MORPH) still rides rung-2 until the live A/B flips it.
        // (Wrapper mode tagged its provenance at build time above - skip this entirely.)
        if (!wrapper)
        {
            int regionGeneratedBits = 0;
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_PATCH_CHAR_NAME, true))
            {
                regionGeneratedBits += System.Text.Encoding.ASCII.GetByteCount(profile.CharacterName) * 8 + 32 + 8;
            }
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SYNTH_MORPH, true))
            {
                regionGeneratedBits += morphFromStore ? synthBits : 89;   // rung-3 full vs the rung-2 chain-head frame only
            }
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BIND_RESOURCE_STORAGE, true))
            {
                regionGeneratedBits += resourceStorageBindBits;   // the creation block (ours, not captured)
            }
            EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch19AppearanceRegion, contentBits - regionGeneratedBits);
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19AppearanceRegion, regionGeneratedBits);
        }

        // The guid remaps. The 2026-10-09f discovery: the genuine ch19 chain = THE POSSESSED
        // PAWN's chain, not a separate appearance actor - the genuine session's log shows
        // ServerAcknowledgePossession sent immediately after the ch19 SNA resolves pawn
        // 10341538. Our possessed pawn = the ch4 chain's block.Pawn, whose components are
        // registered by BuildPawnExportEntries with the SAME paths ("BaseCharacterInfo",
        // "CombatInfo", "Character Appearance"), so the ch19 chain's data blocks remap
        // onto the possessed pawn's components - the morphs then land where the camera looks.
        // The 5 empty storage blocks have no ch4 counterparts and stay on the ch19 pawn.
        // Applied to BOTH the region-955 content and every tail fragment (the deltas
        // reference the same guid families. (Skipped in wrapper mode - Ch19WrapperEmitter
        // wrote the session triples directly, so there is nothing to rewrite.)
        if (!wrapper) ApplyGuidRemaps(content, block);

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
        bool genStorage = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_STORAGE_GENERATIVE, true);   // r77 flipped with the windows (registration + remaps must stay consistent)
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
        if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BIND_RESOURCE_STORAGE, true))
        {
            chainExports.AddRange(ResourceStorageBind.ClassExportEntries());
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
        List<byte[]> tailBunches = new(AppearanceChainTailProbe.Fragments.Length);
        AppearanceChainTailProbe.TailFragment[] tailFrags = AppearanceChainTailProbe.Fragments;
        int fi = 0;
        while (fi < tailFrags.Length)
        {
            AppearanceChainTailProbe.TailFragment tail = tailFrags[fi];
            int win = generativeCh19Storage ? StoragePayloadEmitter.Ch19WindowIndex(tail.ChSeq) : -1;
            if (win < 0)
            {
                if ((generativeCh19Stats || generativeCh19Combat || generativeCh19Resource || generativeCh19Root
                     || generativeCh19Alignment || generativeCh19PInit || generativeCh19Owner
                     || generativeCh19Appearance || generativeCh19Ability || generativeCh19BaseChar) && tail.ChSeq == 972)
                {
                    // r89 (P6-c increment 1): the 972-983 component window is REBUILT with the
                    // StatsComponent block generated (sparse h3 = the six primary stat records);
                    // the captured pInit export region + the other eight content blocks stay
                    // verbatim (remapped). r91 increment 2a: the CombatInfo block joins the swap
                    // (walk chain, 157 bits, bit-exact). r92 increment 2b: the ResourceStorage
                    // block too (291 bits, bind-contract identity - see ComponentChainEmitter).
                    // r93 increment 2c: the pawn root chain too (495 bits, the self/PS/PC refs).
                    // r94 increment 2d: the Alignment block too (1,124 bits, map delta of the
                    // four default-character alignment instances). r95 increment 3a: the pInit
                    // export head too (4,209 bits - the 8 recursive entries re-encoded through
                    // PackageMapExporter; the whole 82,444-bit window is then generative except
                    // BaseChar/Ability/OwnerInfo/Appearance blocks).
                    // Consumes the whole chunk - takes precedence over the r86 drop gate.
                    EmitComponentWindowWithStats(tailBunches, ref chSeq, tailFrags, ref fi, block,
                        generativeCh19Stats, generativeCh19Combat, generativeCh19Resource, generativeCh19Root,
                        generativeCh19Alignment, generativeCh19PInit,
                        generativeCh19Owner, generativeCh19Appearance,
                        generativeCh19Ability, generativeCh19BaseChar);
                    continue;
                }
                if (dropCh19Components && tail.ChSeq >= 972)
                {
                    // r86 TRIAGE: the whole 972-983 component chunk (12 bunches / 82,444 captured bits -
                    // the last tail replay) deliberately NOT sent; the scope question moves to one live
                    // A/B (r74 h69 playbook). No bunch, no chSeq consumed, NO captured provenance -
                    // tail[^1] stays the 971-era bunch, so pdSeq continues contiguously (r76c seed law).
                    fi++;
                    continue;
                }
                byte[] tailContent = (byte[])tail.Content.Clone();
                ApplyGuidRemaps(tailContent, block);
                AppendTailFragment(tailBunches, chSeq, tail, tailContent);
                chSeq++;
                fi++;
                continue;
            }
            // r85 (P6-b): the emitted splits follow the GRID LAW lengths (708+89*count), which are
            // SHORTER than the captured item-inflated windows (Equipment: 4 emitted bunches vs 5
            // captured; 971: one 5,150-bunch, size-exact). The probe's captured span is consumed,
            // per-emit flags ride the role fragment (head = the window's PI bunch, final = the
            // capture's pFinal bunch pattern), and the header BDB takes the emitted size. The
            // tail's chSeq range shrinks accordingly - contiguous, and the sequencer continues
            // from the LAST emitted chSeq (r76c seed law intact).
            int span = StoragePayloadEmitter.Ch19CapturedSpan(win);
            if (fi + span > tailFrags.Length)
            {
                throw new InvalidOperationException($"ch19 storage window {tail.ChSeq}: span {span} overruns the tail");
            }
            byte[] window = StoragePayloadEmitter.BuildCh19Window(block, win, out int wBits);
            int[] emit = StoragePayloadEmitter.Ch19WindowSplit(win);
            int winOffset = 0;
            for (int s = 0; s < emit.Length; s++)
            {
                AppearanceChainTailProbe.TailFragment role =
                    tailFrags[s == emit.Length - 1 ? fi + span - 1 : Math.Min(fi + s, fi + span - 1)];
                if (emit[s] > 7616)
                {
                    throw new InvalidOperationException($"ch19 window {tail.ChSeq} frag {s}: {emit[s]} > the 7616 cap");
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

    /// <summary>
    /// r89/r90 (P6-c increment 1): rebuild the ch19 972-983 component window with a GENERATIVE
    /// StatsComponent block. The r87 drop-ON run proved this block carries the base stat values
    /// (no Str/Dex/Int on the bar when the window is absent); the captured 82,444-bit archive =
    /// 4,209b pInit export region + 78,235b apply archive of nine content blocks, the Stats block
    /// occupying archive bits [18,829, 76,535) = window bits [23,038, 80,744). We splice our
    /// generated [155b header][57,551b payload] block (see <see cref="StatsStreamEmitter"/>, the
    /// r90 true-grammar full op tables — bit-exact vs the capture on the wire) into that range —
    /// keeping the captured pInit region (the component registrations the live runs proved) and
    /// the other eight blocks verbatim (remapped) — and re-fragment: the captured head size keeps
    /// the export section whole in the pInit bunch, then 7,616-bit units (the S→C cap), last
    /// fragment remainder. Roles clone the capture's flag pattern per position (head = pInit +
    /// pme with the REAL export section still present, middles = PartialCont, last =
    /// PartialFinal). Provenance is per-bit honest: generated only where the swapped block's bits
    /// land. r90: the r89 sparse-h3 model FAILED live (client parsed cleanly but no stats became
    /// visible — the h5/h6 float scopes + full h3 op set are what the stat system renders), so
    /// the block is now the complete 57,706-bit op-table re-encode: 82,444 captured → 24,738
    /// captured remain (pInit 4,209 + the eight other blocks), 57,706 retired.
    /// </summary>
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

    private static void EmitComponentWindowWithStats(List<byte[]> bunches, ref ushort chSeq,
        AppearanceChainTailProbe.TailFragment[] tailFrags, ref int fi, PlayerNetGuidBlock block,
        bool genStats, bool genCombat, bool genResource, bool genRoot, bool genAlignment, bool genPInit,
        bool genOwner, bool genAppearance, bool genAbility, bool genBaseChar)
    {
        List<AppearanceChainTailProbe.TailFragment> win = new();
        while (fi < tailFrags.Length && tailFrags[fi].ChSeq >= 972)
        {
            win.Add(tailFrags[fi]);
            fi++;
        }
        int total = 0;
        foreach (AppearanceChainTailProbe.TailFragment f in win) total += f.ContentBits;
        if (win.Count != 12 || total != 82_444)
        {
            throw new InvalidOperationException(
                $"ch19 stats swap: window is {win.Count} frags / {total} bits, expected 12 / 82,444");
        }

        // Merge the captured window into one bit-contiguous archive (LSB-first, no inter-bunch pad).
        byte[] merged = new byte[(total + 7) / 8];
        int dst = 0;
        foreach (AppearanceChainTailProbe.TailFragment f in win)
        {
            for (int b = 0; b < f.ContentBits; b++)
            {
                if (((f.Content[b >> 3] >> (b & 7)) & 1) != 0)
                {
                    merged[(dst + b) >> 3] |= (byte)(1 << ((dst + b) & 7));
                }
            }
            dst += f.ContentBits;
        }
        ApplyGuidRemaps(merged, block);

        // r91 (increment 2a): the swap is a LIST of generated block regions over the merged
        // archive. Both swaps are BIT-EXACT same-size re-encodes of the capture (r90 Stats,
        // r91 Combat), so the archive geometry - and the 12-bunch split - stay untouched.
        // Window-absolute bounds from the v80 client-verified geometry (82,444-bit window,
        // pInit head [0..4,209) included): CombatInfo [8,843..9,000), Stats [23,038..80,744).
        List<(int Start, int End, Ue5BitWriter Gen)> regions = new();
        if (genPInit)
        {
            Ue5BitWriter pinitGen = new(1024);
            ComponentChainEmitter.WritePInitExportHead(pinitGen, block);
            if (pinitGen.BitPosition != ComponentChainEmitter.PInitHeadBits)
            {
                throw new InvalidOperationException(
                    $"ch19 pInit swap: generated {pinitGen.BitPosition} bits, expected {ComponentChainEmitter.PInitHeadBits}");
            }
            regions.Add((PInitHeadStart, PInitHeadEnd, pinitGen));
        }
        if (genRoot)
        {
            Ue5BitWriter rootGen = new(128);
            ComponentChainEmitter.WritePawnRootBlock(rootGen, block.Pawn, block.PlayerState,
                block.PlayerController);
            if (rootGen.BitPosition != ComponentChainEmitter.RootBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 root swap: generated {rootGen.BitPosition} bits, expected {ComponentChainEmitter.RootBlockBits}");
            }
            regions.Add((RootBlockStart, RootBlockEnd, rootGen));
        }
        if (genAlignment)
        {
            Ue5BitWriter alignGen = new(256);
            ComponentChainEmitter.WriteAlignmentBlock(alignGen, block.AlignmentComponent, 60,
                SpawnEmitters.RandomHash(block.AlignmentComponent));
            if (alignGen.BitPosition != ComponentChainEmitter.AlignmentBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 alignment swap: generated {alignGen.BitPosition} bits, expected {ComponentChainEmitter.AlignmentBlockBits}");
            }
            regions.Add((AlignmentBlockStart, AlignmentBlockEnd, alignGen));
        }
        if (genOwner)
        {
            Ue5BitWriter ownerGen = new(128);
            ComponentChainEmitter.WriteOwnerInfoBlock(ownerGen);
            if (ownerGen.BitPosition != ComponentChainEmitter.OwnerBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 owner swap: generated {ownerGen.BitPosition} bits, expected {ComponentChainEmitter.OwnerBlockBits}");
            }
            regions.Add((OwnerBlockStart, OwnerBlockEnd, ownerGen));
        }
        if (genAppearance)
        {
            Ue5BitWriter apprGen = new(256);
            ComponentChainEmitter.WriteAppearanceBlock(apprGen, block.Appearance, 60,
                SpawnEmitters.RandomHash(block.Appearance));
            if (apprGen.BitPosition != ComponentChainEmitter.AppearanceBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 appearance swap: generated {apprGen.BitPosition} bits, expected {ComponentChainEmitter.AppearanceBlockBits}");
            }
            regions.Add((AppearanceBlockStart, AppearanceBlockEnd, apprGen));
        }
        if (genAbility)
        {
            Ue5BitWriter abilGen = new(4096);
            ComponentChainEmitter.WriteAbilityBlock(abilGen, block.AbilityComponent, 60,
                SpawnEmitters.RandomHash(block.AbilityComponent));
            if (abilGen.BitPosition != ComponentChainEmitter.AbilityBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 ability swap: generated {abilGen.BitPosition} bits, expected {ComponentChainEmitter.AbilityBlockBits}");
            }
            regions.Add((AbilityBlockStart, AbilityBlockEnd, abilGen));
        }
        if (genBaseChar)
        {
            Ue5BitWriter bcGen = new(1024);
            ComponentChainEmitter.WriteBaseCharBlock(bcGen, block.BaseCharacterInfo, 60,
                SpawnEmitters.RandomHash(block.BaseCharacterInfo));
            if (bcGen.BitPosition != ComponentChainEmitter.BaseCharBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 basechar swap: generated {bcGen.BitPosition} bits, expected {ComponentChainEmitter.BaseCharBlockBits}");
            }
            regions.Add((BaseCharBlockStart, BaseCharBlockEnd, bcGen));
        }
        if (genCombat)
        {
            Ue5BitWriter combatGen = new(64);
            ComponentChainEmitter.WriteCombatInfoBlock(combatGen, block.CombatComponent, 60,
                SpawnEmitters.RandomHash(block.CombatComponent));
            if (combatGen.BitPosition != ComponentChainEmitter.CombatBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 combat swap: generated {combatGen.BitPosition} bits, expected {ComponentChainEmitter.CombatBlockBits}");
            }
            regions.Add((CombatBlockStart, CombatBlockEnd, combatGen));
        }
        if (genResource)
        {
            Ue5BitWriter resGen = new(128);
            ComponentChainEmitter.WriteResourceBlock(resGen);
            if (resGen.BitPosition != ComponentChainEmitter.ResourceBlockBits)
            {
                throw new InvalidOperationException(
                    $"ch19 resource swap: generated {resGen.BitPosition} bits, expected {ComponentChainEmitter.ResourceBlockBits}");
            }
            regions.Add((ResourceBlockStart, ResourceBlockEnd, resGen));
        }
        if (genStats)
        {
            Ue5BitWriter gen = new(8192);
            StatsStreamEmitter.WriteStatsBlock(gen, block.StatsComponent, 60,
                SpawnEmitters.RandomHash(block.StatsComponent));
            regions.Add((StatsStart, StatsEnd, gen));
        }
        regions.Sort((a, b) => a.Start.CompareTo(b.Start));
        for (int i = 1; i < regions.Count; i++)
        {
            if (regions[i].Start < regions[i - 1].End)
            {
                throw new InvalidOperationException("ch19 window swap: regions overlap");
            }
        }

        int extra = 0;
        foreach ((int s, int e, Ue5BitWriter g) in regions) extra += g.BitPosition - (e - s);
        byte[] newBits = new byte[(total + extra + 7) / 8];
        bool[] newGen = new bool[newBits.Length * 8];
        int inPos = 0, outPos = 0;
        void CopyCaptured(int from, int to)
        {
            for (int b = from; b < to; b++)
            {
                if (((merged[b >> 3] >> (b & 7)) & 1) != 0)
                {
                    newBits[outPos >> 3] |= (byte)(1 << (outPos & 7));
                }
                outPos++;
            }
        }
        foreach ((int s, int e, Ue5BitWriter g) in regions)
        {
            CopyCaptured(inPos, s);
            for (int b = 0; b < g.BitPosition; b++)
            {
                if (((g.RawBytes[b >> 3] >> (b & 7)) & 1) != 0)
                {
                    newBits[outPos >> 3] |= (byte)(1 << (outPos & 7));
                }
                newGen[outPos] = true;
                outPos++;
            }
            inPos = e;
        }
        CopyCaptured(inPos, total);
        int newTotal = outPos;

        // Re-fragment: captured head size (the pInit export section stays whole), then 7,616 units.
        List<int> sizes = new() { win[0].ContentBits };
        for (int pos = win[0].ContentBits; pos < newTotal;)
        {
            int n = Math.Min(7616, newTotal - pos);
            sizes.Add(n);
            pos += n;
        }

        dst = 0;
        for (int s = 0; s < sizes.Count; s++)
        {
            int len = sizes[s];
            if (len > 7616)
            {
                throw new InvalidOperationException($"ch19 stats swap frag {s}: {len} > the 7616 cap");
            }
            byte[] frag = new byte[(len + 7) / 8];
            int genCount = 0;
            for (int b = 0; b < len; b++)
            {
                int k = dst + b;
                if (newGen[k]) genCount++;
                if (((newBits[k >> 3] >> (k & 7)) & 1) != 0) frag[b >> 3] |= (byte)(1 << (b & 7));
            }
            AppearanceChainTailProbe.TailFragment role =
                win[s == sizes.Count - 1 ? win.Count - 1 : Math.Min(s, win.Count - 1)];
            AppendTailFragment(bunches, chSeq, role, frag,
                generative: false, bitsOverride: len, genBitsOverride: genCount);
            dst += len;
            chSeq++;
        }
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
    /// 2026-10-10g: Alignment/Ability/Stats joined (the tail-972 8-bundle registers them;
    /// they are the ch4 pawn's components), so the tail's re-registrations land on the
    /// SAME guids the ch4 open already registered instead of minting a parallel set.
    /// Captured guids may occur multiple times per fragment (the 972 bundle carries the
    /// actor guid once per export outer); every occurrence must rewrite.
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
        // The 2026-10-12 (r52) discovery: the tail's chSeq-972 region carries the PAWN'S
        // OWN mid-session ROOT-CHAIN ([1][1], 477b): [flag 0][ord 1][52b AActor value]
        // [s18 -> the pawn guid][s21 -> the PLAYERSTATE guid 10341528][s22 -> the PC guid]
        // [s0] — the pawn's self/PlayerState/Controller references. The pawn + PC guids
        // were remapped by the existing entries, but the PS guid was NOT: our pawn's
        // PlayerState reference resolved to the CAPTURE's PS guid — a guid our client has
        // never registered -> the pawn never links to our PlayerState -> the character
        // state incomplete (the nametag/weapons render; the body never builds).
        RemapGuid(content, [10341528, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.PlayerState, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.PlayerState),
        });
        RemapGuid(content, [10341560, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.AlignmentComponent, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.AlignmentComponent),
        });
        RemapGuid(content, [10341564, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.AbilityComponent, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.AbilityComponent),
        });
        RemapGuid(content, [10341566, 60, Ch19Randomizer], new FIntrepidNetworkGUID
        {
            ObjectId = block.StatsComponent, ServerId = 60,
            Randomizer = SpawnEmitters.RandomHash(block.StatsComponent),
        });
        // r76 (P4a): the storage trio joins the remap family when the windows are generative -
        // the tail's 959/962/967 pushes + any 972-bundle re-registration must address the SAME
        // minted objects the ch3 windows carry.
        if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_STORAGE_GENERATIVE, true))   // r77 flipped default ON
        {
            RemapGuid(content, [10341546, 60, Ch19Randomizer], new FIntrepidNetworkGUID
            {
                ObjectId = block.BackpackComponent, ServerId = 60,
                Randomizer = SpawnEmitters.RandomHash(block.BackpackComponent),
            });
            RemapGuid(content, [10341548, 60, Ch19Randomizer], new FIntrepidNetworkGUID
            {
                ObjectId = block.EquipmentComponent, ServerId = 60,
                Randomizer = SpawnEmitters.RandomHash(block.EquipmentComponent),
            });
            RemapGuid(content, [10341550, 60, Ch19Randomizer], new FIntrepidNetworkGUID
            {
                ObjectId = block.QuestStorageComponent, ServerId = 60,
                Randomizer = SpawnEmitters.RandomHash(block.QuestStorageComponent),
            });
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
        AppearanceChainTailProbe.TailFragment frag, byte[] content, bool generative = false, int bitsOverride = -1,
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

    /// <summary>
    /// Find every 128-bit captured guid [objLo][objHi=0][sid][rnd] (LSB-first bit order —
    /// the content guids sit at non-byte-aligned bit offsets, so byte-aligned LE searches
    /// miss them) and overwrite each occurrence in place with the replacement guid.
    /// 2026-10-10g: ALL occurrences rewrite, not just the first — the tail-972 export
    /// bundle carries the actor guid once per entry outer (8x); rewriting only the first
    /// left 7 of 8 outers raw (10341538, unresolvable in our session), which is what fed
    /// the SanityCheckExport outer mismatches. The replacements are synthetic guids that
    /// never equal a captured pattern, so a rewrite cannot create a new match.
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
