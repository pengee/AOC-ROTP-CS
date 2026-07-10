using System;
using System.Text.Json;
using Aoc.Services.Auth;
using Xunit;

namespace Aoc.Services.Tests.Auth;

public sealed class AuthEmulatorTests
{
    private static string B64UrlDecode(string s)
    {
        string b = s.Replace('-', '+').Replace('_', '/');
        while (b.Length % 4 != 0) b += "=";
        return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b));
    }

    [Fact]
    public void GenerateJwt_IsThreePart_Hs256()
    {
        var emu = new AuthEmulator();
        string jwt = emu.GenerateJwt("auth");
        string[] parts = jwt.Split('.');
        Assert.Equal(3, parts.Length);

        using var header = JsonDocument.Parse(B64UrlDecode(parts[0]));
        Assert.Equal("HS256", header.RootElement.GetProperty("alg").GetString());
        Assert.Equal("JWT", header.RootElement.GetProperty("typ").GetString());
    }

    [Fact]
    public void GenerateJwt_ExpMinusIat_EqualsLifetime()
    {
        var emu = new AuthEmulator();
        string jwt = emu.GenerateJwt("auth");
        string[] parts = jwt.Split('.');
        string decoded = B64UrlDecode(parts[1]);
        using var payload = JsonDocument.Parse(decoded);
        long exp = payload.RootElement.GetProperty("exp").GetInt64();
        long iat = payload.RootElement.GetProperty("iat").GetInt64();
        Assert.Equal(AuthEmulator.JwtLifetimeSeconds, exp - iat);
    }

    [Fact]
    public void BuildAuthBeginReply_Success_WithEmuTag()
    {
        var emu = new AuthEmulator();
        var reply = emu.BuildAuthBeginReply();
        Assert.Equal(IcsAuth.AuthResultCode.Success, reply.ResultCode);
        Assert.False(string.IsNullOrEmpty(reply.AuthToken));
        Assert.True(reply.SystemData.Tags.ContainsKey("emu"));
        Assert.Equal("true", reply.SystemData.Tags["emu"]);
    }

    [Fact]
    public void BuildSteamReply_Success_WithTokens()
    {
        var emu = new AuthEmulator();
        var reply = emu.BuildSteamReply();
        Assert.Equal(IcsAuth.AuthResultCode.Success, reply.ResultCode);
        Assert.False(string.IsNullOrEmpty(reply.AuthToken));
        Assert.False(string.IsNullOrEmpty(reply.OauthAuthToken));
    }

    [Fact]
    public void RandomHex_LengthAndChars()
    {
        var emu = new AuthEmulator();
        string h = emu.RandomHex(32);
        Assert.Equal(32, h.Length);
        Assert.All(h, c => Assert.Contains(c, "0123456789abcdef"));
    }
}
