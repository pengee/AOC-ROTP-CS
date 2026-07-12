namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Outer packet structure (UE5 UDP payload after PacketHandler strip).
    /// Contains sequence numbers, history window, packet info flags, AoC custom field,
    /// and the list of parsed FNetBunches extracted from the payload.
    /// </summary>
    public sealed class ParsedPacket
    {
        // The 14-bit sender sequence number.
        public ushort Sequence;

        // The 14-bit last-seen receiver sequence number (acknowledged by sender).
        public ushort AckSeq;

        // The number of history window words.
        public uint HistWordCount;

        // The history window array tracking previously sent packet sequences.
        public uint[] History = Array.Empty<uint>();

        // True if this packet has a PacketInfo field (jitter + server frame time).
        public bool HasPacketInfo;
        // Jitter in milliseconds (present when HasPacketInfo is true).
        public uint JitterMs;
        // True if the PacketInfo includes a server frame time byte.
        public bool HasServerFrame;
        // The server frame time byte (present when HasServerFrame is true).
        public byte FrameTimeByte;

        // The AoC 48-bit custom field (6 bytes, parsed from the UE5 bunch header).
        public ulong CustomField;

        // The bit offset where the inner FNetPacketNotify data starts.
        public int InnerStartBit;
        // The bit offset where the inner FNetPacketNotify data ends.
        public int InnerEndBit;

        // The list of FNetBunches extracted from this packet.
        public List<ParsedBunch> Bunches = [];
    }
}