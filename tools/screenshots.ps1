# Rebuilds and renders the README screenshots off-screen (no window appears, focus isn't taken).
# Uses a throwaway app-data folder per shot; reads the real game file but never writes it.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
& (Join-Path $root 'build.ps1') | Out-Null
$exe = Join-Path $root 'bin\ARK Profile Editor.exe'
$docs = Join-Path $root 'docs'
$shots = @(
    @('screenshot-quick.png', 'quick', 'light'),
    @('screenshot-quick-dark.png', 'quick', 'dark'),
    @('screenshot-advanced.png', 'advanced', 'dark')
)
foreach ($s in $shots) {
    $env:ARKPE_APPDATA = Join-Path $env:TEMP ('arkpe-shot-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $p = Start-Process -FilePath $exe -ArgumentList '--screenshot', "`"$docs\$($s[0])`"", $s[1], $s[2] -Wait -PassThru
    "$($s[0]) exit=$($p.ExitCode)"
    Remove-Item $env:ARKPE_APPDATA -Recurse -Force -ErrorAction SilentlyContinue
}
Remove-Item Env:\ARKPE_APPDATA -ErrorAction SilentlyContinue
