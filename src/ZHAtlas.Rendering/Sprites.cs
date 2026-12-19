using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Bounded cache of decoded images with baked outline and shadow variants.</summary>
internal sealed class Sprites(string folder) : IDisposable
{
    private readonly record struct Key(string Asset, bool Shadow, bool Outline, GroundingSettings? Grounding, float Opacity);
    private sealed record Sprite(SKImage Image, SKImage? Tint, int Row, int Margin, byte[]? Bytes, LinkedListNode<Key> Node)
    {
        public long Cost => (long)Image.Width * (Image.Height + (Tint?.Height ?? 0)) * 4;
        public void Release() { Image.Dispose(); Tint?.Dispose(); }
    }

    private const long Capacity = 96L * 1024 * 1024;
    private long _cost;
    private SKPaint? _opaque;
    private readonly LinkedList<Key> _recent = new();
    private readonly Dictionary<Key, Sprite> _images = [];
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear);

    private Sprite? Get(Map map, Item item)
    {
        var ground = item.Kind == Kind.Stamp && item.Grounding is { Fade: > 0 } or { Tint: > 0 } ? item.Grounding : null;
        var key = new Key(item.Asset, item.Shadow, item.Outline, ground, ground?.Tint > 0 ? item.Opacity : 1);
        map.Assets.TryGetValue(key.Asset, out var bytes);
        if (_images.TryGetValue(key, out var image))
        {
            if (ReferenceEquals(bytes, image.Bytes))
            {
                if (_recent.First != image.Node)
                {
                    _recent.Remove(image.Node);
                    _recent.AddFirst(image.Node);
                }
                return image;
            }
            Remove(image);
        }
        using var stream = Open(key.Asset, bytes);
        if (stream is null) return null;
        using var codec = SKCodec.Create(stream);
        if (codec == null || codec.Info.Width > 16384 || codec.Info.Height > 16384 ||
            (long)codec.Info.Width * codec.Info.Height > 32L * 1024 * 1024 ||
            codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp)) return null;
        using var bitmap = ground == null ? SKBitmap.Decode(codec) :
            SKBitmap.Decode(codec, new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        if (bitmap == null) return null;
        bitmap.SetImmutable();
        int radius = Math.Max(1, Math.Min(bitmap.Width, bitmap.Height) / 85);
        int margin = item.Shadow || item.Outline ? 4 * radius : 0;
        SKImage styled;
        SKImage? baseTint = null;
        int row = 0;
        if (ground != null)
        {
            var foot = StampFoot.Measure(bitmap);
            using var composed = new SKBitmap(bitmap.Width + 2 * margin, bitmap.Height + 2 * margin,
                SKColorType.Bgra8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(composed)) Decorate(canvas);
            (baseTint, row) = foot.Bake(bitmap, composed, margin, ground, key.Opacity);
            composed.SetImmutable();
            styled = SKImage.FromBitmap(composed);
        }
        else if (margin != 0)
        {
            using var pane = SKSurface.Create(new SKImageInfo(bitmap.Width + 2 * margin, bitmap.Height + 2 * margin));
            Decorate(pane.Canvas);
            styled = pane.Snapshot();
        }
        else styled = SKImage.FromBitmap(bitmap);
        image = new Sprite(styled, baseTint, row, margin, bytes, new LinkedListNode<Key>(key));
        while (_cost + image.Cost > Capacity && _recent.Last != null)
            Remove(_images[_recent.Last.Value]);
        _recent.AddFirst(image.Node);
        _images.Add(key, image);
        _cost += image.Cost;
        return image;

        void Decorate(SKCanvas canvas)
        {
            canvas.Clear(SKColors.Transparent);
            using var tint = new SKPaint();
            if (key.Shadow)
            {
                using var filter = SKColorFilter.CreateBlendMode(new SKColor(33, 23, 17, 85), SKBlendMode.SrcIn);
                tint.ColorFilter = filter;
                canvas.DrawBitmap(bitmap, margin + radius * 1.5f, margin + radius * 2, Sampling, tint);
            }
            if (key.Outline)
            {
                using var filter = SKColorFilter.CreateBlendMode(new SKColor(255, 239, 194, 155), SKBlendMode.SrcIn);
                tint.ColorFilter = filter;
                canvas.DrawBitmap(bitmap, margin - radius, margin, Sampling, tint);
                canvas.DrawBitmap(bitmap, margin + radius, margin, Sampling, tint);
                canvas.DrawBitmap(bitmap, margin, margin - radius, Sampling, tint);
                canvas.DrawBitmap(bitmap, margin, margin + radius, Sampling, tint);
            }
            canvas.DrawBitmap(bitmap, margin, margin, Sampling);
        }
    }

    private Stream? Open(string id, byte[]? data)
    {
        if (data != null) return new MemoryStream(data, false);
        if (id.Length is 0 or > 155 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_')) return null;
        string path = Path.Combine(folder, id + ".png");
        return File.Exists(path) ? File.OpenRead(path) : null;
    }

    public SKShader Pattern(Map map, Item item)
    {
        var source = Get(map, item with { Outline = false, Shadow = false })
            ?? throw new InvalidDataException($"Missing texture: {item.Asset}");
        return source.Image.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat,
            Sampling, MapRenderer.TextureMatrix(item));
    }

    private void Remove(Sprite sprite)
    {
        _cost -= sprite.Cost;
        _images.Remove(sprite.Node.Value);
        _recent.Remove(sprite.Node);
        sprite.Release();
    }

    public SKRect Bounds(Map map, Item item)
    {
        if (TryExtent(map, item, out var extent)) return extent;
        var p = item.Points[0];
        float radius = item.Size / 2 + 2;
        return new SKRect(p.X - radius, p.Y - radius, p.X + radius, p.Y + radius);
    }

    // Tight enough for capturing a transparent stamp, including its baked
    // outline, shadow and original aspect ratio. Never capture a missing-image marker.
    public bool TryExtent(Map map, Item item, out SKRect extent)
    {
        var sprite = Get(map, item);
        extent = default;
        if (sprite == null) return false;
        var p = item.Points[0];
        float unit = item.Size / (sprite.Image.Width - 2 * sprite.Margin);
        var (sin, cos) = MathF.SinCos(item.Angle * MathF.PI / 180f);
        float dx = (Math.Abs(cos) * sprite.Image.Width + Math.Abs(sin) * sprite.Image.Height) * unit / 2;
        float dy = (Math.Abs(cos) * sprite.Image.Height + Math.Abs(sin) * sprite.Image.Width) * unit / 2;
        extent = new(p.X - dx, p.Y - dy, p.X + dx, p.Y + dy);
        return true;
    }

    public void Draw(SKCanvas canvas, Map map, Item item)
    {
        var sprite = Get(map, item);
        var p = item.Points[0];
        if (sprite == null)
        {
            using var stroke = new SKPaint
            {
                Color = new SKColor(231, 44, 45),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2,
                IsAntialias = true
            };
            using var dash = SKPathEffect.CreateDash([6, 3], 0);
            stroke.PathEffect = dash;
            float d = item.Size / 2;
            canvas.DrawRect(p.X - d, p.Y - d, item.Size, item.Size, stroke);
            canvas.DrawLine(p.X - d, p.Y - d, p.X + d, p.Y + d, stroke);
            canvas.DrawLine(p.X - d, p.Y + d, p.X + d, p.Y - d, stroke);
            return;
        }
        float unit = item.Size / (sprite.Image.Width - 2 * sprite.Margin);
        float w = unit * sprite.Image.Width, h = unit * sprite.Image.Height;
        float radius = item.Angle == 0 ? Math.Max(w, h) / 2 : (w + h) / 2;
        if (canvas.QuickReject(new SKRect(p.X - radius, p.Y - radius, p.X + radius, p.Y + radius))) return;
        if (sprite.Tint == null && item.Angle == 0 && !item.FlipX && !item.FlipY && item.Opacity == 1 &&
            item.Saturation == 1 && item.Brightness == 1 && item.Hue == 0 && item.Contrast == 1)
        {
            _opaque ??= new SKPaint { IsAntialias = true };
            canvas.DrawImage(sprite.Image, SKRect.Create(p.X - w / 2, p.Y - h / 2, w, h), Sampling, _opaque);
            return;
        }
        _paint.Color = sprite.Tint == null ? SKColors.White.WithAlpha(MapRenderer.Alpha(item.Opacity)) : SKColors.White;
        using var tone = MapRenderer.Filter(item.Saturation, item.Brightness, 0);
        using var hue = ChromaticAdjustment(item);
        using var combined = hue != null && tone != null ? SKColorFilter.CreateCompose(hue, tone) : null;
        _paint.ColorFilter = combined ?? hue ?? tone;
        bool transform = item.Angle != 0 || item.FlipX || item.FlipY;
        if (transform)
        {
            canvas.Save();
            MapRenderer.Transform(canvas, item);
        }
        float left = (transform ? 0 : p.X) - w / 2, top = (transform ? 0 : p.Y) - h / 2;
        try
        {
            if (sprite.Tint != null)
            {
                _paint.BlendMode = SKBlendMode.Luminosity;
                canvas.DrawImage(sprite.Tint, SKRect.Create(left, top + sprite.Row * unit, w, sprite.Tint.Height * unit), Sampling, _paint);
                _paint.BlendMode = SKBlendMode.SrcOver;
            }
            canvas.DrawImage(sprite.Image, SKRect.Create(left, top, w, h), Sampling, _paint);
        }
        finally
        {
            if (sprite.Tint != null) _paint.BlendMode = SKBlendMode.SrcOver;
            if (transform) canvas.Restore();
        }
    }

    // Rotate RGB about the neutral axis, then apply contrast around half-intensity.
    static SKColorFilter? ChromaticAdjustment(Item item)
    {
        if (item.Hue == 0 && item.Contrast == 1) return null;
        float angle = item.Hue * MathF.PI / 180f;
        float cos = MathF.Cos(angle), sin = MathF.Sin(angle) / MathF.Sqrt(3f);
        float k = item.Contrast, bias = 127.5f * (1 - k);
        float a = k * (cos + (1 - cos) / 3), b = k * ((1 - cos) / 3 - sin), d = k * ((1 - cos) / 3 + sin);
        return SKColorFilter.CreateColorMatrix([a, b, d, 0, bias, d, a, b, 0, bias, b, d, a, 0, bias, 0, 0, 0, 1, 0]);
    }

    public void Dispose()
    {
        foreach (var sprite in _images.Values) sprite.Release();
        _recent.Clear();
        _images.Clear();
        _opaque?.Dispose();
        _paint.Dispose();
    }
}
