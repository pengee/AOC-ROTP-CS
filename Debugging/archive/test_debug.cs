using System;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schemas;
using Aoc.Protocol.Replication;
using Aoc.GameServer.Replay;

class Test
{
    static void Main()
    {
        var profile = new SpawnProfile { ServerId = 1, PcChannel = 1, PcChSequence = 1 };
        var block = new PlayerNetGuidBlock { PlayerController = 100 };
        ulong pcObj = 123;
        uint pcServerId = 1;
        uint pcRandomizer = 1;
        byte[] generated = PcV3BlockGenerator.Build(pcObj, pcServerId, pcRandomizer, profile, block, out int bits);
        int v3Start = SpawnHeaderReader.ContentBlockStart;
        int maxHandle = AoCPlayerControllerSchema.Properties.Count;
        var result = V3PostV3Validator.Validate(generated, v3Start, maxHandle);
        Console.WriteLine($"BlockCount={result.BlockCount}, V3EndBit={result.V3EndBit}, FirstHandle={result.FirstPostV3Handle}, PostBits={result.PostV3BitsConsumed}, HasError={result.HasError}, Overflowed={result.Overflowed}");
    }
}
