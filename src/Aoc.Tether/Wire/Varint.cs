namespace Aoc.Tether.Wire;

/// <summary>
/// Protobuf base-128 varint codec (wire type 0). Hand-rolled to match
/// <c>tether::proto</c> (<c>services/tether/tether_service.h:84</c>) — the UDP
/// tether payload is a minimal length-delimited protobuf, not gRPC-framed.
/// </summary>
public static class Varint
{
    public static void Encode(List<byte> buffer, ulong v)
    {
        do
        {
            byte b = (byte)(v & 0x7F);
            v >>= 7;
            if (v != 0) b |= 0x80;
            buffer.Add(b);
        } while (v != 0);
    }

    public static ulong Decode(ReadOnlySpan<byte> buffer, ref int off)
    {
        ulong finalValue = 0;
        int shift = 0;
        while (off < buffer.Length)
        {
            byte b = buffer[off++];
            finalValue |= (ulong)(b & 0x7F) << shift;
            if ((b & 0x80) == 0) return finalValue;
            shift += 7;
            if (shift >= 64) break;
        }
        return finalValue;
    }
}
