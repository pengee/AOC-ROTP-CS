using System.Text;

namespace Aoc.Services.XClient;

internal static class RawProtoCodec
{
    /// <summary>
    /// Encodes a 64-bit unsigned integer as a protobuf varint into the output list.
    /// Each byte uses 7 bits for data and bit 7 as a continuation flag.
    /// </summary>
    /// <param name="output">The byte list to append the encoded varint to.</param>
    /// <param name="value">The unsigned 64-bit value to encode.</param>
    public static void EncodeVarint(List<byte> output, ulong value)
    {
        do
        {
            byte bytes = (byte) (value & 0x7f);
            value >>= 7;
            if (value != 0)
            {
                bytes |= 0x80;
            }
            output.Add(bytes);
        } while (value != 0);
    }

    /// <summary>
    /// Encodes a protobuf field tag (field number + wire type) as a varint.
    /// </summary>
    /// <param name="output">The byte list to append the encoded tag to.</param>
    /// <param name="fieldNumber">The protobuf field number (1-based).</param>
    /// <param name="wireType">The wire type (0=varint, 1=fixed64, 2=length-delimited, 5=fixed32).</param>
    public static void EncodeTag(List<byte> output, uint fieldNumber, uint wireType) => EncodeVarint(output, ((ulong)fieldNumber << 3) | wireType);

    /// <summary>
    /// Encodes a UTF-8 string as a protobuf length-delimited field (wire type 2).
    /// Writes the tag, then the byte length as varint, then the UTF-8 bytes.
    /// Skips encoding if the value is null or empty.
    /// </summary>
    /// <param name="output">The byte list to append the encoded field to.</param>
    /// <param name="fieldNumber">The protobuf field number (1-based).</param>
    /// <param name="value">The string value to encode as UTF-8 bytes.</param>
    public static void EncodeString(List<byte> output, uint fieldNumber, string value)
    {
        if (string.IsNullOrEmpty(value)) { return; }
        EncodeTag(output, fieldNumber, 2);
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        EncodeVarint(output, (ulong)bytes.Length);
        output.AddRange(bytes);
    }

    /// <summary>
    /// Encodes a 64-bit unsigned integer as a protobuf varint field (wire type 0).
    /// Skips encoding if the value is zero.
    /// </summary>
    /// <param name="output">The byte list to append the encoded field to.</param>
    /// <param name="fieldNumber">The protobuf field number (1-based).</param>
    /// <param name="value">The unsigned 64-bit value to encode.</param>
    public static void EncodeUint64(List<byte> output, uint fieldNumber, ulong value)
    {
        if (value == 0) { return; }
        EncodeTag(output, fieldNumber, 0);
        EncodeVarint(output, value);
    }

    /// <summary>
    /// Encodes a byte array as a protobuf length-delimited field (wire type 2).
    /// Writes the tag, then the byte length as varint, then the raw bytes.
    /// Skips encoding if the value is null or empty.
    /// </summary>
    /// <param name="output">The byte list to append the encoded field to.</param>
    /// <param name="fieldNumber">The protobuf field number (1-based).</param>
    /// <param name="value">The byte array to encode.</param>
    public static void EncodeBytes(List<byte> output, uint fieldNumber, byte[]? value)
    {
        if (value == null || value.Length == 0) { return; }
        EncodeTag(output, fieldNumber, 2);
        EncodeVarint(output, (ulong) value.Length);
        output.AddRange(value);
    }

    /// <summary>
    /// Represents a single decoded protobuf field with its number, wire type, and value.
    /// </summary>
    public struct Field
    {
        // The protobuf field number (1-based).
        public uint FieldNum;

        // The wire type (0=varint, 1=fixed64, 2=length-delimited, 5=fixed32).
        public uint WireType;

        // The varint value — valid when WireType == 0.
        public ulong Varint;

        // The raw bytes — valid when WireType == 2 (length-delimited).
        public byte[] Bytes;
    }

    /// <summary>
    /// Decodes a protobuf byte stream into a list of Field structs. Tolerant decoder:
    /// skips fixed64 (wire type 1) and fixed32 (wire type 5) without extracting data,
    /// stops on unknown group wire types (3/4) since their length is unknown.
    /// </summary>
    /// <param name="data">The raw protobuf-encoded byte array to decode.</param>
    /// <returns>A list of decoded Field structs with field numbers, wire types, and values.</returns>
    public static List<Field> Decode(byte[] data)
    {
        List<Field> fields = [];
        int position = 0;
        while (position < data.Length)
        {
            if (!ReadVarint(data, ref position, out ulong tag)) { break; }
            Field field = new Field
            {
                FieldNum = (uint) (tag >> 3),
                WireType = (uint) (tag & 7)
            };
            
            if (field.FieldNum == 0) { break; }
            
            switch (field.WireType)
            {
                case 0:
                    if (!ReadVarint(data, ref position, out field.Varint)) { return fields; }
                    break;
                case 1: // fixed64
                    if (position + 8 > data.Length) { return fields; }
                    position += 8;
                    break;
                case 2:
                    {
                        if (!ReadVarint(data, ref position, out ulong len) || position + (int)len > data.Length) { return fields; }
                        field.Bytes = data.AsSpan(position, (int) len).ToArray();
                        position += (int) len;
                        break;
                    }
                case 5: // fixed32
                    if (position + 4 > data.Length) { return fields; }
                    position += 4;
                    break;
                default:
                    // Groups (wire types 3/4): length unknown, cannot skip reliably.
                    return fields;
            }
            fields.Add(field);
        }
        return fields;
    }

    /// <summary>
    /// Extracts the raw bytes of a specific field from a protobuf-encoded byte array.
    /// Only matches fields with wire type 2 (length-delimited). Returns null if not found.
    /// </summary>
    /// <param name="data">The raw protobuf-encoded byte array to search.</param>
    /// <param name="targetField">The field number to find.</param>
    /// <returns>The raw bytes of the target field, or null if not found or not wire type 2.</returns>
    public static byte[]? ExtractFieldRaw(byte[] data, uint targetField) => (from f in Decode(data) where f.FieldNum == targetField && f.WireType == 2 select f.Bytes).FirstOrDefault();

    /// <summary>
    /// Reads a protobuf varint from the byte array at the given position, advancing the position.
    /// Returns false if the data ends before the varint is complete or shift exceeds 64 bits.
    /// </summary>
    /// <param name="data">The raw protobuf-encoded byte array.</param>
    /// <param name="pos">Reference to the current position (advanced on success).</param>
    /// <param name="value">The decoded unsigned 64-bit varint value.</param>
    /// <returns>True if the varint was fully read, false if data ended prematurely.</returns>
    private static bool ReadVarint(byte[] data, ref int pos, out ulong value)
    {
        value = 0;
        int shift = 0;
        while (pos < data.Length)
        {
            byte nextByte = data[pos++];
            value |= (ulong) (nextByte & 0x7f) << shift;
            shift += 7;
            if ((nextByte & 0x80) == 0)
            {
                return true;
            }

            if (shift >= 64)
            {
                return false;
            }
        }
        return false;
    }

    /// <summary>
    /// Searches for a customization JSON blob inside raw protobuf bytes. Looks for
    /// {"presetGuid": or the shorter {"preset fallback, then extracts the full JSON
    /// by tracking brace depth. Returns empty string if not found or malformed.
    /// </summary>
    /// <param name="raw">The raw byte array to search for JSON.</param>
    /// <returns>The extracted JSON string, or empty string if not found.</returns>
    public static string ExtractCustomizationJson(byte[] raw)
    {
        string haystack = Encoding.UTF8.GetString(raw);
        const string needle = "{\"presetGuid\":";
        int pos = haystack.IndexOf(needle, StringComparison.Ordinal);
        if (pos < 0)
        {
            pos = haystack.IndexOf("{\"preset", StringComparison.Ordinal);
            if (pos < 0) { return string.Empty; }
        }
        int depth = 0;
        int end = pos;
        for (; end < haystack.Length; ++end)
        {
            char ch = haystack[end];
            if (ch == '{') ++depth;
            else if (ch == '}')
            {
                --depth;
                if (depth != 0) { continue; }
                ++end; break;
            }
        }
        
        return depth != 0 ? string.Empty : haystack.Substring(pos, end - pos);
    }

    /// <summary>
    /// Extracts a string value for a given key from a simple JSON object.
    /// Looks for the pattern "key":"value" and returns the value between quotes.
    /// Returns empty string if the key is not found or the value is malformed.
    /// </summary>
    /// <param name="json">The JSON string to search (e.g., {"presetGuid":{"class":"Tank"}}).</param>
    /// <param name="key">The key to find (e.g., "class", "race", "gender").</param>
    /// <returns>The string value associated with the key, or empty string if not found.</returns>
    public static string ExtractJsonString(string json, string key)
    {
        string needle = "\"" + key + "\":\"";
        int pos = json.IndexOf(needle, StringComparison.Ordinal);
        if (pos < 0) { return string.Empty; }
        pos += needle.Length;
        int end = json.IndexOf('"', pos);
        if (end < 0) { return string.Empty; }
        return json.Substring(pos, end - pos);
    }
}
