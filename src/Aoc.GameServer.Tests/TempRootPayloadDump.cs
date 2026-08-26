// TEMPORARY probe — grammar discrimination for the PC actor-open root payload.
// Runs every IDA-pinned candidate grammar over (a) the genuine ch3 root payload
// (519 bits) and (b) PossessionBunch._capturedTailBytes (848 bits, GUID anchors
// at bits 126/576), scoring parses by clean termination + known-value windows.
// Delete after analysis.
using System;
using System.IO;
using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TempRootPayloadDump
    {
        private readonly ITestOutputHelper _o;
        public TempRootPayloadDump(ITestOutputHelper o) => _o = o;

        // ── minimal bit reader mirroring Ue5BitReader semantics (LSB-first) ──
        private sealed class BR
        {
            public readonly byte[] Data; public int Pos; public readonly int Bits;
            public bool Over;
            public BR(byte[] d, int bits) { Data = d; Bits = bits; }
            public int ReadBit()
            {
                if (Pos >= Bits || (Pos >> 3) >= Data.Length) { Over = true; Pos = Bits; return 0; }
                int b = (Data[Pos >> 3] >> (Pos & 7)) & 1; Pos++; return b;
            }
            public ulong ReadBits(int n)
            {
                ulong v = 0; for (int i = 0; i < n; i++) v |= (ulong)(ulong)ReadBit() << i; return v;
            }
            // LSB-continuation SIP ((v&0x7F)<<1 | cont), 8-bit groups
            public ulong? ReadSip()
            {
                ulong val = 0; int shift = 0;
                for (int i = 0; i < 10; i++)
                {
                    byte bv = (byte)ReadBits(8);
                    if (Over) return null;
                    val |= ((ulong)(bv >> 1) & 0x7F) << shift;
                    if ((bv & 1) == 0) return val;
                    shift += 7;
                }
                return null;
            }
            // fixed-width LSB-first
            public ulong ReadFixed(int w) => w <= 0 ? 0 : ReadBits(w);
        }

        private static string BitsAround(BR r, int center, int radius)
        {
            var sb = new StringBuilder();
            int s = Math.Max(0, center - radius), e = Math.Min(r.Bits, center + radius);
            for (int i = s; i < e; i++)
            {
                int bit = (r.Data[i >> 3] >> (i & 7)) & 1;
                sb.Append(bit);
            }
            return sb.ToString();
        }

        private static byte[] PackBits(string bits)
        {
            var b = new byte[(bits.Length + 7) / 8];
            for (int i = 0; i < bits.Length; i++)
                if (bits[i] == '1') b[i >> 3] |= (byte)(1 << (i & 7));
            return b;
        }

        // ── Grammar A: AOC custom command tree (sub_44E55B0): [discard 1][loop: SIP cmd+1; 0→END; SIP nBits; nBits data] ──
        private static string TryCustomTree(BR r, int tableCountHint)
        {
            var log = new StringBuilder();
            r.ReadBit(); // discarded bit
            int cmds = 0;
            while (true)
            {
                int startPos = r.Pos;
                var c = r.ReadSip();
                if (c == null) { log.Append($" @{startPos}:SIP-oof"); return $"BLOWUP {log}"; }
                if (c == 0) return $"CLEAN-END after {cmds} cmds @ {r.Pos}/{r.Bits} |{log}";
                cmds++;
                int idx = (int)c - 1;
                if (idx >= tableCountHint) { log.Append($" cmd#{cmds}@{startPos}={c}>COUNT"); return $"OOB {log}"; }
                var n = r.ReadSip();
                if (n == null || r.Pos + (int)n.Value > r.Bits) { log.Append($" cmd#{cmds}@{startPos}={idx} nBits={n}"); return $"BLOWUP-nbits {log}"; }
                log.Append($" [{idx}!{n}]");
                r.Pos += (int)n.Value;
                if (cmds > 64) return $"RUNAWAY {log}";
            }
        }

        // ── Grammar B: Mode-A property loop (sub_3F2DC60 flag-set): [SI(h,W); h≥MAX→END; SIP sz; sz bits] ──
        private static string TryModeA(BR r, int W, int MAX)
        {
            var log = new StringBuilder();
            int props = 0;
            while (true)
            {
                int startPos = r.Pos;
                if (r.Pos + W > r.Bits) return $"EXHAUST after {props} props @ {startPos} |{log}";
                ulong h = r.ReadFixed(W);
                if (h >= (ulong)MAX) return $"TERM(h={h}) after {props} props @ end {r.Pos}/{r.Bits} |{log}";
                var sz = r.ReadSip();
                if (sz == null || r.Pos + (int)sz.Value > r.Bits) { log.Append($" p#{props}@{startPos}h={h}sz={sz}"); return $"BLOWUP {log}"; }
                log.Append($" [h{h}:{sz}]");
                r.Pos += (int)sz.Value;
                props++;
                if (props > 128) return $"RUNAWAY {log}";
            }
        }

        // ── Grammar C: pure SIP-pair stream [SIP a][SIP b][b bits]* , a==0 → END ──
        private static string TrySipPairs(BR r)
        {
            var log = new StringBuilder(); int k = 0;
            while (true)
            {
                int sp = r.Pos;
                var a = r.ReadSip(); if (a == null) return $"BLOWUP {log}";
                if (a == 0) return $"CLEAN-END after {k} pairs @ {r.Pos}/{r.Bits} |{log}";
                var b = r.ReadSip();
                if (b == null || r.Pos + (int)b.Value > r.Bits) { log.Append($" k{k}@{sp}=({a},{b})"); return $"BLOWUP {log}"; }
                log.Append($" [{a}:{b}]");
                r.Pos += (int)b.Value; k++;
                if (k > 128) return $"RUNAWAY {log}";
            }
        }

        // Payload-relative full parser: input = the SIP-length-carved root payload bits ONLY.
        // [discard 1][custom tree: SIP cmd+1 (0→END) / SIP nBits / nBits value]*
        // then Mode-A property loop must exhaust exactly: SI(h,W); h≥MAX→ERROR; SIP sz; sz bits.
        private static void ParsePayload(BR pr, string tag, int wProp, StringBuilder sb)
        {
            int maxProp = (1 << wProp) - 1;
            int start = pr.Pos;
            pr.ReadBit(); // discarded bit
            int cmds = 0;
            while (true)
            {
                int sp = pr.Pos;
                var c = pr.ReadSip();
                if (c == null) { sb.AppendLine($"    [{tag}] tree: SIP-oof @{sp - start}"); return; }
                if (c == 0) { sb.AppendLine($"    [{tag}] tree: END after {cmds} cmds @{sp - start}"); break; }
                var nb = pr.ReadSip();
                if (nb == null || pr.Pos + (int)nb.Value > pr.Bits)
                { sb.AppendLine($"    [{tag}] tree: cmd@{sp - start} idx={(int)c - 1} nBits={nb} OOB"); return; }
                ulong v0 = 0, v1 = 0;
                int take = (int)nb.Value;
                for (int i = 0; i < take && i < 64; i++) v0 |= (ulong)pr.ReadBit() << i;
                for (int i = 64; i < take && i < 128; i++) v1 |= (ulong)pr.ReadBit() << i;
                pr.Pos += Math.Max(0, take - 128);
                sb.AppendLine($"    [{tag}] cmd idx={(int)c - 1} nBits={take} val={v1:X8}{v0:X16}");
                if (++cmds > 48) { sb.AppendLine($"    [{tag}] tree RUNAWAY"); return; }
            }
            int props = 0;
            while (pr.Pos < pr.Bits)
            {
                if (pr.Pos + wProp > pr.Bits) { sb.AppendLine($"    [{tag}] props: partial-handle @{pr.Pos - start} (must exhaust EXACTLY → client would ERROR)"); return; }
                ulong h = pr.ReadFixed(wProp);
                if (h >= (ulong)maxProp) { sb.AppendLine($"    [{tag}] props: h={h}≥MAX → CLIENT ERROR"); return; }
                var sz = pr.ReadSip();
                if (sz == null || pr.Pos + (int)sz.Value > pr.Bits)
                { sb.AppendLine($"    [{tag}] props: h={h} sz={sz} OOB @{pr.Pos - start}"); return; }
                ulong v0 = 0, v1 = 0;
                int take = (int)sz.Value;
                for (int i = 0; i < take && i < 64; i++) v0 |= (ulong)pr.ReadBit() << i;
                for (int i = 64; i < take && i < 128; i++) v1 |= (ulong)pr.ReadBit() << i;
                pr.Pos += Math.Max(0, take - 128);
                sb.AppendLine($"    [{tag}] prop h={h} sz={take} val={v1:X8}{v0:X16}");
                if (++props > 96) { sb.AppendLine($"    [{tag}] props RUNAWAY"); return; }
            }
            sb.AppendLine($"    [{tag}] props: EXACT-EXHAUST ({props} props) ✔✔✔");
        }

        [Fact]
        public void DumpGenuineRootPayloadBits()
        {
            string fixture = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fixture);
            Assert.NotNull(replay);

            var ch3 = new System.Collections.Generic.List<(BunchChunk c, byte[] raw)>();
            foreach (var pkt in replay.Packets)
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                    ch3.Add((chunk, pkt.Raw));

            int openIdx = ch3.FindIndex(x => x.Item1.IsOpen);
            var chain = new System.Collections.Generic.List<(BunchChunk, byte[])>();
            for (int i = openIdx; i < ch3.Count; i++) { chain.Add(ch3[i]); if (ch3[i].Item1.PartialFinal) break; }

            CompletedRegion? reg = null;
            var reasm = new PartialReassembler(r => reg = r, filterNonActorChannels: false);
            foreach (var entry2 in chain) reasm.Feed(entry2.Item1, entry2.Item2);
            reasm.AbandonAll();
            Assert.True(reg.HasValue);

            byte[] content = reg.Value.Content;
            int bits = reg.Value.ContentBits;
            var r = new Ue5BitReader(content, content.Length * 8);
            r.SetBunchEnd(bits);
            SpawnHeaderReader.ReadSerializeNewActor(ref r);
            Assert.Equal(468, r.Position);

            r.Position = 508;
            int bhr = r.ReadBit(); int bica = r.ReadBit();
            Assert.Equal((1, 1), (bhr, bica));
            ulong n = r.ReadSip() ?? 0;
            Assert.Equal(519UL, n);
            int payloadStart = r.Position; // 526

            // pack the 519 payload bits into a standalone buffer
            var pb = new byte[66];
            for (int i = 0; i < 519; i++)
                if (((content[(payloadStart + i) >> 3] >> ((payloadStart + i) & 7)) & 1) != 0)
                    pb[i >> 3] |= (byte)(1 << (i & 7));
            _o.WriteLine($"root payload @ {payloadStart}, 519 bits:");
            _o.WriteLine(Convert.ToHexString(pb));

            // ═══ 1. Genuine payload grammar sweeps ═══
            _o.WriteLine("--- GEN: custom-tree (count hint 256) ---");
            _o.WriteLine(TryCustomTree(new BR(pb, 519), 256));
            for (int w = 5; w <= 10; w++)
            {
                int max = (1 << w) - 1;
                _o.WriteLine($"--- GEN: modeA W={w} MAX={max} ---");
                _o.WriteLine(TryModeA(new BR(pb, 519), w, max));
            }
            _o.WriteLine("--- GEN: sip-pairs ---");
            _o.WriteLine(TrySipPairs(new BR(pb, 519)));

            // ═══ 2. Known-value scan inside genuine payload ═══
            _o.WriteLine("--- GEN: bit string p150..p200 ---");
            var brFull = new BR(pb, 519);
            _o.WriteLine(BitsAround(brFull, 150, 100));

            // ── micro-debug: explicit SIP reads at fixed offsets in the payload ──
            var dbg = new StringBuilder();
            foreach (int off in new[] { 0, 1, 9, 17, 25, 33, 41, 49, 57 })
            {
                var dr = new BR(pb, 519) { Pos = off };
                var v = dr.ReadSip();
                dbg.Append($" SIP@{off}={(v?.ToString() ?? "null")}(end {dr.Pos})");
            }
            _o.WriteLine("GEN micro:" + dbg);
            var bitsStr = new string(Enumerable.Range(0, 80).Select(i => (char)('0' + ((pb[i >> 3] >> (i & 7)) & 1))).ToArray());
            _o.WriteLine("GEN bits p0..79:  " + bitsStr);
            var bitsStr2 = new string(Enumerable.Range(80, 120).Select(i => (char)('0' + ((pb[i >> 3] >> (i & 7)) & 1))).ToArray());
            _o.WriteLine("GEN bits p80..199:" + bitsStr2);

            // trace TryCustomTree positions explicitly
            {
                var tr = new BR(pb, 519);
                tr.ReadBit();
                int guard = 0;
                while (guard++ < 10)
                {
                    int sp = tr.Pos;
                    var c = tr.ReadSip();
                    if (c == null || c == 0) { _o.WriteLine($"TRACE: SIP@{sp}={c} → END"); break; }
                    int sp2 = tr.Pos;
                    var nb2 = tr.ReadSip();
                    _o.WriteLine($"TRACE: cmd SIP@{sp}={c}; nBits SIP@{sp2}={nb2} (next {tr.Pos})");
                    if (nb2 == null) break;
                    tr.Pos += (int)nb2.Value;
                }
            }

            // ═══ 3. Captured tail probes ═══
            var tailField = typeof(Aoc.GameServer.Protocol.Emit.PossessionBunch)
                .GetField("_capturedTailBytes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var tail = (byte[])tailField!.GetValue(null)!;
            int tailBits = tail.Length * 8;
            _o.WriteLine($"--- TAIL: {tail.Length} B / {tailBits} bits; GUID anchors @126 (PS 10341528) and @576 (Pawn 10341532) ---");

            // verify anchors
            foreach (var (off, who) in new[] { (126, "PS"), (576, "PAWN") })
            {
                ulong lo = 0; for (int i = 0; i < 32; i++) lo |= (ulong)((tail[(off + i) >> 3] >> ((off + i) & 7)) & 1) << i;
                ulong hi = 0; for (int i = 0; i < 32; i++) hi |= (ulong)((tail[(off + 32 + i) >> 3] >> ((off + 32 + i) & 7)) & 1) << i;
                ulong srv = 0; for (int i = 0; i < 32; i++) srv |= (ulong)((tail[(off + 64 + i) >> 3] >> ((off + 64 + i) & 7)) & 1) << i;
                _o.WriteLine($"  {who}@{off}: objLo={lo} objHi={hi} srv={srv}");
            }

            _o.WriteLine("--- TAIL: custom-tree sweeps (skip 0..48) ---");
            for (int skip = 0; skip <= 48; skip += 2)
            {
                var tr = new BR(tail, tailBits); tr.Pos = skip;
                string res = TryCustomTree(tr, 256);
                _o.WriteLine($"  skip={skip}: {res}");
                if (res.Contains("CLEAN")) break;
            }

            _o.WriteLine("--- TAIL: modeA sweeps ---");
            for (int skip = 0; skip <= 48; skip += 2)
            for (int w = 6; w <= 9; w++)
            {
                var tr = new BR(tail, tailBits); tr.Pos = skip;
                string res = TryModeA(tr, w, (1 << w) - 1);
                if (res.Contains("CLEAN") || res.Contains("TERM"))
                    _o.WriteLine($"  skip={skip} W={w}: {res}");
            }

            // ═══ 4. Where do GUID-value windows sit relative to plausible command frames? ═══
            // For the tail: assume value fields END where the GUID begins (GUID = value payload).
            // Back-parse: from each anchor, walk BACKWARD assuming [SIP nBits==128] immediately precedes.
            _o.WriteLine("--- TAIL: SIP(128) encodings immediately preceding anchors? ---");
            foreach (var (off, who) in new[] { (126, "PS"), (576, "PAWN") })
            {
                for (int back = 8; back <= 24; back += 8)
                {
                    int sipStart = off - back;
                    var rr = new BR(tail, tailBits); rr.Pos = sipStart;
                    var v = rr.ReadSip();
                    _o.WriteLine($"  {who}: SIP@{sipStart}..{sipStart + back} = {v}");
                }
            }
            // ═══ 5. Payload-relative parse of the carved root payload (W sweep) ═══
            foreach (int w in new[] { 5, 6, 7, 8, 9, 10 })
            {
                var sb = new StringBuilder();
                ParsePayload(new BR(pb, 519), $"gen-W{w}", w, sb);
                _o.WriteLine($"=== GEN root payload parse W={w} ===");
                _o.WriteLine(sb.ToString());
            }

            // ═══ 6. Payload-relative parse of captured tail (W sweep) ═══
            foreach (int w in new[] { 5, 6, 7, 8, 9, 10 })
            {
                var sb = new StringBuilder();
                ParsePayload(new BR(tail, tailBits), $"tail-W{w}", w, sb);
                _o.WriteLine($"=== TAIL parse W={w} ===");
                _o.WriteLine(sb.ToString());
            }
        }
    }
}
