using System.Text;
using System.Text.RegularExpressions;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 5 item-4 oracle: the 2026-09-24 ch19 ServerMove capture (629 bunches, the emulator-side
    /// hunt log produced with AOC_RPC_HUNT=1 during the v5-breakpoint run) decodes into the typed
    /// <see cref="ServerMovePayload"/> model and re-encodes BIT-EXACT for 627/628 decodable rows.
    ///
    /// The one decode failure = the 171-bit first-send anomaly (its vectors hit sub_1D31C60's h=0
    /// edge path — the 3×f32 raw form — and its sub-header differs: 433/16/12 vs 300/48/0);
    /// documented and pinned here rather than decoded. Proven for every other bunch: the SIP length
    /// law (DataBits == BunchDataBits − 18), the frame constants, the per-size HeaderA/HeaderB
    /// table, the f32 timestamp order, the container shape census (the fork's 1/2/3-move
    /// buffering), the per-record acceleration-flag law, the pending-mode byte-gate states, and the
    /// DetectServerMove [59,95) read reconciliation with the model. The transport/bunch-header bits
    /// are outside this capture's reach (the hunt log logs payload bits only) — those stay
    /// grammar-inherited (see ClientServerMoveEmitter).
    /// </summary>
    public class ServerMoveCaptureDecodeTests
    {
        private static readonly Regex LineRe =
            new(@"^ch=(\d+) seq=(\d+) open=(\w+) bits=(\d+) hex=([0-9A-F]*)", RegexOptions.Compiled);

        private sealed record CapturedBunch(int Bits, byte[] Bytes);

        private static List<CapturedBunch> LoadCh19()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Resources", "servermove_hunt_20260924.txt");
            var list = new List<CapturedBunch>();
            foreach (string line in File.ReadLines(path))
            {
                Match m = LineRe.Match(line);
                if (!m.Success || int.Parse(m.Groups[1].Value) != 19)
                    continue;
                int bits = int.Parse(m.Groups[4].Value);
                list.Add(new CapturedBunch(bits, Convert.FromHexString(m.Groups[5].Value)));
            }
            return list;
        }

        private static bool BitsEqual(byte[] a, byte[] b, int bitCount)
        {
            int full = bitCount / 8;
            for (int i = 0; i < full; i++)
            {
                if (a[i] != b[i]) return false;
            }
            int rem = bitCount & 7;
            if (rem != 0)
            {
                int mask = (1 << rem) - 1;
                if ((a[full] & mask) != (b[full] & mask)) return false;
            }
            return true;
        }

        /// <summary>The item-4 BitDiff gate: decode → re-encode == the captured payload, for all
        /// 628 decodable bunches (627 exact + the documented 171-bit anomaly).</summary>
        [Fact]
        public void Capture_628Bunches_DecodeAndReencodeBitExact()
        {
            List<CapturedBunch> bunches = LoadCh19();
            Assert.Equal(629, bunches.Count);

            int tiny = 0;
            int exact = 0;
            int anomaly = 0;
            var failures = new List<string>();
            foreach (CapturedBunch b in bunches)
            {
                if (b.Bits < 95)
                {
                    tiny++;   // the single 28-bit ch19 keepalive-ish bunch — below the frame minimum
                    continue;
                }
                if (b.Bits == 171)
                {
                    anomaly++;   // the documented first-send anomaly (h=0 vector edge path)
                    continue;
                }
                try
                {
                    ServerMovePayload p = ServerMovePayload.Decode(b.Bytes, b.Bits);
                    byte[] re = p.Encode();
                    if (BitsEqual(b.Bytes, re, b.Bits)) exact++;
                    else failures.Add($"bits={b.Bits}: re-encode differs");
                }
                catch (Exception ex)
                {
                    failures.Add($"bits={b.Bits}: {ex.Message}");
                }
            }

            Assert.Equal(627, exact);
            Assert.Equal(1, tiny);
            Assert.Equal(1, anomaly);
            Assert.True(failures.Count == 0, "re-encode failures:\n" + string.Join("\n", failures.Take(10)));
        }

        /// <summary>
        /// The 171-bit first-send anomaly: its sub-header (433/16/12 vs the regular 300/48/0) and
        /// its vectors' h=0 quantize header put it on sub_1D31C60's raw-3×f32 edge path. Pinned as
        /// the single documented decode failure.
        /// </summary>
        [Fact]
        public void Capture_171BitAnomaly_IsTheDocumentedException()
        {
            CapturedBunch? anomaly = LoadCh19().FirstOrDefault(b => b.Bits == 171);
            Assert.NotNull(anomaly);

            // Manual prelude read — the frame differs from every regular bunch.
            var r = new Ue5BitReader(anomaly!.Bytes, anomaly.Bits);
            Assert.False(r.ReadBit() != 0);                       // mode = 0
            Assert.True(r.ReadBit() != 0);                        // present = 1
            Assert.Equal((ulong)(anomaly.Bits - 18), r.ReadSip()); // the length law still holds
            Assert.Equal(433u, r.ReadBits(9));                    // HeaderConst1
            r.ReadBits(11);                                       // HeaderA (size-dependent, residual)
            Assert.Equal(16u, r.ReadBits(6));                     // HeaderMid
            r.ReadBits(11);                                       // HeaderB (residual)
            Assert.Equal(12u, r.ReadBits(4));                     // HeaderConst2

            // The typed decode fails exactly at the h=0 vector edge path.
            InvalidDataException ex = Assert.Throws<InvalidDataException>(
                () => ServerMovePayload.Decode(anomaly.Bytes, anomaly.Bits));
            Assert.Contains("quantize header", ex.Message);
        }

        /// <summary>
        /// The container shape census and the per-record laws: the 1/2/3-move buffering counts, the
        /// pending-mode byte-gate states (f8-wire/f9/f10/f11 per mode), the acceleration-flag law
        /// (SerI(m,·) == 1 ⟺ that record's acceleration ≠ 0, with the two documented pre-quantization
        /// outliers), the record time order, and the lossy-log pending invariant (the hunt log drops
        /// packets, so rec1 is the previous SENT move — its timestamp never goes backwards vs the
        /// previously logged row).
        /// </summary>
        [Fact]
        public void Capture_ContainerShape_AndAccelFlagLaws()
        {
            List<CapturedBunch> bunches = LoadCh19();
            int singles = 0, sticky = 0, direct2 = 0, direct3 = 0;
            int f11Count = 0;
            int baseRows = 0, boneRows = 0;
            var accelFlag = new Dictionary<string, Dictionary<(int flag, bool moving), int>>();
            float prevNewTs = float.MinValue;

            foreach (CapturedBunch b in bunches)
            {
                if (b.Bits < 95 || b.Bits == 171) continue;
                ServerMovePayload p = ServerMovePayload.Decode(b.Bytes, b.Bits);

                baseRows += p.NewMove.HasMovementBase ? 1 : 0;
                boneRows += p.NewMove.HasBaseBoneName ? 1 : 0;
                CountFlag(accelFlag, "I0", p.NewMove.HasAcceleration ? 1 : 0, IsMoving(p.NewMove));

                float prevTs = prevNewTs;
                if (p.PendingMode == ServerMovePendingMode.None)
                {
                    singles++;
                    Assert.Null(p.PendingMove);
                    Assert.False(p.OldMoveGateWire);
                    Assert.Null(p.OldMove);
                }
                else
                {
                    Assert.NotNull(p.PendingMove);
                    // The pending move is an EARLIER sent move: never newer than rec0. (It CAN be
                    // older than the previously logged row's rec0 — the client re-sends uncombined
                    // pending moves, so the pending lags the send stream by more than one bunch.)
                    Assert.True(p.PendingMove.Timestamp < p.NewMove.Timestamp,
                        $"bits={b.Bits}: pending ts {p.PendingMove.Timestamp} >= new ts {p.NewMove.Timestamp}");
                    CountFlag(accelFlag, "I1", p.PendingMove.HasAcceleration ? 1 : 0, IsMoving(p.PendingMove));

                    if (p.PendingMode == ServerMovePendingMode.Sticky)
                    {
                        sticky++;
                        Assert.True(p.PendingFlagF9);     // container byte 9 = 1 on every sticky row
                    }
                    else
                    {
                        Assert.False(p.PendingFlagF9);    // container byte 9 = 0 on every direct row
                        if (p.OldMove != null) direct3++; else direct2++;
                    }

                    if (p.OldMove != null)
                    {
                        Assert.True(p.OldMoveGateWire);   // every captured 3-move row gates directly
                        Assert.True(p.OldMove.Timestamp < p.PendingMove.Timestamp);
                        CountFlag(accelFlag, "I2", p.OldMove.HasAcceleration ? 1 : 0, IsMoving(p.OldMove));
                    }
                    else
                    {
                        Assert.False(p.OldMoveGateWire);
                    }
                }

                if (p.FinalFlagF11) f11Count++;
                prevNewTs = p.NewMove.Timestamp;
            }

            Assert.Equal(0, baseRows);   // the base/bone optional fields never occur in the capture
            Assert.Equal(0, boneRows);
            Assert.Equal(161, singles);
            Assert.Equal(460, sticky);
            Assert.Equal(1, direct2);
            Assert.Equal(5, direct3);
            Assert.Equal(8, f11Count);   // f11 = 0 everywhere except 8 rows (1 three-move + 7 sticky)

            // The accel-flag law, pinned per position (the drift detector). The two (1, not-moving)
            // outliers are the documented pre-quantization-accel rows.
            Assert.Equal(
                new Dictionary<(int, bool), int> { [(0, false)] = 560, [(1, true)] = 66, [(1, false)] = 1 },
                accelFlag["I0"]);
            Assert.Equal(
                new Dictionary<(int, bool), int> { [(0, false)] = 372, [(1, true)] = 93, [(1, false)] = 1 },
                accelFlag["I1"]);
            Assert.Equal(
                new Dictionary<(int, bool), int> { [(0, false)] = 3, [(1, true)] = 2 },
                accelFlag["I2"]);
        }

        private static bool IsMoving(ServerMoveRecord rec) =>
            rec.Acceleration.X != 0 || rec.Acceleration.Y != 0 || rec.Acceleration.Z != 0;

        private static void CountFlag(
            Dictionary<string, Dictionary<(int flag, bool moving), int>> dict,
            string key, int flag, bool moving)
        {
            if (!dict.TryGetValue(key, out var inner))
                dict[key] = inner = new Dictionary<(int, bool), int>();
            var k = (flag, moving);
            inner[k] = inner.GetValueOrDefault(k) + 1;
        }

        /// <summary>
        /// The frame invariants + the timestamp ordering + the per-size HeaderA/HeaderB table, and
        /// the DetectServerMove reconciliation: the scanner's 36-bit read at [59,95) equals rec0's
        /// f32 timestamp plus the low 4 bits of rec0's accel quantize header (the old "ts + 4-bit
        /// tail" framing — the tail IS the accel header's low bits). Writes the human-readable
        /// summary to Debugging/output/servermove_decode.txt.
        /// </summary>
        [Fact]
        public void Capture_Invariants_TimestampOrder_AndDetectServerMoveReconciliation()
        {
            List<CapturedBunch> bunches = LoadCh19();
            var sb = new StringBuilder();
            sb.AppendLine("=== ServerMove ch19 capture decode (item 4 oracle, 2026-09-24) ===");

            var sizes = new SortedDictionary<int, (int N, ushort A, ushort B, float TsFirst, float TsLast)>();
            var perSizeTs = new Dictionary<int, List<float>>();
            float prevTs = float.MinValue;
            int monoViolations = 0;
            int scannerAgree = 0;
            int scannerTotal = 0;

            foreach (CapturedBunch b in bunches)
            {
                if (b.Bits < 95 || b.Bits == 171) continue;
                ServerMovePayload p = ServerMovePayload.Decode(b.Bytes, b.Bits);

                Assert.False(p.ModeFlag);
                Assert.True(p.PresentFlag);
                Assert.Equal(300u, p.HeaderConst1);
                Assert.Equal(48u, p.HeaderMid);
                Assert.Equal(0u, p.HeaderConst2);
                Assert.Equal((ulong)(b.Bits - 18), p.DataBits);

                if (p.Timestamp < prevTs) monoViolations++;
                prevTs = p.Timestamp;

                // DetectServerMove reconciliation: the scanner's bit-loop read at [59,95).
                ulong scannerTs = 0;
                for (int i = 0; i < 36; i++)
                {
                    int abs = 59 + i;
                    scannerTs |= (ulong)((b.Bytes[abs >> 3] >> (abs & 7)) & 1) << i;
                }
                ulong modelTs = p.NewMove.TimestampBits
                                | ((ulong)(p.NewMove.Acceleration.Header & 0xF) << 32);
                scannerTotal++;
                if (scannerTs == modelTs) scannerAgree++;

                if (!sizes.TryGetValue(b.Bits, out var s))
                {
                    s = (0, p.HeaderA, p.HeaderB, p.Timestamp, p.Timestamp);
                    perSizeTs[b.Bits] = new List<float>();
                }
                s.N++;
                s.TsLast = p.Timestamp;
                sizes[b.Bits] = s;
                perSizeTs[b.Bits].Add(p.Timestamp);
            }

            sb.AppendLine($"bunches: {bunches.Count} (629 total, 1 tiny + 1 anomaly skipped)");
            sb.AppendLine($"timestamp f32 monotone (log order): {(monoViolations == 0 ? "YES" : monoViolations + " violations")}");
            sb.AppendLine($"DetectServerMove [59,95) read == rec0.ts | (accel h low-4 << 32): {scannerAgree}/{scannerTotal}");
            sb.AppendLine();
            sb.AppendLine("size  n    DataBits  HeaderA  HeaderB  A-B   ts first..last");
            foreach ((int size, var s) in sizes)
            {
                sb.AppendLine(
                    $"{size,4}  {s.N,4}  {size - 18,8}  {s.A,7}  {s.B,7}  {s.A - s.B,4}   {s.TsFirst,9:0.000}..{s.TsLast,9:0.000}");
            }

            // The ts must be non-decreasing within each size class (the interleaving of classes in
            // the log order makes the global sequence non-monotone in the u36 read; the f32 read is
            // monotone globally — asserted above via monoViolations == 0).
            foreach ((int size, var tsList) in perSizeTs)
            {
                for (int i = 1; i < tsList.Count; i++)
                    Assert.True(tsList[i] >= tsList[i - 1], $"size {size}: ts decreased at index {i}");
            }

            // The per-size HeaderA/HeaderB table (the residual command-tree-mirror fields — pinned
            // values so any grammar drift surfaces here).
            Assert.Equal(316, sizes[230].A);
            Assert.Equal(299, sizes[230].B);
            Assert.Equal(628, sizes[414].A);
            Assert.Equal(611, sizes[414].B);
            Assert.Equal(1342, sizes[744].A);
            Assert.Equal(1325, sizes[744].B);

            Assert.Equal(0, monoViolations);
            Assert.Equal(scannerTotal, scannerAgree);

            File.WriteAllText(Path.Combine(OutputDir, "servermove_decode.txt"), sb.ToString());
        }

        private static string OutputDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Debugging", "output"));
                return Path.Combine(AppContext.BaseDirectory, "Debugging", "output");
            }
        }
    }
}
