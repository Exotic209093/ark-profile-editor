# Creates the RSA key that signs release exes, and writes its PUBLIC half to src-tauri\src\update_key.xml.
# The PRIVATE key is stored outside the repo (default %USERPROFILE%\.ark-profile-editor\signing-key.xml).
# Never commit or upload it. If it is lost, ship the next release with a new key as a manual download.
param([string]$KeyFile = (Join-Path $env:USERPROFILE '.ark-profile-editor\signing-key.xml'), [switch]$Force)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

if ((Test-Path $KeyFile) -and -not $Force) {
    "Key already exists: $KeyFile (use -Force to replace it - old releases' updates would then stop verifying)"
} else {
    New-Item -ItemType Directory -Force (Split-Path $KeyFile) | Out-Null
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072, (New-Object System.Security.Cryptography.CspParameters 24)
    $rsa.PersistKeyInCsp = $false
    [IO.File]::WriteAllText($KeyFile, $rsa.ToXmlString($true))
    $rsa.Dispose()
    "Created private key: $KeyFile"
}

$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider (New-Object System.Security.Cryptography.CspParameters 24)
$rsa.PersistKeyInCsp = $false
$rsa.FromXmlString([IO.File]::ReadAllText($KeyFile))
$public = $rsa.ToXmlString($false)
$rsa.Dispose()

# Public half only; the app embeds it and installs updates only when the signature verifies against it.
[IO.File]::WriteAllText((Join-Path $root 'src-tauri\src\update_key.xml'), $public, (New-Object Text.UTF8Encoding $false))
"Wrote public key to src-tauri\src\update_key.xml"
