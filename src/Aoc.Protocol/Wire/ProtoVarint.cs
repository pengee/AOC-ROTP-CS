namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Canonical protobuf base-128 varint codec for the emulator.
    /// Shared by Tether and XClient implementations.
    /// </summary>
    public static class ProtoVarint
    {
        /// <summary>
        /// Writes a varint into a span. Returns number of bytes written.
        /// </summary>
        public static int Write(Span<byte> dst, ulong value)
        {
            int i = 0;
            do
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;
                if (value != 0)
                {
                    b |= 0x80;
                }
                dst[i++] = b;
            } while (value != 0);
            return i;
        }

        /// <summary>
        /// Writes a varint into a List&lt;byte&gt;.
        /// </summary>
        public static void Write(List<byte> dst, ulong value)
        {
            do
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;
                if (value != 0)
                {
                    b |= 0x80;
                }
                dst.Add(b);
            } while (value != 0);
        }

        /// <summary>
        /// Tries to read a varint from a span.
        /// </summary>
        public static bool TryRead(ReadOnlySpan<byte> src, int offset, out ulong value, out int consumed)
        {
            value = 0;
            consumed = 0;
            int shift = 0;
            while (offset < src.Length && consumed < 10)
            {
                byte b = src[offset++];
                consumed++;
                value |= ((ulong)(b & 0x7F)) << shift;
                if ((b & 0x80) == 0)
                {
                    return true;
                }
                shift += 7;
                if (shift >= 64) break;
            }
            return false;
        }

        /// <summary>
        /// Convenience for ref int offset style used by existing code.
        /// </summary>
        public static bool TryRead(ReadOnlySpan<byte> src, ref int offset, out ulong value)
        {
            int start = offset;
            bool ok = TryRead(src, start, out value, out int consumed);
            if (ok)
            {
                offset += consumed;
            }
            return ok;
        }
    }
}
