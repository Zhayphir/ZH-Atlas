using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

public enum CoastSide { Smaller, Larger, Both }

/// <summary>Find faces created by the last border. Coordinates and handles are in map space.
/// A result is a straight-edged ring, with holes linked by retraced zero-area cuts on land.
/// Use Smooth=false, Clip.Land and draw the actual border separately.</summary>
public static class BorderRegions
{
    internal static (int Columns, int Rows) Resolution(int width, int height)
    {
        double scale = Math.Min(1, Math.Sqrt(2_097_152d / ((double)width * height)));
        return (Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)));
    }

    internal static Pt[][]? Divide(int width, int height, Func<Pt, bool> domain, Item divider, int area,
        Func<Pt[][], bool> covers)
    {
        var grid = new Grid(width, height, domain, true);
        return grid.Draw(divider, true) ? grid.Partition(divider, area, covers) : null;
    }

    public static Pt[][] Find(int width, int height, Func<Pt, bool> isLand, IReadOnlyList<Item> existing,
        Item added, CoastSide side = CoastSide.Smaller)
    {
        if (width is <= 0 or > 16384 || height is <= 0 or > 16384 ||
            added.Kind != Kind.Border || added.Points.Length < 2) return [];
        var grid = new Grid(width, height, isLand);
        foreach (var item in existing)
            if (item.Kind == Kind.Border && item.Points.Length >= 2 && !grid.Draw(item, false)) return [];
        return grid.Draw(added, true) ? grid.Faces(side) : [];
    }

    private sealed class Face(int first, int start, int index)
    {
        public int First = first, Start = start, Root = index, Area, Entry;
        public bool Coast, OnOuterRing;
    }

    private sealed class Grid
    {
        // A one-cell sea apron makes four-neighbour and contour walks safe at the page edge.
        // A wall belongs to the north or west side of the cell. No land pixels are erased.
        const byte North = 1, West = 2, NewNorth = 4, NewWest = 8, Traced = 16, Crossing = 32;
        const int Sea = -1, Land = -2, MinArea = 6;
        readonly int w, h, stride;
        readonly float sx, sy;
        readonly Func<Pt, bool> isLand;
        readonly byte[] walls;
        readonly int[] labels, cells;
        readonly List<Face> faces = [new(0, 0, 0)];
        readonly List<int> cuts = [];
        int tail, samples = 4_000_000, nodes = 250_000;
        readonly bool splitting;
        bool closed, retraced;
        int reversedSteps;

        public Grid(int width, int height, Func<Pt, bool> terrain, bool split = false)
        {
            (w, h) = Resolution(width, height);
            splitting = split;
            sx = w / (float)width;
            sy = h / (float)height;
            stride = w + 2;
            walls = new byte[stride * (h + 2)];
            labels = new int[walls.Length];
            // Also used to walk the (w+1) by (h+1) lattice vertices before labelling.
            cells = new int[labels.Length];
            isLand = terrain;
            Array.Fill(labels, Sea, 0, stride);
            Array.Fill(labels, Sea, labels.Length - stride, stride);
            for (int row = 1; row <= h; row++)
                labels[row * stride] = labels[row * stride + w + 1] = Sea;
        }

        int Label(int c)
        {
            if (labels[c] == 0)
                labels[c] = isLand(new((c % stride - .5f) / sx, (c / stride - .5f) / sy)) ? Land : Sea;
            return labels[c];
        }

        int Vertex(float x, float y) => (Math.Clamp((int)MathF.Round(y * sy), 0, h) + 1) * stride +
                                        Math.Clamp((int)MathF.Round(x * sx), 0, w) + 1;

        // A dangling line stays open unless it already ends within two cells of water.
        int NearShore(int v)
        {
            int x = v % stride - 1, y = v / stride - 1, nearest = v, best = 5;
            for (int j = Math.Max(-2, -y); j <= Math.Min(2, h - y); j++)
                for (int i = Math.Max(-2, -x); i <= Math.Min(2, w - x); i++)
                {
                    int d = i * i + j * j;
                    if (d >= best) continue;
                    int a = v + j * stride + i;
                    if (Label(a) == Sea || Label(a - 1) == Sea || Label(a - stride) == Sea || Label(a - stride - 1) == Sea)
                    {
                        best = d;
                        nearest = a;
                    }
                }
            if (splitting || best == 5 || x == 0 || y == 0 || x == w || y == h) return nearest;
            return ConnectedShore(v, x, y, nearest);
        }

        // A rough shore can have a tiny isolated wet speck just inland. Prefer the
        // nearest water connected to the exterior of a local window. Without such
        // a connection, retain the original lake shore. A long open stroke remains open.
        int ConnectedShore(int v, int x, int y, int fallback)
        {
            const int radius = 11, side = 2 * radius;
            Span<byte> water = stackalloc byte[side * side];
            Span<int> queue = stackalloc int[side * side];
            int tail = 0, best = 101, result = fallback;
            for (int k = 0; k < water.Length; ++k)
            {
                int i = k % side, j = k / side;
                int col = x + i - radius, row = y + j - radius;
                bool wet = col < 0 || col >= w || row < 0 || row >= h ||
                    Label((row + 1) * stride + col + 1) == Sea;
                if (wet && (i == 0 || j == 0 || i == side - 1 || j == side - 1))
                {
                    queue[tail++] = k;
                    wet = false;
                }
                water[k] = (byte)(wet ? 1 : 0);
            }
            ReadOnlySpan<int> steps = [1, -1, side, -side];
            for (int n = 0; n < tail; n++)
            {
                int k = queue[n], dx = k % side - radius, dy = k / side - radius;
                if (dx < 0) dx++;
                if (dy < 0) dy++;
                int distance = dx * dx + dy * dy;
                if (distance < best && x + dx >= 0 && x + dx <= w && y + dy >= 0 && y + dy <= h)
                {
                    result = v + dy * stride + dx;
                    best = distance;
                    if (best == 0) return result;
                }
                foreach (int step in steps)
                {
                    int q = k + step;
                    // Both lateral edges of the window are already queued or dry.
                    if ((uint)q >= (uint)water.Length || water[q] == 0) continue;
                    water[q] = 0;
                    queue[tail++] = q;
                }
            }
            return result;
        }

        void Mark(int c, byte edge, bool fresh)
        {
            // Even/odd winding of an explicitly closed stroke, including any parts that
            // coincide with previous borders. Opposite traversals cancel each other.
            if (fresh && closed && edge == West) walls[c] ^= Crossing;
            int key = 2 * c + (edge == West ? 1 : 0);
            if ((walls[c] & edge) != 0)
            {
                if (splitting)
                {
                    // Quantising a sharp corner may take one or two lattice steps
                    // immediately back. Cancel just that spur, never a longer retrace.
                    if (cuts.Count != 0 && cuts[^1] == key && ++reversedSteps <= 2)
                    {
                        cuts.RemoveAt(cuts.Count - 1);
                        walls[c] &= (byte)~(edge | edge << 2);
                    }
                    else retraced = true;
                }
                return;
            }
            reversedSteps = 0;
            walls[c] |= edge;
            if (!fresh) return;
            walls[c] |= (byte)(edge << 2);
            cuts.Add(key);
        }

        void Connect(int a, int b, bool fresh)
        {
            // Consecutive samples are less than a cell apart. Resolve a corner crossing in
            // canonical X order, so reversing the same stroke yields the same stair step.
            if (a % stride > b % stride && !splitting) (a, b) = (b, a);
            while (a % stride < b % stride) Mark(a++, North, fresh);
            while (a / stride < b / stride) { Mark(a, West, fresh); a += stride; }
            while (a / stride > b / stride) { a -= stride; Mark(a, West, fresh); }
            while (a > b) Mark(--a, North, fresh);
        }

        public bool Draw(Item item, bool fresh)
        {
            if ((nodes -= item.Points.Length) < 0) return false;
            using var path = Geometry.Curve(item.Points, false, item.Smooth, item.HandlesIn, item.HandlesOut);
            using var measure = new SKPathMeasure(path, false, 3);
            float length = measure.Length;
            if (!float.IsFinite(length) || length * Math.Max(sx, sy) * 3 > samples) return false;
            if (length <= 0) return true;
            int steps = (int)Math.Ceiling(length * Math.Max(sx, sy) * 3);
            samples -= steps;
            var start = item.Points[0];
            int v = Vertex(start.X, start.Y);
            int last = Vertex(item.Points[^1].X, item.Points[^1].Y);
            bool loop = v == last || fresh && ExistingRoute(v, last);
            if (loop && splitting) return false;
            if (fresh) closed = loop;
            if (!loop) Connect(NearShore(v), v, fresh);
            for (int i = 1; i <= steps; i++)
            {
                if (!measure.GetPositionAndTangent(Math.Min(length, length * i / steps), out var p, out _)) return false;
                if (splitting && Math.Min(i, steps - i) > 6 && !isLand(new(p.X, p.Y))) return false;
                int next = i == steps ? last : Vertex(p.X, p.Y);
                if (next != v) Connect(v, next, fresh);
                v = next;
            }
            if (!loop) Connect(v, NearShore(v), fresh);
            return true;
        }

        // The previous borders may supply the closing arc even where part of that arc
        // follows the shore. Recover a shortest such arc without using coastline edges.
        // This runs once, before the new wall is drawn, and only at two old junctions.
        bool ExistingRoute(int start, int end)
        {
            bool Incident(int v) => (walls[v] & (North | West)) != 0 ||
                (walls[v - 1] & North) != 0 || (walls[v - stride] & West) != 0;
            if (!Incident(start) || !Incident(end)) return false;
            var parent = new byte[walls.Length];
            int count = 1;
            cells[0] = start;
            parent[start] = 5;
            void Push(int v, byte dir)
            {
                if (parent[v] != 0) return;
                parent[v] = dir;
                cells[count++] = v;
            }
            for (int n = 0; n < count && parent[end] == 0; n++)
            {
                int v = cells[n];
                if ((walls[v] & North) != 0) Push(v + 1, 1);
                if ((walls[v] & West) != 0) Push(v + stride, 2);
                if ((walls[v - 1] & North) != 0) Push(v - 1, 3);
                if ((walls[v - stride] & West) != 0) Push(v - stride, 4);
            }
            if (parent[end] == 0) return false;
            for (int v = end; v != start;)
            {
                int dir = parent[v] - 1, prior = v - Step(dir);
                if ((dir & 1) != 0) walls[Math.Min(v, prior)] ^= Crossing;
                v = prior;
            }
            return true;
        }

        bool InLoop(int c)
        {
            bool inside = false;
            for (int stop = c - c % stride; c > stop; --c)
                if ((walls[c] & Crossing) != 0) inside = !inside;
            return inside;
        }

        // Label only faces adjacent to a new edge. Each cell is sampled at most once.
        int Flood(int seed)
        {
            if (labels[seed] > 0) return labels[seed];
            int id = faces.Count;
            var face = new Face(tail, seed, id);
            faces.Add(face);
            void Visit(int at)
            {
                if (Label(at) != Land) return;
                labels[at] = id;
                cells[tail++] = at;
                face.Start = Math.Min(at, face.Start);
            }
            Visit(seed);
            for (int k = face.First; k < tail; k++)
            {
                int c = cells[k];
                if ((walls[c] & North) == 0) Visit(c - stride);
                if ((walls[c] & West) == 0) Visit(c - 1);
                if ((walls[c + stride] & North) == 0) Visit(c + stride);
                if ((walls[c + 1] & West) == 0) Visit(c + 1);
            }
            face.Area = tail - face.First;
            return id;
        }

        int Root(int i)
        {
            while (faces[i].Root != i) i = faces[i].Root = faces[faces[i].Root].Root;
            return i;
        }

        bool LabelCuts()
        {
            // Joining the neighbours across *only* the new walls reconstructs the old
            // connected components. An open stroke or a retrace never splits one.
            foreach (int cut in cuts)
            {
                int a = cut >> 1, b = a - ((cut & 1) == 0 ? stride : 1);
                if (Label(a) == Sea || Label(b) == Sea) continue;
                int u = Root(Flood(a)), v = Root(Flood(b));
                if (faces.Count > 8192) return false;
                if (u != v) faces[Math.Max(u, v)].Root = Math.Min(u, v);
            }
            return true;
        }

        // A subdivision must account for every cell, including any disconnected land
        // the stroke never reached. No incidental loops or dangling branches are valid.
        public Pt[][]? Partition(Item divider, int expected, Func<Pt[][], bool> covers)
        {
            if (retraced || !LabelCuts() || faces.Count != 3 || tail != expected ||
                Root(1) != Root(2) || Math.Min(faces[1].Area, faces[2].Area) < MinArea) return null;
            bool Near(Pt p, float x, float y)
            {
                float dx = p.X * sx - x, dy = p.Y * sy - y;
                return dx * dx + dy * dy <= 6.25f;
            }
            foreach (int cut in cuts)
            {
                int a = cut >> 1, b = a - ((cut & 1) == 0 ? stride : 1);
                if (Label(a) == Sea || Label(b) == Sea)
                {
                    float x = a % stride - 1 + ((cut & 1) == 0 ? .5f : 0);
                    float y = a / stride - 1 + ((cut & 1) == 0 ? 0 : .5f);
                    if (!Near(divider.Points[0], x, y) && !Near(divider.Points[^1], x, y)) return null;
                }
                else if (labels[a] == labels[b]) return null;
            }
            int first = faces[1].Area >= faces[2].Area ? 1 : 2;
            for (int pass = 0; pass < 2; ++pass)
            {
                if (pass > 0)
                    for (int k = 0; k < tail; k++) walls[cells[k]] &= unchecked((byte)~Traced);
                InspectOuter(1);
                InspectOuter(2);
                var a = Polygon(first, pass == 0);
                var b = Polygon(3 - first, pass == 0);
                if (a is not { Length: >= 3 } || b is not { Length: >= 3 } || a.Length + b.Length > 65536) continue;
                Pt[][] pair = [a, b];
                if (covers(pair)) return pair;
            }
            return null;
        }

        public Pt[][] Faces(CoastSide side)
        {
            if (!LabelCuts()) return [];
            List<Pt[]> result = [];
            int budget = 65536;
            foreach (var group in Enumerable.Range(1, faces.Count - 1).Where(i => faces[i].Area >= MinArea).GroupBy(Root))
            {
                if (group.Count() < 2) continue;
                foreach (int id in group) InspectOuter(id);
                // A closed loop sits on the outer ring of its inside face and on a hole
                // of the complement. The latter must never become a territory.
                var active = group.Where(i => closed ? InLoop(faces[i].Start) : faces[i].OnOuterRing).ToArray();
                if (active.Length == 0) continue;
                bool loop = closed || active.Length < group.Count();
                bool coast = active.Any(i => faces[i].Coast);
                bool mixed = !loop && coast && active.Any(i => !faces[i].Coast);
                int largest = active.MaxBy(i => faces[i].Area);
                foreach (int id in active)
                {
                    if (mixed && faces[id].Coast) continue;
                    if (!loop && !mixed)
                    {
                        var choice = coast ? side : CoastSide.Smaller;
                        if (choice == CoastSide.Smaller && id == largest ||
                            choice == CoastSide.Larger && id != largest) continue;
                    }
                    var ring = Polygon(id);
                    if (ring == null || (budget -= ring.Length) < 0) return [];
                    if (ring.Length >= 3) result.Add(ring);
                }
            }
            return [.. result];
        }

        // Oriented edges keep the enclosed cells on their right. Direction 0 is east
        // along the top of the cell, followed clockwise by south, west and north.
        int Step(int dir) => dir switch { 0 => 1, 1 => stride, 2 => -1, _ => -stride };
        int Outside(int edge) => Label((edge >> 2) + Step((edge + 3) & 3));

        int Next(int edge, int id)
        {
            int c = edge >> 2, dir = edge & 3, forward = c + Step(dir), left = (dir + 3) & 3;
            if (labels[forward] != id) return c * 4 + ((dir + 1) & 3);
            int corner = forward + Step(left);
            return labels[corner] == id ? corner * 4 + left : forward * 4 + dir;
        }

        void InspectOuter(int id)
        {
            var face = faces[id];
            int start = face.Start * 4, edge = start;
            face.Entry = start;
            do
            {
                int c = edge >> 2, dir = edge & 3, across = c + Step((dir + 3) & 3);
                if (dir == 0) walls[c] |= Traced;
                if (Label(across) == Sea) face.Coast = true;
                else if ((walls[Math.Max(c, across)] & ((dir & 1) == 0 ? NewNorth : NewWest)) != 0)
                    face.OnOuterRing = true;
                int next = Next(edge, id);
                // Start a chain at a junction, not arbitrarily midway down a shared edge.
                if (Outside(edge) != Outside(next)) face.Entry = next;
                edge = next;
            } while (edge != start);
        }

        // For every hole, choose its lowest north-facing edge and cast a ray straight
        // down on land to the next boundary. The cuts form an acyclic tree: every
        // subsequent hole must extend farther south. No cut crosses water or an enclave.
        Dictionary<int, int>? Bridges(int id)
        {
            var face = faces[id];
            Dictionary<int, int> jumps = [];
            for (int i = face.First; i < face.First + face.Area; i++)
            {
                int cell = cells[i];
                if (labels[cell - stride] == id || (walls[cell] & Traced) != 0) continue;
                int start = cell * 4, edge = start, south = cell;
                do
                {
                    if ((edge & 3) == 0)
                    {
                        walls[edge >> 2] |= Traced;
                        south = Math.Max(south, edge >> 2);
                    }
                    edge = Next(edge, id);
                } while (edge != start);
                if (jumps.Count >= 16384) return null;
                int to = south;
                while (labels[to + stride] == id) to += stride;
                jumps[south * 4] = to * 4 + 2;
                jumps[to * 4 + 2] = south * 4;
            }
            return jumps;
        }

        Pt VertexOf(int edge)
        {
            int c = edge >> 2, dir = edge & 3;
            return new(c % stride - 1 + (dir is 1 or 2 ? 1 : 0), c / stride - 1 + (dir >= 2 ? 1 : 0));
        }

        Pt Mid(int edge) => VertexOf(edge) + new Pt((edge & 3) == 0 ? .5f : -.5f, 0);

        Pt[]? Polygon(int id, bool simplify = true)
        {
            var jumps = Bridges(id);
            if (jumps == null) return null;
            int start = faces[id].Entry, edge = start;
            List<Pt> corners = [VertexOf(start)], simplified = [];
            void Flush(Pt point)
            {
                corners.Add(point);
                if (simplify) Reduce(corners, 0, corners.Count - 1, simplified, 0);
                else for (int n = 0; n < corners.Count - 1; n++) simplified.Add(corners[n]);
                corners.Clear();
            }
            do
            {
                if (jumps.TryGetValue(edge, out int target))
                {
                    Flush(Mid(edge));
                    simplified.Add(Mid(edge));
                    corners.Add(Mid(target));
                    edge = target;
                }
                int next = Next(edge, id);
                if (next != start)
                {
                    // Adjacent territories simplify their common chain with the same anchors.
                    if (Outside(edge) != Outside(next))
                    {
                        Flush(VertexOf(next));
                        corners.Add(VertexOf(next));
                    }
                    else if ((edge & 3) != (next & 3)) corners.Add(VertexOf(next));
                }
                if (corners.Count > 262144 || simplified.Count > 65536) return null;
                edge = next;
            } while (edge != start);
            Flush(VertexOf(start));
            return simplified.Select(p => new Pt(p.X / sx, p.Y / sy)).ToArray();
        }

        // Bounded Douglas–Peucker, keeping the endpoints of each retraced cut exact.
        static void Reduce(List<Pt> points, int lo, int hi, List<Pt> output, int depth)
        {
            if (lo >= hi) return;
            static bool Before(Pt p, Pt q) => p.X < q.X || p.X == q.X && p.Y < q.Y;
            var a = points[lo];
            var b = points[hi];
            if (Before(b, a)) (a, b) = (b, a);
            var v = b - a;
            float length = v.X * v.X + v.Y * v.Y, max = .75f * .75f;
            int split = -1;
            for (int i = lo + 1; i < hi; ++i)
            {
                Pt p = points[i] - a;
                float t = length == 0 ? 0 : Math.Clamp((p.X * v.X + p.Y * v.Y) / length, 0, 1);
                float dx = p.X - t * v.X, dy = p.Y - t * v.Y, d = dx * dx + dy * dy;
                if (d > max || d == max && split >= 0 && Before(points[i], points[split])) { max = d; split = i; }
            }
            if (split < 0) output.Add(points[lo]);
            else if (depth >= 22)
                for (int i = lo; i < hi; ++i) output.Add(points[i]);
            else
            {
                Reduce(points, lo, split, output, depth + 1);
                Reduce(points, split, hi, output, depth + 1);
            }
        }
    }
}
