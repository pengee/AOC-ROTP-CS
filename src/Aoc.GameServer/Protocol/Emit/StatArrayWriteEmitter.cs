// ROUND 36 (2026-10-23d): the stat-array WRITE - the first SYNTHESIZED property write on
// the pawn channel (the r32-r35 arc: Quick Wit blocked client-side by the absent stat
// state). The form = the BackwardsCompatible_r record grammar: [the genuine ch19-986's
// 18-bit property-record block header][packed handle, 1-based][packed sublen][the
// genuine's stat-array delta as the leaf window] (our FastArrayDeltaWriter-derived
// bytes - the FastArraySerializer leaf = the item-5 form, IDA+corpus verified).
// Sent as ONE plain reliable bunch on ch4 (the pawn channel) after the ch19 deltas.
// The handle = AOC_STAT_HANDLE (CLI-tunable; default 59 = the frame arithmetic with
// the middle components unpinned). A wrong handle is NON-FATAL when the checksum
// misses (the client logs "Property not found... NetFieldExportHandle: N" through
// LogRep - the error logs already work via the ini) - one run calibrates the number.
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class StatArrayWriteEmitter
{
    public const uint Channel = 4;

    public const int DefaultHandle = 59;

    /// <summary>Build the stat-write bunch: [block hdr][packed handle][packed len][delta].</summary>
    public static byte[] Build(ushort chSeq, int handle)
    {
        // the genuine ch19-986's first 18 bits = the property-record block header
        // (the captured bunch's head, LSB-first): 0,1,1,0,0,0,0,1,0,0,0,1,0,1,0,0,0,0
        int[] headerBits = [0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0];

        int totalBits = headerBits.Length + PackedBits(handle) + PackedBits(StatArrayWriteProbe.DeltaBits) + StatArrayWriteProbe.DeltaBits;
        Ue5BitWriter w = new((totalBits + 7) / 8 + 64);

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
        ActorBuilder.WriteBunchHeader(w, context, (uint)totalBits);

        foreach (int bit in headerBits)
        {
            w.WriteBit(bit);
        }
        WritePacked(w, handle);
        WritePacked(w, StatArrayWriteProbe.DeltaBits);
        for (int i = 0; i < StatArrayWriteProbe.DeltaBits; i++)
        {
            w.WriteBit((StatArrayWriteProbe.Ch4Int32Delta[i >> 3] >> (i & 7)) & 1);
        }

        EmissionProvenance.AddCaptured(18 + StatArrayWriteProbe.DeltaBits);
        EmissionProvenance.AddGenerated(64);
        return w.ToArray();
    }

    /// <summary>Bits of the packed (SIP/chunked) encoding of a value: ceil(bits/7) + the cont bit each.</summary>
    private static int PackedBits(int value)
    {
        int bits = 8;
        while (value >= 1 << 7 * ((bits / 8)))
        {
            bits += 8;
        }
        return bits;
    }

    /// <summary>The packed-int write ([cont][7-bit chunk]* - the ReadSip inverse).</summary>
    private static void WritePacked(Ue5BitWriter w, int value)
    {
        uint v = (uint)value;
        while (v >= 0x80)
        {
            w.WriteBits((v & 0x7F) | 0x80, 8);
            v >>= 7;
        }
        w.WriteBits(v & 0x7F, 8);
    }
}
