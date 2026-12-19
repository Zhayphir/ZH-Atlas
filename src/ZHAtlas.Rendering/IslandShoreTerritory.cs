using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

public sealed partial class IslandShore
{
    const int MaxPolygon = 65536;
    readonly record struct Anchor(Pt Point, Hit? Coast);

    // A snap is inset a fraction of a cell. On a staircase-shaped bank the first
    // dry-to-dry chord can graze the adjacent wet cell. Move inside the exact same
    // dry cell in that case. Do not jump over a channel, even a single pixel wide.
    public bool Approach(Pt from, Pt to, out Pt start, out Pt end)
    {
        start = from;
        end = to;
        if (LandPaths.Shore(from, to, land.Contains) == to) return true;
        if (!land.Contains(from) || !land.Contains(to)) return false;
        Pt Across(Pt p) => Locate(p, 1.5 * Math.Max(dx, dy)) == null ? p :
            At(Math.Floor(p.X / dx) + .5, Math.Floor(p.Y / dy) + .5);
        var a = Across(from);
        var b = Across(to);
        if (a == from && b == to || LandPaths.Shore(a, b, land.Contains) != b) return false;
        start = a;
        end = b;
        return true;
    }

    /// <summary>
    /// Build a straight-edged, implicitly closed land-clipped territory. Adjacent
    /// coastal anchors follow one shore, including the closing pair. Three or more
    /// distinct anchors all on one contour select its whole ring in shoreline order.
    /// Returns null instead of creating a wet bridge or an incomplete polygon.
    /// </summary>
    public Pt[]? Territory(IReadOnlyList<Pt> anchors)
    {
        if (anchors.Count is < 3 or > MaxPolygon + 1) return null;
        var nodes = new List<Anchor>(anchors.Count);
        double tolerance = 1.5 * Math.Max(dx, dy);
        foreach (var p in anchors)
        {
            var hit = Locate(p, tolerance);
            if (hit == null && !land.Contains(p)) return null;
            var at = hit?.Dry ?? p;
            if (nodes.Count == 0 || nodes[^1].Point != at) nodes.Add(new(at, hit));
        }
        if (nodes.Count > 1 && nodes[0].Point == nodes[^1].Point) nodes.RemoveAt(nodes.Count - 1);
        if (nodes.Count is < 3 or > MaxPolygon || nodes.Select(n => n.Point).Distinct().Count() != nodes.Count)
            return null;

        int work = MaxEdges * 2;
        Ring? whole = null;
        if (nodes.TrueForAll(n => n.Coast.HasValue))
        {
            var first = nodes[0].Coast!.Value;
            var ring = Trace(first.Edge, ref work);
            if (ring == null) return null;
            if (nodes.TrueForAll(n => ring.Offsets.ContainsKey(Key(n.Coast!.Value.Edge))))
            {
                // Keep the first join fixed. Sorting by distance from it visits the
                // entire coast once even if all clicks were on a short headland.
                whole = ring;
                double origin = ring.Offsets[Key(first.Edge)] + first.Along;
                double Position(Anchor node)
                {
                    var hit = node.Coast!.Value;
                    double d = ring.Offsets[Key(hit.Edge)] + hit.Along - origin;
                    return d < 0 ? d + ring.Length : d;
                }
                nodes = nodes.OrderBy(Position).ToList();
            }
        }

        int remaining = 1 << 20;
        var polygon = new List<Pt>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++)
        {
            var a = nodes[i];
            var b = nodes[(i + 1) % nodes.Count];
            if (a.Coast is { } from && b.Coast is { } to)
            {
                var ring = whole ?? Trace(from.Edge, ref work);
                if (ring == null) return null;
                if (ring.Offsets.ContainsKey(Key(to.Edge)))
                {
                    var edge = Arc(ring, from, to, directed: whole != null);
                    if (polygon.Count + edge.Length - 1 > MaxPolygon) return null;
                    for (int j = 0; j < edge.Length - 1; j++) polygon.Add(edge[j]);
                    continue;
                }
            }
            // Distinct contours may be linked across the interior of one island
            // (e.g. a lake to the sea), but never across a strait.
            remaining -= (int)Math.Ceiling(a.Point.Distance(b.Point) * 8);
            if (remaining < 0 || !Approach(a.Point, b.Point, out var start, out var end)) return null;
            polygon.Add(a.Point);
            if (start != a.Point) polygon.Add(start);
            if (end != b.Point) polygon.Add(end);
            if (polygon.Count > MaxPolygon) return null;
        }

        double twiceArea = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            twiceArea += (double)a.X * b.Y - (double)b.X * a.Y;
        }
        if (whole != null && twiceArea <= 0) return null; // A lake alone contains no land to fill.
        return Math.Abs(twiceArea) > .0001 ? polygon.ToArray() : null;
    }
}
