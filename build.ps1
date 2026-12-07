# Builds "ARK Profile Editor.exe" with the .NET Framework compiler that ships with Windows (no SDK needed).
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 [-CopyToDesktop] [-Version 1.2.9 -Out path\test.exe]
# -Version overrides src\Version.cs (used by the self-update end-to-end test to build an "older" copy).
param([switch]$CopyToDesktop, [string]$Version, [string]$Out)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icon = Join-Path $here 'app.ico'
$exe = if ($Out) { $Out } else { Join-Path $here 'bin\ARK Profile Editor.exe' }

if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc (.NET Framework 4.x is required)" }
if (-not (Test-Path $icon)) { & (Join-Path $here 'tools\make-icon.ps1') }
New-Item -ItemType Directory -Force (Split-Path $exe) | Out-Null

$sources = Get-ChildItem (Join-Path $here 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$tempVersion = $null
if ($Version) {
    $tempVersion = Join-Path $env:TEMP ("arkpe-version-" + [guid]::NewGuid().ToString('N') + ".cs")
    $v = "$Version.0"
    Set-Content $tempVersion @"
[assembly: System.Reflection.AssemblyTitle("ARK Profile Editor")]
[assembly: System.Reflection.AssemblyProduct("ARK Profile Editor")]
[assembly: System.Reflection.AssemblyVersion("$v")]
[assembly: System.Reflection.AssemblyFileVersion("$v")]
"@
    $sources = @($sources | Where-Object { (Split-Path $_ -Leaf) -ne 'Version.cs' }) + $tempVersion
}

$cscArgs = @('/nologo', '/target:winexe', '/optimize+', "/out:$exe", "/win32icon:$icon",
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
    "/resource:$(Join-Path $here 'assets\fonts\BarlowCondensed-SemiBold.ttf'),ArkProfileEditor.BarlowCondensed-SemiBold.ttf") + $sources
try {
    & $csc @cscArgs
    if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
}
finally { if ($tempVersion) { Remove-Item $tempVersion -ErrorAction SilentlyContinue } }
"Built: $exe"

if ($CopyToDesktop) {
    $dest = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ARK Profile Editor.exe'
    Copy-Item $exe $dest -Force
    "Copied to: $dest"
}
