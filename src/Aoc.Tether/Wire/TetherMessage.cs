namespace Aoc.Tether.Wire;

/// <summary>
/// Application-level tether message carried in the Data-packet payload. A minimal
/// hand-rolled protobuf (no libprotobuf, no gRPC framing) matching
/// <c>tether::wire::Message</c> (<c>services/tether/tether_service.h:284</c>).
/// Schema: field 1 = map&lt;string,string&gt; tags (repeated embedded entries),
/// field 2 = data_string, field 3 = data_bytes.
/// </summary>
public sealed class TetherMessage
{
    public Dictionary<string, string> Tags { get; } = new();
    
    public string DataString { get; set; } = string.Empty;

    public byte[] DataBytes { get; set; } = Array.Empty<byte>();

    public byte[] Encode()
    {
        List<byte> buffer = [];
        foreach ((string k, string v) in Tags)
        {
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

    public static TetherMessage Decode(ReadOnlySpan<byte> buffer)
    {
        TetherMessage message = new TetherMessage();
        
        foreach (Field field in DecodeFields(buffer))
        {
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
                    message.Tags[k] = v ?? "";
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
    private static void FieldString(List<byte> buffer, uint field, string stringValue)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(stringValue);
        Varint.Encode(buffer, ((ulong) field << 3) | 2);
        Varint.Encode(buffer, (ulong) bytes.Length);
        buffer.AddRange(bytes);
    }

    private static void FieldBytes(List<byte> buffer, uint field, byte[] bytes)
    {
        Varint.Encode(buffer, ((ulong) field << 3) | 2);
        Varint.Encode(buffer, (ulong) bytes.Length);
        buffer.AddRange(bytes);
    }

    private static void FieldMessage(List<byte> buffer, uint field, List<byte> bytes)
    {
        Varint.Encode(buffer, ((ulong) field << 3) | 2);
        Varint.Encode(buffer, (ulong) bytes.Count);
        buffer.AddRange(bytes);
    }

    /// <summary>
    /// tolerant field decoder
    /// (skips unknown wire types, mirrors proto::decode)
    /// </summary>
    /// <param name="buffer"></param>
    /// <returns></returns>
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

    private sealed class Field
    {
        public uint FieldNumber;
        public int WireType;
        public ulong VarintValue;
        public byte[] BytesValue = Array.Empty<byte>();

        public string AsString() => System.Text.Encoding.UTF8.GetString(BytesValue);
    }
}
