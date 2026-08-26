using Aoc.GameServer.Replay;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Offline content-block dump generator for the V3 diff workflow.
    ///
    /// Running this requires the client capture / emulator dump comparison in
    /// Debugging/diff_v3_blocks.py. The running Aoc.Server (which holds a live lock on
    /// the built DLLs during a session) cannot produce a dump without restart, so this
    /// test re-walks the captured replay through the SAME production sink
    /// (V3BlockDump.WriteReplay) and writes the identical CSV.
    ///
    /// Gated by AOC_SPAWN_V3_DIFF_REPLAY=1 so it is a no-op in normal CI:
    ///     AOC_SPAWN_V3_DIFF_REPLAY=1 dotnet test --filter DumpReplayContentBlocks
    ///
    /// Output: AOC-ROTP-CS\Debugging\output\aoc_v3_block_dump.csv
    /// (override with AOC_SPAWN_V3_DUMP_FILE).
    /// </summary>
    public sealed class ReplayDumpTests
    {
        [Fact]
        public void DumpReplayContentBlocks_WhenEnvSet()
        {
            if (Environment.GetEnvironmentVariable("AOC_SPAWN_V3_DIFF_REPLAY") != "1")
            {
                return; // not in dump mode; pass trivially
            }

            string replayPath = ResolveReplayPath();
            ReplayData? replay = ReplayData.TryLoad(replayPath);
            Assert.NotNull(replay);

            // Enable dumping BEFORE any WriteReplay so the sink opens the CSV.
            Environment.SetEnvironmentVariable("AOC_SPAWN_V3_DUMP", "1");

            int walked = 0;
            foreach (ReplayPacket rpkt in replay.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                V3BlockDump.WriteReplay(rpkt);
                walked++;
            }
            V3BlockDump.Close();

            Console.WriteLine($"[dump] walked {walked} content packets from {replayPath} "
                              + $"-> {V3BlockDump.ReplayFilePath}");
        }

        private static string ResolveReplayPath()
        {
            var explicitPath = Environment.GetEnvironmentVariable("AOC_SPAWN_V3_REPLAY_FILE");
            if (!string.IsNullOrEmpty(explicitPath)) return explicitPath;

            // Prefer the server's live copy (what the emulator actually replays).
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin"),
                Path.Combine(Directory.GetCurrentDirectory(), "src", "Aoc.Server",
                    "Resources", "replay_data.bin"),
                Path.Combine(Directory.GetCurrentDirectory(), "Resources", "replay_data.bin"),
            };
            foreach (var c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            throw new FileNotFoundException("replay_data.bin not found", explicitPath);
        }
    }
}