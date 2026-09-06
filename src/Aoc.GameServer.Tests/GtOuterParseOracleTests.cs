using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Stage 0 of the ground-truth reader program: localize the outer-header few-bit bug
    /// by diffing the C# outer-header model field-by-field, packet-by-packet, against the
    /// YLPR fixture's own per-packet metadata (OriginalSeq/OriginalAck/HistCount/
    /// HasPktInfo/HasSrvFrame/FrameTime/Jitter/BunchStartBit — the capture tool's parse
    /// output stored alongside every packet's raw bytes in replay_data.bin).
    ///
    /// Sources of truth (per project constraint — no C++ project source/tooling):
    ///   T0  the captured fixture replay_data.bin (raw bytes + per-field metadata)
    ///   T2  the x64dbg trace anchor: at client PacketId 14289 the client's first bunch
    ///       is channel 3 (see FramingTraceAlignmentTests; the old C# read ch 85 there,
    ///       which is the framing symptom being hunted).
    ///
    /// The model under test is the verbatim extraction <see cref="PacketParser.ParseOuterHeader"/>
    /// (H0); each sweep hypothesis flips exactly one axis (prefix width, packed-word
    /// layout, history count, custom-field width, jitter encoding, frame-time gating).
    ///
    /// Decision rule (Stage 0 gate): a config is a Stage 1 candidate iff, over P1
    /// (packets with BunchBits &gt; 0) non-saturated packets, it achieves &gt;= 99% with
    /// |derivedStart - BunchStartBit| &lt;= 8 AND 100% agreement on the core fields
    /// (seq, ack, hist, pktInfo, srvFrame). Ties break on exact-start count, then
    /// first-bunch sanity, then the pkt-14289 channel-3 anchor. No dominant config
    /// means an explicit escalation verdict (combinatorial sweep or x64dbg outer trace).
    ///
    /// Diagnostic test: writes reports and NEVER hard-fails (repo convention for
    /// oracle probes). Artifacts:
    ///   Debugging/output/gt_outer_parse_oracle.txt      (per-config summary + verdict)
    ///   Debugging/output/gt_outer_parse_per_packet.csv  (per-packet deltas, all configs)
    /// </summary>
    public sealed class GtOuterParseOracleTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        // T2 anchor: client PacketId 14289 = InitialSeq(14265) + 4 (NMT keepalives) +
        // nonKeepaliveIndex 20; the client's first bunch there is channel 3 (x64dbg trace).
        private const int AnchorPacketId = 14289;
        private const int AnchorExpectedChannel = 3;

        private enum JitterMode : byte { SerializeInt1024, Fixed16, Absent, Ungated }
        private enum FrameMode : byte { Gated, Always, Absent }

        private sealed class OuterModelConfig
        {
            public string Name = "";
            // Fixed prefix before the packed 32-bit word: magic(32) + session + client (+ handshake).
            public int PrefixBits = 38;
            // HistWordCount = low nibble + HistPlusOne.
            public int HistPlusOne = 1;
            // Swap the 14-bit ack/seq field positions within the packed word.
            public bool SwapAckSeq;
            public int CustomBits = 48;
            public JitterMode Jitter = JitterMode.SerializeInt1024;
            public FrameMode Frame = FrameMode.Gated;
        }

        private static readonly OuterModelConfig[] Configs =
        [
            new() { Name = "H0-baseline" },                       // current shipped model
            new() { Name = "H1-no-handshake", PrefixBits = 37 },   // 32+2+3, handshake bit absent
            new() { Name = "H2-session4-client8", PrefixBits = 45 }, // 32+4+8+1
            new() { Name = "H3-swap-ack-seq", SwapAckSeq = true },
            new() { Name = "H4-hist-no-plus1", HistPlusOne = 0 },
            new() { Name = "H5-custom32", CustomBits = 32 },
            new() { Name = "H6-custom64", CustomBits = 64 },
            new() { Name = "H7-jitter-fixed16", Jitter = JitterMode.Fixed16 },
            new() { Name = "H8-jitter-absent", Jitter = JitterMode.Absent },
            new() { Name = "H9-jitter-ungated", Jitter = JitterMode.Ungated },
            new() { Name = "H10-frame-always", Frame = FrameMode.Always },
        ];

        private struct OuterProbe
        {
            public bool Ok;
            public int StartBit;
            public ushort Seq;
            public ushort Ack;
            public int Hist;
            public bool PktInfo;
            public uint Jitter;
            public bool SrvFrame;
            public byte FrameTime;
            public bool Overflowed;
        }

        /// <summary>
        /// Parameterized re-implementation of the outer reads under a single hypothesis.
        /// H0 (default config) performs byte-identical reads to
        /// <see cref="PacketParser.ParseOuterHeader"/> — the probe exists so the sweep
        /// can flip one axis at a time without touching production code.
        /// </summary>
        private static OuterProbe Probe(ReadOnlySpan<byte> raw, OuterModelConfig cfg)
        {
            OuterProbe r = new();
            if (raw.Length < 4) { return r; }

            int total = Ue5Primitives.StripTermination(raw);
            if (total < cfg.PrefixBits) { return r; }

            Ue5BitReader reader = new(raw, total) { Position = cfg.PrefixBits };

            // Packed 32-bit header word
            if (reader.RemainingBits < 32) { return r; }
            uint packed = reader.ReadUInt32();
            int hist = (int)(packed & 0xF) + cfg.HistPlusOne;
            if (cfg.SwapAckSeq)
            {
                r.Ack = (ushort)((packed >> 18) & 0x3FFF);
                r.Seq = (ushort)((packed >> 4) & 0x3FFF);
            }
            else
            {
                r.Ack = (ushort)((packed >> 4) & 0x3FFF);
                r.Seq = (ushort)((packed >> 18) & 0x3FFF);
            }

            // History words
            for (int i = 0; i < hist; i++)
            {
                if (reader.RemainingBits < 32) { return r; }
                reader.ReadUInt32();
            }

            // Custom field
            if (reader.RemainingBits < cfg.CustomBits) { return r; }
            reader.ReadBits(cfg.CustomBits);

            // PacketInfo (mirrors the baseline early-return at zero remaining)
            if (reader.RemainingBits <= 0)
            {
                r.Ok = true;
                r.StartBit = reader.Position;
                r.Hist = hist;
                return r;
            }

            r.PktInfo = reader.ReadBit() != 0;
            if ((r.PktInfo || cfg.Jitter == JitterMode.Ungated) && cfg.Jitter != JitterMode.Absent)
            {
                if (cfg.Jitter == JitterMode.Fixed16)
                {
                    r.Jitter = (uint)reader.ReadBits(16); // overflow-tolerant, like the baseline
                }
                else
                {
                    r.Jitter = reader.ReadSerializeInt(1024);
                }
            }

            r.SrvFrame = reader.ReadBit() != 0;
            if (cfg.Frame == FrameMode.Always || (cfg.Frame == FrameMode.Gated && r.SrvFrame))
            {
                // Baseline-faithful: no pre-check — the overflow-tolerant reader returns 0
                // without advancing, which is exactly what the capture tool did on the three
                // keepalive packets (fixture BunchStartBit stays at the pre-byte position).
                r.FrameTime = reader.ReadUInt8();
            }

            r.Ok = true;
            r.StartBit = reader.Position;
            r.Hist = hist;
            r.Overflowed = reader.Overflowed;
            return r;
        }

        private static string ResolveRepoOutput(string fileName)
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        string outDir = Path.Combine(d.FullName, "Debugging", "output");
                        Directory.CreateDirectory(outDir);
                        return Path.Combine(outDir, fileName);
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }

        private sealed class ConfigStats
        {
            public OuterModelConfig Config = new();
            public int Total;
            public int Ok;
            public int SeqMatch, SeqMatchWrapped;
            public int AckMatch, AckMatchWrapped;
            public int HistMatch;
            public int PktInfoMatch, PktInfoApplicable;
            public int SrvFrameMatch, SrvFrameApplicable;
            public int JitterMatchApp, JitterApplicable;
            public int FrameTimeMatchApp, FrameTimeApplicable;
            public int FieldsAllMatch;
            public int StartDelta0, StartDelta2, StartDelta4, StartDelta8, StartDelta16;
            public int StartSamples;
            public int StartMin = int.MaxValue, StartMax = int.MinValue;
            public long StartDeltaSum;
            public int FirstBunchOk;
            public int P1Total, P1NonSat;
            public int P1StartDelta8, P1FieldsAllMatch;
            public int AnchorChannel = -1;
        }

        [Fact]
        public void OuterHeader_ModelVsFixtureMetadata_Sweep()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            int n = replay!.Packets.Count;
            int p1Count = 0, p0Count = 0, satCount = 0;
            for (int i = 0; i < n; i++)
            {
                if (replay.Packets[i].BunchBits > 0) p1Count++;
                else p0Count++;
                if (replay.Packets[i].BunchStartBit == 0xFFFF) satCount++;
            }

            var stats = new List<ConfigStats>();
            foreach (var cfg in Configs) { stats.Add(new ConfigStats { Config = cfg }); }

            var csv = new StringBuilder();
            csv.Append("pktIdx,rawSize,origSeq,origAck,histCount,pktInfo,srvFrame,frameTime,jitter,bunchStartBit,bunchBits,saturated,hasBunches");
            foreach (var cfg in Configs) csv.Append($",{cfg.Name}_startDelta,{cfg.Name}_fieldsOk");
            csv.Append('\n');

            // Anchor lookup: sent-order mapping (clientPacketId = InitialSeq + 4 + nonKeepaliveIndex
            // over BunchBits>0 packets), same as FramingTraceAlignmentTests.
            int anchorIdx = -1;
            int nonKa = 0;
            for (int i = 0; i < n; i++)
            {
                if (replay.Packets[i].BunchBits == 0) { continue; }
                int sentId = (int)replay.InitialSeq + 4 + nonKa;
                if (sentId == AnchorPacketId) { anchorIdx = i; nonKa++; break; }
                nonKa++;
            }

            int fxPktInfo = 0, fxSrvFrame = 0, jitMin = int.MaxValue, jitMax = 0, ftMin = int.MaxValue, ftMax = 0;

            for (int i = 0; i < n; i++)
            {
                ReplayPacket p = replay.Packets[i];
                bool hasBunches = p.BunchBits > 0;
                bool saturated = p.BunchStartBit == 0xFFFF;

                if (p.HasPktInfo != 0)
                {
                    fxPktInfo++;
                    jitMin = Math.Min(jitMin, p.Jitter);
                    jitMax = Math.Max(jitMax, p.Jitter);
                }
                if (p.HasSrvFrame != 0)
                {
                    fxSrvFrame++;
                    ftMin = Math.Min(ftMin, p.FrameTime);
                    ftMax = Math.Max(ftMax, p.FrameTime);
                }

                csv.Append($"{i},{p.Raw.Length},{p.OriginalSeq},{p.OriginalAck},{p.HistCount}," +
                           $"{p.HasPktInfo},{p.HasSrvFrame},{p.FrameTime},{p.Jitter}," +
                           $"{p.BunchStartBit},{p.BunchBits},{(saturated ? 1 : 0)},{(hasBunches ? 1 : 0)}");

                foreach (ConfigStats s in stats)
                {
                    OuterModelConfig cfg = s.Config;
                    OuterProbe r = Probe(p.Raw, cfg);
                    s.Total++;
                    if (!r.Ok)
                    {
                        csv.Append(",parseFail,0");
                        continue;
                    }

                    s.Ok++;
                    bool seqOk = r.Seq == p.OriginalSeq;
                    bool seqOkW = r.Seq == (ushort)(p.OriginalSeq & 0x3FFF);
                    bool ackOk = r.Ack == p.OriginalAck;
                    bool ackOkW = r.Ack == (ushort)(p.OriginalAck & 0x3FFF);
                    bool histOk = r.Hist == p.HistCount;
                    bool pktOk = r.PktInfo == (p.HasPktInfo != 0);
                    bool srvOk = r.SrvFrame == (p.HasSrvFrame != 0);
                    bool jitApp = p.HasPktInfo != 0;
                    bool jitOk = !jitApp || r.Jitter == p.Jitter;
                    bool ftApp = p.HasSrvFrame != 0;
                    bool ftOk = !ftApp || r.FrameTime == p.FrameTime;
                    bool allOk = seqOk && ackOk && histOk && pktOk && srvOk && jitOk && ftOk;

                    int delta = int.MinValue;
                    if (!saturated)
                    {
                        delta = r.StartBit - p.BunchStartBit;
                        s.StartSamples++;
                        if (delta < s.StartMin) s.StartMin = delta;
                        if (delta > s.StartMax) s.StartMax = delta;
                        s.StartDeltaSum += delta;
                        if (delta == 0) s.StartDelta0++;
                        if (Math.Abs(delta) <= 2) s.StartDelta2++;
                        if (Math.Abs(delta) <= 4) s.StartDelta4++;
                        if (Math.Abs(delta) <= 8) s.StartDelta8++;
                        if (Math.Abs(delta) <= 16) s.StartDelta16++;
                    }

                    if (seqOk) s.SeqMatch++;
                    if (seqOkW) s.SeqMatchWrapped++;
                    if (ackOk) s.AckMatch++;
                    if (ackOkW) s.AckMatchWrapped++;
                    if (histOk) s.HistMatch++;
                    if (p.HasPktInfo != 0) s.PktInfoApplicable++;
                    if (pktOk) s.PktInfoMatch++;
                    if (p.HasSrvFrame != 0) s.SrvFrameApplicable++;
                    if (srvOk) s.SrvFrameMatch++;
                    if (jitApp) s.JitterApplicable++;
                    if (jitApp && r.Jitter == p.Jitter) s.JitterMatchApp++;
                    if (ftApp) s.FrameTimeApplicable++;
                    if (ftApp && r.FrameTime == p.FrameTime) s.FrameTimeMatchApp++;
                    if (allOk) s.FieldsAllMatch++;

                    if (hasBunches)
                    {
                        s.P1Total++;
                        if (!saturated)
                        {
                            s.P1NonSat++;
                            if (Math.Abs(delta) <= 8) s.P1StartDelta8++;
                            if (seqOk && ackOk && histOk && pktOk && srvOk) s.P1FieldsAllMatch++;
                        }
                    }

                    // First-bunch sanity at the derived start (client-faithful bunch header parse).
                    if (hasBunches && !saturated)
                    {
                        int total = Ue5Primitives.StripTermination(p.Raw);
                        Ue5BitReader bReader = new(p.Raw, total) { Position = r.StartBit };
                        if (PacketParser.ParseBunchHeader(ref bReader, total) is { } b)
                        {
                            s.FirstBunchOk++;
                            if (i == anchorIdx)
                            {
                                s.AnchorChannel = (int) b.Channel;
                            }
                        }
                    }

                    csv.Append($",{(saturated ? "" : delta.ToString())},{(allOk ? 1 : 0)}");
                }
                csv.Append('\n');
            }

            string txt = ResolveRepoOutput("gt_outer_parse_oracle.txt");
            string csvPath = ResolveRepoOutput("gt_outer_parse_per_packet.csv");
            File.WriteAllText(csvPath, csv.ToString());

            using var report = new StreamWriter(txt);
            report.WriteLine("Stage 0 — Ground-truth outer-header parse oracle");
            report.WriteLine($"fixture: {FixturePath}");
            report.WriteLine($"packets: total={n} P1(BunchBits>0)={p1Count} P0(NMT/keepalive)={p0Count} saturated(BunchStartBit=65535)={satCount}");
            report.WriteLine($"initialSeq={replay.InitialSeq} initialAck={replay.InitialAck} sessionId=0x{replay.SessionId:X2} clientId=0x{replay.ClientId:X2}");
            report.WriteLine($"anchor: client PacketId {AnchorPacketId} -> replay idx {anchorIdx} (expected first-bunch channel {AnchorExpectedChannel}, T2 x64dbg)");
            string jitRange = fxPktInfo > 0 ? $"{jitMin}..{jitMax}" : "-";
            string ftRange = fxSrvFrame > 0 ? $"{ftMin}..{ftMax}" : "-";
            report.WriteLine($"fixture flags: pktInfo=1: {fxPktInfo}/{n} (jitter {jitRange}), srvFrame=1: {fxSrvFrame}/{n} (frameTime {ftRange})");
            report.WriteLine();

            // Per-config table
            report.WriteLine("Per-config field agreement and start-delta (non-saturated packets):");
            report.WriteLine();
            // pktI/srv are full-population agreement (the flag bit compared on every packet —
            // the metric the decision rule uses); jit/ft are agreement on the fixture-flagged
            // subset only, since the fixture encodes those values only when the flag is set.
            // seq/ack/hist/pktI/srv are full-population agreement (every ok packet). seqW/ackW
            // are the 14-bit-wrapped comparison (distinguishes a 14-bit wire field from a wider
            // fixture-stored counter). jit/ft are the strict match among fixture-flagged packets
            // only (the fixture stores those values only when the flag is set).
            report.WriteLine($"{"config",-22} {"ok",-7} {"seq%",8} {"seqW%",8} {"ack%",8} {"ackW%",8} {"hist%",8} {"pktI%",8} {"srv%",8} {"jit(flag)",10} {"ft(flag)",9} {"allF%",8} {"d=0",6} {"|d|<=8",7} {"dmin",6} {"dmax",6} {"dmean",7} {"1stBnch",8}");
            foreach (ConfigStats s in stats)
            {
                int ok = Math.Max(1, s.Ok);
                int ss = Math.Max(1, s.StartSamples);
                string dmin = s.StartSamples > 0 ? s.StartMin.ToString() : "-";
                string dmax = s.StartSamples > 0 ? s.StartMax.ToString() : "-";
                string dmean = s.StartSamples > 0 ? (s.StartDeltaSum / (double)ss).ToString("F2") : "-";
                report.WriteLine($"{s.Config.Name,-22} {s.Ok,7} {Pct(s.SeqMatch, ok),8:F1} {Pct(s.SeqMatchWrapped, ok),8:F1} {Pct(s.AckMatch, ok),8:F1} {Pct(s.AckMatchWrapped, ok),8:F1} {Pct(s.HistMatch, ok),8:F1} {Pct(s.PktInfoMatch, ok),8:F1} {Pct(s.SrvFrameMatch, ok),8:F1} {Pct(s.JitterMatchApp, s.JitterApplicable),10:F1} {Pct(s.FrameTimeMatchApp, s.FrameTimeApplicable),9:F1} {Pct(s.FieldsAllMatch, ok),8:F1} {s.StartDelta0,6} {s.StartDelta8,7} {dmin,6} {dmax,6} {dmean,7} {s.FirstBunchOk,8}");
            }
            report.WriteLine();
            report.WriteLine("P1 (BunchBits>0, non-saturated) — the Stage 1 gate population:");
            foreach (ConfigStats s in stats)
            {
                int denom = Math.Max(1, s.P1NonSat);
                report.WriteLine($"  {s.Config.Name,-22} start|d|<=8: {Pct(s.P1StartDelta8, denom),7:F1}%   coreFields100%: {Pct(s.P1FieldsAllMatch, denom),7:F1}%   (n={s.P1NonSat})");
            }
            report.WriteLine();

            // Decision rule
            var candidates = new List<ConfigStats>();
            foreach (ConfigStats s in stats)
            {
                // 100% core-field agreement over ALL ok packets (flags compared on every
                // packet, not only the fixture-flagged subset); jitter/frame-time are
                // reported but advisory (fixture encodes them only when the flag is set).
                bool ok = s.P1NonSat > 0
                          && (100.0 * s.P1StartDelta8 / s.P1NonSat) >= 99.0
                          && s.P1FieldsAllMatch == s.P1NonSat
                          && s.SeqMatch == s.Ok && s.AckMatch == s.Ok
                          && s.HistMatch == s.Ok && s.PktInfoMatch == s.Ok
                          && s.SrvFrameMatch == s.Ok;
                if (ok) candidates.Add(s);
            }

            report.WriteLine("Decision (Stage 1 gate): >=99% of P1 non-sat within |delta|<=8 AND 100% core-field agreement");
            if (candidates.Count == 1)
            {
                ConfigStats w = candidates[0];
                report.WriteLine($"  WINNER: {w.Config.Name} — proceed to Stage 1 with this outer model.");
            }
            else if (candidates.Count > 1)
            {
                candidates.Sort((a, b) =>
                    b.StartDelta0 - a.StartDelta0
                    != 0 ? b.StartDelta0 - a.StartDelta0
                    : b.FirstBunchOk - a.FirstBunchOk);
                ConfigStats w = candidates[0];
                report.WriteLine($"  TIE among: {string.Join(", ", candidates.Select(c => c.Config.Name))}");
                report.WriteLine($"  WINNER by tiebreak (exact-start, then first-bunch sanity): {w.Config.Name}");
                if (w.AnchorChannel == AnchorExpectedChannel)
                    report.WriteLine($"  anchor pkt-{AnchorPacketId} first-bunch channel = {w.AnchorChannel} (matches T2 expected {AnchorExpectedChannel})");
                else
                    report.WriteLine($"  anchor pkt-{AnchorPacketId} first-bunch channel = {(w.AnchorChannel >= 0 ? w.AnchorChannel.ToString() : "parse-fail")} (T2 expected {AnchorExpectedChannel})");
            }
            else
            {
                report.WriteLine("  NO DOMINANT CONFIG — escalate: combinatorial two-axis sweep (H1/H2 x H4/H5/H6 x H7/H8)");
                report.WriteLine("  or an x64dbg trace of the client's outer parse (FNetConnection/FLatentPacket reads).");
            }
            report.WriteLine();
            report.WriteLine($"per-packet CSV: {csvPath}");
            report.Flush();
            report.Dispose();

            output.WriteLine($"[GtOuter] packets={n} P1={p1Count} P0={p0Count} sat={satCount} anchorIdx={anchorIdx}");
            foreach (ConfigStats s in stats)
            {
                output.WriteLine($"[GtOuter] {s.Config.Name}: ok={s.Ok} seq={Pct(s.SeqMatch, Math.Max(1, s.Ok)):F1}% hist={Pct(s.HistMatch, Math.Max(1, s.Ok)):F1}% " +
                                 $"d0={s.StartDelta0}/{s.StartSamples} |d|<=8={Pct(s.StartDelta8, Math.Max(1, s.StartSamples)):F1}% 1stBunch={s.FirstBunchOk}");
            }
            output.WriteLine($"[GtOuter] report: {txt}");
            output.WriteLine($"[GtOuter] candidates: {(candidates.Count == 0 ? "none (escalate)" : string.Join(", ", candidates.Select(c => c.Config.Name)))}");

            // Diagnostic probe: never hard-fails.
            Assert.True(true);
        }

        private static double Pct(int hit, int denom) => 100.0 * hit / Math.Max(1, denom);
    }
}
