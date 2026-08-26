using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// C&gt;S gameplay oracle — first-principles BitDiff gate for the 11 captured
    /// <c>ServerUpdateLevelVisibility</c> (SULV) datagrams.
    ///
    /// The "capture" side is the real raw bytes of each packet (the
    /// <c>Resources/cs_sulv_pktNN_*.bin</c> ground-truth fixtures). The "emit" side is
    /// <see cref="ClientSulvEmitter"/>, which re-encodes the independent semantic model
    /// (<see cref="CsSulvFixtureModels"/>) — no captured bytes are baked into the emitter.
    /// <c>BitDiff</c> compares the full datagram from bit 0 and asserts <c>Passed</c>
    /// (zero differing bits), so a single wrong bit anywhere in the 964B or 130B packet fails.
    ///
    /// See <c>docs/wire/CS_Gameplay_Wire_Format.md</c> for the wire grammar this emitter
    /// implements.
    /// </summary>
    public class CsGameplayBitDiffTests
    {
        [Theory]
        [InlineData("cs_sulv_pkt19_964.bin")]
        [InlineData("cs_sulv_pkt20_130.bin")]
        [InlineData("cs_sulv_pkt21_964.bin")]
        [InlineData("cs_sulv_pkt22_130.bin")]
        [InlineData("cs_sulv_pkt23_964.bin")]
        [InlineData("cs_sulv_pkt24_130.bin")]
        [InlineData("cs_sulv_pkt25_964.bin")]
        [InlineData("cs_sulv_pkt26_130.bin")]
        [InlineData("cs_sulv_pkt27_964.bin")]
        [InlineData("cs_sulv_pkt28_130.bin")]
        [InlineData("cs_sulv_pkt29_964.bin")]
        public void Sulv_FullDatagram_BitDiff_Passed(string file)
        {
            var fixture = CsSulvFixtureModels.All.Single(f => f.File == file);

            // Reconstruct the full 88-char asset path per cell from the constant prefix + id.
            var cells = fixture.Cells
                .Select(c => new CsSulvCell(c.Flag, CsSulvFixtureModels.Prefix + c.Id))
                .ToList();

            var model = new CsSulvModel
            {
                Seq = fixture.Seq,
                CheckSeq = fixture.CheckSeq,
                Cells = cells,
            };
            byte[] emit = ClientSulvEmitter.Build(model);

            string fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", file);
            string emitPath = Path.Combine(OutputDir, "cs_sulv_emit_" + file);
            File.WriteAllBytes(emitPath, emit);

            BitDiff.BitDiffResult result = BitDiff.Compare(
                fixturePath, emitPath,
                Path.Combine(OutputDir, "cs_sulv_bitdiff_" + file + ".md"),
                startBit: 0, v3StartBit: 4140, maxHandle: 65536);

            Assert.True(result.Passed,
                $"SULV {file} BitDiff failed: FirstDiffBit={result.FirstDiffBit}, " +
                $"TotalDiffBits={result.TotalDiffBits}, report={result.ReportPath}");
            Assert.Equal(-1, result.FirstDiffBit);
            Assert.Equal(0, result.TotalDiffBits);
            Assert.Equal(File.ReadAllBytes(fixturePath).Length, emit.Length);
        }

        /// <summary>
        /// Round-trip oracle — the inverse of <see cref="Sulv_FullDatagram_BitDiff_Passed"/>.
        /// <see cref="ClientSulvReader"/> decodes the real captured bytes back into a semantic
        /// model; the decoded transport constants, sequence counters, and per-cell flags + paths
        /// must match the machine-extracted <see cref="CsSulvFixtureModels"/> (independently
        /// generated from the same capture, so this is not tautological). Catches any reader /
        /// writer asymmetry that a pure emit→BitDiff pass would not.
        /// </summary>
        [Theory]
        [InlineData("cs_sulv_pkt19_964.bin")]
        [InlineData("cs_sulv_pkt20_130.bin")]
        [InlineData("cs_sulv_pkt21_964.bin")]
        [InlineData("cs_sulv_pkt22_130.bin")]
        [InlineData("cs_sulv_pkt23_964.bin")]
        [InlineData("cs_sulv_pkt24_130.bin")]
        [InlineData("cs_sulv_pkt25_964.bin")]
        [InlineData("cs_sulv_pkt26_130.bin")]
        [InlineData("cs_sulv_pkt27_964.bin")]
        [InlineData("cs_sulv_pkt28_130.bin")]
        [InlineData("cs_sulv_pkt29_964.bin")]
        public void Sulv_ReaderRoundTrip_MatchesFixture(string file)
        {
            byte[] capture = File.ReadAllBytes(
                Path.Combine(AppContext.BaseDirectory, "Resources", file));
            CsSulvDecoded decoded = ClientSulvReader.Decode(capture);

            // ---- transport constants (pinned across the capture window) ----
            Assert.Equal(ClientSulvEmitter.Magic, decoded.Magic);
            Assert.Equal(0, decoded.SessionId);
            Assert.Equal(7, decoded.ClientId);
            Assert.False(decoded.Handshake);
            Assert.Equal(1, decoded.HistoryCount);
            Assert.Equal(0x003FFFFFFu, decoded.HistoryWord);
            Assert.Equal(0x93E2ABDE6B7ul, decoded.CustomField);
            Assert.False(decoded.HasPktInfo);
            Assert.False(decoded.HasFrameTime);
            Assert.Equal(14290, decoded.AckedSeq);

            // ---- C>S bunch header ----
            Assert.False(decoded.IsControl);
            Assert.True(decoded.IsReliable);
            Assert.Equal(3u, decoded.Channel);
            Assert.False(decoded.HasPkgMapExports);
            Assert.False(decoded.HasMustMapGuids);
            Assert.False(decoded.IsPartial);
            Assert.True(decoded.NameIsHardcoded);
            Assert.Equal(102u, decoded.NameIndex);  // EName[102] = Actor

            // ---- per-packet sequence counters + cells vs the fixture model ----
            var fixture = CsSulvFixtureModels.All.Single(f => f.File == file);
            Assert.Equal(fixture.Seq, decoded.Seq);
            Assert.Equal(fixture.CheckSeq, decoded.CheckSeq);
            Assert.Equal(fixture.Cells.Length, decoded.Cells.Count);
            Assert.Equal(fixture.Cells.Length * ClientSulvEmitter.CellBits, decoded.BunchDataBits);

            for (int i = 0; i < fixture.Cells.Length; i++)
            {
                var expected = fixture.Cells[i];
                var actual = decoded.Cells[i];
                Assert.Equal(expected.Flag, actual.Flag);
                Assert.Equal(CsSulvFixtureModels.Prefix + expected.Id, actual.Path);
            }

            // ---- trailing bits: sentinel '1' + termination '1' + pad = 0x3 over 9 bits ----
            Assert.Equal(9, decoded.TrailingBits);
            Assert.Equal(0x3u, decoded.TrailingValue);
        }

        // ---------------------------------------------------------------------------
        // ServerMove — SELF-CONSISTENCY only (BitDiff DoD DEFERRED: no capture fixture exists).
        // The emitter is heuristic-derived (BunchScanner.DetectServerMove contract); the test
        // proves the 36-bit timestamp round-trips at exactly the payload position the existing
        // ground-truth heuristic reads (byte 7-10 LE + byte 11 low nibble), and that the bunch
        // framing is unreliable / non-control / BDB=230. It does NOT validate byte fidelity —
        // there is no captured ServerMove datagram to diff against.
        // ---------------------------------------------------------------------------
        [Theory]
        [InlineData(0ul)]
        [InlineData(0x0123456789ul)]
        [InlineData(0x0ABCDEF012ul)]
        [InlineData(68719476735ul)]    // max 36-bit value = 2^36 - 1 = 0xFFFFFFF
        public void ServerMove_SelfConsistency_TimestampRoundTrip(ulong ts)
        {
            var model = new CsServerMoveModel
            {
                Seq = 7001,
                AckedSeq = 14290,
                Channel = 3,
                Timestamp = ts,
            };

            byte[] emit = ClientServerMoveEmitter.Build(model);
            var d = ClientServerMoveReader.Decode(emit);

            // The 36-bit timestamp lands exactly where BunchScanner.DetectServerMove reads it.
            Assert.Equal(ts, d.Timestamp);

            // Bunch framing matches the DetectServerMove contract.
            Assert.Equal(ClientServerMoveEmitter.Magic, d.Magic);  // 0x500C7696 transport magic
            Assert.False(d.IsControl);                 // non-control
            Assert.False(d.IsReliable);                // unreliable
            Assert.Equal(3u, d.Channel);
            Assert.Equal(ClientServerMoveEmitter.ServerMoveBunchDataBits, d.BunchDataBits); // 230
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
    }
}
