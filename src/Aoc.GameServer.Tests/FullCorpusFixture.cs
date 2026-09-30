// P1.4q-1 (2026-09-13, Grammar Completion plan) — shared full-corpus cache.
//
// The 8224 variable-width BDB fix raised the corpus walk density from 77k to
// 451k headers; every test that re-walked the 29k-packet fixture paid that cost
// again (2-3x wall time) and the cumulative allocation pressure killed the
// testhost after ~128 tests ("Test host process crashed" — characterized as
// memory pressure, not a logic bug). The GT walk is deterministic given the
// replay (WalkPacket's actorChannels state starts empty and threads replay-wide),
// so the walk — and the parsed ReplayData — can be computed ONCE per testhost
// process and shared by every test in this collection.
//
// Suite hygiene rule (sess_0cfe3cf4): never wrap suite runs in `timeout` (it
// orphans the testhost child); run in background and poll; kill stray
// testhosts before and after.

using Aoc.GameServer.Replay;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Per-process lazy cache of the full replay corpus: the parsed
    /// <see cref="ReplayData"/> and the single GT content walk
    /// (<see cref="GtContentPath.WalkReplay"/>). Tests join via
    /// <c>[Collection("FullCorpus")]</c> and take the fixture in their constructor.
    /// </summary>
    public sealed class FullCorpusFixture
    {
        public static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private ReplayData? _replay;
        private IReadOnlyList<GtPacketWalk>? _walks;

        /// <summary>The parsed replay fixture — one TryLoad per process.</summary>
        public ReplayData Replay => _replay ??= LoadReplay();

        /// <summary>
        /// The single shared GT content walk. Consumers must treat the returned
        /// records as read-only: the same lists back every Align pass in the run.
        /// </summary>
        public IReadOnlyList<GtPacketWalk> Walks => _walks ??= GtContentPath.WalkReplay(Replay);

        private static ReplayData LoadReplay()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);
            return replay!;
        }
    }

    /// <summary>Collection hosting every test that consumes the full replay corpus.</summary>
    [CollectionDefinition("FullCorpus")]
    public sealed class FullCorpusCollection : ICollectionFixture<FullCorpusFixture>
    {
    }
}
