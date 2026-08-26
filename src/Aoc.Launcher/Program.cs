using System.Text.Json.Serialization;
using System.Net.Http.Json;

namespace Aoc.Launcher
{
    /// <summary>
    /// Console entry point for the Aoc.Launcher. Handles CLI commands: login, launch, list.
    /// Port of the C++ Win32 launcher auth + launch flow without the GUI.
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// Deserialized response from the emulator auth login endpoint.
        /// </summary>
        private sealed class AuthResponse
        {
            // The JWT access token returned on successful login.
            [JsonPropertyName("access_token")]
            public string? access_token { get; set; }
        }
    
        /// <summary>
        /// Main entry point. Parses CLI args and dispatches to login/launch/list/usage.
        /// </summary>
        /// <param name="args">Command-line arguments (first arg is the command).</param>
        /// <returns>Exit code: 0 for success, 1 for errors or usage display.</returns>
        public static async Task<int> Main(string[] args)
        {
            LauncherConfig config = new LauncherConfig();
            GameLauncher launcher = new GameLauncher(config);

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

        /// <summary>Print the usage/help text to stdout.</summary>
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

        /// <summary>
        /// Authenticate with the emulator server using the provided username and password.
        /// Sends a POST to the auth endpoint and prints the access token on success.
        /// </summary>
        /// <param name="args">CLI args: ["login", username, password].</param>
        /// <returns>Exit code 0 on success, 1 on failure.</returns>
        private static async Task<int> Login(IReadOnlyList<string> args)
        {
            if (args.Count < 3)
            {
                await Console.Error.WriteLineAsync("Usage: launcher login <username> <password>");
                return 1;
            }

            LauncherConfig config = new LauncherConfig();
        
            using HttpClient http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(10);
        
            try
            {
                HttpResponseMessage response = await http.PostAsJsonAsync(config.AuthEndpoint, new { username = args[1], password = args[2] });
            
                if (!response.IsSuccessStatusCode)
                {
                    Console.Error.WriteLine("Login failed (HTTP {0}).", (int) response.StatusCode);
                    return 1;
                }
            
                AuthResponse? result = await response.Content.ReadFromJsonAsync<AuthResponse>();
            
                if (result?.access_token != null)
                {
                    Console.WriteLine("Login successful. Token: {0}...", result.access_token[..Math.Min(24, result.access_token.Length)]);
                    return 0;
                }
            
                await Console.Error.WriteLineAsync("Login failed: no token in response.");
                return 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Login error: {0}", ex.Message);
                return 1;
            }
        }

        /// <summary>
        /// Launch the game client, optionally performing auto-login first.
        /// Parses --auto user:pass flag and version argument from CLI args.
        /// </summary>
        /// <param name="args">CLI args: ["launch", "--auto", "user:pass", "version"].</param>
        /// <param name="config">The launcher configuration.</param>
        /// <param name="launcher">The GameLauncher instance to start the process.</param>
        /// <returns>Exit code 0 on success, 1 on failure.</returns>
        private static async Task<int> Launch(IReadOnlyList<string> args, LauncherConfig config, GameLauncher launcher)
        {
            string? version = "original";
            bool autoLogin = false;
            string? userPass = null;

            for (int i = 1; i < args.Count; i++)
            {
                if (args[i] == "--auto" && i + 1 < args.Count)
                {
                    autoLogin = true;
                    userPass = args[++i];
                }
                else if (!args[i].StartsWith('-'))
                {
                    version = args[i];
                }
            }

            if (!autoLogin || userPass == null)
            {
                return launcher.Launch(version) ? 0 : 1;
            }
        
            string[] parts = userPass.Split(':', 2);
            if (parts.Length != 2)
            {
                await Console.Error.WriteLineAsync("Auto-login format: user:password");
                return 1;
            }
            Console.WriteLine("Authenticating as '{0}'...", parts[0]);
        
            using HttpClient http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(10);
        
            try
            {
                HttpResponseMessage resp = await http.PostAsJsonAsync(config.AuthEndpoint,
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

            return launcher.Launch(version) ? 0 : 1;
        }

        /// <summary>
        /// List all configured game versions and whether their executables exist on disk.
        /// </summary>
        /// <param name="config">The launcher configuration with GameExecutables.</param>
        /// <returns>Always returns 0.</returns>
        private static int ListVersions(LauncherConfig config)
        {
            Console.WriteLine("Configured game versions:");
            foreach ((string key, string path) in config.GameExecutables)
            {
                string exists = File.Exists(path) ? "✓" : "✗";
                Console.WriteLine("  {0} [{1}] {2}", exists, key, path);
            }
            return 0;
        }
    }
}
