// ReSharper disable UnusedMember.Global
// ReSharper disable InconsistentNaming
// ReSharper disable StringLiteralTypo
// ReSharper disable CommentTypo

namespace Aoc.Launcher;

public enum LogLevels
{
    None,
    Fatal,
    Error,
    Warning,
    Display,
    Log,
    Verbose,
    VeryVerbose
}

public enum LogEvents
{
    LogNet,
    LogCore,
    LogOnline,
    LogMaterial,
    LogNetTraffic,
    LogNetLifecycle,
    LogLoadingScreen,
    LogStreaming,
    LogRenderer,
    LogRHI,
    LogSlate,
    LogStaticMesh,
    LogAoC_ModularAppearance,
    LogShaderLibrary,
    LogAoC_UI,
    LogCloudServicesTesting,
    LogConsoleManager,
    LogFilePackageStore,
    LogPakFile,
    LogAudio,
    LogPluginManager,
    LogD3D12RHI,
    LogConfig,
    LogMemory,
    LogStreamlineRHI
}

/// <summary>
/// Launcher configuration: server host/port, tether port, client args, and game executable paths.
/// Loaded from server.json or defaults to localhost with standard emulator ports.
/// </summary>
public sealed class LauncherConfig
{
    /// <summary>
    /// Emulator HTTP auth server (Aoc.Server).
    /// </summary>
    public string ServerHost { get; set; } = "127.0.0.1";

    // The emulator HTTP port for launcher REST login (default 5000).
    public int ServerPort { get; set; } = 5000;

    /// <summary>
    /// UDP tether port the game client connects to (Aoc.Tether).
    /// </summary>
    public int TetherPort { get; set; } = 19021;

    public bool EnableVerboseLogging = true;

    public static readonly Dictionary<LogEvents, LogLevels> VerboseLogSettings = new()
    {
        { LogEvents.LogNet, LogLevels.VeryVerbose },
        { LogEvents.LogNetTraffic, LogLevels.VeryVerbose },
        //{ LogEvents.LogNetLifecycle, LogLevels.VeryVerbose },
        { LogEvents.LogOnline, LogLevels.VeryVerbose },
    };

    /// <summary>
    /// Extra command-line args passed to the game client.
    /// -gpucrashdebugging
    /// -rhivalidation
    /// -fullcrashdump
    /// -NOSPLASH
    /// -LogCmds=" , " ### DOES NOT WORK! ###
    /// </summary>
    public string ClientExtraArgs { get; set; } = "-NOSPLASH";

    public static LogEvents[] GetAllEvents() => Enum.GetValues(typeof(LogEvents)).Cast<LogEvents>().ToArray();

    /// <summary>
    /// Game executable paths by version key.
    /// </summary>
    public Dictionary<string, string> GameExecutables { get; set; } = new()
    {
        ["original"] = @"D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe",
        ["prod"]     = @"D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe",
        ["ptr"]      = @"D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe",
    };

    // Derived endpoint for launcher REST auth login.
    public string AuthEndpoint => $"http://{ServerHost}:{ServerPort}/api/v1/auth/login";

    // Derived endpoint for launcher REST user registration.
    public string RegisterEndpoint => $"http://{ServerHost}:{ServerPort}/api/v1/auth/register";
}
