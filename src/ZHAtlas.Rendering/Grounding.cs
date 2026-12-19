using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

// Geometry is measured before adding a decorative outline or shadow. The
// profile stays in the source's local coordinates through flips and rotation.
internal sealed class StampFoot(int width, int height, int top, int bottom, int[]? columns)
{
    public static StampFoot Opaque(int w, int h) => new(w, h, 0, h - 1, null);

    public static StampFoot Measure(SKBitmap bitmap) => Measure(bitmap.GetPixelSpan(),
        bitmap.Width, bitmap.Height, bitmap.RowBytes, 4);

    public static StampFoot Measure(ReadOnlySpan<byte> pixels, int w, int h, int stride, int channels = 1)
    {
        int high = h, low = -1;
        int[] feet = new int[Math.Min(192, w)];
        Array.Fill(feet, -1);
        for (int y = 0; y < h; y++)
        {
            int row = y * stride + channels - 1;
            for (int x = 0; x < w; x++)
            {
                if (pixels[row + channels * x] < 16) continue;
                feet[x * feet.Length / w] = y;
                if (high > y) high = y;
                low = y;
            }
        }
        if (low < high) return Opaque(w, h);
        // Smooth small transparent notches without moving the effect up to
        // overhanging roofs. Empty columns also get a continuous shadow fade.
        int[] profile = new int[feet.Length];
        for (int x = 0; x < feet.Length; x++)
        {
            int sum = 0, weight = 0;
            for (int i = Math.Max(0, x - 3); i <= Math.Min(x + 3, feet.Length - 1); i++)
            {
                if (feet[i] < 0) continue;
                int a = 4 - Math.Abs(i - x);
                sum += feet[i] * a;
                weight += a;
            }
            profile[x] = weight == 0 ? low : Math.Max(feet[x], sum / weight);
        }
        return new(w, h, high, low, profile);
    }

    float Span(GroundingSettings settings) => Math.Max(1, (bottom - top + 1) * settings.Depth);

    public float Weight(GroundingSettings settings, float u, float v) => Weight(settings,
        Math.Clamp((int)(u * width), 0, width - 1), Math.Clamp((int)(v * height), 0, height - 1));

    float Weight(GroundingSettings settings, int x, int y)
    {
        float span = Span(settings);
        float start = bottom - span;
        if (y <= start) return 0;
        if (y >= bottom) return 1;
        float foot = bottom;
        if (columns != null)
        {
            int col = Math.Clamp(x, 0, width - 1) * columns.Length / width;
            foot = Math.Max(bottom - span * .42f, columns[col]);
        }
        float t = Math.Min(1, (y - start) / (foot - start));
        // Source-space noise is independent of project position, output
        // resolution and the strip or tile currently requested by the caller.
        float texture = Pigments.Noise(x * 7 + 31, y * 9) + .56f * Pigments.Noise(x * 23, y * 31 + 71);
        t = Math.Clamp(t + t * (1 - t) * texture * .96f, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // Split the faded base into an underpainting (luminosity blend, picks up
    // local ground chroma) and the original detail above it. Both passes use
    // premultiplied pixels. Combined coverage stays at the requested alpha.
    public (SKImage? Tint, int Row) Bake(SKBitmap source, SKBitmap styled, int margin,
        GroundingSettings settings, float opacity)
    {
        var original = source.GetPixelSpan();
        var body = styled.GetPixelSpan();
        int first = Math.Max(0, margin + bottom - (int)MathF.Ceiling(Span(settings)));
        int end = Math.Min(styled.Height, margin + bottom + 2);
        using var lower = settings.Tint > 0 ? new SKBitmap(styled.Width, end - first,
            SKColorType.Bgra8888, SKAlphaType.Premul) : null;
        lower?.Erase(SKColors.Transparent);
        Span<byte> wash = lower == null ? [] : lower.GetPixelSpan();
        float rim = Math.Min(1, Math.Max(settings.Fade, settings.Tint) * 3);
        // When tint is active, bake the object's opacity into the two passes
        // together instead of applying it twice. Preserve roof pixels exactly.
        int strength = MapRenderer.Alpha(opacity);
        int from = strength == 255 ? first : 0;
        for (int row = from; row < styled.Height; row++)
        {
            int y = row - margin;
            for (int col = 0; col < styled.Width; col++)
            {
                int x = col - margin, i = row * styled.RowBytes + 4 * col;
                int styledAlpha = body[i + 3];
                if (styledAlpha == 0) continue;
                float weight = Weight(settings, x, y);
                if (weight <= 0 && strength == 255) continue;
                bool inside = (uint)y < height && (uint)x < width;
                int j = inside ? y * source.RowBytes + 4 * x : -1;
                int artAlpha = inside ? original[j + 3] : 0;
                float edge = margin == 0 ? 0 : weight * rim;
                float coverage = styledAlpha + edge * (artAlpha - styledAlpha);
                int alpha = Math.Clamp((int)MathF.Round(coverage * (1 - weight * settings.Fade) * strength / 255), 0, 255);
                float tint = lower != null && row < end && row >= first && artAlpha > 0
                    ? settings.Tint * .84f * weight * (artAlpha / 255f) : 0;
                int front = (int)MathF.Round(alpha * (1 - tint));
                int back = front >= alpha ? 0 : ((alpha - front) * 255 + (255 - front) / 2) / (255 - front);
                int k = (row - first) * styled.RowBytes + 4 * col;
                float inverse = coverage > 0 ? 1 / coverage : 0;
                for (int channel = 0; channel < 3; channel++)
                {
                    int value = body[i + channel];
                    float color = (value + edge * ((inside ? original[j + channel] : 0) - value)) * inverse;
                    body[i + channel] = (byte)Math.Clamp((int)MathF.Round(color * front), 0, front);
                    if (back > 0) wash[k + channel] = (byte)Math.Clamp((int)MathF.Round(color * back), 0, back);
                }
                body[i + 3] = (byte)front;
                if (back > 0) wash[k + 3] = (byte)back;
            }
        }
        styled.NotifyPixelsChanged();
        if (lower == null) return (null, 0);
        lower.NotifyPixelsChanged();
        lower.SetImmutable();
        return (SKImage.FromBitmap(lower), first);
    }
}
