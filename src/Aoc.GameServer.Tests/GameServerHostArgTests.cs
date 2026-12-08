// r114b TESTS: the shared CLI-arg lookup (GameServerHost.FindArgValue). The r114 calibration run
// showed the pair-only lookup ("NAME value") silently ignoring the natural single-token spelling
// "NAME=value" - both spellings must resolve, precedence "NAME value" pair wins when both appear,
// and a bare trailing NAME (no value) = not found (caller falls back to env/default).

using Aoc.GameServer.Protocol.Emit;
using Xunit;

namespace Aoc.GameServer.Tests;

public class GameServerHostArgTests
{
    [Fact]
    public void FindArgValue_Pair_Form_Single_Token_Form_And_Edge_Cases_r114b()
    {
        // Pair form (the historical spelling).
        Assert.Equal("TRUE", GameServerHost.FindArgValue(["app.dll", "AOC_CH77_GENERATIVE", "TRUE"], "AOC_CH77_GENERATIVE"));

        // Single-token form (r114b - the copy-paste spelling the calibration run needed).
        Assert.Equal("622860", GameServerHost.FindArgValue(["app.dll", "AOC_CH77_COOLDOWN_EPOCH_OFFSET=622860"], "AOC_CH77_COOLDOWN_EPOCH_OFFSET"));

        // A value containing '=' survives whole.
        Assert.Equal("a=b", GameServerHost.FindArgValue(["X=y", "K=a=b"], "K"));

        // Exact case-sensitive names; near-misses do not match.
        Assert.Null(GameServerHost.FindArgValue(["aoc_ch77_generative", "1"], "AOC_CH77_GENERATIVE"));
        Assert.Null(GameServerHost.FindArgValue(["AOC_CH77_GENERATIVEX=TRUE"], "AOC_CH77_GENERATIVE"));

        // Bare trailing NAME (no value) = not found (env/default fallback).
        Assert.Null(GameServerHost.FindArgValue(["app.dll", "AOC_CH77_GENERATIVE"], "AOC_CH77_GENERATIVE"));

        // First occurrence wins (both spellings), scanning left to right.
        Assert.Equal("5", GameServerHost.FindArgValue(["K=5", "K", "6"], "K"));

        // A quoted expression stays opaque - the CALLER's numeric parse rejects it (the r114
        // placeholder incident); the lookup's contract is the raw string.
        Assert.Equal("\"9644*60-60\"", GameServerHost.FindArgValue(["AOC_CH77_COOLDOWN_EPOCH_OFFSET=\"9644*60-60\""], "AOC_CH77_COOLDOWN_EPOCH_OFFSET"));
    }

    [Fact]
    public void EffectiveSettingsLine_Reflects_The_Resolved_Knobs_r114c()
    {
        // Default resolution (no CLI in-process, env clean).
        Environment.SetEnvironmentVariable("AOC_CH77_GENERATIVE", null);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_SECONDS", null);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", null);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_KEY", null);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_EPOCH_OFFSET", null);
        string line = GameplayCooldownReplyEmitter.EffectiveSettingsLine();
        Assert.Contains("EFFECTIVE COOLDOWN:", line);
        Assert.Contains("GENERATIVE=True", line);   // r120: G2-4 flipped the gate default ON
        Assert.Contains("SECONDS=8.0", line);
        Assert.Contains("CLOCK=world", line);   // r119: one-clock law is the default
        Assert.Contains("KEY=abilityId", line);
        Assert.Contains("EPOCH_OFFSET=0", line);

        // Env fallback still flows into the resolved line (leaks become visible).
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_SECONDS", "60");
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_EPOCH_OFFSET", "622860");
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_KEY", "guid");
        line = GameplayCooldownReplyEmitter.EffectiveSettingsLine();
        Assert.Contains("SECONDS=60.0", line);
        Assert.Contains("EPOCH_OFFSET=622860", line);
        Assert.Contains("KEY=guid", line);

        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_SECONDS", null);   // leave the env clean
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_EPOCH_OFFSET", null);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_KEY", null);
    }

    [Fact]
    public void SetTimePushSeconds_Defaults_To_Genuine_120_And_The_Knob_Overrides_r119()
    {
        // r118 introduced the knob (default off); r119 the excavation found the genuine period is
        // 120.0 s EXACTLY (the 8 h260 pushes are 120 s apart), so the UNSET default is now 120.
        // An explicit positive int overrides (faster re-anchor for testing); 0/negative disables.
        string? prior = Environment.GetEnvironmentVariable("AOC_SETTIME_PUSH_SECONDS");
        try
        {
            Environment.SetEnvironmentVariable("AOC_SETTIME_PUSH_SECONDS", null);
            Assert.Equal(120, PcPostOpenPropertyEmitter.PushIntervalSeconds());   // r119 genuine default
            Environment.SetEnvironmentVariable("AOC_SETTIME_PUSH_SECONDS", "10");
            Assert.Equal(10, PcPostOpenPropertyEmitter.PushIntervalSeconds());
            Environment.SetEnvironmentVariable("AOC_SETTIME_PUSH_SECONDS", "0");
            Assert.Equal(0, PcPostOpenPropertyEmitter.PushIntervalSeconds());      // explicit off
            Environment.SetEnvironmentVariable("AOC_SETTIME_PUSH_SECONDS", "-5");
            Assert.Equal(0, PcPostOpenPropertyEmitter.PushIntervalSeconds());      // negative = off
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOC_SETTIME_PUSH_SECONDS", prior);
        }
    }
}
