using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// THE ABILITY REPLY EMITTER v4 (r58b): the genuine's ch77 design-actor records replayed
/// with OUR bunch headers. The r58 live run proved the verbatim-header replay parks the
/// partial window: the client's fresh ch77 expects the SESSION's base sequence (the
/// r46-era law - the first reliable bunch on a new channel carries InSeq[ch]+1), so the
/// genuine's 954/955 dropped as "outdated" on every re-send and the window never
/// completed. v4 = the captured CONTENT bits (the headers stripped) wrapped in our
/// ActorBuilder headers with the session's ch77 seqs:
///   the initial = [bOpen + reliable + partial + PartialInitial + pme-flag][2793b:
///     the SNA (the design actor ObjectId 586|60|0x6EE87EE4) + the export entries + the
///     first blocks]
///   the closer  = [reliable + partial + PartialFinal][6905b: the remaining design
///     records - the purchased ranks, the cooldowns, the float stat modifiers].
/// Sent via ReliableDelivery (the resend-until-acked + the per-channel seq tracking).
/// Gated AOC_SEND_ABILITY_REPLY (default ON).
/// </summary>
public static class Ch77ReplyEmitter
{
    public const uint Channel = 77;

    public static List<byte[]> BuildReplyBunches(ushort baseSeq)
    {
        List<byte[]> bunches = new(2);

        // the initial: the open + the partial-initial + the pme flag (the 954's shape)
        EmitContext initial = new()
        {
            Channel = Channel,
            ChSequence = baseSeq,
            IsReliable = true,
            IsControl = false,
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
        bunches.Add(Wrap(initial, Ch77ReplyProbe.Initial));

        // the closer: the partial-final (the 955's shape)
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
        bunches.Add(Wrap(closer, Ch77ReplyProbe.Final));
        return bunches;
    }

    // r59: the ch77 SNA's archetype guid 0x1CB486316E8BBB21 (the genuine's class CDO,
    // registered by the genuine in its join-phase NPC bunches in a non-path form we do
    // not replay) -> remapped to Default__PlayerPawn_C (the CDO our warm-up + ch4 open
    // register eagerly every session). The ch77 sub-object names (AlignmentComponent,
    // InteractInfo, BaseCharacterInfo, CombatInfo, AbilityComponent, StatsComponent) are
    // all pawn components - the pawn CDO is the class-consistent spawn. The level guid
    // (0xE42F6AFE6AC5E219) stays verbatim: the same static the ch19 SNA carries and the
    // client resolves from its own asset data.
    public const ulong CapturedArchetype = 0x1CB4_8631_6E8B_BB21UL;

    private static byte[] Wrap(EmitContext context, Ch77ReplyProbe.ReplyContent content)
    {
        byte[] bits = (byte[])content.Bytes.Clone();
        RemapArchetype(bits, content.Bits);
        Ue5BitWriter writer = new(bits.Length + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)content.Bits);
        for (int i = 0; i < content.Bits; i++)
        {
            writer.WriteBit((bits[i >> 3] >> (i & 7)) & 1);
        }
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
