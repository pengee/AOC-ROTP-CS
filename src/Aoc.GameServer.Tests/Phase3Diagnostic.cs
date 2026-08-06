using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class Phase3Diagnostic
{
    private readonly ITestOutputHelper _output;
    public Phase3Diagnostic(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    /// <summary>
    /// Navigate to block 10 and read properties exactly like DecodeRepLayoutStream,
    /// reporting every handle found and the exact position/valBits at each step.
    /// </summary>
    [Fact]
    public void DecodeBlock10_ExactStepByStep()
    {
        byte[] payload = LoadFixture();

        // Navigate to block 10 payload
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref r, i);

        r.ReadBit(); r.ReadBit(); // block header
        int payloadBits = (int)(r.ReadSip() ?? 0);
        int payloadStart = r.Position;
        int payloadEnd = payloadStart + payloadBits;

        _output.WriteLine($"Block 10 payload: {payloadBits}b @ [{payloadStart}, {payloadEnd})");

        var schema = PcSchema.Build();

        // Read handle 9 explicitly
        if (r.Position + 1 <= payloadEnd)
        {
            int pos = r.Position;
            uint handle = r.ReadSerializeInt(37);
            _output.WriteLine($"  [{pos}]: handle={handle}");

            if (handle == 9)
            {
                int sipPos = r.Position;
                ulong nb = r.ReadSip() ?? 0;
                int valBits = (int)nb;
                _output.WriteLine($"    valBits={valBits} sip@{sipPos}");

                r.ReadBits(valBits); // 0 bits, no-op
            }
        }

        // Extract the remaining 96 bits after handle 9
        int remainingBits = payloadEnd - r.Position;
        _output.WriteLine($"\nRemaining after handle 9: {remainingBits}b @ position {r.Position}");

        if (remainingBits > 0)
        {
            var rawBytes = new byte[(remainingBits + 7) / 8];
            for (int i = 0; i < remainingBits; i++)
            {
                int bi = r.Position + i;
                if (((payload[bi / 8] >> (bi % 8)) & 1) != 0)
                    rawBytes[i >> 3] |= (byte)(1 << (i & 7));
            }

            _output.WriteLine($"Hex: {BitConverter.ToString(rawBytes)}");
            _output.WriteLine($"Bits:");
            for (int i = 0; i < remainingBits; i += 8)
            {
                int endI = Math.Min(i + 8, remainingBits);
                var bits = new List<string>();
                for (int j = i; j < endI; j++)
                {
                    int bi = r.Position + j;
                    bits.Add((((payload[bi / 8] >> (bi % 8)) & 1) != 0) ? "1" : "0");
                }
                _output.WriteLine($"  [{i,2}]: {string.Join(" ", bits)}");
            }

            // Now try to read as SIP command indices + SIP value sizes (actor-root format)
            _output.WriteLine($"\nAs actor-root format (SIP cmdIndex + SIP valBits):");
            var sub = new Ue5BitReader(rawBytes, remainingBits);
            while (sub.RemainingBits > 0 && !sub.Overflowed)
            {
                int cmdPos = sub.Position;
                ulong? cmdPlus1 = sub.ReadSip();
                if (cmdPlus1 == null || cmdPlus1 == 0) break;
                uint cmdIndex = (uint)cmdPlus1.Value - 1;
                ulong? valBits = sub.ReadSip();
                if (valBits == null) break;
                int valByteLen = ((int)valBits.Value + 7) / 8;
                byte[] val = valByteLen > 0 ? new byte[valByteLen] : [];
                for (int i = 0; i < (int)valBits.Value; i++)
                {
                    if (sub.ReadBit() != 0)
                        val[i >> 3] |= (byte)(1 << (i & 7));
                }
                var prop = CmdIndexToProp(cmdIndex, schema);
                _output.WriteLine($"  cmdIdx={cmdIndex} ({prop?.Name}) valBits={valBits} @ {cmdPos}: [{string.Join(", ", val.Length > 0 ? val.Select(b => $"0x{b:X2}") : ["(empty)"])}]");
            }

            // Try as LEGACY format (continuing past terminators)
            sub.Position = 0;
            _output.WriteLine($"\nAs LEGACY format (continuing past terminators):");
            while (sub.Position < remainingBits && !sub.Overflowed)
            {
                int propPos = sub.Position;
                uint h = sub.ReadSerializeInt(37);
                if (h == 0 || h > 36)
                {
                    _output.WriteLine($"  [{propPos}]: handle={h} (terminator), remaining={sub.RemainingBits}b");
                    if (sub.RemainingBits < 4) break;
                    continue;
                }
                var prop = schema.FindByHandle(h);
                ulong? nb = sub.ReadSip();
                if (nb == null) break;
                int vbits = (int)nb.Value;
                int valStart = sub.Position;
                _output.WriteLine($"  [{propPos}]: handle={h} {prop?.Name} valBits={vbits} @ {valStart} (valEnd={valStart + vbits}/{remainingBits})");
                if (valStart + vbits > remainingBits)
                    _output.WriteLine($"    *** CLIPPED by block boundary ***");
                sub.ReadBits(Math.Min(vbits, remainingBits - sub.Position));
            }
        }

        _output.WriteLine($"  (block 10 fixture bytes 520-540: {BitConverter.ToString(payload.Skip(520).Take(20).ToArray())})");

        _output.WriteLine($"\nEnd at pos={r.Position}/{payloadEnd}, consumed={r.Position - payloadStart}/{payloadBits}b");
    }

    [Fact]
    public void DecodeBlock10_RepLayout_ProducesHandle9AndHandle15()
    {
        byte[] payload = LoadFixture();

        // Navigate to block 10 payload
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref r, i);

        int remainingBeforePayload = r.Position;
        DecodeRepLayoutStream(ref r);
        int consumed = r.Position - remainingBeforePayload;
        _output.WriteLine($"V3 block 10 consumed {consumed} bits total");
    }

    [Fact]
    public void ExtractHandle16_RawValueBits()
    {
        byte[] payload = LoadFixture();

        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref r, i);

        r.ReadBit(); r.ReadBit();
        int payloadBits = (int)(r.ReadSip() ?? 0);
        int payloadStart = r.Position;
        _output.WriteLine($"Block 10 payload: {payloadBits}b @ bit {payloadStart}");

        var schema = PcSchema.Build();
        while (r.Position < payloadStart + payloadBits && !r.Overflowed)
        {
            int propStart = r.Position;
            uint handle = r.ReadSerializeInt(37);
            if (handle == 0 || handle > 36) break;

            ulong? nb = r.ReadSip();
            if (nb == null) break;
            int valBits = (int)nb.Value;
            int valStart = r.Position;

            var prop = schema.FindByHandle(handle);
            string name = prop?.Name ?? "?";

            _output.WriteLine($"Handle {handle} {name} ({prop?.Type}): {valBits}b @ {valStart}");

            if (handle == 16)
            {
                int valByteLen = (valBits + 7) / 8;
                var rawBytes = new byte[valByteLen];
                for (int bi = 0; bi < valBits; bi++)
                {
                    int absBit = valStart + bi;
                    if (((payload[absBit / 8] >> (absBit % 8)) & 1) != 0)
                        rawBytes[bi >> 3] |= (byte)(1 << (bi & 7));
                }

                _output.WriteLine($"  Raw value ({valBits}b): [{string.Join(", ", rawBytes.Select(b => $"0x{b:X2}"))}]");

                var vr = new Ue5BitReader(rawBytes, valBits);
                int flag = vr.ReadBit();
                _output.WriteLine($"  CustomDelta 1-bit flag: {flag}");

                int remaining = valBits - 1;

                var valueBytes = new byte[(remaining + 7) / 8];
                for (int i = 0; i < remaining; i++)
                {
                    if (vr.ReadBit() != 0)
                        valueBytes[i >> 3] |= (byte)(1 << (i & 7));
                }
                _output.WriteLine($"  Type-specific value ({remaining}b): [{string.Join(", ", valueBytes.Select(b => $"0x{b:X2}"))}]");

                vr.Position = 1;
                int serialize = vr.ReadBit();
                short p = ReadCompressedShortAxis(ref vr);
                short y = ReadCompressedShortAxis(ref vr);
                short r2 = ReadCompressedShortAxis(ref vr);
                int consumed = vr.Position;
                _output.WriteLine($"  Compressed FRotator: consumed={consumed}/{valBits}, serialize={serialize}, p={p}, y={y}, r={r2}");
                if (consumed == valBits)
                    _output.WriteLine($"  ==> MATCHES");
                else
                    _output.WriteLine($"  ==> MISMATCH by {valBits - consumed} bits");

                vr.Position = 1;
                _output.WriteLine($"  Raw bytes after flag:");
                for (int i = 0; i < remaining; i += 8)
                {
                    byte b = 0;
                    for (int j = 0; j < 8 && i + j < remaining; j++)
                    {
                        if (vr.ReadBit() != 0)
                            b |= (byte)(1 << j);
                    }
                    _output.WriteLine($"    group {i / 8}: 0x{b:X2}");
                }
            }

            r.ReadBits(valBits);
        }

        int totalConsumed = r.Position - payloadStart;
        _output.WriteLine($"Total consumed: {totalConsumed}/{payloadBits}");
    }

    private static void DecodeRepLayoutStream(ref Ue5BitReader reader)
    {
        var schema = PcSchema.Build();
        int end = reader.Position + (int)(reader.ReadSip() ?? 0);
        int start = reader.Position;

        while (reader.Position + 1 <= end && !reader.Overflowed)
        {
            uint handle = reader.ReadSerializeInt(37);
            if (handle == 0 || handle > 36)
            {
                if (reader.RemainingBits < 4) break;
                continue;
            }

            var prop = schema.FindByHandle(handle);
            if (prop == null) continue;

            ulong? nb = reader.ReadSip();
            if (nb == null) continue;
            int numPayloadBits = (int)nb.Value;
            int valueEnd = reader.Position + numPayloadBits;

            switch (prop.Type)
            {
                case PropType.ByteArray:
                {
                    ushort count = reader.ReadUInt16();
                    byte[] buf = new byte[count];
                    for (int i = 0; i < count && reader.Position < end; i++)
                        buf[i] = reader.ReadUInt8();
                    break;
                }
                case PropType.Int16:
                {
                    reader.ReadUInt16();
                    break;
                }
                case PropType.Float:
                {
                    reader.ReadBit();
                    reader.ReadUInt32();
                    break;
                }
                case PropType.Bool:
                {
                    reader.ReadBit();
                    break;
                }
                default:
                {
                    // Skip unknown property type values
                    if (numPayloadBits > 0)
                        reader.ReadBits(numPayloadBits);
                    break;
                }
            }

            // Correct position to end of declared value (handles over-read)
            if (reader.Position > valueEnd + 2)
                reader.Position = valueEnd;

            if (reader.Overflowed)
                reader.ClearOverflow();
        }
    }

    private static int FindV3Start(byte[] payload)
    {
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        return r.Position;
    }

    private static PropertySchema? CmdIndexToProp(uint cmdIndex, ActorSchema schema)
    {
        if (cmdIndex < (uint)schema.RootProperties.Count)
            return schema.RootProperties[(int)cmdIndex];
        return null;
    }

    private static short ReadCompressedShortAxis(ref Ue5BitReader reader)
    {
        if (reader.RemainingBits < 1) return 0;
        int shortFlag = reader.ReadBit();
        if (shortFlag == 1)
            return (short)reader.ReadUInt16();
        return (sbyte)reader.ReadUInt8();
    }

    private static void SkipToV3Start(ref Ue5BitReader r)
    {
        r.ReadBit();
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++) SkipExport(ref r);
        IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r);
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint bits = r.ReadSerializeInt(25);
            r.ReadBits((int)bits * 3);
        }
        r.ReadBit(); r.ReadBit(); r.ReadBit();
    }

    private static void SkipExport(ref Ue5BitReader r)
    {
        var g = IntrepidNetGuid.Read(ref r);
        if (g.ObjectId == 0) return;
        int flags = r.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }
    }

    private static void WalkOneBlock(ref Ue5BitReader r, int index)
    {
        int bhr = r.ReadBit();
        int bica = r.ReadBit();
        if (bica == 0)
        {
            r.ReadSip();
            int stablyBit = r.ReadBit();
            if (bhr == 0 && stablyBit == 0)
            {
                int bNew = r.ReadBit();
                if (bNew != 0) r.ReadSip();
                int hasPayload = r.ReadBit();
                if (hasPayload == 1)
                {
                    ulong n = r.ReadSip() ?? 0;
                    if (n > 0) r.ReadBits((int)n);
                }
            }
        }
        else
        {
            ulong n = r.ReadSip() ?? 0;
            if (n > 0) r.ReadBits((int)n);
        }
    }
}


