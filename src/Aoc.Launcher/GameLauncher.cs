using System.Diagnostics;

namespace Aoc.Launcher;

/// <summary>
/// Launches the game client (AOCClient.exe) with the tether port and
/// EAC bypass env vars. Port of launcher_main.cpp launch_game().
/// </summary>
public sealed class GameLauncher
{
    public const string AntiCheat   = "EOS_USE_ANTICHEATCLIENTNULL";
    public const string ExitOnError = "EOS_ANTICHEAT_BOOTSTRAPPER_IMMEDIATE_EXIT_ON_ERROR";
    
    // The launcher configuration containing server host, tether port, and executable paths.
    private readonly LauncherConfig _config;

    /// <summary>
    /// Create a GameLauncher with the given configuration.
    /// </summary>
    /// <param name="config">The launcher configuration.</param>
    public GameLauncher(LauncherConfig config) => _config = config;

    // The explicitly selected game executable path (overrides _config.GameExecutables).
    public string? SelectedExe { get; set; }

    /// <summary>
    /// Launch the game client for the specified version with the tether port and EAC bypass environment variables.
    /// </summary>
    /// <param name="version">The version key to look up in GameExecutables (default "original").</param>
    /// <returns>True if the process started successfully; false if the executable is missing or failed to start.</returns>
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
        
        // 
        if (_config.EnableVerboseLogging)
        {
            string filePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), @"AOC\Saved\Config\WindowsClient\Engine.ini");
            
            using StreamWriter outputFile = File.AppendText(filePath);
            
            outputFile.WriteLine("[Core.Log]");

            LogEvents[] logEvents = LauncherConfig.GetAllEvents();

            // block all non-verbose entries
            foreach (LogEvents logEvent in logEvents)
            {
                if(LauncherConfig.VerboseLogSettings.ContainsKey(logEvent)) { continue; }
                outputFile.WriteLine($"{logEvent}={LogLevels.None}");
            }
            
            Console.Error.WriteLine($"Applying Log Setting : {logEvents.Length} Events Disabled");
            
            // add all verbose entries
            foreach (KeyValuePair<LogEvents, LogLevels> setting in LauncherConfig.VerboseLogSettings)
            {
                Console.Error.WriteLine($"Applying Log Setting {setting.Key} = {setting.Value}");
                outputFile.WriteLine($"{setting.Key}={setting.Value}");
            }
        }
        
        string args = $"-LauncherTetherPort={_config.TetherPort}";
        
        if (!string.IsNullOrWhiteSpace(_config.ClientExtraArgs))
        {
            args += " " + _config.ClientExtraArgs;
        }

        ProcessStartInfo startInfo = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = Path.GetDirectoryName(exe) ?? ".",
            UseShellExecute = false,
            EnvironmentVariables =
            {
                // EAC bypass: tell the EOS SDK to use the null anti-cheat stub.
                [AntiCheat] = "1",
                [ExitOnError] = "0"
            }
        };

        Console.WriteLine("Launching: {0} {1}", exe, args);
        
        using Process? proc = Process.Start(startInfo);
        
        if (proc == null)
        {
            Console.Error.WriteLine("Failed to start process.");
            return false;
        }

        Console.WriteLine("Game client started (PID {0}).", proc.Id);
        
        return true;
    }
}
