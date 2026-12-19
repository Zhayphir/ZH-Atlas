using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Match existing territory identities to freshly cut faces without changing the map.</summary>
public static class RegionLinks
{
    // Use twice the linear resolution of the cut grid for overlap tests and side probes.
    static float Scale(int w, int h) => 2 * (float)Math.Min(1, Math.Sqrt(2_097_152d / ((double)w * h)));

    static bool Valid(int width, int height) => width is > 0 and <= 16384 && height is > 0 and <= 16384;
    static bool Finite(Pt p) => float.IsFinite(p.X) && float.IsFinite(p.Y);
    internal static bool Border(Item item) => item.Kind == Kind.Border && item.Points.Length is >= 2 and <= 250_000 &&
        Array.TrueForAll(item.Points, Finite) &&
        (!item.Smooth || item.HandlesIn == null && item.HandlesOut == null ||
         item.HandlesIn?.Length == item.Points.Length && item.HandlesOut?.Length == item.Points.Length &&
         Array.TrueForAll(item.HandlesIn, Finite) && Array.TrueForAll(item.HandlesOut, Finite));

    static SKPath Line(Item border) => Geometry.Curve(border.Points, false, border.Smooth,
        border.HandlesIn, border.HandlesOut);

    static SKRegion Fill(Pt[] polygon, int width, int height)
    {
        float scale = Scale(width, height);
        using var clip = new SKRegion(new SKRectI(0, 0, (int)Math.Ceiling(width * scale), (int)Math.Ceiling(height * scale)));
        using var path = Geometry.Curve(polygon, true, false);
        path.Transform(SKMatrix.CreateScale(scale, scale));
        var area = new SKRegion();
        area.SetPath(path, clip);
        return area;
    }

    // Probing the filled region on both sides avoids counting the zero-width double
    // seams that BorderRegions uses to connect holes to the outside of the same ring.
    readonly record struct Probe(float X, float Y, float Nx, float Ny)
    {
        public int Side(SKRegion area, float distance)
        {
            bool plus = area.Contains((int)Math.Floor(X + distance * Nx), (int)Math.Floor(Y + distance * Ny));
            bool minus = area.Contains((int)Math.Floor(X - distance * Nx), (int)Math.Floor(Y - distance * Ny));
            return plus == minus ? 0 : plus ? 1 : -1;
        }
    }

    static Probe Sample(SKPathMeasure measure, float fraction, float scale, bool reverse = false)
    {
        if (!measure.GetPositionAndTangent(measure.Length * (reverse ? 1 - fraction : fraction), out var p, out var t))
            return default;
        return new(p.X * scale, p.Y * scale, reverse ? t.Y : -t.Y, reverse ? -t.X : t.X);
    }

    /// <summary>A shared arc is required. Crossing the outline or touching a corner is insufficient.</summary>
    public static bool Touches(Item border, Pt[] region, int width, int height)
    {
        if (!Valid(width, height) || !Border(border) || region.Length is < 3 or > 65_536 ||
            !Array.TrueForAll(region, Finite)) return false;
        float scale = Scale(width, height);
        using var path = Line(border);
        using var measure = new SKPathMeasure(path, false, 3);
        float length = measure.Length * scale;
        if (!float.IsFinite(length) || length < 2) return false;
        var r = path.Bounds;
        r.Inflate(3 / scale, 3 / scale);
        if (region.All(p => p.X < r.Left) || region.All(p => p.X > r.Right) ||
            region.All(p => p.Y < r.Top) || region.All(p => p.Y > r.Bottom)) return false;
        using var area = Fill(region, width, height);
        if (area.IsEmpty) return false;
        int steps = (int)Math.Clamp(Math.Ceiling(length), 6, 65_536);
        int needed = Math.Max(4, (int)Math.Ceiling(Math.Min(10f, length * .72f) * steps / length));
        int prior = 0, run = 0, close = 0;
        for (int i = 0; i < steps; ++i)
        {
            var p = Sample(measure, (i + .5f) / steps, scale);
            int side = p.Side(area, 2.4f);
            if (side == 0 || side != prior) run = close = 0;
            prior = side;
            if (side == 0) continue;
            if (p.Side(area, 1.4f) == side) close++;
            if (++run >= needed && 2 * close >= run) return true;
        }
        return false;
    }

    /// <summary>Exact cyclic equality in either direction for recognising unedited legacy
    /// contours. Different vertex counts, rounding or even a single moved vertex fail.</summary>
    public static bool SameContour(Pt[] a, Pt[] b)
    {
        int n = a.Length;
        if (n < 3 || n != b.Length || n > 65_536) return false;
        if (a.AsSpan().SequenceEqual(b)) return true;
        // KMP keeps this comparison linear even for paths with many repeated vertices.
        var prefix = new int[n];
        for (int i = 1, j = 0; i < n; ++i)
        {
            while (j > 0 && a[i] != a[j]) j = prefix[j - 1];
            if (a[i] == a[j]) j++;
            prefix[i] = j;
        }
        bool Match(bool reverse)
        {
            for (int i = 0, j = 0; i < 2 * n - 1; ++i)
            {
                var point = b[reverse ? n - 1 - i % n : i % n];
                while (j > 0 && point != a[j]) j = prefix[j - 1];
                if (point == a[j] && ++j == n) return true;
            }
            return false;
        }
        return Match(false) || Match(true);
    }

    /// <summary>Preserve oldRegions order. Pass previousClosing before moving any of its knots.
    /// Without that reference, only matches supported by spatial overlap can be inferred.</summary>
    public static Pt[][]? Rebuild(int width, int height, Func<Pt, bool> isLand,
        IReadOnlyList<Item> network, Item closing, IReadOnlyList<Item> oldRegions, Item? previousClosing = null)
    {
        if (!Valid(width, height) || !Border(closing) || network.Any(b => !Border(b))) return null;
        var candidates = BorderRegions.Find(width, height, isLand, network, closing, CoastSide.Both);
        return MatchFaces(width, height, candidates, closing, oldRegions, previousClosing);
    }

    internal static Pt[][]? MatchFaces(int width, int height, Pt[][] candidates, Item closing,
        IReadOnlyList<Item> oldRegions, Item? previousClosing)
    {
        if (previousClosing != null && !Border(previousClosing) ||
            oldRegions.Count is 0 or > 256 || oldRegions.Any(r => r.Kind != Kind.Region || r.Points.Length is < 3 or > 65_536 ||
                !Array.TrueForAll(r.Points, Finite))) return null;
        int rows = oldRegions.Count, cols = candidates.Length;
        // Bound assignment time even on imported networks with thousands of tiny faces.
        if (cols < rows || (long)rows * cols > 65_536 || oldRegions.Sum(r => (long)r.Points.Length) > 250_000)
            return null;

        float scale = Scale(width, height);
        using var past = previousClosing == null ? null : Line(previousClosing);
        using var current = Line(closing);
        using var before = past == null ? null : new SKPathMeasure(past, false, 3);
        using var after = new SKPathMeasure(current, false, 3);
        if (before != null && (!float.IsFinite(before.Length) || before.Length <= 0)) return null;
        // An explicitly reversed open line changes tangent sign and arclength order.
        bool reversed = false;
        if (previousClosing != null)
        {
            var p = previousClosing.Points;
            var q = closing.Points;
            float same = p[0].Distance(q[0]) + p[^1].Distance(q[^1]);
            float flipped = p[0].Distance(q[^1]) + p[^1].Distance(q[0]);
            var a = p[^1] - p[0];
            var b = q[^1] - q[0];
            reversed = flipped < same && a.X * b.X + a.Y * b.Y < 0;
        }
        int samples = before == null ? 0 : (int)Math.Clamp(Math.Ceiling(Math.Max(before.Length, after.Length) * scale), 48, 768);
        Probe[] oldProbes = new Probe[samples], newProbes = new Probe[samples];
        for (int i = 0; i < samples; ++i)
        {
            float t = (i + .5f) / samples;
            oldProbes[i] = Sample(before!, t, scale);
            newProbes[i] = Sample(after, t, scale, reversed);
        }
        List<Footprint> masks = [];
        try
        {
            foreach (var r in oldRegions) masks.Add(new(Fill(r.Points, width, height), oldProbes));
            foreach (var c in candidates) masks.Add(new(Fill(c, width, height), newProbes));
            if (masks.Any(m => m.Area == 0)) return null;
            var score = new double[rows, cols];
            for (int i = 0; i < rows; ++i)
                for (int j = 0; j < cols; ++j)
                    score[i, j] = masks[i].Similarity(masks[rows + j]);
            var order = Assign(score);
            return order?.Select(i => candidates[i]).ToArray();
        }
        finally
        {
            foreach (var m in masks) m.Mask.Dispose();
        }
    }

    sealed class Footprint(SKRegion mask, Probe[] samples)
    {
        public readonly SKRegion Mask = mask;
        public readonly long Area = Count(mask);
        readonly int[] side = Array.ConvertAll(samples, p => p.Side(mask, 3f));

        static long Count(SKRegion region)
        {
            long size = 0;
            using var iterator = region.CreateRectIterator();
            while (iterator.Next(out var rect)) size += (long)rect.Width * rect.Height;
            return size;
        }

        public double Similarity(Footprint candidate)
        {
            long overlap = 0;
            if (Mask.Intersects(candidate.Mask))
            {
                using var common = new SKRegion(Mask);
                common.Op(candidate.Mask, SKRegionOperation.Intersect);
                overlap = Count(common);
            }
            int union = 0, agree = 0, opposite = 0;
            for (int k = 0; k < side.Length; ++k)
            {
                int a = side[k], b = candidate.side[k];
                if (a != 0 || b != 0) union++;
                if (a * b > 0) agree++;
                if (a * b < 0) opposite++;
            }
            // The original half-plane is stronger evidence than raw shared area: the
            // larger province can become the smaller one in a single gesture.
            if (opposite > agree && opposite * 2 >= union || overlap == 0 && agree == 0) return 0;
            long smaller = Math.Min(Area, candidate.Area);
            double containment = (double)overlap / smaller;
            double dice = 2d * overlap / (Area + candidate.Area);
            double orientation = (double)(agree - opposite) / Math.Max(1, union);
            return 4 * orientation + containment + .4 * dice + (overlap == smaller ? .5 : 0);
        }
    }

    // Rectangular minimum-cost assignment. A greedy best match can steal the only
    // feasible candidate for the neighbouring face on the same cut.
    static int[]? Assign(double[,] score)
    {
        int n = score.GetLength(0), m = score.GetLength(1);
        var row = new double[n + 1];
        var col = new double[m + 1];
        var chosen = new int[m + 1];
        var path = new int[m + 1];
        for (int i = 1; i <= n; ++i)
        {
            chosen[0] = i;
            var used = new bool[m + 1];
            var slack = new double[m + 1];
            Array.Fill(slack, double.PositiveInfinity);
            int j = 0;
            do
            {
                used[j] = true;
                int r = chosen[j], next = 0;
                double delta = double.PositiveInfinity;
                for (int k = 1; k <= m; ++k)
                {
                    if (used[k]) continue;
                    double value = score[r - 1, k - 1];
                    double cost = -value - row[r] - col[k];
                    if (value > 0 && cost < slack[k]) (slack[k], path[k]) = (cost, j);
                    if (slack[k] < delta) (delta, next) = (slack[k], k);
                }
                if (next == 0) return null;
                for (int k = 0; k <= m; ++k)
                    if (used[k]) { row[chosen[k]] += delta; col[k] -= delta; }
                    else slack[k] -= delta;
                j = next;
            } while (chosen[j] != 0);
            do
            {
                chosen[j] = chosen[path[j]];
                j = path[j];
            } while (j != 0);
        }
        var output = new int[n];
        for (int j = 1; j <= m; ++j)
            if (chosen[j] > 0) output[chosen[j] - 1] = j - 1;
        // Do not assign identities by enumeration order if an unused contour is an
        // equally good fit, or two identities could be swapped without changing cost.
        for (int i = 0; i < n; ++i)
            for (int j = 0; j < m; ++j)
            {
                if (j == output[i] || score[i, j] <= 0) continue;
                int other = chosen[j + 1] - 1;
                double gain = score[i, j] - score[i, output[i]];
                if (other >= 0)
                {
                    if (score[other, output[i]] <= 0) continue;
                    gain += score[other, output[i]] - score[other, j];
                }
                if (Math.Abs(gain) < 1e-9) return null;
            }
        return output;
    }
}
