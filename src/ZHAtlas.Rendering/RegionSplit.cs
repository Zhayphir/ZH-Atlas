using System.Runtime.CompilerServices;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Cut one straight-edged territory on the same lattice as automatic frontiers.</summary>
public static class RegionSplit
{
    readonly record struct Edge(Pt A, Pt B);

    // Item point arrays are immutable. Avoid rebuilding a large edge index on every hover.
    static readonly ConditionalWeakTable<Pt[], Edge[]> Outlines = new();

    static Edge[] Edges(Item item)
    {
        if (item.Kind != Kind.Region || item.Smooth || item.Points.Length is < 3 or > 65_536) return [];
        return Outlines.GetValue(item.Points, static points =>
        {
            HashSet<Edge> edges = [];
            var a = points[^1];
            double area = 0;
            foreach (var b in points)
            {
                if (!(Math.Abs(b.X) <= 131072 && Math.Abs(b.Y) <= 131072)) return [];
                if (a == b) continue;
                // Retraced stitches have zero winding and are not real sides of a hole.
                if (!edges.Remove(new(b, a)) && !edges.Add(new(a, b))) return [];
                area += (double)a.X * b.Y - (double)a.Y * b.X;
                a = b;
            }
            return edges.Count < 3 || Math.Abs(area) < .0001 ? [] : [.. edges];
        });
    }

    /// <summary>Point in the original outline, including the real edges. The caller owns the land mask.</summary>
    public static bool Contains(Item region, Pt p)
    {
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) return false;
        int winding = 0;
        foreach (var (a, b) in Edges(region))
        {
            if (p.Y < Math.Min(a.Y, b.Y) || p.Y > Math.Max(a.Y, b.Y)) continue;
            double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y;
            double cross = dx * ((double)p.Y - a.Y) - dy * ((double)p.X - a.X);
            // At 16K a projected point stored in Pt can round off its line by a
            // fraction of a millipixel. Scale the cross-product tolerance by length.
            if (Math.Abs(cross) <= .002 * (Math.Abs(dx) + Math.Abs(dy)) &&
                p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X)) return true;
            if (a.Y <= p.Y && b.Y > p.Y && cross > 0) ++winding;
            if (a.Y > p.Y && b.Y <= p.Y && cross < 0) --winding;
        }
        return winding != 0;
    }

    public static Pt? Snap(Item region, Pt p, float radius)
    {
        if (!float.IsFinite(radius) || radius < 0 || !float.IsFinite(p.X) || !float.IsFinite(p.Y)) return null;
        Pt? nearest = null;
        double limit = (double)radius * radius;
        foreach (var (a, b) in Edges(region))
        {
            double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y;
            double t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (dx * dx + dy * dy), 0, 1);
            double x = a.X + t * dx, y = a.Y + t * dy;
            double d = (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y);
            if (d > limit || d == limit && nearest != null) continue;
            nearest = new((float)x, (float)y);
            limit = d;
        }
        return nearest;
    }

    /// <summary>Return both new faces in descending land area, or the replacements
    /// for the one or two supplied parts in their original order. Invalid cuts return null.</summary>
    public static Pt[][]? Compute(int width, int height, Func<Pt, bool> isLand, Item region, Item divider,
        IReadOnlyList<Item>? oldParts = null, Item? previousDivider = null)
    {
        if (width is <= 0 or > 16384 || height is <= 0 or > 16384 || region.Clip != Clip.Land ||
            Edges(region).Length == 0 || !RegionLinks.Border(divider) || oldParts?.Count > 2) return null;
        var (w, h) = BorderRegions.Resolution(width, height);
        float sx = w / (float)width, sy = h / (float)height;
        float tolerance = 2 / Math.Min(sx, sy) + .001f;
        var line = divider.Points;
        if (line[0] == line[^1] || Snap(region, line[0], tolerance) == null ||
            Snap(region, line[^1], tolerance) == null) return null;
        for (int i = 1; i < line.Length; ++i)
        {
            var v = line[i] - line[i - 1];
            if (v == default) return null;
            if (divider.Smooth || i == 1) continue;
            var u = line[i - 1] - line[i - 2];
            if (u.X * v.Y == u.Y * v.X && u.X * v.X + u.Y * v.Y < 0) return null;
        }

        using var clip = new SKRegion(new SKRectI(0, 0, w, h));
        SKRegion Raster(Pt[] points)
        {
            using var path = Geometry.Curve(points, true, false);
            path.Transform(SKMatrix.CreateScale(sx, sy));
            var filled = new SKRegion();
            filled.SetPath(path, clip);
            return filled;
        }

        // Sample exactly once for each covered cell, including the parts that may
        // never be reached by the flood from the divider (an island or an enclave).
        var domain = new bool[w * h];
        int area = 0;
        using (var mask = Raster(region.Points))
        using (var it = mask.CreateRectIterator())
            while (it.Next(out var r))
                for (int y = r.Top; y < r.Bottom; ++y)
                    for (int x = r.Left; x < r.Right; ++x)
                        if (isLand(new((x + .5f) / sx, (y + .5f) / sy)))
                        {
                            domain[y * w + x] = true;
                            ++area;
                        }
        if (area < 12) return null;
        bool InDomain(Pt p)
        {
            int x = (int)Math.Floor(p.X * sx), y = (int)Math.Floor(p.Y * sy);
            return (uint)x < (uint)w && (uint)y < (uint)h && domain[y * w + x];
        }
        bool Covers(Pt[][] parts)
        {
            using var a = Raster(parts[0]);
            using var b = Raster(parts[1]);
            if (a.IsEmpty || b.IsEmpty || a.Intersects(b)) return false;
            a.Op(b, SKRegionOperation.Union);
            int count = 0;
            using var it = a.CreateRectIterator();
            while (it.Next(out var r))
                for (int y = r.Top; y < r.Bottom; ++y)
                {
                    if (domain.AsSpan(y * w + r.Left, r.Width).Contains(false)) return false;
                    count += r.Width;
                }
            return count == area;
        }
        var result = BorderRegions.Divide(width, height, InDomain, divider, area, Covers);
        if (result == null || oldParts == null || oldParts.Count == 0) return result;
        return RegionLinks.MatchFaces(width, height, result, divider, oldParts, previousDivider);
    }
}
