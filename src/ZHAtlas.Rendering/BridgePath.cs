using System.Numerics;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Arc-length access and a bounding-volume hierarchy for the shared line profile.</summary>
internal sealed class BridgePath
{
    internal readonly record struct Node(int Start, int End, int Child, Vector2 Min, Vector2 Max)
    {
        public bool Leaf => Child == 0;
        public int Count => End - Start;
        // A horizontal or vertical centerline has a zero-area bounding rectangle.
        public bool Overlaps(Node other) => Max.X >= other.Min.X && Min.X <= other.Max.X &&
                                            Max.Y >= other.Min.Y && Min.Y <= other.Max.Y;
    }

    private readonly IReadOnlyList<Vector3> _points;
    public IReadOnlyList<Vector3> Samples => _points;
    private readonly float[] _distances;
    public readonly List<Node> Nodes = [];
    public float Length => _distances[^1];

    public BridgePath(Item item)
    {
        var profile = Geometry.Profile(item) ??
            new Geometry.LineProfile(item, Enumerable.Repeat(1f, item.Points.Length).ToArray());
        _points = profile.Samples;
        _distances = new float[_points.Count];
        for (int i = 1; i < _points.Count; i++)
            _distances[i] = _distances[i - 1] + Vector2.Distance(Point(i - 1), Point(i));
        Nodes.Add(default);
        Build(0, 0, _points.Count - 1);
    }

    public bool Overlaps(BridgePath other) => Nodes[0].Overlaps(other.Nodes[0]);
    public Vector2 Point(int index) => new(_points[index].X, _points[index].Y);
    public float Station(int index, float t) =>
        float.Lerp(_distances[index], _distances[index + 1], Math.Clamp(t, 0, 1));

    private void Build(int index, int start, int end)
    {
        if (end - start <= 8)
        {
            Vector2 min = Point(start), max = min;
            for (int i = start + 1; i <= end; i++)
            {
                min = Vector2.Min(min, Point(i));
                max = Vector2.Max(max, Point(i));
            }
            Nodes[index] = new(start, end, 0, min, max);
            return;
        }
        int child = Nodes.Count;
        int mid = (start + end) / 2;
        Nodes.Add(default);
        Nodes.Add(default);
        Build(child, start, mid);
        Build(child + 1, mid, end);
        Nodes[index] = new(start, end, child,
            Vector2.Min(Nodes[child].Min, Nodes[child + 1].Min),
            Vector2.Max(Nodes[child].Max, Nodes[child + 1].Max));
    }

    public Vector3 At(float s)
    {
        if (s <= 0) return _points[0];
        if (s >= Length) return _points[^1];
        int i = Array.BinarySearch(_distances, s);
        if (i >= 0) return _points[i];
        i = ~i;
        return Vector3.Lerp(_points[i - 1], _points[i],
            (s - _distances[i - 1]) / (_distances[i] - _distances[i - 1]));
    }

    public Vector2 Position(float s)
    {
        var sample = At(s);
        return new(sample.X, sample.Y);
    }

    public Vector2 Direction(float s, float radius)
    {
        var d = Position(s + radius) - Position(s - radius);
        return d.LengthSquared() > 1e-10f ? Vector2.Normalize(d) : Vector2.Zero;
    }
}

/// <summary>
/// Reusable local deck frame. X is distance along the road, Y is measured in
/// local road widths. The side beams and tracks bend and taper with the road.
/// </summary>
internal sealed class BridgeDeck
{
    private readonly record struct Frame(Vector2 Point, Vector2 Side);
    private readonly Frame[] _sections;
    public readonly float Start, Length, Width;
    public readonly SKRect Bounds;
    public readonly float Largest;

    public BridgeDeck(BridgePath road, float start, float end, float width)
    {
        Start = start;
        Length = end - start;
        Width = width;
        int steps = Math.Clamp((int)MathF.Ceiling(Length * 12 / width), 12, 384);
        _sections = new Frame[steps + 1];
        Vector2 min = new(float.MaxValue), max = new(float.MinValue);
        float largest = width;
        for (int i = 0; i <= steps; i++)
        {
            float s = float.Lerp(start, end, (float)i / steps);
            var sample = road.At(s);
            var p = new Vector2(sample.X, sample.Y);
            var tangent = road.Direction(s, Math.Max(.015f, sample.Z * .12f));
            _sections[i] = new(p, new Vector2(-tangent.Y, tangent.X) * sample.Z);
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
            largest = Math.Max(largest, sample.Z);
        }
        float pad = largest * 1.65f + 1;
        Largest = largest;
        Bounds = new(min.X - pad, min.Y - pad, max.X + pad, max.Y + pad);
    }

    public SKPoint At(float x, float side)
    {
        float t = Math.Clamp(x / Length, 0, 1) * (_sections.Length - 1);
        int i = Math.Min((int)t, _sections.Length - 2);
        var a = _sections[i];
        var b = _sections[i + 1];
        var pos = Vector2.Lerp(a.Point + side * a.Side, b.Point + side * b.Side, t - i);
        return new(pos.X, pos.Y);
    }

    public void Edge(SKPathBuilder builder, float x0, float x1, float side)
    {
        int n = Math.Clamp((int)MathF.Ceiling(Math.Abs(x1 - x0) * 5 / Width), 1, _sections.Length - 1);
        for (int i = 1; i <= n; i++)
            builder.LineTo(At(float.Lerp(x0, x1, (float)i / n), side));
    }
}
