using ZHAtlas.Core;

namespace ZHAtlas.Generation;

/// <summary>Bounded working grid. Only its editable contours and paths enter a document.</summary>
internal sealed class Geography
{
    readonly int cols, rows;
    readonly float dx, dy;
    readonly int seed;
    readonly int[] cardinal;
    readonly int[] surrounding;
    readonly int[] distance;
    readonly bool[] land;
    readonly float[] elevation;
    readonly float[] rain;
    readonly float[] heat;
    readonly float[] fault;
    public int[] LandCells { get; }
    public int CellCount => land.Length;

    public Geography(Map map, int continents, int islands, int target, int temperature,
        int humidity, int relief, bool demo, int erosion)
    {
        seed = map.Seed;
        float scale = 300f / Math.Max(map.Width, map.Height);
        cols = Math.Max(48, (int)(map.Width * scale));
        rows = Math.Max(48, (int)(map.Height * scale));
        dx = (float)map.Width / cols;
        dy = (float)map.Height / rows;
        int count = cols * rows;
        cardinal = [1, cols, -1, -cols];
        surrounding = [1, cols, -1, -cols, cols + 1, cols - 1, 1 - cols, -cols - 1];
        land = new bool[count];
        elevation = new float[count];
        rain = new float[count];
        heat = new float[count];
        fault = new float[count];
        distance = new int[count];
        var random = new Random(seed);

        // Sample well separated nuclei. Counts guide the silhouette, contiguous land may merge.
        List<Pt> centers = demo ? [new(.29f, .48f), new(.68f, .33f), new(.64f, .75f)] : [];
        while (centers.Count < continents)
        {
            Pt Candidate() => new(.17f + random.NextSingle() * .66f, .17f + random.NextSingle() * .66f);
            var next = centers.Count == 0 ? Candidate() :
                Enumerable.Range(0, 32).Select(_ => Candidate()).MaxBy(p => centers.Min(c => c.Distance(p)));
            centers.Add(next);
        }

        for (int i = 0; i < count; ++i)
        {
            float u = (i % cols + .5f) / cols, v = (i / cols + .5f) / rows;
            float x = u * cols / 185f, y = v * rows / 185f;
            float ridge = Fractal(x * 6, y * 4, 1);
            float ruggedness = relief / 100f;
            fault[i] = 1f - MathF.Abs(ridge);
            rain[i] = humidity / 100f + .68f * Fractal(x * 4, y * 4, 2);
            heat[i] = temperature / 100f + (v - .48f) * .96f + .23f * Fractal(x * 7, y * 7, 3);

            var warped = new Pt(u + .14f * Fractal(x * 4, y * 4, 4), v + .16f * Fractal(x * 4, y * 4, 5));
            float d = float.MaxValue;
            foreach (var center in centers) d = Math.Min(d, center.Distance(warped));
            float edge = Math.Min(Math.Min(u, 1 - u), Math.Min(v, 1 - v));
            elevation[i] = -d + (.045f + .055f * ruggedness) * Fractal(x * 14, y * 14, 6)
                - Math.Max(0, .114f - edge) * 2.5f;
            if (demo)
            {
                // Leave a navigable rift, a cartouche in the north-west and a compass in the south-west.
                float rift = MathF.Abs(u - (.47f + MathF.Sin(v * 12) * .051f + .05f * ridge));
                elevation[i] -= Math.Max(0, .058f - rift) * 4.5f;
                if (u < .36f && v < .19f || u < .20f && v > .79f) elevation[i] -= .65f;
            }
        }
        if (erosion > 0 && !demo)
        {
            // The continental field uses normalized map coordinates. The smaller ridge
            // field has its own vertical range and feeds hills, rivers and rocky biomes.
            ThermalErosion.Apply(elevation, cols, rows, erosion, .55f / cols, .55f / rows);
            ThermalErosion.Apply(fault, cols, rows, erosion, .026f, .026f);
        }
        // Quantile sea level keeps coverage consistent across seeds before small islands and lakes.
        int quota = (int)(count * (target / 100f));
        foreach (int i in Enumerable.Range(0, count).Where(Interior).OrderByDescending(i => elevation[i]).Take(quota))
            land[i] = true;
        if (target > 0)
        {
            for (int n = 0; n < islands; ++n)
            {
                for (int attempt = 0; attempt < 120; ++attempt)
                {
                    int x = random.Next(9, cols - 9), y = random.Next(9, rows - 9);
                    int i = y * cols + x;
                    if (land[i] || demo && x < cols * .38f && (y < rows * .2f || y > rows * .78f)) continue;
                    if (cardinal.Any(step => land[i + step * 6])) continue;
                    Patch(i, 2 + random.NextSingle() * 4, true);
                    break;
                }
            }
        }
        MeasureInland();
        int deepest = Array.IndexOf(distance, distance.Max());
        if (distance[deepest] > 13)
        {
            Patch(deepest, Math.Min(6f, distance[deepest] / 5f), false);
            MeasureInland();
        }
        LandCells = Enumerable.Range(0, count).Where(i => land[i]).ToArray();
    }

    bool Interior(int i) => i % cols > 0 && i % cols < cols - 1 && i >= cols && i < land.Length - cols;
    public Pt Position(int i) => new((i % cols + .5f) * dx, (i / cols + .5f) * dy);
    public int Inland(int i) => distance[i];
    public float Moisture(int i) => rain[i];
    public float Temperature(int i) => heat[i];
    public float Height(int i) => distance[i] * .032f + fault[i] * .87f;

    float Fractal(float x, float y, int channel)
    {
        // Interpolate hashed lattice values, increasing frequency each octave.
        float Lattice(int a, int b)
        {
            uint h = unchecked((uint)seed ^ (uint)a * 0x9E3779B9u ^ (uint)b * 0x85EBCA6Bu ^ (uint)channel * 0xC2B2AE35u);
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return h * (2f / uint.MaxValue) - 1;
        }
        static float Ease(float t) => t * t * (3f - 2f * t);
        static float Mix(float a, float b, float t) => a + (b - a) * t;
        float sum = 0, amplitude = .55f;
        for (int k = 0; k < 5; ++k)
        {
            int a = (int)x, b = (int)y;
            float tx = Ease(x - a), ty = Ease(y - b);
            sum += amplitude * Mix(Mix(Lattice(a, b), Lattice(a + 1, b), tx),
                Mix(Lattice(a, b + 1), Lattice(a + 1, b + 1), tx), ty);
            amplitude *= .51f;
            x *= 2.08f;
            y *= 2.08f;
        }
        return sum;
    }

    void Patch(int center, float radius, bool value)
    {
        for (int y = -7; y <= 7; ++y)
            for (int x = -7; x <= 7; ++x)
            {
                int i = center + x + y * cols;
                float skew = MathF.Sin(center) * .68f;
                if (x * x + y * y * 1.55f + 2 * skew * x * y < radius * radius * (1 + 1.25f * Fractal((x + 7) * .29f, (y + 7) * .29f, center)))
                    land[i] = value;
            }
    }

    void MeasureInland()
    {
        Array.Clear(distance);
        Queue<int> queue = new();
        for (int i = 0; i < land.Length; ++i)
        {
            if (!land[i] || cardinal.All(d => land[i + d])) continue;
            distance[i] = 1;
            queue.Enqueue(i);
        }
        while (queue.TryDequeue(out int i))
            foreach (int d in cardinal)
            {
                int j = i + d;
                if (!land[j] || distance[j] != 0) continue;
                distance[j] = distance[i] + 1;
                queue.Enqueue(j);
            }
    }

    /// <summary>Trace directed boundary edges. The filled cell stays to the right, including at diagonal contacts.</summary>
    public IEnumerable<(Pt[] Points, bool Hole)> Contours(Func<int, bool>? filter = null, int? minArea = null)
    {
        bool[] mask = land;
        if (filter != null)
        {
            mask = new bool[land.Length];
            foreach (int i in LandCells) mask[i] = filter(i);
        }
        var edges = new byte[mask.Length];
        foreach (int i in LandCells)
        {
            if (!mask[i]) continue;
            if (!mask[i - cols]) edges[i] |= 1;
            if (!mask[i + 1]) edges[i + 1] |= 2;
            if (!mask[i + cols]) edges[i + cols + 1] |= 4;
            if (!mask[i - 1]) edges[i + cols] |= 8;
        }
        List<(Pt[] Points, int Area)> loops = [];
        for (int start = 0; start < edges.Length; ++start)
            while (edges[start] != 0)
            {
                List<Pt> loop = [];
                int p = start, dir = 0, area = 0;
                do
                {
                    // Right, straight, left, back. Consume every edge exactly once.
                    dir = (dir + 1) & 3;
                    if (edges[p] == 0) throw new InvalidOperationException("Broken coastline");
                    while ((edges[p] & (1 << dir)) == 0) dir = (dir + 3) & 3;
                    edges[p] &= (byte)~(1 << dir);
                    int next = p + cardinal[dir];
                    int x = p % cols, y = p / cols;
                    area += x * (next / cols - y);
                    loop.Add(new((x + next % cols) * .5f * dx, (y + next / cols) * .5f * dy));
                    p = next;
                } while (p != start);
                if (Math.Abs(area) < (minArea ?? (filter == null ? 3 : 12))) continue;
                Pt[] points = new Pt[loop.Count];
                for (int j = 0; j < loop.Count; ++j)
                {
                    Pt a = loop[(j + loop.Count - 1) % loop.Count], b = loop[j], c = loop[(j + 1) % loop.Count];
                    points[j] = new((a.X + 2 * b.X + c.X) / 4, (a.Y + 2 * b.Y + c.Y) / 4);
                }
                loops.Add((points, area));
            }
        foreach (var loop in loops.OrderByDescending(x => Math.Abs(x.Area)))
            yield return (loop.Points, loop.Area < 0);
    }

    public Pt[] River(int source)
    {
        List<int> cells = [];
        int i = source;
        // Strict descent to the coast (or a lake) guarantees termination.
        while (distance[i] > 0)
        {
            cells.Add(i);
            i = surrounding.Select(d => d + i).Where(j => distance[j] < distance[i])
                .MinBy(j => elevation[j] + .08f * fault[j]);
        }
        cells.Add(i);
        return Meander(cells, true);
    }

    /// <summary>Shortest road to an earlier settlement on the same connected land mass.</summary>
    public Pt[] Road(int from, HashSet<int> network)
    {
        if (network.Count == 0) return [];
        var cost = new float[land.Length];
        Array.Fill(cost, float.PositiveInfinity);
        cost[from] = 0;
        int[] previous = new int[land.Length];
        previous[from] = from;
        var queue = new PriorityQueue<int, float>();
        queue.Enqueue(from, 0);
        while (queue.TryDequeue(out int i, out float priority))
        {
            if (priority > cost[i]) continue;
            if (network.Contains(i))
            {
                List<int> path = [i];
                while (i != from) path.Add(i = previous[i]);
                return Meander(path, false);
            }
            foreach (int step in surrounding)
            {
                int j = i + step;
                if (!land[j]) continue;
                // Favour valleys, avoid the intertidal zone and forbid cutting across a water corner.
                if (i % cols != j % cols && i / cols != j / cols &&
                    (!land[i / cols * cols + j % cols] || !land[j / cols * cols + i % cols])) continue;
                float weight = .8f + .34f * Height(j) + (distance[j] < 3 ? 2.8f : 0);
                float candidate = cost[i] + weight * Position(i).Distance(Position(j));
                if (candidate >= cost[j]) continue;
                previous[j] = i;
                cost[j] = candidate;
                queue.Enqueue(j, candidate);
            }
        }
        return [];
    }

    // Smooth the lattice path and add coherent perpendicular displacement away from the shore.
    Pt[] Meander(List<int> path, bool river)
    {
        int stride = river ? 2 : 3;
        float step = Math.Min(dx, dy);
        List<Pt> points = [Position(path[0])];
        for (int i = stride; i < path.Count - 1; i += stride)
        {
            Pt a = Position(path[Math.Max(0, i - stride)]);
            Pt b = Position(path[i]);
            Pt c = Position(path[Math.Min(path.Count - 1, i + stride)]);
            Pt mean = new((a.X + 2 * b.X + c.X) / 4, (a.Y + 2 * b.Y + c.Y) / 4);
            Pt tangent = c - a;
            float limit = Math.Min(distance[path[i]] * .65f, river ? 4.5f : 3.2f);
            float noise = Fractal(i * (river ? .31f : .17f), 2.49f, path[0]);
            float amount = step * limit * noise / Math.Max(a.Distance(c), step);
            Pt p = mean + new Pt(-tangent.Y * amount, tangent.X * amount);
            int x = (int)(p.X / dx), y = (int)(p.Y / dy);
            points.Add(x >= 0 && x < cols && y >= 0 && y < rows && land[y * cols + x] ? p : b);
        }
        points.Add(Position(path[^1]));
        return points.ToArray();
    }

    // Multi-source travel times favor valleys over mountain crossings. The higher sea
    // cost allows remote islands to acquire an owner without jumping across peninsulas.
    public int[] DivideKingdoms(List<int> capitals)
    {
        var owners = new int[land.Length];
        var costs = new double[land.Length];
        Array.Fill(costs, double.PositiveInfinity);
        var next = new PriorityQueue<int, (double Cost, int Index)>();
        foreach (int seat in capitals)
        {
            owners[seat] = seat;
            costs[seat] = 0;
            next.Enqueue(seat, (0, seat));
        }
        while (next.TryDequeue(out int i, out var previous))
        {
            if (previous.Cost > costs[i]) continue;
            foreach (int d in surrounding)
            {
                int j = i + d;
                if (!Interior(j)) continue;
                double cost = !land[i] || !land[j] ? 3.6 :
                    1 + Math.Abs(Height(i) - Height(j)) * 5 + Math.Max(0, Height(j) - 1) * 1.5;
                double total = previous.Cost + Position(i).Distance(Position(j)) * cost;
                if (costs[j] <= total) continue;
                costs[j] = total;
                owners[j] = owners[i];
                next.Enqueue(j, (total, j));
            }
        }
        return owners;
    }

    public IEnumerable<Pt[]> Borders(List<int> capitals, int[]? division = null)
    {
        if (capitals.Count < 2) yield break;
        int[] territory = division ?? new int[land.Length];
        if (division == null)
            foreach (int i in LandCells)
            {
                Pt p = Position(i) + new Pt((rain[i] - .5f) * dx * 10, fault[i] * dy * 8);
                territory[i] = capitals.MinBy(c => p.Distance(Position(c)));
            }
        // Chain each shared edge once. Split at coastlines and junctions.
        Dictionary<int, List<int>> graph = [];
        void Link(int a, int b)
        {
            if (!graph.TryGetValue(a, out var list)) graph[a] = list = [];
            list.Add(b);
        }
        int[] forward = [1, cols];
        foreach (int i in LandCells)
            foreach (int offset in forward)
            {
                if (!land[i + offset] || territory[i] == territory[i + offset]) continue;
                int a = i + offset, b = i + 1 + cols;
                Link(a, b);
                Link(b, a);
            }
        foreach (int start in graph.Keys.OrderBy(k => graph[k].Count == 2))
            while (graph[start].Count > 0)
            {
                int p = start;
                List<Pt> chain = [new(p % cols * dx, p / cols * dy)];
                int length = 0;
                do
                {
                    int next = graph[p][0];
                    graph[p].Remove(next);
                    graph[next].Remove(p);
                    p = next;
                    if (++length % 3 == 0 || graph[p].Count == 0)
                        chain.Add(new(p % cols * dx, p / cols * dy));
                } while (graph[p].Count == 1);
                if (length >= 5) yield return chain.ToArray();
            }
    }
}
