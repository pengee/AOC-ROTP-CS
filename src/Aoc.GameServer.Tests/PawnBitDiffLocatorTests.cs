using Aoc.GameServer.Wire;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Diagnostic divergence locator: emit the pawn spawn (export-stripped frame, matching
    /// the reassembled capture layout) and run BitDiff against the raw ch78 capture WITHOUT
    /// GUID remapping. The capture carries real-server GUIDs and the emit mints emulator
    /// GUIDs, so a clean PASS is NOT expected here — this run shows WHERE the GUID layer
    /// sits. The actual gate is PawnSpawnBitDiffTests (remapped capture vs emit, Passed=true).
    ///
    /// v3StartBit = 807 (pawn V3 start — 4140 is the PC constant; the old value walked the
    /// wrong region).
    /// </summary>
    public class PawnBitDiffLocatorTests
    {
        private readonly ITestOutputHelper _output;
        public PawnBitDiffLocatorTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void LocatePawnDivergences()
        {
            var block = new PlayerNetGuidBlock
            {
                Base = 0x01000000UL,
                PlayerController = 0x1111_2222_3333_4444UL,
                Pawn = 0x5555_6666_7777_8888UL,
                PlayerState = 0x9999_AABB_CCCD_EEFFUL,
            };
            var profile = new SpawnProfile
            {
                ServerId = 60,
                SpawnX = -770006.0,
                SpawnY = 624568.8,
                SpawnZ = 16211.5,
                LocationMaxBits = 24,
            };

            ulong pawnObjId = block.Pawn;
            uint pawnServerId = profile.ServerId;
            uint pawnRandomizer = SpawnEmitters.RandomHash(pawnObjId);

            int payloadBits;
            byte[] emit = PawnV3BlockGenerator.Build(pawnObjId, pawnServerId, pawnRandomizer,
                profile, block, out payloadBits, includeExports: false);

            string outDir = Path.GetFullPath(@"D:\DEV\AOC\AOC-ROTP-CS\Debugging\output");
            Directory.CreateDirectory(outDir);

            string emitPath = Path.Combine(outDir, "pawn_emit_synthetic.bin");
            File.WriteAllBytes(emitPath, emit);

            string capture = Path.Combine(outDir, "captured_pawn_spawn_reassembled_ch78.bin");
            string report = Path.Combine(outDir, "pawn_bitdiff_report.md");
            string summary = Path.Combine(outDir, "pawn_bitdiff_summary.txt");

            var result = BitDiff.Compare(capture, emitPath, report, startBit: 0, v3StartBit: 807, maxHandle: 31);

            File.WriteAllText(summary,
                $"capture      = {capture} ({new FileInfo(capture).Length} bytes)\n" +
                $"emit         = {emitPath} ({emit.Length} bytes, payloadBits={payloadBits})\n" +
                $"FirstDiffBit = {result.FirstDiffBit}\n" +
                $"TotalDiffBits= {result.TotalDiffBits}\n" +
                $"CapBlocks    = {result.CaptureBlockCount}\n" +
                $"EmitBlocks   = {result.EmitBlockCount}\n" +
                $"CapPostV3Hdl = {result.FirstPostV3HandleCapture}\n" +
                $"EmitPostV3Hdl= {result.FirstPostV3HandleEmit}\n" +
                $"Passed       = {result.Passed}\n" +
                $"report       = {result.ReportPath}\n");

            _output.WriteLine(File.ReadAllText(summary));

            // Diagnostic test: the only expected divergences are the GUID value slots
            // (unremapped real-server GUIDs vs emulator GUIDs) and per-player params.
            Assert.True(File.Exists(report) && File.Exists(summary));
        }
    }
}
