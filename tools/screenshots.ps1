# Renders the window in headless Edge against the dev mock (dev/fixture.json): no app window opens, focus isn't taken.
# Writes docs\screenshot-*.png. Refresh the fixture first with:
#   src-tauri\target\release\ark-profile-editor.exe --dump-fixture <copy of BaseDeviceProfiles.ini> dev\fixture.json
param([string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $OutDir) { $OutDir = Join-Path $root 'docs' }
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw "Microsoft Edge not found" }

$server = Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', 'npx vite --port 5173 --strictPort' -WorkingDirectory $root -PassThru -WindowStyle Hidden
try {
    $deadline = (Get-Date).AddSeconds(30)
    do {
        Start-Sleep -Milliseconds 500
        try { $ok = (Invoke-WebRequest 'http://localhost:5173/' -UseBasicParsing -TimeoutSec 2).StatusCode -eq 200 } catch { $ok = $false }
    } until ($ok -or (Get-Date) -gt $deadline)
    if (-not $ok) { throw "Vite dev server didn't start" }

    $profileDir = Join-Path $env:TEMP 'arkpe-edge-shots'
    $shots = @(
        @('screenshot-quick-dark.png', '?theme=dark&running=1'),
        @('screenshot-quick.png', '?theme=light&running=1'),
        @('screenshot-advanced.png', '?theme=dark&running=1&tab=all'),
        @('screenshot-reset.png', '?theme=dark&reset=1&update=1')
    )
    foreach ($s in $shots) {
        $out = Join-Path $OutDir $s[0]
        $edgeArgs = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', "--user-data-dir=`"$profileDir`"",
            '--window-size=1240,860', '--virtual-time-budget=4000', "--screenshot=`"$out`"", "`"http://localhost:5173/$($s[1])`"")
        Start-Process -FilePath $edge -ArgumentList $edgeArgs -Wait -WindowStyle Hidden | Out-Null
        "$($s[0]) $(if (Test-Path $out) { 'ok' } else { 'MISSING' })"
    }
}
finally {
    & taskkill /PID $server.Id /T /F 2>$null | Out-Null
}
