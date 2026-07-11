// Aoc.Launcher — console/game-launcher entry point.
//
// Usage:
//   launcher login <user> <pass>     Test credentials against the emulator.
//   launcher launch [version]        Launch the game client.
//   launcher launch --auto u:p [ver] Login then launch (user:password).
//   launcher list                    Show configured game versions.
//
// Port of the C++ Win32 launcher (launcher_main.cpp) auth + launch flow,
// without the GUI.  The WinForms GUI (Aoc.Launcher.Gui) wraps this project.

using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Aoc.Launcher;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var config = new LauncherConfig();
        var launcher = new GameLauncher(config);

        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        return args[0] switch
        {
            "login"  => await Login(args),
            "launch" => await Launch(args, config, launcher),
            "list"   => ListVersions(config),
            _        => PrintUsage(),
        };
    }

    private static int PrintUsage()
    {
        Console.WriteLine("""
Aoc.Launcher — Ashes of Creation emulator game launcher

Usage:
  launcher login <username> <password>     Authenticate with the emulator
  launcher launch [version]                Launch game client (version: original|prod|ptr)
  launcher launch --auto user:pass [ver]   Auto-login then launch
  launcher list                            Show configured game executables
""");
        return 0;
    }

    private static async Task<int> Login(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: launcher login <username> <password>");
            return 1;
        }

        var config = new LauncherConfig();
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        try
        {
            var response = await http.PostAsJsonAsync(config.AuthEndpoint,
                new { username = args[1], password = args[2] });
            if (!response.IsSuccessStatusCode)
            {
                Console.Error.WriteLine("Login failed (HTTP {0}).", (int)response.StatusCode);
                return 1;
            }
            var result = await response.Content.ReadFromJsonAsync<AuthResponse>();
            if (result?.access_token != null)
            {
                Console.WriteLine("Login successful. Token: {0}...", result.access_token[..Math.Min(24, result.access_token.Length)]);
                return 0;
            }
            Console.Error.WriteLine("Login failed: no token in response.");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Login error: {0}", ex.Message);
            return 1;
        }
    }

    private static async Task<int> Launch(string[] args, LauncherConfig config, GameLauncher launcher)
    {
        string? version = "original";
        bool autoLogin = false;
        string? userPass = null;

        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--auto" && i + 1 < args.Length)
            {
                autoLogin = true;
                userPass = args[++i];
            }
            else if (!args[i].StartsWith('-'))
            {
                version = args[i];
            }
        }

        if (autoLogin && userPass != null)
        {
            var parts = userPass.Split(':', 2);
            if (parts.Length != 2)
            {
                Console.Error.WriteLine("Auto-login format: user:password");
                return 1;
            }
            Console.WriteLine("Authenticating as '{0}'...", parts[0]);
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            try
            {
                var resp = await http.PostAsJsonAsync(config.AuthEndpoint,
                    new { username = parts[0], password = parts[1] });
                if (!resp.IsSuccessStatusCode)
                {
                    Console.Error.WriteLine("Auto-login failed (HTTP {0}).", (int)resp.StatusCode);
                    return 1;
                }
                Console.WriteLine("Authenticated.");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Auto-login error: {0}", ex.Message);
                return 1;
            }
        }

        return launcher.Launch(version) ? 0 : 1;
    }

    private static int ListVersions(LauncherConfig config)
    {
        Console.WriteLine("Configured game versions:");
        foreach (var (key, path) in config.GameExecutables)
        {
            var exists = File.Exists(path) ? "✓" : "✗";
            Console.WriteLine("  {0} [{1}] {2}", exists, key, path);
        }
        return 0;
    }

    private sealed class AuthResponse
    {
        [JsonPropertyName("access_token")]
        public string? access_token { get; set; }
    }
}
