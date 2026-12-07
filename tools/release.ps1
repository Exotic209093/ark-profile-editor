# Builds, tests, signs and publishes a GitHub release with the exe and its .sig (needed for self-update).
# Usage: powershell -ExecutionPolicy Bypass -File tools\release.ps1 -Version 1.3.0 -NotesFile notes.md
param([Parameter(Mandatory = $true)][string]$Version, [Parameter(Mandatory = $true)][string]$NotesFile)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not (Select-String -Path 'src\Version.cs' -Pattern ([regex]::Escape("AssemblyVersion(`"$Version.0`")")) -Quiet)) {
    throw "src\Version.cs is not set to $Version"
}
if (git status --porcelain) { throw "Commit your changes first" }

& .\build.ps1
& .\tools\test.ps1
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }

$stage = Join-Path $env:TEMP ("arkpe-release-" + $Version)
New-Item -ItemType Directory -Force $stage | Out-Null
$asset = Join-Path $stage 'ARK-Profile-Editor.exe'
Copy-Item 'bin\ARK Profile Editor.exe' $asset -Force
& .\tools\sign.ps1 -File $asset
$hash = (Get-FileHash $asset -Algorithm SHA256).Hash

$notes = (Get-Content $NotesFile -Raw) + "`n`nSHA-256: ``$hash```n"
$notesOut = Join-Path $stage 'notes.md'
Set-Content $notesOut $notes -Encoding utf8

git push origin HEAD
gh release create "v$Version" $asset "$asset.sig" --title "ARK Profile Editor $Version" --notes-file $notesOut --target main --latest
Remove-Item $stage -Recurse -Force
