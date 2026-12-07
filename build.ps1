# Builds "ARK Profile Editor.exe" with the .NET Framework compiler that ships with Windows (no SDK needed).
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 [-CopyToDesktop]
param([switch]$CopyToDesktop)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icon = Join-Path $here 'app.ico'
$outDir = Join-Path $here 'bin'
$exe = Join-Path $outDir 'ARK Profile Editor.exe'

if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc (.NET Framework 4.x is required)" }
if (-not (Test-Path $icon)) { & (Join-Path $here 'tools\make-icon.ps1') }
New-Item -ItemType Directory -Force $outDir | Out-Null

$cscArgs = @('/nologo', '/target:winexe', '/optimize+', "/out:$exe", "/win32icon:$icon",
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')
$cscArgs += (Get-ChildItem (Join-Path $here 'src') -Filter *.cs | ForEach-Object { $_.FullName })

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
"Built: $exe"

if ($CopyToDesktop) {
    $dest = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ARK Profile Editor.exe'
    Copy-Item $exe $dest -Force
    "Copied to: $dest"
}
