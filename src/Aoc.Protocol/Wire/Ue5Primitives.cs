using System.Text;

namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Static utility methods for UE5 wire-format primitives: termination bit stripping,
    /// GUID-to-hex conversion, and hex dump logging.
    /// </summary>
    public static class Ue5Primitives
    {
        /// <summary>
        /// Strip the UE5 PacketHandler termination bit. Returns effective bit count
        /// (everything BEFORE the trailing '1' + zero-padding).
        /// </summary>
        /// <param name="data">The raw byte buffer containing the termination bit.</param>
        /// <returns>The effective bit count excluding the termination bit and zero padding.</returns>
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
        /// Parse FGuid from 16 little-endian bytes into a 32-character lowercase hex string.
        /// </summary>
        /// <param name="guid">The 16-byte GUID in little-endian byte order.</param>
        /// <returns>A 32-character lowercase hex string (e.g., "00000001000000020000000300000004").</returns>
        public static string GuidToHex(ReadOnlySpan<byte> guid)
        {
            uint a = BitConverter.ToUInt32(guid[..4]);
            uint bv = BitConverter.ToUInt32(guid.Slice(4, 4));
            uint c = BitConverter.ToUInt32(guid.Slice(8, 4));
            uint d = BitConverter.ToUInt32(guid.Slice(12, 4));
            return $"{a:x8}{bv:x8}{c:x8}{d:x8}";
        }

        /// <summary>
        /// Hex dump for logging, capped at max bytes. Outputs space-separated hex pairs with a truncation note if needed.
        /// </summary>
        /// <param name="data">The byte span to dump.</param>
        /// <param name="max">The maximum number of bytes to display (default 256).</param>
        /// <returns>A space-separated hex string, optionally ending with " ... (N B total)" if truncated.</returns>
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
}
