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

    // The capture's pawn guid family (the only session guid the windows reference).
    private static readonly ulong[] CapturedPawnGuid = [10341538, 60, 1860730596];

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
    /// </summary>
    public static List<byte[]> Build(PlayerNetGuidBlock block, ushort baseSeq, bool generativeWindows = false,
        bool registryGenerative = false)
    {
        var bunches = new List<byte[]>(12);
        (byte[] Content, int Bits, int[] Split)[] windows =
        [
            (PcPostInitWindowProbe.Window1Content, PcPostInitWindowProbe.Window1Bits, PcPostInitWindowProbe.Window1Split),
            (PcPostInitWindowProbe.Window2Content, PcPostInitWindowProbe.Window2Bits, PcPostInitWindowProbe.Window2Split),
            (PcPostInitWindowProbe.Window3Content, PcPostInitWindowProbe.Window3Bits, PcPostInitWindowProbe.Window3Split),
        ];

        ushort chSeq = baseSeq;
        long capturedBits = 0;
        if (generativeWindows)
        {
            // r76 (P4a): the three storage windows are OURS (minted TargetStorage ids + the
            // fresh-character container grid). The continuation below rode the capture until
            // r100 (the P4b registry track; registryGenerative omits it).
            bunches.AddRange(StoragePayloadEmitter.BuildWindows(block, ref chSeq));
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3PostInit,
                PcPostInitWindowProbe.Window1Bits + PcPostInitWindowProbe.Window2Bits + PcPostInitWindowProbe.Window3Bits);
        }
        else
        foreach ((byte[] raw, int bits, int[] split) in windows)
        {
            byte[] content = (byte[])raw.Clone();
            RemapPawnGuid(content, block);
            capturedBits += bits;

            int offset = 0;
            for (int i = 0; i < split.Length; i++)
            {
                int chunk = split[i];
                bool initial = i == 0;
                bool final = i == split.Length - 1;
                byte[] frag = new byte[(chunk + 7) / 8];
                for (int b = 0; b < chunk; b++)
                {
                    if ((content[(offset + b) >> 3] >> ((offset + b) & 7) & 1) != 0)
                    {
                        frag[b >> 3] |= (byte)(1 << (b & 7));
                    }
                }
                bunches.Add(BuildFragment(chSeq++, frag, chunk, initial, final));
                offset += chunk;
            }
            Assert(offset == bits, $"the split must cover the window: {offset} != {bits}");
        }

        // ROUND 28c: the continuation (pkts 606-628) - 17 plains, then the two wrapped-seq
        // windows. The plains carry no capture-family guids (except seq 1012's
        // ResourceStorageComponent, which rides verbatim like the windows' storage guids)
        // and the wrapped windows are guid-free - NO remaps for the continuation.
        // r100 (AOC_CH3_REGISTRY_GENERATIVE): registryGenerative OMITS this whole block -
        // the v81c decode proved all 21 RPC dispatches inside are per-session display pushes.
        if (!registryGenerative)
        {
            byte[] plainStream = PcPostInitWindowProbe.PlainContent;
            int plainPos = 0;
            foreach (int bits in PcPostInitWindowProbe.PlainBits)
            {
                byte[] frag = new byte[(bits + 7) / 8];
                for (int b = 0; b < bits; b++)
                {
                    if ((plainStream[(plainPos + b) >> 3] >> ((plainPos + b) & 7) & 1) != 0)
                    {
                        frag[b >> 3] |= (byte)(1 << (b & 7));
                    }
                }
                bunches.Add(BuildPlainFragment(chSeq++, frag, bits));
                plainPos += bits;
            }
            Assert(plainPos == PcPostInitWindowProbe.PlainTotalBits, $"the plains must cover the stream: {plainPos} != {PcPostInitWindowProbe.PlainTotalBits}");
            capturedBits += PcPostInitWindowProbe.PlainTotalBits;

            foreach ((byte[] raw, int bits, int[] split) in new[]
                     {
                         (PcPostInitWindowProbe.Wrapped1Content, PcPostInitWindowProbe.Wrapped1Bits, PcPostInitWindowProbe.Wrapped1Split),
                         (PcPostInitWindowProbe.Wrapped2Content, PcPostInitWindowProbe.Wrapped2Bits, PcPostInitWindowProbe.Wrapped2Split),
                     })
            {
                capturedBits += bits;
                int offset = 0;
                for (int i = 0; i < split.Length; i++)
                {
                    int chunk = split[i];
                    byte[] frag = new byte[(chunk + 7) / 8];
                    for (int b = 0; b < chunk; b++)
                    {
                        if ((raw[(offset + b) >> 3] >> ((offset + b) & 7) & 1) != 0)
                        {
                            frag[b >> 3] |= (byte)(1 << (b & 7));
                        }
                    }
                    bunches.Add(BuildFragment(chSeq++, frag, chunk, i == 0, i == split.Length - 1));
                    offset += chunk;
                }
                Assert(offset == bits, $"the wrapped split must cover the window: {offset} != {bits}");
            }
        }
        else
        {
            // r102 LAW-FORM: the registry track stays sparse-omit EXCEPT the one load-bearing
            // push the 2026-11-18 A/B found (spell bar dead without it): plain1 block2
            // ClientReceiveActionbarSlotPayload (handle 213), now emitted GENERATIVELY from
            // World/ActionbarSlotTable on the v81d-narrated wire law. One plain reliable
            // bunch replaces the whole continuation's bar push (2,537 bits, zero captured).
            Ue5BitWriter content = new(512);
            ActionbarRpcEmitter.WriteBlock(content);
            bunches.Add(BuildPlainFragment(chSeq++, content.ToArray(), content.BitPosition));
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3PostInit, content.BitPosition);
        }

        EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch3PostInit, capturedBits);
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3PostInit, bunches.Count * 46);   // the writer-built bunch headers (approx)
        return bunches;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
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

    /// <summary>The 128-bit in-place guid remap (the AppearanceChainEmitter.RemapGuid
    /// form): find every [objLo][objHi=0][sid][rnd] occurrence of the captured pawn guid
    /// and overwrite it with the session's pawn guid (LSB-first bit order - the guids
    /// sit at non-byte-aligned offsets).</summary>
    private static void RemapPawnGuid(byte[] content, PlayerNetGuidBlock block)
    {
        ulong[] captured32 = [CapturedPawnGuid[0], 0, CapturedPawnGuid[1], CapturedPawnGuid[2]];
        ulong[] repl32 =
        [
            block.Pawn & 0xFFFFFFFFUL,
            block.Pawn >> 32,
            60,
            SpawnEmitters.RandomHash(block.Pawn),
        ];
        int totalBits = content.Length * 8;
        for (int start = 0; start + 128 <= totalBits; start++)
        {
            bool match = true;
            for (int q = 0; q < 128; q++)
            {
                int want = (int)((captured32[q >> 5] >> (q & 31)) & 1);
                if ((content[(start + q) >> 3] >> ((start + q) & 7) & 1) != want) { match = false; break; }
            }
            if (!match) { continue; }
            for (int q = 0; q < 128; q++)
            {
                int bit = (int)((repl32[q >> 5] >> (q & 31)) & 1);
                int pos = start + q;
                content[pos >> 3] = (byte)((content[pos >> 3] & ~(1 << (pos & 7))) | (bit << (pos & 7)));
            }
        }
    }
}
