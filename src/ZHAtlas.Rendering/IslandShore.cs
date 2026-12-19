using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Coastal snapping and walking on a single immutable terrain snapshot.
/// Coordinates and radii are in map units. Reuse while the snapshot is current.
/// </summary>
public sealed partial class IslandShore
{
    // One cell of water outside the map. Directed edges keep dry land on
    // their right. At a diagonal contact this preserves four-connected islands.
    static readonly int[] Dx = [1, 0, -1, 0], Dy = [0, 1, 0, -1];
    const double Inset = 1d / 32;
    const int MaxRadiusCells = 128, MaxEdges = 131072, MaxTurns = 65532;
    readonly LandSurface land;
    readonly int width, height, columns, rows;
    readonly double dx, dy;
    volatile Ring? last;

    readonly record struct Edge(int X, int Y, int Side)
    {
        public int U => X + (Side is 1 or 2 ? 1 : 0);
        public int V => Y + (Side is 2 or 3 ? 1 : 0);
    }

    readonly record struct Hit(Edge Edge, Pt Dry, double Along);
    readonly record struct Bend(double At, Pt Dry);

    // Built on demand for one contour, never for the entire map. Published
    // only after closure, so a worker may safely reuse a completed ring.
    sealed class Ring
    {
        public readonly Dictionary<int, double> Offsets = [];
        public readonly List<Bend> Bends = [];
        public double Length;
        public int[] Next = [];
    }

    public IslandShore(LandSurface land, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(land);
        if (width is <= 0 or > 16384) throw new ArgumentOutOfRangeException(nameof(width));
        if (height is <= 0 or > 16384) throw new ArgumentOutOfRangeException(nameof(height));
        this.land = land;
        this.width = width;
        this.height = height;
        columns = land.Columns;
        rows = land.Rows;
        dx = (double)width / columns;
        dy = (double)height / rows;
    }

    int Key(Edge e) => ((e.Y * columns + e.X) << 2) | e.Side;
    Pt At(double u, double v) => new((float)(u * dx), (float)(v * dy));
    bool Dry(int x, int y) => (uint)x < columns && (uint)y < rows && land.Contains(At(x + .5, y + .5));

    Edge Next(Edge e)
    {
        int side = e.Side;
        int x = e.X + Dx[side], y = e.Y + Dy[side];
        if (!Dry(x, y)) return new(e.X, e.Y, (side + 1) & 3);
        int left = (side + 3) & 3;
        int u = x + Dx[left], v = y + Dy[left];
        return Dry(u, v) ? new(u, v, left) : new(x, y, side);
    }

    bool Significant(Edge start)
    {
        // Tiny detached islets and pinholes should not steal snaps from a
        // nearby mainland or lake. Four cells have at most ten boundary edges.
        int area = 0;
        var e = start;
        for (int i = 0; i < 10; i++)
        {
            area += e.U * Dy[e.Side];
            e = Next(e);
            if (e == start) return Math.Abs(area) > 4;
        }
        return true;
    }

    /// <summary>Project from land or sea to a shoreline within radius. The
    /// returned point lies 1/32 mask cell inland. Search is local to 128 cells.</summary>
    public Pt? Snap(Pt p, float radius) => Locate(p, radius)?.Dry;

    Hit? Locate(Pt p, double radius)
    {
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !double.IsFinite(radius) || radius < 0) return null;
        radius = Math.Min(radius, MaxRadiusCells * Math.Min(dx, dy));
        if (p.X < -radius || p.Y < -radius || p.X > width + radius || p.Y > height + radius) return null;
        double x = p.X / dx, y = p.Y / dy;
        int x0 = Math.Max(-1, (int)Math.Floor(x - radius / dx) - 1);
        int y0 = Math.Max(-1, (int)Math.Floor(y - radius / dy) - 1);
        int x1 = Math.Min(columns, (int)Math.Floor(x + radius / dx));
        int y1 = Math.Min(rows, (int)Math.Floor(y + radius / dy));
        bool onLand = land.Contains(p);
        double best = radius * radius;
        Hit? result = null;
        for (int j = y0; j <= y1; j++)
        {
            double v = Math.Clamp(y, j, j + 1) - y;
            if (v * v * dy * dy > best) continue;
            for (int i = x0; i <= x1; i++)
            {
                double u = Math.Clamp(x, i, i + 1) - x;
                if (u * u * dx * dx + v * v * dy * dy > best || Dry(i, j) == onLand) continue;
                for (int side = 0; side < 4; side++)
                {
                    // Search only cells opposite the click. Convert the edge
                    // to its canonical land-side orientation before comparison.
                    int a = i + Dy[side], b = j - Dx[side];
                    if (Dry(a, b) != onLand) continue;
                    var e = onLand ? new Edge(a, b, (side + 2) & 3) : new Edge(i, j, side);
                    int tx = Dx[e.Side], ty = Dy[e.Side];
                    double t = Math.Clamp((x - e.U) * tx + (y - e.V) * ty, 0, 1);
                    double ex = (e.U + t * tx - x) * dx, ey = (e.V + t * ty - y) * dy;
                    double distance = ex * ex + ey * ey;
                    if (distance > best || distance == best && result is { } old && Key(e) >= Key(old.Edge)) continue;
                    if (!Significant(e)) continue;
                    // At a straight seam project continuously. Only corners
                    // require an inset along the tangent as well as the normal.
                    if (t < Inset || t > 1 - Inset)
                    {
                        int step = t < Inset ? -1 : 1;
                        int ax = e.X + step * tx, ay = e.Y + step * ty;
                        if (!Dry(ax, ay) || Dry(ax + ty, ay - tx)) t = Math.Clamp(t, Inset, 1 - Inset);
                    }
                    var snapped = At(e.U + t * tx - Inset * ty, e.V + t * ty + Inset * tx);
                    if (!land.Contains(snapped)) continue;
                    // Preserve an already snapped join exactly across repeated previews.
                    if (onLand && p.Distance(snapped) < .0001f) snapped = p;
                    result = new(e, snapped, t * (tx == 0 ? dy : dx));
                    best = distance;
                }
            }
        }
        return result;
    }

    Ring? Trace(Edge start, ref int budget)
    {
        if (last is { } known && known.Offsets.ContainsKey(Key(start))) return known;
        var ring = new Ring();
        var e = start;
        do
        {
            if (--budget < 0 || ring.Offsets.Count == MaxEdges || !ring.Offsets.TryAdd(Key(e), ring.Length)) return null;
            ring.Length += (e.Side & 1) == 0 ? dx : dy;
            var next = Next(e);
            if (next.Side != e.Side)
            {
                if (ring.Bends.Count == MaxTurns) return null;
                // Intersect the two inward-offset edge lines. At a concave
                // corner this lies in the connecting dry cell, never in water.
                var vertex = At(next.U - Inset * (Dy[e.Side] + Dy[next.Side]),
                                next.V + Inset * (Dx[e.Side] + Dx[next.Side]));
                if (!land.Contains(vertex)) return null;
                ring.Bends.Add(new(ring.Length, vertex));
            }
            e = next;
        } while (e != start);
        ring.Next = Shortcuts(ring.Bends);
        last = ring;
        return ring;
    }

    /// <summary>Choose the shorter or longer arc between points within 1.5
    /// cells of the same shore. Output is dry, endpoint-inclusive and intended
    /// for unsmoothed paths. Distinct islands and lake loops are never joined.</summary>
    public Pt[]? Follow(Pt from, Pt to, bool longer = false)
    {
        double tolerance = 1.5 * Math.Max(dx, dy);
        int budget = MaxEdges;
        if (from == to || Locate(from, tolerance) is not { } a || Locate(to, tolerance) is not { } b ||
            a.Dry == b.Dry || Trace(a.Edge, ref budget) is not { } ring ||
            !ring.Offsets.ContainsKey(Key(b.Edge))) return null;
        return Arc(ring, a, b, longer);
    }

    Pt[] Arc(Ring ring, Hit a, Hit b, bool longer = false, bool directed = false)
    {
        double start = ring.Offsets[Key(a.Edge)] + a.Along, end = ring.Offsets[Key(b.Edge)] + b.Along;
        double distance = end - start;
        if (distance < 0) distance += ring.Length;
        // Stable tie break for diametrically opposite endpoints, independent of
        // which edge first populated the cache or which direction was clicked.
        bool forward = Math.Abs(2 * distance - ring.Length) < .00001
            ? Key(a.Edge) < Key(b.Edge) : 2 * distance < ring.Length;
        if (longer) forward = !forward;
        if (directed) forward = true;
        if (!forward) { (start, end) = (end, start); (a, b) = (b, a); }
        List<Pt> path = [a.Dry];
        void Append(double after, double before)
        {
            int lo = 0, hi = ring.Bends.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (ring.Bends[mid].At <= after) lo = mid + 1;
                else hi = mid;
            }
            for (int i = lo; i < ring.Bends.Count && ring.Bends[i].At < before;)
            {
                var point = ring.Bends[i].Dry;
                if (point != path[^1]) path.Add(point);
                int next = ring.Next[i];
                // Never jump past an anchor on a later request to the cached ring.
                i = next < ring.Bends.Count && ring.Bends[next].At < before ? next : i + 1;
            }
        }
        if (end < start)
        {
            Append(start, double.PositiveInfinity);
            Append(0, end);
        }
        else Append(start, end);
        if (b.Dry != path[^1]) path.Add(b.Dry);
        var result = Simplify(path);
        if (!forward) Array.Reverse(result);
        return result;
    }

    // Select local chords once per ring. Every skipped corner must be within
    // one mask cell and project forward on the chord. Check the crossed cells,
    // too, since low geometric error alone could hide an inlet or a lake.
    int[] Shortcuts(List<Bend> bends)
    {
        var next = new int[bends.Count];
        for (int i = 0; i < bends.Count; i++)
        {
            next[i] = i + 1;
            Pt a = bends[i].Dry;
            for (int j = Math.Min(i + 8, bends.Count - 1); j > i + 1; j--)
            {
                Pt b = bends[j].Dry;
                double x = (b.X - a.X) / dx, y = (b.Y - a.Y) / dy;
                double length2 = x * x + y * y;
                if (length2 < .25 || length2 > 144) continue;
                double along = 0;
                int k = i + 1;
                for (; k < j; k++)
                {
                    Pt p = bends[k].Dry;
                    double u = (p.X - a.X) / dx, v = (p.Y - a.Y) / dy;
                    double cross = u * y - v * x, dot = u * x + v * y;
                    if (cross * cross > length2 || dot < along || dot > length2) break;
                    along = dot;
                }
                if (k < j || !DryChord(a, b)) continue;
                next[i] = j;
                break;
            }
        }
        return next;
    }

    bool DryChord(Pt a, Pt b)
    {
        double u = a.X / dx, v = a.Y / dy, endU = b.X / dx, endV = b.Y / dy;
        int x = (int)u, y = (int)v, endX = (int)endU, endY = (int)endV;
        int stepX = Math.Sign(endX - x), stepY = Math.Sign(endY - y);
        double du = endU - u, dv = endV - v;
        while (x != endX || y != endY)
        {
            double tx = x == endX ? double.PositiveInfinity : (x + (stepX > 0 ? 1 : 0) - u) / du;
            double ty = y == endY ? double.PositiveInfinity : (y + (stepY > 0 ? 1 : 0) - v) / dv;
            if (Math.Abs(tx - ty) <= .00001 && (!Dry(x + stepX, y) || !Dry(x, y + stepY))) return false;
            if (tx < ty) x += stepX;
            else y += stepY;
            if (!Dry(x, y)) return false;
        }
        return true;
    }

    static Pt[] Simplify(List<Pt> points)
    {
        // Consecutive collinear shortcuts along a staircase form one diagonal.
        int count = 0;
        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            if (count >= 2)
            {
                var u = points[count - 1] - points[count - 2];
                var v = p - points[count - 1];
                if (Math.Abs(u.X * v.Y - u.Y * v.X) < .00001f && u.X * v.X + u.Y * v.Y > 0)
                    count--;
            }
            points[count++] = p;
        }
        points.RemoveRange(count, points.Count - count);
        return points.ToArray();
    }
}
