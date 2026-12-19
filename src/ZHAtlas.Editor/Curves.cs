using ZHAtlas.Core;

namespace ZHAtlas.Editor;

/// <summary>All edits return a new immutable item. Handles are absolute map coordinates.</summary>
public static class Curves
{
    static Pt Lerp(Pt a, Pt b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    static T[] InsertAt<T>(T[] values, int index, T point) => [.. values[..index], point, .. values[index..]];
    static T[] RemoveAt<T>(T[] values, int index) => [.. values[..index], .. values[(index + 1)..]];
    static Pt[] Set(Pt[] values, int i, Pt point)
    {
        var result = (Pt[])values.Clone();
        result[i] = point;
        return result;
    }
    public static Item Manual(Item item)
    {
        if (item.HandlesIn != null && item.HandlesOut != null) return item with { Smooth = true };
        var pts = item.Points;
        bool closed = item.Kind == Kind.Region;
        var incoming = new Pt[pts.Length]; var outgoing = new Pt[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            var p = pts[i];
            var prev = i > 0 ? pts[i - 1] : closed ? pts[^1] : p;
            var next = i + 1 < pts.Length ? pts[i + 1] : closed ? pts[0] : p;
            if (!item.Smooth || pts.Length == 2)
            {
                incoming[i] = Lerp(p, prev, 1f / 3);
                outgoing[i] = Lerp(p, next, 1f / 3);
            }
            else
            {
                var tangent = new Pt((next.X - prev.X) / 6, (next.Y - prev.Y) / 6);
                incoming[i] = p - tangent; outgoing[i] = p + tangent;
            }
        }
        return item with { Smooth = true, HandlesIn = incoming, HandlesOut = outgoing };
    }
    // Keep valid segments intact while shortening tangents
    // that overshoot a bank. The new arrays are private until the finished item is returned.
    public static Item? FitToLand(Item path, Func<Item, bool> valid, bool refitFirst = false, bool refitLast = false)
    {
        if (valid(path)) return path;
        bool hasHandles = path.HandlesIn != null || path.HandlesOut != null;
        if (!path.Smooth || path.Points.Length < 2 || hasHandles && !refitFirst && !refitLast) return null;
        var straight = path with { Smooth = false };
        if (!hasHandles && !valid(straight)) return null;
        if (path.Points.Length > 4096) return hasHandles ? null : straight;
        // An anchored end may need to change slope on translation. Never
        // overwrite a user's original handles or flatten unrelated spans.
        var manual = hasHandles ? path with
        {
            HandlesIn = path.HandlesIn?.ToArray(), HandlesOut = path.HandlesOut?.ToArray()
        } : Manual(path);
        if (manual.HandlesIn == null || manual.HandlesOut == null) return null;
        var incoming = manual.HandlesIn!;
        var outgoing = manual.HandlesOut!;
        var points = path.Points;
        int count = path.Kind == Kind.Region ? points.Length : points.Length - 1;
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % points.Length;
            Pt a = points[i], b = points[j], c = outgoing[i], d = incoming[j];
            bool Dry(Pt u, Pt v) => valid(path with
            {
                Kind = Kind.Line, Points = [a, b], HandlesIn = [a, v], HandlesOut = [u, b], Pressure = null
            });
            if (Dry(c, d)) continue;
            if (hasHandles && !(i == 0 && refitFirst || j == points.Length - 1 && refitLast)) return null;
            // Gradually flatten just this span, maintaining the user's endpoints.
            foreach (float amount in new[] { .25f, .5f, .75f, 1f })
            {
                outgoing[i] = Lerp(c, Lerp(a, b, 1f / 3), amount);
                incoming[j] = Lerp(d, Lerp(b, a, 1f / 3), amount);
                if (Dry(outgoing[i], incoming[j])) break;
            }
        }
        return valid(manual) ? manual : hasHandles ? null : straight;
    }

    public static Item Move(Item item, int i, Pt point, int handle = 0)
    {
        if (handle < 0) return item with { HandlesIn = Set(item.HandlesIn!, i, point) };
        if (handle > 0) return item with { HandlesOut = Set(item.HandlesOut!, i, point) };
        var delta = point - item.Points[i];
        return item with
        {
            Points = Set(item.Points, i, point),
            HandlesIn = item.HandlesIn is { } a ? Set(a, i, a[i] + delta) : null,
            HandlesOut = item.HandlesOut is { } b ? Set(b, i, b[i] + delta) : null
        };
    }
    public static Item Remove(Item item, int i)
    {
        if (item.Points.Length <= (item.Kind == Kind.Region ? 3 : 2)) return item;
        return item with
        {
            Points = RemoveAt(item.Points, i),
            Pressure = item.Pressure == null ? null : RemoveAt(item.Pressure, i),
            HandlesIn = item.HandlesIn == null ? null : RemoveAt(item.HandlesIn, i),
            HandlesOut = item.HandlesOut == null ? null : RemoveAt(item.HandlesOut, i)
        };
    }
    public static Pt Evaluate(Item path, int i, float t)
    {
        int j = (i + 1) % path.Points.Length;
        Pt a = path.Points[i], b = path.Points[j];
        if (!path.Smooth || path.HandlesOut == null || path.HandlesIn == null) return Lerp(a, b, t);
        var c = path.HandlesOut[i]; var d = path.HandlesIn[j];
        var mid = Lerp(c, d, t);
        return Lerp(Lerp(Lerp(a, c, t), mid, t), Lerp(mid, Lerp(d, b, t), t), t);
    }
    public static (int segment, float t, float distance) Nearest(Item item, Pt query)
    {
        var path = item.Smooth && item.HandlesIn == null && item.Points.Length > 2 ? Manual(item) : item;
        int steps = path.Smooth && path.HandlesIn != null ? 24 : 1;
        int n = path.Points.Length;
        int index = 0; float bestT = 0, min = float.PositiveInfinity;
        for (int i = 0; i < n - (item.Kind == Kind.Region ? 0 : 1); i++)
        {
            var a = path.Points[i];
            for (int k = 1; k <= steps; k++)
            {
                var b = Evaluate(path, i, (float)k / steps);
                var d = b - a; var v = query - a;
                float u = Math.Clamp((d.X * v.X + d.Y * v.Y) / Math.Max(.0000001f, d.X * d.X + d.Y * d.Y), 0, 1);
                var dist = Lerp(a, b, u).Distance(query);
                if (dist < min) { min = dist; index = i; bestT = (k - 1 + u) / steps; }
                a = b;
            }
        }
        if (steps > 1)
        {
            float lo = Math.Max(0, bestT - 1f / steps), hi = Math.Min(1, bestT + 1f / steps);
            float D(float t) => Evaluate(path, index, t).Distance(query);
            for (int k = 0; k < 22; k++)
            {
                float a = (2 * lo + hi) / 3, b = (lo + 2 * hi) / 3;
                if (D(a) < D(b)) hi = b; else lo = a;
            }
            var t = (hi + lo) / 2;
            if (D(t) < D(bestT)) bestT = t;
            min = D(bestT);
        }
        return (index, bestT, min);
    }
    public static Item Insert(Item item, Pt query)
    {
        var (i, t, _) = Nearest(item, query);
        if (t <= .0001f || t >= .9999f) return item;
        var path = Manual(item); int j = (i + 1) % item.Points.Length;
        var a = path.Points[i]; var b = path.Points[j];
        var c = path.HandlesOut![i]; var d = path.HandlesIn![j];
        // De Casteljau subdivision leaves the curve unchanged, including the closing span.
        var m = Lerp(c, d, t); var left = Lerp(a, c, t); var right = Lerp(d, b, t);
        var h1 = Lerp(left, m, t); var h2 = Lerp(m, right, t);
        return item with
        {
            Points = InsertAt(item.Points, i + 1, Lerp(h1, h2, t)),
            HandlesIn = item.Smooth ? InsertAt(Set(path.HandlesIn, j, right), i + 1, h1) : null,
            HandlesOut = item.Smooth ? InsertAt(Set(path.HandlesOut, i, left), i + 1, h2) : null,
            Pressure = item.Pressure is { } w ? InsertAt(w, i + 1, item.Kind == Kind.Region ? w[i] + (w[j] - w[i]) * t : WidthProfile.WidthAt(w, i, t)) : null
        };
    }
}
