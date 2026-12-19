using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Centerlines in map coordinates. Call only against a current land mask.</summary>
public static class LandPaths
{
    // A mask texel spans at least one map unit. The step is 1/8 unit for
    // short moves and at most 1/4 for long moves, independent of zoom.
    static double Steps(double distance) => Math.Ceiling(distance * (distance <= 2048 ? 8 : 4));
    const int MaxSamples = 1 << 20;
    const int MaxKnots = 1 << 16;

    static bool Finite(Pt p) => float.IsFinite(p.X) && float.IsFinite(p.Y);

    static double Distance(double x, double y) => Math.Sqrt(x * x + y * y);
    static double Distance(SKPoint a, SKPoint b) => Distance((double)b.X - a.X, (double)b.Y - a.Y);

    // At native mask scale a segment can just graze a pixel corner between two
    // dry probes. Check halfway between the crossed vertical and horizontal edges.
    static double Corner(Pt a, Pt b)
    {
        float x = MathF.Floor(a.X);
        if (x == MathF.Floor(b.X)) return -1;
        float y = MathF.Floor(a.Y);
        if (y == MathF.Floor(b.Y)) return -1;
        double tx = (x + (b.X > a.X ? 1d : 0) - a.X) / ((double)b.X - a.X);
        double ty = (y + (b.Y > a.Y ? 1d : 0) - a.Y) / ((double)b.Y - a.Y);
        return (tx + ty) * .5;
    }

    // Maintain a known land-side endpoint, even at a half-open mask boundary.
    static Pt Refine(Pt dry, Pt wet, Func<Pt, bool> isLand)
    {
        for (int i = 0; i < 16 && dry.Distance(wet) > .0005f; i++)
        {
            var mid = new Pt(dry.X * .5f + wet.X * .5f, dry.Y * .5f + wet.Y * .5f);
            if (mid == dry || mid == wet) break;
            if (isLand(mid)) dry = mid;
            else wet = mid;
        }
        return dry;
    }

    // The caller checked 'from'. Always visit the far endpoint explicitly.
    static bool Line(Pt from, Pt to, Func<Pt, bool> isLand, ref int remaining, out Pt? shore)
    {
        shore = null;
        double dx = (double)to.X - from.X, dy = (double)to.Y - from.Y;
        double steps = Steps(Distance(dx, dy));
        if (!double.IsFinite(steps) || steps > remaining) return false;
        int n = (int)steps;
        remaining -= n;
        var dry = from;
        for (int i = 1; i <= n; i++)
        {
            double t = (double)i / n;
            var p = i == n ? to : new Pt((float)(from.X + dx * t), (float)(from.Y + dy * t));
            double crossing = Corner(dry, p);
            if (crossing >= 0)
            {
                if (--remaining < 0) return false;
                double u = (i - 1 + crossing) / n;
                var between = new Pt((float)(from.X + dx * u), (float)(from.Y + dy * u));
                if (!isLand(between))
                {
                    shore = Refine(dry, between, isLand);
                    return false;
                }
                dry = between;
            }
            if (!isLand(p))
            {
                shore = Refine(dry, p, isLand);
                return false;
            }
            dry = p;
        }
        shore = to;
        return true;
    }

    /// <summary>Last dry position before the first sampled water, or the target
    /// if entirely on land. A wet start or invalid segment returns null.</summary>
    public static Pt? Shore(Pt from, Pt to, Func<Pt, bool> isLand)
    {
        if (!Finite(from) || !Finite(to) || !isLand(from)) return null;
        int remaining = MaxSamples;
        Line(from, to, isLand, ref remaining, out var shore);
        return shore;
    }

    static Pt Evaluate(SKPoint p, SKPoint a, SKPoint b, SKPoint q, double t)
    {
        double u = 1 - t;
        double w0 = u * u * u, w1 = 3 * u * u * t, w2 = 3 * u * t * t, w3 = t * t * t;
        return new((float)(w0 * p.X + w1 * a.X + w2 * b.X + w3 * q.X),
                   (float)(w0 * p.Y + w1 * a.Y + w2 * b.Y + w3 * q.Y));
    }

    static bool Cubic(SKPoint p, SKPoint a, SKPoint b, SKPoint q, Func<Pt, bool> isLand, ref int remaining)
    {
        // The derivative is a convex combination of three scaled control edges.
        // Its upper bound limits travel per sample even for loops with p == q.
        double speed = 3 * Math.Max(Distance(p, a), Math.Max(Distance(a, b), Distance(b, q)));
        double steps = Steps(speed);
        if (!double.IsFinite(steps) || steps > remaining) return false;
        int n = (int)steps;
        remaining -= n;
        var previous = new Pt(p.X, p.Y);
        for (int i = 1; i <= n; i++)
        {
            var next = Evaluate(p, a, b, q, (double)i / n);
            if (!isLand(next)) return false;
            double crossing = Corner(previous, next);
            if (crossing >= 0 && (--remaining < 0 ||
                !isLand(Evaluate(p, a, b, q, (i - 1 + crossing) / n)))) return false;
            previous = next;
        }
        return true;
    }

    static bool ValidCurve(Item item) =>
        Array.TrueForAll(item.Points, Finite) &&
        (!item.Smooth || item.HandlesIn == null && item.HandlesOut == null ||
            item.HandlesIn?.Length == item.Points.Length && item.HandlesOut?.Length == item.Points.Length &&
            Array.TrueForAll(item.HandlesIn, Finite) && Array.TrueForAll(item.HandlesOut, Finite));

    /// <summary>Check the rendered centerline including knots and the closing edge
    /// of a region. Stroke width, dashes, decorative rails and fills do not affect it.</summary>
    public static bool OnLand(Item item, Func<Pt, bool> isLand)
    {
        var points = item.Points;
        if (points.Length is 0 or > MaxKnots || !Finite(points[0]) || !isLand(points[0])) return false;
        if (points.Length == 1) return true;
        int remaining = MaxSamples;
        bool close = item.Kind == Kind.Region;
        if (!item.Smooth || (points.Length == 2 && item.HandlesIn == null && item.HandlesOut == null))
        {
            for (int i = 1; i < points.Length; i++)
                if (!Line(points[i - 1], points[i], isLand, ref remaining, out _)) return false;
            return !close || Line(points[^1], points[0], isLand, ref remaining, out _);
        }

        if (!ValidCurve(item)) return false;
        // Use the renderer's own Catmull–Rom and manual handles, without Skia's
        // approximate arc-length flattening which can miss short excursions.
        using var path = Geometry.Curve(points, close, true, item.HandlesIn, item.HandlesOut);
        using var iterator = path.CreateRawIterator();
        Span<SKPoint> v = stackalloc SKPoint[4];
        while (true)
        {
            switch (iterator.Next(v))
            {
                case SKPathVerb.Move:
                case SKPathVerb.Close:
                    break;
                case SKPathVerb.Cubic:
                    if (!Cubic(v[0], v[1], v[2], v[3], isLand, ref remaining)) return false;
                    break;
                case SKPathVerb.Done:
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>Closest point on the rendered centerline inside the given radius.
    /// The caller is responsible for filtering eligible items and checking terrain.</summary>
    public static Pt? Snap(Item item, Pt position, float radius)
    {
        if (!Finite(position) || !float.IsFinite(radius) || radius < 0 ||
            item.Points.Length is 0 or > MaxKnots || !ValidCurve(item)) return null;
        var search = new Projection(position, radius);
        search.Consider(item.Points[0]);
        if (item.Points.Length == 1) return search.Best;
        using var path = Geometry.Curve(item.Points, item.Kind == Kind.Region, item.Smooth, item.HandlesIn, item.HandlesOut);
        using var iterator = path.CreateRawIterator();
        Span<SKPoint> v = stackalloc SKPoint[4];
        while (true)
        {
            switch (iterator.Next(v))
            {
                case SKPathVerb.Move:
                case SKPathVerb.Close:
                    break;
                case SKPathVerb.Line:
                    search.Straight(v[0], v[1]);
                    break;
                case SKPathVerb.Cubic:
                    if (!search.Bezier(v[0], v[1], v[2], v[3])) return null;
                    break;
                case SKPathVerb.Done:
                    return search.Best;
                default:
                    return null;
            }
        }
    }

    struct Projection(Pt target, float radius)
    {
        double limit = (double)radius * radius;
        int remaining = MaxSamples;
        public Pt? Best { get; private set; }

        public void Consider(Pt at)
        {
            double x = (double)target.X - at.X, y = (double)target.Y - at.Y;
            double d = x * x + y * y;
            if (!double.IsFinite(d) || d > limit || d == limit && Best != null) return;
            limit = d;
            Best = at;
        }

        public void Straight(SKPoint p, SKPoint q)
        {
            double dx = (double)q.X - p.X, dy = (double)q.Y - p.Y;
            double norm = dx * dx + dy * dy;
            if (norm == 0) return;
            double t = Math.Clamp((((double)target.X - p.X) * dx + ((double)target.Y - p.Y) * dy) / norm, 0, 1);
            Consider(new((float)(p.X + dx * t), (float)(p.Y + dy * t)));
        }

        double Dot(SKPoint at, SKPoint a, SKPoint b) =>
            ((double)at.X - target.X) * ((double)b.X - a.X) + ((double)at.Y - target.Y) * ((double)b.Y - a.Y);

        public bool Bezier(SKPoint p, SKPoint a, SKPoint b, SKPoint q)
        {
            Consider(new(q.X, q.Y));
            // Stationary distances satisfy (B(t)-target) · B'(t) = 0.
            // Bernstein coefficients of that product (up to a common factor).
            Span<double> f = stackalloc double[6]
            {
                Dot(p, p, a),
                (3 * Dot(a, p, a) + 2 * Dot(p, a, b)) / 5,
                (3 * Dot(b, p, a) + 6 * Dot(a, a, b) + Dot(p, b, q)) / 10,
                (Dot(q, p, a) + 6 * Dot(b, a, b) + 3 * Dot(a, b, q)) / 10,
                (2 * Dot(q, a, b) + 3 * Dot(b, b, q)) / 5,
                Dot(q, b, q)
            };
            return Search(p, a, b, q, f, 0, 1, 30);
        }

        bool Search(SKPoint p, SKPoint a, SKPoint b, SKPoint q, Span<double> f, double lo, double hi, int depth)
        {
            if (--remaining < 0) return false;
            bool positive = false, negative = false;
            foreach (double value in f)
            {
                positive |= value > 0;
                negative |= value < 0;
            }
            // No sign change means the distance is monotone on this interval.
            // Otherwise isolate every minimum, including separate arms of a loop.
            if (!positive || !negative) return true;
            double mid = (lo + hi) / 2;
            Consider(Evaluate(p, a, b, q, mid));
            if (depth == 0 || limit == 0 && Best != null) return true;
            Span<double> left = stackalloc double[6], right = stackalloc double[6];
            for (int row = 0; row < 6; row++)
            {
                left[row] = f[0];
                right[5 - row] = f[5 - row];
                for (int i = 0; i < 5 - row; i++) f[i] = (f[i] + f[i + 1]) / 2;
            }
            return Search(p, a, b, q, left, lo, mid, depth - 1) && Search(p, a, b, q, right, mid, hi, depth - 1);
        }
    }

    static readonly Pt[] Directions = Enumerable.Range(0, 512).Select(i =>
    {
        var (y, x) = Math.SinCos(Math.Tau * i / 512);
        return new Pt((float)x, (float)y);
    }).ToArray();

    /// <summary>Approximate the closest dry shore in a disk, returning the original
    /// position on land and null if no dry sample is within the requested radius.</summary>
    public static Pt? NearLand(Pt p, float radius, Func<Pt, bool> isLand)
    {
        if (!Finite(p) || !float.IsFinite(radius) || radius < 0) return null;
        if (isLand(p)) return p;
        // Half-unit rings and at most half-unit arcs for typical snap radii (<=40).
        // Powers of two preserve all previous directions and include the cardinal axes.
        int rings = (int)Math.Ceiling(Math.Min(128d, radius * 2d));
        for (int r = 1; r <= rings; r++)
        {
            double distance = (double)radius * r / rings;
            int rays = 8;
            while (rays < Directions.Length && rays < Math.Tau * distance * 2) rays *= 2;
            Pt? best = null;
            double closest = double.PositiveInfinity;
            for (int i = 0; i < Directions.Length; i += Directions.Length / rays)
            {
                var d = Directions[i];
                var at = new Pt((float)(p.X + distance * d.X), (float)(p.Y + distance * d.Y));
                if (!Finite(at) || !isLand(at)) continue;
                var candidate = Refine(at, p, isLand);
                double delta = Distance((double)candidate.X - p.X, (double)candidate.Y - p.Y);
                if (delta > radius || delta >= closest) continue;
                best = candidate;
                closest = delta;
            }
            if (best != null) return best;
        }
        return null;
    }
}
