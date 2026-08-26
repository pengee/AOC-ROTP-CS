namespace Aoc.Tether.Wire
{
    /// <summary>
    /// Protobuf base-128 varint codec (wire type 0). Hand-rolled to match
    /// <c>tether::proto</c> (<c>services/tether/tether_service.h:84</c>) — the UDP
    /// tether payload is a minimal length-delimited protobuf, not gRPC-framed.
    /// </summary>
    public static class Varint
    {
        /// <summary>
        /// Encodes an unsigned long as a protobuf base-128 varint: each byte carries 7 data bits
        /// with the MSB set as a continuation flag until the final byte.
        /// </summary>
        /// <param name="buffer">The list to append encoded bytes to</param>
        /// <param name="signedValue">The value to encode</param>
        public static void Encode(List<byte> buffer, ulong signedValue)
        {
            do
            {
                byte item = (byte)(signedValue & 0x7F);
                signedValue >>= 7;
                if (signedValue != 0) item |= 0x80;
                {
                    buffer.Add(item);
                }
            }
            while (signedValue != 0);
        }

        /// <summary>
        /// Decodes a protobuf base-128 varint from the buffer, advancing <paramref name="off"/>
        /// by the number of bytes consumed. Returns the decoded value when the continuation flag
        /// (MSB) is clear on a byte.
        /// </summary>
        /// <param name="buffer">The span containing the encoded varint</param>
        /// <param name="off">Position in the buffer to start decoding; advanced past the varint on return</param>
        /// <returns>The decoded ulong value</returns>
        public static ulong Decode(ReadOnlySpan<byte> buffer, ref int off)
        {
            ulong finalValue = 0;
            int shift = 0;
            while (off < buffer.Length)
            {
                byte nextByte = buffer[off++];
                finalValue |= (ulong)(nextByte & 0x7F) << shift;
                if ((nextByte & 0x80) == 0) { return finalValue; }
                shift += 7;
                if (shift >= 64) break;
            }
            return finalValue;
        }
    }
}
