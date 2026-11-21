using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// THE RESOURCESTORAGE BIND (r40, 2026-10-24): the r32 smoking gun fixed at the source.
/// The tail's chSeq-971 + the post-init 985 ClientReceiveStoragePayload both target guid
/// 10341556|60|1860730596 and drop live ("Serialized Object NULL" ->
/// "TargetStorage does not exist on client yet!") because that guid has NO registration
/// anywhere in the 7.77MB fixture (whole-fixture bit search, every encoding: no export
/// entry, no marker block - only params-form references). It is the genuine's 6th storage
/// component, allocated immediately after the pawn's 8 sub-object guids
/// (10341540..10341554, stride 2; 56 = the next value). The five sibling storages resolve
/// because region 955 carries 139-bit stably-named marker blocks for them AND fragA's
/// NoLoad path registrations name NATIVE pawn members ("BackpackComponent" etc.); the
/// ResourceStorage class (UResourceStorageComponent : UItemStorageComponent, SDK
/// GameSystemsPlugin_classes.hpp:17033) is NOT a native member - the genuine creates it
/// dynamically - so the lazy path load fails ("InternalLoadObject failed").
/// THE FIX, in two parts:
///   (1) <see cref="ClassExportEntries"/>: fragA carries the class chain (the GmCommands
///       form) - a minted static guid bound to "ResourceStorageComponent" under the
///       /Script/GameSystemsPlugin module package, NoLoad=false so the UClass binds.
///   (2) <see cref="Splice"/>: the region content gains a class-carrying DynamicSubObject
///       creation block (the GmCommands [0][0] form: [stably=0][deleted=0][ClassGuid]
///       [outer=the channel actor][SIP 0]) inserted after the five marker blocks - the
///       client CONSTRUCTS a UResourceStorageComponent on the pawn and binds 10341556,
///       so the 985's TargetStorage resolves and the resource payload lands.
/// Gated AOC_BIND_RESOURCE_STORAGE (default ON).
/// </summary>
public static class ResourceStorageBind
{
    // The captured ResourceStorage guid (the 971/985 TargetStorage, the plain per-u32
    // form the marker blocks and creation blocks share).
    public const ulong CapturedObjId = 10341556;
    public const uint CapturedServerId = 60;
    public const uint CapturedRandomizer = 1860730596;

    // The last sibling marker block's guid (region 955 blk7 = the RewardStorage marker
    // 0x9DCCB0); the creation block splices in right after it.
    public const ulong LastMarkerObjId = 10341552;

    // The minted class guid - NEVER a captured value (the HudAssetObj/HudClassObj minting
    // precedent; "RSCP"+56 for the eye). Used as the fragA export entry's identity; the
    // client re-registers the /Script class path under its OWN deterministic guid
    // regardless (the r41/r42 mints were byte-identical across two independent runs).
    public const ulong ClassObjId = 0x5253_4350_0000_0056UL;

    // THE CLIENT'S OWN GUID for UResourceStorageComponent - the deterministic value the
    // client's RegisterNetGUIDFromPath assigns when our export entry loads
    // "/Script/GameSystemsPlugin.ResourceStorageComponent" (observed byte-identical in
    // the r41 and r42 live logs: 11144499416456600109|0|0). The creation block references
    // THIS value (not our entry guid - the client never binds it), and the ordering is
    // safe by construction: the partial flow processes the export section (registering
    // this guid) BEFORE the content fragments carrying the block. CLI-tunable
    // (AOC_RESOURCE_CLASS_GUID) in case a client build ever mints differently.
    public const ulong ClientClassObjId = 11144499416456600109UL;

    /// <summary>The class guid the creation block carries: the client's deterministic
    /// identity for the class (see <see cref="ClientClassObjId"/>).</summary>
    public static FIntrepidNetworkGUID ClassGuid() => new()
    {
        ObjectId = (ulong)GameServerHost.GetCommandLineArg(
            CommandLineArgs.AOC_RESOURCE_CLASS_GUID, unchecked((long)ClientClassObjId)),
        ServerId = 0,
        Randomizer = 0,
    };

    /// <summary>The fragA class-chain export entries (v3, r42): the leaf carries the
    /// CLIENT'S deterministic guid for the class (what RegisterNetGUIDFromPath assigns
    /// for the path regardless of what we send - observed identical across two
    /// independent live runs), so the entry, the client's registration, and the creation
    /// block's ClassGuid are all ONE value. The module re-export (NoLoad, checksum 0 per
    /// the 2026-10-10i law) keeps the chain self-contained; the leaf's NoLoad=false is
    /// safe (a /Script class is always resident - unlike the ASSET paths whose eager
    /// loads raced and corrupted the bunch in the r42 run).</summary>
    public static ExportEntry[] ClassExportEntries()
    {
        ExportEntry moduleOuter = new()
        {
            Guid = new FIntrepidNetworkGUID
            {
                ObjectId = SpawnEmitters.GameSystemsPluginModuleObj,
                ServerId = 60,
                Randomizer = SpawnEmitters.RandomHash(SpawnEmitters.GameSystemsPluginModuleObj),
            },
            HasPath = true,
            NoLoad = true,
            Path = Schema.AssetStrings.AssetPaths.GameSystemsPlugins,
            HasChecksum = true,
        };
        ExportEntry classLeaf = new()
        {
            Guid = ClassGuid(),
            HasPath = true,
            NoLoad = false,
            Path = "ResourceStorageComponent",
            Outer = moduleOuter,
            HasChecksum = true,
        };
        return [moduleOuter, classLeaf];
    }

    /// <summary>
    /// Insert the class-carrying DynamicSubObject creation block for the captured
    /// ResourceStorage guid into the region-955 content, right after the five storage
    /// marker blocks (located by walking to the 0x9DCCB0 marker - never a fixed offset,
    /// so the name patch and the morph splice upstream cannot desync it). Returns the new
    /// content and the bits added.
    /// </summary>
    public static byte[] Splice(byte[] content, int contentBits, out int addedBits)
    {
        // Walk the block stream from the SNA end (the 487-bit header) to the last marker.
        Ue5BitReader r = new(content, contentBits);
        r.SetBunchEnd(contentBits);
        r.Position = 487;
        int insertAt = -1;
        while (r.Position < contentBits)
        {
            int s = r.Position;
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) { break; }
            if (nb.Value.SubGuid.ObjectId == LastMarkerObjId)
            {
                insertAt = r.Position;
                break;
            }
        }
        if (insertAt < 0)
        {
            throw new InvalidOperationException("the last storage marker block (0x9DCCB0) was not found in the region content");
        }

        Ue5BitWriter w = new(content.Length + 64);
        for (int i = 0; i < insertAt; i++) { w.WriteBit((content[i >> 3] >> (i & 7)) & 1); }
        int blockStart = w.BitPosition;
        WriteCreationBlock(w);
        addedBits = w.BitPosition - blockStart;
        for (int i = insertAt; i < contentBits; i++) { w.WriteBit((content[i >> 3] >> (i & 7)) & 1); }
        return w.ToArray();
    }

    /// <summary>Write the creation block standalone (G3c r105: the generative wrapper emits it
    /// inline right after its own marker blocks - same bits, no content walk).</summary>
    public static void WriteCreationBlock(Ue5BitWriter w) => PcV3BlockGenerator.WriteSubObjectDynamic(
        w,
        new FIntrepidNetworkGUID
        {
            ObjectId = CapturedObjId,
            ServerId = CapturedServerId,
            Randomizer = CapturedRandomizer,
        },
        ClassGuid());
}
