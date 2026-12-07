# Runs the self-test, the integration test and the update-signature tests against throwaway copies.
# Never touches the real game file or the real app data.
# Usage: powershell -ExecutionPolicy Bypass -File tools\test.ps1 [-Ini path\to\BaseDeviceProfiles.ini]
param([string]$Ini)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'bin\ARK Profile Editor.exe'
if (-not (Test-Path $exe)) { throw "Build first: $exe not found" }

$work = Join-Path $env:TEMP ("arkpe-test-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force $work | Out-Null
$failed = $false
function Run([string[]]$argList) {
    $p = Start-Process -FilePath $exe -ArgumentList $argList -Wait -PassThru
    return $p.ExitCode
}
function Report([string]$name, [bool]$ok) {
    "$(if ($ok) { 'PASS' } else { 'FAIL' }) $name"
    if (-not $ok) { $script:failed = $true }
}

try {
    if (-not $Ini) {
        Run @('--find', "`"$work\find.txt`"") | Out-Null
        $Ini = (Get-Content "$work\find.txt").Split('|')[0]
        "find: $(Get-Content "$work\find.txt")"
    }
    if (-not (Test-Path $Ini)) { throw "No profile to test against" }

    Copy-Item $Ini "$work\in.ini"
    (Get-Item "$work\in.ini").IsReadOnly = $false
    Report 'selftest' ((Run @('--selftest', "`"$work\in.ini`"", "`"$work\out.ini`"")) -eq 0)

    Copy-Item $Ini "$work\auto.ini"
    (Get-Item "$work\auto.ini").IsReadOnly = $false
    $env:ARKPE_APPDATA = Join-Path $work 'appdata'
    $code = Run @('--autotest', "`"$work\auto.ini`"", "`"$work\autotest.log`"")
    Remove-Item Env:\ARKPE_APPDATA
    Get-Content "$work\autotest.log"
    Report 'autotest' ($code -eq 0)

    # Update signing: only possible where the private key exists (the release machine).
    $key = if ($env:ARKPE_SIGNING_KEY) { $env:ARKPE_SIGNING_KEY } else { Join-Path $env:USERPROFILE '.ark-profile-editor\signing-key.xml' }
    if (Test-Path $key) {
        Copy-Item $exe "$work\new.exe"
        & (Join-Path $PSScriptRoot 'sign.ps1') -File "$work\new.exe" | Out-Null
        Report 'signed exe verifies' ((Run @('--verify', "`"$work\new.exe`"", "`"$work\new.exe.sig`"")) -eq 0)

        $bytes = [IO.File]::ReadAllBytes("$work\new.exe")
        $bytes[$bytes.Length - 100] = $bytes[$bytes.Length - 100] -bxor 0xFF
        [IO.File]::WriteAllBytes("$work\tampered.exe", $bytes)
        Report 'tampered exe is rejected' ((Run @('--verify', "`"$work\tampered.exe`"", "`"$work\new.exe.sig`"")) -ne 0)

        Set-Content "$work\target.exe" 'old app' -Encoding ascii
        $code = Run @('--apply-update', "`"$work\tampered.exe`"", "`"$work\new.exe.sig`"", "`"$work\target.exe`"")
        Report 'tampered update is not installed' ($code -ne 0 -and (Get-Content "$work\target.exe") -eq 'old app')

        $code = Run @('--apply-update', "`"$work\new.exe`"", "`"$work\new.exe.sig`"", "`"$work\target.exe`"")
        $swapped = (Get-FileHash "$work\target.exe").Hash -eq (Get-FileHash "$work\new.exe").Hash
        Report 'signed update swaps the exe and keeps the old one aside' ($code -eq 0 -and $swapped -and (Get-Content "$work\target.exe.old") -eq 'old app')
    }
    else { "SKIP update-signature tests (no signing key at $key)" }

    if ($failed) { exit 1 }
}
finally {
    Get-ChildItem $work -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { $_.IsReadOnly = $false }
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
