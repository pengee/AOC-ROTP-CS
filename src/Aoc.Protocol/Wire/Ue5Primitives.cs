// Port of the remaining ue5:: helpers in protocol/wire/ue5_primitives.h:
// strip_termination / add_termination (byte-level), guid_to_hex, hex_dump.

using System.Text;

namespace Aoc.Protocol.Wire;

public static class Ue5Primitives
{
    /// <summary>
    /// Strip the UE5 PacketHandler termination bit. Returns effective bit count
    /// (everything BEFORE the trailing '1' + zero-padding).
    /// </summary>
    public static int StripTermination(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0) { return 0; }
        byte last = data[^1];
        int bits = data.Length * 8;
        if (last != 0)
        {
            bits--;
            while ((last & 0x80) == 0)
            {
                last <<= 1;
                bits--;
            }
        }
        return bits;
    }

    /// <summary>
    /// Parse FGuid from 16 LE bytes into a 32-char lowercase hex string.
    /// </summary>
    /// <param name="guid"></param>
    /// <returns></returns>
    public static string GuidToHex(ReadOnlySpan<byte> guid)
    {
        uint a = BitConverter.ToUInt32(guid[..4]);
        uint bv = BitConverter.ToUInt32(guid.Slice(4, 4));
        uint c = BitConverter.ToUInt32(guid.Slice(8, 4));
        uint d = BitConverter.ToUInt32(guid.Slice(12, 4));
        return $"{a:x8}{bv:x8}{c:x8}{d:x8}";
    }

    /// <summary>
    /// Hex dump for logging, capped at max bytes.
    /// </summary>
    /// <param name="data"></param>
    /// <param name="max"></param>
    /// <returns></returns>
    public static string HexDump(ReadOnlySpan<byte> data, int max = 256)
    {
        StringBuilder builder = new StringBuilder();
        int show = Math.Min(data.Length, max);
        for (int i = 0; i < show; i++)
        {
            builder.Append(data[i].ToString("x2"));
            if (i + 1 < show)
            {
                builder.Append(' ');
            }
        }

        if (data.Length > max)
        {
            builder.Append($" ... ({data.Length}B total)");
        }
        
        return builder.ToString();
    }
}
