[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string] $Configuration = 'Release', [switch] $NoRestore)
. "$PSScriptRoot\common.ps1"
if (-not $NoRestore) { Invoke-AtlasDotnet restore $AtlasSolution }
Invoke-AtlasDotnet build $AtlasSolution --configuration $Configuration --no-restore
