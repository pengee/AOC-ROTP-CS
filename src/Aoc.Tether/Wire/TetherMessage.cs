using System.Collections.Generic;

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
    public string DataString { get; set; } = "";
    public byte[] DataBytes { get; set; } = System.Array.Empty<byte>();

    public byte[] Encode()
    {
        var outBuf = new List<byte>();
        foreach (var (k, v) in Tags)
        {
            var entry = new List<byte>();
            FieldString(entry, 1, k);
            FieldString(entry, 2, v);
            FieldMessage(outBuf, 1, entry);
        }
        if (!string.IsNullOrEmpty(DataString)) FieldString(outBuf, 2, DataString);
        if (DataBytes.Length != 0) FieldBytes(outBuf, 3, DataBytes);
        return outBuf.ToArray();
    }

    public static TetherMessage Decode(ReadOnlySpan<byte> buf)
    {
        var msg = new TetherMessage();
        foreach (var f in DecodeFields(buf))
        {
            if (f.FieldNumber == 1 && f.WireType == 2)
            {
                string? k = null, v = null;
                foreach (var ef in DecodeFields(f.BytesValue))
                {
                    if (ef.FieldNumber == 1 && ef.WireType == 2) k = ef.AsString();
                    else if (ef.FieldNumber == 2 && ef.WireType == 2) v = ef.AsString();
                }
                if (k != null) msg.Tags[k] = v ?? "";
            }
            else if (f.FieldNumber == 2 && f.WireType == 2) msg.DataString = f.AsString();
            else if (f.FieldNumber == 3 && f.WireType == 2) msg.DataBytes = f.BytesValue.ToArray();
        }
        return msg;
    }

    // ── field helpers (wire type 2: length-delimited) ─────────────────────────
    private static void FieldString(List<byte> outBuf, uint fn, string s)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(s);
        Varint.Encode(outBuf, ((ulong)fn << 3) | 2);
        Varint.Encode(outBuf, (ulong)bytes.Length);
        outBuf.AddRange(bytes);
    }

    private static void FieldBytes(List<byte> outBuf, uint fn, byte[] b)
    {
        Varint.Encode(outBuf, ((ulong)fn << 3) | 2);
        Varint.Encode(outBuf, (ulong)b.Length);
        outBuf.AddRange(b);
    }

    private static void FieldMessage(List<byte> outBuf, uint fn, List<byte> m)
    {
        Varint.Encode(outBuf, ((ulong)fn << 3) | 2);
        Varint.Encode(outBuf, (ulong)m.Count);
        outBuf.AddRange(m);
    }

    // ── tolerant field decoder (skips unknown wire types, mirrors proto::decode) ──
    private static List<Field> DecodeFields(ReadOnlySpan<byte> buf)
    {
        var fields = new List<Field>();
        int off = 0;
        while (off < buf.Length)
        {
            int saved = off;
            ulong tag = Varint.Decode(buf, ref off);
            if (off == saved) break;

            var f = new Field
            {
                FieldNumber = (uint)(tag >> 3),
                WireType = (int)(tag & 7),
            };

            if (f.WireType == 0)
            {
                f.VarintValue = Varint.Decode(buf, ref off);
            }
            else if (f.WireType == 2)
            {
                ulong sz = Varint.Decode(buf, ref off);
                int len = (int)sz;
                if (off + len <= buf.Length)
                {
                    f.BytesValue = buf.Slice(off, len).ToArray();
                    off += len;
                }
            }
            else if (f.WireType == 1)
            {
                if (off + 8 <= buf.Length) off += 8; // fixed64 — skip
            }
            else if (f.WireType == 5)
            {
                if (off + 4 <= buf.Length) off += 4; // fixed32 — skip
            }
            else
            {
                break; // unknown wire type — stop cleanly
            }
            fields.Add(f);
        }
        return fields;
    }

    private sealed class Field
    {
        public uint FieldNumber;
        public int WireType;
        public ulong VarintValue;
        public byte[] BytesValue = System.Array.Empty<byte>();

        public string AsString() => System.Text.Encoding.UTF8.GetString(BytesValue);
    }
}
