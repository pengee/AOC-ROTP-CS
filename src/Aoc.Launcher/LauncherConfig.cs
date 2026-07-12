// Configuration for Aoc.Launcher: emulator server endpoint, game executable
// paths, and tether port. Mirrors the C++ launcher_main.cpp config/server.json layout.

// ReSharper disable StringLiteralTypo
// ReSharper disable CommentTypo
namespace Aoc.Launcher;

public sealed class LauncherConfig
{
    /// <summary>
    /// Emulator HTTP auth server (Aoc.Server).
    /// </summary>
    public string ServerHost { get; set; } = "127.0.0.1";
    
    public int ServerPort { get; set; } = 5000;

    /// <summary>
    /// UDP tether port the game client connects to (Aoc.Tether).
    /// </summary>
    public int TetherPort { get; set; } = 19021;

    /// <summary>
    /// Extra command-line args passed to the game client.
    /// -gpucrashdebugging
    /// -rhivalidation
    /// -fullcrashdump
    /// -NOSPLASH
    /// </summary>
    public string ClientExtraArgs { get; set; } = "-NOSPLASH";

    /// <summary>
    /// Game executable paths by version key.
    /// </summary>
    public Dictionary<string, string> GameExecutables { get; set; } = new()
    {
        ["original"] = @"D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe",
        ["prod"]     = @"D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe",
        ["ptr"]      = @"D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe",
    };

    public string AuthEndpoint => $"http://{ServerHost}:{ServerPort}/api/v1/auth/login";
    
    public string RegisterEndpoint => $"http://{ServerHost}:{ServerPort}/api/v1/auth/register";
}
