using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Write-side inverse of <see cref="SpawnHeaderReader"/>: emits the SerializeNewActor
    /// header region of an AoC actor-open bunch with the IDA-grounded client grammar
    /// (sub_4285F10 / sub_42618D0 / sub_1D30010). Co-located with the reader so the pair
    /// stays in sync; <c>SpawnHeaderTests</c> round-trips them against the fixture.
    ///
    /// Emitted-stream bit offsets (matching the reader / genuine capture):
    ///   3545 actor GUID, 3673 archetype GUID, 3801 level GUID   -> 3929
    ///   3929..4008 transform (loc MAIN + rot/scale/vel has-bits)
    ///   4008..4011 rot/scale/vel has-bits (3 bits)
    ///   4011..      content blocks
    ///
    /// There is NO residual gap: the genuine PC-spawn capture (realcapture_decode.txt) has the V3
    /// content-block loop begin at bit 4011, immediately after the transform's has-bits. The writer
    /// therefore emits SpawnTailResidualBits (= 0) zero bits, so our content blocks land exactly
    /// where the real client reads them. (The earlier 127-bit residual was a phantom-reassembly
    /// artifact that misaligned the blocks and caused ContentBlockFail.)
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
        /// Emit the SNA-caller residual as a FIRST-PRINCIPLES constant (all zero).
        ///
        /// The genuine PC-spawn capture (realcapture_decode.txt) has NO residual gap: the content
        /// blocks begin at bit 4011, immediately after the transform's rot/scale/vel has-bits. So
        /// SpawnTailResidualBits is 0 and this emits nothing — our content blocks land exactly where
        /// the real client reads them. (The earlier 127-bit residual was a phantom-reassembly
        /// artifact that pushed content blocks 127 bits late and caused ContentBlockFail; this
        /// constant is retained as the single source of truth so writer/reader stay in lock-step.)
        /// </summary>
        public static void WriteSpawnTailResidual(Ue5BitWriter writer)
        {
            writer.WriteBits(0, SpawnHeaderReader.SpawnTailResidualBits);
        }

        private static void WriteDouble(Ue5BitWriter writer, double value)
            => writer.WriteBits((ulong)BitConverter.DoubleToInt64Bits(value), 64);
    }
}
