/// <summary>
/// Unit tests for the LSB-first bit primitives (read/write parity + known values).
/// Acceptance gate for the wire-format "single source of truth".
/// </summary>

using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.Protocol.Tests
{
    /// <summary>
    /// Tests for Ue5BitReader/Ue5BitWriter LSB-first bit operations, Sip/SerializeInt encoding,
    /// termination stripping, FString parsing, and GuidToHex formatting.
    /// </summary>
    public class BitPrimitivesTests
    {
        /// <summary>
        /// Verifies that ReadBits reads from LSB first: byte 0b0010_0105 returns bits 1,0,1,0,0,1 for positions 0-5.
        /// </summary>
        [Fact]
        public void ReadBits_Is_LsbFirst()
        {
            // byte = 0b0010_0101 -> bits from LSB: 1,0,1,0,0,1,0,0
            var data = new byte[] { 0b0010_0101 };
            var r = new Ue5BitReader(data);
            Assert.Equal(1u, r.ReadBits(1));   // bit0
            Assert.Equal(0u, r.ReadBits(1));   // bit1
            Assert.Equal(1u, r.ReadBits(1));   // bit2
            Assert.Equal(0u, r.ReadBits(1));   // bit3
            Assert.Equal(0u, r.ReadBits(1));   // bit4
            Assert.Equal(1u, r.ReadBits(1));   // bit5
        }

        /// <summary>
        /// Verifies that WriteBits + ReadBits round-trips correctly for 4-bit, 16-bit, and 24-bit values.
        /// Also checks that the reader's Overflowed flag remains false after a successful round-trip.
        /// </summary>
        [Fact]
        public void WriteThenReadBits_RoundTrips()
        {
            var w = new Ue5BitWriter();
            w.WriteBits(0b1011u, 4);   // value across 4 bits
            w.WriteBits(0x1234u, 16);
            w.WriteBits(0xABCDEFu, 24);
            var buf = w.ToArray();
            var r = new Ue5BitReader(buf);
            Assert.Equal(0b1011u, r.ReadBits(4));
            Assert.Equal(0x1234u, r.ReadBits(16));
            Assert.Equal(0xABCDEFu, r.ReadBits(24));
            Assert.False(r.Overflowed);
        }

        /// <summary>
        /// Verifies that WriteSip (sequential integer packed) + ReadSip round-trips for a range of values
        /// including edge cases: 0, 1, 127, 128, 300, 16384, and max int64.
        /// </summary>
        [Theory]
        [InlineData(0L)]
        [InlineData(1L)]
        [InlineData(127L)]
        [InlineData(128L)]
        [InlineData(300L)]
        [InlineData(16384L)]
        [InlineData(0x7FFFFFFFFFFFFFFFL)]
        public void SerializeIntPacked_RoundTrips(long value)
        {
            ulong u = (ulong)value;
            var w = new Ue5BitWriter();
            w.WriteSip(u);
            var r = new Ue5BitReader(w.ToArray());
            Assert.Equal(u, r.ReadSip());
        }

        /// <summary>
        /// Verifies that WriteSerializeInt + ReadSerializeInt round-trips for various value/max combinations,
        /// including edge cases at max-1 (9/10, 1023/1024).
        /// </summary>
        [Theory]
        [InlineData(0u, 10u)]
        [InlineData(5u, 10u)]
        [InlineData(9u, 10u)]   // max-1
        [InlineData(0u, 1024u)]
        [InlineData(777u, 1024u)]
        [InlineData(1023u, 1024u)]
        public void SerializeInt_RoundTrips(uint value, uint max)
        {
            var w = new Ue5BitWriter();
            w.WriteSerializeInt(value, max);
            var r = new Ue5BitReader(w.ToArray());
            Assert.Equal(value, r.ReadSerializeInt(max));
        }

        /// <summary>
        /// Verifies that AddTermination + StripTermination round-trip: writes 24 data bits, adds termination,
        /// strips it, and confirms the reader still correctly reads the original 16+8 bits.
        /// </summary>
        [Fact]
        public void Termination_StripAndAdd_RoundTrip()
        {
            var w = new Ue5BitWriter();
            w.WriteBits(0xABCDu, 16);
            w.WriteBits(0x55u, 8);     // 24 data bits
            int newLen = w.AddTermination();
            var buf = w.ToArray();
            Assert.Equal(24, Ue5Primitives.StripTermination(buf));
            // stripped buffer should still contain the 24 data bits
            var r = new Ue5BitReader(buf, Ue5Primitives.StripTermination(buf));
            Assert.Equal(0xABCDu, r.ReadBits(16));
            Assert.Equal(0x55u, r.ReadBits(8));
        }

        /// <summary>
        /// Verifies that FString encoding (save_num = length including NUL) + ReadFString round-trips "hi\0" → "hi".
        /// </summary>
        [Fact]
        public void FString_Ascii_RoundTrips()
        {
            var w = new Ue5BitWriter();
            // save_num = length INCLUDING NUL
            w.WriteUInt32((uint)("hi\0".Length));
            foreach (char c in "hi\0") w.WriteUInt8((byte)c);
            var r = new Ue5BitReader(w.ToArray());
            Assert.Equal("hi", r.ReadFString());
        }

        /// <summary>
        /// Verifies that GuidToHex formats a 16-byte GUID as a lowercase 32-character hex string
        /// with zero-padded big-endian byte order.
        /// </summary>
        [Fact]
        public void GuidToHex_Formats_Lowercase32()
        {
            var g = new byte[] { 0x01,0,0,0, 0x02,0,0,0, 0x03,0,0,0, 0x04,0,0,0 };
            Assert.Equal("00000001000000020000000300000004", Ue5Primitives.GuidToHex(g));
        }
    }
}
