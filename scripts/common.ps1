# Shared build helpers. Nothing here is needed on an end user's computer.
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$AtlasRoot = Split-Path -Parent $PSScriptRoot
$AtlasApp = Join-Path $AtlasRoot 'src\ZHAtlas.App\ZHAtlas.App.csproj'
$AtlasSolution = Join-Path $AtlasRoot 'ZHAtlas.sln'
$AtlasDist = Join-Path $AtlasRoot 'dist'
if ($SideBySide) {
    $label = ([xml](Get-Content -LiteralPath (Join-Path $AtlasRoot 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
    if ($label -notmatch '^\d+\.\d+\.\d+([-+.a-z0-9]*)$') { throw 'Invalid version folder' }
    if ((Test-Path -LiteralPath $AtlasDist) -and (Get-Item -LiteralPath $AtlasDist).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'Refusing an output junction.'
    }
    $AtlasDist = Join-Path $AtlasDist $label
}
$AtlasPortable = Join-Path $AtlasDist 'portable'
if ([Environment]::OSVersion.Platform -ne 'Win32NT' -or -not [Environment]::Is64BitProcess) {
    throw 'Use 64-bit PowerShell on Windows.'
}

function Invoke-AtlasDotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args[0]) failed (exit $LASTEXITCODE)." }
}
