using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Cache one dense stamp layer while the whole map is visible at or below 1:1.
/// At higher zoom we draw the source sprites again to retain their full resolution.
/// </summary>
internal sealed class StampLayerCache : IDisposable
{
    private SKSurface? _surface;
    private SKImage? _snapshot;
    private Guid _id;
    private bool _sort, _player;
    private readonly List<Item> _previous = [];
    private Dictionary<string, byte[]> _assets = [];
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear);

    // A base that picks up local chroma needs the live backdrop, not an
    // isolated transparent intermediate. Keep the normal dense path for fades.
    internal static bool CanFlatten(Item i) => i.Kind == Kind.Stamp && i.Grounding is not { Tint: > 0 };

    public static Layer? Candidate(SKCanvas c, Map map, bool player, int? indexedLayer = null)
    {
        var transform = c.TotalMatrix;
        if ((long)map.Width * map.Height > 8_388_608 || Math.Abs(transform.ScaleX) > 1 ||
            Math.Abs(transform.ScaleY) > 1 || transform.SkewX != 0 || transform.SkewY != 0) return null;
        if (indexedLayer is int index) return index >= 0 ? map.Layers[index] : null;
        Layer? selected = null;
        int count = 1023;
        foreach (var layer in map.Layers)
        {
            if (!layer.Visible || layer.Opacity <= 0 || player && layer.Secret || layer.Items.Count <= count) continue;
            if (!layer.Items.All(i => CanFlatten(i) && i.Points.Length > 0)) continue;
            selected = layer;
            count = layer.Items.Count;
        }
        return selected;
    }

    private bool SameAssets(Map map) => _assets.Count == map.Assets.Count &&
        _assets.All(pair => map.Assets.TryGetValue(pair.Key, out var bytes) && ReferenceEquals(pair.Value, bytes));

    public void ReleaseIfUnused(Map map)
    {
        if (_snapshot != null && !map.Layers.Any(layer => layer.Id == _id)) Dispose();
    }

    public void Draw(SKCanvas canvas, Map map, Layer layer, bool player, Sprites sprites)
    {
        var items = layer.Items;
        bool resized = _snapshot == null || _snapshot.Width != map.Width || _snapshot.Height != map.Height;
        bool rebuild = resized || _id != layer.Id || _sort != layer.SortY || _player != player || !SameAssets(map);
        int start = 0, end = items.Count - 1, oldEnd = _previous.Count - 1;
        if (!rebuild)
        {
            while (start <= end && start <= oldEnd && ReferenceEquals(items[start], _previous[start])) start++;
            if (start == items.Count && start == _previous.Count)
            {
                canvas.DrawImage(_snapshot!, 0, 0, Sampling);
                return;
            }
            while (end >= start && oldEnd >= start && ReferenceEquals(items[end], _previous[oldEnd]))
            {
                end--;
                oldEnd--;
            }
        }
        _snapshot?.Dispose();
        _snapshot = null;
        if (resized)
        {
            _surface?.Dispose();
            _surface = SKSurface.Create(new SKImageInfo(map.Width, map.Height));
        }
        var c = _surface!.Canvas;
        int saved = c.Save();
        try
        {
            if (!rebuild && end - start + oldEnd - start < 32)
            {
                // An item's previous footprint must also be restored on move, removal and rotation.
                var area = sprites.Bounds(map, start <= end ? items[start] : _previous[start]);
                for (int i = start + 1; i <= end; i++) area = SKRect.Union(area, sprites.Bounds(map, items[i]));
                for (int i = start; i <= oldEnd; i++) area = SKRect.Union(area, sprites.Bounds(map, _previous[i]));
                c.ClipRect(new SKRect(MathF.Floor(area.Left) - 2, MathF.Floor(area.Top) - 2,
                    MathF.Ceiling(area.Right) + 2, MathF.Ceiling(area.Bottom) + 2));
            }
            c.Clear(SKColors.Transparent);
            IEnumerable<Item> ordered = layer.SortY ? items.OrderBy(i => i.Points[0].Y) : items;
            foreach (var item in ordered)
                if (item.Opacity > 0 && (!player || !item.Secret)) sprites.Draw(c, map, item);
        }
        finally
        {
            c.RestoreToCount(saved);
        }
        _snapshot = _surface.Snapshot();
        _previous.Clear();
        _previous.AddRange(items);
        _assets = new(map.Assets);
        _sort = layer.SortY;
        _player = player;
        _id = layer.Id;
        canvas.DrawImage(_snapshot, 0, 0, Sampling);
    }

    public void Dispose()
    {
        _snapshot?.Dispose();
        _surface?.Dispose();
        _snapshot = null;
        _surface = null;
        _previous.Clear();
        _assets.Clear();
    }
}
