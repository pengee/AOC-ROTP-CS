namespace Aoc.Tether.Wire;

/// <summary>
/// The 40-byte, big-endian ARQ packet header used by the UDP tether transport.
/// Mirrors <c>tether::wire::Header</c> (<c>services/tether/tether_service.h:211</c>).
/// Layout: magic(4) session(4) window(4) fragment(2) dataLen(2) seq(8) nextRecv(8) ts(8).
/// </summary>
public readonly struct TetherHeader
{
    public const uint AppNumber = 42330; // 0xA4FA
    public const int HeaderSize = 40;

    public uint MagicNumber { get; init; }
    public uint SessionId { get; init; }
    public uint WindowSize { get; init; }
    public ushort FragmentNumber { get; init; }
    public ushort DataLength { get; init; }
    public long SequenceNumber { get; init; }
    public long NextExpectedReceiveSequence { get; init; }
    public long Timestamp { get; init; }

    /// <summary>Protocol version — bits [8..15] of the magic.</summary>
    public byte Version => (byte)((MagicNumber >> 8) & 0xFF);

    /// <summary>ARQ message id — low byte of the magic.</summary>
    public TetherMsgId MsgId => (TetherMsgId)(MagicNumber & 0xFF);

    /// <summary>True when the high 16 bits of the magic equal <see cref="AppNumber"/>.</summary>
    public bool IsValid => (MagicNumber >> 16) == AppNumber;

    public static uint BuildMagic(byte version, TetherMsgId id) => (AppNumber << 16) | ((uint)version << 8) | (uint)id;

    public static TetherHeader Decode(ReadOnlySpan<byte> buf)
    {
        return new TetherHeader
        {
            MagicNumber = ReadUInt32(buf, 0),
            SessionId = ReadUInt32(buf, 4),
            WindowSize = ReadUInt32(buf, 8),
            FragmentNumber = ReadUInt16(buf, 12),
            DataLength = ReadUInt16(buf, 14),
            SequenceNumber = ReadInt64(buf, 16),
            NextExpectedReceiveSequence = ReadInt64(buf, 24),
            Timestamp = ReadInt64(buf, 32),
        };
    }

    public void Encode(Span<byte> dst)
    {
        WriteUInt32(dst, 0, MagicNumber);
        WriteUInt32(dst, 4, SessionId);
        WriteUInt32(dst, 8, WindowSize);
        WriteUInt16(dst, 12, FragmentNumber);
        WriteUInt16(dst, 14, DataLength);
        WriteInt64(dst, 16, SequenceNumber);
        WriteInt64(dst, 24, NextExpectedReceiveSequence);
        WriteInt64(dst, 32, Timestamp);
    }

    // ── big-endian primitives ────────────────────────────────────────────────
    private static void WriteUInt32(Span<byte> d, int o, uint v)
    {
        d[o] = (byte)(v >> 24); d[o + 1] = (byte)(v >> 16);
        d[o + 2] = (byte)(v >> 8); d[o + 3] = (byte)v;
    }

    private static void WriteUInt16(Span<byte> d, int o, ushort v)
    {
        d[o] = (byte)(v >> 8);
        d[o + 1] = (byte)v;
    }

    private static void WriteInt64(Span<byte> d, int o, long v)
    {
        ulong u = (ulong) v;
        for (int i = 0; i < 8; i++)
        {
            d[o + i] = (byte)(u >> (56 - 8 * i));
        }
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> s, int o) => (uint) s[o] << 24 | (uint)s[o + 1] << 16 | (uint)s[o + 2] << 8 | s[o + 3];

    private static ushort ReadUInt16(ReadOnlySpan<byte> s, int o) => (ushort) (s[o] << 8 | s[o + 1]);

    private static long ReadInt64(ReadOnlySpan<byte> bytes, int o)
    {
        ulong finalValue = 0;
        for (int i = 0; i < 8; i++) finalValue = (finalValue << 8) | bytes[o + i];
        return (long) finalValue;
    }
}
