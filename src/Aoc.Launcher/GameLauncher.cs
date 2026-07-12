using System.Diagnostics;

namespace Aoc.Launcher;

/// <summary>Launches the game client (AOCClient.exe) with the tether port and
/// EAC bypass env vars.  Port of launcher_main.cpp launch_game().</summary>
public sealed class GameLauncher
{
    private readonly LauncherConfig _config;

    public GameLauncher(LauncherConfig config) => _config = config;

    public string? SelectedExe { get; set; }

    public bool Launch(string version = "original")
    {
        string? exe = SelectedExe ?? _config.GameExecutables.GetValueOrDefault(version);
        if (string.IsNullOrWhiteSpace(exe))
        {
            Console.Error.WriteLine("No game executable configured for version '{0}'.", version);
            return false;
        }

        if (!File.Exists(exe))
        {
            Console.Error.WriteLine("Executable not found: {0}", exe);
            return false;
        }

        string args = $"-LauncherTetherPort={_config.TetherPort}";
        if (!string.IsNullOrWhiteSpace(_config.ClientExtraArgs))
        {
            args += " " + _config.ClientExtraArgs;
        }

        ProcessStartInfo psi = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = Path.GetDirectoryName(exe) ?? ".",
            UseShellExecute = false,
            EnvironmentVariables =
            {
                // EAC bypass: tell the EOS SDK to use the null anti-cheat stub.
                ["EOS_USE_ANTICHEATCLIENTNULL"] = "1",
                ["EOS_ANTICHEAT_BOOTSTRAPPER_IMMEDIATE_EXIT_ON_ERROR"] = "0"
            }
        };

        Console.WriteLine("Launching: {0} {1}", exe, args);
        using var proc = Process.Start(psi);
        if (proc == null)
        {
            Console.Error.WriteLine("Failed to start process.");
            return false;
        }

        Console.WriteLine("Game client started (PID {0}).", proc.Id);
        return true;
    }
}
