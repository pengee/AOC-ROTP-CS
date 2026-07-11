// Phase E — WorldClock (port of world/simulation/world_clock.h).
// Monotonic clock for world time; not tied to wall-clock, resets on start.

using System.Diagnostics;

namespace Aoc.GameServer.World;

/// <summary>Configurable tick rates for the separate server timing domains.</summary>
public sealed class TickConfig
{
    public uint SimulationHz = 30;   // physics, AI, combat math
    public uint ReplicationHz = 20;  // outgoing delta packets
    public uint MovementHz = 30;     // FFastActorLocationArray batches
    public uint PersistenceHz = 1;   // DB writes, autosave
}

/// <summary>Monotonic clock source for world time (milliseconds since start).</summary>
public sealed class WorldClock
{
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private long _manualAdvanceMs;

    /// <summary>Milliseconds since start.</summary>
    public ulong NowMs()
    {
        long extra = Interlocked.Read(ref _manualAdvanceMs);
        return (ulong)(_sw.ElapsedMilliseconds + extra);
    }

    /// <summary>Tick interval (microseconds) for a given frequency.</summary>
    public static ulong IntervalUs(uint hz)
    {
        if (hz == 0) return 0;
        return 1_000_000UL / hz;
    }

    /// <summary>Manual testing hook: advance the clock by an explicit amount.</summary>
    public void AdvanceTestMs(ulong ms) => Interlocked.Add(ref _manualAdvanceMs, (long)ms);

    public ulong TestAdvanceMs() => (ulong)Interlocked.Read(ref _manualAdvanceMs);
}
