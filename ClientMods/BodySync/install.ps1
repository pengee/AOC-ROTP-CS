<#
.SYNOPSIS
    Installs the BodySync client mod into the UE4SS Mods folder. DELIVERED ONLY - the human runs it.

.DESCRIPTION
    Copies  ClientMods\BodySync\mod\*  ->  <UE4SS>\Mods\BodySync\
    The copied folder contains enabled.txt, which (per UE4SS v4.0.0 Changelog) makes the mod load
    regardless of its mods.txt state - so mods.txt is NOT touched.

    SAFETY CONTRACT:
      * NEVER deletes anything (a pre-existing Mods\BodySync is refused unless -Force, and even then
        files are only OVERWRITTEN, never removed; back up your edited config by hand first).
      * Writes ONLY inside  <UE4SS>\Mods\BodySync\  (path-guarded below).
      * Does not touch UE4SS-settings.ini, mods.txt, the game EXE, or anything else under GameFiles.

.PARAMETER Ue4ssDir
    The ue4ss folder (the one containing UE4SS.dll and Mods\). Default = the known install location.

.PARAMETER Force
    Allow overwriting files in an existing Mods\BodySync folder.

.EXAMPLE
    pwsh -File install.ps1
    pwsh -File install.ps1 -Force
#>
[CmdletBinding()]
param(
    [string] $Ue4ssDir = 'D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\UE4SS',
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$src  = Join-Path $PSScriptRoot 'mod'
$mods = Join-Path $Ue4ssDir 'Mods'
$dst  = Join-Path $mods 'BodySync'

Write-Host '[BodySync-install] source   : ' $src
Write-Host '[BodySync-install] target   : ' $dst

if (-not (Test-Path -LiteralPath $src))  { throw "source folder not found: $src (run from the repo, do not move files around)" }
if (-not (Test-Path -LiteralPath $mods)) { throw "UE4SS Mods folder not found: $mods (is -Ue4ssDir correct?)" }

# Guard: resolved destination must literally live under <Ue4ssDir>\Mods\BodySync
$resolvedMods = (Resolve-Path -LiteralPath $mods).Path
if (-not $dst.StartsWith($resolvedMods + [IO.Path]::DirectorySeparatorChar + 'BodySync', [StringComparison]::OrdinalIgnoreCase)) {
    throw "path guard: refusing to write outside '$resolvedMods\BodySync'"
}

if (Test-Path -LiteralPath $dst) {
    if (-not $Force) {
        Write-Host "[BodySync-install] REFUSED: $dst already exists." -ForegroundColor Yellow
        Write-Host '[BodySync-install] Re-run with -Force to overwrite file contents (nothing is ever deleted).' -ForegroundColor Yellow
        Write-Host '[BodySync-install] NOTE: an existing enabled.txt means the mod is ALREADY active.' -ForegroundColor Yellow
        exit 1
    }
    Write-Host '[BodySync-install] -Force: overwriting files in place (folder itself is never deleted)...'
}

# EXPLICIT structural copy - do NOT use a wildcard Copy-Item here. The 2026-12-20 first
# install used 'Copy-Item $src\* -Recurse' and the tree FLATTENED (main.lua landed at
# Mods\BodySync\main.lua); UE4SS v4 only loads Mods\<mod>\scripts\main.lua and silently
# ignored the flat file - the mod never ran and produced no log lines.
$scriptsDst = Join-Path $dst 'scripts'
New-Item -ItemType Directory -Path $scriptsDst -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $src 'enabled.txt')      -Destination $dst        -Force -ErrorAction Stop
Copy-Item -LiteralPath (Join-Path $src 'scripts\main.lua') -Destination $scriptsDst -Force -ErrorAction Stop

# Self-repair a previous flat install (main.lua sitting at the folder root).
$flat = Join-Path $dst 'main.lua'
if (Test-Path -LiteralPath $flat) {
    Move-Item -LiteralPath $flat -Destination $scriptsDst -Force
    Write-Host '[BodySync-install] self-repaired flat layout: moved main.lua -> scripts\'
}

Write-Host '[BodySync-install] Copied files:'
Get-ChildItem -Recurse -LiteralPath $dst | ForEach-Object { Write-Host '   ' $_.FullName.Substring($dst.Length + 1) }

# Non-mutating environment checks (report only - this script changes NOTHING outside the mod folder)
Write-Host ''
Write-Host '[BodySync-install] PREREQUISITE CHECKS (see README.md "Prerequisite run-card"; this script fixes none of them):'
$proxy = Join-Path $Ue4ssDir '..\dwmapi.dll'
if (Test-Path -LiteralPath $proxy) {
    Write-Host '   [OK]   injection proxy present: ' ((Resolve-Path -LiteralPath $proxy).Path)
} else {
    Write-Host '   [MISS] no dwmapi.dll next to AOCClient.exe - UE4SS will NOT load. The proxy ships renamed' -ForegroundColor Yellow
    Write-Host '          (dwmapi.dll.UE4SS). Renaming it is a HUMAN decision - see README P1.' -ForegroundColor Yellow
}
# P3 check must target the config UE4SS ACTUALLY READS. Verified 2026-12-20: UE4SS v4.0.0 root
# detection points it (and the log) into ue4ss\Game\ - 'ue4ss\UE4SS-settings.ini' is SILENTLY IGNORED.
# Rule: trust the 'Config: <path>' line of the newest UE4SS.log; check every candidate copy otherwise.
# r146 INVERSION (2026-12-21): HookEngineTick MUST be 0. Value 1 arms UE4SS's Lua-on-GT executor =
# the deterministic AV that killed BodySync v1.0.0 (UE4SS.dll+0xB0A64A, READ null+0xC, five ms into
# the first GT worker tick; Debugging/bodysync_gt_av_r146.md). v1.1.0 runs everything on the async
# Lua thread and needs nothing from EngineTick.
$cands = @((Join-Path $Ue4ssDir 'UE4SS-settings.ini'), (Join-Path $Ue4ssDir 'Game\UE4SS-settings.ini'))
$liveLog = Get-ChildItem -LiteralPath $Ue4ssDir -Recurse -Filter 'UE4SS.log' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
$live = $null
if ($liveLog) {
    $m = Select-String -LiteralPath $liveLog.FullName -Pattern 'Config:\s*(.+UE4SS-settings\.ini)' | Select-Object -Last 1
    if ($m) { $live = $m.Matches[0].Groups[1].Value.Trim().Replace('/', '\') }
}
if (-not $live) { $live = Join-Path $Ue4ssDir 'Game\UE4SS-settings.ini' }  # observed default for this install
foreach ($p in ($cands | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -Unique)) {
    $hook = Select-String -LiteralPath $p -Pattern '^\s*HookEngineTick\s*=\s*(\d)' | Select-Object -Last 1
    $val  = if ($hook) { $hook.Matches[0].Groups[1].Value } else { 'absent' }
    $isLive = ($live -and ((Resolve-Path -LiteralPath $p).Path -ieq [IO.Path]::GetFullPath($live)))
    $tag = if ($isLive) { 'LIVE config' } else { 'IGNORED copy' }
    if ($val -eq '0' -and $isLive) {
        Write-Host '   [OK]   HookEngineTick=0 in the LIVE ini (r146 law: this fork MUST run 0):' $p
    } elseif ($val -eq '1' -and $isLive) {
        Write-Host '   [WARN] LIVE ini HAS HookEngineTick=1 - THAT IS THE r146 KILLER MECHANISM' -ForegroundColor Red
        Write-Host '          (Lua-on-GT executor = deterministic AV, Debugging/bodysync_gt_av_r146.md).' -ForegroundColor Red
        Write-Host '          Set it to 0 before booting with this mod.' -ForegroundColor Red
    } elseif ($isLive) {
        Write-Host "   [WARN] LIVE ini $p has HookEngineTick=$val (line absent?) - default is 0 (=correct), verify by eye" -ForegroundColor Yellow
    } else {
        Write-Host "   [note] $tag (UE4SS does not read it): $p HookEngineTick=$val"
    }
}
Write-Host '          UE4SS reads (per newest log): ' $live
Write-Host ''
Write-Host '[BodySync-install] DONE. Boot order + expected [BodySync] log lines: README.md RUN CARD.'
Write-Host '[BodySync-install] Uninstall: pwsh -File uninstall.ps1 (removes ONLY the Mods\BodySync folder).'
