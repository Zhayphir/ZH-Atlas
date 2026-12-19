using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

public sealed partial class MapRenderer
{
    private PreviewFrame? _preview;
    private SKBitmap? _scratch;

    /// <summary>
    /// Render into the caller's persistent premultiplied BGRA bitmap. The map fills the target.
    /// Returns the region that must be transferred to a view which has displayed the preceding
    /// frame. When skipping a presentation, transfer the union of all intervening regions.
    /// Do not edit the bitmap, point arrays or image bytes in place between frames.
    /// </summary>
    public SKRectI DrawIncremental(SKBitmap target, Map map, bool player = false,
        bool grid = true, bool labels = true, bool transparent = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(map.Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(map.Height);
        if (target.ColorType != SKColorType.Bgra8888 || target.AlphaType != SKAlphaType.Premul ||
            target.IsImmutable || target.GetPixels() == IntPtr.Zero)
            throw new ArgumentException("Expected a writable BGRA8888 premultiplied bitmap.", nameof(target));
        var full = SKRectI.Create(target.Width, target.Height);
        try
        {
            // The compositor owns the backing store. Never hold an extra whole image for large exports.
            if ((long)target.Width * target.Height > 8_388_608L)
            {
                InvalidatePreview();
                Render(target, null);
                return full;
            }
            var settings = new PreviewOptions(map.Width, map.Height, map.Seed, map.Land, map.Ocean, map.Coast,
                map.Brightness, map.Saturation, map.Sepia, map.Vignette, map.Grid, map.Cell, map.GridOpacity,
                map.GridColor, player, labels, grid, transparent);
            if (_preview == null || !_preview.Matches(target, settings, map))
                _preview = new PreviewFrame(target, settings, map);
            var changed = _preview.Update(this, map);
            _detailSource = map;
            _detailOptions = settings;
            InvalidateDetails(changed, full);
            if (changed.IsEmpty) return SKRectI.Empty;
            if (changed == full)
            {
                Render(target, null);
                return full;
            }

            // Clipping paths or grids at a dirty edge changes Skia's antialiasing. Replay only
            // intersecting primitives in the original coordinate system, then copy the inner rect.
            if (_scratch == null || _scratch.Info != target.Info)
            {
                _scratch?.Dispose();
                _scratch = new SKBitmap(target.Info);
            }
            Render(_scratch, _preview);
            var from = _scratch.GetPixelSpan();
            var to = target.GetPixelSpan();
            for (int y = changed.Top; y < changed.Bottom; y++)
                from.Slice(y * _scratch.RowBytes + changed.Left * 4, changed.Width * 4)
                    .CopyTo(to.Slice(y * target.RowBytes + changed.Left * 4));
            target.NotifyPixelsChanged();
            return changed;
        }
        catch
        {
            // A failed frame is never a valid baseline for the next update.
            InvalidatePreview();
            throw;
        }

        void Render(SKBitmap image, PreviewFrame? area)
        {
            using var canvas = new SKCanvas(image);
            if (area != null)
            {
                canvas.Save();
                canvas.ClipRect(area.Dirty);
            }
            canvas.Clear(SKColors.Transparent);
            if (area != null) canvas.Restore();
            canvas.Scale((float)image.Width / map.Width, (float)image.Height / map.Height);
            DrawCore(canvas, map, grid, labels, player, transparent, area);
            canvas.Flush();
        }
    }

    private void InvalidatePreview()
    {
        _detailSource = null;
        _detailTiles.Clear();
        _preview = null;
        _scratch?.Dispose();
        _scratch = null;
    }

    private readonly record struct PreviewOptions(int Width, int Height, int Seed, string Land, string Ocean,
        float Coast, float Brightness, float Saturation, float Sepia, float Vignette, GridKind Grid, float Cell,
        float GridOpacity, string GridColor, bool Player, bool Labels, bool ShowGrid, bool Transparent);

    private readonly record struct LayerOptions(Guid Id, bool Visible, bool Secret, bool Sort, float Opacity, Blend Mode,
        bool MaskEnabled, bool MaskInverted, Clip Clip, float Saturation, float Brightness, float Sepia);
    private readonly record struct Entry(Item Item, SKRectI Pixels, bool IncludesDeck = false);

    private sealed class PreviewLayer
    {
        public LayerOptions Options;
        public readonly List<Entry> Entries = [];
        // Keep order stable, but skip runs of unrelated objects during a local redraw.
        public const int PageSize = 64;
        public readonly List<SKRectI> Pages = [];

        public void Rebuild(int page)
        {
            int end = Math.Min((page + 1) * PageSize, Entries.Count);
            var bounds = SKRectI.Empty;
            for (int i = page * PageSize; i < end; i++)
            {
                var b = Entries[i].Pixels;
                if (!b.IsEmpty) bounds = bounds.IsEmpty ? b : SKRectI.Union(bounds, b);
            }
            if (page == Pages.Count) Pages.Add(bounds);
            else Pages[page] = bounds;
        }
        public bool Isolated;
        public bool Dense;
        public int Erasers, MaskStrokes, Stamps, Roads, Biomes;
        public bool NetworkChanged;

        // Only changed references need to be inspected. Keep the conditions used by DrawCore
        // and StampLayerCache, including erasers outside the canvas that force isolation.
        public void Count(Item item, bool player, int delta)
        {
            if (item.Points.Length == 0) return;
            if (StampLayerCache.CanFlatten(item)) Stamps += delta;
            if (item.Opacity <= 0 || player && item.Secret) return;
            if (item.HasBridges) Roads += delta;
            if (item.HasBridges || item.Kind is Kind.River or Kind.Erase or Kind.MaskHide or Kind.MaskReveal
                or Kind.Land or Kind.Water) NetworkChanged = true;
            if (item.Kind == Kind.Erase) Erasers += delta;
            if (item.Kind == Kind.Biome) Biomes += delta;
            if (item.Kind is Kind.MaskHide or Kind.MaskReveal) MaskStrokes += delta;
        }
    }

    private sealed class PreviewFrame(SKBitmap target, PreviewOptions options, Map mapAtStart)
    {
        private readonly IntPtr _pixels = target.GetPixels();
        private readonly Dictionary<string, byte[]> _assets = new(mapAtStart.Assets);
        private readonly BiomeDefinition[] _biomes = [.. mapAtStart.Biomes];
        private readonly SKRectI _full = SKRectI.Create(target.Width, target.Height);
        private readonly PreviewLayer[] _layers = mapAtStart.Layers.Select(_ => new PreviewLayer()).ToArray();
        private readonly float _sx = (float)target.Width / options.Width;
        private readonly float _sy = (float)target.Height / options.Height;
        private bool _initialized;
        private SKShader? _terrain;
        private SKRectI _dirty;
        public SKRectI Dirty => _dirty;
        public CrossingIndex? Crossings { get; private set; }
        public bool HasEraser(int layer) => _layers[layer].Erasers > 0;
        public bool HasMask(int layer) => _layers[layer].MaskStrokes > 0;
        public int DenseCandidate { get; private set; } = -1;
        public bool NativeScale => _sx == 1 && _sy == 1;

        public bool Matches(SKBitmap output, PreviewOptions settings, Map map)
        {
            if (!ReferenceEquals(target, output) || _pixels != output.GetPixels() ||
                _full.Width != output.Width || _full.Height != output.Height || options != settings ||
                _layers.Length != map.Layers.Count || _assets.Count != map.Assets.Count ||
                !_biomes.SequenceEqual(map.Biomes)) return false;
            foreach (var pair in _assets)
                if (!map.Assets.TryGetValue(pair.Key, out var bytes) || !ReferenceEquals(pair.Value, bytes)) return false;
            return true;
        }

        public IEnumerable<Item> Overlapping(int layerIndex, SKRectI? window = null)
        {
            var layer = _layers[layerIndex];
            var query = window ?? _dirty;
            for (int page = 0; page < layer.Pages.Count; page++)
            {
                if (!layer.Pages[page].IntersectsWith(query)) continue;
                int end = Math.Min((page + 1) * PreviewLayer.PageSize, layer.Entries.Count);
                for (int j = page * PreviewLayer.PageSize; j < end; ++j)
                {
                    var entry = layer.Entries[j];
                    if (!entry.Pixels.IsEmpty && entry.Pixels.IntersectsWith(query)) yield return entry.Item;
                }
            }
        }

        private void Include(SKRectI bounds)
        {
            if (bounds.IsEmpty || _dirty == _full) return;
            _dirty = _dirty.IsEmpty ? bounds : SKRectI.Union(_dirty, bounds);
        }

        public SKRectI Update(MapRenderer renderer, Map map)
        {
            DenseCandidate = -1;
            int largest = 1023;
            // ComposeStamps may have prepared a different terrain snapshot on
            // this renderer. Compare identities only. Coast owns the shader.
            bool roads = false, changed = !_initialized || !ReferenceEquals(_terrain, renderer._coast.ClipShader);
            _dirty = changed ? _full : SKRectI.Empty;
            for (int i = 0; i < _layers.Length; i++)
            {
                var l = map.Layers[i];
                var previous = _layers[i];
                var descriptor = new LayerOptions(l.Id, l.Visible, l.Secret, l.SortY, l.Opacity, l.Blend,
                    l.MaskEnabled, l.MaskInverted, l.Clip, l.Saturation, l.Brightness, l.Sepia);
                if (descriptor != previous.Options)
                {
                    _dirty = _full;
                    previous.Options = descriptor;
                    previous.Entries.Clear();
                    previous.Pages.Clear();
                    previous.Erasers = previous.MaskStrokes = previous.Stamps = previous.Roads = previous.Biomes = 0;
                    changed = true;
                }
                if (!l.Visible || l.Opacity <= 0 || options.Player && l.Secret) continue;
                var entries = previous.Entries;
                int oldCount = entries.Count;
                int pendingPage = -1;
                for (int j = 0; j < l.Items.Count; j++)
                {
                    var item = l.Items[j];
                    if (j < oldCount && ReferenceEquals(entries[j].Item, item)) continue;
                    int page = j / PreviewLayer.PageSize;
                    if (pendingPage != page)
                    {
                        if (pendingPage >= 0) previous.Rebuild(pendingPage);
                        pendingPage = page;
                    }
                    previous.Count(item, options.Player, 1);
                    var pixels = Bounds(renderer, map, item);
                    Include(pixels);
                    if (j < oldCount)
                    {
                        previous.Count(entries[j].Item, options.Player, -1);
                        Include(entries[j].Pixels);
                        entries[j] = new(item, pixels);
                    }
                    else entries.Add(new(item, pixels));
                }
                for (int j = l.Items.Count; j < oldCount; j++)
                {
                    previous.Count(entries[j].Item, options.Player, -1);
                    Include(entries[j].Pixels);
                }
                if (l.Items.Count < oldCount)
                {
                    entries.RemoveRange(l.Items.Count, oldCount - l.Items.Count);
                    int keep = (entries.Count + PreviewLayer.PageSize - 1) / PreviewLayer.PageSize;
                    previous.Pages.RemoveRange(keep, previous.Pages.Count - keep);
                    if (keep > 0 && keep - 1 != pendingPage) previous.Rebuild(keep - 1);
                }
                if (pendingPage >= 0) previous.Rebuild(pendingPage);
                bool isolated = l.Opacity < 1 || l.Blend != Blend.Normal || previous.Erasers > 0;
                bool dense = l.Items.Count >= 1024 && previous.Stamps == l.Items.Count;
                if (dense && l.Items.Count > largest)
                {
                    largest = l.Items.Count;
                    DenseCandidate = i;
                }
                // Isolation and dense cache selection can change rounding outside the edited object.
                if (previous.Isolated != isolated || previous.Dense != dense || dense && oldCount != entries.Count ||
                    previous.Biomes > 0 && previous.NetworkChanged)
                    _dirty = _full;
                roads |= previous.Roads != 0;
                changed |= previous.NetworkChanged;
                previous.NetworkChanged = false;
                previous.Isolated = isolated;
                previous.Dense = dense;
            }
            // Any terrain mutation invalidates the full frame. Resolve that one
            // raster before crossing masks sample it, and reuse it in DrawCore.
            if (_dirty == _full)
            {
                renderer._coast.Prepare(map, renderer.Texture(map.Land), renderer.Texture(map.Ocean),
                    options.Player, options.Transparent);
                _terrain = renderer._coast.ClipShader;
            }
            // Material strokes never change topology, the land snapshot, or
            // the crossing plan. Invalidate their old and new paint extents only.
            var materialBounds = renderer._coast.PrepareMaterials(renderer, map, options.Player,
                renderer.Texture(map.Land), renderer.Texture(map.Ocean));
            if (!materialBounds.IsEmpty) Include(PixelBounds(materialBounds));
            if (changed && (roads || Crossings != null))
            {
                // Dirty the old and new extents of the decks. A changed river can
                // affect an untouched, later road beyond its ordinary stroke bounds.
                var next = roads ? CrossingIndex.Create(map, options.Player, renderer._coast.ClipShader) : null;
                if (Crossings != null || next != null)
                    foreach (var layer in _layers)
                        for (int j = 0; j < layer.Entries.Count; j++)
                        {
                            var entry = layer.Entries[j];
                            var owner = entry.Item;
                            if (owner.Kind != Kind.River && !owner.HasBridges ||
                                entry.IncludesDeck && next?.Unchanged(owner, Crossings) == true) continue;
                            var oldDeck = Crossings?.Coverage(owner);
                            var newDeck = next?.Coverage(owner);
                            if (oldDeck == null && newDeck == null) continue;
                            var bounds = Bounds(renderer, map, owner);
                            if (oldDeck != null) Include(PixelBounds(oldDeck.Value));
                            if (newDeck != null)
                            {
                                var pixels = PixelBounds(newDeck.Value);
                                Include(pixels);
                                if (!pixels.IsEmpty) bounds = bounds.IsEmpty ? pixels : SKRectI.Union(bounds, pixels);
                            }
                            layer.Entries[j] = new(owner, bounds, newDeck != null);
                            layer.Rebuild(j / PreviewLayer.PageSize);
                        }
                Crossings = next;
            }
            _initialized = true;
            return _dirty;
        }

        private SKRectI Bounds(MapRenderer renderer, Map map, Item item)
        {
            if (item.Points.Length == 0 || item.Opacity <= 0 || options.Player && item.Secret ||
                !options.Labels && item.Kind == Kind.Text) return SKRectI.Empty;
            // A changed mask can affect soft edges and clipped paint on unrelated layers.
            // A biome is sampled as a continuous field across all its strokes.
            if (item.Kind is Kind.Land or Kind.Water or Kind.MaskHide or Kind.MaskReveal or Kind.Biome ||
                item.HandlesIn != null || item.HandlesOut != null ||
                item.Pressure != null) return _full;
            var origin = item.Points[0];
            SKRect rect;
            if (item.Kind == Kind.Stamp)
            {
                rect = renderer._sprites.Bounds(map, item);
            }
            else if (item.Kind == Kind.Text)
            {
                if (item.Points.Length != 1 || item.TextAlign != 1 || item.Tracking != 0 ||
                    item.LineHeight != 1 || item.Arc != 0 || item.Glow != 0 ||
                    item.Text.Contains('\n') || item.Text.Contains('\r')) return _full;
                var font = renderer.CachedFont(item);
                float width = font.MeasureText(item.Text, out SKRect ink);
                float horizontal = Math.Max(Math.Abs(ink.Left - width / 2), Math.Abs(ink.Right - width / 2));
                float vertical = Math.Max(Math.Abs(ink.Top), Math.Abs(ink.Bottom))
                    + Math.Abs(font.Metrics.Ascent + font.Metrics.Descent) / 2;
                // Rotation, shadow, outline, font hinting and negative side bearings.
                float radius = horizontal + vertical + item.Size * .65f;
                rect = new(origin.X - radius, origin.Y - radius, origin.X + radius, origin.Y + radius);
            }
            else
            {
                float l = origin.X, t = origin.Y, r = l, b = t;
                foreach (var p in item.Points)
                {
                    l = Math.Min(l, p.X);
                    r = Math.Max(r, p.X);
                    t = Math.Min(t, p.Y);
                    b = Math.Max(b, p.Y);
                }
                // A Catmull–Rom control point extends by at most one sixth of its coordinate span.
                float margin = Math.Max(item.Size, 1) * 1.2f;
                if (item.Kind is Kind.Paint or Kind.Erase)
                    margin += Math.Min(48, item.Size * item.Softness * .18f) * 4;
                float dx = margin + (item.Smooth ? (r - l) / 6 : 0);
                float dy = margin + (item.Smooth ? (b - t) / 6 : 0);
                rect = new(l - dx, t - dy, r + dx, b + dy);
            }
            return PixelBounds(rect);
        }

        private SKRectI PixelBounds(SKRect rect)
        {
            int left = (int)Math.Clamp(MathF.Floor(rect.Left * _sx) - 4, 0, target.Width);
            int top = (int)Math.Clamp(MathF.Floor(rect.Top * _sy) - 4, 0, target.Height);
            int right = (int)Math.Clamp(MathF.Ceiling(rect.Right * _sx) + 4, 0, target.Width);
            int bottom = (int)Math.Clamp(MathF.Ceiling(rect.Bottom * _sy) + 4, 0, target.Height);
            return new SKRectI(left, top, right, bottom);
        }
    }
}
