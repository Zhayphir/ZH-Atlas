using System.Runtime.CompilerServices;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Cross open water only between separate land components. The rail
/// remains clipped to land. The sea deck is drawn as a separate visible span.</summary>
public static class IslandRails
{
    // Store horizontal land runs, not a second map-sized bitmap. The labels
    // are built lazily, once per immutable mask, and shared by all the rails.
    readonly record struct Run(int First, int Last, int Label);
    readonly record struct Gap(int Left, int Right, float Start, float End);
    sealed record Plan(BridgePath? Path, Bridges.Span[] Spans)
    {
        public static readonly Plan Invalid = new(null, []);
    }
    static readonly ConditionalWeakTable<LandSurface, Lazy<Index>> Masks = new();
    static Index For(LandSurface land) => Masks.GetValue(land, static key => new(() => new(key))).Value;

    sealed class Index
    {
        readonly Run[][] rows;
        readonly List<int> parent = [0];
        readonly LandSurface land;
        readonly float sx, sy;
        readonly ConditionalWeakTable<Item, Plan> plans = new();

        public Index(LandSurface mask)
        {
            land = mask;
            sx = (float)land.Columns / land.Width;
            sy = (float)land.Rows / land.Height;
            rows = new Run[land.Rows][];
            List<Run> current = [];
            Run[] above = [];
            // Four-connectivity is the same convention as IslandShore.
            for (int y = 0; y < rows.Length; y++)
            {
                current.Clear();
                int x = 0, j = 0;
                while (x < land.Columns)
                {
                    if (!land.DryCell(x, y)) { x++; continue; }
                    int first = x++;
                    while (x < land.Columns && land.DryCell(x, y)) x++;
                    while (j < above.Length && above[j].Last < first) j++;
                    int label = 0;
                    for (int k = j; k < above.Length && above[k].First < x; k++)
                    {
                        int other = Root(above[k].Label);
                        if (label == 0) label = other;
                        else if (label != other)
                        {
                            parent[Math.Max(label, other)] = Math.Min(label, other);
                            label = Math.Min(label, other);
                        }
                    }
                    if (label == 0) { label = parent.Count; parent.Add(label); }
                    current.Add(new(first, x - 1, label));
                }
                rows[y] = above = current.ToArray();
            }
            for (int i = 1; i < parent.Count; i++) parent[i] = Root(i);
        }

        int Root(int n)
        {
            while (parent[n] != n)
            {
                parent[n] = parent[parent[n]];
                n = parent[n];
            }
            return n;
        }

        int Component(int x, int y)
        {
            if ((uint)x >= land.Columns || (uint)y >= rows.Length) return -1;
            var r = rows[y];
            int lo = 0, hi = r.Length - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (x < r[mid].First) hi = mid - 1;
                else if (x > r[mid].Last) lo = mid + 1;
                else return parent[r[mid].Label];
            }
            return 0;
        }

        public int Component(Pt p) => !land.Contains(p) ? 0 :
            Component(Math.Min(land.Columns - 1, (int)(p.X * sx)), Math.Min(land.Rows - 1, (int)(p.Y * sy)));

        public Plan Route(Item item) => plans.GetValue(item, Build);
        Plan Build(Item item)
        {
            if (!item.IslandRail || item.Kind != Kind.Road || item.Style != PathStyle.Railway ||
                item.Dashed || item.Clip != Clip.Land || item.Points.Length is < 2 or > 65536 ||
                item.Size <= 0 || !item.Points.All(land.Contains)) return Plan.Invalid;
            var path = new BridgePath(item);
            if (!float.IsFinite(path.Length) || path.Length < .01f) return Plan.Invalid;
            int island = Component(item.Points[0]);
            float start = -1;
            List<Gap> gaps = [];
            int budget = 1 << 20;
            // Traverse the actual cells along the renderer's flattened curve. Do not
            // miss a narrow island on a long segment, or depend on the output zoom.
            for (int i = 0; i < path.Nodes[0].End; i++)
            {
                var a = path.Point(i);
                var b = path.Point(i + 1);
                if (a == b) continue;
                double u = a.X * sx, v = a.Y * sy;
                double du = b.X * sx - u, dv = b.Y * sy - v;
                if (!double.IsFinite(du) || !double.IsFinite(dv)) return Plan.Invalid;
                int x = (int)Math.Floor(u), y = (int)Math.Floor(v);
                int dx = Math.Sign(du), dy = Math.Sign(dv);
                double t = 0;
                while (t < 1)
                {
                    if (--budget < 0) return Plan.Invalid;
                    double tx = dx == 0 ? double.PositiveInfinity : (x + (dx > 0 ? 1 : 0) - u) / du;
                    double ty = dy == 0 ? double.PositiveInfinity : (y + (dy > 0 ? 1 : 0) - v) / dv;
                    double end = Math.Min(tx, ty);
                    if (end > t + 1e-10)
                    {
                        int id = Component(x, y);
                        if (id < 0) return Plan.Invalid;
                        float at = path.Station(i, (float)t);
                        if (id == 0 && start < 0) start = at;
                        else if (id > 0)
                        {
                            if (start >= 0)
                            {
                                if (gaps.Count >= 4096) return Plan.Invalid;
                                gaps.Add(new(island, id, start, at));
                                start = -1;
                            }
                            island = id;
                        }
                    }
                    if (tx <= ty) x += dx;
                    if (ty <= tx) y += dy;
                    t = end;
                }
            }
            if (start >= 0) gaps.Add(new(island, Component(item.Points[^1]), start, path.Length));
            if (gaps.Count == 0) return new(path, []);
            if (!gaps.Any(g => g.Left != g.Right)) return Plan.Invalid;
            // A tiny inlet on the very edge of a noisy coastline may be part
            // of a landing. A lake within one landmass must never be spanned.
            float cell = 1 / Math.Min(sx, sy);
            if (item.RailBridge != null && gaps.Count > 1)
            {
                // A detached pixel inside one water pocket can look like two
                // separate crossings. Combine these before testing the pocket.
                int last = 0;
                for (int i = 1; i < gaps.Count; i++)
                {
                    var a = gaps[last];
                    var b = gaps[i];
                    if (a.Left != a.Right && a.Right == b.Left && b.Right == a.Left && b.Start - a.End < 3 * cell)
                        gaps[last] = a with { Right = b.Right, End = b.End };
                    else gaps[++last] = b;
                }
                gaps.RemoveRange(last + 1, gaps.Count - last - 1);
                if (!gaps.Any(g => g.Left != g.Right)) return Plan.Invalid;
            }
            if (item.RailBridge != null && gaps.Any(g => g.Left == g.Right))
            {
                var crossings = gaps.Where(g => g.Left != g.Right).ToArray();
                var seated = crossings.ToList();
                int next = 0;
                foreach (var g in gaps)
                {
                    if (g.Left != g.Right) { next++; continue; }
                    // Always measure from a genuine sea crossing. Chaining
                    // accepted notches must not extend a bridge up a lake.
                    bool left = next == crossings.Length || next > 0 &&
                        g.Start - crossings[next - 1].End <= crossings[next].Start - g.End;
                    int slot = left ? next - 1 : next;
                    var sea = crossings[slot];
                    float bank = left ? sea.End : sea.Start;
                    float reach = Math.Max(4 * cell, path.At(bank).Z * 3);
                    if ((left ? g.End - bank : bank - g.Start) > reach ||
                        !CoastalNotch(path, g, sea, left, cell, ref budget)) return Plan.Invalid;
                    var target = seated[slot];
                    seated[slot] = target with { Start = Math.Min(target.Start, g.Start), End = Math.Max(target.End, g.End) };
                }
                gaps = seated;
            }
            // Ignore jagged peninsulas and speckles shorter than the two
            // landing shoes. The continuous deck must still change islands.
            int kept = 0;
            for (int i = 1; i < gaps.Count; i++)
            {
                var prev = gaps[kept];
                var next = gaps[i];
                float gap = next.Start - prev.End;
                float pad = Math.Max(3 * cell, path.At(prev.End).Z * 1.1f);
                if (gap > pad || prev.Right != next.Left)
                    gaps[++kept] = next;
                else gaps[kept] = prev with { Right = next.Right, End = next.End };
            }
            gaps.RemoveRange(kept + 1, gaps.Count - kept - 1);
            List<Bridges.Span> spans = [];
            for (int i = 0; i < gaps.Count; i++)
            {
                var g = gaps[i];
                if (g.Left == g.Right && (g.End - g.Start > 2 * cell ||
                    (i == 0 || g.Start - gaps[i - 1].End > 2 * cell) &&
                    (i + 1 == gaps.Count || gaps[i + 1].Start - g.End > 2 * cell))) return Plan.Invalid;
                float middle = (g.Start + g.End) / 2;
                float width = Math.Max(.05f, path.At(middle).Z);
                float pad = Math.Max(.55f * width, .55f * cell);
                float from = Math.Max(0, g.Start - pad), to = Math.Min(path.Length, g.End + pad);
                if (item.RailBridge != null)
                {
                    // A diagonal landing can have its centre on land and one
                    // rail still over water. Seat both shoulders before tapering.
                    from = Landing(path, g.Start, -1, cell);
                    to = Landing(path, g.End, 1, cell);
                }
                if (spans.Count > 0 && from < spans[^1].To)
                {
                    from = spans[^1].From;
                    to = Math.Max(to, spans[^1].To);
                    middle = (from + to) / 2;
                    spans.RemoveAt(spans.Count - 1);
                }
                if (to - from > .001f)
                    spans.Add(new(from, to, middle, width, to - from, 0, Clip.None, item.Opacity, false, false));
            }
            Bridges.AddRailApproaches(item, path, spans);
            return new(path, spans.ToArray());
        }

        bool CoastalNotch(BridgePath path, Gap notch, Gap sea, bool left, float cell, ref int budget)
        {
            // Trace only a small patch of *water* by four-connectivity. Dry
            // labels alone cannot distinguish an estuary from a nearby pond.
            int Sample(float station)
            {
                var point = path.Position(station);
                int x = Math.Clamp((int)(point.X * sx), 0, land.Columns - 1);
                int y = Math.Clamp((int)(point.Y * sy), 0, land.Rows - 1);
                return y * land.Columns + x;
            }
            int start = Sample((notch.Start + notch.End) * .5f);
            float inset = Math.Min(cell * 2, (sea.End - sea.Start) * .5f);
            int goal = Sample(left ? sea.End - inset : sea.Start + inset);
            int width = land.Columns;
            HashSet<int> visited = [start];
            Queue<int> queue = new();
            queue.Enqueue(start);
            void Visit(int x, int y)
            {
                if ((uint)x >= width || (uint)y >= land.Rows || land.DryCell(x, y)) return;
                int cellId = y * width + x;
                if (visited.Add(cellId)) queue.Enqueue(cellId);
            }
            while (queue.TryDequeue(out var id))
            {
                if (--budget < 0 || visited.Count > 16384) return false;
                if (id == goal) return true;
                int x = id % width, y = id / width;
                Visit(x + 1, y); Visit(x - 1, y); Visit(x, y + 1); Visit(x, y - 1);
            }
            // Very short cuts through a speck of procedural coastline noise
            // can be enclosed. Require a tiny component as well as a tiny cut.
            return notch.End - notch.Start <= 5.5f * cell && visited.Count <= 96 && land.DryBeforeErosion(start);
        }

        float Landing(BridgePath path, float edge, int sign, float cell)
        {
            float step = Math.Max(cell, path.At(edge).Z) * .15f;
            float distance = edge;
            for (int i = 3; i <= 24; i++)
            {
                distance = Math.Clamp(edge + sign * i * step, 0, path.Length);
                var point = path.At(distance);
                var along = path.Direction(distance, step);
                float x = -along.Y * point.Z * .48f, y = along.X * point.Z * .48f;
                if (land.Contains(new(point.X - x, point.Y - y)) &&
                    land.Contains(new(point.X + x, point.Y + y)) &&
                    land.Contains(new(point.X, point.Y))) break;
                if (distance == 0 || distance == path.Length) break;
            }
            return distance;
        }
    }

    public static bool DifferentIslands(Pt from, Pt to, LandSurface land)
    {
        if (!land.Contains(from) || !land.Contains(to)) return false;
        var index = For(land);
        return index.Component(from) != index.Component(to);
    }

    public static int Count(Item rail, LandSurface land) => For(land).Route(rail).Spans.Length;
    public static bool Allowed(Item rail, LandSurface land) => For(land).Route(rail).Path != null;

    internal static void Draw(SKCanvas canvas, Item rail, LandSurface land)
    {
        var plan = For(land).Route(rail);
        if (plan.Path == null) return;
        foreach (var span in plan.Spans) Bridges.Paint(canvas, rail, plan.Path, span, null);
    }
}
