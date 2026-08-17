using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay;

/// <summary>
/// Write-side inverse of <see cref="SpawnHeaderReader"/>: emits the SerializeNewActor
/// header region of an AoC actor-open bunch with the IDA-grounded client grammar
/// (sub_4285F10 / sub_42618D0 / sub_1D30010). Co-located with the reader so the pair
/// stays in sync; <c>SpawnHeaderTests</c> round-trips them against the fixture.
///
/// Emitted-stream bit offsets (matching the reader):
///   3545 actor GUID, 3673 archetype GUID, 3801 level GUID   -> 3929
///   3929..4013 transform (84 bits): loc MAIN + rot/scale/vel has-bits
///   4013..4140 residual (127 bits): read by the SNA caller (ProcessBunch), replayed verbatim
///   4140..      content blocks
///
/// The residual is emitted at 127 bits (SpawnTailResidualBits) so the client's block
/// loop — which consumes 127 — lands exactly on the emitted content-block start at 4140.
/// </summary>
public static class SpawnHeaderWriter
{
    /// <summary>
    /// sub_1D30010 scale factor: SNA passes a HARDCODED 10 for location (writer multiplies
    /// cm by 10 to form the scaled component; the client divides by 10 after sign-extend).
    /// </summary>
    public const double VectorScale = 10.0;

    /// <summary>
    /// Write a value as <paramref name="numBits"/> bits of 2's-complement — inverse of
    /// SpawnHeaderReader's Sdec: (raw ^ sign) - sign. Raw comps on the wire are the
    /// (possibly negative) value masked to numBits, LSB-first.
    /// </summary>
    public static void WriteSigned(Ue5BitWriter writer, long value, int numBits)
    {
        if (numBits <= 0 || numBits > 63)
        {
            throw new ArgumentOutOfRangeException(nameof(numBits), "numBits must be in 1..63 (reader caps at & 0x3F).");
        }

        ulong mask = (1UL << numBits) - 1;
        writer.WriteBits((ulong)value & mask, numBits);
    }

    /// <summary>
    /// Inverse of SpawnHeaderReader.ReadVector (sub_42618D0 / sub_1D30010 MAIN codec):
    /// has(1) -> q(1); q==0: 3x full-precision doubles; q==1: prefix = SerializeInt(128)
    /// with v7=(useScale)&lt;&lt;6 | numBits; numBits!=0 -> 3x numBits-bit 2's-complement comps
    /// (value &times; VectorScale when useScale); numBits==0 -> useScale ? 3x doubles : 3x floats.
    /// </summary>
    public static void WriteVector(Ue5BitWriter writer, bool has, bool quantize,
        double x, double y, double z, int numBits, bool useScale)
    {
        writer.WriteBit(has ? 1 : 0);
        if (!has)
        {
            return;
        }

        writer.WriteBit(quantize ? 1 : 0);
        if (!quantize)
        {
            WriteDouble(writer, x);
            WriteDouble(writer, y);
            WriteDouble(writer, z);
            return;
        }

        int prefix = (useScale ? 1 << 6 : 0) | (numBits & 0x3F);
        writer.WriteSerializeInt((uint)prefix, 128);

        if (numBits != 0)
        {
            double scale = useScale ? VectorScale : 1.0;
            WriteSigned(writer, (long)Math.Round(x * scale), numBits);
            WriteSigned(writer, (long)Math.Round(y * scale), numBits);
            WriteSigned(writer, (long)Math.Round(z * scale), numBits);
        }
        else if (useScale)
        {
            WriteDouble(writer, x);
            WriteDouble(writer, y);
            WriteDouble(writer, z);
        }
        else
        {
            writer.WriteBits(BitConverter.SingleToUInt32Bits((float)x), 32);
            writer.WriteBits(BitConverter.SingleToUInt32Bits((float)y), 32);
            writer.WriteBits(BitConverter.SingleToUInt32Bits((float)z), 32);
        }
    }

    /// <summary>
    /// Replay the undecoded SNA-caller field (emitted bits 4013..4140, 127 bits) verbatim.
    /// <see cref="SpawnHeaderReader.SpawnTailResidualBits"/> documents why it is a skip on
    /// the read side; on the write side the fixture bytes are emitted unchanged so the
    /// emitted actor-open keeps byte parity with the capture (the residual region extends
    /// 14 bits beyond the old 113-bit region into fixture bits 4126..4140, which the
    /// client consumes as residual). Byte [0] here is fixture byte 501 (bits 4008..4015),
    /// so the residual starts 5 bits into the array.
    /// Values verified by <c>Debugging/output/spawn_header_verify.py</c>.
    /// </summary>
    private static readonly byte[] ResidualBytes =
    [
        0x00, 0x00, 0x00, 0x00, 0x00, 0xE0, 0x07, 0x04, 0x02, 0x00, 0x00, 0x00, 0x00, 0x10, 0x02,
        0xA1, 0x09,
    ];

    /// <summary>Emit the 127-bit residual constant (emitted bits 4013..4140).</summary>
    public static void WriteSpawnTailResidual(Ue5BitWriter writer)
    {
        const int residualBitOffset = 5; // 4013 - 4008 (residual starts 5 bits into ResidualBytes)
        for (int i = 0; i < SpawnHeaderReader.SpawnTailResidualBits; i++)
        {
            int p = residualBitOffset + i;
            writer.WriteBit((ResidualBytes[p >> 3] >> (p & 7)) & 1);
        }
    }

    private static void WriteDouble(Ue5BitWriter writer, double value)
        => writer.WriteBits((ulong)BitConverter.DoubleToInt64Bits(value), 64);
}
