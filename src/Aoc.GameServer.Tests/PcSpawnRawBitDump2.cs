using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class PcSpawnRawBitDump2
{
    private readonly ITestOutputHelper _output;

    public PcSpawnRawBitDump2(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TraceCaptureBlockStructure()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] capture = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));
        var sb = new StringBuilder();

        // Generate for comparison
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

        int capV3Start = FindV3Start(capture);
        int genV3Start = FindV3Start(generated);

        sb.AppendLine($"Capture V3 start: bit {capV3Start} ({capV3Start/8}.{capV3Start%8})");
        sb.AppendLine($"Gen     V3 start: bit {genV3Start}");

        // Decode ALL capture blocks with the CORRECT sub-path + block-level distinction
        var capR = new Ue5BitReader(capture, capture.Length * 8);
        capR.Position = capV3Start;

        sb.AppendLine("\n=== CAPTURE: sub-path decode only (no block-level SIP) ===");
        int bi = 0;
        while (capR.RemainingBits >= 4 && !capR.Overflowed && bi < 20)
        {
            int bs = capR.Position;
            
            // Read what ReadContentBlockHeader reads
            int bit0 = capR.ReadBit(); // First header bit → *a4 = bOutHasRepLayout
            int bit1 = capR.ReadBit(); // Second header bit → hasRep/actor bit
            sb.AppendLine($"Block {bi,2} @{bs,5}: [{bit0}][{bit1}]");
            // bi and bs need special formatting
            int consumed = capR.Position - bs;
        }

        string outPath = Path.Combine(resDir, "trace_capture_blocks.txt");
        File.WriteAllText(outPath, sb.ToString());
        _output.WriteLine(sb.ToString());
    }

    [Fact]
    public void FullBlockTraceCapture()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] capture = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));
        var sb = new StringBuilder();

        int v3Start = FindV3Start(capture);
        var r = new Ue5BitReader(capture, capture.Length * 8);
        r.Position = v3Start;

        sb.AppendLine($"V3 start @ bit {v3Start}");
        sb.AppendLine();

        int blockIdx = 0;
        while (r.RemainingBits >= 4 && !r.Overflowed && blockIdx < 12)
        {
            int blockStart = r.Position;
            
            // Read 2 header bits (this is what ReadContentBlockHeader does)
            int h0 = r.ReadBit();
            int h1 = r.ReadBit();
            
            sb.AppendLine($"Block {blockIdx,2} [{h0}][{h1}] @{blockStart}");
            // Let me redo this more carefully...
        }

        string outPath = Path.Combine(resDir, "full_block_trace.txt");
        File.WriteAllText(outPath, sb.ToString());
    }

    [Fact]
    public void PreciseBlockDecode()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] capture = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));
        byte[] generated = LoadGenerated();

        var sb = new StringBuilder();
        int capV3Start = FindV3Start(capture);
        int genV3Start = FindV3Start(generated);

        sb.AppendLine("=== CAPTURE BLOCK STRUCTURE ===");
        sb.AppendLine($"V3 start @ bit {capV3Start}");
        DecodeBlocksReport(sb, capture, capV3Start, "capture");

        sb.AppendLine("\n=== GENERATED BLOCK STRUCTURE ===");
        sb.AppendLine($"V3 start @ bit {genV3Start}");
        DecodeBlocksReport(sb, generated, genV3Start, "gen");

        string outPath = Path.Combine(resDir, "precise_block_decode.txt");
        File.WriteAllText(outPath, sb.ToString());
        _output.WriteLine(sb.ToString());
    }

    private void DecodeBlocksReport(StringBuilder sb, byte[] data, int startBit, string label)
    {
        var r = new Ue5BitReader(data, data.Length * 8);
        r.Position = startBit;
        int bi = 0;

        while (r.RemainingBits >= 4 && !r.Overflowed && bi < 20)
        {
            int blockStart = r.Position;
            int h0 = r.ReadBit();
            int h1 = r.ReadBit();

            sb.AppendLine($"  [{h0}][{h1}] @{blockStart}");
            // Format manually
            bi++;
            if (bi > 15) break;
        }

        sb.AppendLine($"  (remaining: {r.RemainingBits}b, overflow: {r.Overflowed})");
    }

    private static int FindV3Start(byte[] data)
    {
        var r = new Ue5BitReader(data, data.Length * 8);
        r.ReadBit();
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++)
        {
            var g = IntrepidNetGuid.Read(ref r);
            if (g.ObjectId == 0) continue;
            int flags = r.ReadUInt8();
            if ((flags & 1) != 0)
            {
                // Recursive export
                var g2 = IntrepidNetGuid.Read(ref r);
                if (g2.ObjectId != 0)
                {
                    int flags2 = r.ReadUInt8();
                    if ((flags2 & 1) != 0)
                    {
                        IntrepidNetGuid.Read(ref r);
                        r.ReadUInt8();
                        IntrepidNetGuid.Read(ref r);
                        r.ReadUInt8();
                    }
                    r.ReadFString();
                    if ((flags2 & 4) != 0) r.ReadUInt32();
                }
                r.ReadFString();
                if ((flags & 4) != 0) r.ReadUInt32();
            }
        }
        IntrepidNetGuid.Read(ref r); // actor
        IntrepidNetGuid.Read(ref r); // archetype
        IntrepidNetGuid.Read(ref r); // level
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint bits = ReadSerializeInt(ref r, 25);
            r.ReadBits((int)bits * 3);
        }
        r.ReadBit(); r.ReadBit(); r.ReadBit(); // rot/scale/vel flags
        return r.Position;
    }

    private static uint ReadSerializeInt(ref Ue5BitReader r, uint maxVal)
    {
        if (maxVal <= 1) return 0;
        uint value = 0;
        uint mask = 1;
        while (value + mask < maxVal && mask != 0)
        {
            if (r.ReadBits(1) != 0)
                value |= mask;
            mask <<= 1;
        }
        return value;
    }

    private static byte[] LoadGenerated()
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
        return PcV3BlockGenerator.Build(pcObj, 60, rnd, profile, block, out _);
    }
}
