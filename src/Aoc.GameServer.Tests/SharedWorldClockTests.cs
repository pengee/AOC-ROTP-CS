// r119 SHARED WORLD CLOCK oracles: the constants in World/SharedWorldClock.cs are fitted from the
// EIGHT genuine ClientSetTime (h260) blocks excavated from AOC-ROTP/fixtures/replay_data.bin
// (packets 23/5128/8807/12400/15994/19587/23179/26773, all at bunch bit 252). These tests re-assert
// the fit against the table itself, so the law-form can never silently drift from the capture.

using Aoc.GameServer;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Xunit;

namespace Aoc.GameServer.Tests;

public class SharedWorldClockTests
{
    // The genuine 8-pair table (NewGameTime, NewSynchronizedTime) - bit-extracted from the fixture.
    private static readonly (double Game, double Sync, int TsMs)[] Genuine =
    [
        (174_944_068.06996086, 15_061_647.01444424, 3_779),
        (174_945_148.20712885, 15_061_766.97118878, 123_801),
        (174_946_228.40641713, 15_061_887.04921773, 243_817),
        (174_947_307.96832260, 15_062_006.95558244, 363_799),
        (174_948_388.14635864, 15_062_127.02650694, 483_801),
        (174_949_468.36466320, 15_062_247.04512463, 603_815),
        (174_950_548.20087406, 15_062_367.02703158, 723_801),
        (174_951_628.40122792, 15_062_487.04183547, 843_808),
    ];

    [Fact]
    public void Genuine_Push_Period_Is_120_Seconds_r119()
    {
        // The 8 pushes are 120.0 s apart EXACTLY (dt ms: 120022/120016/119982/120002/120014/119986/120007).
        for (int i = 1; i < Genuine.Length; i++)
        {
            double dt = (Genuine[i].TsMs - Genuine[i - 1].TsMs) / 1000.0;
            Assert.InRange(dt, 119.9, 120.1);
        }
        Assert.Equal(120, SharedWorldClock.PushPeriodSecondsGenuine);
    }

    [Fact]
    public void Genuine_Sync_Runs_At_Exactly_Wall_Rate_One_r119()
    {
        double dSync = Genuine[^1].Sync - Genuine[0].Sync;       // 840.0274 s
        double dWall = (Genuine[^1].TsMs - Genuine[0].TsMs) / 1000.0;
        Assert.Equal(1.0, dSync / dWall, 3);
    }

    [Fact]
    public void Genuine_GameTime_Is_9x_Sync_Plus_Fitted_Offset_r119()
    {
        // game = 9.0 x sync + 39,389,244.94 fits ALL 8 pairs within +-0.6 s (the genuine game
        // clock is its own simulation-time accumulator: mean rate 8.9998/s, sub-second skew vs
        // the sync read - the LAW is 9x + offset, the skew is wire noise we do not model).
        foreach ((double game, double sync, _) in Genuine)
        {
            Assert.True(Math.Abs(game - (9.0 * sync + 39_389_244.939_962_7)) < 1.0,
                $"pair fit failed: game={game} sync={sync}");
        }
        Assert.Equal(9.0, SharedWorldClock.GameRate, 4);
        Assert.True(Math.Abs(SharedWorldClock.GameOffsetSeconds - 39_389_244.939_962_7) < 1e-6);
    }

    [Fact]
    public void Shared_Clock_Now_Is_Genuine_Scale_Monotonic_And_Matches_The_Law()
    {
        double before = SharedWorldClock.SyncNowSeconds();
        double game = SharedWorldClock.GameNowSeconds();
        double after = SharedWorldClock.SyncNowSeconds();

        Assert.InRange(before, 14_000_000.0, 16_000_000.0);   // same order as the genuine 15.06e6
        Assert.True(after >= before);
        // The game double and the sync double must ride the SAME law (the whole point: one clock).
        Assert.True(Math.Abs(game - (SharedWorldClock.GameRate * before + SharedWorldClock.GameOffsetSeconds)) < 0.1);

        // The cooldown 'world' rung and the h260 sync double resolve to the SAME clock (r119).
        string? prior = Environment.GetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK");
        try
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", null);
            double cooldownNow = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.InRange(cooldownNow, before - 0.5, after + 0.5);
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", prior);
        }
    }
}
