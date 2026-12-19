using System.Buffers;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// The mask is replayed in map coordinates, independent of viewport and export strip.
/// A chamfer transform propagates both distance and brush roughness from the nearest shore.
/// </summary>
internal sealed partial class Coast : IDisposable
{
    private readonly record struct Shape(Item Item, float Alpha);
    private readonly record struct Settings(int Width, int Height, int Seed, float Intensity,
        string Land, string Sea, bool Transparent);
    private Settings _settings;
    private List<Shape> _previous = [];
    private SKBitmap? _composite, _mask;
    private SKImage? _image;
    private SKShader? _clip;
    private const int Influence = 88;
    private float _sx, _sy;
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear);

    public SKShader ClipShader => _clip!;

    LandSurface? surface;

    // Read on the UI thread only when its frame matches the document. Workers receive bytes
    // copied from the current mask, never a reference to native pixels that Skia can rewrite.
    public LandSurface Snapshot()
    {
        if (surface != null) return surface;
        var mask = _mask ?? throw new InvalidOperationException("No terrain frame");
        // An enclosed coastal speck can be mistaken for a hand-drawn lake.
        // Only re-evaluate the original terrain if a rail actually encounters
        // one. The shape list is replaced on edits, never mutated in place.
        var shapes = _previous;
        int columns = mask.Width, rows = mask.Height;
        float sx = _sx, sy = _sy;
        return surface = new LandSurface(mask, _settings.Width, _settings.Height, () =>
        {
            using var raw = new SKBitmap(columns, rows, SKColorType.Bgra8888, SKAlphaType.Opaque);
            ReplayTerrain(raw, shapes, sx, sy);
            var cells = new System.Collections.BitArray(columns * rows);
            var bytes = raw.GetPixelSpan();
            for (int i = 0; i < cells.Length; i++) cells[i] = bytes[4 * i + 2] >= 128;
            return cells;
        });
    }

    public bool Contains(Pt position)
    {
        if (_mask is null || position.X < 0 || position.Y < 0 ||
            position.X >= _settings.Width || position.Y >= _settings.Height) return false;
        return _mask.GetPixel(Math.Min((int)(position.X * _sx), _mask.Width - 1),
                              Math.Min((int)(position.Y * _sy), _mask.Height - 1)).Alpha >= 128;
    }

    public Pt[] Contour(Pt point)
    {
        if (_mask is null || !(point.X >= 0 && point.Y >= 0 &&
            point.X < _settings.Width && point.Y < _settings.Height)) return [];
        return Bucket.Trace(_mask, point, _settings.Width, _settings.Height);
    }

    public void Draw(SKCanvas canvas, Map map, SKBitmap land, SKBitmap ocean, bool player, bool transparent,
        MapRenderer renderer, bool isolated = false)
    {
        Prepare(map, land, ocean, player, transparent);
        PrepareMaterials(renderer, map, player, land, ocean);
        if (!isolated) DrawCached(canvas);
        else if (_materials != null)
            canvas.DrawBitmap(_materials, SKRect.Create(map.Width, map.Height), Sampling);
    }

    // A clipped eraser can affect whether a crossing exists. The preview must
    // resolve its terrain before planning crossings, not a frame later.
    public void Prepare(Map map, SKBitmap land, SKBitmap ocean, bool player, bool transparent)
    {
        var next = new List<Shape>();
        foreach (var layer in map.Layers)
        {
            if (!layer.Visible || layer.Opacity <= 0 || player && layer.Secret) continue;
            foreach (var item in layer.Items)
            {
                if (item.Kind is not (Kind.Land or Kind.Water) || item.Points.Length == 0 ||
                    item.Opacity <= 0 || player && item.Secret) continue;
                next.Add(new(item, layer.Opacity * item.Opacity));
            }
        }
        var settings = new Settings(map.Width, map.Height, map.Seed, map.Coast, map.Land, map.Ocean, transparent);
        if (settings != _settings || _image == null || !next.SequenceEqual(_previous))
        {
            bool full = _settings != settings || _image == null;
            if (_composite == null || map.Width != _settings.Width || map.Height != _settings.Height)
            {
                _composite?.Dispose();
                _mask?.Dispose();
                // Cap only the raster backdrop. Strokes, graphics and labels render directly at target DPI.
                double scale = Math.Min(1d, Math.Sqrt(8_388_608d / ((double)map.Width * map.Height)));
                int w = Math.Clamp((int)Math.Ceiling(map.Width * scale), 1, 16384);
                int h = Math.Clamp((int)Math.Ceiling(map.Height * scale), 1, 16384);
                _sx = w / (float)map.Width;
                _sy = h / (float)map.Height;
                _composite = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
                _mask = new SKBitmap(w, h, SKColorType.Alpha8, SKAlphaType.Premul);
                ResetDepth(w, h);
            }

            SKRectI dirty = full ? SKRectI.Create(_composite.Width, _composite.Height) : Changes(next);
            if (dirty.Width > 0 && dirty.Height > 0)
            {
                _clip?.Dispose();
                _image?.Dispose();
                _image = null;
                _settings = settings;
                surface = null;
                Rasterize(next, land, ocean, dirty);
                _composite.NotifyPixelsChanged();
                _mask!.NotifyPixelsChanged();
                _image = SKImage.FromBitmap(_composite);
                _clip = _mask.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Sampling,
                    SKMatrix.CreateScale(1 / _sx, 1 / _sy));
            }
            _previous = next;
        }
    }

    // Called only after Prepare for the current terrain, palette, opacity and audience.
    public void DrawCached(SKCanvas canvas) =>
        canvas.DrawImage(_image!, SKRect.Create(_settings.Width, _settings.Height), Sampling);

    private SKRectI Changes(List<Shape> next)
    {
        int first = 0, oldEnd = _previous.Count - 1, newEnd = next.Count - 1;
        while (first <= oldEnd && first <= newEnd && _previous[first] == next[first]) first++;
        while (oldEnd >= first && newEnd >= first && _previous[oldEnd] == next[newEnd])
        {
            oldEnd--;
            newEnd--;
        }
        float l = _settings.Width, t = _settings.Height, r = 0, b = 0;
        void Extend(Item item)
        {
            float radius = item.Size / 2 + Influence;
            foreach (var p in item.Points)
            {
                l = Math.Min(l, p.X - radius);
                t = Math.Min(t, p.Y - radius);
                r = Math.Max(r, p.X + radius);
                b = Math.Max(b, p.Y + radius);
            }
        }
        for (int i = first; i <= oldEnd; i++) Extend(_previous[i].Item);
        for (int i = first; i <= newEnd; i++) Extend(next[i].Item);
        return new SKRectI(Math.Max(0, (int)(l * _sx) - 4), Math.Max(0, (int)(t * _sy) - 4),
            Math.Min(_composite!.Width, (int)(r * _sx) + 4), Math.Min(_composite.Height, (int)(b * _sy) + 4));
    }

    private static void ReplayTerrain(SKBitmap raw, List<Shape> shapes, float sx, float sy)
    {
        using (var c = new SKCanvas(raw))
        using (var pen = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round })
        {
            c.Clear(SKColors.Black);
            c.Scale(sx, sy);
            foreach (var shape in shapes)
            {
                var item = shape.Item;
                byte amplitude = MapRenderer.Alpha(item.Roughness * (item.Size == 0 ? 1 : Math.Min(1, item.Size / 70f)));
                // R stores membership, G and B retain roughness for land and ocean brushes.
                pen.Color = item.Kind == Kind.Land
                    ? new SKColor(255, amplitude, 0, MapRenderer.Alpha(shape.Alpha))
                    : new SKColor(0, 0, amplitude, MapRenderer.Alpha(shape.Alpha));
                Geometry.Brush(c, item, pen);
            }
        }
    }

    private uint Shade(uint color, uint land, byte a, float d, float relief)
    {
        float k = _settings.Intensity;
        if (k > 0 && d is > -60 and < 15)
        {
            if (a >= 128)
            {
                float beach = Math.Clamp((8 + relief * 8 - d) / 7, 0, 1);
                color = Pigments.MixColor(color, 0xF9DC9A, beach * .89f * k);
                color = Pigments.MixColor(color, 0x644C33, (1.55f - d) * k);
            }
            else
            {
                float shallow = 1 + d / 60;
                color = Pigments.MixColor(color, 0x85CFB5, shallow * shallow * k * .81f);
                float surf = .72f * Math.Clamp(1 + (d + 1) / 3, 0, 1);
                float ring = Math.Max(.36f - .29f * Math.Abs(d + 7), .18f - .15f * Math.Abs(d + 13));
                color = Pigments.MixColor(color, 0xFAF4CF, (surf + Math.Max(0, ring)) * k);
                color = Pigments.MixColor(color, 0x213734, (1 + d) * .78f * k);
            }
        }
        if (_settings.Transparent)
        {
            if (a == 0) color = 0;
            else if (a != 255) color = (Pigments.MixColor(0, a < 128 ? land : color, a / 255f) & 0xFFFFFF) | ((uint)a << 24);
        }
        return color;
    }

    private unsafe void Rasterize(List<Shape> shapes, SKBitmap land, SKBitmap ocean, SKRectI dirty)
    {
        int halo = (int)Math.Ceiling(Influence * Math.Max(_sx, _sy)) + 4;
        int left = Math.Max(0, dirty.Left - halo), top = Math.Max(0, dirty.Top - halo);
        int w = Math.Min(_composite!.Width, dirty.Right + halo) - left;
        int h = Math.Min(_composite.Height, dirty.Bottom + halo) - top;
        // Skia may tessellate circles differently when a subset clips the primitive.
        // Replay at a stable origin, then restrict the distance and colour work to the dirty area.
        using var raw = new SKBitmap(_composite.Width, _composite.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        ReplayTerrain(raw, shapes, _sx, _sy);
        uint* input = (uint*)raw.GetPixels();
        uint* output = (uint*)_composite.GetPixels();
        byte* coverage = (byte*)_mask!.GetPixels();
        uint* sand = (uint*)land.GetPixels();
        uint* water = (uint*)ocean.GetPixels();
        int stride = _mask.RowBytes;
        int width = _composite.Width;
        int[] distances = ArrayPool<int>.Shared.Rent(w * h);
        try
        {
            Distance(input + top * width + left, distances, w, h, width);
            float inv = 1 / (_sx * 8);
            Parallel.For(dirty.Top, dirty.Bottom, y =>
            {
                int v = (int)(y / _sy) + _settings.Seed;
                int start = (y - top) * w - left;
                for (int x = dirty.Left; x < dirty.Right; x++)
                {
                    int u = (int)(x / _sx) + _settings.Seed;
                    int i = start + x;
                    int j = Pigments.Index(u, v);
                    bool solid = input[y * width + x] >= 0xFF800000u;
                    int packed = distances[i];
                    float d = (packed >> 8) * inv * (solid ? 1 : -1);
                    float n = Pigments.Noise(v + 37, u * 2);
                    float relief = Pigments.Noise(u * 3, v * 3) * .68f + Pigments.Noise(v * 8, u * 8) * .32f;
                    if (Math.Abs(d) < 34)
                    {
                        float warp = Math.Clamp((n * 18 + relief * 16 + Pigments.Noise(u * 19, v * 19) * 5), -23, 23);
                        d += warp * ((packed & 255) / 255f) * Math.Clamp((34 - Math.Abs(d)) / 11, 0, 1);
                    }
                    byte a = MapRenderer.Alpha(.5f + d * _sx);
                    coverage[y * stride + x] = a;
                    StoreDepth(x, y, d);
                    output[y * width + x] = Shade(a >= 128 ? sand[j] : water[j], sand[j], a, d, relief);
                }
            });
        }
        finally
        {
            ArrayPool<int>.Shared.Return(distances);
        }
        GC.KeepAlive(land);
        GC.KeepAlive(ocean);
    }

    // High bits = distance in eighths of a texel. Low byte = roughness of the nearest edge.
    private static unsafe void Distance(uint* input, int[] field, int w, int h, int stride)
    {
        const int step = 8 << 8, diagonal = 11 << 8;
        static int Edge(uint l, uint r)
        {
            if (((l ^ r) & 0x800000) == 0) return 1 << 28;
            uint near = (l & 255) > 0 || (r & 255) > 0 ? (l | r) & 255 : ((l | r) >> 8) & 255;
            return (4 << 8) | (int)near;
        }
        for (int y = 0; y < h; y++)
            for (int x = 0, i = y * w; x < w; x++, i++)
            {
                int d = 1 << 28;
                int j = y * stride + x;
                if (x > 0) d = Math.Min(Edge(input[j], input[j - 1]), field[i - 1] + step);
                if (x < w - 1) d = Math.Min(d, Edge(input[j], input[j + 1]));
                if (y > 0)
                {
                    d = Math.Min(d, Math.Min(Edge(input[j], input[j - stride]), field[i - w] + step));
                    if (x > 0) d = Math.Min(d, field[i - w - 1] + diagonal);
                    if (x < w - 1) d = Math.Min(d, field[i - w + 1] + diagonal);
                }
                if (y < h - 1) d = Math.Min(d, Edge(input[j], input[j + stride]));
                field[i] = d;
            }
        for (int y = h - 1; y >= 0; y--)
            for (int x = w - 1, i = y * w + x; x >= 0; x--, i--)
            {
                int d = field[i];
                if (x < w - 1) d = Math.Min(d, field[i + 1] + step);
                if (y < h - 1)
                {
                    d = Math.Min(d, field[i + w] + step);
                    if (x > 0) d = Math.Min(d, field[i + w - 1] + diagonal);
                    if (x < w - 1) d = Math.Min(d, field[i + w + 1] + diagonal);
                }
                field[i] = d;
            }
    }

    public void Dispose()
    {
        DisposeMaterials();
        _clip?.Dispose();
        _image?.Dispose();
        _mask?.Dispose();
        _composite?.Dispose();
    }
}
