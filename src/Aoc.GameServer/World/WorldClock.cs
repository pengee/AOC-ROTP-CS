using System.Diagnostics;

namespace Aoc.GameServer.World
{
    /// <summary>
    /// Configurable tick rates for the separate server timing domains.
    /// Simulation runs at 30 Hz, replication at 20 Hz, movement at 30 Hz, persistence at 1 Hz.
    /// </summary>
    public sealed class TickConfig
    {
        // Physics, AI, and combat math tick rate.
        public uint SimulationHz = 30;
        // Outgoing delta packet tick rate (BroadcastManager).
        public uint ReplicationHz = 20;
        // FFastActorLocationArray movement batch tick rate.
        public uint MovementHz = 30;
        // Database writes and auto-save tick rate.
        public uint PersistenceHz = 1;
    }

    /// <summary>
    /// Monotonic clock source for world time (milliseconds since start).
    /// Uses Stopwatch for monotonic timing, supports manual advance for testing.
    /// </summary>
    public sealed class WorldClock
    {
        // Monotonic stopwatch measuring elapsed time since clock creation.
        private readonly Stopwatch _sw = Stopwatch.StartNew();
    
        // Manual advance offset for testing (added to elapsed ms via Interlocked).
        private long _manualAdvanceMs;

        /// <summary>
        /// Get the current world time in milliseconds since start (elapsed + manual advance).
        /// </summary>
        /// <returns>The current world time as milliseconds.</returns>
        public ulong NowMs() => (ulong) (_sw.ElapsedMilliseconds + Interlocked.Read(ref _manualAdvanceMs));

        /// <summary>
        /// Calculate the tick interval in microseconds for a given frequency.
        /// </summary>
        /// <param name="hertz">The tick frequency in Hz.</param>
        /// <returns>The interval in microseconds (1_000_000 / hz), or 0 if hz is 0.</returns>
        public static ulong IntervalUs(uint hertz) => hertz == 0 ? 0 : 1_000_000UL / hertz;

        /// <summary>
        /// Manual testing hook: advance the clock by an explicit amount in milliseconds.
        /// Uses Interlocked.Add for thread-safe increment of the manual offset.
        /// </summary>
        /// <param name="ms">The number of milliseconds to advance.</param>
        public void AdvanceTestMs(ulong ms) => Interlocked.Add(ref _manualAdvanceMs, (long)ms);

        /// <summary>
        /// Read the current manual advance offset in milliseconds (for testing verification).
        /// </summary>
        /// <returns>The manual advance offset in milliseconds.</returns>
        public ulong TestAdvanceMs() => (ulong) Interlocked.Read(ref _manualAdvanceMs);
    }
}
