namespace Aoc.Tether.Wire;

/// <summary>
/// 40-byte, big-endian ARQ packet header used by the UDP tether transport.
/// Layout: magic(4) session(4) window(4) fragment(2) dataLen(2) seq(8) nextRecv(8) ts(8).
/// </summary>
public readonly struct TetherHeader
{
    // 0xA4FA
    public const uint AppNumber = 42330;
    public const int HeaderSize = 40;
    private const int Shift = 8;

    public uint MagicNumber { get; init; }
    public uint SessionId { get; init; }
    public uint WindowSize { get; init; }
    public ushort FragmentNumber { get; init; }
    public ushort DataLength { get; init; }
    public long SequenceNumber { get; init; }
    public long NextExpectedReceiveSequence { get; init; }
    public long Timestamp { get; init; }

    /// <summary>
    /// Protocol version — bits [8..15] of the magic.
    /// </summary>
    public byte Version => (byte) ((MagicNumber >> Shift) & 0xFF);

    /// <summary>
    /// ARQ message id — low byte of the magic.
    /// </summary>
    public TetherMsgId MsgId => (TetherMsgId)(MagicNumber & 0xFF);

    /// <summary>
    /// True when the high 16 bits of the magic equal 
    /// </summary>
    public bool IsValid => (MagicNumber >> (Shift * 2)) == AppNumber;

    public static uint BuildMagic(byte version, TetherMsgId id) => (AppNumber << (Shift * 2)) | ((uint) version << Shift) | (uint) id;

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
    
    private static void WriteUInt32(Span<byte> destination, int offset, uint signedValue)
    {
        destination[offset] = (byte) (signedValue >> 24); destination[offset + 1] = (byte) (signedValue >> 16);
        destination[offset + 2] = (byte) (signedValue >> 8); destination[offset + 3] = (byte) signedValue;
    }

    private static void WriteUInt16(Span<byte> destination, int offset, ushort signedValue)
    {
        destination[offset] = (byte)(signedValue >> 8);
        destination[offset + 1] = (byte)signedValue;
    }

    private static void WriteInt64(Span<byte> destination, int offset, long signedValue)
    {
        ulong u = (ulong) signedValue;
        for (int i = 0; i < 8; i++)
        {
            destination[offset + i] = (byte)(u >> (56 - 8 * i));
        }
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> array, int offset) => (uint) array[offset] << 24 | (uint) array[offset + 1] << 16 | (uint) array[offset + 2] << 8 | array[offset + 3];

    private static ushort ReadUInt16(ReadOnlySpan<byte> array, int offset) => (ushort) (array[offset] << 8 | array[offset + 1]);

    private static long ReadInt64(ReadOnlySpan<byte> array, int offset)
    {
        ulong finalValue = 0;
        for (int i = 0; i < 8; i++) finalValue = (finalValue << 8) | array[offset + i];
        return (long) finalValue;
    }
}
