using Aoc.GameServer.Protocol.Schema;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

[Obsolete("Superseded by Aoc.Protocol.Replication.{ContentBlockReader,ActorRootReader}. Removal deferred to Phase 2.")]
public static class V3PayloadDecoder
{
    /// <summary>
    /// Decode a [1][1] RepLayout property stream (LEGACY format).
    /// Format: [SerializeInt(handle, MAX=37)] [SIP(NumPayloadBits)] [value bits] (repeating).
    /// Terminator when handle == 0 or handle > 36.
    /// </summary>
    public static List<(uint handle, PropType type, SchemaValue value)> DecodeRepLayoutStream(
        ref Ue5BitReader reader, int payloadBits, ActorSchema? schema = null)
    {
        var result = new List<(uint, PropType, SchemaValue)>();
        var s = schema ?? PcSchema.Build();
        int start = reader.Position;
        int end = start + payloadBits;

        while (reader.Position + 1 <= end && !reader.Overflowed)
        {
            uint handle = reader.ReadSerializeInt(37);
            if (handle == 0 || handle > 36)
                break;

            var prop = s.FindByHandle(handle);
            if (prop == null)
                break;

            ulong? nullableBits = reader.ReadSip();
            if (nullableBits == null) break;
            uint numPayloadBits = (uint)nullableBits.Value;
            int valueEnd = reader.Position + (int)numPayloadBits;
            if (valueEnd > end) valueEnd = end;

            SchemaValue sv = DecodeValue(ref reader, prop, valueEnd);
            reader.Position = valueEnd;
            result.Add((handle, prop.Type, sv));
        }

        return result;
    }

    /// <summary>
    /// Represent one command in the actor-root SIP command tree.
    /// cmdIndex is a 0-based index into the class command table.
    /// RawValue is the value payload bytes.
    /// </summary>
    public readonly record struct ActorRootCmd(uint CmdIndex, byte[] RawValue)
    {
        public bool IsTerminator => CmdIndex == 0 && RawValue.Length == 0;
    }

    /// <summary>
    /// Decode a [0][1] actor-root property stream using SIP command-tree format.
    /// Format (IDA sub_44E55B0 / vtable[408]) — NOT VERIFIED for this class;
    /// the captured payload does not parse cleanly with SIP encoding.
    /// Returns best-effort: reads 1 flag bit, then attempts SIP(cmdIndex+1) + SIP(valueBits) + value.
    /// Uses a sub-reader bounded to payloadBits so SIP reads never spill into adjacent blocks.
    /// </summary>
    public static List<ActorRootCmd> DecodeActorRootStream(
        ref Ue5BitReader reader, int payloadBits)
    {
        var result = new List<ActorRootCmd>();

        // Extract payload into sub-reader to enforce boundary
        byte[] payloadBytes = new byte[(payloadBits + 7) / 8];
        for (int i = 0; i < payloadBits; i++)
        {
            if (reader.ReadBit() != 0)
                payloadBytes[i >> 3] |= (byte)(1 << (i & 7));
        }
        var sub = new Ue5BitReader(payloadBytes, payloadBits);

        // 1-bit flag (sub_44E5420 fast-path preamble)
        if (sub.RemainingBits > 0 && !sub.Overflowed)
            sub.ReadBit();

        while (sub.RemainingBits > 0 && !sub.Overflowed)
        {
            // vtable[408] = ReadIntPacked — uses LSB continuation (first bit read = continuation flag)
            ulong? cmdPlus1 = sub.ReadSip();
            if (cmdPlus1 == null)
                break;
            if (cmdPlus1 == 0)
                break; // terminator

            uint cmdIndex = (uint)cmdPlus1.Value - 1;

            ulong? valBits = sub.ReadSip();
            if (valBits == null)
                break;

            byte[] raw = ReadBitsToBytes(ref sub, (int)valBits.Value);
            result.Add(new ActorRootCmd(cmdIndex, raw));
        }

        return result;
    }

    /// <summary>
    /// Convenience: decode actor-root stream and map each cmdIndex to a PropertySchema
    /// using CmdIndexToProp. Returns (cmdIndex, prop, rawValue) tuples.
    /// Properties that don't map (out of range) still appear with prop=null for diagnostics.
    /// </summary>
    public static List<(uint cmdIndex, PropertySchema? prop, byte[] rawValue)>
        DecodeActorRootStreamMapped(ref Ue5BitReader reader, int payloadBits, ActorSchema schema)
    {
        var cmds = DecodeActorRootStream(ref reader, payloadBits);
        return cmds.Select(c => (c.CmdIndex, CmdIndexToProp(c.CmdIndex, schema), c.RawValue)).ToList();
    }

    /// <summary>
    /// Trial decoder for [0][1] actor-root V3 content blocks.
    /// Uses SerializeInt(37) for handles instead of SIP.
    /// handle == 0 or handle > 36 → terminator.
    /// Value data uses type-based fixed bit widths (trial).
    /// Returns list of (handle, skipBits, rawValue) and total consumed bits.
    /// </summary>
    public static (List<(uint handle, int skipBits, byte[] rawValue)> entries, int totalConsumedBits) DecodeActorRootStreamV2(
        ref Ue5BitReader reader, int payloadBits, ActorSchema schema)
    {
        var entries = new List<(uint handle, int skipBits, byte[] rawValue)>();

        byte[] payloadBytes = new byte[(payloadBits + 7) / 8];
        for (int i = 0; i < payloadBits; i++)
        {
            if (reader.ReadBit() != 0)
                payloadBytes[i >> 3] |= (byte)(1 << (i & 7));
        }
        var sub = new Ue5BitReader(payloadBytes, payloadBits);

        if (sub.RemainingBits > 0 && !sub.Overflowed)
            sub.ReadBit();

        while (sub.RemainingBits > 0 && !sub.Overflowed)
        {
            uint handle = sub.ReadSerializeInt(37);
            if (handle == 0 || handle > 36)
                break;

            int skipBits = 0;
            byte[] rawValue = [];
            var prop = schema.FindByHandle(handle);

            if (prop != null)
            {
                switch (prop.Type)
                {
                    case PropType.ByteArray:
                    {
                        ulong? valueBits = sub.ReadSip();
                        if (valueBits.HasValue)
                        {
                            skipBits = (int)valueBits.Value;
                            rawValue = ReadBitsToBytes(ref sub, skipBits);
                        }
                        break;
                    }
                    case PropType.NetGUID:
                        skipBits = 64;
                        rawValue = ReadBitsToBytes(ref sub, skipBits);
                        break;
                    case PropType.Bool:
                        skipBits = 1;
                        rawValue = ReadBitsToBytes(ref sub, skipBits);
                        break;
                    case PropType.UInt8:
                    case PropType.Enum:
                        skipBits = 8;
                        rawValue = ReadBitsToBytes(ref sub, skipBits);
                        break;
                    case PropType.UInt16:
                        skipBits = 16;
                        rawValue = ReadBitsToBytes(ref sub, skipBits);
                        break;
                    case PropType.UInt32:
                    case PropType.Float:
                    case PropType.Int32:
                        skipBits = 32;
                        rawValue = ReadBitsToBytes(ref sub, skipBits);
                        break;
                    case PropType.FVector:
                        skipBits = 96;
                        rawValue = ReadBitsToBytes(ref sub, skipBits);
                        break;
                    default:
                        skipBits = 0;
                        rawValue = [];
                        break;
                }
            }

            entries.Add((handle, skipBits, rawValue));

            if (sub.Overflowed)
                break;
        }

        int totalConsumedBits = sub.Position;
        return (entries, totalConsumedBits);
    }

    /// <summary>
    /// Attempt to map actor-root cmdIndex to a PropertySchema.
    /// Assumes cmdIndex order matches schema.RootProperties declaration order.
    /// Returns null if out of range.
    /// </summary>
    public static PropertySchema? CmdIndexToProp(uint cmdIndex, ActorSchema schema)
    {
        if (cmdIndex < (uint)schema.RootProperties.Count)
            return schema.RootProperties[(int)cmdIndex];
        return null;
    }

    /// <summary>
    /// Read N bits from the reader into a byte buffer (LSB-first byte packing).
    /// </summary>
    private static byte[] ReadBitsToBytes(ref Ue5BitReader reader, int bits)
    {
        if (bits <= 0)
            return [];
        byte[] buf = new byte[(bits + 7) / 8];
        for (int i = 0; i < bits; i++)
        {
            if (reader.ReadBit() != 0)
                buf[i >> 3] |= (byte)(1 << (i & 7));
        }
        return buf;
    }

    /// <summary>
    /// Decode a value for a given property type, reading from current position up to end.
    /// </summary>
    private static SchemaValue DecodeValue(ref Ue5BitReader reader, PropertySchema prop, int end)
    {
        var sv = new SchemaValue { Type = prop.Type };
        int remaining = end - reader.Position;

        switch (prop.Type)
        {
            case PropType.Bool:
                sv.Bool = reader.ReadBit() == 1;
                break;

            case PropType.UInt8:
                sv.ULong = reader.ReadUInt8();
                break;

            case PropType.UInt16:
                sv.ULong = reader.ReadUInt16();
                break;

            case PropType.UInt32:
                sv.ULong = reader.ReadUInt32();
                break;

            case PropType.Float:
                sv.Float = BitConverter.UInt32BitsToSingle(reader.ReadUInt32());
                break;

            case PropType.FVector:
                if (remaining >= 96)
                {
                    float x = BitConverter.UInt32BitsToSingle(reader.ReadUInt32());
                    float y = BitConverter.UInt32BitsToSingle(reader.ReadUInt32());
                    float z = BitConverter.UInt32BitsToSingle(reader.ReadUInt32());
                    sv = SchemaValue.GetVector(x, y, z);
                }
                break;

            case PropType.FRotator:
                if (remaining >= 3)
                {
                    reader.ReadBit(); // bSerialize
                    short p = ReadCompressedShortAxis(ref reader);
                    short y = ReadCompressedShortAxis(ref reader);
                    short r = ReadCompressedShortAxis(ref reader);
                    sv = SchemaValue.GetRotation(p, y, r);
                }
                break;

            case PropType.NetGUID:
                if (remaining >= 128)
                {
                    ulong objLo = reader.ReadUInt32();
                    ulong objHi = reader.ReadUInt32();
                    uint srv = reader.ReadUInt32();
                    uint rnd = reader.ReadUInt32();
                    sv.NetGuid = objLo | (objHi << 32);
                }
                break;

            case PropType.ByteArray:
                {
                    if (remaining < 16)
                    {
                        sv.Bytes = [];
                        break;
                    }
                    ushort count = reader.ReadUInt16();
                    if (count > remaining / 8) count = (ushort)(remaining / 8);
                    byte[] buf = new byte[count];
                    for (int i = 0; i < count && reader.Position < end; i++)
                        buf[i] = reader.ReadUInt8();
                    sv.Bytes = buf;
                }
                break;

            case PropType.CustomDelta:
                {
                    uint count = reader.ReadUInt32();
                    if (count > remaining / 8) count = (uint)(remaining / 8);
                    byte[] buf = new byte[count];
                    for (int i = 0; i < count && reader.Position < end; i++)
                        buf[i] = reader.ReadUInt8();
                    sv.Bytes = buf;
                }
                break;

            case PropType.FString:
                {
                    uint len = reader.ReadUInt32();
                    if (len > 0 && len <= remaining / 8)
                    {
                        byte[] buf = new byte[len];
                        for (int i = 0; i < len && reader.Position < end; i++)
                            buf[i] = reader.ReadUInt8();
                        sv.StringValue = System.Text.Encoding.UTF8.GetString(buf).TrimEnd('\0');
                    }
                }
                break;

            case PropType.Int32:
                sv.Int = (int)reader.ReadUInt32();
                break;

            case PropType.FGuid:
                {
                    byte[] buf = new byte[16];
                    for (int i = 0; i < 16 && reader.Position < end; i++)
                        buf[i] = reader.ReadUInt8();
                    sv.GuidValue = buf;
                }
                break;

            default:
                break;
        }
        return sv;
    }

    private static short ReadCompressedShortAxis(ref Ue5BitReader reader)
    {
        if (reader.RemainingBits < 1) return 0;
        int shortFlag = reader.ReadBit();
        if (shortFlag == 1)
            return (short)reader.ReadUInt16();
        return (sbyte)reader.ReadUInt8();
    }
}
