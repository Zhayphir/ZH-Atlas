<#
.SYNOPSIS
Compares two WPF zoom runs in fresh validation folders.
.DESCRIPTION
Run ZHAtlas.exe --validate-workspace artifacts --zoom --overview-only first,
then ZHAtlas.exe --validate-workspace artifacts --zoom in a new process.
Supply the two check-* folders. The report covers software composition only.
Use -PassThru for raw values suitable for ConvertTo-Json or Export-Csv.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Before,
    [Parameter(Mandatory)][string] $After,
    [switch] $PassThru
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Read-AtlasZoomRun([string] $Directory) {
    Get-Content -LiteralPath (Join-Path $Directory 'zoom.json') -Raw -Encoding UTF8 | ConvertFrom-Json
}
function Select-AtlasZoomRow([object[]] $Rows, [string] $Property, [string] $Key) {
    $found = @($Rows | Where-Object { $_.$Property -ceq $Key })
    if ($found.Count -ne 1) { throw "Expected exactly one zoom entry for $Key" }
    $found[0]
}
function Get-AtlasZoomHash([string] $Directory, [string] $Stem) {
    $reference = Join-Path $Directory "$Stem-reference.png"
    if (-not (Test-Path -LiteralPath (Join-Path $Directory "$Stem-wpf.png") -PathType Leaf)) {
        throw "Missing WPF capture for $Stem"
    }
    (Get-FileHash -LiteralPath $reference -Algorithm SHA256).Hash
}

$a = Read-AtlasZoomRun $Before
$b = Read-AtlasZoomRun $After
foreach ($field in 'runtime','tier','widthDip','heightDip','dpiX','dpiY','repetitions','warmups') {
    if ($a.$field -ne $b.$field) { throw "Incompatible runs for $field" }
}
$report = foreach ($name in 'Descordia','Auriane') {
    $first = Select-AtlasZoomRow $a.timings 'name' $name
    $second = Select-AtlasZoomRow $b.timings 'name' $name
    if ($first.sampleSha256 -ne $second.sampleSha256) { throw "Different source maps for $name" }
    foreach ($key in 'fit','100','200','400','label400','river400') {
        $stem = "$name-$key"
        $x = Select-AtlasZoomRow $a.images 'stem' $stem
        $y = Select-AtlasZoomRow $b.images 'stem' $stem
        foreach ($field in 'zoom','offsetX','offsetY','w','h','edges') {
            if ($x.$field -ne $y.$field) { throw "Different $field for $stem" }
        }
        if ((Get-AtlasZoomHash $Before $stem) -ne (Get-AtlasZoomHash $After $stem)) {
            throw "Different Skia reference images for $stem"
        }
        $s = Select-AtlasZoomRow $first.steps 'key' $key
        $t = Select-AtlasZoomRow $second.steps 'key' $key
        [pscustomobject]@{
            View = $stem
            RgbBefore = $x.meanAbsoluteRgb
            RgbAfter = $y.meanAbsoluteRgb
            EdgeBefore = $x.edgeMeanAbsoluteRgb
            EdgeAfter = $y.edgeMeanAbsoluteRgb
            UiMedianBeforeMs = $s.uiMs.median
            UiMedianAfterMs = $t.uiMs.median
            ReadyMedianBeforeMs = $s.readyMs.median
            ReadyMedianAfterMs = $t.readyMs.median
            CompositionMedianBeforeMs = $s.compositionMs.median
            CompositionMedianAfterMs = $t.compositionMs.median
            CompositionP95BeforeMs = $s.compositionMs.p95
            CompositionP95AfterMs = $t.compositionMs.p95
            NavigationPeakBeforeMiB = $a.navigationPeakMiB
            NavigationPeakAfterMiB = $b.navigationPeakMiB
        }
    }
}
if ($PassThru) { return $report }
Write-Output "Verified $($report.Count) pairs against identical Skia references. RGB error in levels out of 255."
Write-Output "Navigation peak excluding capture stage, before $($a.navigationPeakMiB) MiB, after $($b.navigationPeakMiB) MiB."
$report | Format-Table View,RgbBefore,RgbAfter,EdgeBefore,EdgeAfter -AutoSize
Write-Output 'Median times from handler entry to each milestone in milliseconds.'
$report | Format-Table View,
    @{n='UI old';e={$_.UiMedianBeforeMs}}, @{n='UI new';e={$_.UiMedianAfterMs}},
    @{n='Ready old';e={$_.ReadyMedianBeforeMs}}, @{n='Ready new';e={$_.ReadyMedianAfterMs}},
    @{n='WPF old';e={$_.CompositionMedianBeforeMs}}, @{n='WPF new';e={$_.CompositionMedianAfterMs}} -AutoSize
