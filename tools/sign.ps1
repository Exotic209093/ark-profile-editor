# Signs a file with the private release key: writes <File>.sig (base64 RSA-SHA256 signature).
param(
    [Parameter(Mandatory = $true)][string]$File,
    [string]$KeyFile = $(if ($env:ARKPE_SIGNING_KEY) { $env:ARKPE_SIGNING_KEY } else { Join-Path $env:USERPROFILE '.ark-profile-editor\signing-key.xml' })
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $KeyFile)) { throw "Signing key not found: $KeyFile (run tools\new-signing-key.ps1)" }
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider (New-Object System.Security.Cryptography.CspParameters 24)
$rsa.PersistKeyInCsp = $false
$rsa.FromXmlString([IO.File]::ReadAllText($KeyFile))
$sig = $rsa.SignData([IO.File]::ReadAllBytes($File), (New-Object System.Security.Cryptography.SHA256CryptoServiceProvider))
$rsa.Dispose()
[IO.File]::WriteAllText("$File.sig", [Convert]::ToBase64String($sig))
"Signed: $File.sig"
