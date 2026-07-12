# DOX — Aoc.Launcher (+ Aoc.Launcher.Gui)

## Purpose

Client launcher that starts `AOCClient.exe` with the correct tether port, auth tokens, and EAC bypass environment variables. Two entry points: a console app (`Aoc.Launcher`) and a WinForms GUI (`Aoc.Launcher.Gui`). Neither is the real Intrepid launcher — these are convenience tools for starting the real client against the emulator.

## Ownership

### Aoc.Launcher

- `Program.cs` — CLI entry: `login`, `launch`, `launch --auto`, `list` commands
- `GameLauncher.cs` — Builds `AOCClient.exe` process with `LauncherTetherPort=<port>`, sets EAC bypass env vars
- `LauncherConfig.cs` — Server host, ports, client extra args, executable paths dictionary

### Aoc.Launcher.Gui

- `Program.cs` — STAThread entry: `Application.Run(new MainForm())`
- `MainForm.cs` — Dark-theme launcher GUI (540x540): auth, version tabs, launch button

## Local Contracts

- **Console + WinForms share `Aoc.Launcher` project as a dependency.** `Aoc.Launcher.Gui` references `Aoc.Launcher` for `GameLauncher` and `LauncherConfig`. Keep business logic in `Aoc.Launcher`; keep GUI-only code in `Aoc.Launcher.Gui`.
- **`LauncherConfig` is for emulator-side config** (server host/ports, client exe path). Client-side args passed to AOCClient.exe live in `GameLauncher`.
- **EAC bypass vars** (`-eac_launcher -noEAC`) are set in `GameLauncher`, not in config.
- **Do not add gRPC or tether logic** to the launcher — those belong in `Aoc.Services`/`Aoc.Tether`.

## Work Guidance

- The launcher is a development convenience, not a production component. Keep it minimal.
- The real Intrepid launcher flow is documented in the root `AGENTS.md` — this emulator launcher mirrors only the launch-wiring part, not the auth/Steam flow.

## Verification

```
dotnet build src/Aoc.Launcher
dotnet build src/Aoc.Launcher.Gui
```

## Child DOX Index

None. Two small projects sharing a single DOX.
