using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class PcSpawnCaptureAnalysis
{
    private readonly ITestOutputHelper _output;

    public PcSpawnCaptureAnalysis(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>
    /// Dump capture V3 blocks with correct SIP sub-object identifiers, plus
    /// raw hex payload bytes for blocks 8/10/11/14. Also compare capture vs
    /// generator block-10 payload with both MODERN and LEGACY decoding.
    /// </summary>
    [Fact]
    public void DumpCaptureV3Blocks_DecodeAll()
    {
        byte[] capture = LoadFixture();
        var r = new Ue5BitReader(capture, capture.Length * 8);
        var sb = new StringBuilder();

        SkipToV3Start(ref r);
        int v3Start = r.Position;
        sb.AppendLine($"V3 start: bit {v3Start} ({v3Start / 8}.{v3Start % 8})");
        sb.AppendLine();

        for (int bi = 0; ; bi++)
        {
            if (r.RemainingBits < 2 || r.Overflowed) break;
            int start = r.Position;

            int bhr = r.ReadBit();
            int bica = r.ReadBit();
            sb.Append($"Block {bi,2}: [{bhr}][{bica}] @{start}");

            if (bica == 0)
            {
                ulong subGuid = r.ReadSip() ?? 0;
                int stably = r.ReadBit();
                sb.Append($" subGuid={subGuid}, stably={stably}");

                if (bhr == 0) // [0][0] dynamic sub-object
                {
                    if (stably == 0)
                    {
                        int bNew = r.ReadBit();
                        sb.Append($" new={bNew}");
                        if (bNew == 1)
                        {
                            ulong cg = r.ReadSip() ?? 0;
                            sb.Append($" classGuid={cg}");
                        }
                        int hasPayload = r.ReadBit();
                        sb.Append($" hasPayload={hasPayload}");
                        if (hasPayload == 1)
                        {
                            ulong pb = r.ReadSip() ?? 0;
                            sb.Append($" payloadBits={pb}");
                            DumpPayloadHex(ref r, sb, (int)pb);
                        }
                    }
                }
            }
            else
            {
                ulong pb = r.ReadSip() ?? 0;
                sb.Append($" payloadBits={pb}");
                if (pb > 0)
                {
                    DumpPayloadHex(ref r, sb, (int)pb);
                }
            }

            int consumed = r.Position - start;
            sb.AppendLine($" total={consumed}");
        }

        sb.AppendLine($"\nRemaining bits after V3 blocks: {r.RemainingBits}");

        string output = sb.ToString();
        string outPath = Path.Combine(Path.GetTempPath(), "pc_spawn_capture_analysis.txt");
        File.WriteAllText(outPath, output);
        _output.WriteLine(output);
    }

    /// <summary>
    /// Compare capture block 10 payload with generator's block 10 payload,
    /// trying both LEGACY and MODERN decoding.
    /// </summary>
    [Fact]
    public void DumpBlock10_PayloadCompare()
    {
        byte[] capture = LoadFixture();

        // Generate payload with current generator params
        SpawnProfile profile = new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        const ulong pcObj = 16777216UL;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        var block = new PlayerNetGuidBlock
        {
            PlayerController = pcObj,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };
        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _);

        // Navigate both to block 10
        var cr = new Ue5BitReader(capture, capture.Length * 8);
        SkipToV3Start(ref cr);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref cr, i);

        var gr = new Ue5BitReader(generated, generated.Length * 8);
        SkipToV3Start(ref gr);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref gr, i);

        // Block 10 headers
        int cbhr = cr.ReadBit(); int cbica = cr.ReadBit();
        ulong cPay = cr.ReadSip() ?? 0;
        int cPayloadStart = cr.Position;

        int gbhr = gr.ReadBit(); int gbica = gr.ReadBit();
        ulong gPay = gr.ReadSip() ?? 0;
        int gPayloadStart = gr.Position;

        _output.WriteLine($"Capture  block10: [{cbhr}][{cbica}] payloadBits={cPay} at bit {cPayloadStart}");
        _output.WriteLine($"Generated block10: [{gbhr}][{gbica}] payloadBits={gPay} at bit {gPayloadStart}");

        // Dump raw payload bytes
        byte[] capPayload = ExtractBits(capture, cPayloadStart, (int)cPay);
        byte[] genPayload = ExtractBits(generated, gPayloadStart, (int)gPay);

        _output.WriteLine($"Capture  payload ({cPay}b): {BitConverter.ToString(capPayload)}");
        _output.WriteLine($"Generated payload ({gPay}b): {BitConverter.ToString(genPayload)}");

        // Try property-change decode on both (bounded to each payload)
        ActorRootReader.DecodeProperties(ref cr, 37, bunchEnd: cPayloadStart + (int)cPay);
        int capLegacyConsumed = cr.Position - cPayloadStart;

        ActorRootReader.DecodeProperties(ref gr, 37, bunchEnd: gPayloadStart + (int)gPay);
        int genLegacyConsumed = gr.Position - gPayloadStart;

        _output.WriteLine($"PropertyChange decode: capture consumed {capLegacyConsumed}/{cPay}, gen consumed {genLegacyConsumed}/{gPay}");

        // Show capture's leftover bits in LEGACY
        int capLeftover = (int)cPay - capLegacyConsumed;
        _output.WriteLine($"Capture leftover: {capLeftover} bits");
        if (capLeftover > 0)
        {
            byte[] leftover = ExtractBits(capture, cPayloadStart + capLegacyConsumed, capLeftover);
            _output.WriteLine($"Leftover hex: {BitConverter.ToString(leftover)}");
        }

        // Show generator's leftover (should be 0)
        int genLeftover = (int)gPay - genLegacyConsumed;
        _output.WriteLine($"Gen leftover: {genLeftover} bits");
    }

    private static void DumpPayloadHex(ref Ue5BitReader r, StringBuilder sb, int bits)
    {
        if (bits <= 0) return;
        int start = r.Position;
        byte[] buf = new byte[(bits + 7) / 8];
        for (int i = 0; i < bits; i++)
        {
            if (r.ReadBit() != 0)
                buf[i >> 3] |= (byte)(1 << (i & 7));
        }
        sb.Append($" raw=[{BitConverter.ToString(buf)}]");
    }

    private static byte[] LoadFixture()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        return File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));
    }

    private static void SkipToV3Start(ref Ue5BitReader r)
    {
        r.ReadBit(); // bHasRepLayoutExport
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++)
            SkipExport(ref r);
        IntrepidNetGuid.Read(ref r);
        IntrepidNetGuid.Read(ref r);
        IntrepidNetGuid.Read(ref r);
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint bits = r.ReadSerializeInt(25);
            r.ReadBits((int)bits * 3);
        }
        r.ReadBit(); r.ReadBit(); r.ReadBit(); // hasRot, hasScale, hasVel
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
}


