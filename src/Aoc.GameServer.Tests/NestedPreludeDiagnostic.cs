// Stage-1 byte-verification diagnostic for the ch8-family nested-payload prelude.
//
// Extracts the ch8 ord2 merged bunch's blk5 payload (the 2883-bit StablyNamedSubObject
// payload the GT mirror carries) and tiles it with the IDA-derived content-block grammar
// (ContentBlockReader.ReadBlock, forceUnconditionalGuid) to establish, from the real
// bytes rather than a hand decode:
//   (a) how the [0, firstProperty) prelude breaks into nested content blocks,
//   (b) where the actor-root block's own property stream begins, and
//   (c) whether a MirrorDecode from that start bit reproduces the client's first
//       Mode-B property (H=4, S=2, C=28, P=1533, VPos=1350, entry@1334).
//
// Analysis-only. Writes to Debugging/output/nested_prelude_diag.txt (never hard-fails).

using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    [Collection("FullCorpus")]
    public class NestedPreludeDiagnostic(ITestOutputHelper output, FullCorpusFixture corpus)
    {
        [Fact]
        public void Tile_Ch8_Blank5_Nested_Prelude()
        {
            ReplayData replay = corpus.Replay;
            var merged = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, merged);

            // ch8 ord2: final fragment pkt=49, bunchIdx=0 (from gt_merged_window_diag.txt).
            var bunch = merged.Merged.FirstOrDefault(m => m.FinalPktIdx == 49 && m.FinalBunchIdx == 0);
            Assert.NotNull(bunch);
            var b = bunch!;

            var lines = new List<string> { "ch8 ord2 blk5 nested-prelude diagnostic", $"merged totalBits={b.TotalBits} blocks={b.Blocks.Count} payloads={b.BlockPayloads.Count}" };

            for (int i = 0; i < b.Blocks.Count; i++)
            {
                var bl = b.Blocks[i];
                int payloadBits = i < b.BlockPayloads.Count && b.BlockPayloads[i] is { } pb ? pb.Length * 8 : bl.PayloadBits;
                lines.Add($"  blk{i}: start={bl.FailBit} type={bl.Type} obj={bl.SubGuidObjectId} sn={bl.StablyNamed} del={bl.ObjectDeleted} payload={bl.PayloadBits} (bytes*8={payloadBits})");
            }

            int blk5 = 5;
            byte[]? payload = blk5 < b.BlockPayloads.Count ? b.BlockPayloads[blk5] : null;
            Assert.NotNull(payload);
            byte[] pay = payload!;
            // The block's payload bits (NOT the byte-buffer width): 2883.
            int totalBits = b.Blocks[blk5].PayloadBits;
            lines.Add("");
            lines.Add($"=== blk5 payload: {totalBits} bits (buffer {pay.Length * 8}) ===");

            // ── Tiling 1: client-truth unconditional 128-bit sub-guids ──
            lines.Add("── tiling (forceUnconditionalGuid=true) ──");
            Tile(lines, pay, totalBits, forceUnconditional: true);

            // ── Tiling 2: SIP-peek/rewind model ──
            lines.Add("── tiling (forceUnconditionalGuid=false) ──");
            Tile(lines, pay, totalBits, forceUnconditional: false);

            // ── Property decode from bit 0 (the CURRENT mirror's behavior) ──
            // Client's only Mode-B property in this block: NpbSize at [1334,1350)=16b=1533,
            // value at [1350,2883), handle at [EntryStart,1334). Max=S+1+C=31.
            lines.Add("── MirrorDecode start=0 (Max=31), all entries ──");
            var m0 = MirrorDecode(pay, totalBits, 31, 0);
            for (int i = 0; i < m0.Count; i++)
                lines.Add($"  [{i}] H{m0[i].Handle} P{m0[i].PayloadBits} entry={m0[i].EntryStart} value={m0[i].ValueStart}");
            bool has1350 = m0.Any(e => e.ValueStart == 1350);
            lines.Add($"  byPos contains 1350? {has1350}  (current oracle cause = mirror-pos-missing)");

            // ── Dump the actual bits [1320,1360) from the payload bytes ──
            lines.Add("── raw bits [1320,1360) from payload (bit N = pay[N/8]>>(N%8)&1) ──");
            for (int b0 = 1320; b0 <= 1360; b0 += 10)
            {
                var sb = new System.Text.StringBuilder($"  {b0}:");
                for (int n = b0; n < b0 + 10 && n <= 1360; n++)
                    sb.Append((pay[n >> 3] >> (n & 7) & 1).ToString() + " ");
                lines.Add(sb.ToString());
            }

            // ── Unconditional MirrorDecode from each candidate start [1320,1334] ──
            lines.Add("── MirrorDecode from s in [1320,1334] (all entries, Max=31) ──");
            for (int s = 1320; s <= 1334; s++)
            {
                var me = MirrorDecode(pay, totalBits, 31, s);
                var desc = me.Count == 0 ? "<empty>" :
                    string.Join(", ", me.Select(e => $"H{e.Handle} P{e.PayloadBits} entry={e.EntryStart} value={e.ValueStart}"));
                lines.Add($"  s={s}: {desc}");
            }

            string outPath = ResolveRepoOutput("nested_prelude_diag.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines) output.WriteLine(l);
            Assert.True(true);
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

        private static void Tile(List<string> lines, byte[] payload, int totalBits, bool forceUnconditional)
        {
            var r = new Ue5BitReader(payload, totalBits);
            r.SetBunchEnd(totalBits);
            int idx = 0;
            while (!r.Overflowed && r.RemainingBunchBits >= 2)
            {
                var block = ContentBlockReader.ReadBlock(ref r, forceUnconditionalGuid: forceUnconditional);
                if (block is null) { lines.Add($"  blk{idx}: <stream-end @ {r.Position}>"); break; }
                var b = block.Value;
                lines.Add($"  blk{idx}: start={b.StartBit} type={b.Type} del={b.ObjectDeleted} close={b.CloseReason} " +
                          $"subGuid={((b.Type == ContentBlockReader.BlockType.DynamicSubObject || b.Type == ContentBlockReader.BlockType.StablyNamedSubObject) ? b.SubGuid.ObjectId : 0UL)} " +
                          $"payload={b.PayloadBits} consumed={b.ConsumedBits} overflow={b.HardOverflow}");
                if (b.HardOverflow) { lines.Add($"  <hard-overflow @ {b.StartBit}>"); break; }
                if (idx++ >= 24) { lines.Add("  <truncated>"); break; }
            }
            lines.Add($"  walk ended @ {r.Position}/{totalBits}");
        }

        // Same property grammar as ReplayPerPropertyDiff.MirrorDecode, with a start bit.
        private static List<(uint Handle, int PayloadBits, int ValueStart, int EntryStart)> MirrorDecode(byte[] payload, int totalBits, int maxHandle, int startBit)
        {
            var result = new List<(uint, int, int, int)>();
            var r = new Ue5BitReader(payload, totalBits);
            r.SetBunchEnd(totalBits);
            r.Position = Math.Min(startBit, totalBits);
            while (!r.Overflowed && r.RemainingBunchBits >= 1)
            {
                int entryStart = r.Position;
                uint handle = ReadSerializeIntBounded(ref r, maxHandle);
                if (r.Overflowed || handle >= (uint)maxHandle) break;
                ulong? pb = ReadNumPayloadBits(ref r);
                if (pb is null) break;
                int valueStart = r.Position;
                int bits = (int)Math.Min(pb.Value, (ulong)r.RemainingBunchBits);
                r.Position = valueStart + bits;
                if (r.Position <= entryStart) break;
                result.Add((handle, bits, valueStart, entryStart));
            }
            return result;
        }

        private static uint ReadSerializeIntBounded(ref Ue5BitReader r, int max)
        {
            uint mask = 1, value = 0;
            while (true)
            {
                uint bit = (uint)r.ReadBits(1);
                if (r.Overflowed) return value;
                if (bit != 0) value |= mask;
                if ((ulong)mask * 2 + value >= (ulong)max) break;
                mask <<= 1;
                if (mask == 0) break;
            }
            return value;
        }

        private static ulong? ReadNumPayloadBits(ref Ue5BitReader r)
        {
            ulong value = 0;
            int shift = 0;
            while (true)
            {
                uint c = (uint)r.ReadBits(8);
                if (r.Overflowed) return null;
                value |= (ulong)(c >> 1) << shift;
                shift += 7;
                if ((c & 1) == 0 || shift >= 35) break;
            }
            return value;
        }

        /// <summary>Read <paramref name="count"/> bits starting at <paramref name="start"/> (LSB-first).</summary>
        private static long ReadBitsAt(byte[] buf, int start, int count)
        {
            long v = 0;
            for (int i = 0; i < count; i++)
            {
                int src = start + i;
                if (src >= buf.Length * 8) break;
                if ((buf[src >> 3] >> (src & 7) & 1) != 0) v |= 1L << i;
            }
            return v;
        }
    }
}
