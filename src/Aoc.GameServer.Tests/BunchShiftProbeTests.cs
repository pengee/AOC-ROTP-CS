using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Shift-finder probe: for every ActorUpdate / ActorReliable bunch with >= 4 bits of content,
    /// test shifts {0,-1,+1,-2,+2} on the bunch's ContentStartBit and report whether the first
    /// 2 bits at that shift make a "well-formed V3 block header" (a valid 2-bit type) AND the
    /// first SIP(numPayloadBits) reads as a value &lt;= remaining-bunch-bits. This identifies
    /// which bunches have a framing drift and which shift recovers them.
    ///
    /// Output: per-bunch table of (channel, chSeq, bits, shift_used, first_2_bits_pattern,
    /// first_sip_value, sip_valid). Aggregated to count recoverable vs unrecoverable.
    /// </summary>
    public sealed class BunchShiftProbeTests
    {
        private readonly ITestOutputHelper _output;
        public BunchShiftProbeTests(ITestOutputHelper output) => _output = output;

        // Shifts to test, in priority order (shift 0 first, then ±1, ±2)
        private static readonly int[] Shifts = { 0, -1, 1, -2, 2 };

        private static int ReadBit(byte[] data, int pos)
        {
            if (pos < 0 || pos >= data.Length * 8) return -1;
            return (data[pos >> 3] >> (pos & 7)) & 1;
        }

        private static ulong? ReadSipAt(byte[] data, int pos)
        {
            // LSB-continuation SIP: each byte = (value[7:1] << shift) | 0x01 (more) | 0x00 (last)
            // Mirrors Ue5BitReader.ReadSip (LSB-first packed uint, continuation bit is the LSB).
            ulong value = 0;
            int shift = 0;
            for (int i = 0; i < 10; i++)
            {
                int bytePos = (pos + i * 8) >> 3;
                int bitPos = (pos + i * 8) & 7;
                if (bytePos >= data.Length) return null;
                // Read 8 bits LSB-first (bitPos within the byte, then bytePos)
                int b0 = (data[bytePos] >> bitPos) & 1;
                int b1 = (data[bytePos] >> ((bitPos + 1) & 7)) & 1;
                int b2 = (data[bytePos] >> ((bitPos + 2) & 7)) & 1;
                int b3 = (data[bytePos] >> ((bitPos + 3) & 7)) & 1;
                int b4 = (data[bytePos] >> ((bitPos + 4) & 7)) & 1;
                int b5 = (data[bytePos] >> ((bitPos + 5) & 7)) & 1;
                int b6 = (data[bytePos] >> ((bitPos + 6) & 7)) & 1;
                int b7 = (data[bytePos] >> ((bitPos + 7) & 7)) & 1;
                if (bitPos > 0 && bytePos + 1 < data.Length)
                {
                    // straddling byte: re-read using the combined byte pattern
                    int combined = data[bytePos] | (data[bytePos + 1] << 8);
                    b0 = (combined >> bitPos) & 1;
                    b1 = (combined >> (bitPos + 1)) & 1;
                    b2 = (combined >> (bitPos + 2)) & 1;
                    b3 = (combined >> (bitPos + 3)) & 1;
                    b4 = (combined >> (bitPos + 4)) & 1;
                    b5 = (combined >> (bitPos + 5)) & 1;
                    b6 = (combined >> (bitPos + 6)) & 1;
                    b7 = (combined >> (bitPos + 7)) & 1;
                }
                int byteValue = b0 | (b1 << 1) | (b2 << 2) | (b3 << 3) | (b4 << 4) | (b5 << 5) | (b6 << 6) | (b7 << 7);
                value |= (ulong)(byteValue >> 1) << shift;
                if ((byteValue & 1) == 0) return value; // last byte (continuation=0)
                shift += 7;
            }
            return value; // ran out
        }

        // SUPERSEDED 2026-09-13 (P1.4q-3): the "per-bunch shift" this probe hunted was
        // root-caused to the outer header's unconditional HasServerFrame bit (ParseOuterHeader
        // now gates it on HasPacketInfo) — the shift question is answered at the model level.
        // The sweep itself became pathological under the corrected parse (it enumerates every
        // ActorUpdate bunch × 8 shifts × a full block probe each, O(bunches × shifts × blocks);
        // measured at 2.2GB working set and 10+ minutes in the full suite) and walked via the
        // retired BunchFramingWalker. Re-enable only with a bounded-sample design.
        [Fact(Skip = "SUPERSEDED 2026-09-13 by the outer-header hsf-gate fix (see PLAN - Grammar Completion.md Change Log); pathological under the corrected parse")]
        public void Probe_PerBunchShift_ForActorUpdateBunches()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            if (!File.Exists(fx)) { _output.WriteLine("fixture missing"); return; }
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            byte[] file = File.ReadAllBytes(fx);

            // Per-bunch records
            // Key: "shift0_first2bits | shift_used" → count
            int total = 0;
            // Counts: at shift 0, what is the first-2-bits distribution?
            var first2ByShift = new Dictionary<int, Dictionary<string, int>>();
            foreach (int s in Shifts) first2ByShift[s] = new Dictionary<string, int>();
            // How many bunches have a recoverable shift (valid first-SIP at that shift)?
            int recoverable = 0;
            int unrecoverable = 0;
            int sipFitsAtShift0 = 0;
            int sipFitsAtAnyShift = 0;
            // Best-shift distribution
            var bestShiftCount = new Dictionary<int, int>();
            // Per-channel recoverable rate
            var perChannelTotal = new Dictionary<int, int>();
            var perChannelRecoverable = new Dictionary<int, int>();
            // Sample of unrecoverable bunches for inspection
            var unrecoverableSamples = new List<(int Ch, int ChSeq, int Bits, int PktIdx, int Shift0First2)>();

            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (c.Kind is not (BunchType.ActorUpdate or BunchType.ActorReliable)) continue;
                    if (c.ContentBitCount < 4) continue; // too short to test
                    total++;

                    // Test each shift
                    bool anyShiftSipFits = false;
                    int bestShift = 0;
                    int? bestShiftSip = null;
                    int shift0First2 = -1;

                    foreach (int s in Shifts)
                    {
                        int probeBit = c.ContentStartBit + s;
                        if (probeBit < 0) continue;
                        int b0 = ReadBit(file, probeBit);
                        int b1 = ReadBit(file, probeBit + 1);
                        if (b0 < 0 || b1 < 0) continue;
                        string pattern = $"[{b0}][{b1}]";
                        if (!first2ByShift[s].ContainsKey(pattern)) first2ByShift[s][pattern] = 0;
                        first2ByShift[s][pattern]++;
                        if (s == 0) shift0First2 = b0 * 2 + b1;

                        // Try reading the first SIP (which would be at probeBit + 2 if the
                        // 2 bits are a valid V3 header; or at probeBit + 0 if we treat the
                        // 2 bits as part of a property stream handle).
                        // Heuristic: if pattern == [0][1] or [1][1] (ActorRoot block), SIP
                        // starts at probeBit+2. Otherwise, try probeBit+0 (raw property stream
                        // start).
                        int[] sipOffsets = (b0 == 1 || (b0 == 0 && b1 == 1))
                            ? new[] { probeBit + 2 }   // V3 block header → SIP after
                            : new[] { probeBit + 0 };  // raw property stream
                        int remainingBits = c.ContentBitCount - (sipOffsets[0] - c.ContentStartBit);
                        if (remainingBits < 8) continue;
                        ulong? sip = ReadSipAt(file, sipOffsets[0]);
                        if (sip is null) continue;
                        // Validity: SIP must be <= remaining-bits AND SIP >= 0 (always)
                        if (sip.Value <= (ulong)remainingBits && sip.Value >= 0)
                        {
                            if (s == 0) sipFitsAtShift0++;
                            if (!anyShiftSipFits)
                            {
                                anyShiftSipFits = true;
                                bestShift = s;
                                bestShiftSip = (int)sip.Value;
                            }
                        }
                    }

                    if (anyShiftSipFits)
                    {
                        recoverable++;
                        sipFitsAtAnyShift++;
                        if (!bestShiftCount.ContainsKey(bestShift)) bestShiftCount[bestShift] = 0;
                        bestShiftCount[bestShift]++;
                        if (!perChannelTotal.ContainsKey(c.Channel)) perChannelTotal[c.Channel] = 0;
                        perChannelTotal[c.Channel]++;
                        if (!perChannelRecoverable.ContainsKey(c.Channel)) perChannelRecoverable[c.Channel] = 0;
                        perChannelRecoverable[c.Channel]++;
                    }
                    else
                    {
                        unrecoverable++;
                        if (unrecoverableSamples.Count < 20)
                        {
                            unrecoverableSamples.Add((c.Channel, c.ChSeq, c.ContentBitCount,
                                rpkt.OriginalSeq, shift0First2));
                        }
                    }
                }
            }

            _output.WriteLine($"[ShiftProbe] total bunches tested: {total}");
            _output.WriteLine($"  recoverable (at least one shift produces a valid first-SIP): {recoverable} ({100.0*recoverable/total:F1}%)");
            _output.WriteLine($"  unrecoverable: {unrecoverable} ({100.0*unrecoverable/total:F1}%)");
            _output.WriteLine($"  recoverable at shift 0 specifically: {sipFitsAtShift0} ({100.0*sipFitsAtShift0/total:F1}%)");
            _output.WriteLine($"  best-shift distribution (which shift wins for recoverable bunches):");
            foreach (var s in Shifts)
            {
                int n = bestShiftCount.TryGetValue(s, out var v) ? v : 0;
                _output.WriteLine($"    shift {s:+#;-#;0}: {n} bunches ({100.0*n/recoverable:F1}% of recoverable)");
            }

            _output.WriteLine($"[ShiftProbe] first-2-bits distribution at each shift:");
            foreach (int s in Shifts)
            {
                _output.WriteLine($"  shift {s:+#;-#;0}:");
                foreach (var (p, n) in first2ByShift[s].OrderByDescending(kv => kv.Value))
                    _output.WriteLine($"    {p}: {n}");
            }

            _output.WriteLine($"[ShiftProbe] top 10 channels by ActorUpdate count + recoverable rate:");
            var topCh = perChannelTotal.OrderByDescending(kv => kv.Value).Take(10);
            foreach (var (ch, totalCh) in topCh)
            {
                int rec = perChannelRecoverable.TryGetValue(ch, out var v) ? v : 0;
                _output.WriteLine($"  ch={ch}: total={totalCh} recoverable={rec} ({100.0*rec/totalCh:F1}%)");
            }

            if (unrecoverableSamples.Count > 0)
            {
                _output.WriteLine($"[ShiftProbe] sample of unrecoverable bunches (first 20):");
                foreach (var (ch, cs, bits, pkt, s0) in unrecoverableSamples)
                    _output.WriteLine($"  ch={ch} chSeq={cs} bits={bits} pkt_seq={pkt} shift0_first2=0b{s0:D2}");
            }

            // ── Layer 1: 2-block oracle comparison (2026-09-01) ──
            // Compare the OLD 1-block "SIP ≤ remaining bits" oracle (inlined below) with the
            // NEW 2-block parse oracle (BunchFramingWalker.TryShiftExposed). The new oracle
            // accepts only shifts where the first block reads cleanly AND the bunch either
            // exhausts or the next 2 bits form a valid V3 header.
            _output.WriteLine("--- 1-block (old) vs 2-block (new) oracle comparison ---");
            int oldOracleAccept = 0;
            int newOracleAccept = 0;
            int newOracleFindsBetter = 0;
            int newOracleFindsWorse = 0;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (c.Kind is not (BunchType.ActorUpdate or BunchType.ActorReliable)) continue;
                    if (c.ContentBitCount < 4) continue;

                    // Old oracle: 1-block "SIP ≤ remaining bits" check (inlined).
                    bool oldRecoverable = false;
                    foreach (int s in Shifts)
                    {
                        int probeBit = c.ContentStartBit + s;
                        if (probeBit < 0 || probeBit + 2 > file.Length * 8) continue;
                        int b0 = (file[probeBit >> 3] >> (probeBit & 7)) & 1;
                        int b1 = (file[(probeBit + 1) >> 3] >> ((probeBit + 1) & 7)) & 1;
                        bool isActorRoot = (b0 == 0 && b1 == 1) || (b0 == 1 && b1 == 1);
                        if (!isActorRoot) continue;
                        int remaining = c.ContentBitCount - s - 2;
                        if (remaining < 8) continue;
                        ulong? sipNullable = ReadSipAt(file, probeBit + 2);
                        if (sipNullable.HasValue && sipNullable.Value <= (ulong)remaining)
                        {
                            oldRecoverable = true;
                            break;
                        }
                    }
                    if (oldRecoverable) oldOracleAccept++;

                    // New oracle: 2-block parse (uses BunchFramingWalker.TryShiftExposed).
                    bool newRecoverable = false;
                    foreach (int s in Shifts)
                    {
                        if (BunchFramingWalker.TryShiftExposed(file, c.ContentStartBit, c.ContentBitCount, s))
                        {
                            newRecoverable = true;
                            break;
                        }
                    }
                    if (newRecoverable) newOracleAccept++;
                }
            }
            _output.WriteLine($"  old 1-block oracle: {oldOracleAccept} bunches recoverable");
            _output.WriteLine($"  new 2-block oracle: {newOracleAccept} bunches recoverable");
            if (oldOracleAccept > 0)
                _output.WriteLine($"  delta: {newOracleAccept - oldOracleAccept:+#;-#;0} ({(double)(newOracleAccept - oldOracleAccept) * 100.0 / oldOracleAccept:F1}%)");
            // The new oracle may be stricter (rejects bunches the old oracle accepted) or more
            // permissive (recovers bunches the old oracle rejected). For the 2-block version
            // we expect a tighter acceptance band: more bunches correctly identified as
            // needing a drift shift, fewer false positives.
        }
    }
}