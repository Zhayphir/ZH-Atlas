[CmdletBinding()]
param([switch] $SkipPublish, [switch] $TestInstaller, [switch] $SideBySide)
. "$PSScriptRoot\common.ps1"

if (-not $SkipPublish) { & "$PSScriptRoot\publish.ps1" -SideBySide:$SideBySide }
else { & "$PSScriptRoot\validate-assets.ps1" -Directory (Join-Path $AtlasPortable 'assets') }
foreach ($file in 'ZHAtlas.exe', 'ZHAtlas.deps.json', 'coreclr.dll', 'libSkiaSharp.dll', 'COPYING', 'LICENSE.md') {
    if (-not (Test-Path -LiteralPath (Join-Path $AtlasPortable $file) -PathType Leaf)) {
        throw "Missing $file. Run publish.ps1 before -SkipPublish."
    }
}

# Keep build tools isolated and verify every download, even with a warm cache.
$toolDir = Join-Path $AtlasRoot '.tools'
$null = New-Item -ItemType Directory -Path $toolDir -Force
$nsisArchive = Join-Path $toolDir 'nsis-3.13.zip'
$expected = 'BA63DFFC4410EE89193E1CB5A41989991BD77C61068DA17E3156D136B7B0B3D8'
if (-not (Test-Path -LiteralPath $nsisArchive)) {
    $source = 'https://master.dl.sourceforge.net/project/nsis/NSIS%203/3.13/nsis-3.13.zip'
    $download = $nsisArchive + '.' + [Guid]::NewGuid().ToString('N')
    Invoke-WebRequest -Uri $source -OutFile $download -UseBasicParsing -UserAgent 'Wget/1.21'
    if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -ne $expected) {
        throw 'Unexpected NSIS package. Supply the official nsis-3.13.zip in .tools.'
    }
    Rename-Item -LiteralPath $download -NewName 'nsis-3.13.zip'
}
if ((Get-FileHash -LiteralPath $nsisArchive -Algorithm SHA256).Hash -ne $expected) {
    throw 'NSIS SHA-256 mismatch. The installer compiler was not executed.'
}
$work = Join-Path $toolDir ('package-' + [Guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $nsisArchive -DestinationPath $work
$compiler = Join-Path $work 'nsis-3.13\Bin\makensis.exe'
Copy-Item -LiteralPath (Join-Path $work 'nsis-3.13\COPYING') -Destination (Join-Path $AtlasPortable 'licenses\NSIS.txt')

# Use explicit paths for uninstallation. Never recursively remove the installation folder.
$uninstallList = Join-Path $work 'uninstall.nsh'
$lines = foreach ($file in (Get-ChildItem -LiteralPath $AtlasPortable -Force -Recurse -File)) {
    $name = $file.FullName.Substring($AtlasPortable.Length + 1)
    if ($name -match '[$"!\r\n]' -or $file.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Unsafe installation path: $name"
    }
    if ($file.Extension -notin '.zhatlas', '.zhpack', '.bak') {
        'Delete "$INSTDIR\' + $name + '"'
    }
}
$lines += foreach ($dir in (Get-ChildItem -LiteralPath $AtlasPortable -Force -Recurse -Directory | Sort-Object FullName -Descending)) {
    if ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing a directory link: $dir" }
    'RMDir "$INSTDIR\' + $dir.FullName.Substring($AtlasPortable.Length + 1) + '"'
}
Set-Content -LiteralPath $uninstallList -Value $lines -Encoding UTF8

$version = ([xml](Get-Content -LiteralPath (Join-Path $AtlasRoot 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+([-+.a-z0-9]*)$') { throw "Invalid version: $version" }
$setup = Join-Path $AtlasDist 'ZHAtlas-Setup-win-x64.exe'
$zip = Join-Path $AtlasDist 'ZHAtlas-Portable-win-x64.zip'
# Test first so the temporary installation never overlaps the final setup and ZIP.
if ($TestInstaller) {
    # Same payload and uninstaller manifest, isolated destination without registry or shortcuts.
    $install = Join-Path $work 'isolated'
    $testExe = Join-Path $work 'smoke.exe'
    if ((Test-Path -LiteralPath $testExe) -or (Test-Path -LiteralPath $install) -or $work -match '[$"!]') { throw 'Unexpected smoke directory' }
    & $compiler /V2 /NOCD /INPUTCHARSET UTF8 "/DPORTABLE=$AtlasPortable" "/DOUTPUT=$testExe" "/DVERSION=$version" "/DREMOVAL=$uninstallList" "/DSMOKE_DIRECTORY=$install" (Join-Path $PSScriptRoot 'setup.nsi')
    if ($LASTEXITCODE) { throw 'Test installer compilation failed' }
    $process = Start-Process -FilePath $testExe -ArgumentList '/S' -PassThru -Wait -WindowStyle Hidden
    if ($process.ExitCode -or !(Test-Path -LiteralPath (Join-Path $install 'ZHAtlas.exe'))) { throw 'Test installation failed' }
    & "$PSScriptRoot\verify-icon.ps1" -Executable @((Join-Path $install 'ZHAtlas.exe'), (Join-Path $install 'Uninstall.exe'))
    foreach ($file in (Get-ChildItem $AtlasPortable -File -Recurse)) {
        $relative = $file.FullName.Substring($AtlasPortable.Length + 1)
        $installed = Join-Path $install $relative
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $installed).Hash) { throw $relative }
    }
    $fixture = Join-Path $install 'user-project.zhatlas'
    Copy-Item -LiteralPath (Join-Path $install 'samples\Descordia.zhatlas') -Destination $fixture
    $digest = (Get-FileHash -LiteralPath $fixture).Hash
    $appPath = Join-Path $install 'ZHAtlas.exe'
    $original = (Get-FileHash -LiteralPath $appPath).Hash
    [IO.File]::AppendAllText($appPath, 'upgrade-test')
    $upgrade = Start-Process -FilePath $testExe -ArgumentList '/S /UPDATE' -PassThru -Wait -WindowStyle Hidden
    if ($upgrade.ExitCode -or (Get-FileHash -LiteralPath $appPath).Hash -ne $original -or (Test-Path "$install\update.lock") -or (Get-FileHash -LiteralPath $fixture).Hash -ne $digest) { throw "Silent upgrade failed: $($upgrade.ExitCode)" }
    $process = Start-Process -FilePath (Join-Path $install 'Uninstall.exe') -ArgumentList '/S' -PassThru -Wait -WindowStyle Hidden
    if ($process.ExitCode -or (Test-Path -LiteralPath (Join-Path $install 'ZHAtlas.exe')) -or (Get-FileHash -LiteralPath $fixture).Hash -ne $digest) { throw 'Uninstall / retained project check failed' }
    # Only the verified smoke executable produced in this invocation is disposable.
    if ((Resolve-Path -LiteralPath $testExe).Path -ne (Join-Path $work 'smoke.exe')) { throw 'Unexpected smoke path' }
    Remove-Item -LiteralPath $testExe
    Write-Host 'Isolated install, payload hashes, uninstall and project retention passed.'
}

& $compiler /V2 /NOCD /INPUTCHARSET UTF8 "/DPORTABLE=$AtlasPortable" "/DOUTPUT=$setup" "/DVERSION=$version" "/DREMOVAL=$uninstallList" (Join-Path $PSScriptRoot 'setup.nsi')
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $setup -PathType Leaf)) {
    throw "Installer compilation failed (exit $LASTEXITCODE)."
}
& "$PSScriptRoot\verify-icon.ps1" -Executable @((Join-Path $AtlasPortable 'ZHAtlas.exe'), $setup)

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.File]::Open($zip, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
try {
    $writer = [IO.Compression.ZipArchive]::new($archive, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($file in (Get-ChildItem -LiteralPath $AtlasPortable -Recurse -Force -File)) {
            $key = $file.FullName.Substring($AtlasPortable.Length + 1).Replace('\','/')
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($writer, $file.FullName, $key, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $writer.Dispose() }
} finally { $archive.Dispose() }

$checksums = foreach ($item in $zip, $setup, (Join-Path $AtlasPortable 'ZHAtlas.exe')) {
    $hash = (Get-FileHash -LiteralPath $item -Algorithm SHA256).Hash.ToLowerInvariant()
    $hash + '  ' + $item.Substring($AtlasDist.Length + 1).Replace('\', '/')
}
Set-Content -LiteralPath (Join-Path $AtlasDist 'SHA256SUMS.txt') -Value $checksums -Encoding ASCII
Write-Output $checksums
