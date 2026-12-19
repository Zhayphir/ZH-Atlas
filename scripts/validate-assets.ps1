[CmdletBinding()]
param([string] $Directory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets'))
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$art = (Get-Item -LiteralPath $Directory).FullName
# Application branding is not a map pack. Only these reviewed icon and PNG
# files are allowed outside the catalog. Require exact originals in every build.
$brand = Join-Path (Split-Path -Parent $PSScriptRoot) 'branding\ZH-Atlas-Compass'
$identity = @{
    'atlas.png' = (Get-FileHash -LiteralPath (Join-Path $brand 'ZH-Atlas-Embleme.png') -Algorithm SHA256).Hash
    'atlas-logo.png' = (Get-FileHash -LiteralPath (Join-Path $brand 'ZH-Atlas.png') -Algorithm SHA256).Hash
    'atlas.ico' = '665EFC2537E917BAE285801E9E33C51951A67DA1FE5EC32921FCAAAF37839299'
}
foreach ($file in $identity.Keys) {
    if ((Get-FileHash -LiteralPath (Join-Path $art $file) -Algorithm SHA256).Hash -ne $identity[$file]) {
        throw "Unexpected application branding: $file"
    }
}
$paths = @{}
$ids = @{}
foreach ($catalog in (Get-ChildItem -LiteralPath $art -Filter '*.json' -File)) {
    foreach ($record in (Get-Content -LiteralPath $catalog.FullName -Raw -Encoding UTF8 | ConvertFrom-Json)) {
        $fields = $record.PSObject.Properties
        foreach ($field in 'id','name','author','license','source','collection') {
            if (-not $fields[$field] -or -not $fields[$field].Value) {
                throw "Missing $field in $($catalog.Name)"
            }
        }
        foreach ($field in 'redistributionAllowed','commercialUseAllowed','attributionRequired') {
            if (-not $fields[$field] -or $fields[$field].Value -isnot [bool]) {
                throw "Missing boolean $field on $($record.id)"
            }
        }
        if ($ids.ContainsKey($record.id) -or -not $record.redistributionAllowed) {
            throw "Duplicate or restricted asset: $($record.id)"
        }
        $ids[$record.id] = $true
        # Procedural entries are rendered from code. No image file is required.
        if ($fields['procedural'] -and $fields['procedural'].Value -eq $true) { continue }
        if (-not $fields['path'] -or $record.path -notmatch '^stamps/[a-zA-Z0-9_-]+\.png$') {
            throw "Invalid file path for $($record.id)"
        }
        $image = Join-Path $art $record.path
        if (-not (Test-Path -LiteralPath $image -PathType Leaf)) {
            throw "Missing catalog asset: $($record.path)"
        }
        if ($fields['sha256'] -and (Get-FileHash -LiteralPath $image -Algorithm SHA256).Hash -ne $record.sha256) {
            throw "Asset checksum mismatch: $($record.id)"
        }
        $paths[$record.path] = $true
    }
}
foreach ($file in (Get-ChildItem -LiteralPath $art -Recurse -File -Force)) {
    $key = $file.FullName.Substring($art.Length + 1).Replace('\', '/')
    if ($key -match '(^|/)(private|imports)/|-temp\.|\.zhpack$|\.zhatlas$' -or
        ($key -match '\.(png|ico|webp|jpe?g|svg)$' -and -not $identity.ContainsKey($key) -and -not $paths.ContainsKey($key))) {
        throw "Unreviewed asset: $key"
    }
}
Write-Host "Validated $($ids.Count) records, including $($paths.Count) distinct file paths."
