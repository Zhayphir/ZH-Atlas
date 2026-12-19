# Inspect the index, not untracked user files. Run before committing and on CI.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $paths = @(git -c core.quotePath=false ls-files --cached)
    if ($LASTEXITCODE -or !$paths.Count) { throw 'A populated Git index is required.' }
    $allowed = @(
        'samples/Auriane.zhatlas'
        'samples/Descordia.zhatlas'
        "optional-packs/Chemins à l’encre.zhpack"
        'optional-packs/Flèches tactiques.zhpack'
    )
    foreach ($path in $paths) {
        if ($path -cin $allowed) { continue }
        if ($path -match '(^|/)(dist|artifacts|\.tools|\.codex|bin|obj|imports|private|autosaves|samples)/' -or
            $path -match '(^|/)(DEV_PROGRESS\.md|AGENTS\.md|\.env(\..*)?|palette\.json|settings\.json)$' -or
            $path -match '\.(zhpack|zhatlas|db|sqlite|pdb|trx|zip|log|pfx|key|pem|dll|exe)$') {
            throw "Unexpected local or binary content in the Git index at $path"
        }
    }
    foreach ($file in $allowed) {
        if ($file -cnotin $paths) { throw "Missing distributed sample or optional pack $file" }
    }
    Write-Host "Checked $($paths.Count) tracked paths."
} finally {
    Pop-Location
}