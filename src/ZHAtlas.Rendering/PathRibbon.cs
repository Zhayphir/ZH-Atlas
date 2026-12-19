using System.Numerics;
using System.Runtime.CompilerServices;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Unroll a strip along the same flattened centerline used for the variable-width outline.</summary>
internal static class PathRibbon
{
    public static void Paint(SKCanvas canvas, Item item, Geometry.LineProfile profile, SKPath shape, SKColor ink)
    {
        float width = Math.Max(.5f, item.Size);
        var texture = PathMaterials.Level(item.Style, canvas, width);
        var samples = RefineTapers(profile.Samples);
        using var mesh = Build(samples, texture.Height, width, item.TextureScale)?.Vertices();
        if (mesh == null) return;
        using var shader = texture.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Clamp,
            new SKSamplingOptions(SKFilterMode.Linear));
        using var tint = PathMaterials.Tint(item.Style, ink);
        using var pigment = new SKPaint { Shader = shader, ColorFilter = tint, IsAntialias = true };
        using var ground = new SKPaint { Color = ink, IsAntialias = true };

        int state = canvas.Save();
        try
        {
            // The exact outline handles sharp bends, round caps, intersecting lobes
            // and coincident pressure knots. The mesh extends past it on all sides.
            canvas.ClipPath(shape, SKClipOperation.Intersect, true);
            canvas.DrawPaint(ground);
            canvas.DrawVertices(mesh, SKBlendMode.Modulate, pigment);
        }
        finally { canvas.RestoreToCount(state); }
    }

    // Two straight nodes can have a very large width ratio, even on a visually
    // straight segment. Bound UV shear without changing the original outline.
    private static IReadOnlyList<Vector3> RefineTapers(IReadOnlyList<Vector3> samples)
    {
        List<Vector3>? refined = null;
        int budget = 8192;
        for (int i = 1; i < samples.Count; i++)
        {
            var a = samples[i - 1];
            var b = samples[i];
            float change = Math.Abs(a.Z - b.Z) / Math.Max(.01f, Math.Min(a.Z, b.Z));
            if (change > .12f && budget > 0)
            {
                refined ??= [.. samples.Take(i)];
                int pieces = Math.Min(budget + 1, Math.Min(32, (int)Math.Ceiling(change / .12f)));
                budget -= pieces - 1;
                for (int j = 1; j < pieces; j++) refined.Add(Vector3.Lerp(a, b, (float)j / pieces));
            }
            refined?.Add(b);
        }
        return refined ?? samples;
    }

    // Cache the managed vertices only. Native buffers are limited to the visible
    // span and disposed on every pass. A new immutable item creates a new path.
    private static readonly ConditionalWeakTable<BridgePath, Ribbon> RailMeshes = new();

    public static void RailDeck(SKCanvas canvas, Item item, BridgePath path, Bridges.Span span)
    {
        const int density = 128;
        float width = Math.Max(.5f, item.Size);
        var ribbon = RailMeshes.GetValue(path, key =>
            Build(RefineTapers(key.Samples), density, width, item.TextureScale, true)!);
        if (ribbon == null) return;
        var texture = PathMaterials.Level(PathStyle.Railway, canvas, width, railDeck: true);
        using var mesh = ribbon.Slice(span);
        float scale = (float)density / texture.Height;
        using var shader = texture.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Clamp,
            new SKSamplingOptions(SKFilterMode.Linear), SKMatrix.CreateScale(scale, scale));
        using var tint = PathMaterials.Tint(PathStyle.Railway, MapRenderer.Ink(item.Color));
        using var pigment = new SKPaint { Shader = shader, ColorFilter = tint, IsAntialias = true };
        canvas.DrawVertices(mesh, SKBlendMode.Modulate, pigment);
    }

    private sealed record Ribbon(SKPoint[] XY, SKPoint[] UV, float[]? Distances)
    {
        public SKVertices Vertices() => SKVertices.CreateCopy(SKVertexMode.TriangleStrip, XY, UV, null);

        public SKVertices Slice(Bridges.Span span)
        {
            var s = Distances!;
            int Bracket(float at)
            {
                int i = Array.BinarySearch(s, at);
                return Math.Clamp(i < 0 ? ~i - 1 : i, 0, s.Length - 2);
            }
            int lo = Bracket(span.From);
            int hi = Bracket(span.To) + 1;
            if (span.LeftRamp == 0 && span.RightRamp == 0)
                return SKVertices.CreateCopy(SKVertexMode.TriangleStrip, XY[(2 * lo)..(2 * hi + 2)],
                    UV[(2 * lo)..(2 * hi + 2)], null);

            // Split even a long straight segment at the ends of the ramps.
            // Interpolate the same world-space and texture coordinates together.
            const int steps = 8;
            int capacity = 2 * (hi - lo + 1 + 2 * (steps + 1));
            var xy = new SKPoint[capacity];
            var uv = new SKPoint[capacity];
            var colors = new SKColor[capacity];
            int n = 0;
            void Pair(int i, float t, float at)
            {
                var color = SKColors.White.WithAlpha(MapRenderer.Alpha(span.RailWeight(at - span.From)));
                for (int j = i * 2; j < i * 2 + 2; j++)
                {
                    xy[n] = t == 0 ? XY[j] : Lerp(XY[j], XY[j + 2], t);
                    uv[n] = t == 0 ? UV[j] : Lerp(UV[j], UV[j + 2], t);
                    colors[n++] = color;
                }
            }
            static SKPoint Lerp(SKPoint p, SKPoint q, float t) => new(float.Lerp(p.X, q.X, t), float.Lerp(p.Y, q.Y, t));
            int knot = lo;
            void Ramp(float start, float end)
            {
                if (end <= start) return;
                for (int i = 0; i <= steps; i++)
                {
                    float at = float.Lerp(start, end, (float)i / steps);
                    while (knot < hi && s[knot + 1] <= at) { knot++; Pair(knot, 0, s[knot]); }
                    if (knot >= hi || at <= s[knot]) continue;
                    Pair(knot, (at - s[knot]) / (s[knot + 1] - s[knot]), at);
                }
            }
            Pair(lo, 0, s[lo]);
            Ramp(span.From, span.From + span.LeftRamp);
            Ramp(span.To - span.RightRamp, span.To);
            for (int i = knot + 1; i <= hi; i++) Pair(i, 0, s[i]);
            return SKVertices.CreateCopy(SKVertexMode.TriangleStrip, xy[..n], uv[..n], colors[..n]);
        }
    }

    private static Ribbon? Build(IReadOnlyList<Vector3> samples, int density, float width, float textureScale, bool stations = false)
    {
        static Vector2 Point(Vector3 p) => new(p.X, p.Y);
        static Vector2 Normal(Vector2 tangent) => new(-tangent.Y, tangent.X);
        static Vector2 Unit(Vector2 delta)
        {
            float d = delta.Length();
            return d > .00001f ? delta / d : Vector2.Zero;
        }

        int count = samples.Count;
        int first = 1;
        while (first < count && Unit(Point(samples[first]) - Point(samples[0])) == Vector2.Zero) first++;
        if (first >= count) return null;
        var xy = new SKPoint[2 * (count + 2)];
        var uv = new SKPoint[xy.Length];
        var distances = stations ? new float[count + 2] : null;
        if (distances != null) distances[0] = -samples[0].Z * .55f;
        int index = 0;
        void Pair(Vector2 p, Vector2 across, float u)
        {
            var a = p - across * .56f;
            var b = p + across * .56f;
            xy[index] = new(a.X, a.Y);
            uv[index++] = new(u, density * -.06f);
            xy[index] = new(b.X, b.Y);
            uv[index++] = new(u, density * 1.06f);
        }

        float frequency = density / textureScale;
        var tangent = Unit(Point(samples[first]) - Point(samples[0]));
        Pair(Point(samples[0]) - tangent * samples[0].Z * .55f,
            Normal(tangent) * samples[0].Z, -.55f * frequency);
        // Integrate in local diameters. Bound compression near the source of a
        // tapered river. All distances are independent of bitmap or tile origins.
        double u = 0;
        for (int i = 0; i < count; i++)
        {
            var current = samples[i];
            var p = Point(current);
            var next = i + 1 < count ? Unit(Point(samples[i + 1]) - p) : tangent;
            if (next == Vector2.Zero) next = tangent;
            if (i > 0)
            {
                float diameter = Math.Max(width * .18f, (current.Z + samples[i - 1].Z) * .5f);
                float length = Vector2.Distance(Point(samples[i - 1]), p);
                u += length / diameter;
                if (distances != null) distances[i + 1] = distances[i] + length;
            }
            var axis = Unit(tangent + next);
            if (axis == Vector2.Zero) axis = next;
            float miter = 1 / Math.Max(.65f, Vector2.Dot(axis, next));
            Pair(p, Normal(axis) * (current.Z * miter), (float)(u * frequency));
            tangent = next;
        }
        Pair(Point(samples[^1]) + tangent * samples[^1].Z * .55f,
            Normal(tangent) * samples[^1].Z, (float)((u + .55) * frequency));
        if (distances != null) distances[^1] = distances[^2] + samples[^1].Z * .55f;
        return new Ribbon(xy, uv, distances);
    }
}
