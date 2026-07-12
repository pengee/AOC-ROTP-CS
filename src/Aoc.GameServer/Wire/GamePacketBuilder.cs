// Phase A — S>C packet builder. Mirrors game_server.h write_sc_packet_prefix
// (outer 38 + FNetPacketNotify packed 32 + history words + AoC custom field),
// then the caller appends a PacketInfo + bunch bits + termination.

using Aoc.Protocol.Wire;
using Aoc.GameServer.Net;

namespace Aoc.GameServer.Wire;

public sealed class GamePacketBuilder
{
    private readonly Ue5BitWriter _w = new(8192);

    public Ue5BitWriter Writer => _w;

    public void WriteOuterHeader(uint magic, byte session, byte client, bool handshake)
    {
        _w.WriteBits(magic, 32);
        _w.WriteBits(session, 2);
        _w.WriteBits(client, 3);
        _w.WriteBits(handshake ? 1u : 0u, 1);
    }

    public void WritePacketNotify(ushort seq, ushort ackedSeq, uint[]? historyWords = null)
    {
        int histCount = historyWords?.Length ?? 1;
        uint packed = ((uint)(seq & GamePacketConstants.SeqMask) << 18)
                    | ((uint)(ackedSeq & GamePacketConstants.SeqMask) << 4)
                    | ((uint)((histCount - 1) & 0x0F));
        _w.WriteBits(packed, 32);
        if (historyWords != null)
            foreach (uint h in historyWords) _w.WriteBits(h, 32);
        else
            _w.WriteBits(0xFFFFFFFFu, 32);
    }

    public void WriteCustomField(ReadOnlySpan<byte> field)
    {
        foreach (byte b in field) _w.WriteBits(b, 8);
    }

    public void WritePacketInfo(bool hasPktInfo, uint jitter, bool hasFrameTime)
    {
        _w.WriteBits(hasPktInfo ? 1u : 0u, 1);
        _w.WriteBits(jitter, 10);
        _w.WriteBits(hasFrameTime ? 1u : 0u, 1);
    }

    /// <summary>Append the server-side prefix for a connected client.</summary>
    /// <param name="customFieldBits">Custom-field width on this direction. The real
    /// client parses a 48-bit (6-byte) S→C field — same width as C→S, matching the
    /// C++ reference (game_server.h: ClientState::CUSTOM_FIELD_BYTES = 6). A 7-byte
    /// field misaligns every S→C bunch by 8 bits and breaks NMT. Defaults to S→C.</param>
    public void WriteServerPrefix(ClientSession cs, bool handshakeBit, uint[]? historyWords = null,
        int customFieldBits = GamePacketConstants.ScCustomFieldBits)
    {
        WriteOuterHeader(cs.MagicHeader, cs.SessionId, cs.ClientId, handshakeBit);
        WritePacketNotify(cs.OutSeq, cs.InAckSeq, historyWords);
        // AoC custom field. Mirrors game_server.h: write_sc_packet_prefix — written
        // only when captured (the C++ omits it entirely otherwise), so we skip it to
        // stay byte-exact. Bounds the write to customFieldBits to honor the caller.
        if (cs.CustomFieldCaptured && cs.CustomField != null && cs.CustomField.Length > 0)
        {
            int byteCount = Math.Min(customFieldBits / 8, cs.CustomField.Length);
            WriteCustomField(cs.CustomField.AsSpan(0, byteCount));
        }
    }

    public byte[] Finish()
    {
        // AoC sends an extra sentinel '1' bit BEFORE the UE5 termination bit.
        _w.WriteBits(1u, 1);
        _w.AddTermination();
        return _w.ToArray();
    }

    /// <summary>
    /// Wrap a pre-built bunch payload into a complete S&gt;C game packet:
    /// server prefix (outer + PacketNotify + custom field) + PacketInfo + bunch
    /// bits + UE5 termination. Used by Phase F to deliver spawn/delta bunches.
    /// </summary>
    public byte[] BuildGamePacket(ClientSession cs, ReadOnlySpan<byte> bunch, uint[]? historyWords = null)
    {
        WriteServerPrefix(cs, false, historyWords);
        // Advance our outgoing sequence number, matching C++ wrap_and_send_with_state
        // (the S>C seq is bumped as each packet is emitted, not by the caller).
        cs.OutSeq = (ushort)((cs.OutSeq + 1) & GamePacketConstants.SeqMask);
        WritePacketInfo(true, 1023, false);
        WriteBitRange(_w, bunch, 0, bunch.Length * 8);
        return Finish();
    }

    /// <summary>
    /// Build a keepalive (heartbeat) S&gt;C packet with no bunch payload. Advances
    /// the outgoing sequence number so the client's NetConnection doesn't time out
    /// while we wait for LoadMap to finish (mirrors C++ send_keepalive_for).
    /// </summary>
    public byte[] BuildKeepalive(ClientSession cs, uint[]? historyWords = null)
    {
        WriteServerPrefix(cs, false, historyWords);
        cs.OutSeq = (ushort)((cs.OutSeq + 1) & GamePacketConstants.SeqMask);
        WritePacketInfo(true, 1023, false);
        return Finish();
    }

    /// <summary>Copy <paramref name="bitCount"/> bits from <paramref name="src"/> into <paramref name="w"/>.</summary>
    private static void WriteBitRange(Ue5BitWriter w, ReadOnlySpan<byte> src, int srcBitOffset, int bitCount)
    {
        for (int i = 0; i < bitCount; i++)
        {
            int byteIdx = (srcBitOffset + i) >> 3;
            int bitIdx = (srcBitOffset + i) & 7;
            int bit = (src[byteIdx] >> bitIdx) & 1;
            w.WriteBits((ulong)bit, 1);
        }
    }
}
