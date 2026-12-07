# Builds the app and runs every check: TypeScript + Vite build, Rust tests, then command-line checks on the
# release exe against throwaway copies. Never writes the real game file or the real app data.
# Usage: powershell -ExecutionPolicy Bypass -File tools\test.ps1 [-SkipBuild]
param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'src-tauri\target\release\ark-profile-editor.exe'
$failed = $false

function Report([string]$name, [bool]$ok) {
    "$(if ($ok) { 'PASS' } else { 'FAIL' }) $name"
    if (-not $ok) { $script:failed = $true }
}
function Run([string[]]$argList) {
    $p = Start-Process -FilePath $exe -ArgumentList $argList -Wait -PassThru -WindowStyle Hidden
    return $p.ExitCode
}

Push-Location $root
try {
    if (-not $SkipBuild) {
        npx tauri build --no-bundle
        Report 'tauri build' ($LASTEXITCODE -eq 0)
    }
    Push-Location src-tauri
    cargo test --quiet
    Report 'cargo test' ($LASTEXITCODE -eq 0)
    Pop-Location
    if (-not (Test-Path $exe)) { throw "No exe at $exe" }

    $version = (Get-Content (Join-Path $root 'src-tauri\tauri.conf.json') -Raw | ConvertFrom-Json).version
    $info = (Get-Item $exe).VersionInfo
    Report "exe FileVersion is $version" ("$($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart)" -eq $version)

    $work = Join-Path $env:TEMP ("arkpe-test-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    New-Item -ItemType Directory -Force $work | Out-Null
    try {
        Run @('--find', "`"$work\find.txt`"") | Out-Null
        $ini = (Get-Content "$work\find.txt").Split('|')[0]
        "find: $(Get-Content "$work\find.txt")"
        if (Test-Path $ini) {
            Copy-Item $ini "$work\in.ini"
            (Get-Item "$work\in.ini").IsReadOnly = $false
            Report 'selftest round-trips the real profile' ((Run @('--selftest', "`"$work\in.ini`"", "`"$work\out.ini`"")) -eq 0)
        }
        else { "SKIP selftest (no game file found)" }

        # Real HTTPS call to GitHub through the updater (on a temp copy, so the built exe is never replaced).
        Copy-Item $exe "$work\online.exe"
        $code =(Start-Process -FilePath "$work\online.exe" -ArgumentList '--update-now', "`"$work\update.log`"" -Wait -PassThru -WindowStyle Hidden).ExitCode
        Report "update check reaches GitHub without crashing ($(Get-Content "$work\update.log" -ErrorAction SilentlyContinue))" ($code -eq 0 -or $code -eq 2)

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
    }
    finally {
        Get-ChildItem $work -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { $_.IsReadOnly = $false }
        Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
finally { Pop-Location }
if ($failed) { exit 1 }
