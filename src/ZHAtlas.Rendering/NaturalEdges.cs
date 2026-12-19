using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

internal sealed partial class Coast
{
    // Perturb the falloff of the brush, never the texture coordinates or the
    // coastline. An opaque center stays opaque and untouched pixels stay clear.
    private bool DrawNaturalStroke(MapRenderer renderer, SKCanvas canvas, Map map, int i)
    {
        var s = _nextJournal[i];
        var item = s.Item;
        if (item.NaturalEdge is not > 0 || item.Size <= 0 || item.Softness <= 0 ||
            item.Kind is not (Kind.Paint or Kind.Erase)) return false;
        float sigma = Math.Min(48f, item.Size * item.Softness * .18f);
        if (sigma <= .3f) return false;
        var box = BrushBounds(item);
        if (box.IsEmpty) return true;
        using var mask = new SKBitmap(box.Width, box.Height, SKColorType.Alpha8, SKAlphaType.Premul);
        using (var ink = new SKCanvas(mask))
        using (var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma))
        using (var paint = new SKPaint { Color = SKColors.White, IsAntialias = true, MaskFilter = blur,
            StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round })
        {
            ink.Clear(SKColors.Transparent);
            ink.Translate(-box.Left, -box.Top);
            ink.Scale(_sx, _sy);
            Geometry.Brush(ink, item, paint);
        }
        ShapeEdge(mask, box, item.NaturalEdge.Value, unchecked((uint)map.Seed));
        mask.SetImmutable();
        var matrix = SKMatrix.CreateScale(1 / _sx, 1 / _sy);
        matrix.TransX = box.Left / _sx;
        matrix.TransY = box.Top / _sy;
        using var edge = mask.ToShader(SKShaderTileMode.Decal, SKShaderTileMode.Decal,
            new SKSamplingOptions(SKFilterMode.Nearest), matrix);
        using var coverage = s.Clip == Clip.None ? null : SKShader.CreateBlend(
            s.Clip == Clip.Land ? SKBlendMode.DstIn : SKBlendMode.DstOut, edge, MaterialMask());
        bool erase = item.Kind == Kind.Erase;
        using var source = erase ? SKShader.CreateColor(SKColors.White)
            : item.Asset.Length > 0 && !item.Asset.StartsWith("u-", StringComparison.Ordinal) &&
              item.Angle == 0 && item.TextureScale == 1 && item.TextureOffset == default
                ? TerrainPattern(renderer.Texture(item.Asset), item)
                : renderer.BrushInk(map, item);
        if (source == null) return true;
        using var pigment = SKShader.CreateBlend(SKBlendMode.DstIn, source, coverage ?? edge);
        using var brush = new SKPaint { Shader = pigment, Color = SKColors.White.WithAlpha(MapRenderer.Alpha(item.Opacity)),
            BlendMode = erase ? SKBlendMode.DstOut : SKBlendMode.SrcOver };
        canvas.DrawRect(new SKRect(box.Left / _sx, box.Top / _sy, box.Right / _sx, box.Bottom / _sy), brush);
        return true;
    }

    private unsafe void ShapeEdge(SKBitmap mask, SKRectI box, float strength, uint seed)
    {
        int stride = mask.RowBytes, width = mask.Width, height = mask.Height;
        nint address = mask.GetPixels();
        float invX = 1 / _sx, invY = 1 / _sy;
        void Row(int y)
        {
            byte* row = (byte*)address + stride * y;
            float v = (box.Top + y + .5f) * invY;
            for (int x = 0; x < width; x++)
            {
                int alpha = row[x];
                if (alpha is 0 or 255) continue;
                float u = (box.Left + x + .5f) * invX;
                // One map-locked field at four scales. Even neighbouring
                // strokes with different diameters pick up the same grain.
                float n = .385f * Fray(seed, u / 51, v / 51)
                        + .258f * Fray(seed + 1, u / 19, v / 19)
                        + .156f * Fray(seed + 2, u / 7, v / 7)
                        + .093f * Fray(seed + 3, u / 2.8f, v / 2.8f);
                float a = alpha * (1f / 255);
                // Shift the midpoint without pushing a faint brush halo
                // into isolated specks. This function stays monotone in a.
                float shift = MathF.Abs(n) * strength * 7.6f;
                float bias = shift * (1 + shift * (.5f + shift * .16f));
                float value = n > 0 ? a * (1 + bias) / (1 + bias * a)
                    : a / (1 + bias * (1 - a));
                row[x] = MapRenderer.Alpha(value);
            }
        }
        if (width * height >= 131072) Parallel.For(0, height, Row);
        else for (int y = 0; y < height; ++y) Row(y);
        GC.KeepAlive(mask);
        mask.NotifyPixelsChanged();
    }

    private static float Fray(uint seed, float x, float y)
    {
        static float RandomAt(uint seed, int i, int j)
        {
            unchecked
            {
                uint h = seed ^ ((uint)i * 0x9e3779b9) ^ ((uint)j * 0x85ebca6b);
                h = (h ^ (h >> 16)) * 0x7feb352d;
                h = (h ^ (h >> 15)) * 0x846ca68b;
                return ((h ^ (h >> 16)) & 65535) / 32767.5f - 1;
            }
        }
        static float Smooth(float t) => t * t * (3 - 2 * t);
        int i = (int)x, j = (int)y;
        float a = Smooth(x - i), b = Smooth(y - j);
        float p = RandomAt(seed, i, j), q = RandomAt(seed, i, j + 1);
        p += (RandomAt(seed, i + 1, j) - p) * a;
        q += (RandomAt(seed, i + 1, j + 1) - q) * a;
        return p + (q - p) * b;
    }
}
