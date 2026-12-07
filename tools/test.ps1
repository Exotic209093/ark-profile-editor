# Runs the self-test and the integration test against throwaway copies. Never touches the real game file.
# Usage: powershell -ExecutionPolicy Bypass -File tools\test.ps1 [-Ini path\to\BaseDeviceProfiles.ini]
param([string]$Ini)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'bin\ARK Profile Editor.exe'
if (-not (Test-Path $exe)) { throw "Build first: $exe not found" }

$work = Join-Path $env:TEMP ("arkpe-test-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force $work | Out-Null
try {
    if (-not $Ini) {
        $p = Start-Process -FilePath $exe -ArgumentList '--find', "`"$work\find.txt`"" -Wait -PassThru
        $Ini = (Get-Content "$work\find.txt").Split('|')[0]
        "find: $(Get-Content "$work\find.txt")"
    }
    if (-not (Test-Path $Ini)) { throw "No profile to test against" }

    Copy-Item $Ini "$work\in.ini"
    (Get-Item "$work\in.ini").IsReadOnly = $false
    $p = Start-Process -FilePath $exe -ArgumentList '--selftest', "`"$work\in.ini`"", "`"$work\out.ini`"" -Wait -PassThru
    "selftest: exit $($p.ExitCode)"
    $failed = $p.ExitCode -ne 0

    Copy-Item $Ini "$work\auto.ini"
    (Get-Item "$work\auto.ini").IsReadOnly = $false
    $env:ARKPE_APPDATA = Join-Path $work 'appdata'
    $p = Start-Process -FilePath $exe -ArgumentList '--autotest', "`"$work\auto.ini`"", "`"$work\autotest.log`"" -Wait -PassThru
    Remove-Item Env:\ARKPE_APPDATA
    Get-Content "$work\autotest.log"
    "autotest: exit $($p.ExitCode)"
    if ($p.ExitCode -ne 0) { $failed = $true }
    if ($failed) { exit 1 }
}
finally {
    Get-ChildItem $work -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { $_.IsReadOnly = $false }
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
