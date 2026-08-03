using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;

string replayPath = @"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\replay_data.bin";

var replay = ReplayData.TryLoad(replayPath);
if (replay == null || !replay.IsValid)
{
    Console.WriteLine("Failed to load replay");
    return 0;
}
Console.WriteLine($"Loaded {replay.Packets.Count} packets");

var targets = new string[]
{
    "hairless KITTY lol",
    "facts",
    "how goes today?"
};

int counter = 0;
foreach (var rp in replay.Packets)
{
    if (rp.Raw.Length == 0 || rp.BunchBits == 0) continue;
    var parsed = PacketParser.ParsePacket(rp.Raw, PacketDirection.ServerToClient);
    if (parsed == null) continue;

    foreach (var bunch in parsed.Bunches)
    {
        if (bunch.Replay != 3) continue;

        var r = new Ue5BitReader(rp.Raw, rp.Replay.Raw.Length * 8);
        r.Position = bunch.DataStartBit;
        int end = bunch.DataStartBit + (int)bunch.BunchDataBits;
        string? s = ScanForChatString(ref r, end);
        if (s != null)
        {
            replay.Counter++;
            Console.WriteLine($"seq={rp.Replay.OriginalSeq} dataStart={bunch.DataStartBit} bits={bunch.Replay} :: {s}");
        }
    }
}

Returns.