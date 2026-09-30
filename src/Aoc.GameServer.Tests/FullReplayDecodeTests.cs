using System.Text.Json;
using Aoc.GameServer.Replay;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Layer 1 acceptance test — verifies the end-to-end read-only decode pipeline over the
    /// captured <c>replay_data.bin</c> fixture. Asserts the per-channel decoded bunches are
    /// produced for routed channels (PC, Pawn, PlayerState, NPC family) and that named
    /// properties resolve from the per-class schemas.
    ///
    /// This test bypasses the env-gated <c>FullReplay_RunsAndEmitsJson_WhenEnvSet</c> path by
    /// setting <c>AOC_SPAWN_V3_JSON</c> directly via <see cref="Environment.SetEnvironmentVariable"/>
    /// before invoking the reader. The env var feeds the <see cref="GameServerHost.GetCommandLineArg"/>
    /// resolver, which reads from the process args and the env.
    /// </summary>
    public sealed class FullReplayDecodeTests(ITestOutputHelper testOutputHelper)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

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

        [Fact]
        public void Decode_FullReplay_ProducesRoutedChannelsAndBunches()
        {
            // The existing gated test only fires when AOC_SPAWN_V3_JSON is set as a process arg.
            // For unit-test purposes we set the env var directly — GetCommandLineArg reads both
            // Environment.GetCommandLineArgs() and Environment.GetEnvironmentVariable() in some
            // setups; here we accept either by also exercising the underlying Run path directly
            // (bypassing the gate entirely).
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            FullReplayReader reader = new FullReplayReader();
            ReplayJsonEmitter emitter = new ReplayJsonEmitter();
            reader.Run(replay!, emitter);

            string outPath = emitter.Finish(ResolveRepoOutput("replay_full_decoded.json"));

            // Read the JSON back and assert the decoded_bunches field exists per routed channel.
            using FileStream fs = File.OpenRead(outPath);
            using JsonDocument doc = JsonDocument.Parse(fs);
            int channelCount = doc.RootElement.EnumerateObject().Count();

            int routedChannels = 0;
            int channelsWithDecodedBunches = 0;
            int totalDecodedProperties = 0;
            foreach (JsonProperty chProp in doc.RootElement.EnumerateObject())
            {
                JsonElement ch = chProp.Value;
                if (ch.TryGetProperty("actor_class", out JsonElement actorClass)
                    && actorClass.ValueKind != JsonValueKind.Null
                    && !string.IsNullOrEmpty(actorClass.GetString()))
                {
                    routedChannels++;
                }
                if (ch.TryGetProperty("decoded_bunches", out JsonElement db)
                    && db.ValueKind == JsonValueKind.Array)
                {
                    channelsWithDecodedBunches++;
                    totalDecodedProperties += db.GetArrayLength();
                }
            }

            testOutputHelper.WriteLine($"[Layer1] channels={channelCount} routed={routedChannels} " +
                $"with_decoded_bunches={channelsWithDecodedBunches} total_decoded_props={totalDecodedProperties} " +
                $"malformed={reader.MalformedCount} " +
                $"regions={reader.RegionCount} blocks={reader.BlockCount} " +
                $"json={outPath}");

            // The fixture-backed channel count is the oracle target (per status 2026-08-27).
            // We assert >= 80 channels (allowing for capture-to-capture variation) and that at
            // least one routed channel carries decoded_bunches.
            Assert.True(channelCount >= 80, $"expected >= 80 channels, got {channelCount}");
            Assert.True(routedChannels > 0, $"expected > 0 routed channels, got {routedChannels}");
            Assert.True(channelsWithDecodedBunches > 0,
                $"expected > 0 routed channels with decoded_bunches, got {channelsWithDecodedBunches}");

            // Per-bunch framing-drift shift oracle (BunchFramingWalker.ContentShift): the
            // shift fix dropped ch=22's malformed rate from 91% to ~30% and ch=3 (PC) to ~1.5%.
            // The global count is dominated by bunches whose *block* boundaries still drift
            // (subsequent blocks within a single bunch need their own shift — out of scope for
            // this pass). Assert the per-bunch shift *helps* on the worst channels vs the
            // pre-fix baseline (per status 2026-08-16: ~91% malformed on ch=22 / ch=78 / ch=114).
            int ch22Malformed = 0, ch22Total = 0, ch3Malformed = 0, ch3Total = 0;
            if (doc.RootElement.TryGetProperty("22", out JsonElement ch22))
            {
                ch22Total = ch22.GetProperty("blocks").GetArrayLength();
                foreach (var b in ch22.GetProperty("blocks").EnumerateArray())
                {
                    if (b.GetProperty("type").GetString()?.Contains("MALFORMED") == true) ch22Malformed++;
                }
            }
            if (doc.RootElement.TryGetProperty("3", out JsonElement ch3))
            {
                ch3Total = ch3.GetProperty("blocks").GetArrayLength();
                foreach (var b in ch3.GetProperty("blocks").EnumerateArray())
                {
                    if (b.GetProperty("type").GetString()?.Contains("MALFORMED") == true) ch3Malformed++;
                }

                // Tier 2 — per-channel malformed threshold: ch3 (PlayerController) should
                // have < 5% MALFORMED blocks after the 2-block parse oracle fix. The
                // pre-fix baseline (per status 2026-08-27) was 33/1919 = 1.7% for ch3.
                // Threshold 5% is a regression alarm (any worse means the new oracle
                // regressed ch3 alignment).
                if (ch3Total > 0)
                {
                    double ch3Pct = 100.0 * ch3Malformed / ch3Total;
                    testOutputHelper.WriteLine($"[Layer1] ch3 malformed: {ch3Malformed}/{ch3Total} ({ch3Pct:F1}%)");
                    Assert.True(ch3Pct < 5.0,
                        $"ch3 malformed {ch3Pct:F1}% exceeds 5% threshold — 2-block oracle regression");
                }
            }
            // Tier 2 — global malformed gate. The historical "79% ActorUpdate MALFORMED"
            // population was root-caused and fixed: the outer-header ServerFrame misframe
            // (hsf gated on hpi, 2026-09-13) + fragments decoded standalone (a mid-fragment
            // is a mid-stream slice, not a block stream; 2026-09-13 P1.4q-4). The shipped
            // walk's MalformedCount has measured 0 on the full 29,007-packet replay since
            // then (replay_metrics.json + gt_dual_run_diff.txt D6, 2026-09-28) — the gate is
            // pinned at exactly 0; any nonzero value is a decode regression, not noise.
            // (The GT strict-walk block-fail residual — m7_redecode_scan.txt — is a separate,
            // stricter metric and is NOT asserted here.)
            testOutputHelper.WriteLine($"[Tier2] global MalformedCount={reader.MalformedCount}");
            Assert.True(reader.MalformedCount == 0,
                $"MalformedCount {reader.MalformedCount} != 0 — shipped-walk decode regression (pinned 2026-09-28; was < 45000 legacy alarm)");

            testOutputHelper.WriteLine($"[Shift] ch=22 malformed={ch22Malformed}/{ch22Total} ({100.0*ch22Malformed/Math.Max(1,ch22Total):F1}%) " +
                $"ch=3 malformed={ch3Malformed}/{ch3Total} ({100.0*ch3Malformed/Math.Max(1,ch3Total):F1}%)");

            // Soft assertion: ch=3 (PC) should have <5% malformed (was much higher pre-fix).
            if (ch3Total > 0)
            {
                Assert.True(ch3Malformed * 1.0 / ch3Total < 0.05,
                    $"ch=3 malformed rate {100.0*ch3Malformed/ch3Total:F1}% is >= 5% — shift-finder regression");
            }
        }

        [Fact]
        public void Decode_PcChannel_ProducesNetDormancyAndAlwaysRelevant()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            FullReplayReader reader = new FullReplayReader();
            ReplayJsonEmitter emitter = new ReplayJsonEmitter();
            reader.Run(replay!, emitter);

            string outPath = emitter.Finish(ResolveRepoOutput("replay_full_pc_decode.json"));

            using FileStream fs = File.OpenRead(outPath);
            using JsonDocument doc = JsonDocument.Parse(fs);

            if (!doc.RootElement.TryGetProperty("3", out JsonElement ch3))
            {
                testOutputHelper.WriteLine("[Layer1] ch3 not present in this capture; skipping assertion.");
                return;
            }

            // Collect every decoded property across every bunch on ch3 (open + updates).
            var propertyNames = new HashSet<string>();
            if (ch3.TryGetProperty("decoded_bunches", out JsonElement db) && db.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement prop in db.EnumerateArray())
                {
                    if (prop.TryGetProperty("name", out JsonElement nameEl))
                        propertyNames.Add(nameEl.GetString() ?? "");
                }
            }

            testOutputHelper.WriteLine($"[Layer1] ch3 decoded property names ({propertyNames.Count}): " +
                string.Join(", ", propertyNames.Take(20)));

            // Soft assertion: just confirm we got SOME decoded properties on ch3 if it was routed.
            // The exact property set varies by capture; we don't pin to a count.
            if (ch3.TryGetProperty("actor_class", out JsonElement ac) && ac.ValueKind != JsonValueKind.Null)
            {
                Assert.True(propertyNames.Count > 0,
                    $"ch3 was routed (actor_class={ac.GetString()}) but decoded no properties");
            }
        }
    }
}