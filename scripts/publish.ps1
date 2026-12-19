[CmdletBinding()]
param([switch] $NoRestore, [switch] $SideBySide)
. "$PSScriptRoot\common.ps1"

$null = New-Item -ItemType Directory -Path $AtlasDist -Force
if ((Get-Item -LiteralPath $AtlasDist).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'dist must be a local directory, not a junction.'
}
$staging = Join-Path $AtlasDist ('.publish-' + [Guid]::NewGuid().ToString('N'))
$publishArgs = @('publish', $AtlasApp, '--configuration', 'Release', '--runtime', 'win-x64',
                 '--self-contained', 'true', '-p:PublishSingleFile=false', '-p:PublishTrimmed=false',
                 '-p:DebugType=None', '-p:DebugSymbols=false', '--output', $staging)
if ($NoRestore) { $publishArgs += '--no-restore' }
Invoke-AtlasDotnet @publishArgs

foreach ($file in 'ZHAtlas.exe', 'ZHAtlas.deps.json', 'coreclr.dll', 'PresentationFramework.dll',
                  'libSkiaSharp.dll', 'assets\atlas.ico', 'assets\atlas.png', 'assets\atlas-logo.png') {
    if (-not (Test-Path -LiteralPath (Join-Path $staging $file) -PathType Leaf)) {
        throw "Missing file in the self-contained build: $file"
    }
}

# Export only documented, redistributable illustrations.
& "$PSScriptRoot\validate-assets.ps1" -Directory (Join-Path $staging 'assets')
& "$PSScriptRoot\verify-icon.ps1" -Executable (Join-Path $staging 'ZHAtlas.exe')

$doc = New-Item -Path (Join-Path $staging 'docs') -ItemType Directory -Force
foreach ($file in 'DEMARRER.txt', 'COPYING', 'LICENSE.md', 'THIRD_PARTY_NOTICES.md') {
    Copy-Item -LiteralPath (Join-Path $AtlasRoot $file) -Destination $staging
}
foreach ($file in 'README.md', 'README.fr.md', 'CHANGELOG.md') {
    if (Test-Path -LiteralPath (Join-Path $AtlasRoot $file)) {
        Copy-Item -LiteralPath (Join-Path $AtlasRoot $file) -Destination $staging
    }
}
Get-ChildItem -LiteralPath (Join-Path $AtlasRoot 'docs') -File -Filter '*.md' |
    Copy-Item -Destination $doc.FullName
Copy-Item -LiteralPath (Join-Path $AtlasRoot 'docs\editor.png'), (Join-Path $AtlasRoot 'docs\plugins.png'), (Join-Path $AtlasRoot 'docs\voies.png'), (Join-Path $AtlasRoot 'docs\territory.png') -Destination $doc.FullName

# Read actual restored versions, including runtime packs installed by the SDK.
$restoreInfo = Get-Content -LiteralPath (Join-Path (Split-Path $AtlasApp) 'obj\project.assets.json') -Raw | ConvertFrom-Json
$packages = $restoreInfo.packageFolders.PSObject.Properties.Name
$deps = Get-Content -LiteralPath (Join-Path $staging 'ZHAtlas.deps.json') -Raw | ConvertFrom-Json
$notices = New-Item -Path (Join-Path $staging 'licenses') -ItemType Directory -Force
foreach ($entry in $deps.libraries.PSObject.Properties) {
    if ($entry.Value.type -notin 'package','runtimepack') { continue }
    $id = ($entry.Name -replace '^runtimepack\.', '').ToLowerInvariant()
    if ($id -match '^skiasharp\.nativeassets\.macos/') { continue }
    $source = $packages | ForEach-Object { Join-Path $_ $id } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
    if (-not $source) { throw "Cannot find NuGet notices for $id" }
    $dir = New-Item -Path (Join-Path $notices.FullName $id.Replace('/', '-')) -ItemType Directory -Force
    $files = @(Get-ChildItem -LiteralPath $source -File | Where-Object { $_.Name -match '^(license|notice|third.party|thirdparty|copying)' })
    if (-not $files.Count) { throw "Check licensing before distributing $id" }
    $files | Copy-Item -Destination $dir.FullName
}
& "$PSScriptRoot\verify-share.ps1" -Directory $staging
# Never package an older file left over from a previous publish, or delete a user's files.
if (Test-Path -LiteralPath $AtlasPortable) {
    $current = Get-Item -LiteralPath $AtlasPortable
    if (-not $current.PSIsContainer -or $current.Attributes -band [IO.FileAttributes]::ReparsePoint -or
        $current.FullName -ne $AtlasPortable -or -not (Test-Path -LiteralPath (Join-Path $AtlasPortable 'ZHAtlas.exe'))) {
        throw "Unrecognized output, please preserve and move it before publishing: $AtlasPortable"
    }
    $previous = '.previous-' + [Guid]::NewGuid().ToString('N')
    Rename-Item -LiteralPath $AtlasPortable -NewName $previous
    Write-Host "Previous portable build preserved in $AtlasDist\$previous"
}
Rename-Item -LiteralPath $staging -NewName 'portable'
Write-Host "Self-contained application: $AtlasPortable\ZHAtlas.exe"
