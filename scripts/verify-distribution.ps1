[CmdletBinding()]
param([switch] $SideBySide)
. "$PSScriptRoot\common.ps1"

& "$PSScriptRoot\verify-share.ps1" -Directory $AtlasPortable
if (!(Test-Path -LiteralPath (Join-Path $AtlasPortable 'DEMARRER.txt') -PathType Leaf)) { throw 'Missing quick start' }
$seen = @{}
foreach ($line in Get-Content -LiteralPath (Join-Path $AtlasDist 'SHA256SUMS.txt')) {
    $expected, $name = $line -split '  ', 2
    if (!$name -or $seen.ContainsKey($name)) { throw "Duplicate or empty checksum entry" }
    $seen[$name] = $true
    if ($name -notin 'ZHAtlas-Portable-win-x64.zip', 'ZHAtlas-Setup-win-x64.exe', 'portable/ZHAtlas.exe') {
        throw "Unexpected checksum entry $name"
    }
    if ((Get-FileHash -LiteralPath (Join-Path $AtlasDist $name) -Algorithm SHA256).Hash -ne $expected) {
        throw "SHA256 mismatch $name"
    }
}
if ($seen.Count -ne 3) { throw "Missing SHA-256 checksums" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead((Join-Path $AtlasDist 'ZHAtlas-Portable-win-x64.zip'))
try {
    $known = @{}
    foreach ($file in Get-ChildItem -LiteralPath $AtlasPortable -Recurse -File -Force) {
        $name = $file.FullName.Substring($AtlasPortable.Length + 1).Replace('\','/')
        $known[$name] = $file.FullName
    }
    foreach ($sample in 'samples/Descordia.zhatlas', 'samples/Auriane.zhatlas') {
        if (!$known.ContainsKey($sample)) { throw "Missing demo $sample" }
        $project = [IO.Compression.ZipFile]::OpenRead($known[$sample])
        try {
            if ($project.Entries | Where-Object { $_.FullName -like 'assets/*' -and $_.Length -ne 0 }) {
                throw "Unexpected embedded resource in $sample"
            }
        } finally { $project.Dispose() }
    }
    $count = $archive.Entries.Count
    foreach ($entry in $archive.Entries) {
        $name = $entry.FullName
        if (!$known.ContainsKey($name)) { throw "Unknown or duplicate file $name" }
        if ($name -match '\.zh(pack|atlas)$' -and $name -notin @('samples/Descordia.zhatlas','samples/Auriane.zhatlas')) { throw "Private content $name" }
        $source = $entry.Open()
        try {
            $hash = (Get-FileHash -InputStream $source -Algorithm SHA256).Hash
            if ($hash -ne (Get-FileHash -LiteralPath $known[$name] -Algorithm SHA256).Hash) { throw "Archive mismatch $name" }
        } finally { $source.Dispose() }
        $known.Remove($name)
    }
    if ($known.Count) { throw "Archive is incomplete" }
    Write-Output "SHA256SUMS and all $count ZIP entries verified."
} finally { $archive.Dispose() }
& "$PSScriptRoot\validate-assets.ps1" -Directory (Join-Path $AtlasPortable 'assets')
& "$PSScriptRoot\verify-icon.ps1" -Executable @(
    (Join-Path $AtlasPortable 'ZHAtlas.exe'),
    (Join-Path $AtlasDist 'ZHAtlas-Setup-win-x64.exe')
)
