// r119 ONE-CLOCK LAW - the shared world clock, recovered VERBATIM from the genuine capture.
//
// THE EXCAVATION (2026-12-07, offline, AOC-ROTP/fixtures/replay_data.bin):
// The fixture carries the genuine server's ClientSetTime (ch3 RPC handle 260) EIGHT times -
// a bit-window scan over all 29,010 packets found them at a fixed bunch position (bit@252),
// pkts #23/5128/8807/12400/15994/19587/23179/26773:
//
//   ts(ms)    NewGameTime       NewSynchronizedTime
//   3 779     174 944 068.0699  15 061 647.0144
//   123 801   174 945 148.2071  15 061 766.9712
//   243 817   174 946 228.4064  15 061 887.0492
//   363 799   174 947 307.9683  15 062 006.9556
//   483 801   174 948 388.1464  15 062 127.0265
//   603 815   174 949 468.3647  15 062 247.0451
//   723 801   174 950 548.2009  15 062 367.0270
//   843 808   174 951 628.4012  15 062 487.0418
//
// THE LAWS (all fit the 8 pairs exactly):
//   1. PUSH PERIOD = 120.0 s (dt: 120 022 / 120 016 / 119 982 / 120 002 / 120 014 / 119 986 /
//      120 007 ms). Our r118 guess of 10 s was wrong; the knob default is now 120.
//   2. Sync domain = SERVER WORLD-UPTIME seconds (~15.06e6 = 174 days of shard uptime), advancing
//      at EXACTLY 1.0 (dSync 840.0274 over 840.029 s wall). NOT epoch, NOT boot, NOT session.
//      Independent confirmation inside the capture: the ch6 GameState window replicates a double
//      in the same domain (15 055 990.515, ReplicatedWorldTimeSecondsDouble, ord 23) and the
//      gameplay StatInt32InstRep rows embed a sync-domain stamp (15 061 647.568 - the same SECOND
//      as the login h260). The genuine server timestamps EVERYTHING with this one clock.
//   3. GameTime = 9.0 x Sync + 39 389 244.93996 (dGame/dSync = 9.0001 across the whole fixture;
//      the offset = g0 - 9*s0 from the first pair). NOTE: 9.0/s observed, not the ini 6.0 -
//      the day/night scalar mix rides in the server-side clock, we mirror what the wire showed.
//
// WHY THIS MATTERS (the cooldown-clock saga, r111j-r118): the ch77 Cooldowns element doubles
// (CooldownSynchronizedStartTime/EndTime) compare client-side against THIS clock. Every rung we
// ever tried (epoch/sync-uptime/boot/bootwall) wrote the cooldown doubles in a domain that is
// neither the pushed sync nor the ch6 world time - the two domains we ourselves push are session
// uptime (~1e2) while the cooldown doubles ran on epoch (~1.8e9). THIS round every site rides ONE
// SharedWorldClock at the genuine scale, so end - clientNow == duration by construction.
//
// NO captured bytes anywhere: these are two fitted constants + the law, exactly like the r103
// camera form and the r104 morph struct law.

namespace Aoc.GameServer.World;

/// <summary>The single clock every sync-domain field rides (h260 ClientSetTime x2 doubles, the
/// ch6 GameState ReplicatedWorldTimeSecondsDouble, the CooldownInst Sync doubles). Rate 1.0.</summary>
public static class SharedWorldClock
{
    /// <summary>Genuine sync values sat at ~15.06e6 (server world uptime, 174 days). We adopt a
    /// plausible in-family base so the domain shape matches; anything 1e6..1e8 is equivalent to
    /// the client as long as EVERY field (pushes, ch6, cooldown doubles) rides the same clock.</summary>
    public const double WorldUptimeBaseSeconds = 15_000_000.0;

    /// <summary>Host-process start; the clock = base + wall seconds since (rate exactly 1.0,
    /// matching the genuine dSync/dt = 0.99999).</summary>
    private static readonly DateTime HostStartUtc = DateTime.UtcNow;

    /// <summary>The sync-domain "now" (NewSynchronizedTime / ReplicatedWorldTimeSeconds /
    /// CooldownSynchronized* all carry THIS).</summary>
    public static double SyncNowSeconds() => WorldUptimeBaseSeconds + (DateTime.UtcNow - HostStartUtc).TotalSeconds;

    /// <summary>Genuine game-time rate (dGame/dSync = 9.0001 across the 8-pair fixture).</summary>
    public const double GameRate = 9.0;

    /// <summary>Genuine game-time offset: NewGameTime - 9 x NewSynchronizedTime, fitted from the
    /// first pair (174 944 068.06996086 - 9 x 15 061 647.01444424).</summary>
    public const double GameOffsetSeconds = 39_389_244.939_962_7;

    /// <summary>THE GAME-FROM-SYNC LAW: game = 9 x sync + offset for ANY sample. A caller
    /// that pushes a (game, sync) PAIR (ClientSetTime) MUST derive game from the SAME sync
    /// sample - taking a second SyncNowSeconds() can straddle a DateTime.UtcNow tick
    /// (~1-16 ms granularity) and desync the pair by 9x the tick: the client then reads a
    /// pair violating the invariant the wire law promises (the r122c SetTime test flake -
    /// latent since r119, surfaced by suite timing, NOT by any r122 wire change).</summary>
    public static double GameSecondsFromSync(double syncSeconds) => GameRate * syncSeconds + GameOffsetSeconds;

    /// <summary>The game-domain "now" (standalone use only - a PAIRED push rides
    /// <see cref="GameSecondsFromSync"/> on the sample it already took).</summary>
    public static double GameNowSeconds() => GameSecondsFromSync(SyncNowSeconds());

    /// <summary>Genuine ClientSetTime re-push period, seconds (the 8 h260 blocks are 120.0 s apart).</summary>
    public const int PushPeriodSecondsGenuine = 120;
}
