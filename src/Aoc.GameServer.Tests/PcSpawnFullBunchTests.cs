using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class PcSpawnFullBunchTests
{
    private readonly ITestOutputHelper _output;
    public PcSpawnFullBunchTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void FullBunch_RemappedVsEmit_Passes()
    {
        string capturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin");
        Assert.True(File.Exists(capturePath));
        byte[] capture = File.ReadAllBytes(capturePath);

        const ulong emulatorPcObjId = 0x123456789ABCDEF0UL;
        const uint emulatorServerId = 60;

        var map = PcGuidRemap.BuildMap(capture, emulatorPcObjId, emulatorServerId);
        byte[] remapped = PcGuidRemap.Remap(capture, map);

        var profile = new SpawnProfile { ServerId = emulatorServerId };
        int payloadBits;
        byte[] emitPayload = PcV3BlockGenerator.Build(
            emulatorPcObjId, emulatorServerId, SpawnEmitters.RndFor(emulatorPcObjId),
            profile, default!, out payloadBits);

        string remappedPath = Path.Combine(Path.GetTempPath(), "pc_remapped.bin");
        string emitPath = Path.Combine(Path.GetTempPath(), "pc_emit.bin");
        File.WriteAllBytes(remappedPath, remapped);
        File.WriteAllBytes(emitPath, emitPayload);

        var result = BitDiff.Compare(remappedPath, emitPath,
            Path.Combine(Path.GetTempPath(), "pc_bitdiff.md"),
            startBit: 0, v3StartBit: 4126, maxHandle: 31);

        _output.WriteLine($"PC full bunch: capture={capture.Length}B emit={emitPayload.Length}B payloadBits={payloadBits} FirstDiffBit={result.FirstDiffBit} Passed={result.Passed}");
        Assert.True(result.Passed, $"PC full-bunch gate failed: FirstDiffBit={result.FirstDiffBit}, TotalDiffBits={result.TotalDiffBits}");
    }
}
