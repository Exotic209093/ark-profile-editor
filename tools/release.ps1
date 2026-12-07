# Builds, tests, signs and publishes a GitHub release with the exe and its .sig (both needed for self-update).
# Usage: powershell -ExecutionPolicy Bypass -File tools\release.ps1 -Version 2.0.0 -NotesFile notes.md
param([Parameter(Mandatory = $true)][string]$Version, [Parameter(Mandatory = $true)][string]$NotesFile)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

$conf = (Get-Content 'src-tauri\tauri.conf.json' -Raw | ConvertFrom-Json).version
$pkg = (Get-Content 'package.json' -Raw | ConvertFrom-Json).version
$cargo = [regex]::Match((Get-Content 'src-tauri\Cargo.toml' -Raw), '(?m)^version\s*=\s*"([^"]+)"').Groups[1].Value
if ($conf -ne $Version -or $pkg -ne $Version -or $cargo -ne $Version) {
    throw "Version mismatch: tauri.conf.json=$conf package.json=$pkg Cargo.toml=$cargo, expected $Version"
}
if (git status --porcelain) { throw "Commit your changes first" }

& .\tools\test.ps1
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }

$stage = Join-Path $env:TEMP ("arkpe-release-" + $Version)
New-Item -ItemType Directory -Force $stage | Out-Null
$asset = Join-Path $stage 'ARK-Profile-Editor.exe'
Copy-Item 'src-tauri\target\release\ark-profile-editor.exe' $asset -Force
& .\tools\sign.ps1 -File $asset
$hash = (Get-FileHash $asset -Algorithm SHA256).Hash

$notesOut = Join-Path $stage 'notes.md'
Set-Content $notesOut ((Get-Content $NotesFile -Raw) + "`n`nSHA-256: ``$hash```n") -Encoding utf8

git push origin HEAD
gh release create "v$Version" $asset "$asset.sig" --title "ARK Profile Editor $Version" --notes-file $notesOut --target main --latest
Remove-Item $stage -Recurse -Force
