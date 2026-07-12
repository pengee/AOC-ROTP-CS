namespace Aoc.Protocol.Wire;

/// <summary>
/// Direction of a UE5 packet on the wire.
/// </summary>
public enum PacketDirection { ServerToClient, ClientToServer }

/// <summary>
/// Parses UE5 game packets from raw bytes. Extracts the outer header (sequence, history window),
/// AoC 48-bit custom field, PacketInfo flags, and iterates through all FNetBunches.
/// </summary>
public static class PacketParser
{
    // AoC outer packet header bits: Magic(32) + SessionID(2) + ClientID(3) + HandshakeBit(1) = 38.
    public const int OuterHdrBits = 38;
    // Custom field between ack-history and PacketInfo — 48 bits (6 bytes).
    public const int CustomFieldBits = 48;
    // Maximum packet bit count: 1024 * 8.
    public const uint MaxPktBits = 1024 * 8;
    // Maximum channel sequence value for reliable bunch check sequences.
    public const uint MaxChSeq = 1024;
    // Maximum hardcoded EName index (511).
    public const uint MaxNetworkedHardcodedName = 511;

    /// <summary>
    /// Parse a complete UE5 game packet from raw bytes. Strips the UE5 termination bit, reads
    /// the 38-bit outer header, ack/history window, AoC custom field, PacketInfo, and all FNetBunches.
    /// </summary>
    /// <param name="data">The raw packet bytes (including termination bit).</param>
    /// <param name="direction">The packet direction (ServerToClient or ClientToServer).</param>
    /// <returns>The parsed packet with its bunches, or null if the data is too short.</returns>
    public static ParsedPacket? ParsePacket(ReadOnlySpan<byte> data, PacketDirection direction)
    {
        if (data.Length < 4)
        {
            return null;
        }

        int outerBits = Ue5Primitives.StripTermination(data);
        if (outerBits < OuterHdrBits + 64)
        {
            return null;
        }

        Ue5BitReader reader = new Ue5BitReader(data, outerBits)
        {
            Position = OuterHdrBits
        };

        ParsedPacket packet = new ParsedPacket
        {
            InnerStartBit = OuterHdrBits,
            InnerEndBit = outerBits,
        };

        // Packed header (32 bits)
        if (reader.RemainingBits < 32) { return null; }
        
        uint packedHdr = reader.ReadUInt32();
        packet.HistWordCount = ((packedHdr & 0xF) + 1);
        packet.AckSeq = (ushort) ((packedHdr >> 4) & 0x3FFF);
        packet.Sequence = (ushort) ((packedHdr >> 18) & 0x3FFF);

        // History words
        packet.History = new uint[packet.HistWordCount];
        for (uint i = 0; i < packet.HistWordCount; i++)
        {
            if (reader.RemainingBits < 32) { return null; }
            packet.History[i] = reader.ReadUInt32();
        }

        // AoC custom field (48 bits)
        if (reader.RemainingBits < CustomFieldBits) { return null; }
        packet.CustomField = reader.ReadBits(CustomFieldBits);

        // PacketInfo
        if (reader.RemainingBits == 0) { return packet; }

        packet.HasPacketInfo = reader.ReadBit() != 0;
        if (packet.HasPacketInfo)
        {
            packet.JitterMs = reader.ReadSerializeInt(1024);
        }

        packet.HasServerFrame = reader.ReadBit() != 0;
        if (packet.HasServerFrame && direction == PacketDirection.ServerToClient)
        {
            packet.FrameTimeByte = reader.ReadUInt8();
        }

        // Bunch parsing loop
        const int maxBunches = 64;
        while (reader.Position < outerBits && packet.Bunches.Count < maxBunches)
        {
            ParsedBunch? bunch = ParseBunchHeader(ref reader, outerBits);
            if (bunch == null) { break; }

            int nextPos = bunch.DataStartBit + (int) bunch.BunchDataBits;
            if (nextPos > outerBits) { break; }
            reader.Position = nextPos;

            packet.Bunches.Add(bunch);
        }

        return packet;
    }

    /// <summary>
    /// Parse a single FNetBunch header from the bit reader. Reads control flags, channel info,
    /// partial-bunch state, channel name, and data bit count. Returns null if parsing fails.
    /// </summary>
    /// <param name="reader">The bit reader positioned at the bunch header start (passed by ref to preserve cursor advances).</param>
    /// <param name="contentEndBits">The total bit count of the packet payload (used for bounds validation).</param>
    /// <returns>The parsed bunch, or null if the header is invalid.</returns>
    public static ParsedBunch? ParseBunchHeader(ref Ue5BitReader reader, int contentEndBits)
    {
        Ue5BitReader.Snapshot start = reader.Save();

        ParsedBunch bunch = new ParsedBunch
        {
            DataStartBit = reader.Position,
            IsControl = reader.ReadBit() != 0
        };

        if (bunch.IsControl)
        {
            bunch.IsOpen = reader.ReadBit() != 0;
            bunch.IsClose = reader.ReadBit() != 0;
            if (bunch.IsClose)
            {
                bunch.CloseReason = reader.ReadSerializeInt(15);
            }
        }

        bunch.IsPaused = reader.ReadBit() != 0;
        bunch.IsReliable = reader.ReadBit() != 0;

        ulong? channel = reader.ReadSip();
        if (channel is null or > 100000)
        {
            reader.Restore(start);
            return null;
        }
        
        bunch.Channel = (uint) channel.Value;

        bunch.HasPackageMapExports = reader.ReadBit() != 0;
        bunch.HasMustMapGuids = reader.ReadBit() != 0;
        bunch.IsPartial = reader.ReadBit() != 0;

        if (bunch.IsReliable)
        {
            bunch.CheckSequence = reader.ReadSerializeInt(MaxChSeq);
        }

        if (bunch.IsPartial)
        {
            bunch.PartialInitial = reader.ReadBit() != 0;
            bunch.PartialHasCompExport = reader.ReadBit() != 0;
            bunch.PartialFinal = reader.ReadBit() != 0;
        }

        if (bunch.IsReliable || bunch.IsOpen)
        {
            string? name = ParseStaticName(ref reader);
            if (name == null)
            {
                reader.Restore(start);
                return null;
            }
            bunch.ChannelName = name;
        }

        bunch.BunchDataBits = reader.ReadSerializeInt(MaxPktBits);

        if (bunch.BunchDataBits > (uint) (contentEndBits - reader.Position + 16))
        {
            reader.Restore(start);
            return null;
        }

        bunch.DataStartBit = reader.Position;
        bunch.HeaderBits = reader.Position - start.Pos;

        return bunch;
    }

    /// <summary>
    /// Parse a static FName from the wire: either a hardcoded EName index or a FString with optional numeric suffix.
    /// </summary>
    /// <param name="reader">The bit reader positioned at the name data (passed by ref to preserve cursor advances).</param>
    /// <returns>The parsed name string (e.g., "EName[42]" or "UWorld"), or null if parsing fails.</returns>
    public static string? ParseStaticName(ref Ue5BitReader reader)
    {
        if (reader.RemainingBits < 1) { return null; }
        
        int isHardcoded = reader.ReadBit();
        
        if (isHardcoded != 0)
        {
            ulong? index = reader.ReadSip();
            return index == null ? null : $"EName[{index.Value}]";
        }
        
        string? name = reader.ReadFString();
        if (name == null) { return null; }
        
        if (reader.RemainingBits < 32) { return null; }
        
        uint num = reader.ReadUInt32();
        if (num != 0)
        {
            return name + "_" + num;
        }
        
        return name;
    }
}
