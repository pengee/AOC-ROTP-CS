using System;
using System.IO;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;

class EmitGen
{
    static void Main()
    {
        ulong pcObjId = 10341528;
        uint pcServerId = 60;
        uint pcRandomizer = 1860730596;
        var profile = new SpawnProfile
        {
            PcChannel = 3,
            PcChSequence = 954,
            ServerId = 60,
            SpawnX = -77766.45,
            SpawnY = 61657.87,
            SpawnZ = 1595.20,
            LocationMaxBits = 21
        };
        var block = new PlayerNetGuidBlock
        {
            PlayerController = pcObjId,
            PlayerState = pcObjId + 1,
            Pawn = pcObjId + 2
        };
        byte[] payload = PcV3BlockGenerator.Build(pcObjId, pcServerId, pcRandomizer, profile, block, out int bits);
        File.WriteAllBytes("D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/pc_emit_firstprinciples.bin", payload);
        Console.WriteLine($"Emitted {payload.Length} bytes, {bits} bits");
    }
}
