using ZHAtlas.Core;

namespace ZHAtlas.Editor;

/// <summary>
/// A gesture-local spatial hash. Each stamp occupies one cell at a scale selected by its
/// effective diameter, so a large imported image does not enlarge every other search.
/// Rebuild when changing the spacing, the active layer or a previously indexed position.
/// </summary>
public sealed class StampIndex
{
    private readonly record struct Entry(Pt Center, float Width, int Next);

    private sealed class Grid(int side)
    {
        public int Side { get; } = side;
        public float MaxWidth;
        public readonly Dictionary<(int X, int Y), int> Heads = [];
    }

    private readonly float _spacing;
    private readonly Dictionary<int, Grid> _levels = [];
    private readonly List<Entry> _entries = [];

    public StampIndex(IEnumerable<Item> items, float spacing)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (!float.IsFinite(spacing) || spacing < 0) throw new ArgumentOutOfRangeException(nameof(spacing));
        _spacing = spacing;
        if (spacing == 0) return;
        foreach (var item in items) Add(item);
    }

    private static int Cell(float coordinate, int side) =>
        (int)Math.Clamp(MathF.Floor(coordinate / side), -1_073_741_824f, 1_073_741_824f);

    public void Add(Item item)
    {
        if (_spacing == 0 || item.Kind != Kind.Stamp || item.Points.Length == 0) return;
        int side = 16;
        while (side < 65536 && item.Size * _spacing > side) side <<= 1;
        if (!_levels.TryGetValue(side, out var grid)) _levels.Add(side, grid = new Grid(side));
        var p = item.Points[0];
        var key = (Cell(p.X, side), Cell(p.Y, side));
        int previous = grid.Heads.GetValueOrDefault(key, -1);
        grid.Heads[key] = _entries.Count;
        grid.MaxWidth = Math.Max(grid.MaxWidth, item.Size);
        _entries.Add(new(p, item.Size, previous));
    }

    /// <summary>Touching at the exact spacing threshold is allowed.</summary>
    public bool Overlaps(Pt p, float width)
    {
        foreach (var level in _levels.Values)
        {
            // Outward rounding protects cell boundaries. Keep the old floating point expression
            // for the final distance test so that exactly tangent stamps still fit.
            float reach = MathF.BitIncrement((width + level.MaxWidth) * .5f * _spacing);
            int left = Cell(MathF.BitDecrement(p.X - reach), level.Side);
            int right = Cell(MathF.BitIncrement(p.X + reach), level.Side);
            int top = Cell(MathF.BitDecrement(p.Y - reach), level.Side);
            int bottom = Cell(MathF.BitIncrement(p.Y + reach), level.Side);
            if ((right - (long)left + 1) * (bottom - (long)top + 1) > level.Heads.Count)
            {
                // A very large brush over a sparse map should not enumerate millions of empty cells.
                foreach (var (key, head) in level.Heads)
                    if (key.X >= left && key.X <= right && key.Y >= top && key.Y <= bottom &&
                        Hits(head, p, width)) return true;
                continue;
            }
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                    if (level.Heads.TryGetValue((x, y), out int head) && Hits(head, p, width)) return true;
        }
        return false;
    }

    private bool Hits(int index, Pt p, float width)
    {
        while (index >= 0)
        {
            var item = _entries[index];
            if (item.Center.Distance(p) < (width + item.Width) * .5f * _spacing) return true;
            index = item.Next;
        }
        return false;
    }
}
