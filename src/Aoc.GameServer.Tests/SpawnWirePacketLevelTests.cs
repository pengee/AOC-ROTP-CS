// Packet-level self-consistency (Step 1 cont.): wrap the PC spawn bunch via BuildGamePacket
// (the EXACT path NativeConnectSequencer uses) and parse it back with GamePacketParser +
// PacketParser.ParseBunchHeader — the same parse the real client performs. Assert the client's
// overflow guard (BunchDataBits <= packetEffectiveBits - bunchDataStartBit) holds. This catches a
// prefix misalignment (custom field / PacketInfo / history) the raw-bunch test could not.

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Xunit.Abstractions;
using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class SpawnWirePacketLevelTests
{
    private readonly ITestOutputHelper _output;
    public SpawnWirePacketLevelTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    private static ClientSession MakeSession()
    {
        return new ClientSession
        {
            MagicHeader = GamePacketConstants.MagicHeader,
            SessionId = 1,
            ClientId = 2,
            OutSeq = 1,
            InAckSeq = 0,
            CustomFieldCaptured = true,
            CustomField = [0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF],
        };
    }

    private static byte[] BuildPc(bool capturedInputs, byte[] tail, int tailBits)
    {
        ulong pcObj = capturedInputs ? 10341530UL : 16777216UL;
        uint srv = 60;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = srv, CharacterName = "StevenSharif" };
        return SpawnEmitters.BuildPcSpawn(pcObj, srv, rnd, profile, tail, tailBits);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PcSpawn_PacketWrapped_PassesClientOverflowGuard(bool capturedInputs)
    {
        byte[] tail = LoadFixture("captured_pc_tail_bytes.bin");
        byte[] pc = BuildPc(capturedInputs, tail, tail.Length * 8);
        ClientSession session = MakeSession();

        byte[] packet = new GamePacketBuilder().BuildGamePacket(session, pc);

        Assert.True(GamePacketParser.TryParse(packet, out GamePacketParser p, GamePacketConstants.ScCustomFieldBits),
            "packet failed to parse");
        Assert.False(p.IsHandshake);

        var reader = p.CreateBunchReader();
        ParsedBunch? b = PacketParser.ParseBunchHeader(ref reader, p.EffectiveBits);
        Assert.NotNull(b);

        int availableForPayload = p.EffectiveBits - b.DataStartBit;
        int over = availableForPayload - (int)b.BunchDataBits;

        _output.WriteLine($"[capturedInputs={capturedInputs}] ch={b.Channel} open={b.IsOpen} pme={b.HasPackageMapExports} " +
                          $"seq={b.CheckSequence} bdb={b.BunchDataBits} dataStart={b.DataStartBit} effectiveBits={p.EffectiveBits} " +
                          $"available={availableForPayload} over={over}");

        Assert.True(b.BunchDataBits <= (uint)availableForPayload,
            $"[capturedInputs={capturedInputs}] BUNCH HEADER OVERFLOW: bdb={b.BunchDataBits} > available={availableForPayload} " +
            $"(effectiveBits={p.EffectiveBits} dataStart={b.DataStartBit}). Prefix misalignment?");

        Assert.True(over is >= 0 and <= 7,
            $"[capturedInputs={capturedInputs}] trailing overhang {over} bits (expected 0..7).");

        Assert.Equal(3u, b.Channel);
        Assert.True(b.IsOpen);
        Assert.True(b.HasPackageMapExports);
    }
}
