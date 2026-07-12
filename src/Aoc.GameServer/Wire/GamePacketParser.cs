// Phase A — parsed game-data packet (C>S or S>C after the UE5 handshake).
// Mirrors game_server.h handle_game_data: outer 38 bits + FNetPacketNotify
// packed header + history words + AoC custom field (48 bits) + PacketInfo.

using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire;

public sealed class GamePacketParser
{
    public bool IsHandshake;
    public uint MagicHeader;
    public byte SessionId;
    public byte ClientId;

    // FNetPacketNotify
    public ushort Seq;
    public ushort AckedSeq;
    public uint[] HistoryWords = Array.Empty<uint>();

    // AoC custom field (48 bits / 6 bytes) — present only on game-data packets.
    public byte[]? CustomField;

    // PacketInfo (AoC variant, parsed after the custom field).
    public bool HasPktInfo;
    public uint Jitter;
    public bool HasFrameTime;

    /// <summary>Bit offset where bunch payload begins (after PacketInfo).</summary>
    public int BunchStartBit;

    public int EffectiveBits;

    /// <summary>Original datagram, kept so callers can build a positioned reader.</summary>
    private byte[] _data = Array.Empty<byte>();

    public ReadOnlySpan<byte> Data => _data;

    public static bool TryParse(ReadOnlySpan<byte> data, out GamePacketParser p)
        => TryParse(data, out p, GamePacketConstants.CustomFieldBits);

    /// <summary>
    /// Parse a game-data packet. <paramref name="customFieldBits"/> is the width of
    /// the AoC custom field on this direction: 48 (6 bytes) for both C→S and S→C.
    /// The real client parses a 6-byte S→C field, matching the C++ reference
    /// (game_server.h: ClientState::CUSTOM_FIELD_BYTES = 6 / write_sc_packet_prefix).
    /// A 7-byte S→C field mis-aligns every bunch by 8 bits.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out GamePacketParser p, int customFieldBits)
    {
        p = new GamePacketParser();
        p._data = data.ToArray();
        if (data.Length < 5) return false;

        int eff = Ue5Primitives.StripTermination(data);
        var r = new Ue5BitReader(data, eff);

        p.MagicHeader = (uint)r.ReadBits(32);
        p.SessionId = (byte)r.ReadBits(2);
        p.ClientId = (byte)r.ReadBits(3);
        p.IsHandshake = r.ReadBits(1) != 0;

        if (p.IsHandshake)
        {
            p.EffectiveBits = eff;
            return true; // handshake handled by the connect layer
        }

        uint packed = (uint)r.ReadBits(32);
        p.Seq = (ushort)((packed >> 18) & 0x3FFF);
        p.AckedSeq = (ushort)((packed >> 4) & 0x3FFF);
        int histCount = (int)((packed & 0x0F) + 1);
        p.HistoryWords = new uint[histCount];
        for (int i = 0; i < histCount; i++)
            p.HistoryWords[i] = (uint)r.ReadBits(32);

        // AoC custom field. 48 bits (6 bytes) on both directions; the captured
        // client ext is echoed verbatim (no zero-padding).
        int customFieldBytes = customFieldBits / 8;
        if (r.Position + customFieldBits <= eff)
        {
            p.CustomField = new byte[customFieldBytes];
            for (int i = 0; i < customFieldBytes; i++)
                p.CustomField[i] = (byte)r.ReadBits(8);
        }

        // PacketInfo: hasPktInfo(1) + jitter(10) + hasFrameTime(1).
        // The 10-bit jitter is only present when hasPktInfo is set (game_server.h
        // parse_packet gates it); otherwise read straight through to hasFrameTime.
        p.HasPktInfo = r.ReadBits(1) != 0;
        p.Jitter = p.HasPktInfo ? (uint)r.ReadBits(10) : 0u;
        p.HasFrameTime = r.ReadBits(1) != 0;

        p.BunchStartBit = r.Position;
        p.EffectiveBits = eff;
        return true;
    }

    /// <summary>Create a reader positioned at the start of the bunch payload.</summary>
    public Ue5BitReader CreateBunchReader()
    {
        var r = new Ue5BitReader(Data, EffectiveBits);
        r.Position = BunchStartBit;
        return r;
    }
}
