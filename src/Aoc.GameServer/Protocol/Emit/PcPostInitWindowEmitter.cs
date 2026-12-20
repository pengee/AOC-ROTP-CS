// ROUND 28 (2026-10-21): the ch3 post-init storage windows - THE ACTION-BAR PUSH.
// The 2026-10-20 live run proved the client's game flow is alive and asking: it sent
// ServerUpdateAccountCombatSettings, ServerRequestStorageData, and a 49x retry loop of
// ServerRequestCurrentSiegeSummary/NodeSummary, but the action bar never appeared (zero
// LogAoC_Ability lines - the ability system never initialized). The round-27 scan found
// the genuine's answer on ch3: three partial windows (chSeq 999-1010, packets 597-606,
// immediately after init) targeting the pawn's storage components - Backpack,
// Equipment (THE EQUIPPED ITEMS = the action-bar data), QuestStorage. This emitter
// replays the three windows verbatim (PcPostInitWindowProbe), re-split at the genuine
// boundaries, with ONE guid remap: the captured pawn (10341538|60|1860730596) onto the
// session's possessed pawn (the same remap the ch19 chain applies; the storage guids
// resolve through our own ch19 export registrations). Ride LATE - after the ch19
// appearance tail - so the components exist first (the Phase D-2 race lesson; the
// genuine's own timing is post-init).
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PcPostInitWindowEmitter
{
    // The post-init pushes ride the PC channel (already open from the join).
    public const uint Channel = 3;

    /// <summary>
    /// Build the three windows as 12 partial bunches (W1: 3, W2: 5, W3: 4), each window
    /// re-split at the genuine fragment boundaries, sequenced from
    /// <paramref name="baseSeq"/> (one chSeq per bunch). The captured pawn guid is
    /// remapped onto the session's pawn first (a 128-bit in-place search-and-replace,
    /// the AppearanceChainEmitter.RemapGuid form).
    /// <paramref name="registryGenerative"/> (r100, AOC_CH3_REGISTRY_GENERATIVE) omits the
    /// whole continuation (17 plains + 2 wrapped windows = 105,145 captured bits): the v81c
    /// live decode proved every content block is an S->C RPC DISPLAY push -
    /// ClientReceiveSiegeSummary x38, ClientReceiveNodeSummary x5, ClientUpdateGroup,
    /// ClientReceiveActionbarSlotPayload, ClientReceiveStoragePayload,
    /// RequestRegisterWithEACServer (table Debugging/output/v81c_ch3_registry_tables.md) -
    /// per-session world state a fresh character has none of; sparse-omit is the ch6
    /// containers precedent. chSeqs stay CONTIGUOUS (allocated live from baseSeq; the
    /// caller seeds from bunches.Count, so omission just sends fewer bunches).
    /// <paramref name="worldStateNodes"/> (r108, AOC_WORLD_STATE_FIDELITY + _NODES) adds ONE
    /// plain bunch at the genuine plain17 position: the GENERATIVE world-entry node-summary
    /// pushes (WorldStateRegistry's spawn-region seeds, 3 x [0][1] handle-232 blocks, 429 b
    /// each) - see docs/archive/PLAN - World-State Fidelity.md.
    /// </summary>
    public static List<byte[]> Build(PlayerNetGuidBlock block, ushort baseSeq, bool worldStateNodes = false)
    {
        var bunches = new List<byte[]>(4);
        ushort chSeq = baseSeq;

        // The three storage windows = OURS (minted TargetStorage ids + the fresh-character
        // container grid; r77 LIVE-PROVEN, G5: the captured window replay is DELETED - the
        // bytes live only in the test oracle Oracle/PcPostInitWindowProbe.cs). r141: the kit is
        // the ACTIVE PROFILE's (Bard kit with the gate off/unresolved = the captured rows).
        bunches.AddRange(StoragePayloadEmitter.BuildWindows(block, ref chSeq, World.ArchetypeProfile.Current.StarterGear));

        // r102 LAW-FORM trailer: the one load-bearing registry push the 2026-11-18 A/B found
        // (spell bar dead without it) - plain1 block2 ClientReceiveActionbarSlotPayload
        // (handle 213), emitted GENERATIVELY from World/ActionbarSlotTable on the v81d-narrated
        // wire law as ONE plain reliable bunch. The rest of the continuation stays sparse-omit
        // (per-session war/name display - the P4b law).
        Ue5BitWriter content = new(512);
        ActionbarRpcEmitter.WriteBlock(content);
        bunches.Add(BuildPlainFragment(chSeq++, content.ToArray(), content.BitPosition));
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3PostInit, content.BitPosition);

        // r108 WORLD-STATE FIDELITY (gated, default OFF): the node-summary pushes ride here -
        // the genuine continuation's closing plains position (plain17). Generative from
        // World/WorldStateRegistry; zero captured bits.
        if (worldStateNodes)
        {
            Ue5BitWriter nodes = new(256);
            WorldStateRpcEmitter.WriteNodeSummaries(nodes);
            bunches.Add(BuildPlainFragment(chSeq++, nodes.ToArray(), nodes.BitPosition));
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3PostInit, nodes.BitPosition);
        }

        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3PostInit, bunches.Count * 46);   // the writer-built bunch headers (approx)
        return bunches;
    }

/// <summary>A partial bunch on the open ch3: plain reliable, pInit on the first
    /// fragment, pFinal on the last (the ch19/ch6 proven form; no open bit, the channel
    /// is already open).</summary>
    internal static byte[] BuildFragment(ushort chSeq, byte[] frag, int bits, bool initial, bool final)
    {
        EmitContext context = new()
        {
            Channel = Channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsControl = false,
            BOpen = false,
            BClose = false,
            IsPartial = true,
            PartialInitial = initial,
            PartialCustomExportsFinal = false,
            PartialFinal = final,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = false,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new((bits + 7) / 8 + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((frag[i >> 3] >> (i & 7)) & 1);
        }
        return writer.ToArray();
    }

    /// <summary>A PLAIN reliable bunch on the open ch3 (non-partial) - the continuation
    /// form (the genuine's chSeq 1011-1023 / 0 / 1 / 2 / 6 pushes).</summary>
    private static byte[] BuildPlainFragment(ushort chSeq, byte[] frag, int bits)
    {
        EmitContext context = new()
        {
            Channel = Channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsControl = false,
            BOpen = false,
            BClose = false,
            IsPartial = false,
            PartialInitial = false,
            PartialCustomExportsFinal = false,
            PartialFinal = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = false,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new((bits + 7) / 8 + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((frag[i >> 3] >> (i & 7)) & 1);
        }
        return writer.ToArray();
    }
}
