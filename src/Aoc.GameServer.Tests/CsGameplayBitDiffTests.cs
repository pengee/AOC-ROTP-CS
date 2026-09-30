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
        // ServerMove — round-trip over the TRACE-VERIFIED typed payload grammar (2026-09-24 ch19
        // capture; see ServerMovePayload). The byte-fidelity gate against the real capture
        // lives in ServerMoveCaptureDecodeTests (628-bunch decode + re-encode BitDiff).
        // rec0's f32 timestamp lands at payload bits [59,91) where BunchScanner.DetectServerMove
        // reads it (its 36-bit read = the ts plus the low 4 bits of the accel quantize header).
        // ---------------------------------------------------------------------------
        [Theory]
        [InlineData(0x3F37BE1Cu)]      // ≈ 0.7176 — the capture's first decoded timestamp
        [InlineData(0x41A66666u)]      // ≈ 20.8
        [InlineData(0x42700000u)]      // ≈ 60.0
        [InlineData(0x7F7FFFFFu)]      // f32 max (the raw-bits carry must survive any pattern)
        public void ServerMove_SelfConsistency_TimestampRoundTrip(uint ts)
        {
            var model = new CsServerMoveModel
            {
                Seq = 7001,
                AckedSeq = 14290,
                Channel = 19,
                Payload = new ServerMovePayload
                {
                    HeaderA = 316,
                    NewMove = new ServerMoveRecord
                    {
                        TimestampBits = ts,
                        Acceleration = new ServerMoveVector(0, 0, 0, precisionFlag: true),
                        RotationYaw = 16550,   // ≈ 90.9° — nonzero so rec0 costs its full 19 rotation bits
                        // The capture's standing location (the spawn coords) — w=28, matching the
                        // real single-standing rows so the payload hits the 230-bit minimum.
                        Location = new ServerMoveVector(-77766450, 61657869, 1595205, precisionFlag: true),
                        FlagsByte2 = 0,        // the standing rows carry byte2 present-with-0 (9 bits, not the default)
                    },
                },
            };

            byte[] emit = ClientServerMoveEmitter.Build(model);
            var d = ClientServerMoveReader.Decode(emit);

            // The f32 timestamp round-trips through the typed record at [59,91).
            Assert.Equal(ts, d.Payload.NewMove.TimestampBits);

            // Bunch framing: unreliable / non-control / the variable BDB = the payload length.
            Assert.Equal(ClientServerMoveEmitter.Magic, d.Magic);  // 0x500C7696 transport magic
            Assert.False(d.IsControl);                 // non-control
            Assert.False(d.IsReliable);                // unreliable
            Assert.Equal(19u, d.Channel);
            Assert.Equal(230, d.BunchDataBits);        // the single-standing-move minimum
            Assert.Equal(ServerMovePendingMode.None, d.Payload.PendingMode);

            // DetectServerMove's 36-bit read at [59,95) = the ts plus the low 4 bits of the zero-
            // accel header h = 65 (w=1 | precision) → the tail nibble is 1.
            Assert.Equal(65u, d.Payload.NewMove.Acceleration.Header);
            Assert.Equal(1u, d.Payload.NewMove.Acceleration.Header & 0xF);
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
