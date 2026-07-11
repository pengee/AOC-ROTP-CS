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

    /// <summary>AoC custom field: 48 bits = 6 bytes (matches C++ CUSTOM_FIELD_BITS/48).</summary>
    public const int CustomFieldBits = 48;

    public const int CustomFieldBytes = 6;

    // NOTE: C++ comments claim S>C custom field is 56 bits (7 bytes); the shipped
    // build writes 6 (ClientState::CUSTOM_FIELD_BYTES). Mirroring the code. Flip to
    // 7 if the live client rejects S>C packets with "FaultDisconnect ... ZeroLastByte".

    /// <summary>Sequence number mask (14-bit, 0-16383) per UE5 FNetPacketNotify.</summary>
    public const ushort SeqMask = 0x3FFF;

    /// <summary>S>C reliable channel sequence is 12-bit.</summary>
    public const int MaxChSequence = 4096;
}
