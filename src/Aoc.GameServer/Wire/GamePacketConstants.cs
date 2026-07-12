// Phase A — UE5 game-packet framing constants (game_server.h: write_sc_packet_prefix,
// ClientState custom field, FNetPacketNotify packed header).
// All bit math is LSB-first via Aoc.Protocol.Wire.Ue5BitReader/Writer.

namespace Aoc.GameServer.Wire;

public static class GamePacketConstants
{
    /// <summary>AoC magic header (bytes: 96 76 0c 50), 32 bits.</summary>
    public const uint MagicHeader = 0x500c7696;

    /// <summary>NetworkVersion echoed in the UE5 handshake (MITM capture 2026-02-18).</summary>
    public const uint NetworkVersion = 0xa42f624e;

    /// <summary>Outer layer: magic(32) + session(2) + client(3) + handshake(1) = 38 bits.</summary>
    public const int OuterHeaderBits = 38;

    /// <summary>FNetPacketNotify packed header (32 bits: seq<<18 | acked<<4 | histCount-1).</summary>
    public const int PacketNotifyBits = 32;

    /// <summary>C→S custom field: 48 bits = 6 bytes (the client's StatelessConnect
    /// ext, captured in GameServer.HandleInitial). The server parses C→S packets
    /// with this width.</summary>
    public const int CustomFieldBits = 48;

    public const int CustomFieldBytes = 6;

    /// <summary>S→C custom field: 48 bits = 6 bytes. The C++ reference
    /// (game_server.h: ClientState::CUSTOM_FIELD_BYTES = 6 / CUSTOM_FIELD_BITS = 48)
    /// writes exactly 6 bytes and the real client parses it correctly — the client
    /// reaches in-game with a 6-byte S→C field. A 7-byte field misaligns every S→C
    /// bunch by 8 bits (the client reads 6) → "Bunch header overflowed" on the NMT
    /// Challenge → client never sends Login → stall at Hello. Same width as C→S.</summary>
    public const int ScCustomFieldBits = 48;

    public const int ScCustomFieldBytes = 6;

    /// <summary>Sequence number mask (14-bit, 0-16383) per UE5 FNetPacketNotify.</summary>
    public const ushort SeqMask = 0x3FFF;

    /// <summary>S>C reliable channel sequence is 12-bit.</summary>
    public const int MaxChSequence = 4096;
}
