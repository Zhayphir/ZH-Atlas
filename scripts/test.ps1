[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string] $Configuration = 'Release', [switch] $NoBuild, [string] $Filter)
. "$PSScriptRoot\common.ps1"
$testArgs = @('test', $AtlasSolution, '--configuration', $Configuration,
              '--logger', 'console;verbosity=normal', '--logger', 'trx',
              '--results-directory', (Join-Path $AtlasRoot 'artifacts\TestResults'))
if ($NoBuild) { $testArgs += '--no-build' }
if ($Filter) { $testArgs += @('--filter', $Filter) }
Invoke-AtlasDotnet @testArgs
