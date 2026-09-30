using System.Text.Json;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.Protocol.Tests
{
    /// <summary>
    /// M5 item-5 gate: the FastArray delta decode → re-encode loop against the carved corpus.
    ///
    /// Corpus: Debugging/output/fastarray_delta/StatInt32InstRep_ch*_seq*.bin (the bunch
    /// content bytes) + Debugging/output/fa_expected_model.json (the client log's semantic
    /// ground truth: num_changed, the array's element_count, and the element RepKeys in
    /// wire order). The gate = locate the 128-bit element run via the ground-truth keys,
    /// decode the region, re-encode it from the model, and require the bits to be identical
    /// (the full-byte compare under a partial-tail mask).
    ///
    /// Element framing ground truth (IDA + the corpus, 2026-09-27):
    /// [u32 ArrayElementCount][u64 ZeroField][u32 NumChanged][ N x (u32 RepKey, u64 ObjectId,
    /// u32 ValueRaw) ], all LSB-first, run bit-aligned. 106 of 136 ground-truth-keyed
    /// StatInt32InstRep fixtures locate at some bit offset; the 30 that do not are pinned by
    /// the dedicated residual test (different bunch shapes — the step-6 loop's targets).
    /// </summary>
    public class FastArrayDeltaWriterTests
    {
        private readonly ITestOutputHelper _output;

        public FastArrayDeltaWriterTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string RepoRoot
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                {
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    {
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return d.FullName;
                    }
                }

                return AppContext.BaseDirectory;
            }
        }

        private static string DeltaDir => Path.Combine(RepoRoot, "Debugging", "output", "fastarray_delta");

        private static string ModelPath => Path.Combine(RepoRoot, "Debugging", "output", "fa_expected_model.json");

        private sealed record ExpectedGroup(int Ch, int Seq, string Prop, uint NumChanged, uint NumDeleted,
            uint? ElementCount, List<uint> ElementIds);

        private static List<ExpectedGroup> LoadGroundTruth()
        {
            var doc = JsonDocument.Parse(File.ReadAllText(ModelPath));
            var list = new List<ExpectedGroup>();
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var ids = new List<uint>();
                foreach (var id in e.GetProperty("element_ids").EnumerateArray())
                    ids.Add(id.GetUInt32());
                list.Add(new ExpectedGroup(
                    e.GetProperty("ch").GetInt32(),
                    e.GetProperty("seq").GetInt32(),
                    e.GetProperty("prop").GetString()!,
                    e.GetProperty("num_changed").GetUInt32(),
                    e.GetProperty("num_deletes").GetUInt32(),
                    e.TryGetProperty("element_count", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetUInt32() : null,
                    ids));
            }

            return list;
        }

        private static bool BitsEqual(byte[] capture, int startBit, byte[] emit, int bitCount)
        {
            int fullBytes = bitCount / 8;
            for (int i = 0; i < fullBytes; i++)
            {
                int bit = startBit + i * 8;
                byte cb = 0;
                for (int b = 0; b < 8; b++)
                    cb |= (byte)(((capture[(bit + b) >> 3] >> ((bit + b) & 7)) & 1) << b);
                if (cb != emit[i])
                    return false;
            }

            int rem = bitCount % 8;
            if (rem == 0)
                return true;

            int tailBit = startBit + fullBytes * 8;
            for (int b = 0; b < rem; b++)
            {
                int cbit = (capture[(tailBit + b) >> 3] >> ((tailBit + b) & 7)) & 1;
                int ebit = (emit[fullBytes] >> b) & 1;
                if (cbit != ebit)
                    return false;
            }

            return true;
        }

        [Fact]
        public void Ch105_KnownGoodFixture_DecodesGroundTruth()
        {
            Assert.True(File.Exists(ModelPath), $"ground truth missing: {ModelPath}");
            var gt = LoadGroundTruth().First(g => g.Prop == "StatInt32InstRep" && g.Ch == 105 && g.Seq == 955);
            var content = File.ReadAllBytes(Path.Combine(DeltaDir, "StatInt32InstRep_ch105_seq955.bin"));

            var delta = FastArrayDeltaReader.LocateAndDecode(content, gt.ElementIds, gt.NumChanged, gt.ElementCount);

            Assert.NotNull(delta);
            Assert.Equal(9u, delta!.NumChanged);
            Assert.Equal(10u, delta.ArrayElementCount);
            Assert.Equal(gt.ElementIds, delta.Elements.Select(e => e.RepKey).ToList());
            // The known layout: [cnt u32][u64 zero][nc u32][9 x 128b] = 16 + 144 bytes.
            Assert.Equal(16 + 9 * 16, delta.BitsConsumed / 8);
        }

        [Fact]
        public void LocateAndDecode_MissReport_NamesTheUnlocatableFixtures()
        {
            if (!File.Exists(ModelPath))
            {
                _output.WriteLine("SKIP: ground truth not found");
                return;
            }

            var corpus = LoadGroundTruth()
                .Where(g => g.Prop == "StatInt32InstRep" && g.ElementIds.Count > 0)
                .ToList();

            var misses = new List<string>();
            int hits = 0;
            foreach (var g in corpus)
            {
                var path = Path.Combine(DeltaDir, $"StatInt32InstRep_ch{g.Ch}_seq{g.Seq}.bin");
                if (!File.Exists(path))
                {
                    misses.Add($"ch{g.Ch}_seq{g.Seq}: fixture file missing");
                    continue;
                }

                var content = File.ReadAllBytes(path);
                var delta = FastArrayDeltaReader.LocateAndDecode(content, g.ElementIds, g.NumChanged, g.ElementCount);
                if (delta == null)
                    misses.Add($"ch{g.Ch}_seq{g.Seq}: run not located");
                else
                    hits++;
            }

            _output.WriteLine($"located {hits}/{corpus.Count}; misses:");
            foreach (var m in misses)
                _output.WriteLine("  " + m);

            // The measured baseline (2026-09-27): 106 of 136 locate. The 30 misses are the
            // step-6 loop's targets (multi-delta bunches / variable-shape runs).
            Assert.True(hits >= 100, $"located {hits}/{corpus.Count} — below the measured baseline");
        }

        [Fact]
        public void WriteRegion_BitExact_ForAllLocatedFixtures()
        {
            if (!File.Exists(ModelPath))
            {
                _output.WriteLine("SKIP: ground truth not found");
                return;
            }

            var corpus = LoadGroundTruth()
                .Where(g => g.Prop == "StatInt32InstRep" && g.ElementIds.Count > 0)
                .ToList();

            int located = 0, exact = 0;
            var failures = new List<string>();
            foreach (var g in corpus)
            {
                var path = Path.Combine(DeltaDir, $"StatInt32InstRep_ch{g.Ch}_seq{g.Seq}.bin");
                if (!File.Exists(path))
                    continue;

                var content = File.ReadAllBytes(path);
                var delta = FastArrayDeltaReader.LocateAndDecode(content, g.ElementIds, g.NumChanged, g.ElementCount);
                if (delta == null)
                    continue;

                located++;
                var emit = FastArrayDeltaWriter.Write(delta);
                if (BitsEqual(content, delta.RegionStartBit, emit, delta.BitsConsumed))
                    exact++;
                else
                    failures.Add($"ch{g.Ch}_seq{g.Seq}");
            }

            _output.WriteLine($"gate: {exact}/{located} located fixtures re-encode bit-exact");

            // The gate: every located region must round-trip bit-exact.
            Assert.Equal(located, exact);
            if (failures.Count > 0)
                _output.WriteLine("first failures: " + string.Join(", ", failures.Take(10)));
        }

        [Fact]
        public void Writer_IsPureFunction_OfTheModel()
        {
            var delta = new FastArrayDelta
            {
                ArrayElementCount = 10,
                ZeroField = 0,
                NumChanged = 2,
            };
            delta.Elements.Add(new FastArrayDeltaElement { RepKey = 17, ObjectId = 0x631F5CD65678, ValueRaw = 0x43522135 });
            delta.Elements.Add(new FastArrayDeltaElement { RepKey = 19, ObjectId = 0x631F5D125679, ValueRaw = 0x43522135 });

            var a = FastArrayDeltaWriter.Write(delta);
            var b = FastArrayDeltaWriter.Write(delta);
            Assert.Equal(a, b);
            Assert.Equal(16 + 2 * 16, a.Length);

            // Round-trip through the known-offset decoder.
            var back = FastArrayDeltaReader.DecodeAt(a, 0, 2);
            Assert.NotNull(back);
            Assert.Equal(10u, back!.ArrayElementCount);
            Assert.Equal(17u, back.Elements[0].RepKey);
            Assert.Equal(0x631F5CD65678UL, back.Elements[0].ObjectId);
            Assert.Equal(0x43522135u, back.Elements[0].ValueRaw);
        }
    }
}
