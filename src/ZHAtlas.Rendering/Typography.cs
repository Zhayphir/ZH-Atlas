using System.Globalization;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>A common text layout in map coordinates for the canvas, hit tests, previews and SVG.</summary>
public static class LabelTypesetter
{
    internal readonly record struct Run(string Text, Pt Anchor, float Angle, float Scale, float Baseline, float Width);
    private readonly record struct Cluster(string Text, float Middle, float Width);
    private readonly record struct Row(Cluster[] Clusters, float Width);

    internal static SKTypeface Typeface(Item item) => SKTypeface.FromFamilyName(item.Font,
        item.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal,
        item.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);

    internal static SKFont Font(SKTypeface face, float size) => new(face, size)
    {
        Edging = SKFontEdging.Antialias,
        Subpixel = true,
        Hinting = SKFontHinting.None
    };

    private static Row Space(string text, SKFont font, float tracking)
    {
        // A grapheme can contain several UTF-16 code units. Never put tracking
        // between a base character and its accents or split a surrogate pair.
        var elements = StringInfo.GetTextElementEnumerator(text);
        List<Cluster> clusters = [];
        float advance = 0, total = 0;
        while (elements.MoveNext())
        {
            string glyph = elements.GetTextElement();
            float width = font.MeasureText(glyph);
            clusters.Add(new(glyph, advance + width / 2, width));
            total = advance + width;
            advance += Math.Max(font.Size * .01f, width + tracking * font.Size);
        }
        return new(clusters.ToArray(), total);
    }

    private static Pt Rotate(float x, float y, float degrees)
    {
        if (degrees == 0) return new(x, y);
        var (sin, cos) = MathF.SinCos(degrees * (MathF.PI / 180));
        return new(x * cos - y * sin, x * sin + y * cos);
    }

    public static SKPath Path(Item item) => Geometry.Curve(item.Points, false, item.Smooth, item.HandlesIn, item.HandlesOut);

    internal static IEnumerable<Run> Layout(Item item, SKFont font)
    {
        if (item.Points.Length == 0 || item.Text.Length == 0 || item.Size <= 0) yield break;
        var anchor = item.Points[0];
        float align = item.TextAlign * .5f;
        float flipX = item.FlipX ? -1 : 1, flipY = item.FlipY ? -1 : 1;
        if (item.Points.Length == 1 && item.Arc == 0 && item.Tracking == 0 && item.TextAlign == 1 &&
            !item.Text.AsSpan().ContainsAny('\r', '\n'))
        {
            float y = -(font.Metrics.Ascent + font.Metrics.Descent) / 2;
            yield return new(item.Text, anchor, item.Angle, 1, y, font.MeasureText(item.Text));
            yield break;
        }
        string[] lines = item.Text.Replace("\r", "").Split('\n');
        float spacing = font.Spacing * item.LineHeight;
        float baseline = -(font.Metrics.Ascent + font.Metrics.Descent) / 2 - (lines.Length - 1) * spacing / 2;

        if (item.Points.Length == 1 && item.Arc == 0 && item.Tracking == 0)
        {
            // Retain the original whole-line Skia draw operation for v1 labels.
            foreach (var line in lines)
            {
                float width = font.MeasureText(line);
                var origin = anchor + Rotate(width * (.5f - align) * flipX, 0, item.Angle);
                yield return new(line, origin, item.Angle, 1, baseline, width);
                baseline += spacing;
            }
            yield break;
        }

        var rows = lines.Select(text => Space(text, font, item.Tracking)).ToArray();
        float longest = Math.Max(.01f, rows.Max(row => row.Width));
        using var path = item.Points.Length > 1 ? Path(item) : null;
        using var measure = path == null ? null : new SKPathMeasure(path, false, 2);
        float length = measure?.Length ?? 0;
        bool onPath = length > .001f;
        float scale = onPath ? Math.Min(length / longest, 1) : 1;
        float curvature = item.Arc * MathF.PI / (180 * longest);
        foreach (var row in rows)
        {
            foreach (var cluster in row.Clusters)
            {
                float distance = align * (length - row.Width * scale) + cluster.Middle * scale;
                if (onPath && measure!.GetPositionAndTangent(distance, out var point, out var tangent))
                {
                    float orientation = MathF.Atan2(tangent.Y, tangent.X) * 180 / MathF.PI;
                    yield return new(cluster.Text, new(point.X, point.Y), orientation + item.Angle,
                        scale, baseline, cluster.Width);
                    continue;
                }

                // Arc length parametrization preserves glyph spacing on both bends.
                float t = cluster.Middle - row.Width * align;
                float theta = t * curvature;
                float x = t, y = 0;
                if (Math.Abs(curvature) > 1e-10f)
                {
                    x = MathF.Sin(theta) / curvature;
                    float half = MathF.Sin(theta / 2);
                    y = 2 * half * half / curvature;
                }
                var origin = anchor + Rotate(x * flipX, y * flipY, item.Angle);
                float degrees = item.Angle + flipX * flipY * theta * 180 / MathF.PI;
                yield return new(cluster.Text, origin, degrees, 1, baseline, cluster.Width);
            }
            baseline += spacing;
        }
    }

    internal static float Blur(Item item) => Math.Clamp(item.Size * (.035f + .11f * item.Glow), .5f, 32);

    public static void Draw(SKCanvas canvas, Item item)
    {
        using var face = Typeface(item);
        Draw(canvas, item, face);
    }

    internal static void Draw(SKCanvas canvas, Item item, SKTypeface face)
    {
        if (item.Size <= 0 || item.Text.Length == 0) return;
        using var font = Font(face, item.Size);
        Draw(canvas, item, font);
    }

    internal static void Draw(SKCanvas canvas, Item item, SKFont font, SKTextBlob? blob = null)
    {
        if (item.Size <= 0 || item.Text.Length == 0) return;
        var ink = MapRenderer.Ink(item.Color);
        var counter = ink.Red * 2 + ink.Green * 3 + ink.Blue > 850 ? new SKColor(38, 31, 27) : new SKColor(255, 238, 188);
        using var pen = new SKPaint { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round };
        using var blur = item.Glow > 0 ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Blur(item)) : null;
        foreach (var run in Layout(item, font))
        {
            if (run.Text.Length == 0) continue;
            int saved = canvas.Save();
            try
            {
                canvas.Translate(run.Anchor.X, run.Anchor.Y);
                if (run.Angle != 0) canvas.RotateDegrees(run.Angle);
                if (item.FlipX || item.FlipY || run.Scale != 1)
                    canvas.Scale(item.FlipX ? -run.Scale : run.Scale, item.FlipY ? -run.Scale : run.Scale);
                void Print(float x, float y)
                {
                    if (blob != null) canvas.DrawText(blob, x - run.Width / 2, y, pen);
                    else canvas.DrawText(run.Text, x, y, SKTextAlign.Center, font, pen);
                }
                if (item.Shadow)
                {
                    float shift = item.Size * .069f;
                    pen.Style = SKPaintStyle.Fill;
                    pen.Color = new SKColor(33, 24, 18, MapRenderer.Alpha(item.Opacity * .52f));
                    Print(shift, run.Baseline + shift * 1.6f);
                }
                if (blur != null)
                {
                    pen.MaskFilter = blur;
                    pen.Style = SKPaintStyle.StrokeAndFill;
                    pen.StrokeWidth = item.Size * item.Glow * .22f;
                    pen.Color = counter.WithAlpha(MapRenderer.Alpha(item.Opacity * item.Glow));
                    Print(0, run.Baseline);
                    pen.MaskFilter = null;
                }
                if (item.Outline)
                {
                    pen.Style = SKPaintStyle.Stroke;
                    pen.StrokeWidth = item.Size * .084f;
                    pen.Color = counter.WithAlpha(MapRenderer.Alpha(item.Opacity * .92f));
                    Print(0, run.Baseline);
                }
                pen.Style = SKPaintStyle.Fill;
                pen.Color = ink.WithAlpha(MapRenderer.Alpha(item.Opacity));
                Print(0, run.Baseline);
            }
            finally { canvas.RestoreToCount(saved); }
        }
    }

    public static bool Hit(Item item, Pt p, float margin)
    {
        using var face = Typeface(item);
        using var font = Font(face, item.Size);
        var metrics = font.Metrics;
        foreach (var run in Layout(item, font))
        {
            var local = Rotate(p.X - run.Anchor.X, p.Y - run.Anchor.Y, -run.Angle);
            float y = item.FlipY ? -local.Y : local.Y;
            float pad = margin + (item.Outline ? item.Size * run.Scale * .042f : 0);
            if (Math.Abs(local.X) <= run.Width * run.Scale / 2 + pad &&
                y >= (run.Baseline + metrics.Ascent) * run.Scale - pad &&
                y <= (run.Baseline + metrics.Descent) * run.Scale + pad) return true;
        }
        return false;
    }

    public static (Pt min, Pt max) Bounds(Item item)
    {
        using var face = Typeface(item);
        using var font = Font(face, item.Size);
        var metrics = font.Metrics;
        float l = float.PositiveInfinity, t = l, r = float.NegativeInfinity, b = r;
        foreach (var run in Layout(item, font))
        {
            float pad = item.Size * (item.Shadow ? .13f : item.Outline ? .05f : 0);
            if (item.Glow > 0) pad = Math.Max(pad, 3 * Blur(item) + item.Size * item.Glow * .11f);
            float half = (run.Width / 2 + pad) * run.Scale;
            void Corner(float x, float y)
            {
                var pt = run.Anchor + Rotate(x, y * run.Scale * (item.FlipY ? -1 : 1), run.Angle);
                l = Math.Min(l, pt.X); r = Math.Max(r, pt.X);
                t = Math.Min(t, pt.Y); b = Math.Max(b, pt.Y);
            }
            Corner(-half, run.Baseline + metrics.Ascent - pad);
            Corner(half, run.Baseline + metrics.Ascent - pad);
            Corner(-half, run.Baseline + metrics.Descent + pad);
            Corner(half, run.Baseline + metrics.Descent + pad);
        }
        var anchor = item.Points.FirstOrDefault();
        return float.IsFinite(l) ? (new(l, t), new(r, b)) : (anchor, anchor);
    }
}
