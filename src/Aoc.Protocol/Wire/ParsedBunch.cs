

namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// A single bunch extracted from a packet.
    /// </summary>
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

        public uint BunchDataBits;
        public int DataStartBit;
        public int HeaderBits;

        public uint CheckSequence;
    
        public bool IsCompleteBunch() => !IsPartial || (PartialInitial && PartialFinal);
    }
}
