[CmdletBinding()]
param([Parameter(Mandatory)][string] $Directory)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath $Directory -Force).FullName
$project = Split-Path -Parent $PSScriptRoot
$allowed = @('samples/Descordia.zhatlas','samples/Auriane.zhatlas')
$seen = 0
foreach ($entry in Get-ChildItem -LiteralPath $root -Recurse -Force) {
    $relative = $entry.FullName.Substring($root.Length + 1).Replace('\','/')
    if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link $relative" }
    if ($entry.PSIsContainer) { continue }
    if ($relative -match '(^|/)(private|imports|artifacts|recovery|backups|\.git|\.tools)/' -or
        $relative -match '(^|/)(palette|settings|recent|recents|preferences|autosave|recovery)\.json(\.lock)?$' -or
        $relative -match '\.(pdb|zhpack|bak|tmp|trx|log|db|sqlite|sqlite3)$') { throw "Not for distribution: $relative" }
    if ($relative -match '\.zhatlas$') {
        if ($relative -notin $allowed) { throw "Unexpected map $relative" }
        $seen++
    }
    if ($relative -match '^ZHAtlas(\.[^.]+)?\.(exe|dll)$' -or $entry.Extension -in '.md','.txt','.json') {
        $bytes = [IO.File]::ReadAllBytes($entry.FullName)
        $ascii = [Text.Encoding]::ASCII.GetString($bytes)
        if ($ascii -match '(?i)[a-z]:[\\/]Users[\\/]' -or
            $ascii.IndexOf($project, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
            throw "Local source or profile path in $relative"
        }
    }
}
if ($seen -ne 2) { throw 'Both built-in maps must be present.' }
$manifest = Get-Content -LiteralPath (Join-Path $root 'ZHAtlas.deps.json') -Raw
if ($manifest -match 'libSkiaSharp\.pdb') { throw 'Debug symbols still listed as runtime assets' }
Write-Host 'Share check passed for demos, local paths, preferences and debug symbols.'
