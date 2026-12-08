using System.Diagnostics;

namespace Aoc.Launcher
{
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
        
            string engineIniFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), @"AOC\Saved\Config\WindowsClient\Engine.ini");

            //
            SetLogEvents(engineIniFilePath);
            
            // watermark removal testing
            //AddIniSection(engineIniFilePath, "ConsoleVariables" "Feature.Watermark.Show=0");
            //AddIniSection(engineIniFilePath, "CoreRedirects", "+ClassRedirects=(OldName=\"/Game/UI/Widgets/WBP_HUD_NDA_Display.WBP_HUD_NDA_Display_C\",NewName=\"/Script/UMG.UserWidget\")", "+ClassRedirects=(OldName=\"/Game/UI/Widgets/HUD/WBP_WatermarkWidget.WBP_WatermarkWidget_C\",NewName=\"/Script/UMG.UserWidget\")");
            
            string args = $"-LauncherTetherPort={_config.TetherPort}";

            // r107g (RUN G probe, PARKED): passes -PLAYERNAME=<name> when AOC_PLAYERNAME is
            // set. CAVEAT (IDA 2026-11-26): the literal "PLAYERNAME=" does NOT exist in
            // AOCClient-Win64-Shipping.exe, so this build likely never parses the option -
            // kept env-gated as a diagnostic only; the default path is unchanged. The
            // nameplate trace (docs/RUNBOOK-trace-r107n-nameplate.md) is the live track.
            string? playerName = Environment.GetEnvironmentVariable("AOC_PLAYERNAME");
            if (!string.IsNullOrWhiteSpace(playerName))
            {
                args += $" -PLAYERNAME={playerName}";
            }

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

        /// <summary>
        /// 
        /// </summary>
        /// <param name="filePath"></param>
        /// <param name="header"></param>
        /// <param name="consoleVars"></param>
        private static void AddIniSection(string filePath, string header, params string[] consoleVars)
        {
            if(consoleVars is not { Length: > 0 }) { return; }
            
            using StreamWriter outputFile = File.AppendText(filePath);
            outputFile.WriteLine($"[{header}]");
            foreach (string consoleVar in consoleVars)
            {
                outputFile.WriteLine(consoleVar);
            }
            outputFile.Close();
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="filePath"></param>
        private void SetLogEvents(string filePath)
        {
            if (!_config.EnableVerboseLogging) return;
            
            using StreamWriter outputFile = File.AppendText(filePath);
            
            outputFile.WriteLine("[Core.Log]");

            LogEvents[] logEvents = LauncherConfig.GetAllEvents();

            // set logging state
            foreach (LogEvents logEvent in logEvents)
            {
                if (_config.EnableTargetedLogging)
                {
                    outputFile.WriteLine(
                        LauncherConfig.TargetedLogSettings.TryGetValue(logEvent, out LogLevels logSetting)
                            ? $"{logEvent}={logSetting}"
                            : $"{logEvent}={LogLevels.None}");
                }
                else if (_config.EnableVerboseLogging)
                {
                    outputFile.WriteLine($"{logEvent}={LogLevels.VeryVerbose}");
                }
            }
            
            outputFile.Close();
        }
    }
}
