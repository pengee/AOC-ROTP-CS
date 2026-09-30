using System.Text;

namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// LSB-first bit reader over a byte buffer (UE5 FBitReader semantics).
    /// Out-of-range reads return 0 and set <see cref="Overflowed"/> rather than throwing.
    /// </summary>
    public ref struct Ue5BitReader
    {
        /// <summary>
        /// Immutable snapshot of the reader's position and overflow state, for rollback after failed parses.
        /// </summary>
        public readonly struct Snapshot
        {
            // The bit position at the time of the snapshot.
            public readonly int Pos;
            // Whether the reader had overflowed at the time of the snapshot.
            public readonly bool Overflowed;

            public Snapshot(int pos, bool overflowed)
            {
                Pos = pos;
                Overflowed = overflowed;
            }
        }
    
        // The underlying byte buffer being read.
        private readonly ReadOnlySpan<byte> _data;
    
        // The total number of valid bits in the buffer (maybe less than data.Length * 8).

        // The current bit position within the buffer.

        // True when an out-of-range read occurred.

        // Save the current position and overflow state for later rollback.
        public Snapshot Save() => new(Position, Overflowed);

        // Restore the reader to a previously saved snapshot position and overflow state.
        public void Restore(Snapshot s) { Position = s.Pos; Overflowed = s.Overflowed; }

        // --- Bunch-level tracking ---

        // Absolute end position of the current bunch in the buffer.
        // Defaults to int.MaxValue (unlimited) — set via SetBunchEnd for bunch-aware parsing.
        private int _bunchEnd;

        // True when SetBunchEnd has been called — enables bunch-aware loop termination.

        /// <summary>
        /// True if SetBunchEnd has been called. Used by callers to choose
        /// bunch-aware vs buffer-aware loop termination.
        /// </summary>
        public bool BunchEndSet { get; private set; }

        /// <summary>
        /// Set the absolute bit position where the current bunch ends.
        /// When set, ReadBits/ReadSip/etc. will not consume beyond the bunch boundary.
        /// </summary>
        public void SetBunchEnd(int bunchEnd) { _bunchEnd = bunchEnd; BunchEndSet = true; }

        /// <summary>
        /// The absolute bit position where the current bunch ends (set via <see cref="SetBunchEnd"/>).
        /// int.MaxValue when no bunch boundary is set. Used by <see cref="ContentBlockReader.ReadBlock"/>
        /// to snap the cursor to the bunch end on a hard overflow, so the walker advances cleanly
        /// to the next bunch's expected start instead of looping over the same under-counted region.
        /// </summary>
        public int BunchEnd => _bunchEnd;

        /// <summary>
        /// The number of bits remaining within the current bunch.
        /// Uses the minimum of bunch-level and buffer-level remaining bits.
        /// </summary>
        public int RemainingBunchBits
        {
            get
            {
                if (!BunchEndSet) return RemainingBits;
                int bunchRemaining = _bunchEnd - Position;
                return bunchRemaining > 0 ? bunchRemaining : 0;
            }
        }

        // Create a reader over the full byte buffer (all bits are effective).
        public Ue5BitReader(ReadOnlySpan<byte> data) : this(data, data.Length * 8) { }

        /// <summary>
        /// Create a reader over the byte buffer with a specified effective bit count.
        /// Bits beyond effectiveBits are treated as out-of-range.
        /// </summary>
        /// <param name="data">The byte buffer to read from.</param>
        /// <param name="effectiveBits">The number of valid bits in the buffer.</param>
        public Ue5BitReader(ReadOnlySpan<byte> data, int effectiveBits)
        {
            _data = data;
            EffectiveBits = effectiveBits;
            Position = 0;
            _bunchEnd = int.MaxValue;
        }

        // The current bit position within the buffer. Can be set to seek forward or backward.
        public int Position { get; set; }

        // The total number of valid bits in the buffer (may be less than data.Length * 8).
        public int EffectiveBits { get; }

        // The number of bits remaining before reaching effectiveBits.
        public int RemainingBits => Position < EffectiveBits ? EffectiveBits - Position : 0;
    
        // True when an out-of-range read occurred.
        public bool Overflowed { get; private set; }

        /// <summary>Clear the overflow flag after a failed parse attempt.</summary>
        public void ClearOverflow() => Overflowed = false;

        /// <summary>
        /// Read n bits LSB-first from the buffer. Returns 0 and sets Overflowed if out of range.
        /// Respects the bunch boundary if SetBunchBits has been called.
        /// </summary>
        /// <param name="bitCount">The number of bits to read (must be positive).</param>
        /// <returns>The read value as a ulong, or 0 on overflow.</returns>
        public ulong ReadBits(int bitCount)
        {
            if (bitCount <= 0) { return 0; }

            // Enforce bunch boundary if set
            if (_bunchEnd > 0 && Position + bitCount > _bunchEnd)
            {
                Overflowed = true;
                return 0;
            }

            if (Position + bitCount > EffectiveBits)
            {
                Overflowed = true;
                return 0;
            }
        
            ulong val = 0;
        
            for (int i = 0; i < bitCount; i++)
            {
                int byteIdx = (Position + i) / 8;
                int bitIdx = (Position + i) % 8;
                if (byteIdx < _data.Length)
                {
                    val |= (ulong)((_data[byteIdx] >> bitIdx) & 1) << i;
                }
            }
            Position += bitCount;
            return val;
        }

        // Read a single bit (0 or 1).
        public int ReadBit() => (int)ReadBits(1);

        // Read 8 bits as a byte.
        public byte ReadUInt8() => (byte)ReadBits(8);
        // Read 16 bits as a ushort.
        public ushort ReadUInt16() => (ushort)ReadBits(16);
        // Read 32 bits as a uint.
        public uint ReadUInt32() => (uint)ReadBits(32);
        // Read 64 bits as a ulong.
        public ulong ReadUInt64() => ReadBits(64);

        /// <summary>
        /// Reads a 16-byte GUID.
        /// </summary>
        public Guid ReadFGuid()
        {
            byte[] bytes = new byte[16];
            for (int i = 0; i < 16; i++)
            {
                bytes[i] = ReadUInt8();
            }
            return new Guid(bytes);
        }

        /// <summary>
        /// Reads a UTF-8 length-prefixed string.
        /// </summary>
        public string ReadFString()
        {
            uint len = ReadUInt32();
            if (len == 0)
            {
                return string.Empty;
            }

            if (len > 1024)
            {
                Overflowed = true;
                return string.Empty;
            }
        
            byte[] bytes = new byte[len];
            for (int i = 0; i < len; i++)
            {
                bytes[i] = ReadUInt8();
            }
            // UE5 length-prefixed strings include a trailing NUL byte.
            if (bytes.Length > 0 && bytes[^1] == 0) Array.Resize(ref bytes, bytes.Length - 1);
            return Encoding.UTF8.GetString(bytes);
        }

        /// <summary>
        /// Reads an enum value as a single byte.
        /// </summary>
        public T ReadEnum<T>() where T : Enum
        {
            return (T)Enum.ToObject(typeof(T), ReadUInt8());
        }

        /// <summary>
        /// UE5 FBitReader::SerializeInt — reads bits with early-exit encoding.
        /// LSB-first, stops when mask + accumulator >= maxVal. Matches FBitWriter::SerializeInt.
        /// </summary>
        /// <param name="maxVal">The exclusive upper bound for the returned value.</param>
        /// <returns>The serialized integer value in [0, maxVal), or 0 on overflow.</returns>
        public uint ReadSerializeInt(uint maxVal)
        {
            if (maxVal <= 1) { return 0; }

            uint accumulator = 0;
            for (uint mask = 1; mask + accumulator < maxVal; mask <<= 1)
            {
                int bit = ReadBit();
                if (Overflowed) return 0;
                if (bit != 0)
                    accumulator |= mask;
            }
            return accumulator;
        }

        /// <summary>
        /// FULL-WIDTH bounded SerializeInt — inverse of <see cref="Ue5BitWriter.WriteSerializeIntFull"/>.
        /// Always reads ceil(log2(maxVal)) bits (LSB-first). NOTE (2026-09-20, superseded
        /// claim): the earlier doc's claim that this is used by the property-change handle
        /// form (ActorRootReader.DecodeProperties, sub_143F2DC60) with a full-value terminator
        /// is STALE — the client's property-change handle read is the VARIABLE-WIDTH
        /// early-exit form (<see cref="ReadSerializeInt"/>, sub_14F5520, fh oracle 904/904),
        /// and no terminator handle exists on the wire (streams end at exhaustion).
        /// This method remains as the inverse of <see cref="Ue5BitWriter.WriteSerializeIntFull"/>.
        /// </summary>
        public uint ReadSerializeIntFull(uint maxVal)
        {
            if (maxVal <= 1) { return 0; }

            uint accumulator = 0;
            uint v = maxVal - 1;
            for (int i = 0; v != 0; i++, v >>= 1)
            {
                if (ReadBit() != 0)
                    accumulator |= (uint)(1 << i);
                if (Overflowed) return 0;
            }
            return accumulator;
        }

        /// <summary>
        /// LSB-first packed uint — continuation bit is the LSB (0x01). Used for AoC custom bunch
        /// header channel and NMT index fields.
        /// </summary>
        /// <returns>The deserialized ulong, or null on overflow.</returns>
        public ulong? ReadSip()
        {
            if (Overflowed) return null;
            int before = Position;
            ulong value = 0;
            int shift = 0;
            for (int i = 0; i < 10; i++)
            {
                byte byteValue = (byte) ReadBits(8);
                if (Overflowed)
                {
                    return null;
                }
                value |= ((ulong)(byteValue >> 1) & 0x7F) << shift;
                if ((byteValue & 1) == 0)
                {
                    break;
                }
                shift += 7;
            }


            if (Position > EffectiveBits)
            {
                Position = before; Overflowed = true; return null;
            }
        
            return value;
        }

        /// <summary>
        /// MSB-first packed uint — continuation bit is the MSB (0x80). Matches UE5's
        /// SerializeIntPacked / ReadUInt32Packed used in V3 content-block fields.
        /// </summary>
        /// <returns>The deserialized ulong, or null on overflow.</returns>
        public ulong? ReadPackedUInt32()
        {
            int before = Position;
            ulong value = 0;
            int shift = 0;
            for (int i = 0; i < 10; i++)
            {
                byte byteValue = (byte) ReadBits(8);
                value |= (ulong) (byteValue & 0x7F) << shift;
                if ((byteValue & 0x80) == 0) { break; }
                shift += 7;
                if (shift >= 64) { break; }
            }

            if (Position > EffectiveBits)
            {
                Position = before;
                Overflowed = true; return null;
            }
        
            return value;
        }

        /// <summary>
        /// UE5 FString — reads a length-prefixed string (ASCII or UTF-16).
        /// Returns null on malformed data or overflow.
        /// </summary>
        /// <param name="maxChars">The maximum number of characters to read (default 1024).</param>
        /// <returns>The decoded FString, or null on malformed/overflow.</returns>
        public string? ReadFString(int maxChars)
        {
            if (Position + 32 > EffectiveBits)
            {
                Overflowed = true;
                return null;
            }
        
            int saveNum = (int) ReadUInt32();
            if (saveNum == 0)
            {
                return string.Empty;
            }
            bool isUtf16 = saveNum < 0;
            int count = isUtf16 ? -saveNum : saveNum;
        
            if (count < 1 || count > maxChars)
            {
                return null;
            }

            StringBuilder builder = new StringBuilder();
        
            if (!isUtf16)
            {
                for (int i = 0; i < count; i++)
                {
                    if (Position + 8 > EffectiveBits)
                    {
                        Overflowed = true;
                        return null;
                    }
                    char readUInt8 = (char) ReadUInt8();
                    if (readUInt8 == '\0') { break; }
                
                    builder.Append(readUInt8);
                }
                while (builder.Length + 1 < count)
                {
                    if (Position + 8 > EffectiveBits) { break; }
                    ReadUInt8();
                    builder.Append('?');
                    if (builder.Length + 1 >= count) { break; }
                }
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    if (Position + 16 > EffectiveBits)
                    {
                        Overflowed = true;
                        return null;
                    }
                    ushort readBits = (ushort) ReadBits(16);
                    if (readBits == 0) { break; }
                    builder.Append(readBits < 128 ? (char) (readBits & 0xFF) : '?');
                }
            }
        
            return builder.ToString();
        }

        /// <summary>
        /// Read <paramref name="bitCount"/> bits starting at absolute bit offset <paramref name="bitOffset"/>
        /// and return them as a byte array (LSB-first within each byte). Does NOT advance the reader's
        /// Position. Used by BunchScanner to extract payload bytes for ServerMove / SULV detection.
        /// </summary>
        public byte[] GetBytesAt(int bitOffset, int bitCount)
        {
            byte[] result = new byte[(bitCount + 7) / 8];
            for (int i = 0; i < bitCount; i++)
            {
                int byteIdx = (bitOffset + i) >> 3;
                int bitIdx = (bitOffset + i) & 7;
                if (byteIdx < _data.Length)
                {
                    result[i >> 3] |= (byte)(((_data[byteIdx] >> bitIdx) & 1) << (i & 7));
                }
            }
            return result;
        }

        /// <summary>Peek a single bit at absolute bit offset <paramref name="bitOffset"/> without advancing the reader position.</summary>
        public int PeekBit(int bitOffset)
        {
            int byteIdx = bitOffset >> 3;
            int bitIdx = bitOffset & 7;
            return byteIdx < _data.Length ? (_data[byteIdx] >> bitIdx) & 1 : 0;
        }
    }
}
