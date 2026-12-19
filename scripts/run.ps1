[CmdletBinding()]
param([string] $ProjectFile, [ValidateSet('Debug', 'Release')][string] $Configuration = 'Debug', [switch] $NoBuild)
. "$PSScriptRoot\common.ps1"
$runArgs = @('run', '--project', $AtlasApp, '--configuration', $Configuration)
if ($NoBuild) { $runArgs += '--no-build' }
if ($ProjectFile) { $runArgs += @('--', (Resolve-Path -LiteralPath $ProjectFile).Path) }
Invoke-AtlasDotnet @runArgs
