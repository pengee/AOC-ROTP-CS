namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Game-packet framing constants from game_server.h: AoC magic header, network version,
    /// outer header bit widths, custom field sizes (C→S and S→C), sequence masks, and channel sequence limits.
    /// </summary>
    public static class GamePacketConstants
    {
        // AoC magic header (bytes: 96 76 0c 50), 32 bits.
        public const uint MagicHeader = 0x500c7696;

        // NetworkVersion echoed in the UE5 handshake (MITM capture 2026-02-18).
        public const uint NetworkVersion = 0xa42f624e;

        // Outer layer: magic(32) + session(2) + client(3) + handshake(1) = 38 bits.
        public const int OuterHeaderBits = 38;

        // FNetPacketNotify packed header (32 bits: seq<<18 | acked<<4 | histCount-1).
        public const int PacketNotifyBits = 32;

        // C→S custom field: 48 bits = 6 bytes (the client's StatelessConnect ext, captured in GameServer.HandleInitial)
        // Server parses C→S packets with this width.
        public const int CustomFieldBits = 48;

        // C→S custom field byte count: 6.
        public const int CustomFieldBytes = 6;

        // S→C custom field: 48 bits = 6 bytes
        // Writes exactly 6 bytes and the real client parses it correctly
        // The client reaches in-game with a 6-byte S→C field. A 7-byte field misaligned every S→C bunch by 8 bits
        // The client reads 6) → "Bunch header overflowed" on the NMT Challenge → client never sends Login → stall at Hello
        // Same width as C→S
        public const int ScCustomFieldBits = 48;

        // S→C custom field byte count: 6.
        public const int ScCustomFieldBytes = 6;

        // Sequence number mask (14-bit, 0-16383) per UE5 FNetPacketNotify.
        public const ushort SeqMask = 0x3FFF;

        // S>C reliable channel sequence is 12-bit.
        public const int MaxChSequence = 4096;
    }
}
