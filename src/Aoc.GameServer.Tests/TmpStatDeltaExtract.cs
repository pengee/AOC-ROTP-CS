// Tmp diagnostic (round 36): locate + decode the genuine's stat-array delta regions
// inside the ch4/ch5 seq-955 bunches (the item-5 corpus full-bunch dumps), using the
// client-log ground-truth keys (fa_expected_model.json). Dumps the exact delta-region
// bits for the stat-write probe + prints the decoded stat values (RepKey -> ValueRaw).
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpStatDeltaExtract(ITestOutputHelper output)
    {
        [Fact]
        public void Locate_And_Dump_The_Stat_Deltas()
        {
            string dir = RepoDebugOut();
            // ch4 seq955: StatInt32 changed=9 ids [17,19,18,20,21,22,23,24,25]; StatFloatArray changed=1 ids [3]
            // ch5 seq955: StatInt32 changed=9 ids [17,19,18,20,21,22,23,24,25]; StatFloatArray changed=1 ids [3]
            var cases = new (string File, string Tag, uint[] Keys, uint NumChanged)[]
            {
                ("fastarray_delta/StatInt32InstRep_ch4_seq955.bin", "ch4_int32", [17, 19, 18, 20, 21, 22, 23, 24, 25], 9),
                ("fastarray_delta/StatFloatArrayInstRep_ch4_seq955.bin", "ch4_float", [3], 1),
                ("fastarray_delta/StatInt32InstRep_ch5_seq955.bin", "ch5_int32", [17, 19, 18, 20, 21, 22, 23, 24, 25], 9),
                ("fastarray_delta/StatFloatArrayInstRep_ch5_seq955.bin", "ch5_float", [3], 1),
            };
            foreach ((string file, string tag, uint[] keys, uint nc) in cases)
            {
                string path = Path.Combine(dir, file);
                if (!File.Exists(path))
                {
                    output.WriteLine($"{tag}: MISSING {file}");
                    continue;
                }
                byte[] content = File.ReadAllBytes(path);
                FastArrayDelta? d = FastArrayDeltaReader.LocateAndDecode(content, keys, nc);
                if (d == null)
                {
                    output.WriteLine($"{tag}: NOT LOCATED in {content.Length}B");
                    continue;
                }
                output.WriteLine($"{tag}: located @bit {d.RegionStartBit}, {d.BitsConsumed}b, cnt={d.ArrayElementCount} nc={d.NumChanged} zero=0x{d.ZeroField:X}");
                foreach (FastArrayDeltaElement e in d.Elements)
                {
                    output.WriteLine($"   key={e.RepKey} obj=0x{e.ObjectId:X16} valRaw=0x{e.ValueRaw:X8} (f32={BitConverter.Int32BitsToSingle((int)e.ValueRaw)})");
                }
                // dump the exact region bits (byte-padded) for the probe
                byte[] region = new byte[(d.BitsConsumed + 7) / 8];
                for (int i = 0; i < d.BitsConsumed; i++)
                {
                    if ((content[(d.RegionStartBit + i) >> 3] >> ((d.RegionStartBit + i) & 7) & 1) != 0)
                    {
                        region[i >> 3] |= (byte)(1 << (i & 7));
                    }
                }
                string outPath = Path.Combine(dir, $"statdelta_{tag}.bin");
                File.WriteAllBytes(outPath, region);
                output.WriteLine($"   dumped: {outPath} ({region.Length}B, {d.BitsConsumed}b)");
            }
        }

        private static string RepoDebugOut()
        {
            string? d = Directory.GetCurrentDirectory();
            while (d is not null && !File.Exists(Path.Combine(d, "AOC-ROTP-CS.sln")))
            {
                d = Directory.GetParent(d)?.FullName;
            }
            d = Path.Combine(d ?? ".", "Debugging", "output");
            Directory.CreateDirectory(d);
            return d;
        }
    }
}
