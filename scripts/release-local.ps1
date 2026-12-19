[CmdletBinding()]
param([switch] $CheckExisting)

# Local Windows releases live next to the solution. Use the physical root
# when the project was opened through a desktop directory junction.
$ErrorActionPreference = 'Stop'
$root = Get-Item -LiteralPath (Split-Path -Parent $PSScriptRoot)
if ($root.Attributes -band [IO.FileAttributes]::ReparsePoint) {
    $root = Get-Item -LiteralPath $root.Target
}
$project = $root.FullName
$scripts = Join-Path $project 'scripts'
$SideBySide = $true
. (Join-Path $scripts 'common.ps1')
Write-Host "ZH Atlas $label -> $AtlasDist"
if (-not $CheckExisting -and (Test-Path -LiteralPath $AtlasDist)) {
    throw "Release folder already exists. Update Version in Directory.Build.props or use -CheckExisting."
}
if ($CheckExisting -and -not (Test-Path -LiteralPath (Join-Path $AtlasDist 'SHA256SUMS.txt') -PathType Leaf)) {
    throw "Missing release in $AtlasDist"
}

# Keep development scratch files on the project volume. Restore the caller's
# settings even when a build, test or NSIS step fails.
$originalTemp = $env:TEMP
$originalTmp = $env:TMP
$work = Join-Path $project '.tools\temp'
$null = New-Item -ItemType Directory -Path $work -Force
Push-Location -LiteralPath $project
try {
    $env:TEMP = $work
    $env:TMP = $work
    & (Join-Path $scripts 'build.ps1') -Configuration Release
    & (Join-Path $scripts 'test.ps1') -Configuration Release -NoBuild
    if (-not $CheckExisting) {
        & (Join-Path $scripts 'package.ps1') -SideBySide -TestInstaller
    }
    & (Join-Path $scripts 'verify-distribution.ps1') -SideBySide
    Write-Host "Verified ZH Atlas $label in $AtlasDist"
} finally {
    $env:TEMP = $originalTemp
    $env:TMP = $originalTmp
    Pop-Location
}
