// Hand-rolled protobuf wire codec (no aoc_character.proto available).
// Faithful port of the C++ pb_encode_*/decode_raw_proto helpers in
// src/services/xclient/xclient_service.h.

using System;
using System.Collections.Generic;
using System.Text;

namespace Aoc.Services.XClient;

internal static class RawProtoCodec
{
    public static void EncodeVarint(List<byte> output, ulong value)
    {
        do
        {
            byte b = (byte)(value & 0x7f);
            value >>= 7;
            if (value != 0) b |= 0x80;
            output.Add(b);
        } while (value != 0);
    }

    public static void EncodeTag(List<byte> output, uint fieldNumber, uint wireType)
        => EncodeVarint(output, ((ulong)fieldNumber << 3) | wireType);

    public static void EncodeString(List<byte> output, uint fieldNumber, string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        EncodeTag(output, fieldNumber, 2);
        var bytes = Encoding.UTF8.GetBytes(value);
        EncodeVarint(output, (ulong)bytes.Length);
        output.AddRange(bytes);
    }

    public static void EncodeUint64(List<byte> output, uint fieldNumber, ulong value)
    {
        if (value == 0) return;
        EncodeTag(output, fieldNumber, 0);
        EncodeVarint(output, value);
    }

    public static void EncodeBytes(List<byte> output, uint fieldNumber, byte[] value)
    {
        if (value == null || value.Length == 0) return;
        EncodeTag(output, fieldNumber, 2);
        EncodeVarint(output, (ulong)value.Length);
        output.AddRange(value);
    }

    public struct Field
    {
        public uint FieldNum;
        public uint WireType;
        public ulong Varint;
        public byte[] Bytes;
    }

    public static List<Field> Decode(byte[] data)
    {
        var fields = new List<Field>();
        int pos = 0;
        while (pos < data.Length)
        {
            if (!ReadVarint(data, ref pos, out ulong tag)) break;
            var f = new Field { FieldNum = (uint)(tag >> 3), WireType = (uint)(tag & 7) };
            if (f.FieldNum == 0) break;
            switch (f.WireType)
            {
                case 0:
                    if (!ReadVarint(data, ref pos, out f.Varint)) return fields;
                    break;
                case 1: // fixed64
                    if (pos + 8 > data.Length) return fields;
                    pos += 8;
                    break;
                case 2:
                    {
                        if (!ReadVarint(data, ref pos, out ulong len) || pos + (int)len > data.Length) return fields;
                        f.Bytes = data.AsSpan(pos, (int)len).ToArray();
                        pos += (int)len;
                        break;
                    }
                case 5: // fixed32
                    if (pos + 4 > data.Length) return fields;
                    pos += 4;
                    break;
                default:
                    // Groups (wire types 3/4): length unknown, cannot skip reliably.
                    return fields;
            }
            fields.Add(f);
        }
        return fields;
    }

    public static byte[]? ExtractFieldRaw(byte[] data, uint targetField)
    {
        foreach (var f in Decode(data))
            if (f.FieldNum == targetField && f.WireType == 2)
                return f.Bytes;
        return null;
    }

    private static bool ReadVarint(byte[] data, ref int pos, out ulong value)
    {
        value = 0;
        int shift = 0;
        while (pos < data.Length)
        {
            byte b = data[pos++];
            value |= (ulong)(b & 0x7f) << shift;
            shift += 7;
            if ((b & 0x80) == 0) return true;
            if (shift >= 64) return false;
        }
        return false;
    }

    // Search for the customization JSON (starts with {"presetGuid":) inside raw bytes.
    public static string ExtractCustomizationJson(byte[] raw)
    {
        var haystack = Encoding.UTF8.GetString(raw);
        const string needle = "{\"presetGuid\":";
        int pos = haystack.IndexOf(needle, StringComparison.Ordinal);
        if (pos < 0)
        {
            pos = haystack.IndexOf("{\"preset", StringComparison.Ordinal);
            if (pos < 0) return "";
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
                if (depth == 0) { ++end; break; }
            }
        }
        if (depth != 0) return "";
        return haystack.Substring(pos, end - pos);
    }

    public static string ExtractJsonString(string json, string key)
    {
        string needle = "\"" + key + "\":\"";
        int pos = json.IndexOf(needle, StringComparison.Ordinal);
        if (pos < 0) return "";
        pos += needle.Length;
        int end = json.IndexOf('"', pos);
        if (end < 0) return "";
        return json.Substring(pos, end - pos);
    }
}
