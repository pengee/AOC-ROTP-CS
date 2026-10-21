using System.Text;

namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// LSB-first bit writer (UE5 FBitWriter semantics). Grows on demand.
    /// </summary>
    public sealed class Ue5BitWriter
    {
        // The underlying byte buffer that stores written bits.
        private byte[] _buffer;
    
        // The current bit position within the buffer (advances on each write).
        public int BitPosition { get; set; }

        /// <summary>
        /// Create a new bit writer with the specified initial capacity.
        /// </summary>
        /// <param name="capacityBytes">The initial buffer size in bytes (default 2048).</param>
        public Ue5BitWriter(int capacityBytes = 2048)
        {
            _buffer = new byte[Math.Max(1, capacityBytes)];
            BitPosition = 0;
        }

        // The full underlying byte buffer (may contain unused trailing bytes beyond ByteLength).
        public ReadOnlySpan<byte> RawBytes => _buffer;

        // The number of bytes used by written bits (ceiling of BitPosition / 8).
        public int ByteLength => (BitPosition + 7) / 8;

        /// <summary>
        /// Write n LSB-first bits from the given value into the buffer.
        /// </summary>
        /// <param name="value">The value whose bits to write (lower n bits are used).</param>
        /// <param name="length">The number of bits to write.</param>
        public void WriteBits(ulong value, int length)
        {
            for (int i = 0; i < length; i++)
            {
                int currentBitPos = BitPosition + i;
                int byteIdx = currentBitPos / 8;
                int bitIdx = currentBitPos % 8;

                if (byteIdx >= _buffer.Length) Grow(byteIdx + 1);

                if (((value >> i) & 1) != 0)
                {
                    _buffer[byteIdx] |= (byte)(1 << bitIdx);
                }
                else
                {
                    _buffer[byteIdx] &= (byte)~(1 << bitIdx);
                }
            }
            BitPosition += length;
        }


        // Write a single bit (0 or 1).
        public void WriteBit(int intValue) => WriteBits((ulong) intValue, 1);
        // Write 8 bits as byte.
        public void WriteUInt8(byte byteValue) => WriteBits(byteValue, 8);
        // Write 16 bits as ushort.
        public void WriteUInt16(ushort shortValue) => WriteBits(shortValue, 16);
        // Write 32 bits as uint.
        public void WriteUInt32(uint uintValue) => WriteBits(uintValue, 32);
        // Write 64 bits as ulong.
        public void WriteUInt64(ulong ulongValue) => WriteBits(ulongValue, 64);

        /// <summary>
        /// Writes a 16-byte GUID.
        /// </summary>
        public void WriteFGuid(Guid guid)
        {
            byte[] bytes = guid.ToByteArray();
            foreach (byte b in bytes) WriteUInt8(b);
        }

        /// <summary>
        /// Writes a UTF-8 length-prefixed string.
        /// </summary>
        public void WriteFString(string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s ?? string.Empty);
            WriteUInt32((uint)bytes.Length);
            foreach (byte b in bytes) WriteUInt8(b);
        }

        /// <summary>
        /// Writes an enum value as a single byte.
        /// </summary>
        public void WriteEnum<T>(T value) where T : Enum
        {
            WriteUInt8((byte)Convert.ToUInt64(value));
        }

        /// <summary>
        /// UE5 FBitWriter::SerializeInt — writes bits with early-exit encoding.
        /// LSB-first, stops when mask + writtenValue >= maxVal.
        /// </summary>
        /// <param name="value">The value to encode (must be in [0, maxVal)).</param>
        /// <param name="maxVal">The exclusive upper bound for the value.</param>
        public void WriteSerializeInt(uint value, uint maxVal)
        {
            if (maxVal <= 1) { return; }

            uint writtenValue = 0;
            for (uint mask = 1; mask + writtenValue < maxVal; mask <<= 1)
            {
                WriteBit((value & mask) != 0 ? 1 : 0);
                if ((value & mask) != 0)
                    writtenValue |= mask;
            }
        }

        /// <summary>
        /// FULL-WIDTH bounded SerializeInt — inverse of <see cref="ReadSerializeIntFull"/>.
        /// Always writes ceil(log2(maxVal)) bits (LSB-first), whether or not the value's top
        /// bits are set. NOTE (2026-09-20, superseded claim): the earlier doc's claim that the
        /// property-change handle form (sub_143F2DC60) uses this — with a full-width terminator
        /// — is STALE: the client's property-change handle read is the VARIABLE-WIDTH early-exit
        /// form (sub_14F5520, fh oracle 904/904), and no terminator handle exists on the wire
        /// (streams end at exhaustion). This method remains as the inverse of
        /// <see cref="ReadSerializeIntFull"/>; production callers use
        /// <see cref="WriteSerializeInt"/>.
        /// </summary>
        public void WriteSerializeIntFull(uint value, uint maxVal)
        {
            int bits = CeilLog2(maxVal);
            for (int i = 0; i < bits; i++)
                WriteBit((int)((value >> i) & 1));
        }

        /// <summary>FMath::CeilLogTwo(maxVal) — bits to represent maxVal-1 (maxVal 1 → 0).</summary>
        internal static int CeilLog2(uint maxVal)
        {
            int bits = 0;
            uint v = maxVal - 1;
            while (v != 0) { bits++; v >>= 1; }
            return bits;
        }

        /// <summary>
        /// The exact bit count <see cref="WriteSerializeInt"/> consumes for
        /// <paramref name="value"/> with bound <paramref name="maxVal"/> — the early-exit
        /// loop runs while mask + written &lt; maxVal. Used by emitters that must write a
        /// BunchDataBits field BEFORE the content it counts (the header precedes the data).
        /// </summary>
        public static int SerializeIntBitCount(uint value, uint maxVal)
        {
            if (maxVal <= 1) { return 0; }
            int bits = 0;
            uint written = 0;
            for (uint mask = 1; mask + written < maxVal; mask <<= 1)
            {
                bits++;
                if ((value & mask) != 0)
                {
                    written |= mask;
                }
            }
            return bits;
        }

        /// <summary>
        /// LSB-first packed uint — continuation bit is the LSB (0x01). Used for AoC custom bunch
        /// header channel and NMT index fields.
        /// </summary>
        /// <param name="value">The ulong value to encode.</param>
        public void WriteSip(ulong value)
        {
            do
            {
                byte nextByte = (byte) ((value & 0x7F) << 1);
                value >>= 7;
                if (value > 0)
                {
                    nextByte |= 1;
                }
                WriteBits(nextByte, 8);
            } while (value > 0);
        }

        /// <summary>
        /// Copies a raw bit window from a source buffer (LSB-first per byte) into the
        /// stream at the current position — used for bit-exact payload splicing (the
        /// rung-2 genuine-struct slice).
        /// </summary>
        public void WriteBitWindow(byte[] src, int srcStartBit, int bitCount)
        {
            for (int i = 0; i < bitCount; i++)
            {
                int bit = srcStartBit + i;
                WriteBit((src[bit >> 3] >> (bit & 7)) & 1);
            }
        }

        /// <summary>
        /// MSB-first packed uint — continuation bit is the MSB (0x80). Matches UE5's
        /// SerializeIntPacked / ReadUInt32Packed used in V3 content-block fields.
        /// </summary>
        /// <param name="value">The ulong value to encode.</param>
        public void WritePackedUInt32(ulong value)
        {
            do
            {
                byte nextByte = (byte) (value & 0x7F);
                value >>= 7;
                if (value > 0)
                {
                    nextByte |= 0x80;
                }
                WriteBits(nextByte, 8);
            } while (value > 0);
        }

        /// <summary>
        /// Append the UE5 PacketHandler termination '1' bit and pad with zeros to the next byte boundary.
        /// </summary>
        /// <returns>The new byte length (BitPosition / 8).</returns>
        public int AddTermination()
        {
            WriteBits(1, 1);
            int pad = (8 - (BitPosition % 8)) % 8;
            if (pad > 0)
            {
                WriteBits(0, pad);
            }
        
            return BitPosition / 8;
        }

        /// <summary>
        /// Copy out the written bytes (length = ByteLength).
        /// </summary>
        /// <returns>A new byte array containing only the written bytes.</returns>
        public byte[] ToArray()
        {
            int length = ByteLength;
            byte[] result = new byte[length];
            Buffer.BlockCopy(_buffer, 0, result, 0, length);
            return result;
        }

        /// <summary>
        /// UE5-compatible in-place bit patch: overwrite bits at an absolute bit position without moving the write cursor.
        /// </summary>
        /// <param name="bitPos">The absolute bit position to start overwriting.</param>
        /// <param name="value">The value whose lower bits to write.</param>
        /// <param name="length">The number of bits to overwrite.</param>
        public void WriteBitsAt(int bitPos, ulong value, int length)
        {
            for (int i = 0; i < length; i++)
            {
                int byteIdx = (bitPos + i) / 8;
                int bitIdx = (bitPos + i) % 8;
            
                if (byteIdx >= _buffer.Length)
                {
                    Grow(byteIdx + 1);
                }
            
                if ((value >> i & 1) != 0)
                {
                    _buffer[byteIdx] |= (byte)(1 << bitIdx);
                }
                else
                {
                    _buffer[byteIdx] &= (byte)~(1 << bitIdx);
                }
            }
        }
    
        /// <summary>
        /// Grow buffer by amount
        /// </summary>
        /// <param name="size"></param>
        private void Grow(int size)
        {
            int newLen = _buffer.Length;
            while (newLen < size)
            {
                newLen *= 2;
            }
            Array.Resize(ref _buffer, newLen);
        }
    }
}
