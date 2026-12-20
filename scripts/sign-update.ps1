# Run explicitly from the release maintainer's Windows profile after verification.
$ErrorActionPreference = 'Stop'
$SideBySide = $true
. "$PSScriptRoot/common.ps1"
$setup = Join-Path $AtlasDist 'ZHAtlas-Setup-win-x64.exe'
$hash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash
if (!(Select-String -Path "$AtlasDist/SHA256SUMS.txt" -Pattern "^$hash  ZHAtlas-Setup-win-x64\.exe$")) { throw 'Unexpected installer' }
$key = [Security.Cryptography.ECDsaCng]::new([Security.Cryptography.CngKey]::Open('ZHAtlas.UpdateSigning.v1'))
try {
    $public = [Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo())
    if (!(Select-String -LiteralPath "$AtlasRoot/src/ZHAtlas.Storage/ReleaseFeed.cs" -SimpleMatch $public)) { throw 'Wrong signing key' }
    $bytes = [Text.Encoding]::ASCII.GetBytes("ZHAtlas/win-x64/$label/$hash")
    $sig = $key.SignData($bytes,[Security.Cryptography.HashAlgorithmName]::SHA256)
    if (!$key.VerifyData($bytes,$sig,[Security.Cryptography.HashAlgorithmName]::SHA256)) { throw 'Invalid signature' }
    "$label $hash $([Convert]::ToBase64String($sig))" | Set-Content "$AtlasDist/update.txt" -Encoding ascii
} finally { $key.Dispose() }
