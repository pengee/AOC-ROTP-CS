using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// THE M5 pawn-spawn gate (2026-08-15): the emulator's pawn ActorOpen emit (by
/// construction, from PawnSpawnTemplate + PlayerNetGuidBlock minting) must be
/// byte-faithful to the real captured bunch, certified by
/// <see cref="BitDiff.Compare"/> with <c>Passed == true</c> against the GUID-remapped
/// capture. The remap (PawnGuidRemap) patches raw bytes by value — an independent path
/// from the emitter — so the comparison proves the derived structure, not a tautology.
///
/// Cross-validation: ch94 and ch111 (different players, same class structure) reuse the
/// shared template constants with only per-player params decoded from their fixtures —
/// a template that reproduces three different players byte-exactly demonstrates the
/// structure was derived, not copied.
/// </summary>
public class PawnSpawnBitDiffTests
{
    private readonly ITestOutputHelper _output;
    public PawnSpawnBitDiffTests(ITestOutputHelper output) => _output = output;

    private static string OutputDir
    {
        get
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                        return Path.Combine(d.FullName, "Debugging", "output");
            return Path.Combine(Path.GetTempPath(), "pawn-bitdiff");
        }
    }

    internal static PlayerNetGuidBlock EmulatorBlock() => new()
    {
        Base = 0x01000000UL,
        PlayerController = 0x01000000UL,
        Pawn = 0x01000002UL,
        PlayerState = 0x01000004UL,
        AbilityComponent = 0x01000006UL,
        StatsComponent = 0x01000008UL,
        AlignmentComponent = 0x0100000AUL,
        CombatComponent = 0x0100000CUL,
        BaseCharacterInfo = 0x0100000EUL,
        InteractInfo = 0x01000010UL,
    };

    [Fact]
    public void Ch78_RemappedCapture_VsEmit_Passes()
        => RunGate(78, PawnSpawnTemplate.Profile.Ch78);

    [Theory]
    [InlineData(94)]
    [InlineData(111)]
    public void Siblings_RemappedCapture_VsEmit_Passes(int ch)
        => RunGate(ch, PawnSpawnTopologyTests.DecodeProfile(ch));

    private void RunGate(int ch, PawnSpawnTemplate.Profile profile)
    {
        string capturePath = Path.Combine(OutputDir, $"captured_pawn_spawn_reassembled_ch{ch}.bin");
        Assert.True(File.Exists(capturePath), $"fixture missing: {capturePath}");
        byte[] capture = File.ReadAllBytes(capturePath);

        var block = EmulatorBlock();
        uint serverId = 60;
        var map = PawnGuidRemap.BuildCh78Map(capture, block, serverId);
        byte[] remapped = PawnGuidRemap.Remap(capture, map);

        var spawnProfile = new SpawnProfile { ServerId = serverId };
        int payloadBits;
        byte[] emit = PawnV3BlockGenerator.Build(
            block.Pawn, serverId, SpawnEmitters.RndFor(block.Pawn),
            spawnProfile, block, out payloadBits,
            includeExports: false, captureProfile: profile);

        Directory.CreateDirectory(OutputDir);
        string remappedPath = Path.Combine(OutputDir, $"pawn_gate_remapped_ch{ch}.bin");
        string emitPath = Path.Combine(OutputDir, $"pawn_gate_emit_ch{ch}.bin");
        File.WriteAllBytes(remappedPath, remapped);
        File.WriteAllBytes(emitPath, emit);

        var result = BitDiff.Compare(remappedPath, emitPath,
            Path.Combine(OutputDir, $"pawn_gate_bitdiff_ch{ch}.md"),
            startBit: 0, v3StartBit: 807, maxHandle: 31);

        _output.WriteLine($"ch{ch}: capture={capture.Length}B emit={emit.Length}B payloadBits={payloadBits} " +
                          $"FirstDiffBit={result.FirstDiffBit} TotalDiffBits={result.TotalDiffBits} " +
                          $"CapBlocks={result.CaptureBlockCount} EmitBlocks={result.EmitBlockCount} " +
                          $"Passed={result.Passed}");
        Assert.True(result.Passed,
            $"BitDiff gate failed for ch{ch}: FirstDiffBit={result.FirstDiffBit}, " +
            $"TotalDiffBits={result.TotalDiffBits}, report={result.ReportPath}");
    }
}
