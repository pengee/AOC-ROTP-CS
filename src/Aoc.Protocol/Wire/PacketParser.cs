// Port of protocol/wire/packet_parser.cpp/.h — mechanical port of
// phase1_parser.py's parse_packet() / parse_bunch_header(). Same algorithm,
// field order, and validation rules as the C++ original.

using System;

namespace Aoc.Protocol.Wire;

public enum Direction { ServerToClient, ClientToServer }

public static class PacketParser
{
    // AoC outer packet header bits: Magic(32) + SessionID(2) + ClientID(3) + HandshakeBit(1) = 38
    public const int OuterHdrBits = 38;
    // Custom field between ack-history and PacketInfo — 48 bits (6 bytes)
    public const int CustomFieldBits = 48;
    public const uint MaxPktBits = 1024 * 8;
    public const uint MaxChSeq = 1024;
    public const uint MaxNetworkedHardcodedName = 511;

    public static ParsedPacket? ParsePacket(ReadOnlySpan<byte> data, Direction dir)
    {
        if (data.Length < 4) return null;

        int outerBits = Ue5Primitives.StripTermination(data);
        if (outerBits < OuterHdrBits + 64) return null;

        var r = new Ue5BitReader(data, outerBits);
        r.Position = OuterHdrBits;

        var pkt = new ParsedPacket
        {
            InnerStartBit = OuterHdrBits,
            InnerEndBit = outerBits,
        };

        // Packed header (32 bits)
        if (r.RemainingBits < 32) return null;
        uint packedHdr = r.ReadUInt32();
        pkt.HistWordCount = (uint)((packedHdr & 0xF) + 1);
        pkt.AckSeq = (ushort)((packedHdr >> 4) & 0x3FFF);
        pkt.Seq = (ushort)((packedHdr >> 18) & 0x3FFF);

        // History words
        pkt.History = new uint[pkt.HistWordCount];
        for (uint i = 0; i < pkt.HistWordCount; i++)
        {
            if (r.RemainingBits < 32) return null;
            pkt.History[i] = r.ReadUInt32();
        }

        // AoC custom field (48 bits)
        if (r.RemainingBits < CustomFieldBits) return null;
        pkt.CustomField = r.ReadBits(CustomFieldBits);

        // PacketInfo
        if (r.RemainingBits == 0) return pkt;

        pkt.HasPktInfo = r.ReadBit() != 0;
        if (pkt.HasPktInfo)
            pkt.JitterMs = r.ReadSerializeInt(1024);

        pkt.HasSrvFrame = r.ReadBit() != 0;
        if (pkt.HasSrvFrame && dir == Direction.ServerToClient)
            pkt.FrameTimeByte = r.ReadUInt8();

        // Bunch parsing loop
        const int maxBunches = 64;
        while (r.Position < outerBits && pkt.Bunches.Count < maxBunches)
        {
            var bunch = ParseBunchHeader(ref r, outerBits);
            if (bunch == null) break;

            int nextPos = bunch.DataStartBit + (int)bunch.BunchDataBits;
            if (nextPos > outerBits) break;
            r.Position = nextPos;

            pkt.Bunches.Add(bunch);
        }

        return pkt;
    }

    public static ParsedBunch? ParseBunchHeader(ref Ue5BitReader r, int contentEndBits)
    {
        var start = r.Save();

        var b = new ParsedBunch();
        b.DataStartBit = r.Position;

        b.IsControl = r.ReadBit() != 0;
        if (b.IsControl)
        {
            b.IsOpen = r.ReadBit() != 0;
            b.IsClose = r.ReadBit() != 0;
            if (b.IsClose)
                b.CloseReason = r.ReadSerializeInt(15);
        }

        b.IsPaused = r.ReadBit() != 0;
        b.IsReliable = r.ReadBit() != 0;

        var chIdx = r.ReadSip();
        if (chIdx == null || chIdx > 100000) { r.Restore(start); return null; }
        b.Channel = (uint)chIdx.Value;

        b.HasPackageMapExports = r.ReadBit() != 0;
        b.HasMustMapGuids = r.ReadBit() != 0;
        b.IsPartial = r.ReadBit() != 0;

        if (b.IsReliable)
            b.ChSequence = r.ReadSerializeInt(MaxChSeq);

        if (b.IsPartial)
        {
            b.PartialInitial = r.ReadBit() != 0;
            b.PartialHasCompExport = r.ReadBit() != 0;
            b.PartialFinal = r.ReadBit() != 0;
        }

        if (b.IsReliable || b.IsOpen)
        {
            var name = ParseStaticName(ref r);
            if (name == null) { r.Restore(start); return null; }
            b.ChannelName = name;
        }

        b.BunchDataBits = r.ReadSerializeInt(MaxPktBits);

        if (b.BunchDataBits > (uint)(contentEndBits - r.Position + 16))
        {
            r.Restore(start);
            return null;
        }

        b.DataStartBit = r.Position;
        b.HeaderBits = r.Position - start.Pos;

        return b;
    }

    public static string? ParseStaticName(ref Ue5BitReader r)
    {
        if (r.RemainingBits < 1) return null;
        int isHardcoded = r.ReadBit();
        if (isHardcoded != 0)
        {
            var idx = r.ReadSip();
            if (idx == null) return null;
            return $"EName[{idx.Value}]";
        }
        var name = r.ReadFString();
        if (name == null) return null;
        if (r.RemainingBits < 32) return null;
        uint num = r.ReadUInt32();
        if (num != 0) return name + "_" + num;
        return name;
    }
}
