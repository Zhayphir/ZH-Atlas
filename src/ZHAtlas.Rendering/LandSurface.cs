using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>A read-only snapshot of a rendered alpha mask. Safe to use after a frame change.</summary>
public sealed class LandSurface
{
    readonly byte[] coverage;
    readonly int width, height, columns, rows, stride;
    readonly float sx, sy;
    internal int Columns => columns;
    internal int Rows => rows;
    internal int Width => width;
    internal int Height => height;
    internal bool DryCell(int x, int y) => coverage[y * stride + x] >= 128;
    readonly Lazy<System.Collections.BitArray> original;
    internal bool DryBeforeErosion(int index) => original.Value[index];

    internal LandSurface(SKBitmap mask, int mapWidth, int mapHeight, Func<System.Collections.BitArray> dryMask)
    {
        original = new(dryMask);
        width = mapWidth;
        height = mapHeight;
        columns = mask.Width;
        rows = mask.Height;
        stride = mask.RowBytes;
        sx = columns / (float)width;
        sy = rows / (float)height;
        coverage = mask.GetPixelSpan().ToArray();
    }

    public bool Contains(Pt p)
    {
        if (!(p.X >= 0 && p.Y >= 0 && p.X < width && p.Y < height)) return false;
        int x = Math.Min((int)(p.X * sx), columns - 1);
        int y = Math.Min((int)(p.Y * sy), rows - 1);
        return coverage[y * stride + x] >= 128;
    }
}

public sealed partial class MapRenderer
{
    public LandSurface CaptureLand() => _coast.Snapshot();
}
