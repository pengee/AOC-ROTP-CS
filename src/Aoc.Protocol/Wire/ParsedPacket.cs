// Port of protocol/wire/bunch_types.h — pure data structures for parsed UE5 bunches.

namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Outer packet structure (UE5 UDP payload after PacketHandler strip).
    /// </summary>
    public sealed class ParsedPacket
    {
        // 14-bit sender seq
        public ushort Sequence;
    
        // 14-bit last-seen receiver seq
        public ushort AckSeq;
    
        public uint HistWordCount;
    
        public uint[] History = Array.Empty<uint>();

        public bool HasPacketInfo;
        public uint JitterMs;
        public bool HasServerFrame;
        public byte FrameTimeByte;

        // AoC 48-bit custom field
        public ulong CustomField;

        public int InnerStartBit;
        public int InnerEndBit;

        public List<ParsedBunch> Bunches = [];
    }
}