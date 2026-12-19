[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$brand = Join-Path $root 'branding\ZH-Atlas-Compass'
$emblem = Join-Path $brand 'ZH-Atlas-Embleme.png'
$logo = Join-Path $brand 'ZH-Atlas.png'
$assets = Join-Path $root 'assets'
$sizes = 16, 20, 24, 28, 32, 36, 40, 48, 64, 96, 128, 256

# 32-bit bottom-up DIBs for the small shell icons. Their legacy 1-bit
# transparency masks are DWORD aligned. Retain the full alpha channel in BGRA.
function Write-AtlasIconBitmap([IO.BinaryWriter] $Writer, [Drawing.Bitmap] $Image) {
    $side = $Image.Width
    $stride = 4 * $side
    $maskStride = [int][Math]::Ceiling($side / 32.0) * 4
    $mask = [byte[]]::new($maskStride * $side)
    $pixels = [byte[]]::new($stride)
    $Writer.Write([int]40)
    $Writer.Write([int]$side)
    $Writer.Write([int]($side * 2))
    $Writer.Write([uint16]1)
    $Writer.Write([uint16]32)
    $Writer.Write([int]0)
    $Writer.Write([int]($stride * $side))
    $Writer.Write([byte[]]::new(16))
    $rect = [Drawing.Rectangle]::new(0, 0, $side, $side)
    $data = $Image.LockBits($rect, [Drawing.Imaging.ImageLockMode]::ReadOnly, $Image.PixelFormat)
    try {
        for ($y = 0; $y -lt $side; $y++) {
            $offset = ($side - 1 - $y) * $data.Stride
            [Runtime.InteropServices.Marshal]::Copy([IntPtr]::Add($data.Scan0, $offset), $pixels, 0, $stride)
            $Writer.Write($pixels)
            for ($x = 0; $x -lt $side; $x++) {
                if ($pixels[$x * 4 + 3] -eq 0) {
                    $mask[$y * $maskStride + ($x -shr 3)] = $mask[$y * $maskStride + ($x -shr 3)] -bor (128 -shr ($x % 8))
                }
            }
        }
        $Writer.Write($mask)
    } finally { $Image.UnlockBits($data) }
}

$original = [Drawing.Bitmap]::new($emblem)
$buffer = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($buffer)
try {
    if ($original.Width -ne $original.Height -or $original.Width -lt 256) { throw 'Expected a square emblem at least 256px wide.' }
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $writer.Write([byte[]]::new(16 * $sizes.Count))
    $entry = 6
    foreach ($size in $sizes) {
        $offset = [int]$buffer.Position
        $frame = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            # Always sample the full source, never a previous icon frame.
            $g = [Drawing.Graphics]::FromImage($frame)
            try {
                $g.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
                $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $g.DrawImage($original, [Drawing.Rectangle]::new(0, 0, $size, $size))
            } finally { $g.Dispose() }
            if ($size -eq 256) {
                $png = [IO.MemoryStream]::new()
                try {
                    $frame.Save($png, [Drawing.Imaging.ImageFormat]::Png)
                    $png.WriteTo($buffer)
                } finally { $png.Dispose() }
            } else { Write-AtlasIconBitmap $writer $frame }
        } finally { $frame.Dispose() }
        $length = [int]$buffer.Position - $offset
        $buffer.Position = $entry
        $writer.Write([byte]($size % 256))
        $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$length)
        $writer.Write([int]$offset)
        $entry += 16
        $buffer.Position = $buffer.Length
    }
    # Keep both application PNGs byte-identical to the approved originals.
    Copy-Item -LiteralPath $emblem -Destination (Join-Path $assets 'atlas.png')
    Copy-Item -LiteralPath $logo -Destination (Join-Path $assets 'atlas-logo.png')
    [IO.File]::WriteAllBytes((Join-Path $assets 'atlas.ico'), $buffer.ToArray())
    Write-Host "Compiled assets\atlas.ico at $($sizes -join ', ') px."
} finally {
    $writer.Dispose()
    $buffer.Dispose()
    $original.Dispose()
}
