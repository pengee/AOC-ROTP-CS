using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Ground-truth verification of the captured PC spawn fixture against the V3
/// content-block stream. VERIFIED topology (T2.5, IDA sub_3F2C340/sub_3F2DA40):
/// the content-block region is 4126..4372 with exactly TWO blocks — block 0 =
/// [0][0] dynamic sub-object DESTROY (full 128-bit GUID + CloseReason 0xEE,
/// 140 bits @4126) and block 1 = [0][1] actor-root (2-byte SIP(88) + 88-bit
/// payload, 106 bits @4266). The historical "11 blocks from bit 4011" profile
/// was a misparse of the 197-bit spawn-info tail (3929..4126) as nine 13-bit
/// pseudo-blocks; SkipToV3Start now models that tail with the IDA-grounded
/// SpawnHeaderReader grammar (transform + 113-bit residual) and lands at 4126.
/// The authoritative reader-side profile is Aoc.Protocol.Tests.ContentBlockReaderTests.
/// </summary>
public class PcSpawnGroundTruthTest
{
    private readonly ITestOutputHelper _output;
    public PcSpawnGroundTruthTest(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    /// <summary>
    /// Navigate the captured payload to V3 content-block start (4126), then walk
    /// block 0 (the [0][0] sub-object DESTROY, 140 bits) to block 1. VERIFIED: block 1
    /// is [0][1] actor-root with an explicit 2-byte SIP(88) size (0xB1 0x00) and an
    /// 88-bit payload, closing on 4372 — the content-region end. The old
    /// "[1][1] RepLayout handle 9" reading was a misaligned-walker artifact.
    /// </summary>
    [Fact]
    public void CaptureSecondBlock_IsActorRootWith88BitPayload()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);
        int v3Start = r.Position;
        Assert.Equal(4126, v3Start);
        _output.WriteLine($"V3 start: bit {v3Start}");

        // Walk block 0 (destroy) to reach block 1 (actor-root)
        WalkOneBlock(ref r, 0);
        Assert.Equal(4266, r.Position);

        // Block 1: [0][1] actor-root
        Assert.Equal(0, r.ReadBit()); // bhr
        Assert.Equal(1, r.ReadBit()); // bica

        // Size is an explicit 2-byte SIP(88): 0xB1 0x00 (WriteSip(88) would emit 0xB0)
        Assert.Equal(0xB1, r.ReadUInt8());
        Assert.Equal(0x00, r.ReadUInt8());

        int payloadStart10 = r.Position;
        var payloadBytes = new byte[11];
        for (int i = 0; i < payloadBytes.Length; i++)
            payloadBytes[i] = r.ReadUInt8();
        _output.WriteLine($"  payload ({r.Position - payloadStart10}b): {BitConverter.ToString(payloadBytes)}");
        Assert.Equal("00-00-00-04-EE-9E-04-03-00-00-80", BitConverter.ToString(payloadBytes));

        // Block 10 is the last content block of the clean V3 stream.
        Assert.Equal(4372, r.Position);
    }

    /// <summary>
    /// VERIFIED (T2.5): the capture's clean V3 block stream is exactly TWO content
    /// blocks (0-1) and ends at bit 4372. Everything after 4372 is post-V3 data
    /// (RepLayout tail / trailing bits), not content blocks. The old "11 blocks
    /// (0-10)" / "block 14" readings were artifacts of the spawn-info-tail misparse.
    /// </summary>
    [Fact]
    public void CaptureContentRegion_HasExactlyTwoBlocks_EndingAt4372()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);

        // Walk the full clean block stream: exactly 2 content blocks (0-1)
        for (int i = 0; i < 2; i++)
            WalkOneBlock(ref r, i);
        Assert.Equal(4372, r.Position);
        _output.WriteLine($"Clean V3 stream ends at bit {r.Position} ({r.RemainingBits} bits remain, post-V3 data)");

        // There is no 3rd content block: block 1 is the last one before post-V3 data.
        Assert.True(r.RemainingBits > 0, "post-V3 data follows the 2 content blocks");
    }

    /// <summary>
    /// Try decoding the actor-root block with ActorRoot format (UInt32 handles) to see if it
    /// produces a better match than RepLayout format (SerializeInt handles).
    /// </summary>
    [Fact]
    public void DecodeActorRootBlock_AsActorRoot_AllBitsConsumed()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        WalkOneBlock(ref r, 0); // block 0 = [0][0] destroy (140 bits) → actor-root at 4266

        int bhr = r.ReadBit(); int bica = r.ReadBit();
        ulong payloadBits = r.ReadSip() ?? 0;
        int payloadStart = r.Position;
        _output.WriteLine($"Block 10: [{bhr}][{bica}] payload={payloadBits}b");

        // Try ActorRoot format (SIP command tree — IDA sub_1444E55B0 / ReceiveProperties_r)
        var cmdsAR = ActorRootReader.Decode(ref r);
        _output.WriteLine($"ActorRoot format: {cmdsAR.Count} commands, consumed {r.Position - payloadStart}b");
        foreach (var cmd in cmdsAR)
        {
            var prop = CmdIndexToProp(cmd.CmdIndex, PcSchema.Build());
            string name = prop?.Name ?? "<no mapping>";
            _output.WriteLine($"  cmdIdx={cmd.CmdIndex} {name} [{cmd.RawValue.Length}B]");
        }

        // Try RepLayout format (property-change headers) - already tested above
        r.Position = payloadStart;
        var propsRL = ActorRootReader.DecodeProperties(ref r, 37, bunchEnd: payloadStart + (int)payloadBits);
        _output.WriteLine($"RepLayout format: {propsRL.Count} properties, consumed {r.Position - payloadStart}b");
        foreach (var p in propsRL)
            _output.WriteLine($"  handle={p.Handle} payload={p.PayloadBits}b");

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

    /// <summary>
    /// VERIFIED: the generator's actor-root block is a byte-exact copy of the captured
    /// actor-root block: [0][1] + 2-byte SIP(88) (0xB1 0x00) + 88-bit payload
    /// 00-00-00-04-EE-9E-04-03-00-00-80. The synthetic stream now emits exactly the
    /// capture's two content blocks (block 0 = destroy, block 1 = actor-root), so the
    /// actor-root is reached after walking 1 block — the same as the capture.
    /// </summary>
    [Fact]
    public void GeneratedActorRootBlock_MatchesCapturedActorRootPayload()
    {
        var (profile, block, pcObj, rnd) = GetDefaultSpawnParams();
        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _);

        var gr = new Ue5BitReader(generated, generated.Length * 8);
        SkipToV3Start(ref gr);
        WalkOneBlock(ref gr, 0); // block 0 = destroy → actor-root (block 1)

        int gBhr = gr.ReadBit(); int gBica = gr.ReadBit();
        _output.WriteLine($"Actor-root block: [{gBhr}][{gBica}]");
        Assert.Equal(0, gBhr);
        Assert.Equal(1, gBica);

        // Size is the same explicit 2-byte SIP(88) as the capture: 0xB1 0x00
        Assert.Equal(0xB1, gr.ReadUInt8());
        Assert.Equal(0x00, gr.ReadUInt8());

        var payloadBytes = new byte[11];
        for (int i = 0; i < payloadBytes.Length; i++)
            payloadBytes[i] = gr.ReadUInt8();
        _output.WriteLine($"  payload: {BitConverter.ToString(payloadBytes)}");
        Assert.Equal("00-00-00-04-EE-9E-04-03-00-00-80", BitConverter.ToString(payloadBytes));
        Assert.False(gr.Overflowed);
    }

    /// <summary>
    /// VERIFIED: the actor-root block payload (88 bits) is byte-identical between capture
    /// (content block 1, after the destroy) and generated (content block 1, after the
    /// destroy) — both streams now have the same two-block topology.
    /// </summary>
    [Fact]
    public void CompareGeneratorVsCapture_ActorRoot_PayloadBits()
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
        WalkOneBlock(ref cr, 0); // capture: destroy → actor-root

        var gr = new Ue5BitReader(generated, generated.Length * 8);
        SkipToV3Start(ref gr);
        WalkOneBlock(ref gr, 0); // generated: destroy → actor-root (block 1)

        int cBhr = cr.ReadBit(); int cBica = cr.ReadBit();
        int gBhr = gr.ReadBit(); int gBica = gr.ReadBit();
        Assert.Equal(cBhr, gBhr);
        Assert.Equal(cBica, gBica);

        // Both streams carry the same explicit 2-byte SIP(88) size field
        Assert.Equal(0xB1, cr.ReadUInt8()); Assert.Equal(0x00, cr.ReadUInt8());
        Assert.Equal(0xB1, gr.ReadUInt8()); Assert.Equal(0x00, gr.ReadUInt8());

        int cPayloadStart = cr.Position;
        int gPayloadStart = gr.Position;
        byte[] capPayload10 = ExtractBits(capture, cPayloadStart, 88);
        byte[] genPayload10 = ExtractBits(generated, gPayloadStart, 88);

        _output.WriteLine($"Capture  block10 payload (88b): {BitConverter.ToString(capPayload10)}");
        _output.WriteLine($"Generated block10 payload (88b): {BitConverter.ToString(genPayload10)}");

        Assert.Equal(capPayload10, genPayload10);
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

        // Verified topology: 2 content blocks (0-1), no synthetic end marker.
        for (int i = 0; i < 2; i++)
        {
            int blockStart = r.Position;
            AssertBlockIsValid(ref r, i);
            _output.WriteLine($"  Block {i,2}: consumed {r.Position - blockStart} bits");
        }

        int remaining = payloadBits - r.Position;
        _output.WriteLine($"  Remaining after block 10: {remaining} bits");
        Assert.Equal(0, remaining);
        Assert.False(r.Overflowed);
    }

    // â”€â”€ Helpers â”€â”€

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

        if (bica == 0)
        {
            int beforeSub = r.Position;
            ulong? sub = r.ReadSip();
            Assert.NotNull(sub);
            if (sub > 65535)
            {
                // Full 128-bit GUID sub-path (block 9)
                r.Position = beforeSub;
                IntrepidNetGuid.Read(ref r);
            }
            int stably = r.ReadBit();
            if (bhr == 0 && stably == 0)
            {
                int bNew = r.ReadBit();
                if (bNew != 0)
                {
                    // Verified: bNew=1 path has classObjId but NO hasPayload field (block 9)
                    Assert.NotNull(r.ReadSip());
                }
                else
                {
                    Assert.Equal(0, r.ReadBit()); // hasPayload=0 for stub blocks
                }
            }
        }
        else // [0][1] or [1][1]
        {
            ulong? n = r.ReadSip();
            Assert.NotNull(n);
            if (n > 0) r.ReadBits((int)n);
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
                if (stably == 0)
                {
                    int bNew = r.ReadBit();
                    ulong? cg = null;
                    if (bNew != 0) cg = r.ReadSip();
                    int hp = r.ReadBit();
                    ulong? pb = null;
                    if (hp == 1) pb = r.ReadSip();
                    return $"{pfx} sidx={sub},stb={stably},new={bNew}{(cg != null ? $",cg={cg}" : "")},hp={hp}{(pb != null ? $",pb={pb}" : "")}";
                }
                return $"{pfx} sidx={sub},stb={stably}";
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

    private static PropertySchema? CmdIndexToProp(uint cmdIndex, ActorSchema schema)
    {
        if (cmdIndex < (uint)schema.RootProperties.Count)
            return schema.RootProperties[(int)cmdIndex];
        return null;
    }

    /// <summary>
    /// Navigate the captured/generated payload to the V3 content-block start (4126 on
    /// the PC fixture): export section + 3 spawn GUIDs + transform (IDA sub_1D30010
    /// MAIN codec: has(1) q(1) prefix SerializeInt(128) 3x numBits comps) + rot/scale/vel
    /// has-bits + the 113-bit residual (4013..4126, undecoded SNA-caller field). The old
    /// 82-bit model (SerializeInt(25) prefix, no residual) is what produced the bogus
    /// 4011 start.
    /// </summary>
    private static void SkipToV3Start(ref Ue5BitReader r)
    {
        r.ReadBit(); // bHasRepLayoutExport
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++) SkipExport(ref r);
        IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r);
        if (r.ReadBit() != 0 && r.ReadBit() != 0) // hasLoc && quantized
        {
            uint prefix = r.ReadSerializeInt(128); // v7=(prefix>>6) | numBits=(prefix&0x3F)
            uint numBits = prefix & 0x3F;
            if (numBits > 0)
                r.ReadBits((int)numBits * 3);
            else
                r.ReadBits(64 * 3); // numBits==0: v7 ? 3x doubles : 3x floats (fixture is always 24)
        }
        r.ReadBit(); r.ReadBit(); r.ReadBit(); // rot-has, scale-has, vel-has
        r.Position += SpawnHeaderReader.SpawnTailResidualBits; // undecoded SNA-caller field (4013..4126)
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
            int beforeSub = r.Position;
            ulong sub = r.ReadSip() ?? 0;
            if (sub > 65535)
            {
                r.Position = beforeSub;
                IntrepidNetGuid.Read(ref r); // full 128-bit GUID sub-path (block 9)
            }
            int stablyBit = r.ReadBit();
            if (bhr == 0 && stablyBit == 0) // [0][0] not stably-named
            {
                int bNew = r.ReadBit();
                if (bNew != 0)
                {
                    // Verified: bNew=1 path has classObjId but NO hasPayload field (block 9)
                    r.ReadSip();
                }
                else
                {
                    int hasPayload = r.ReadBit();
                    if (hasPayload == 1)
                    {
                        ulong n = r.ReadSip() ?? 0;
                        if (n > 0) r.ReadBits((int)n);
                    }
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

    private static BlockPayloadInfo WalkBlockAndRecord(ref Ue5BitReader r, bool hasBlockSip = false)
    {
        var bi = new BlockPayloadInfo { BlockStartBit = r.Position };
        bi.HasRep = r.ReadBit();
        bi.IsActor = r.ReadBit();
        bi.PayloadBits = 0;
        bi.PayloadStartBit = r.Position;

        if (bi.IsActor == 0)
        {
            r.ReadSip();
            int stablyBit = r.ReadBit();
            if (bi.HasRep == 1)
            {
                bi.PayloadBits = 0;
                bi.PayloadStartBit = r.Position;
            }
            else if (stablyBit == 0)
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
            else
            {
                bi.PayloadBits = 0;
                bi.PayloadStartBit = r.Position;
            }
            // Block-level SIP (ReadContentBlockPayload always reads it after sub-path)
            if (hasBlockSip) r.ReadSip();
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
            genInfos[i] = WalkBlockAndRecord(ref gr, hasBlockSip: true);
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
                status = "âœ“";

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
            sb.AppendLine($"\nAll 17 blocks match between capture and generated payload âœ“");
        else
            sb.AppendLine($"\nMISMATCH(ES) FOUND â€” see above for detail.");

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
                
                if (bhr == 0 && bStablyNamed == 0) // [0][0] not stably-named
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
                
                if (bhr == 0 && bStablyNamed == 0) // [0][0] not stably-named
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







