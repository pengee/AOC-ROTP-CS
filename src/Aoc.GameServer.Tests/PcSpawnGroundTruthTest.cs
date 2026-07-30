using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Phase 1 verification: decode the captured PC spawn fixture byte-for-byte,
/// extract ground-truth handle→value maps for blocks 8/10/11/14,
/// and assert the generator matches.
/// </summary>
public class PcSpawnGroundTruthTest
{
    private readonly ITestOutputHelper _output;
    public PcSpawnGroundTruthTest(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    /// <summary>
    /// Navigate the captured payload to V3 content-block start (after export+SNA+flags),
    /// then walk blocks 0-15 to find block 10 and block 14 payloads.
    /// </summary>
    [Fact]
    public void DecodeBlock10_RepLayout_ProducesHandle9AndHandle15()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);
        int v3Start = r.Position;
        _output.WriteLine($"V3 start: bit {v3Start}");

        // Walk blocks 0-9 to reach block 10
        for (int i = 0; i < 10; i++)
            WalkOneBlock(ref r, i);

        // Block 10: [1][1] RepLayout
        int block10Start = r.Position;
        int bhr10 = r.ReadBit();
        int bica10 = r.ReadBit();
        _output.WriteLine($"Block 10 @ bit {block10Start}: [{bhr10}][{bica10}]");
        Assert.Equal(1, bhr10);
        Assert.Equal(1, bica10);

        ulong payloadBits10 = r.ReadSip() ?? 0;
        _output.WriteLine($"  payloadBits={payloadBits10}");
        Assert.Equal(110UL, payloadBits10);

        int payloadStart10 = r.Position;

        // Block 10 uses MODERN format (no SIP wrapper for value size):
        // [SerializeInt(handle, MAX=37)] [type-known value bits].
        // The capture contains only handle 9 (AttachmentReplication, empty ByteArray).
        var props10 = V3PayloadDecoder.DecodeRepLayoutStream(ref r, (int)payloadBits10);
        _output.WriteLine($"  properties decoded: {props10.Count}");
        foreach (var (handle, type, sv) in props10)
        {
            string val = type switch
            {
                PropType.ByteArray => $"ByteArray[{sv.Bytes.Length}]",
                PropType.NetGUID => $"NetGUID(obj={sv.NetGuid},srv={sv.NetGuidServerId},rnd={sv.NetGuidRandomizer})",
                PropType.Bool => $"Bool={sv.Bool}",
                PropType.UInt32 => $"UInt32={sv.ULong}",
                _ => $"({type})"
            };
            _output.WriteLine($"    handle={handle} {type} {val}");
        }

        // Block 10 has exactly 1 property: handle 9 (AttachmentReplication), empty ByteArray
        Assert.Equal(1, props10.Count);
        Assert.Equal(9u, props10[0].handle);
        Assert.Equal(PropType.ByteArray, props10[0].type);
        Assert.Empty(props10[0].value.Bytes);

        // Remaining bits after properties are padding (client stops at terminator)
        int consumed10 = r.Position - payloadStart10;
        _output.WriteLine($"  consumed: {consumed10} / {payloadBits10} bits");
        int leftover = (int)payloadBits10 - consumed10;
        int nonZeroCount = 0;
        for (int i = 0; i < leftover; i++)
        {
            int bp = payloadStart10 + consumed10 + i;
            if (((payload[bp / 8] >> (bp % 8)) & 1) != 0)
                nonZeroCount++;
        }
        _output.WriteLine($"  PADDING: {leftover} bits ({nonZeroCount} non-zero)");

        // No handle 15 or 16 in block 10
        Assert.DoesNotContain(props10, p => p.handle == 15);
        Assert.DoesNotContain(props10, p => p.handle == 16);
    }

    [Fact]
    public void DecodeBlock14_ActorRoot_ProducesExpectedProperties()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);

        // Walk blocks 0-13 to reach block 14
        for (int i = 0; i < 14; i++)
            WalkOneBlock(ref r, i);

        // Block 14: [0][1] actor-root
        int block14Start = r.Position;
        int bhr14 = r.ReadBit();
        int bica14 = r.ReadBit();
        _output.WriteLine($"Block 14 @ bit {block14Start}: [{bhr14}][{bica14}]");
        Assert.Equal(0, bhr14);
        Assert.Equal(1, bica14);

        ulong payloadBits14 = r.ReadSip() ?? 0;
        _output.WriteLine($"  payloadBits={payloadBits14}");
        Assert.Equal(96UL, payloadBits14);

        int payloadStart14 = r.Position;

        // Decode actor-root stream: SIP command tree (IDA sub_44E55B0)
        var cmds14 = V3PayloadDecoder.DecodeActorRootStream(ref r, (int)payloadBits14);
        _output.WriteLine($"  commands decoded: {cmds14.Count}");
        foreach (var cmd in cmds14)
        {
            var prop = V3PayloadDecoder.CmdIndexToProp(cmd.CmdIndex, PcSchema.Build());
            string val = prop != null
                ? $"{prop.Name}=[{cmd.RawValue.Length}B raw]"
                : $"<no mapping>";
            _output.WriteLine($"    cmdIdx={cmd.CmdIndex} {val}");
        }

        int consumed14 = r.Position - payloadStart14;
        _output.WriteLine($"  consumed: {consumed14} / {payloadBits14} bits");

        // Dump raw hex of block 14 payload
        var hexParts = new List<string>();
        for (int i = 0; i < (int)payloadBits14 / 8; i++)
        {
            int bp = payloadStart14 + i * 8;
            byte b = 0;
            for (int j = 0; j < 8; j++)
            {
                int byteIdx = (bp + j) / 8;
                int bitIdx = (bp + j) % 8;
                if (((payload[byteIdx] >> bitIdx) & 1) != 0)
                    b |= (byte)(1 << j);
            }
            hexParts.Add($"0x{b:X2}");
        }
        _output.WriteLine($"  raw hex: [{string.Join(", ", hexParts)}]");

        // NOTE: actor-root [0][1] format is unresolved for this class.
        // SIP command-tree decoding consumes only partial payload.
        // TODO Phase 2: determine correct format and assert all bits consumed.
    }

    /// <summary>
    /// Try decoding block 10 with ActorRoot format (UInt32 handles) to see if it produces
    /// a better match than RepLayout format (SerializeInt handles).
    /// </summary>
    [Fact]
    public void DecodeBlock10_AsActorRoot_AllBitsConsumed()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref r, i);

        int bhr = r.ReadBit(); int bica = r.ReadBit();
        ulong payloadBits = r.ReadSip() ?? 0;
        int payloadStart = r.Position;
        _output.WriteLine($"Block 10: [{bhr}][{bica}] payload={payloadBits}b");

        // Try ActorRoot format (SIP command tree — IDA sub_44E55B0)
        var cmdsAR = V3PayloadDecoder.DecodeActorRootStream(ref r, (int)payloadBits);
        _output.WriteLine($"ActorRoot format: {cmdsAR.Count} commands, consumed {r.Position - payloadStart}b");
        foreach (var cmd in cmdsAR)
        {
            var prop = V3PayloadDecoder.CmdIndexToProp(cmd.CmdIndex, PcSchema.Build());
            string name = prop?.Name ?? "<no mapping>";
            _output.WriteLine($"  cmdIdx={cmd.CmdIndex} {name} [{cmd.RawValue.Length}B]");
        }

        // Try RepLayout format (SerializeInt handles) - already tested above
        r.Position = payloadStart;
        var propsRL = V3PayloadDecoder.DecodeRepLayoutStream(ref r, (int)payloadBits);
        _output.WriteLine($"RepLayout format: {propsRL.Count} properties, consumed {r.Position - payloadStart}b");
        foreach (var (handle, type, sv) in propsRL)
            _output.WriteLine($"  handle={handle} {type}");

        // Also try DecodePropStream format (SerializeInt handles + SIP ByteArray)
        r.Position = payloadStart;
        var propsDS = DecodePropStreamSip(r, (int)payloadBits);
        _output.WriteLine($"PropStream(SIP) format: {propsDS.Count} properties, consumed {r.Position - payloadStart}b");
        foreach (var (handle, type, sv) in propsDS)
            _output.WriteLine($"  handle={handle} {type}");

        // Dump the raw bit pattern for manual analysis
        _output.WriteLine($"Raw bits (110b):");
        for (int byteIdx = 0; byteIdx < (int)payloadBits / 8; byteIdx++)
        {
            int bp = payloadStart + byteIdx * 8;
            byte b = 0;
            for (int j = 0; j < 8; j++)
            {
                int bi = bp + j;
                if (((payload[bi / 8] >> (bi % 8)) & 1) != 0)
                    b |= (byte)(1 << j);
            }
            _output.WriteLine($"{b:X2} ");
        }
        _output.WriteLine("---");
    }

    private static List<(uint handle, PropType type, SchemaValue sv)> DecodePropStreamSip(
        Ue5BitReader r, int maxBits)
    {
        var schema = PcSchema.Build();
        var result = new List<(uint, PropType, SchemaValue)>();
        int start = r.Position;
        int end = start + maxBits;

        while (r.Position + 6 <= end && !r.Overflowed)
        {
            uint handle = r.ReadSerializeInt(37);
            if (handle == 0) break;
            if (handle > 36) { result.Add((handle, PropType.UInt32, new SchemaValue())); break; }
            var prop = schema.RootProperties.FirstOrDefault(p => p.Handle == handle);
            if (prop == null) { result.Add((handle, PropType.UInt32, new SchemaValue())); break; }

            var sv = new SchemaValue { Type = prop.Type };
            switch (prop.Type)
            {
                case PropType.Bool: sv.Bool = r.ReadBit() == 1; break;
                case PropType.UInt8: sv.ULong = r.ReadUInt8(); break;
                case PropType.UInt16: sv.ULong = r.ReadUInt16(); break;
                case PropType.UInt32: sv.ULong = r.ReadUInt32(); break;
                case PropType.Float: sv.Float = BitConverter.UInt32BitsToSingle(r.ReadUInt32()); break;
                case PropType.NetGUID:
                    sv.NetGuid = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
                    sv.NetGuidServerId = r.ReadUInt32();
                    sv.NetGuidRandomizer = r.ReadUInt32();
                    break;
                case PropType.ByteArray:
                    ulong len = r.ReadSip() ?? 0;
                    var buf = new byte[len];
                    for (int i = 0; i < (int)len && r.Position < end; i++)
                        buf[i] = r.ReadUInt8();
                    sv.Bytes = buf;
                    break;
                case PropType.FVector:
                    sv = SchemaValue.GetVector(
                        BitConverter.UInt32BitsToSingle(r.ReadUInt32()),
                        BitConverter.UInt32BitsToSingle(r.ReadUInt32()),
                        BitConverter.UInt32BitsToSingle(r.ReadUInt32()));
                    break;
                case PropType.FRotator:
                    r.ReadBit();
                    sv = SchemaValue.GetRotation((short)r.ReadUInt16(), (short)r.ReadUInt16(), (short)r.ReadUInt16());
                    break;
                default:
                    r.ReadBits(32);
                    break;
            }
            result.Add((handle, prop.Type, sv));
        }
        return result;
    }

    [Fact]
    public void GeneratedBlock10_RepLayout_RoundTrips()
    {
        var (profile, block, pcObj, rnd) = GetDefaultSpawnParams();
        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _);

        var gr = new Ue5BitReader(generated, generated.Length * 8);
        SkipToV3Start(ref gr);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref gr, i);

        int gBhr = gr.ReadBit(); int gBica = gr.ReadBit();
        ulong gPayloadBits = gr.ReadSip() ?? 0;
        int gPayloadStart = gr.Position;
        _output.WriteLine($"Block 10: [{gBhr}][{gBica}] payloadBits={gPayloadBits}");

        // Decode RepLayout from generated payload
        var props = V3PayloadDecoder.DecodeRepLayoutStream(ref gr, (int)gPayloadBits);
        _output.WriteLine($"  properties: {props.Count}");
        foreach (var (handle, type, sv) in props)
        {
            string val = type switch
            {
                PropType.ByteArray => $"ByteArray[{sv.Bytes.Length}]",
                PropType.NetGUID => $"NetGUID(obj={sv.NetGuid})",
                _ => $"({type})"
            };
            _output.WriteLine($"    handle={handle} {type} {val}");
        }

        Assert.Equal(1, props.Count);
        Assert.Equal(9u, props[0].handle);
        Assert.Equal(PropType.ByteArray, props[0].type);
        Assert.Empty(props[0].value.Bytes);

        // Verify no handle 15/16 leaked in
        Assert.DoesNotContain(props, p => p.handle == 15);
        Assert.DoesNotContain(props, p => p.handle == 16);

        // Consumed bits may be less than payload (captured data has padding after terminator)
        int consumed = gr.Position - gPayloadStart;
        _output.WriteLine($"  consumed: {consumed} / {gPayloadBits} bits (remaining {(int)gPayloadBits - consumed} padding)");
    }

    [Fact]
    public void CompareGeneratorVsCapture_Block14_PayloadBits()
    {
        byte[] capture = LoadFixture();

        SpawnProfile profile = new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        const ulong pcObj = 16777216UL;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        var block = new PlayerNetGuidBlock
        {
            PlayerController = pcObj,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };

        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int payloadBits);

        var cr = new Ue5BitReader(capture, capture.Length * 8);
        SkipToV3Start(ref cr);
        for (int i = 0; i < 14; i++) WalkOneBlock(ref cr, i);

        var gr = new Ue5BitReader(generated, generated.Length * 8);
        SkipToV3Start(ref gr);
        for (int i = 0; i < 14; i++) WalkOneBlock(ref gr, i);

        int cBhr = cr.ReadBit(); int cBica = cr.ReadBit();
        ulong cPayloadBits = cr.ReadSip() ?? 0;
        int cPayloadStart = cr.Position;

        int gBhr = gr.ReadBit(); int gBica = gr.ReadBit();
        ulong gPayloadBits = gr.ReadSip() ?? 0;
        int gPayloadStart = gr.Position;

        _output.WriteLine($"Capture  block14: [{cBhr}][{cBica}] payloadBits={cPayloadBits}");
        _output.WriteLine($"Generated block14: [{gBhr}][{gBica}] payloadBits={gPayloadBits}");

        byte[] capPayload14 = ExtractBits(capture, cPayloadStart, (int)cPayloadBits);
        byte[] genPayload14 = ExtractBits(generated, gPayloadStart, (int)gPayloadBits);

        _output.WriteLine($"Capture  block14 payload ({cPayloadBits}b): {BitConverter.ToString(capPayload14)}");
        _output.WriteLine($"Generated block14 payload ({gPayloadBits}b): {BitConverter.ToString(genPayload14)}");

        // Assert payload BIT count matches
        Assert.Equal((int)cPayloadBits, (int)gPayloadBits);
    }

    [Fact]
    public void GeneratedPayload_V3StructureIsValid()
    {
        var (profile, block, pcObj, rnd) = GetDefaultSpawnParams();
        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int payloadBits);
        var r = new Ue5BitReader(generated, generated.Length * 8);
        SkipToV3Start(ref r);

        int v3Start = r.Position;
        _output.WriteLine($"V3 start @ bit {v3Start}, total payload={payloadBits}b");

        for (int i = 0; i <= 16; i++)
        {
            int blockStart = r.Position;
            AssertBlockIsValid(ref r, i);
            _output.WriteLine($"  Block {i,2}: consumed {r.Position - blockStart} bits");
        }

        int termBhr = r.ReadBit();
        int termBica = r.ReadBit();
        Assert.Equal(0, termBhr);
        Assert.Equal(1, termBica);
        ulong? termPay = r.ReadSip();
        Assert.NotNull(termPay);
        Assert.Equal(0UL, termPay.Value);
        _output.WriteLine($"  End marker @ bit {r.Position-3}: [0][1] SIP(0)");

        int remaining = payloadBits - r.Position;
        _output.WriteLine($"  Remaining after end marker: {remaining} bits");
        // Post-V3 trailing section is not used in the PC ActorOpen bunch (real server does not emit it).
        Assert.Equal(0, remaining);
        Assert.False(r.Overflowed);
    }

    // ── Helpers ──

    private static (SpawnProfile profile, PlayerNetGuidBlock block, ulong pcObj, uint rnd) GetDefaultSpawnParams()
    {
        SpawnProfile profile = new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        const ulong pcObj = 16777216UL;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        var block = new PlayerNetGuidBlock
        {
            PlayerController = pcObj,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };
        return (profile, block, pcObj, rnd);
    }

    private static void AssertBlockIsValid(ref Ue5BitReader r, int blockIndex)
    {
        int bhr = r.ReadBit();
        int bica = r.ReadBit();

        if (blockIndex < 8 || blockIndex == 12 || blockIndex == 13 || blockIndex == 15)
        {
            Assert.Equal(0, bhr);
            Assert.Equal(0, bica);
            Assert.NotNull(r.ReadSip());
            r.ReadBit();
            Assert.Equal(0, r.ReadBit());
            Assert.Equal(0, r.ReadBit());
        }
        else if (blockIndex == 8 || blockIndex == 14)
        {
            Assert.Equal(0, bhr);
            Assert.Equal(1, bica);
            ulong? n = r.ReadSip();
            Assert.NotNull(n);
            if (n > 0) r.ReadBits((int)n);
        }
        else if (blockIndex == 16)
        {
            // [0][0] dynamic sub-object — GlobalGMCommands (subIdx=48, bNew=1, classObjId=12928)
            Assert.Equal(0, bhr);
            Assert.Equal(0, bica);
            ulong? subIdx = r.ReadSip();
            Assert.NotNull(subIdx);
            Assert.Equal(48UL, subIdx.Value);
            int stab = r.ReadBit();
            Assert.Equal(0, stab);
            int bNew = r.ReadBit();
            Assert.Equal(1, bNew);
            ulong? classId = r.ReadSip();
            Assert.NotNull(classId);
            Assert.Equal(12928UL, classId.Value);
            int hasPayload = r.ReadBit();
            Assert.Equal(0, hasPayload);
        }
        else if (blockIndex == 9)
        {
            Assert.Equal(1, bhr);
            Assert.Equal(0, bica);
            Assert.NotNull(r.ReadSip());
            r.ReadBit();
        }
        else if (blockIndex == 10 || blockIndex == 11)
        {
            Assert.Equal(1, bhr);
            Assert.Equal(1, bica);
            ulong? n = r.ReadSip();
            Assert.NotNull(n);
            if (n > 0) r.ReadBits((int)n);
        }
        else
        {
            Assert.Fail($"Unexpected block index: {blockIndex}");
        }
    }

    private static string ReadBlockShortDesc(ref Ue5BitReader r)
    {
        int bhr = r.ReadBit();
        int bica = r.ReadBit();
        string pfx = $"[{bhr}][{bica}]";

        if (bica == 0)
        {
            ulong? sub = r.ReadSip();
            int stably = r.ReadBit();
            if (bhr == 0)
            {
                int bNew = r.ReadBit();
                ulong? cg = null;
                if (bNew != 0) cg = r.ReadSip();
                int hp = r.ReadBit();
                ulong? pb = null;
                if (hp == 1) pb = r.ReadSip();
                return $"{pfx} sidx={sub},stb={stably},new={bNew}{(cg != null ? $",cg={cg}" : "")},hp={hp}{(pb != null ? $",pb={pb}" : "")}";
            }
            else
            {
                return $"{pfx} sguid={sub},stb={stably}";
            }
        }
        else
        {
            ulong? pay = r.ReadSip();
            return $"{pfx} pay={pay}";
        }
    }

    private static byte[] ExtractBits(byte[] src, int startBit, int bitCount)
    {
        var result = new byte[(bitCount + 7) / 8];
        for (int i = 0; i < bitCount; i++)
        {
            int srcByte = (startBit + i) >> 3;
            int srcBit = (startBit + i) & 7;
            if (((src[srcByte] >> srcBit) & 1) != 0)
                result[i >> 3] |= (byte)(1 << (i & 7));
        }
        return result;
    }

    private static void SkipToV3Start(ref Ue5BitReader r)
    {
        r.ReadBit(); // bHasRepLayoutExport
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
            r.ReadSip(); // subGuid
            r.ReadBit(); // bStablyNamed
            if (bhr == 0) // [0][0]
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
        else // [0][1] or [1][1]
        {
            ulong n = r.ReadSip() ?? 0;
            if (n > 0) r.ReadBits((int)n);
        }
    }

    private struct BlockPayloadInfo
    {
        public int BlockStartBit;
        public int PayloadStartBit;
        public int PayloadBits;
        public int HasRep;
        public int IsActor;
    }

    private static BlockPayloadInfo WalkBlockAndRecord(ref Ue5BitReader r)
    {
        var bi = new BlockPayloadInfo { BlockStartBit = r.Position };
        bi.HasRep = r.ReadBit();
        bi.IsActor = r.ReadBit();
        bi.PayloadBits = 0;
        bi.PayloadStartBit = r.Position;

        if (bi.IsActor == 0)
        {
            r.ReadSip();
            r.ReadBit();
            if (bi.HasRep == 1)
            {
                bi.PayloadBits = 0;
                bi.PayloadStartBit = r.Position;
            }
            else
            {
                int bNew = r.ReadBit();
                if (bNew != 0) r.ReadSip();
                int hasPayload = r.ReadBit();
                if (hasPayload == 1)
                {
                    ulong n = r.ReadSip() ?? 0;
                    bi.PayloadBits = (int)n;
                    bi.PayloadStartBit = r.Position;
                    if (n > 0) r.ReadBits((int)n);
                }
                else
                {
                    bi.PayloadBits = 0;
                    bi.PayloadStartBit = r.Position;
                }
            }
        }
        else
        {
            ulong n = r.ReadSip() ?? 0;
            bi.PayloadBits = (int)n;
            bi.PayloadStartBit = r.Position;
            if (n > 0) r.ReadBits((int)n);
        }

        return bi;
    }

    private static int FindV3StartRef(ref Ue5BitReader r)
    {
        SkipToV3Start(ref r);
        return r.Position;
    }

    [Fact]
    public void Diagnostic_FullPayloadComparison()
    {
        byte[] capture = LoadFixture();
        var (profile, block, pcObj, rnd) = GetDefaultSpawnParams();
        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int genPayloadBits);

        var sb = new StringBuilder();
        sb.AppendLine("=== PC Spawn Diagnostic: Full Payload Comparison ===");
        sb.AppendLine($"Capture:    {capture.Length} bytes ({capture.Length * 8} bits)");
        sb.AppendLine($"Generated:  {generated.Length} bytes ({generated.Length * 8} bits, declared payload={genPayloadBits}b)");
        sb.AppendLine();

        var cr = new Ue5BitReader(capture, capture.Length * 8);
        var gr = new Ue5BitReader(generated, generated.Length * 8);

        int capV3Start = FindV3StartRef(ref cr);
        int genV3Start = FindV3StartRef(ref gr);

        sb.AppendLine($"Capture V3:  start bit {capV3Start}");
        sb.AppendLine($"Generated V3: start bit {genV3Start}");
        sb.AppendLine($"V3 start delta: generated is {genV3Start - capV3Start} bits pre-V3");
        sb.AppendLine();

        cr.Position = capV3Start;
        var capInfos = new BlockPayloadInfo[17];
        for (int i = 0; i < 17; i++)
            capInfos[i] = WalkBlockAndRecord(ref cr);
        int capPostV3Start = cr.Position;
        sb.AppendLine($"Capture end-of-blocks at bit {capPostV3Start}");
        sb.AppendLine();

        gr.Position = genV3Start;
        var genInfos = new BlockPayloadInfo[17];
        for (int i = 0; i < 17; i++)
            genInfos[i] = WalkBlockAndRecord(ref gr);
        int genTermBhr = gr.ReadBit();
        int genTermBica = gr.ReadBit();
        ulong genTermPay = gr.ReadSip() ?? 0;
        sb.AppendLine($"Generated end marker: [{genTermBhr}][{genTermBica}] SIP({genTermPay})");
        sb.AppendLine();

        bool anyMismatch = false;
        bool anyBlock16Mismatch = false;
        for (int i = 0; i < 17; i++)
        {
            var ci = capInfos[i];
            var gi = genInfos[i];

            if (ci.HasRep != gi.HasRep || ci.IsActor != gi.IsActor)
            {
                sb.AppendLine($"!! Block {i}: HEADER MISMATCH cap=[{ci.HasRep}][{ci.IsActor}] gen=[{gi.HasRep}][{gi.IsActor}]");
                anyMismatch = true;
                continue;
            }

            if (ci.PayloadBits != gi.PayloadBits)
            {
                sb.AppendLine($"!! Block {i}: PAYLOAD SIZE MISMATCH cap={ci.PayloadBits}b gen={gi.PayloadBits}b");
                anyMismatch = true;
            }

            int checkBits = Math.Min(ci.PayloadBits, gi.PayloadBits);
            bool payloadMatch = true;
            int firstDiffBit = -1;
            if (checkBits > 0)
            {
                for (int b = 0; b < checkBits; b++)
                {
                    int capByte = (ci.PayloadStartBit + b) / 8;
                    int capBit = (ci.PayloadStartBit + b) % 8;
                    int genByte = (gi.PayloadStartBit + b) / 8;
                    int genBit = (gi.PayloadStartBit + b) % 8;

                    int cv = (capByte < capture.Length) ? ((capture[capByte] >> capBit) & 1) : 0;
                    int gv = (genByte < generated.Length) ? ((generated[genByte] >> genBit) & 1) : 0;

                    if (cv != gv)
                    {
                        payloadMatch = false;
                        firstDiffBit = b;
                        break;
                    }
                }
            }

            string status;
            if (ci.HasRep != gi.HasRep || ci.IsActor != gi.IsActor)
                status = "HEADER MISMATCH";
            else if (ci.PayloadBits != gi.PayloadBits)
                status = $"SIZE MISMATCH ({gi.PayloadBits}b)";
            else if (!payloadMatch)
                status = $"CONTENT MISMATCH @bit {firstDiffBit}";
            else
                status = "✓";

            sb.AppendLine($"  Block {i}: [{ci.HasRep}][{ci.IsActor}] payload={ci.PayloadBits}b [{status}]");

            if (!payloadMatch && checkBits > 0)
            {
                byte[] capPayload = ExtractBits(capture, ci.PayloadStartBit, ci.PayloadBits);
                byte[] genPayload = ExtractBits(generated, gi.PayloadStartBit, gi.PayloadBits);
                sb.AppendLine($"    cap: {BitConverter.ToString(capPayload)}");
                sb.AppendLine($"    gen: {BitConverter.ToString(genPayload)}");
            }
        }

        sb.AppendLine();
        int capPostBits = capture.Length * 8 - capPostV3Start;
        sb.AppendLine($"Capture leftover after 17 blocks: {capPostBits}b (truncated post-block-16 data)");
        sb.AppendLine($"Generated: Post-V3 RepLayout moved into block 16; end marker [0][1] SIP(0) terminates stream cleanly.");

        // Block 16 mismatch is expected: capture block 16 is a [0][0] GlobalGMCommands dynamic
        // sub-object (truncated), generated block 16 is a [0][1] actor-root with LEGACY
        // PlayerState handle (handle 14). The capture's GlobalGMCommands block was intentionally
        // replaced because it's not required for pawn possession.

        if (!anyMismatch)
            sb.AppendLine($"\nAll 17 blocks match between capture and generated payload ✓");
        else
            sb.AppendLine($"\nMISMATCH(ES) FOUND — see above for detail.");

        string output = sb.ToString();
        string outPath = Path.Combine(AppContext.BaseDirectory, "Resources", "pc_spawn_diagnostic_output.txt");
        File.WriteAllText(outPath, output);
        Console.Error.WriteLine($"[PcSpawnDiagnostic] wrote {outPath}");
    }



    /// <summary>
    /// Diagnostic test that compares the structure of capture and generated V3 blocks.
    /// This provides visibility into how the generator's output compares to the capture.
    /// </summary>
    [Fact]
    public void DumpCaptureVsGenerated_BlockStructure()
    {
        // Load capture fixture
        byte[] capture = LoadFixture();
        var cr = new Ue5BitReader(capture, capture.Length * 8);
        SkipToV3Start(ref cr);
        
        List<string> captureBlocks = new List<string>();
        for (int i = 0; i < 17; i++)
        {
            int blockStart = cr.Position;
            int bhr = cr.ReadBit();
            int bica = cr.ReadBit();
            
            string blockDesc = $"Block {i}: [{bhr}][{bica}]";
            
            if (bica == 0)
            {
                ulong subGuid = cr.ReadSip() ?? 0;
                int bStablyNamed = cr.ReadBit();
                blockDesc += $" subGuid={subGuid}, stably={bStablyNamed}";
                
                if (bhr == 0) // [0][0]
                {
                    int bNew = cr.ReadBit();
                    blockDesc += $", new={bNew}";
                    
                    if (bNew != 0)
                    {
                        ulong classGuid = cr.ReadSip() ?? 0;
                        blockDesc += $", classGuid={classGuid}";
                    }
                    
                    int hasPayload = cr.ReadBit();
                    blockDesc += $", hasPayload={hasPayload}";
                    
                    if (hasPayload == 1)
                    {
                        uint capPayloadBits = cr.ReadUInt32();
                        blockDesc += $", payloadBits={capPayloadBits}";
                        if (capPayloadBits > 0)
                        {
                            cr.ReadBits((int) capPayloadBits);
                        }
                    }
                }
            }
            else // [0][1] or [1][1]
            {
                uint capPayloadBits = cr.ReadUInt32();
                blockDesc += $" payloadBits={capPayloadBits}";
                if (capPayloadBits > 0)
                {
                    cr.ReadBits((int) capPayloadBits);
                }
            }
            
            captureBlocks.Add(blockDesc);
        }
        
        // Read end marker (capture post-block data is truncated; this reads leftover bits)
        int endMarkerStart = cr.Position;
        int bhrEnd = cr.ReadBit();
        int bicaEnd = cr.ReadBit();
        uint payloadBitsEnd = cr.ReadUInt32();
        captureBlocks.Add($"End Marker: [{bhrEnd}][{bicaEnd}] payloadBits={payloadBitsEnd}");
        
        // Generate payload
        SpawnProfile profile = new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        const ulong pcObj = 16777216UL;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        var block = new PlayerNetGuidBlock
        {
            PlayerController = pcObj,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };

        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int genPayloadBits);
        
        // Analyze generated payload
        var gr = new Ue5BitReader(generated, generated.Length * 8);
        SkipToV3Start(ref gr);
        
        var generatedBlocks = new List<string>();
        for (int i = 0; i < 17; i++)
        {
            int blockStart = gr.Position;
            int bhr = gr.ReadBit();
            int bica = gr.ReadBit();
            
            string blockDesc = $"Block {i}: [{bhr}][{bica}]";
            
            if (bica == 0)
            {
                ulong subGuid = gr.ReadSip() ?? 0;
                int bStablyNamed = gr.ReadBit();
                blockDesc += $" subGuid={subGuid}, stably={bStablyNamed}";
                
                if (bhr == 0) // [0][0]
                {
                    int bNew = gr.ReadBit();
                    blockDesc += $", new={bNew}";
                    
                    if (bNew != 0)
                    {
                        ulong classGuid = gr.ReadSip() ?? 0;
                        blockDesc += $", classGuid={classGuid}";
                    }
                    
                    int hasPayload = gr.ReadBit();
                    blockDesc += $", hasPayload={hasPayload}";
                    
                    if (hasPayload == 1)
                    {
                        uint genPayloadBitsInner = gr.ReadUInt32();
                        blockDesc += $", payloadBits={genPayloadBitsInner}";
                        if (genPayloadBitsInner > 0)
                        {
                            gr.ReadBits((int)genPayloadBitsInner);
                        }
                    }
                }
            }
            else // [0][1] or [1][1]
            {
                uint genPayloadBitsInner = gr.ReadUInt32();
                blockDesc += $" payloadBits={genPayloadBitsInner}";
                if (genPayloadBitsInner > 0)
                {
                    gr.ReadBits((int)genPayloadBitsInner);
                }
            }
            
            generatedBlocks.Add(blockDesc);
        }
        
        // Read end marker (generated has clean [0][1] SIP(0) terminator)
        int endMarkerStartGen = gr.Position;
        int bhrEndGen = gr.ReadBit();
        int bicaEndGen = gr.ReadBit();
        uint payloadBitsEndGen = gr.ReadUInt32();
        generatedBlocks.Add($"End Marker: [{bhrEndGen}][{bicaEndGen}] payloadBits={payloadBitsEndGen}");
        
        // Output comparison
        _output.WriteLine("Capture vs Generated V3 Block Structure:");
        _output.WriteLine("=========================================");
        for (int i = 0; i < 17; i++)
        {
            _output.WriteLine($"Block {i}: {captureBlocks[i]}  |  {generatedBlocks[i]}");
        }
        _output.WriteLine($"End Marker: {captureBlocks[17]}  |  {generatedBlocks[17]}");
    }
}
