using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// THE ABILITY REPLY EMITTER (r58b-r61): the genuine's ch77 design-actor records replayed
/// with OUR bunch headers. The evolution:
///   r58/r58b: the verbatim-header replay parked the window (the base-seq law) ->
///     v4 = the captured CONTENT bits in our headers with the session's ch77 seqs.
///   r60: the open bit - the writer only emits bOpen inside the IsControl-gated field;
///     the initial MUST set IsControl=true alongside BOpen=true.
///   r59: the SNA's archetype (0x1CB486316E8BBB21, the genuine's unreplayed NPC
///     registration) remapped to Default__PlayerPawn_C (our live-proven CDO).
///   r61: the LAST block of the closer dynamically creates a ULevelingComponent sub-object
///     (guid 958, the 1823-bit payload = the design maps, 13 design-id hits + the
///     0x6E7CF7 keyed records) whose class guid 0x4487050C8BBC876F the genuine registered
///     only in its join-phase bunches (a non-path form we do not replay) -> the r60 live
///     run: "Unable to read sub-object class" = FATAL. The fix = append the class chain
///     [module outer][leaf: the genuine's guid -> "LevelingComponent" under
///     /Script/GameSystemsPlugin] to the initial's export section (count 6 -> 8), the
///     r40-bind form. The SDK: ULevelingComponent = the design maps' owner (r53-D).
///   r62: the last block DROPPED. The IDA dig (ReceiveProperties_r sub_44E6570 + the entry
///     sub_44E4A40 + the dispatch sub_44E0900 + the block caller sub_3F2F820) pinned the r61
///     crash: the block group = [1 prefix bit][SIP handle chain][per property: raw16 + reads],
///     and the map property's read needs the destination TArray pre-sized (the resize runs
///     only under the caller's shadow-state gate - a per-connection virtual); our fresh
///     component + the gate off = "Array Property Improperly Terminated - ExperienceFastMap".
///     The genuine's own stream proves its component PRE-EXISTED this window (the DELETE-958
///     block at bit 2013, then the re-create at 4812) - a state our session never had. The
///     spell's stat-effect records (+1.0f/-1.0f at bits 4128-4640) ride EARLIER blocks, so the
///     closer is truncated at the last block's type bits (4812): the effects deliver, the
///     map read never runs. AOC_CH77_FULL_CLOSER=1 sends the verbatim 6905-bit closer for
///     diagnostics. Gated AOC_SEND_ABILITY_REPLY (default ON).
/// </summary>
public static class Ch77ReplyEmitter
{
    public const uint Channel = 77;

    // r62b: the bit where the closer's LAST block (the ULevelingComponent re-create
    // carrying the design maps) begins: [type @4805..4807][guid 958 @4807..4935]
    // [stably/deleted @4935..4937][class 0x4487050C8BBC876F @4937..5065][payload -> 6905].
    // The r62 cut at 4812 was 7 bits INTO this header - the client read the type bits,
    // then the guid read crossed the bunch end = the archive error (the live log:
    // "InternalLoadObject failed with archive error parsing NetGUID ... 0|0|0"). 4805 =
    // the true boundary (the stats block ends there; the r61 run read this header fine).
    public const int LastBlockStartBit = 4805;


    // r59: the genuine's SNA archetype, remapped to the pawn CDO in the closer's content.
    public const ulong CapturedArchetype = 0x1CB4_8631_6E8B_BB21UL;

    // r61: the genuine's ULevelingComponent class guid, registered by path in the initial.
    public const ulong LevelingClassGuid = 0x4487_050C_8BBC_876FUL;

    public static List<byte[]> BuildReplyBunches(ushort baseSeq)
    {
        List<byte[]> bunches = new(2);

        // the initial: the open + the partial-initial + the pme flag (the 954's shape).
        // r60: IsControl MUST be true - the writer only emits the bOpen bit inside the
        // control-gated field. All our other open bunches set IsControl=true alongside
        // BOpen=true.
        EmitContext initial = new()
        {
            Channel = Channel,
            ChSequence = baseSeq,
            IsReliable = true,
            IsControl = true,
            BOpen = true,
            BClose = false,
            IsPartial = true,
            PartialInitial = true,
            PartialCustomExportsFinal = false,
            PartialFinal = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = true,
            PackageMapExports = [],
        };
        bunches.Add(Wrap(initial, Ch77ReplyProbe.Initial, appendClassChain: true));

        // the closer: the partial-final (the 955's shape). r62: TRUNCATED at the last
        // block's type bits by default - the map-carrying re-create block is dropped (the
        // fresh-destination read = the r61 fatal); AOC_CH77_FULL_CLOSER=1 restores the
        // verbatim 6905-bit form for diagnostics.
        string? fullCloser = Environment.GetEnvironmentVariable("AOC_CH77_FULL_CLOSER");
        bool keepLastBlock = fullCloser is "1" or "true" or "TRUE";
        Ch77ReplyProbe.ReplyContent closerContent = keepLastBlock
            ? Ch77ReplyProbe.Final
            : new Ch77ReplyProbe.ReplyContent(LastBlockStartBit, Ch77ReplyProbe.Final.Bytes);
        EmitContext closer = new()
        {
            Channel = Channel,
            ChSequence = (ushort)((baseSeq + 1) & 0x3FF),
            IsReliable = true,
            IsControl = false,
            BOpen = false,
            BClose = false,
            IsPartial = true,
            PartialInitial = false,
            PartialCustomExportsFinal = false,
            PartialFinal = true,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = false,
            PackageMapExports = [],
        };
        bunches.Add(Wrap(closer, closerContent, appendClassChain: false));
        return bunches;
    }

    /// <summary>The ULevelingComponent class chain (the r40-bind form): the module outer +
    /// the leaf carrying the GENUINE's class guid 0x4487050C8BBC876F bound to the path
    /// "LevelingComponent" under /Script/GameSystemsPlugin (the SDK class at
    /// GameSystemsPlugin_classes.hpp:35390; the design maps' owner per r53-D).</summary>
    private static ExportEntry[] BuildLevelingClassChain() =>
    [
        new ExportEntry
        {
            Guid = new FIntrepidNetworkGUID { ObjectId = SpawnEmitters.GameSystemsPluginModuleObj },
            HasPath = true,
            NoLoad = true,
            Path = "/Script/GameSystemsPlugin",
            HasChecksum = true,
        },
        new ExportEntry
        {
            Guid = new FIntrepidNetworkGUID { ObjectId = LevelingClassGuid },
            HasPath = true,
            NoLoad = false,
            Path = "LevelingComponent",
            Outer = null!, // replaced below - the leaf's outer must reference the SAME instance
            HasChecksum = true,
        },
    ];

    private static byte[] Wrap(EmitContext context, Ch77ReplyProbe.ReplyContent content, bool appendClassChain)
    {
        byte[] bits = (byte[])content.Bytes.Clone();
        RemapArchetype(bits, content.Bits);
        int totalBits = content.Bits;
        if (appendClassChain)
        {
            // r61: append the class chain to the initial's export section. The section =
            // [bit0=0][u32 count][entries]; the genuine's 6 entries ride verbatim; our
            // module-outer + class-leaf entries append; the count 6 -> 8.
            ExportEntry[] chain = BuildLevelingClassChain();
            chain[1].Outer = chain[0];
            Ue5BitWriter extra = new(256);
            PackageMapExporter.WriteExportEntry(extra, chain[0]);
            PackageMapExporter.WriteExportEntry(extra, chain[1]);
            int extraBits = extra.BitPosition;
            int grownBytes = (totalBits + extraBits + 7) / 8;
            Array.Resize(ref bits, grownBytes + 8);
            for (int i = 0; i < extraBits; i++)
            {
                int dst = totalBits + i;
                if ((extra.RawBytes[i >> 3] >> (i & 7) & 1) != 0) { bits[dst >> 3] |= (byte)(1 << (dst & 7)); }
                else { bits[dst >> 3] &= (byte)~(1 << (dst & 7)); }
            }
            totalBits += extraBits;
            // the count u32 at [1..32] -> 8
            for (int w = 0; w < 32; w++)
            {
                int bit = 1 + w;
                if ((8u & (1u << w)) != 0) { bits[bit >> 3] |= (byte)(1 << (bit & 7)); }
                else { bits[bit >> 3] &= (byte)~(1 << (bit & 7)); }
            }
        }
        Ue5BitWriter writer = new(bits.Length + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)totalBits);
        int headerBits = writer.BitPosition;
        for (int i = 0; i < totalBits; i++)
        {
            writer.WriteBit((bits[i >> 3] >> (i & 7)) & 1);
        }
        // The provenance metric v2 (the r63 ratchet - this emitter shipped UNTAGGED at
        // r58-r62, the exact hole v2 closes): the content = the captured reply stream
        // (the closer pre-truncated by the caller); the bunch header + the appended
        // class-chain bytes are ours. The whole replay is DEAD for the default path per
        // the 2026-11-08 calibration (captured component checksums 594/596/598 = the
        // NetChecksumMismatch fatal) - G2 replaces it; tag it while it survives as a
        // forensic gate-OFF path.
        EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch77AbilityReply, content.Bits);
        EmissionProvenance.AddGenerated(
            EmissionProvenance.Regions.Ch77AbilityReply,
            headerBits + (totalBits - content.Bits));   // the appended class chain rides totalBits-grown content
        return writer.ToArray();
    }

    /// <summary>Find every 128-bit captured archetype guid
    /// [objLo][objHi=0x1CB48631][sid=0][rnd=0] and overwrite with the pawn CDO
    /// (the in-place bit rewrite form - the AppearanceChainEmitter.RemapGuid shape).</summary>
    private static void RemapArchetype(byte[] content, int totalBits)
    {
        ulong[] captured32 = [CapturedArchetype & 0xFFFFFFFFUL, CapturedArchetype >> 32, 0, 0];
        ulong[] repl32 =
        [
            SpawnEmitters.PawnArchetypeObj & 0xFFFFFFFFUL,
            SpawnEmitters.PawnArchetypeObj >> 32,
            0,
            0,
        ];
        for (int start = 0; start + 128 <= totalBits; start++)
        {
            bool match = true;
            for (int w = 0; w < 4 && match; w++)
            {
                ulong v = 0;
                for (int i = 0; i < 32; i++)
                {
                    int bit = start + w * 32 + i;
                    if (((content[bit >> 3] >> (bit & 7)) & 1) != 0) { v |= 1UL << i; }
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
}
