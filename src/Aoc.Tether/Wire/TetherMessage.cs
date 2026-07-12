namespace Aoc.Tether.Wire;

/// <summary>
/// Application-level tether message carried in the Data-packet payload. A minimal
/// hand-rolled protobuf (no libprotobuf, no gRPC framing) matching
/// Schema: field 1 = map&lt;string,string&gt; tags (repeated embedded entries),
/// field 2 = data_string, field 3 = data_bytes.
/// </summary>
public sealed class TetherMessage
{
    // Key-value tags carried in the message (field 1 — protobuf map<string,string>).
    public Dictionary<string, string> Tags { get; } = new();

    // UTF-8 string payload (field 2).
    public string DataString { get; set; } = string.Empty;

    // Raw byte payload (field 3).
    public byte[] DataBytes { get; set; } = Array.Empty<byte>();

    /// <summary>
    /// Encodes this message as a minimal protobuf payload: field 1 (tags map),
    /// field 2 (data_string), field 3 (data_bytes) — each length-delimited.
    /// </summary>
    /// <returns>The encoded byte array</returns>
    public byte[] Encode()
    {
        List<byte> buffer = [];
        foreach ((string k, string v) in Tags)
        {
            // Each tag entry is a nested message with field 1 = key, field 2 = value.
            List<byte> entry = [];
            FieldString(entry, 1, k);
            FieldString(entry, 2, v);
            FieldMessage(buffer, 1, entry);
        }

        if (!string.IsNullOrEmpty(DataString))
        {
            FieldString(buffer, 2, DataString);
        }

        if (DataBytes.Length != 0)
        {
            FieldBytes(buffer, 3, DataBytes);
        }

        return buffer.ToArray();
    }

    /// <summary>
    /// Decodes a minimal protobuf payload into a TetherMessage.
    /// Field 1 entries are nested key-value pairs mapped into Tags;
    /// field 2 becomes DataString; field 3 becomes DataBytes.
    /// </summary>
    /// <param name="buffer">The encoded protobuf bytes</param>
    /// <returns>The decoded TetherMessage</returns>
    public static TetherMessage Decode(ReadOnlySpan<byte> buffer)
    {
        TetherMessage message = new TetherMessage();

        foreach (Field field in DecodeFields(buffer))
        {
            // Field 1 = tags map entry (nested message with key/value sub-fields).
            if (field is { FieldNumber: 1, WireType: 2 })
            {
                string? k = null, v = null;
                foreach (var secondField in DecodeFields(field.BytesValue))
                {
                    switch (secondField.FieldNumber)
                    {
                        case 1 when secondField.WireType == 2:
                            k = secondField.AsString();
                            break;
                        case 2 when secondField.WireType == 2:
                            v = secondField.AsString();
                            break;
                    }
                }

                if (k != null)
                {
                    message.Tags[k] = v ?? string.Empty;
                }
            }
            else switch (field.FieldNumber)
            {
                case 2 when field.WireType == 2:
                    message.DataString = field.AsString();
                    break;
                case 3 when field.WireType == 2:
                    message.DataBytes = field.BytesValue.ToArray();
                    break;
            }
        }

        return message;
    }

    // ── field helpers (wire type 2: length-delimited) ─────────────────────────
    #region FieldHelpers
    /// <summary>
    /// Encodes a string as protobuf field: tag varint + length varint + UTF-8 bytes.
    /// </summary>
    /// <param name="buffer">The list to append encoded bytes to</param>
    /// <param name="field">The protobuf field number</param>
    /// <param name="stringValue">The string to encode as UTF-8</param>
    private static void FieldString(List<byte> buffer, uint field, string stringValue)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(stringValue);
        Varint.Encode(buffer, ((ulong) field << 3) | 2);
        Varint.Encode(buffer, (ulong) bytes.Length);
        buffer.AddRange(bytes);
    }

    /// <summary>
    /// Encodes raw bytes as protobuf field: tag varint + length varint + payload bytes.
    /// </summary>
    /// <param name="buffer">The list to append encoded bytes to</param>
    /// <param name="field">The protobuf field number</param>
    /// <param name="bytes">The byte array to encode</param>
    private static void FieldBytes(List<byte> buffer, uint field, byte[] bytes)
    {
        Varint.Encode(buffer, ((ulong) field << 3) | 2);
        Varint.Encode(buffer, (ulong) bytes.Length);
        buffer.AddRange(bytes);
    }

    /// <summary>
    /// Encodes a nested message as protobuf field: tag varint + length varint + inner bytes.
    /// </summary>
    /// <param name="buffer">The list to append encoded bytes to</param>
    /// <param name="field">The protobuf field number</param>
    /// <param name="bytes">The inner message bytes</param>
    private static void FieldMessage(List<byte> buffer, uint field, List<byte> bytes)
    {
        Varint.Encode(buffer, ((ulong) field << 3) | 2);
        Varint.Encode(buffer, (ulong) bytes.Count);
        buffer.AddRange(bytes);
    }

    /// <summary>
    /// Tolerant protobuf field decoder — parses tag varints, reads length-delimited
    /// payloads, and skips unknown wire types (mirrors proto::decode behavior).
    /// </summary>
    /// <param name="buffer">The bytes to decode</param>
    /// <returns>A list of parsed Field objects</returns>
    private static List<Field> DecodeFields(ReadOnlySpan<byte> buffer)
    {
        List<Field> fields = [];
        int offset = 0;
        
        while (offset < buffer.Length)
        {
            int saved = offset;
            ulong tag = Varint.Decode(buffer, ref offset);
            if (offset == saved) { break; }

            Field field = new Field
            {
                FieldNumber = (uint) (tag >> 3),
                WireType = (int) (tag & 7),
            };

            if (field.WireType == 0)
            {
                field.VarintValue = Varint.Decode(buffer, ref offset);
            }
            else if (field.WireType == 2)
            {
                ulong size = Varint.Decode(buffer, ref offset);
                int length = (int) size;
                if (offset + length <= buffer.Length)
                {
                    field.BytesValue = buffer.Slice(offset, length).ToArray();
                    offset += length;
                }
            }
            else if (field.WireType == 1)
            {
                if (offset + 8 <= buffer.Length)
                {
                    
                    offset += 8;
                }
            }
            else if (field.WireType == 5)
            {
                if (offset + 4 <= buffer.Length)
                {
                    // fixed32 — skip
                    offset += 4;
                }
            }
            else
            {
                // unknown wire type — stop cleanly
                break;
            }
            fields.Add(field);
        }
        
        return fields;
    }
    #endregion
    
    /// <summary>
    /// Internal field parsed from protobuf wire
    /// </summary>
    private sealed class Field
    {
        // Protobuf field number extracted from the tag (tag >> 3).
        public uint FieldNumber;

        // Protobuf wire type extracted from the tag (tag & 7).
        public int WireType;

        // Parsed varint value (used when WireType == 0).
        public ulong VarintValue;

        // Parsed bytes (used when WireType == 2; populated after length is read).
        public byte[] BytesValue = Array.Empty<byte>();

        /// <summary>
        /// Decodes BytesValue as a UTF-8 string.
        /// </summary>
        public string AsString() => System.Text.Encoding.UTF8.GetString(BytesValue);
    }
}
