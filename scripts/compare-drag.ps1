<#
.SYNOPSIS
Compare sets of --profile or --profile --stress reports on the same computer.
.DESCRIPTION
Supply one array of profile.txt paths per build. Each release must have the
same number of runs per size. Stats are medians of per-process measurements.
The p95 result is not a percentile calculated from pooled samples. The fence
is WPF composition, not screen refresh. Use -PassThru for JSON or CSV.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]] $Before,
    [Parameter(Mandatory)][string[]] $After,
    [switch] $PassThru
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-AtlasMedian([double[]] $Numbers) {
    $ordered = @($Numbers | Sort-Object)
    $mid = [int][Math]::Floor($ordered.Count / 2)
    if ($ordered.Count % 2) { return $ordered[$mid] }
    return ($ordered[$mid-1] + $ordered[$mid]) / 2
}

$seen = @{}
$groups = @{ Before = @{}; After = @{} }
$scene = $null
foreach ($side in 'Before','After') {
    $paths = if ($side -eq 'Before') { $Before } else { $After }
    foreach ($path in $paths) {
        $file = Get-Item -LiteralPath $path
        if ($seen.ContainsKey($file.FullName)) { throw "Duplicate run $path" }
        $seen[$file.FullName] = $true
        $run = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        $timing = $run.releaseToCompositionMs
        $config = @($run.Runtime,$run.Tier,$run.Width,$run.Height,$run.selection,$timing.n,$run.moveUiMs.n) -join '/'
        if ($null -eq $scene) { $scene = $config }
        if ($scene -ne $config) { throw "Incompatible viewport, runtime or drag workload in $path" }
        if ($timing.n -lt 2 -or $run.items -le 0 -or $run.peakMiB -le 0 -or
            $timing.median -le 0 -or $timing.p95 -lt $timing.median -or $timing.max -lt $timing.p95) {
            throw "Invalid drag timing in $path"
        }
        $size = [int]$run.items
        if (!$groups[$side].ContainsKey($size)) { $groups[$side][$size] = @() }
        $groups[$side][$size] += $run
    }
}

$rows = foreach ($size in (@($groups.Before.Keys) + @($groups.After.Keys) | Sort-Object -Unique)) {
    $first = $groups.Before[$size]
    $second = $groups.After[$size]
    if (!$first -or !$second -or $first.Count -ne $second.Count) {
        throw "Unbalanced runs for $size items"
    }
    $b = Get-AtlasMedian ($first | ForEach-Object { $_.releaseToCompositionMs.median })
    $a = Get-AtlasMedian ($second | ForEach-Object { $_.releaseToCompositionMs.median })
    $p = Get-AtlasMedian ($first | ForEach-Object { $_.releaseToCompositionMs.p95 })
    $q = Get-AtlasMedian ($second | ForEach-Object { $_.releaseToCompositionMs.p95 })
    [pscustomobject]@{
        Items = $size
        RunsPerBuild = $first.Count
        BeforeMs = [Math]::Round($b, 2)
        AfterMs = [Math]::Round($a, 2)
        MedianChangePct = [Math]::Round(100 * ($a / $b - 1), 1)
        BeforeP95 = [Math]::Round($p, 2)
        AfterP95 = [Math]::Round($q, 2)
        P95ChangePct = [Math]::Round(100 * ($q / $p - 1), 1)
        PeakMiB = ($second | Measure-Object -Property peakMiB -Maximum).Maximum
    }
}
if ($PassThru) { $rows } else { $rows | Format-Table -AutoSize }
