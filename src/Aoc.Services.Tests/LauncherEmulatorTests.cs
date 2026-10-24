using Aoc.Services.Launcher;
using IcsLauncher;
using Xunit;

namespace Aoc.Services.Tests.Launcher
{
    /// <summary>
    /// Tests for LauncherEmulator: connection infos reply with default/custom args and tether port,
    /// NDA signed reply, and patch reply V1 error code.
    /// </summary>
    public sealed class LauncherEmulatorTests
    {
        /// <summary>
        /// Verifies that BuildConnectionInfosReply produces a success reply with the default
        /// game server address (127.0.0.1:7777) and the default tether port (19021).
        /// </summary>
        [Fact]
        public void BuildConnectionInfosReply_Args_AreIpAndPort_AndTetherPort()
        {
            LauncherEmulator emulator = new LauncherEmulator();
            GetGameClientConnectionInfosReply reply = emulator.BuildConnectionInfosReply();
            Assert.Equal(LauncherResultCode.Success, reply.ResultCode);
            // delivery, the LauncherFeatures.GetFeatureLaunchCommand default).
            Assert.Equal("127.0.0.1:7777 -LauncherTetherPort=19021", reply.Infos.Arguments);
        }

        /// <summary>
        /// Verifies that a custom Config overrides IP, port, and extra arguments while still appending the tether port.
        /// </summary>
        [Fact]
        public void BuildConnectionInfosReply_WithExtraArgs_AndTetherPort()
        {
            LauncherEmulator.Config config = new LauncherEmulator.Config
            {
                GameServerIp = "10.0.0.5",
                GameServerPort = 9000,
                Arguments = "-custom",
            };
            LauncherEmulator emulator = new LauncherEmulator(config);
            GetGameClientConnectionInfosReply reply = emulator.BuildConnectionInfosReply();
            Assert.Equal("10.0.0.5:9000 -custom -LauncherTetherPort=19021", reply.Infos.Arguments);
        }

        /// <summary>
        /// Verifies that setting TetherPort on the emulator instance updates the tether port argument in the reply.
        /// </summary>
        [Fact]
        public void BuildConnectionInfosReply_UsesConfiguredTetherPort()
        {
            LauncherEmulator emulator = new LauncherEmulator
            {
                TetherPort = 54321,
            };
            GetGameClientConnectionInfosReply reply = emulator.BuildConnectionInfosReply();
            Assert.Contains("-LauncherTetherPort=54321", reply.Infos.Arguments);
        }

        /// <summary>
        /// Verifies that BuildIsNdaSignedReply returns success with IsSigned=true and an "emu" tag.
        /// </summary>
        [Fact]
        public void BuildIsNdaSignedReply_IsSigned()
        {
            LauncherEmulator emulator = new LauncherEmulator();
            IsNdaSignedReply reply = emulator.BuildIsNdaSignedReply();
            Assert.Equal(LauncherResultCode.Success, reply.ResultCode);
            Assert.True(reply.IsSigned);
            Assert.Equal("true", reply.SystemData.Tags["emu"]);
        }

        /// <summary>
        /// Verifies that BuildPatchReplyV1 returns the expected error code for no available patch.
        /// </summary>
        [Fact]
        public void BuildPatchReplyV1_NoPatchToTargetVersion()
        {
            LauncherEmulator emulator = new LauncherEmulator();
            GetGamePatchToLatestVersionReply reply = emulator.BuildPatchReplyV1();
            Assert.Equal(LauncherResultCode.ErrorNoPatchToTargetVersion, reply.ResultCode);
        }
    }
}
