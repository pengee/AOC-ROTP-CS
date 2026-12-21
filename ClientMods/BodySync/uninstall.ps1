<#
.SYNOPSIS
    Removes ONLY the BodySync mod folder from the UE4SS Mods directory. DELIVERED ONLY - the human runs it.

.DESCRIPTION
    Deletes exactly one literal path:
        D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\UE4SS\Mods\BodySync
    Hard path guard: the resolved target must match that literal string (case-insensitive) or the
    script refuses and exits. Nothing else is ever deleted or modified (mods.txt, settings.ini and
    every other mod are untouched; BodySync self-enables via enabled.txt so there is no mods.txt
    residue to clean).

.PARAMETER Yes
    Skip the interactive confirmation prompt.

.EXAMPLE
    pwsh -File uninstall.ps1
    pwsh -File uninstall.ps1 -Yes
#>
[CmdletBinding()]
param(
    [switch] $Yes
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# LITERAL path guard - by design there is no -Path parameter here.
$target = 'D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\UE4SS\Mods\BodySync'

Write-Host '[BodySync-uninstall] target (literal, guarded): ' $target

if (-not (Test-Path -LiteralPath $target)) {
    Write-Host '[BodySync-uninstall] Nothing to do - folder does not exist.'
    exit 0
}

# Re-verify after filesystem resolution that we are pointing exactly where we promised.
$full = (Resolve-Path -LiteralPath $target).Path.TrimEnd('\', '/')
if ($full -ine $target.TrimEnd('\', '/')) {
    throw "path guard: resolved path '$full' does not literally equal '$target' - refusing."
}
# Belt #2: never accept junctions/reparse points as the target.
$Item = Get-Item -LiteralPath $full
if (($Item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
    throw "path guard: '$full' is a reparse point (junction/symlink) - refusing to delete through it."
}

if (-not $Yes) {
    $answer = Read-Host "[BodySync-uninstall] Delete '$full' (mod folder ONLY)? type YES to confirm"
    if ($answer -cne 'YES') { Write-Host '[BodySync-uninstall] aborted.'; exit 1 }
}

Remove-Item -LiteralPath $full -Recurse -Force
Write-Host '[BodySync-uninstall] Removed ' $full ' - BodySync is gone. No other file was touched.'
Write-Host '[BodySync-uninstall] The two mirror bytes live only in game memory: next boot is already clean.'
