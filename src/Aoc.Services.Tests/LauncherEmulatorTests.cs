using Xunit;

namespace Aoc.Services.Tests.Launcher;

public sealed class LauncherEmulatorTests
{
    [Fact]
    public void BuildConnectionInfosReply_Args_AreIpAndPort_AndTetherPort()
    {
        var emu = new Aoc.Services.Launcher.LauncherEmulator();
        var reply = emu.BuildConnectionInfosReply();
        Assert.Equal(IcsLauncher.LauncherResultCode.Success, reply.ResultCode);
        Assert.Equal("127.0.0.1:7777 -LauncherTetherPort=19021", reply.Infos.Arguments);
    }

    [Fact]
    public void BuildConnectionInfosReply_WithExtraArgs_AndTetherPort()
    {
        var cfg = new Aoc.Services.Launcher.LauncherEmulator.Config
        {
            GameServerIp = "10.0.0.5",
            GameServerPort = 9000,
            Arguments = "-custom",
        };
        var emu = new Aoc.Services.Launcher.LauncherEmulator(cfg);
        var reply = emu.BuildConnectionInfosReply();
        Assert.Equal("10.0.0.5:9000 -custom -LauncherTetherPort=19021", reply.Infos.Arguments);
    }

    [Fact]
    public void BuildConnectionInfosReply_UsesConfiguredTetherPort()
    {
        var emu = new Aoc.Services.Launcher.LauncherEmulator
        {
            TetherPort = 54321,
        };
        var reply = emu.BuildConnectionInfosReply();
        Assert.Contains("-LauncherTetherPort=54321", reply.Infos.Arguments);
    }

    [Fact]
    public void BuildIsNdaSignedReply_IsSigned()
    {
        var emu = new Aoc.Services.Launcher.LauncherEmulator();
        var reply = emu.BuildIsNdaSignedReply();
        Assert.Equal(IcsLauncher.LauncherResultCode.Success, reply.ResultCode);
        Assert.True(reply.IsSigned);
        Assert.Equal("true", reply.SystemData.Tags["emu"]);
    }

    [Fact]
    public void BuildPatchReplyV1_NoPatchToTargetVersion()
    {
        var emu = new Aoc.Services.Launcher.LauncherEmulator();
        var reply = emu.BuildPatchReplyV1();
        Assert.Equal(IcsLauncher.LauncherResultCode.ErrorNoPatchToTargetVersion, reply.ResultCode);
    }
}
