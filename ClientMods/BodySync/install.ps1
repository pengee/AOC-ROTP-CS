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
$ini = Join-Path $Ue4ssDir 'UE4SS-settings.ini'
if (Test-Path -LiteralPath $ini) {
    $hook = Select-String -LiteralPath $ini -Pattern '^\s*HookEngineTick\s*=\s*(\d)' | Select-Object -Last 1
    if ($hook -and $hook.Matches[0].Groups[1].Value -eq '1') {
        Write-Host '   [OK]   UE4SS-settings.ini HookEngineTick=1 (game-thread worker will fire)'
    } else {
        Write-Host '   [MISS] HookEngineTick is not 1 in ' $ini ' - the game-thread worker NEVER runs' -ForegroundColor Yellow
        Write-Host '          and BodySync stays at S1. Edit it by hand (README P3).' -ForegroundColor Yellow
    }
}
Write-Host ''
Write-Host '[BodySync-install] DONE. Boot order + expected [BodySync] log lines: README.md RUN CARD.'
Write-Host '[BodySync-install] Uninstall: pwsh -File uninstall.ps1 (removes ONLY the Mods\BodySync folder).'
