# Smoke-tests the REAL app window without disturbing anything: a separate build that opens off-screen, unfocused and
# off the taskbar, with app data redirected to a temp folder and the game file replaced by a temp copy. It is driven
# through WebView2's DevTools port (tools/smoke.mjs).
# Usage: powershell -ExecutionPolicy Bypass -File tools\smoke.ps1 [-Screenshot out.png] [-SkipBuild]
param([string]$Screenshot, [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$targetDir = Join-Path $root 'src-tauri\target-smoke'
$exe = Join-Path $targetDir 'release\ark-profile-editor.exe'
$work = Join-Path $env:TEMP ("arkpe-smoke-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
if (-not $Screenshot) { $Screenshot = Join-Path $work 'smoke.png' }
$port = 9333

Push-Location $root
try {
    if (-not $SkipBuild) {
        $env:CARGO_TARGET_DIR = $targetDir
        npx tauri build --no-bundle --config tools/smoke.conf.json
        Remove-Item Env:\CARGO_TARGET_DIR
        if ($LASTEXITCODE -ne 0) { throw "smoke build failed" }
    }

    New-Item -ItemType Directory -Force "$work\appdata" | Out-Null
    $source = (& { Start-Process -FilePath $exe -ArgumentList '--find', "`"$work\find.txt`"" -Wait -WindowStyle Hidden; (Get-Content "$work\find.txt").Split('|')[0] })
    Copy-Item $source "$work\game.ini"
    (Get-Item "$work\game.ini").IsReadOnly = $false
    Set-Content "$work\appdata\settings.txt" "path=$work\game.ini`r`nlastSavedPath=$work\game.ini`r`ntheme=dark`r`nautoUpdate=false" -Encoding ascii
    Copy-Item "$work\game.ini" "$work\appdata\last-saved.ini"

    $env:ARKPE_APPDATA = "$work\appdata"
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=$port"
    $app = Start-Process -FilePath $exe -PassThru
    Remove-Item Env:\ARKPE_APPDATA, Env:\WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
    try {
        node tools/smoke.mjs $port "$work\game.ini" $Screenshot
        $code = $LASTEXITCODE
    }
    finally {
        Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
        Get-Process msedgewebview2 -ErrorAction SilentlyContinue | Where-Object { $_.Parent.Id -eq $app.Id } | Stop-Process -Force -ErrorAction SilentlyContinue
    }
    "screenshot: $Screenshot"
    if ($code -ne 0) { exit 1 }
}
finally {
    Pop-Location
    Start-Sleep -Milliseconds 500
    if (-not $PSBoundParameters.ContainsKey('Screenshot')) { } else { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
}
