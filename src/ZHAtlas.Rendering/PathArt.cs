using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>All details follow cumulative map distance, independent of the zoom, viewport and export tile.</summary>
public static class PathArt
{
    static SKColor Mix(SKColor a, SKColor b, float t) =>
        new((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t),
            (byte)(a.Blue + (b.Blue - a.Blue) * t));

    public static bool Contains(Item item, Pt point)
    {
        if (item.Kind != Kind.Region || item.Points.Length < 3) return false;
        if (!item.Smooth) return WorldAtlas.Inside(point, item.Points);
        using var area = Geometry.Curve(item.Points, true, true, item.HandlesIn, item.HandlesOut);
        return area.Contains(point.X, point.Y);
    }

    public static void Territory(SKCanvas canvas, Item item, SKShader? coast)
    {
        using var path = Geometry.Curve(item.Points, true, item.Smooth, item.HandlesIn, item.HandlesOut);
        float w = Math.Max(.5f, item.Size);
        var color = MapRenderer.Ink(item.Color);
        using var paint = new SKPaint { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round };
        int save = canvas.Save();
        try
        {
            if (coast != null && item.Clip != Clip.None)
            {
                var clip = path.Bounds;
                clip.Inflate(w * 2, w * 2);
                canvas.ClipRect(clip);
                canvas.SaveLayer();
            }
            float fill = item.FillOpacity ?? (item.Style == PathStyle.Classic ? 1 : .26f);
            void Tint(SKColor ink, float strength) => paint.Color = ink.WithAlpha(MapRenderer.Alpha(item.Opacity * strength));
            Tint(color, fill);
            if (item.Style is PathStyle.Province or PathStyle.March && fill is > 0 and < 1)
            {
                // A fine engraved base, anchored to the map. Full coverage remains an
                // exact swatch for unshaded political maps. Ink never changes fill alpha.
                float size = Math.Clamp(w * 14, 40, 176) * item.TextureScale;
                var paper = PathMaterials.Level(PathStyle.Province, canvas, size);
                using var texture = paper.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat,
                    new SKSamplingOptions(SKFilterMode.Linear), SKMatrix.CreateScale(size / paper.Width, size / paper.Height));
                using var dye = PathMaterials.Tint(PathStyle.Province, color);
                paint.Shader = texture;
                paint.ColorFilter = dye;
                canvas.DrawPath(path, paint);
                paint.Shader = null;
                paint.ColorFilter = null;
            }
            else canvas.DrawPath(path, paint);
            if (item.Style == PathStyle.March && fill > 0)
            {
                canvas.Save();
                canvas.ClipPath(path, SKClipOperation.Intersect, true);
                var r = path.Bounds;
                float step = Math.Max(Math.Max(w * 3, 7) * item.TextureScale, (r.Width + r.Height) / 4096);
                paint.StrokeWidth = Math.Max(.5f, step * .13f);
                Tint(color, MathF.Sqrt(fill) * .78f);
                int count = Math.Min(4096, (int)MathF.Ceiling((r.Width + r.Height) / step));
                for (int i = 0; i <= count; i++)
                {
                    float x = r.Left + step * i;
                    canvas.DrawLine(x, r.Top, x - r.Height, r.Bottom, paint);
                }
                canvas.Restore();
            }
            if (item.Outline)
            {
                paint.Style = SKPaintStyle.Stroke;
                if (item.Style != PathStyle.Classic)
                {
                    canvas.Save();
                    canvas.ClipPath(path, SKClipOperation.Intersect, true);
                    Tint(color, .17f);
                    paint.StrokeWidth = 4 * w;
                    canvas.DrawPath(path, paint);
                    Tint(color, .3f);
                    paint.StrokeWidth = 2.3f * w;
                    canvas.DrawPath(path, paint);
                    canvas.Restore();
                }
                using var dash = item.Dashed ? SKPathEffect.CreateDash([w * 2.3f, w * 1.95f], 0) : null;
                paint.PathEffect = dash;
                paint.StrokeWidth = w;
                Tint(color, 1);
                canvas.DrawPath(path, paint);
                if (item.Style != PathStyle.Classic)
                {
                    Tint(new SKColor(255, 243, 199), .7f);
                    paint.StrokeWidth = w * .21f;
                    canvas.DrawPath(path, paint);
                }
            }
            if (coast != null && item.Clip != Clip.None)
            {
                using var mask = new SKPaint
                {
                    Shader = coast,
                    BlendMode = item.Clip == Clip.Land ? SKBlendMode.DstIn : SKBlendMode.DstOut
                };
                canvas.DrawPaint(mask);
            }
        }
        finally { canvas.RestoreToCount(save); }
    }

    public static void Draw(SKCanvas canvas, Item item)
    {
        if (item.Points.Length < 2 || item.Opacity <= 0) return;
        float width = Math.Max(.5f, item.Size);
        var ink = MapRenderer.Ink(item.Color);
        var dark = Mix(ink, new(28, 20, 20), .58f);
        using var path = Geometry.Curve(item.Points, false, item.Smooth, item.HandlesIn, item.HandlesOut);
        var bounds = path.Bounds;
        bounds.Inflate(width * 1.3f, width * 1.3f);
        if (!canvas.LocalClipBounds.IntersectsWith(bounds)) return;
        var variable = Geometry.Profile(item);
        using var pen = new SKPaint
        {
            IsAntialias = true,
            StrokeJoin = SKStrokeJoin.Round,
            StrokeCap = item.Style is PathStyle.Cobbles or PathStyle.Canal or PathStyle.Railway
                ? SKStrokeCap.Butt : SKStrokeCap.Round,
            Style = SKPaintStyle.Stroke
        };
        SKPath Shape(float scale)
        {
            float diameter = width * scale;
            if (variable != null) return variable.Outline(diameter);
            pen.StrokeWidth = diameter;
            return pen.GetFillPath(path);
        }
        using var paint = new SKPaint { IsAntialias = true };
        using var opacity = item.Opacity < 1
            ? new SKPaint { Color = SKColors.White.WithAlpha(MapRenderer.Alpha(item.Opacity)) }
            : null;
        int state = canvas.Save();
        try
        {
            if (opacity != null)
            {
                // Composite one translucent object, even on tightly folded turns.
                canvas.ClipRect(bounds);
                canvas.SaveLayer(opacity);
            }
            if (item.Shadow)
            {
                canvas.Save();
                canvas.Translate(width * .08f, width * .12f);
                using var shadow = Shape(1.18f);
                paint.Color = dark.WithAlpha(82);
                canvas.DrawPath(shadow, paint);
                canvas.Restore();
            }
            if (item.Outline)
            {
                using var outline = Shape(1.105f);
                paint.Color = dark.WithAlpha(206);
                canvas.DrawPath(outline, paint);
            }
            using var shape = Shape(1);
            if (item.Style == PathStyle.Classic)
            {
                paint.Color = ink;
                canvas.DrawPath(shape, paint);
                return;
            }
            var profile = variable ?? new Geometry.LineProfile(item, Enumerable.Repeat(1f, item.Points.Length).ToArray());
            PathRibbon.Paint(canvas, item, profile, shape, ink);
        }
        finally { canvas.RestoreToCount(state); }
    }
}
