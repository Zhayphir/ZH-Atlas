using System.Numerics;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

internal static class Geometry
{
    public static void Brush(SKCanvas canvas, Item item, SKPaint paint)
    {
        var points = item.Points;
        if (item.Size > 0 && item.Pressure is { } pressure)
        {
            // One winding fill avoids applying partial opacity twice at joins.
            using var ribbon = new SKPathBuilder();
            for (int j = 0; j < points.Length; j++)
            {
                Pt b = points[j];
                float r = item.Size * .5f * pressure[j];
                ribbon.AddCircle(b.X, b.Y, r, SKPathDirection.Clockwise);
                if (j == 0) continue;
                var a = points[j - 1];
                float d = a.Distance(b);
                if (d < .0001f) continue;
                float s = item.Size * .5f * pressure[j - 1];
                float nx = (b.Y - a.Y) / d, ny = (a.X - b.X) / d;
                ribbon.MoveTo(a.X + nx * s, a.Y + ny * s);
                ribbon.LineTo(b.X + nx * r, b.Y + ny * r);
                ribbon.LineTo(b.X - nx * r, b.Y - ny * r);
                ribbon.LineTo(a.X - nx * s, a.Y - ny * s);
                ribbon.Close();
            }
            paint.Style = SKPaintStyle.Fill;
            using var outline = ribbon.Detach();
            canvas.DrawPath(outline, paint);
            return;
        }
        if (points.Length == 1 && item.Size > 0)
        {
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle(points[0].X, points[0].Y, item.Size / 2, paint);
            return;
        }
        paint.Style = item.Size > 0 ? SKPaintStyle.Stroke : SKPaintStyle.Fill;
        paint.StrokeWidth = item.Size;
        using var path = Curve(points, item.Size == 0, false);
        canvas.DrawPath(path, paint);
    }

    // All line renderers share the same manual or Catmull–Rom Bézier handles.
    private static (Pt A, Pt B)? Controls(Pt[] points, int i, bool close, bool smooth, Pt[]? handlesIn, Pt[]? handlesOut)
    {
        if (!smooth) return null;
        int n = points.Length;
        if (handlesIn != null && handlesOut != null) return (handlesOut[i - 1], handlesIn[i % n]);
        if (n < 3) return null;
        var p = points[i - 1];
        var q = points[i % n];
        var previous = i > 1 ? points[i - 2] : close ? points[^1] : p;
        var next = i + 1 < n ? points[i + 1] : close ? points[(i + 1) % n] : q;
        return (new(p.X + (q.X - previous.X) / 6, p.Y + (q.Y - previous.Y) / 6),
                new(q.X - (next.X - p.X) / 6, q.Y - (next.Y - p.Y) / 6));
    }

    public static SKPath Curve(Pt[] points, bool close, bool smooth, Pt[]? handlesIn = null, Pt[]? handlesOut = null)
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(points[0].X, points[0].Y);
        int n = points.Length;
        for (int i = 1; i < n + (close ? 1 : 0); i++)
        {
            var q = points[i % n];
            if (Controls(points, i, close, smooth, handlesIn, handlesOut) is { } handles)
            {
                var (a, b) = handles;
                builder.CubicTo(a.X, a.Y, b.X, b.Y, q.X, q.Y);
            }
            else builder.LineTo(q.X, q.Y);
        }
        if (close) builder.Close();
        return builder.Detach();
    }

    public static LineProfile? Profile(Item item)
    {
        if (item.Dashed || item.Kind is not (Kind.Line or Kind.Road or Kind.River or Kind.Border) ||
            item.Pressure is not { Length: >= 2 } pressure || pressure.Length != item.Points.Length ||
            pressure.All(w => w == 1)) return null;
        return new LineProfile(item, pressure);
    }

    // Sample the centerline and diameter together, once per item. All passes
    // (shadow, casing, color, highlight) use these same centers, including SVG.
    internal sealed class LineProfile
    {
        private readonly List<Vector3> _samples = [];
        private readonly float _diameter;
        internal IReadOnlyList<Vector3> Samples => _samples;

        internal LineProfile(Item item, float[] pressure)
        {
            _diameter = Math.Max(.5f, item.Size);
            var points = item.Points;
            int n = points.Length;
            // Bound growth on imported paths. Subdivision depends only on map
            // space, never the current viewport, tile or output resolution.
            int depth = Math.Min(10, BitOperations.Log2(1u + 65536u / (uint)(n - 1)));
            Vector3 At(int i) => new(points[i].X, points[i].Y, _diameter * pressure[i]);
            var p = At(0);
            _samples.Add(p);
            for (int i = 1; i < n; i++)
            {
                var q = At(i);
                var a = p + (q - p) / 3;
                var b = q - (q - p) / 3;
                if (Controls(points, i, false, item.Smooth, item.HandlesIn, item.HandlesOut) is { } handles)
                {
                    (a.X, a.Y) = (handles.A.X, handles.A.Y);
                    (b.X, b.Y) = (handles.B.X, handles.B.Y);
                }
                var controls = WidthProfile.Controls(pressure, i - 1);
                a.Z = _diameter * controls.A;
                b.Z = _diameter * controls.B;
                Subdivide(p, a, b, q, depth);
                p = q;
            }
        }

        private void Subdivide(Vector3 p, Vector3 a, Vector3 b, Vector3 q, int depth)
        {
            var third = (q - p) / 3;
            const float tolerance = .08f;
            if (depth == 0 || Vector3.DistanceSquared(a, p + third) <= tolerance * tolerance &&
                              Vector3.DistanceSquared(b, q - third) <= tolerance * tolerance)
            {
                _samples.Add(q);
                return;
            }
            var pa = (p + a) / 2;
            var ab = (a + b) / 2;
            var bq = (b + q) / 2;
            var left = (pa + ab) / 2;
            var right = (ab + bq) / 2;
            var middle = (left + right) / 2;
            Subdivide(p, pa, left, middle, depth - 1);
            Subdivide(middle, right, bq, q, depth - 1);
        }

        public SKPath Outline(float diameter)
        {
            using var builder = new SKPathBuilder();
            float scale = .5f * diameter / _diameter;
            for (int i = 0; i < _samples.Count; i++)
            {
                var b = _samples[i];
                float rb = b.Z * scale;
                builder.AddCircle(b.X, b.Y, rb, SKPathDirection.Clockwise);
                if (i == 0) continue;
                var a = _samples[i - 1];
                float ra = a.Z * scale;
                var delta = new Vector2(b.X - a.X, b.Y - a.Y);
                float length = delta.Length();
                if (length <= Math.Abs(ra - rb)) continue; // Contained disk or coincident centers.
                // External tangents of successive disks. Clockwise nonzero
                // winding makes round joins opaque only once, even on loops.
                var unit = delta / length;
                float k = (ra - rb) / length;
                var normal = new Vector2(unit.Y, -unit.X) * MathF.Sqrt(Math.Max(0, 1 - k * k));
                var u = unit * k + normal;
                var v = unit * k - normal;
                builder.MoveTo(a.X + ra * u.X, a.Y + ra * u.Y);
                builder.LineTo(b.X + rb * u.X, b.Y + rb * u.Y);
                builder.LineTo(b.X + rb * v.X, b.Y + rb * v.Y);
                builder.LineTo(a.X + ra * v.X, a.Y + ra * v.Y);
                builder.Close();
            }
            return builder.Detach();
        }
    }

    public static void Grid(SKCanvas c, Map map)
    {
        float cell = Math.Max(1, map.Cell);
        var rect = c.LocalClipBounds;
        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            StrokeWidth = Math.Clamp(cell / 70, .5f, 2),
            Color = MapRenderer.Ink(map.GridColor).WithAlpha(MapRenderer.Alpha(map.GridOpacity))
        };
        using var lines = new SKPathBuilder();
        if (map.Grid == GridKind.Square)
        {
            for (float x = MathF.Floor(rect.Left / cell) * cell; x <= rect.Right; x += cell)
            {
                lines.MoveTo(x, rect.Top);
                lines.LineTo(x, rect.Bottom);
            }
            for (float y = MathF.Floor(rect.Top / cell) * cell; y <= rect.Bottom; y += cell)
            {
                lines.MoveTo(rect.Left, y);
                lines.LineTo(rect.Right, y);
            }
        }
        else if (map.Grid == GridKind.Isometric)
        {
            float step = cell / 2;
            float rise = rect.Width / 2;
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float offset = rect.Left * dir / 2 + step / 2;
                float first = MathF.Floor((rect.Top - rise - offset) / step) * step + offset;
                for (float y = first; y <= rect.Bottom + rise; y += step)
                {
                    lines.MoveTo(rect.Left, y);
                    lines.LineTo(rect.Right, y + dir * rise);
                }
            }
        }
        else
        {
            bool pointy = map.Grid == GridKind.HexPoint;
            if (pointy) rect = new SKRect(rect.Top, rect.Left, rect.Bottom, rect.Right);
            float r = cell / MathF.Sqrt(3), step = 1.5f * r;
            SKPoint At(float x, float y) => pointy ? new(y, x) : new(x, y);
            // Each cell contributes only half its outline. Adjacent hexes supply the other half.
            for (int i = (int)Math.Floor(rect.Left / step) - 1; i <= rect.Right / step + 1; i++)
            {
                float x = i * step;
                float first = (MathF.Floor(rect.Top / cell) - 1 + (i & 1) * .5f) * cell;
                for (float y = first; y <= rect.Bottom + cell; y += cell)
                {
                    lines.MoveTo(At(x - r, y));
                    lines.LineTo(At(x - r / 2, y + cell / 2));
                    lines.LineTo(At(x + r / 2, y + cell / 2));
                    lines.LineTo(At(x + r, y));
                }
                if ((i & 31) == 31)
                {
                    using var chunk = lines.Detach();
                    c.DrawPath(chunk, paint);
                }
            }
        }
        using var path = lines.Detach();
        c.DrawPath(path, paint);
    }
}
