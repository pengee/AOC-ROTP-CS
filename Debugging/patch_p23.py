# -*- coding: utf-8 -*-
# P2.3 layer for ReplayPerPropertyDiff (2026-09-13).
p = 'src/Aoc.GameServer.Tests/ReplayPerPropertyDiff.cs'
t = open(p, encoding='utf-8').read()

t = t.replace("using Aoc.GameServer.Replay;\nusing Aoc.GameServer.Tracing;",
              "using Aoc.GameServer.Replay;\nusing Aoc.GameServer.Tracing;\nusing Aoc.Protocol.Wire;")

old_tail = '''            string outPath = ResolveRepoOutput("client_trace_per_property_diff.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(30)) output.WriteLine(l);
            Assert.True(true);
        }
    }
}'''

new_tail = '''            // P2.3 (v4 capture): handle-joined per-property oracle. The client's FH pairs
            // give, per block: (wire handle, payloadBits, valueStart) - and the handle
            // reads' bit widths bound the client's SerializeInt Max per block. The GT
            // mirror re-decodes each block's payload and compares entry-by-entry.
            lines.Add("");
            lines.Add("-- P2.3 handle-joined oracle (v4 FH events vs GT mirror decode) --");

            var fhWindows = new List<(int Ch, int Ord, List<List<(ulong H, ulong P, ulong Pos, ulong Prop)>> Blocks)>();
            {
                int fhCh = -1;
                var fhRuns = new List<List<(ulong, ulong, ulong, ulong)>>();
                var fhOrd = new Dictionary<int, int>();
                void CloseFh()
                {
                    if (fhCh < 0) return;
                    int o = fhOrd.GetValueOrDefault(fhCh);
                    fhOrd[fhCh] = o + 1;
                    if (fhRuns.Count > 0) fhWindows.Add((fhCh, o, fhRuns));
                }
                ulong? pendH = null;
                foreach (var ev in evList)
                {
                    if (ev.Kind == ClientTraceKind.BunchHeader)
                    {
                        CloseFh();
                        fhCh = ev.Channel.HasValue ? (int)ev.Channel.Value : -1;
                        fhRuns = new List<List<(ulong, ulong, ulong, ulong)>>();
                        pendH = null;
                        continue;
                    }
                    if (ev.Kind == ClientTraceKind.FhHandle && ev.Handle.HasValue)
                    {
                        if (fhRuns.Count == 0 || fhRuns[^1].Count == 0)
                            fhRuns.Add(new List<(ulong, ulong, ulong, ulong)>());
                        pendH = ev.Handle;
                        continue;
                    }
                    if (ev.Kind == ClientTraceKind.FhPayload && ev.NumBits.HasValue && pendH.HasValue)
                    {
                        if (fhRuns.Count == 0) fhRuns.Add(new List<(ulong, ulong, ulong, ulong)>());
                        fhRuns[^1].Add((pendH.Value, ev.NumBits.Value, ev.Pos ?? 0, ev.Prop ?? 0));
                        pendH = null;
                    }
                }
                CloseFh();
            }

            int fhCompared = 0, fhAgree = 0;
            var causeCounts = new Dictionary<string, int>();
            var bunchIndex = corpus.Walks
                .SelectMany(w => w.Bunches.Select(b => (b.PktIdx, b.BunchIdx, b)))
                .Where(x => !x.b.PartialInit && !x.b.PartialFinal)
                .ToDictionary(x => (x.PktIdx, x.BunchIdx), x => x.b);
            var blocksByPacket = corpus.Walks.ToDictionary(w => w.PktIdx, w => w.Blocks);
            var divergeLines = new List<string>();
            foreach (var (ch, ord, runs) in fhWindows)
            {
                if (!gtByWindow.TryGetValue((ch, ord), out var gt)) continue;
                if (!bunchIndex.TryGetValue((gt.Pkt, gt.BunchIdx), out var row)) continue; // merged/fragment windows: named limitation
                ReplayPacket pkt = replay.Packets[gt.Pkt];
                var gtBlocks = blocksByPacket[gt.Pkt].Where(b => b.BunchIdx == gt.BunchIdx).ToList();

                var gtProps = new List<(uint Handle, int PayloadBits, int BlockIdx)>();
                foreach (GtBlockRecord blk in gtBlocks)
                {
                    if (blk.PayloadBits <= 0 || blk.FailReason == GtBlockFailReason.BdbOverflow) continue;
                    int payloadStart = blk.FailBit + blk.ConsumedBits - blk.PayloadBits;
                    byte[] payload = CopyBits(pkt.Raw, payloadStart, blk.PayloadBits);
                    foreach (var (h, pb) in MirrorDecode(payload, blk.PayloadBits))
                        gtProps.Add((h, pb, blk.BlockIdx));
                }

                var clientProps = runs.SelectMany(r => r).ToList();
                int n = Math.Min(clientProps.Count, gtProps.Count);
                string? cause = null; int div = -1;
                if (clientProps.Count != gtProps.Count)
                    cause = "count";
                for (int i = 0; i < n && cause is null; i++)
                {
                    if (clientProps[i].H != gtProps[i].Handle) { cause = "handle"; div = i; }
                    else if (clientProps[i].P != (ulong)gtProps[i].PayloadBits) { cause = "payloadBits"; div = i; }
                }
                fhCompared++;
                if (cause is null && clientProps.Count == gtProps.Count)
                {
                    fhAgree++;
                    causeCounts["agree"] = causeCounts.GetValueOrDefault("agree") + 1;
                }
                else
                {
                    string c = cause ?? "trailing";
                    causeCounts[c] = causeCounts.GetValueOrDefault(c) + 1;
                    var cl = string.Join(",", clientProps.Take(6).Select(pp => "H" + pp.H + "/P" + pp.P + "@" + pp.Pos));
                    var gtl = string.Join(",", gtProps.Take(6).Select(pp => "H" + pp.Handle + "/P" + pp.PayloadBits));
                    divergeLines.Add("  ch" + ch + " ord" + ord + " DIVERGE[" + c + (div >= 0 ? "@" + div : "") + "] client[" + clientProps.Count + "]=" + cl + " gt[" + gtProps.Count + "]=" + gtl);
                }
            }
            lines.Add("fh windows compared: " + fhCompared + ", full agreement: " + fhAgree + " (" + 100 * fhAgree / Math.Max(1, fhCompared) + "%), causes: " + string.Join(", ", causeCounts.OrderBy(kv => kv.Key).Select(kv => kv.Key + "=" + kv.Value)));
            lines.AddRange(divergeLines.Take(30));

            string outPath = ResolveRepoOutput("client_trace_per_property_diff.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(40)) output.WriteLine(l);
            Assert.True(true);
        }

        /// <summary>Copy bitCount bits starting at startBit (LSB-first packed).</summary>
        private static byte[] CopyBits(byte[] raw, int startBit, int bitCount)
        {
            byte[] outBytes = new byte[(bitCount + 7) >> 3];
            for (int i = 0; i < bitCount; i++)
            {
                int src = startBit + i;
                if ((raw[src >> 3] >> (src & 7) & 1) != 0)
                    outBytes[i >> 3] |= (byte)(1 << (i & 7));
            }
            return outBytes;
        }

        /// <summary>
        /// P2.3 GT mirror: decode a block payload with the ReadPropertyChangeHeader
        /// grammar (SerializeInt(handle, Max) then SIP(payloadBits) then value),
        /// recording per-entry (handle, payloadBits). The mirror uses a wide handle
        /// Max and relies on the payload bound; Max-sensitivity is a named limitation
        /// resolved when the schema-routed decode replaces this mirror.
        /// </summary>
        private static List<(uint Handle, int PayloadBits)> MirrorDecode(byte[] payload, int totalBits)
        {
            var result = new List<(uint, int)>();
            var r = new Ue5BitReader(payload, totalBits);
            r.SetBunchEnd(totalBits);
            while (!r.Overflowed && r.RemainingBits >= 1)
            {
                int entryStart = r.Position;
                uint handle = r.ReadSerializeIntFull(0x7FFFFFFF);
                if (r.Overflowed) break;
                ulong? pb = r.ReadSip();
                if (pb is null || r.Overflowed) break;
                int valueStart = r.Position;
                int bits = (int)Math.Min(pb.Value, (ulong)r.RemainingBits);
                r.Position = valueStart + bits;
                if (r.Position <= entryStart) break; // no progress
                result.Add((handle, bits));
            }
            return result;
        }
    }
}'''

assert old_tail in t, "anchor not found"
t = t.replace(old_tail, new_tail, 1)
open(p, 'w', encoding='utf-8').write(t)
print("P2.3 layer added")
