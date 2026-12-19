using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Premultiplied BGRA pixels. Bounds are in map units for terrain and
/// in multiples of unrotated stamp width for reusable image previews.</summary>
public sealed record PlacementRaster(int Width, int Height, SKRect Bounds, byte[] Pixels);

/// <summary>Creates isolated overlays without touching a view's renderer, frame cache or project.</summary>
public static class PlacementOverlay
{
    // Bake the renderer's own sprite and effects once. Position, rotation, flips,
    // transparency and zoom are cheap transforms on the resulting bitmap.
    public static PlacementRaster? Stamp(string asset, byte[]? data, bool outline, bool shadow, string? folder = null,
        GroundingSettings? grounding = null)
    {
        using var sprites = new Sprites(folder ?? Path.Combine(AppContext.BaseDirectory, "assets", "stamps"));
        var map = new Map();
        if (data != null) map.Assets[asset] = data;
        var item = new Item
        {
            Kind = Kind.Stamp, Asset = asset, Points = [default], Size = 1,
            Shadow = shadow, Outline = outline, Grounding = grounding
        };
        if (!sprites.TryExtent(map, item, out var box)) return null;
        float scale = 768 / Math.Max(box.Width, box.Height);
        int w = Math.Max(1, (int)MathF.Round(box.Width * scale));
        int h = Math.Max(1, (int)MathF.Round(box.Height * scale));
        using var image = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(image))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(w * .5f, h * .5f);
            canvas.Scale(w / box.Width, h / box.Height);
            sprites.Draw(canvas, map, item);
        }
        return new(w, h, box, image.GetPixelSpan().ToArray());
    }

    // Highlight this operation alone, before erosion and other strokes. Using
    // the same brush as Coast preserves variable widths and nonzero-winding holes.
    public static PlacementRaster Terrain(Item item, double zoom, int limit = 1536)
    {
        if (item.Kind is not (Kind.Land or Kind.Water) || item.Points.Length == 0)
            throw new ArgumentException("Expected a terrain operation.", nameof(item));
        if (limit is < 32 or > 1536) throw new ArgumentOutOfRangeException(nameof(limit));
        if (!double.IsFinite(zoom) || zoom <= 0) throw new ArgumentOutOfRangeException(nameof(zoom));
        float l = float.MaxValue, t = float.MaxValue, r = float.MinValue, b = float.MinValue;
        for (int i = 0; i < item.Points.Length; i++)
        {
            var p = item.Points[i];
            float radius = item.Size * .5f * (item.Pressure?[i] ?? 1);
            l = Math.Min(l, p.X - radius); t = Math.Min(t, p.Y - radius);
            r = Math.Max(r, p.X + radius); b = Math.Max(b, p.Y + radius);
        }
        var scale = (float)Math.Min(zoom, (limit - 8) / Math.Max(1f, Math.Max(r - l, b - t)));
        if (!(scale > 0 && float.IsFinite(scale))) throw new ArgumentOutOfRangeException(nameof(zoom));
        int w = Math.Clamp(8 + (int)MathF.Ceiling((r - l) * scale), 8, limit);
        int h = Math.Clamp(8 + (int)MathF.Ceiling((b - t) * scale), 8, limit);
        using var mask = new SKBitmap(w, h, SKColorType.Alpha8, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(mask))
        using (var paint = new SKPaint
        {
            IsAntialias = true, Color = SKColors.White, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round
        })
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(4, 4);
            canvas.Scale(scale);
            canvas.Translate(-l, -t);
            Geometry.Brush(canvas, item, paint);
        }
        var pixels = new byte[w * h * 4];
        var alpha = mask.GetPixelSpan();
        int stride = mask.RowBytes;
        // A light rim against the footprint and dark keyline outside retain
        // contrast over parchment, snow, grass and water without hiding contents.
        bool water = item.Kind == Kind.Water;
        for (int y = 2; y < h - 2; y++)
            for (int x = 2; x < w - 2; x++)
            {
                int n = y * stride + x;
                int a = alpha[n];
                int peak = Math.Max(Math.Max(alpha[n - 1], alpha[n + 1]), Math.Max(alpha[n - stride], alpha[n + stride]));
                int low = Math.Min(Math.Min(alpha[n - 1], alpha[n + 1]), Math.Min(alpha[n - stride], alpha[n + stride]));
                int rim = Math.Max(a - low, peak - a);
                int outer = Math.Max(Math.Max(alpha[n - 2], alpha[n + 2]), Math.Max(alpha[n - 2 * stride], alpha[n + 2 * stride]));
                bool dark = a == 0 && rim == 0 && outer > 0;
                int opacity = dark ? outer * 3 / 4 : Math.Min(255, Math.Max(a / 4, rim * 2));
                if (opacity == 0) continue;
                int k = (y * w + x) * 4;
                pixels[k] = (byte)(opacity * (dark ? 45 : water ? 255 : 121) / 255);
                pixels[k + 1] = (byte)(opacity * (dark ? 34 : water ? 227 : 234) / 255);
                pixels[k + 2] = (byte)(opacity * (dark ? 24 : water ? 92 : 255) / 255);
                pixels[k + 3] = (byte)opacity;
            }
        return new(w, h, SKRect.Create(l - 4 / scale, t - 4 / scale, w / scale, h / scale), pixels);
    }
}
