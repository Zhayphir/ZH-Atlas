[CmdletBinding()]
param([Parameter(Mandatory)][string[]] $Executable)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not ('AtlasCompassIcon' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot 'CompassIcon.cs')
}
$icon = Join-Path (Split-Path -Parent $PSScriptRoot) 'assets\atlas.ico'
foreach ($path in $Executable) {
    $file = Get-Item -LiteralPath $path -ErrorAction Stop
    [AtlasCompassIcon]::Verify($file.FullName, $icon)
    Write-Host "Verified 12 embedded compass icon frames in $($file.Name)."
}
