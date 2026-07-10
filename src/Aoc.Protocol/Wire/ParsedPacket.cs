// Port of protocol/wire/bunch_types.h — pure data structures for parsed UE5 bunches.

namespace Aoc.Protocol.Wire;

/// <summary>Outer packet structure (UE5 UDP payload after PacketHandler strip).</summary>
public sealed class ParsedPacket
{
    public ushort Seq;                 // 14-bit sender seq
    public ushort AckSeq;              // 14-bit last-seen receiver seq
    public uint HistWordCount;
    public uint[] History = Array.Empty<uint>();

    public bool HasPktInfo;
    public uint JitterMs;
    public bool HasSrvFrame;
    public byte FrameTimeByte;

    public ulong CustomField;          // AoC 48-bit custom field

    public int InnerStartBit;
    public int InnerEndBit;

    public List<ParsedBunch> Bunches = new();
}

/// <summary>A single bunch extracted from a packet.</summary>
public sealed class ParsedBunch
{
    public bool IsControl;
    public bool IsOpen;
    public bool IsClose;
    public uint CloseReason;
    public bool IsPaused;
    public bool IsReliable;

    public uint Channel;
    public string ChannelName = string.Empty;

    public bool HasPackageMapExports;
    public bool HasMustMapGuids;
    public bool IsPartial;
    public bool PartialInitial;
    public bool PartialHasCompExport;
    public bool PartialFinal;

    public uint ChSequence;

    public uint BunchDataBits;
    public int DataStartBit;
    public int HeaderBits;

    public bool IsCompleteBunch() => !IsPartial || (PartialInitial && PartialFinal);
}
