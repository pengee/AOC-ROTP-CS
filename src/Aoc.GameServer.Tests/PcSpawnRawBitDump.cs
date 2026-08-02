using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class PcSpawnRawBitDump
{
    private readonly ITestOutputHelper _output;

    public PcSpawnRawBitDump(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>
    /// Dump raw hex of V3 block section from capture and generated payload,
    /// along with manual bit-by-bit trace of blocks 0-9's header format
    /// to verify whether block-level SIP exists in the capture for [0][0] blocks.
    /// </summary>
    [Fact]
    public void DumpRawV3BlockBits()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] capture = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));

        // Generate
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

        var sb = new StringBuilder();

        // Get V3 start for both
        int capV3Start = FindV3Start(capture);
        int genV3Start = FindV3Start(generated);

        sb.AppendLine($"Capture V3 @ bit {capV3Start} (byte {capV3Start / 8}.{capV3Start % 8})");
        sb.AppendLine($"Gen     V3 @ bit {genV3Start} (byte {genV3Start / 8}.{genV3Start % 8})");

        // Dump raw hex of V3 section
        int capV3Bits = capture.Length * 8 - capV3Start;
        int genV3Bits = generated.Length * 8 - genV3Start;
        byte[] capV3Bytes = ExtractBitsToBytes(capture, capV3Start, capV3Bits);
        byte[] genV3Bytes = ExtractBitsToBytes(generated, genV3Start, genV3Bits);
        
        sb.AppendLine($"Capture V3 raw ({capV3Bits}b):");
        sb.AppendLine(HexDump(capV3Bytes, capV3Bits));
        sb.AppendLine($"Gen V3 raw ({genV3Bits}b):");
        sb.AppendLine(HexDump(genV3Bytes, genV3Bits));

        // Now manually trace the first block from capture (block 0 = [0][0])
        sb.AppendLine("\n=== Manual trace: capture block 0 ===");
        var cr = new Ue5BitReader(capture, capture.Length * 8);
        cr.Position = capV3Start;
        
        int bit0 = cr.ReadBit();
        int bit1 = cr.ReadBit();
        sb.AppendLine($"  header bits: [{bit0}][{bit1}]");
        
        int beforeSip = cr.Position;
        ulong sipVal = cr.ReadSip() ?? 999;
        sb.AppendLine($"  subIdx=SIP({sipVal}) consumed {cr.Position - beforeSip}b");
        
        int stably = cr.ReadBit();
        sb.AppendLine($"  stably={stably}");
        
        if (stably == 0) {
            int bNew = cr.ReadBit();
            sb.AppendLine($"  bNew={bNew}");
            if (bNew != 0) {
                ulong ct = cr.ReadSip() ?? 0;
                sb.AppendLine($"  classType=SIP({ct})");
            }
            int hasPayload = cr.ReadBit();
            sb.AppendLine($"  hasPayload={hasPayload}");
            if (hasPayload != 0) {
                ulong ps = cr.ReadSip() ?? 0;
                sb.AppendLine($"  payloadSip=SIP({ps})");
                cr.ReadBits((int)ps);
            }
        }
        
        // After "sub-path", check if there's a block-level SIP
        int afterSubPath = cr.Position;
        sb.AppendLine($"  after sub-path: @{afterSubPath}");
        
        // Peek: read next 8 bits and show them
        int peekPos = cr.Position;
        if (cr.RemainingBits >= 16) {
            uint peek8 = (uint)cr.ReadBits(8);
            sb.AppendLine($"  next 8 bits: 0x{peek8:X2} ({peek8})");
            // If these look like SIP(0) = 0x00, then block-level SIP exists
            // Check continuation bit: LSB of 0x00 = 0 → no continuation
            // Value = 0x00 >> 1 = 0x00 = 0
            // So SIP(0) → 0x00 → yes!
            ulong peekSip = (peek8 >> 1) & 0x7F;
            int cont = (int)(peek8 & 1);
            sb.AppendLine($"    as SIP: value={peekSip} cont={cont} -> {(cont == 0 ? "SIP(0)" : "multi-byte SIP")}");
            
            if (cont == 0 && peekSip == 0) {
                sb.AppendLine($"  => Block-level SIP(0) PRESENT in capture!");
            } else if (cont == 0) {
                sb.AppendLine($"  => Block-level SIP({peekSip}) PRESENT in capture!");
            } else {
                sb.AppendLine($"  => First byte of multi-byte payload SIP");
            }
        }
        cr.Position = peekPos; // restore

        // Also check generated block 0
        sb.AppendLine("\n=== Manual trace: generated block 0 ===");
        var gr = new Ue5BitReader(generated, generated.Length * 8);
        gr.Position = genV3Start;
        
        bit0 = gr.ReadBit();
        bit1 = gr.ReadBit();
        sb.AppendLine($"  header bits: [{bit0}][{bit1}]");
        
        beforeSip = gr.Position;
        sipVal = gr.ReadSip() ?? 999;
        sb.AppendLine($"  subIdx=SIP({sipVal}) consumed {gr.Position - beforeSip}b");
        
        stably = gr.ReadBit();
        sb.AppendLine($"  stably={stably}");
        
        if (stably == 0) {
            int bNew = gr.ReadBit();
            sb.AppendLine($"  bNew={bNew}");
            if (bNew != 0) {
                ulong ct = gr.ReadSip() ?? 0;
                sb.AppendLine($"  classType=SIP({ct})");
            }
            int hasPayload = gr.ReadBit();
            sb.AppendLine($"  hasPayload={hasPayload}");
            if (hasPayload != 0) {
                ulong ps = gr.ReadSip() ?? 0;
                sb.AppendLine($"  payloadSip=SIP({ps})");
                gr.ReadBits((int)ps);
            }
        }
        
        afterSubPath = gr.Position;
        sb.AppendLine($"  after sub-path: @{afterSubPath}");
        
        peekPos = gr.Position;
        if (gr.RemainingBits >= 16) {
            uint peek8 = (uint)gr.ReadBits(8);
            sb.AppendLine($"  next 8 bits: 0x{peek8:X2} ({peek8})");
            ulong peekSip = (peek8 >> 1) & 0x7F;
            int cont = (int)(peek8 & 1);
            sb.AppendLine($"    as SIP: value={peekSip} cont={cont} -> {(cont == 0 ? "single-byte SIP" : "multi-byte SIP")}");
            if (cont == 0 && peekSip == 0)
                sb.AppendLine($"  => Block-level SIP(0) PRESENT in generated!");
            else if (cont == 0)
                sb.AppendLine($"  => Block-level SIP({peekSip}) in generated");
            else
                sb.AppendLine($"  => Multi-byte SIP in generated");
        }
        gr.Position = peekPos;

        // Now also check what the NEXT block starts with in the capture
        sb.AppendLine("\n=== After capture block 0, skip to next block ===");
        cr.Position = capV3Start + 13; // block 0 consumed 13 bits per decode
        int crPosAfter = cr.Position;
        bit0 = cr.ReadBit();
        bit1 = cr.ReadBit();
        sb.AppendLine($"  next block header @{crPosAfter}: [{bit0}][{bit1}]");
        cr.Position = crPosAfter; // restore
        
        // Now try WITH block-level SIP to see if we get different alignment
        sb.AppendLine("\n=== Capture block 0 WITH block-level SIP read ===");
        cr.Position = capV3Start;
        cr.ReadBits(13); // skip sub-path (13 bits)
        // Try reading SIP here
        if (cr.RemainingBits >= 8) {
            uint sipCheck = (uint)cr.ReadBits(8);
            sb.AppendLine($"  If we read 8 bits after sub-path: 0x{sipCheck:X2}");
            ulong sipValCheck = (sipCheck >> 1) & 0x7F;
            int contCheck = (int)(sipCheck & 1);
            sb.AppendLine($"  As SIP: value={sipValCheck} cont={contCheck}");
            // Now check if the next bits look like a block header
            if (cr.RemainingBits >= 2) {
                int nextB0 = cr.ReadBit();
                int nextB1 = cr.ReadBit();
                sb.AppendLine($"  After SIP read, next header: [{nextB0}][{nextB1}]");
                sb.AppendLine($"  Expected for block 1: [0][0]");
            }
        }

        string outPath = Path.Combine(resDir, "raw_v3_block_bits.txt");
        File.WriteAllText(outPath, sb.ToString());
        _output.WriteLine(sb.ToString());
    }

    private static int FindV3Start(byte[] data)
    {
        var r = new Ue5BitReader(data, data.Length * 8);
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
        r.ReadBit(); r.ReadBit(); r.ReadBit();
        return r.Position;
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

    private static byte[] ExtractBitsToBytes(byte[] src, int startBit, int bitCount)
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

    private static string HexDump(byte[] data, int totalBits)
    {
        var sb = new StringBuilder();
        int bytesToShow = (totalBits + 7) / 8;
        for (int i = 0; i < bytesToShow; i += 16)
        {
            sb.Append($"  {i:X4}: ");
            for (int j = 0; j < 16 && i + j < bytesToShow; j++)
            {
                sb.Append($"{data[i + j]:X2} ");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
