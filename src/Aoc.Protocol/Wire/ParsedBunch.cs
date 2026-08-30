namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// A single bunch extracted from a packet.
    /// </summary>
    public sealed class ParsedBunch
    {
        // True if this is a control bunch (NMT opcode, not replication data).
        public bool IsControl;
        
        // True if this bunch opens a new channel.
        public bool IsOpen;
        
        // True if this bunch closes a channel.
        public bool IsClose;
        
        // The close reason code when IsClose is true.
        public uint CloseReason;

        // True if the channel is paused.
        public bool IsPaused;

        // True if this bunch is reliable (must be received).
        public bool IsReliable;

        // The channel index this bunch belongs to.
        public uint Channel;
        
        // The human-readable channel name (e.g., "NetworkMessageTransport").
        public string ChannelName = string.Empty;

        // The channel name resolved to a human-readable FName via FNameResolver
        // (e.g. "EName[102]" -> "Actor"). Additive: ChannelName keeps the raw token so
        // header-only assertions stay valid; use this for decoded/transcript output.
        public string ChannelNameResolved => FNameResolver.ResolveEName(ChannelName);

        // True if this bunch contains package map export entries.
        public bool HasPackageMapExports;
        
        // True if this bunch contains must-map GUIDs.
        public bool HasMustMapGuids;

        // True if this is a partial bunch (split across multiple packets).
        public bool IsPartial;
        
        // True if this is the first part of a partial bunch sequence.
        public bool PartialInitial;
        
        // True if this partial bunch contains compressed exports.
        public bool PartialHasCompExport;
        
        // True if this is the final part of a partial bunch sequence.
        public bool PartialFinal;

        // The number of bits in the bunch data payload (excluding header).
        public uint BunchDataBits;
        
        // The bit offset where the bunch data starts within the packet.
        public int DataStartBit;
        
        // The number of bits used by the bunch header.
        public int HeaderBits;

        // The check sequence value for packet ordering verification.
        public uint CheckSequence;

        // Returns true if this bunch is complete (not partial, or both initial and final).
        public bool IsCompleteBunch() => !IsPartial || (PartialInitial && PartialFinal);

        // Semantic classification derived from the header flags (BunchTypeClassifier).
        public BunchType Kind => BunchTypeClassifier.Classify(this);
    }
}
