namespace Aoc.Tether.Wire
{
    /// <summary>
    /// 40-byte, big-endian ARQ packet header used by the UDP tether transport.
    /// Layout: magic(4) session(4) window(4) fragment(2) dataLen(2) seq(8) nextRecv(8) ts(8).
    /// </summary>
    public readonly struct TetherHeader
    {
        // Application identifier constant (0xA55A = 42330). High 16 bits of the magic number.
        private const uint AppNumber = 42330;

        // Total header size in bytes (40).
        public const int HeaderSize = 40;

        // Bit shift amount used to pack/unpack version and message ID within the magic number (8 bits).
        private const int Shift = 8;

        // Magic number: high 16 bits = AppNumber, bits 8-15 = protocol version, low 8 bits = message ID.
        public uint MagicNumber { get; init; }

        // Session identifier — groups related packets into a single tether session.
        public uint SessionId { get; init; }

        // ARQ sliding window size — maximum number of outstanding unacknowledged packets.
        public uint WindowSize { get; init; }

        // Fragment number within a multi-fragment message (0-based).
        public ushort FragmentNumber { get; init; }

        // Length of the Data-packet payload in bytes (excludes this 40-byte header).
        public ushort DataLength { get; init; }

        // Monotonically increasing sequence number for this direction of traffic.
        public long SequenceNumber { get; init; }

        // The next sequence number the sender expects to receive from the peer.
        public long NextExpectedReceiveSequence { get; init; }

        // Unix timestamp in milliseconds at packet creation time.
        public long Timestamp { get; init; }

        /// <summary>
        /// Protocol version extracted from bits [8..15] of the magic number.
        /// </summary>
        public byte Version => (byte) ((MagicNumber >> Shift) & 0xFF);

        /// <summary>
        /// ARQ message type extracted from the low byte of the magic number.
        /// </summary>
        public TetherMsgId MsgId => (TetherMsgId)(MagicNumber & 0xFF);

        /// <summary>
        /// True when the high 16 bits of the magic equal AppNumber (0xA55A),
        /// confirming this header uses the correct application identifier.
        /// </summary>
        public bool IsValid => (MagicNumber >> (Shift * 2)) == AppNumber;

        /// <summary>
        /// Packs AppNumber, version, and message ID into a 32-bit magic number.
        /// Layout: [AppNumber(16 bits)][version(8 bits)][message ID(8 bits)].
        /// </summary>
        /// <param name="version">Protocol version (0-255)</param>
        /// <param name="id">ARQ message type identifier</param>
        /// <returns>The constructed 32-bit magic number</returns>
        public static uint BuildMagic(byte version, TetherMsgId id) => (AppNumber << (Shift * 2)) | ((uint) version << Shift) | (uint) id;

        /// <summary>
        /// Decodes a 40-byte big-endian buffer into a TetherHeader struct.
        /// Reads each field at its fixed offset within the header layout.
        /// </summary>
        /// <param name="buffer">A 40-byte span containing the encoded header</param>
        /// <returns>The decoded TetherHeader</returns>
        public static TetherHeader Decode(ReadOnlySpan<byte> buffer) => new TetherHeader
        {
            MagicNumber = ReadUInt32(buffer, 0),
            SessionId = ReadUInt32(buffer, 4),
            WindowSize = ReadUInt32(buffer, 8),
            FragmentNumber = ReadUInt16(buffer, 12),
            DataLength = ReadUInt16(buffer, 14),
            SequenceNumber = ReadInt64(buffer, 16),
            NextExpectedReceiveSequence = ReadInt64(buffer, 24),
            Timestamp = ReadInt64(buffer, 32),
        };

        /// <summary>
        /// Encodes this TetherHeader into a 40-byte big-endian byte span.
        /// Writes each field at its fixed offset matching the Decode layout.
        /// </summary>
        /// <param name="bytes">A 40-byte span to receive the encoded header</param>
        public void Encode(Span<byte> bytes)
        {
            WriteUInt32(bytes, 0, MagicNumber);
            WriteUInt32(bytes, 4, SessionId);
            WriteUInt32(bytes, 8, WindowSize);
            WriteUInt16(bytes, 12, FragmentNumber);
            WriteUInt16(bytes, 14, DataLength);
            WriteInt64(bytes, 16, SequenceNumber);
            WriteInt64(bytes, 24, NextExpectedReceiveSequence);
            WriteInt64(bytes, 32, Timestamp);
        }

        // ── big-endian primitives ────────────────────────────────────────────────
        #region Primitives
        /// <summary>
        /// Writes uint32 as 4 big-endian bytes at the given offset.
        /// </summary>
        /// <param name="destination"></param>
        /// <param name="offset"></param>
        /// <param name="signedValue"></param>
        private static void WriteUInt32(Span<byte> destination, int offset, uint signedValue)
        {
            destination[offset] = (byte) (signedValue >> 24); destination[offset + 1] = (byte) (signedValue >> 16);
            destination[offset + 2] = (byte) (signedValue >> 8); destination[offset + 3] = (byte) signedValue;
        }

        /// <summary>
        /// Writes uint16 as 2 big-endian bytes at the given offset.
        /// </summary>
        /// <param name="destination"></param>
        /// <param name="offset"></param>
        /// <param name="signedValue"></param>
        private static void WriteUInt16(Span<byte> destination, int offset, ushort signedValue)
        {
            destination[offset] = (byte)(signedValue >> 8);
            destination[offset + 1] = (byte)signedValue;
        }

        /// <summary>
        /// Writes int64 as 8 big-endian bytes at the given offset.
        /// Casts to ulong internally to simplify bit shifting, then writes MSB-first.
        /// </summary>
        private static void WriteInt64(Span<byte> destination, int offset, long signedValue)
        {
            ulong u = (ulong) signedValue;
            for (int i = 0; i < 8; i++)
            {
                destination[offset + i] = (byte)(u >> (56 - 8 * i));
            }
        }

        // Reads 4 big-endian bytes at the given offset as a uint32.
        private static uint ReadUInt32(ReadOnlySpan<byte> array, int offset) => (uint) array[offset] << 24 | (uint) array[offset + 1] << 16 | (uint) array[offset + 2] << 8 | array[offset + 3];

        // Reads 2 big-endian bytes at the given offset as a uint16.
        private static ushort ReadUInt16(ReadOnlySpan<byte> array, int offset) => (ushort) (array[offset] << 8 | array[offset + 1]);

        /// <summary>
        /// Reads 8 big-endian bytes at the given offset as a int64.
        /// Accumulates MSB-first into a ulong, then casts to long.
        /// </summary>
        private static long ReadInt64(ReadOnlySpan<byte> array, int offset)
        {
            ulong finalValue = 0;
            for (int i = 0; i < 8; i++) finalValue = (finalValue << 8) | array[offset + i];
            return (long) finalValue;
        }
        #endregion
    }
}
