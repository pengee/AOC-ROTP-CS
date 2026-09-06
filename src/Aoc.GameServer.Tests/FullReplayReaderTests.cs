// Phase 2c/2d full-replay run: FullReplayReader + ReplayJsonEmitter over the entire
// 29,010-packet replay, emitting Debugging/output/replay_full.json and reporting the
// verification metrics from PLAN 2d:
//   - JSON parses (hard assert)
//   - channel count vs the channel_open_schema.json fixture (359)
//   - ch3 actor_class vs the fixture's AoCPlayerControllerBP_C
//   - region count (moves toward the client's 15,247 baseline), block/entry counts
//
// Gated by AOC_SPAWN_V3_JSON=1 so it is a no-op in normal CI:
//     AOC_SPAWN_V3_JSON=1 dotnet test --filter FullReplay
//
// Report-only beyond the parse check: upstream framing divergences (PLAN 2c scope) are
// expected to show up as channel/region-count deltas, not failures.

using System.Diagnostics;
using System.Text.Json;
using Aoc.GameServer.Replay;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public sealed class FullReplayReaderTests(ITestOutputHelper testOutputHelper)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        /// <summary>Find the repo root (the dir containing AOC-ROTP-CS.sln).</summary>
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

        private static string SchemaFixturePath => Path.Combine(RepoRoot, "Debugging", "output", "schema", "channel_open_schema.json");

        [Fact]
        public void FullReplay_RunsAndEmitsJson_WhenEnvSet()
        {
            if (!GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SPAWN_V3_JSON, false))
            {
                return; // not in JSON mode; pass trivially
            }

            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            FullReplayReader reader = new FullReplayReader();
            ReplayJsonEmitter emitter = new ReplayJsonEmitter();
            reader.Run(replay!, emitter);
            sw.Stop();
            double runSec = sw.Elapsed.TotalSeconds;

            string outPath = emitter.Finish();
            Assert.True(File.Exists(outPath), $"JSON not written: {outPath}");

            // Hard check: the emitted JSON must be valid.
            JsonDocument doc;
            using (FileStream fs = File.OpenRead(outPath))
                doc = JsonDocument.Parse(fs);

            int channelCount = doc.RootElement.EnumerateObject().Count();
            string? ch3Class = null;
            if (doc.RootElement.TryGetProperty("3", out JsonElement ch3))
                ch3Class = ch3.GetProperty("actor_class").ValueKind == JsonValueKind.Null
                    ? null
                    : ch3.GetProperty("actor_class").GetString();

            // Step 1: the channel name must be resolved to a human-readable FName, not an
            // EName[n] token. (ch3 may itself be null in fixtures where channel 3 isn't opened.)
            if (ch3Class != null)
            {
                Assert.False(ch3Class.StartsWith("EName[", StringComparison.Ordinal),
                    $"ch3 actor_class was not FName-resolved: {ch3Class}");
            }

            testOutputHelper.WriteLine($"[FullReplay] packets={replay.Packets.Count} channels={channelCount} (schema 359)");
            testOutputHelper.WriteLine($"[FullReplay] ch3 actor_class={ch3Class ?? "<null>"} (schema AoCPlayerControllerBP_C)");
            testOutputHelper.WriteLine($"[FullReplay] regions={reader.RegionCount} (client baseline 15247) "
                                        + $"blocks={reader.BlockCount} entries={reader.EntryCount} "
                                        + $"malformed={reader.MalformedCount} (target 0) elapsed={runSec:F1}s");
            testOutputHelper.WriteLine($"[FullReplay] opened_channels={reader.OpenedChannelCount} (schema 359 actor) "
                              + $"= channels with open_complete; gap to schema is open-detection/ChName-resolution (B3)");
            testOutputHelper.WriteLine($"[FullReplay] json={outPath}");

            // Companion machine-comparable metrics (Phase 3 oracle input).
            string metricsPath = Path.Combine(Path.GetDirectoryName(outPath) ?? ".", "replay_metrics.json");
            if (File.Exists(metricsPath))
            {
                testOutputHelper.WriteLine($"[FullReplay] metrics={metricsPath}");
            }

            // Report-only comparison vs the schema fixture when present.
            if (File.Exists(SchemaFixturePath))
            {
                using JsonDocument sdoc = JsonDocument.Parse(File.ReadAllBytes(SchemaFixturePath));
                int schemaChannels = sdoc.RootElement.EnumerateObject().Count();
                string? schemaCh3Class = sdoc.RootElement.TryGetProperty("3", out JsonElement s3)
                    ? s3.GetProperty("actor_class").GetString()
                    : null;
                testOutputHelper.WriteLine($"[FullReplay] schema fixture: channels={schemaChannels} " + $"ch3 actor_class={schemaCh3Class ?? "<null>"} (emitted {ch3Class ?? "<null>"})");
            }
            else
            {
                testOutputHelper.WriteLine($"[FullReplay] schema fixture not present: {SchemaFixturePath}");
            }

            Assert.True(channelCount >= 0); // JSON parsed and channels enumerated
        }
    }
}
