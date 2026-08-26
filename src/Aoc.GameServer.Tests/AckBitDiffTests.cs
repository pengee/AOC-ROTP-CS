using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// M4 ACK oracle — first-principles BitDiff gate for the two S&gt;C ACK bunches.
    ///
    /// The "capture" side is an INDEPENDENT reference assembler
    /// (<see cref="AckReferenceAssembler"/>) re-derived from the C++ RE ground truth
    /// (<c>AOC-ROTP/src/net/game_server.h</c>). The "emit" side is the real builder.
    /// Both are built from identical <see cref="ClientSession"/> fixtures so the 162-bit
    /// S&gt;C prefix is byte-identical; BitDiff then compares the full packet and asserts
    /// <c>Passed</c> (zero differing bits over the full payload).
    ///
    /// This proves the C# builders match the C++ RE (best available ground truth — no
    /// runtime capture of an S&gt;C ACK exists in the repo). The live-client no-fail gate
    /// remains a separate, deferred re-test (see STATUS.md / RUNBOOK-live-client.md).
    /// </summary>
    public class AckBitDiffTests
    {
        [Fact]
        public void GoodMove_AckBitDiff_Passed()
        {
            // 36-bit ServerMove timestamp (low 32 + high 4 bits).
            ulong timestamp = 0x123456789ul;

            var emitSession = CreateSession();
            byte[] emit = ClientAckGoodMoveBuilder.Build(emitSession, timestamp);

            var refSession = CreateSession();
            byte[] reference = AckReferenceAssembler.BuildGoodMoveReference(refSession, timestamp);

            string emitPath = Path.Combine(OutputDir, "ack_goodmove_emit.bin");
            string refPath = Path.Combine(OutputDir, "ack_goodmove_reference.bin");
            File.WriteAllBytes(emitPath, emit);
            File.WriteAllBytes(refPath, reference);

            BitDiff.BitDiffResult result = BitDiff.Compare(
                refPath, emitPath,
                Path.Combine(OutputDir, "ack_goodmove_bitdiff.md"),
                startBit: 0, v3StartBit: 4140, maxHandle: 65536);

            Assert.True(result.Passed,
                $"GoodMove ACK BitDiff failed: FirstDiffBit={result.FirstDiffBit}, " +
                $"TotalDiffBits={result.TotalDiffBits}, report={result.ReportPath}");
            Assert.Equal(-1, result.FirstDiffBit);
            Assert.Equal(0, result.TotalDiffBits);
            Assert.Equal(emit.Length, reference.Length);
        }

        [Fact]
        public void Sulv_AckBitDiff_Passed()
        {
            const string packageName = "TestPackage";

            var emitSession = CreateSession();
            byte[] emit = ClientAckUpdateLevelVisibilityBuilder.Build(emitSession, packageName);

            var refSession = CreateSession();
            byte[] reference = AckReferenceAssembler.BuildSulvReference(refSession, packageName);

            string emitPath = Path.Combine(OutputDir, "ack_sulv_emit.bin");
            string refPath = Path.Combine(OutputDir, "ack_sulv_reference.bin");
            File.WriteAllBytes(emitPath, emit);
            File.WriteAllBytes(refPath, reference);

            BitDiff.BitDiffResult result = BitDiff.Compare(
                refPath, emitPath,
                Path.Combine(OutputDir, "ack_sulv_bitdiff.md"),
                startBit: 0, v3StartBit: 4140, maxHandle: 65536);

            Assert.True(result.Passed,
                $"SULV ACK BitDiff failed: FirstDiffBit={result.FirstDiffBit}, " +
                $"TotalDiffBits={result.TotalDiffBits}, report={result.ReportPath}");
            Assert.Equal(-1, result.FirstDiffBit);
            Assert.Equal(0, result.TotalDiffBits);
            Assert.Equal(emit.Length, reference.Length);
        }

        private static string OutputDir
        {
            get
            {
                string? dir = AppContext.BaseDirectory;
                while (dir != null && !Directory.Exists(Path.Combine(dir, "Debugging")))
                {
                    dir = Path.GetDirectoryName(dir);
                }

                string outDir = Path.Combine(dir ?? AppContext.BaseDirectory, "Debugging", "output");
                Directory.CreateDirectory(outDir);
                return outDir;
            }
        }

        private static ClientSession CreateSession()
        {
            return new ClientSession
            {
                MagicHeader = 0x500c7696u,
                SessionId = 0,
                ClientId = 1,
                OutSeq = 200,
                InAckSeq = 199,
                ReliableSeq = 50,
                CustomFieldCaptured = true,
                CustomField = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 },
            };
        }
    }
}
