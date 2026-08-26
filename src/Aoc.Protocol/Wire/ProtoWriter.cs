namespace Aoc.Protocol.Wire
{
    public static class ProtoWriter
    {
        // Convenience overloads for List<byte>
        public static void WriteTag(List<byte> dst, uint fieldNumber, uint wireType)
        {
            ulong tag = ((ulong)fieldNumber << 3) | wireType;
            ProtoVarint.Write(dst, tag);
        }

        public static void WriteVarint(List<byte> dst, ulong value) => ProtoVarint.Write(dst, value);

        public static void WriteLengthDelimited(List<byte> dst, uint fieldNumber, ReadOnlySpan<byte> payload)
        {
            WriteTag(dst, fieldNumber, 2);
            WriteVarint(dst, (ulong)payload.Length);
            dst.AddRange(payload.ToArray());
        }

        public static void WriteString(List<byte> dst, uint fieldNumber, string value)
        {
            if (string.IsNullOrEmpty(value)) { return; }
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(value);
            WriteLengthDelimited(dst, fieldNumber, bytes);
        }
    }
}
