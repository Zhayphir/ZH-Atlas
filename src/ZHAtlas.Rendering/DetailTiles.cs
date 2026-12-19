using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>One opaque or premultiplied BGRA block. Its coordinates are in scaled map pixels.</summary>
public sealed record DetailTile(SKRectI Bounds, ReadOnlyMemory<byte> Pixels);
public readonly record struct DetailGrid(float Scale, float PhaseX = 0, float PhaseY = 0);
public sealed record DetailFrame(float Scale, SKRectI Bounds, IReadOnlyList<DetailTile> Tiles, int Rendered);

public sealed partial class MapRenderer
{
    // Across scales, at most 64 × 384² × 4 = 36 MiB of retained BGRA. Keep a few recently
    // visible tiles for backtracking. The overview and its miniature are never replaced.
    public const int DetailEdge = 384;
    const int DetailCapacity = 64;
    readonly record struct TileKey(DetailGrid Grid, int X, int Y);
    sealed class CachedBlock(DetailTile tile, long access)
    {
        public DetailTile Tile { get; } = tile;
        public long Access { get; set; } = access;
    }

    readonly Dictionary<TileKey, CachedBlock> _detailTiles = [];
    long _access;
    Map? _detailSource;
    PreviewOptions _detailOptions;
    SKRectI _overviewBounds;

    void InvalidateDetails(SKRectI changed, SKRectI full)
    {
        _overviewBounds = full;
        if (changed == full) _detailTiles.Clear();
        else if (!changed.IsEmpty && _detailTiles.Count > 0)
            foreach (var (key, tile) in _detailTiles)
                if (OverviewRect(tile.Tile.Bounds, key.Grid).IntersectsWith(changed))
                    _detailTiles.Remove(key);
    }

    // Round outwards. Work in the preview index's coordinates, including its AA margins.
    SKRectI OverviewRect(SKRectI rect, DetailGrid grid)
    {
        double x = _overviewBounds.Width / ((double)_detailOptions.Width * grid.Scale);
        double y = _overviewBounds.Height / ((double)_detailOptions.Height * grid.Scale);
        return new((int)Math.Floor((rect.Left - grid.PhaseX) * x) - 1, (int)Math.Floor((rect.Top - grid.PhaseY) * y) - 1,
            (int)Math.Ceiling((rect.Right - grid.PhaseX) * x) + 1, (int)Math.Ceiling((rect.Bottom - grid.PhaseY) * y) + 1);
    }

    public void ClearDetails() => _detailTiles.Clear();

    public bool DetailsCached(DetailGrid grid, SKRectI window)
    {
        if (_detailSource == null || window.IsEmpty || window.Left < 0 || window.Top < 0) return false;
        for (int y = window.Top / DetailEdge * DetailEdge; y < window.Bottom; y += DetailEdge)
            for (int x = window.Left / DetailEdge * DetailEdge; x < window.Right; x += DetailEdge)
                if (!_detailTiles.ContainsKey(new(grid, x, y))) return false;
        return true;
    }

    /// <summary>
    /// Replay the last immutable DrawIncremental scene at device resolution. The input window
    /// is measured from the scaled map origin. The returned area includes whole intersecting
    /// tiles. As with DrawIncremental the caller serializes access and owns presentation.
    /// </summary>
    public DetailFrame DrawDetails(DetailGrid grid, SKRectI window, CancellationToken token = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var map = _detailSource ?? throw new InvalidOperationException("An incremental preview is required.");
        float scale = grid.Scale;
        if (!(grid.PhaseX >= 0 && grid.PhaseX < 1 && grid.PhaseY >= 0 && grid.PhaseY < 1))
            throw new ArgumentOutOfRangeException(nameof(grid));
        if (!float.IsFinite(scale) || scale <= 0 || scale > 256 ||
            scale * (double)Math.Max(map.Width, map.Height) > 16_777_216)
            throw new ArgumentOutOfRangeException(nameof(grid));
        token.ThrowIfCancellationRequested();
        int width = (int)Math.Ceiling(map.Width * (double)scale + grid.PhaseX);
        int height = (int)Math.Ceiling(map.Height * (double)scale + grid.PhaseY);
        int left = Math.Max(0, window.Left), top = Math.Max(0, window.Top);
        int right = Math.Min(width, window.Right), bottom = Math.Min(height, window.Bottom);
        if (left >= right || top >= bottom) return new(scale, SKRectI.Empty, [], 0);
        left = left / DetailEdge * DetailEdge;
        top = top / DetailEdge * DetailEdge;
        right = Math.Min(width, AlignUp(right));
        bottom = Math.Min(height, AlignUp(bottom));
        int count = (AlignUp(right - left) / DetailEdge) * (AlignUp(bottom - top) / DetailEdge);
        if (count > DetailCapacity) throw new ArgumentOutOfRangeException(nameof(window));
        var area = new SKRectI(left, top, right, bottom);
        long access = ++_access;

        // Join neighbouring misses into small rectangles. A pan generally only draws a strip.
        int rendered = 0;
        for (int y = top; y < bottom; y += DetailEdge)
            for (int x = left; x < right; x += DetailEdge)
            {
                token.ThrowIfCancellationRequested();
                if (_detailTiles.ContainsKey(new(grid, x, y))) continue;
                int end = x + DetailEdge;
                while (end < right && end - x < 4 * DetailEdge && !_detailTiles.ContainsKey(new(grid, end, y))) end += DetailEdge;
                int limit = y + DetailEdge;
                while (limit < bottom && limit - y < 4 * DetailEdge)
                {
                    bool free = true;
                    for (int col = x; col < end; col += DetailEdge)
                        if (_detailTiles.ContainsKey(new(grid, col, limit))) { free = false; break; }
                    if (!free) break;
                    limit += DetailEdge;
                }
                var missing = new SKRectI(x, y, Math.Min(end, right), Math.Min(limit, bottom));
                rendered += DrawBlocks(map, grid, missing, area, token);
            }
        List<DetailTile> tiles = new(count);
        for (int y = top; y < bottom; y += DetailEdge)
            for (int x = left; x < right; x += DetailEdge)
            {
                var block = _detailTiles[new(grid, x, y)];
                block.Access = access;
                tiles.Add(block.Tile);
            }
        return new(scale, area, tiles, rendered);

        static int AlignUp(int x) => (x + DetailEdge - 1) / DetailEdge * DetailEdge;
    }

    int DrawBlocks(Map map, DetailGrid grid, SKRectI missing, SKRectI active, CancellationToken token)
    {
        // Shared global coordinates preserve texture phase. Guard pixels absorb edge AA and
        // filter clipping. Extract only the unpadded interiors for the presentation buffer.
        const int guard = 48;
        var padded = new SKRectI(missing.Left - guard, missing.Top - guard, missing.Right + guard, missing.Bottom + guard);
        using var image = new SKBitmap(padded.Width, padded.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(grid.PhaseX - padded.Left, grid.PhaseY - padded.Top);
        canvas.Scale(grid.Scale, grid.Scale);
        DrawCore(canvas, map, _detailOptions.ShowGrid, _detailOptions.Labels, _detailOptions.Player, _detailOptions.Transparent,
            _preview, OverviewRect(padded, grid));
        canvas.Flush();
        token.ThrowIfCancellationRequested();
        var pixels = image.GetPixelSpan();
        int rendered = 0;
        for (int y = missing.Top; y < missing.Bottom; y += DetailEdge)
            for (int x = missing.Left; x < missing.Right; x += DetailEdge)
            {
                int w = Math.Min(DetailEdge, missing.Right - x);
                int h = Math.Min(DetailEdge, missing.Bottom - y);
                byte[] tile = GC.AllocateUninitializedArray<byte>(w * h * 4);
                for (int row = 0; row < h; row++)
                {
                    int start = (y - padded.Top + row) * image.RowBytes + (x - padded.Left) * 4;
                    pixels.Slice(start, w * 4).CopyTo(tile.AsSpan(row * w * 4));
                }
                if (_detailTiles.Count >= DetailCapacity)
                {
                    var victim = _detailTiles.Where(kv => kv.Key.Grid != grid || !kv.Value.Tile.Bounds.IntersectsWith(active))
                        .MinBy(kv => kv.Value.Access);
                    _detailTiles.Remove(victim.Key);
                }
                _detailTiles.Add(new(grid, x, y), new(new(SKRectI.Create(x, y, w, h), tile), _access));
                rendered++;
            }
        return rendered;
    }
}
