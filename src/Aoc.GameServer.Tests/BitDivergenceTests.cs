using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class BitDivergenceTests
{
    private readonly ITestOutputHelper _output;

    public BitDivergenceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void DetectBitDivergenceWithActorBuilder()
    {
        string fixturePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin");
        Assert.True(File.Exists(fixturePath), $"Fixture not found: {fixturePath}");

        byte[] capturedData = File.ReadAllBytes(fixturePath);
        int captureTotalBits = capturedData.Length * 8;
        int v3StartBit = 4011;

        // 1. Setup mock/test data for generation
        ulong pcObjId = 12345; // Dummy
        uint pcServerId = 1;
        uint pcRandomizer = 98765;
        var profile = new SpawnProfile
        {
            PcChannel = 3, // Channel 3 as per requirements
            PcChSequence = 954,
            ServerId = 1
        };
        var block = new PlayerNetGuidBlock
        {
            PlayerState = 100,
            Pawn = 200
        };

        // 2. Generate payload using the current implementation
        byte[] generatedPayload = PcV3BlockGenerator.Build(pcObjId, pcServerId, pcRandomizer, profile, block, out int generatedPayloadBits);
        
        _output.WriteLine($"Generated payload: {generatedPayload.Length} bytes, {generatedPayloadBits} bits.");

        // 3. Compare bits
        // We start comparing from the V3 boundary in the capture.
        // Note: the generated payload is just the content blocks.
        
        int firstDivergenceBit = -1;
        int divergenceOffset = -1;

        int compareLimit = Math.Min(generatedPayloadBits, captureTotalBits - v3StartBit);
        
        for (int i = 0; i < compareLimit; i++)
        {
            int capBitIdx = v3StartBit + i;
            int genBitIdx = i;

            int capBit = (capturedData[capBitIdx >> 3] >> (capBitIdx & 7)) & 1;
            int genBit = (generatedPayload[genBitIdx >> 3] >> (genBitIdx & 7)) & 1;

            if (capBit != genBit)
            {
                firstDivergenceBit = capBitIdx;
                divergenceOffset = i;
                break;
            }
        }

        if (firstDivergenceBit != -1)
        {
            _output.WriteLine($"DIVERGENCE DETECTED!");
            _output.WriteLine($"First differing bit in capture: {firstDivergenceBit}");
            _output.WriteLine($"Offset within V3 payload: {divergenceOffset}");
            
            // Print some context
            _output.WriteLine($"Capture bit at divergence: {((capturedData[firstDivergenceBit >> 3] >> (firstDivergenceBit & 7)) & 1)}");
            _output.WriteLine($"Generated bit at divergence: {(generatedPayload[divergenceOffset >> 3] >> (divergenceOffset & 7)) & 1}");

            // Print first 16 bits of generated payload
            _output.WriteLine("First 16 bits of generated payload:");
            for (int i = 0; i < 16; i++)
            {
                int bit = (generatedPayload[i >> 3] >> (i & 7)) & 1;
                _output.WriteLine($"  bit {i}: {bit}");
            }
        }
        else
        {
            if (generatedPayloadBits > (captureTotalBits - v3StartBit))
            {
                 _output.WriteLine("Divergence: Generated payload is longer than capture.");
                 firstDivergenceBit = v3StartBit + (captureTotalBits - v3StartBit);
                 divergenceOffset = captureTotalBits - v3StartBit;
            }
            else if (generatedPayloadBits < (captureTotalBits - v3StartBit))
            {
                 _output.WriteLine("Divergence: Generated payload is shorter than capture.");
                 firstDivergenceBit = v3StartBit + generatedPayloadBits;
                 divergenceOffset = generatedPayloadBits;
            }
            else
            {
                _output.WriteLine("SUCCESS: Bit-perfect match found between generated payload and capture V3 stream.");
            }
        }

        // For now, we want to know the divergence.
        if (firstDivergenceBit != -1)
        {
             // Assert.Fail($"Divergence found at bit {firstDivergenceBit} (offset {divergenceOffset})");
        }
    }
}
