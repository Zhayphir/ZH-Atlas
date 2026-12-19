using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZHAtlas.Core;

namespace ZHAtlas.Editor;

public sealed partial class Session : ObservableObject
{
    [ObservableProperty] private Map document = new();
    [ObservableProperty] private int current;
    [ObservableProperty] private bool dirty;
    [ObservableProperty] private string? path;
    public Layer Layer => Document.Layers[Current];
    public HashSet<Guid> Selected { get; } = [];
    public IEnumerable<Item> Selection => Layer.Items.Where(i => Selected.Contains(i.Id));
    public bool Writable => !Layer.Locked && Layer.Visible;
    public int BudgetMiB { get; set; } = 96;
    public event Action? Changed;
    readonly LinkedList<(Map map, int layer, long cost)> undo = [], redo = [];
    Item[] clipboard = [];
    long usage;
    public int UndoCount => undo.Count;
    public int RedoCount => redo.Count;
    public void Open(Map m, string? file = null)
    {
        Document = m; Current = m.Layers.Count - 1; Path = file;
        undo.Clear(); redo.Clear(); usage = 0; Selected.Clear(); clipboard = []; Dirty = false;
        Changed?.Invoke();
    }
    static long Cost(Map map)
    {
        // Estimate the saved document in one pass, without creating per-item iterators.
        long bytes = (map.Brushes.Count + map.Biomes.Count + map.Layers.Count) * 512L + map.Campaign.Cost;
        foreach (var note in map.World) bytes += 200L + note.Notes.Length * 2L;
        foreach (var layer in map.Layers)
        {
            foreach (var mark in layer.Ground)
                bytes += 288L + mark.Points.Length * 8L + (mark.Pressure?.Length ?? 0) * 4L;
        }
        foreach (var layer in map.Layers)
        foreach (var item in layer.Items)
        {
            bytes += 240L + item.Points.Length * 8L + item.Text.Length * 2L +
                (item.Pressure?.Length ?? 0) * 4L + (item.HandlesIn?.Length ?? 0) * 16L +
                (item.BorderIds?.Length ?? 0) * 16L;
            if (item.SplitOutlines != null)
                foreach (var parent in item.SplitOutlines) bytes += 32L + parent.Length * 8L;
        }
        return bytes;
    }
    public void Begin()
    {
        long cost = Cost(Document);
        usage += cost;
        undo.AddLast((Document.Copy(), Current, cost));
        redo.Clear();
        while (usage > BudgetMiB * 1048576L && undo.Count > 1)
        {
            usage -= undo.First!.Value.cost;
            undo.RemoveFirst();
        }
    }
    public void Commit()
    {
        Dirty = true;
        Changed?.Invoke();
    }
    public void Edit(Action change)
    {
        Begin();
        try { change(); }
        catch
        {
            var last = undo.Last!.Value; Document = last.map; Current = last.layer;
            usage -= last.cost; undo.RemoveLast();
            throw;
        }
        Commit();
    }
    void Travel(bool back)
    {
        var src = back ? undo : redo;
        var dst = back ? redo : undo;
        if (src.Last is not { } last) return;
        long cost = Cost(Document);
        dst.AddLast((Document, Current, cost));
        usage += back ? -last.Value.cost : cost;
        Document = last.Value.map; Current = last.Value.layer;
        Selected.Clear(); src.RemoveLast(); Commit();
    }
    [RelayCommand] public void Undo() => Travel(true);
    [RelayCommand] public void Redo() => Travel(false);
    public static bool IsCanvasObject(Item item) =>
        item.Kind is not (Kind.Paint or Kind.Erase or Kind.Biome or Kind.MaskHide or Kind.MaskReveal);

    // Legacy strokes can still be managed explicitly in the object browser. A canvas
    // gesture must not pull a legacy brush or mask in through a mixed group.
    public void SelectObjects(IEnumerable<Item> items, bool add = false) => SelectCore(items, add, true);
    public void Select(IEnumerable<Item> items, bool add = false) => SelectCore(items, add, false);
    void SelectCore(IEnumerable<Item> items, bool add, bool canvas)
    {
        if (!add) Selected.Clear();
        HashSet<Guid> groups = [];
        foreach (var i in items)
        {
            if (canvas && !IsCanvasObject(i)) continue;
            Selected.Add(i.Id);
            if (i.Group is Guid group) groups.Add(group);
        }
        if (groups.Count > 0) foreach (var item in Layer.Items)
            if (item.Group is Guid id && groups.Contains(id) && (!canvas || IsCanvasObject(item))) Selected.Add(item.Id);
    }
    public void Replace(Func<Item, Item> action)
    {
        if (!Writable) return;
        for (int j = 0; j < Layer.Items.Count; j++)
        {
            var i = Layer.Items[j];
            if (!i.Locked && Selected.Contains(i.Id)) Layer.Items[j] = action(i);
        }
    }
    // The editor owns the terrain mask. Validate candidate geometry as a batch before
    // calling Edit, so rejected moves never discard redo or leave half a group moved.
    public Func<Item, bool>? PlacementAllowed { get; set; }

    public readonly record struct Replacement(Layer Layer, int Slot, Item Value)
    {
        public Item Original => Layer.Items[Slot];
        public bool GeometryChanged => Original.Points != Value.Points || Original.HandlesIn != Value.HandlesIn ||
            Original.HandlesOut != Value.HandlesOut || Original.Smooth != Value.Smooth;
    }
    public Func<List<Replacement>, bool>? AdaptTopology { get; set; }

    bool ApplyChanges(List<Replacement> changes)
    {
        if (changes.Count == 0) return false;
        for (int j = 0; j < changes.Count; j++)
        {
            var rail = changes[j].Value;
            if (rail.IslandRail && (rail.Dashed || rail.Style != PathStyle.Railway || rail.Clip != Clip.Land))
                changes[j] = changes[j] with { Value = rail with { IslandRail = false } };
        }
        if (AdaptTopology != null && changes.Any(c => c.Value.Kind is Kind.Region or Kind.Border or Kind.River && c.GeometryChanged)
            && !AdaptTopology(changes)) return false;
        foreach (var c in changes)
        {
            if (c.Original.Id != c.Value.Id || c.Layer.Locked || c.Original.Locked && !ReferenceEquals(c.Value, c.Original))
                return false;
            // A computed ring follows the water-side edges of coastal mask cells.
            if (c.Value is { Kind: Kind.Region, BorderIds: not null } && AdaptTopology != null) continue;
            if (!Allowed(c.Value, c.Original)) return false;
        }
        Edit(() => { foreach (var c in changes) c.Layer.Items[c.Slot] = c.Value; });
        return true;
    }
    bool Allowed(Item next, Item? previous = null)
    {
        if (PlacementAllowed == null || next.Clip != Clip.Land ||
            next.Kind is not (Kind.Region or Kind.River or Kind.Road or Kind.Border)) return true;
        if (previous != null && previous.Clip == next.Clip && previous.IslandRail == next.IslandRail && previous.Smooth == next.Smooth &&
            previous.Points == next.Points && previous.HandlesIn == next.HandlesIn &&
            previous.HandlesOut == next.HandlesOut) return true;
        return PlacementAllowed(next);
    }
    public void Transform(Func<Item, Item> change)
    {
        if (!Writable || Selected.Count == 0) return;
        List<Replacement> next = new(Selected.Count);
        var items = Layer.Items;
        for (int n = 0; n < items.Count; n++)
        {
            var old = items[n];
            if (old.Locked || !Selected.Contains(old.Id)) continue;
            next.Add(new(Layer, n, change(old)));
        }
        ApplyChanges(next);
    }
    static Pt[] Translate(Pt[] source, Pt d)
    {
        var target = new Pt[source.Length];
        for (int i = 0; i < source.Length; i++) target[i] = source[i] + d;
        return target;
    }
    public static Item Shift(Item i, Pt d) => i with
    {
        Points = Translate(i.Points, d),
        HandlesIn = i.HandlesIn == null ? null : Translate(i.HandlesIn, d),
        HandlesOut = i.HandlesOut == null ? null : Translate(i.HandlesOut, d)
    };
    public sealed class MoveBatch
    {
        readonly Session session;
        readonly Layer layer;
        readonly int[] indices;
        public Item[] Items { get; }
        internal MoveBatch(Session session)
        {
            this.session = session;
            layer = session.Layer;
            List<int> slots = new(session.Selected.Count);
            for (int i = 0; i < layer.Items.Count; i++)
                if (session.Selected.Contains(layer.Items[i].Id)) slots.Add(i);
            indices = slots.ToArray();
            Items = indices.Select(i => layer.Items[i]).ToArray();
        }
        public bool Apply(Pt delta)
        {
            if (!ReferenceEquals(layer, session.Layer) || !session.Writable || session.Selected.Count != indices.Length ||
                !Items.Any(i => !i.Locked) || delta == default) return false;
            for (int i = 0; i < indices.Length; i++)
                if (indices[i] >= layer.Items.Count || !ReferenceEquals(layer.Items[indices[i]], Items[i]) ||
                   !session.Selected.Contains(Items[i].Id)) return false;
            List<Replacement> shifted = new(Items.Length);
            for (int i = 0; i < Items.Length; i++)
                if (!Items[i].Locked)
                    shifted.Add(new(layer, indices[i], Shift(Items[i], delta)));
            if (!session.ApplyChanges(shifted)) return false;
            for (int i = 0; i < Items.Length; i++) Items[i] = layer.Items[indices[i]];
            return true;
        }
    }
    public MoveBatch PrepareMove() => new(this);
    public void Arrange(float scale, float angle, bool x = false, bool y = false)
    {
        if (Selected.Count == 0) return;
        var b = Bounds(Selection);
        var c = new Pt((b.min.X + b.max.X) / 2, (b.min.Y + b.max.Y) / 2);
        float sin = MathF.Sin(angle * MathF.PI / 180), cos = MathF.Cos(angle * MathF.PI / 180);
        Pt Change(Pt p)
        {
            var q = p - c;
            float dx = q.X * scale * (x ? -1 : 1), dy = q.Y * scale * (y ? -1 : 1);
            return c + new Pt(dx * cos - dy * sin, dy * cos + dx * sin);
        }
        Transform(i => i with
        {
            Points = i.Points.Select(Change).ToArray(),
            HandlesIn = i.HandlesIn?.Select(Change).ToArray(),
            HandlesOut = i.HandlesOut?.Select(Change).ToArray(),
            Angle = i.Kind == Kind.Text && i.Points.Length > 1 ? i.Angle : (i.Angle + angle) % 360,
            FlipX = i.FlipX ^ (x && !(i.Kind == Kind.Text && i.Points.Length > 1)),
            FlipY = i.FlipY ^ (y && !(i.Kind == Kind.Text && i.Points.Length > 1)),
            Size = i.Size == 0 ? 0 : Math.Clamp(i.Size * scale, i.Kind == Kind.Biome ? 1 : .1f, 32768)
        });
    }
    public void Align(bool horizontal, bool distribute)
    {
        var order = Selection.OrderBy(i => horizontal ? i.Points[0].X : i.Points[0].Y).ToList();
        if (order.Count < 2) return;
        var from = order[0].Points[0]; var to = order[^1].Points[0];
        var ranks = order.Select((item, rank) => (item.Id, rank)).ToDictionary(it => it.Id, it => it.rank);
        Transform(i =>
        {
            var t = distribute ? (float)ranks[i.Id] / (order.Count - 1) : .5f;
            var p = i.Points[0];
            return Shift(i, horizontal ? new Pt(from.X + t * (to.X - from.X) - p.X, 0) : new Pt(0, from.Y + t * (to.Y - from.Y) - p.Y));
        });
    }
    public void Group(bool on)
    {
        Guid? id = on ? Guid.NewGuid() : null;
        Transform(i => i with { Group = id });
    }
    public Item Independent(Item source) =>
        WorldAtlas.Restricted(Document, source) || Layer.Secret ? source with { Secret = true, BorderIds = null, SplitOutlines = null, Detached = source.Kind == Kind.Region } :
            source.BorderIds == null ? source : source with { BorderIds = null, SplitOutlines = null, Detached = source.Kind == Kind.Region };
    public void Copy() => clipboard = Selection.Select(Independent).ToArray();
    public void Paste()
    {
        if (!Writable || clipboard.Length == 0 || clipboard.Any(i => i.Kind == Kind.Biome
            ? !Document.Biomes.Any(b => b.Id == i.Asset) : i.Asset.StartsWith("u-") && !Document.Assets.ContainsKey(i.Asset))) return;
        var groups = clipboard.Where(i => i.Group != null).Select(i => i.Group!.Value).Distinct().ToDictionary(g => g, _ => Guid.NewGuid());
        var copies = clipboard.Select(i => Shift(WorldAtlas.Restricted(Document, i) ? i with { Secret = true } : i, new(20, 20)) with
        {
            Id = Guid.NewGuid(), Group = i.Group is Guid g ? groups[g] : null,
            // Copies are new placements even when the source predates land constraints.
            Clip = PlacementAllowed != null && i.Kind is Kind.Road or Kind.River or Kind.Region or Kind.Border
                ? Clip.Land : i.Clip
        }).ToList();
        if (copies.Any(i => !Allowed(i))) return;
        Edit(() => { Layer.Items.AddRange(copies); Select(copies); });
    }
    // Freeze the current geometry and disclosure decision before removing a parent.
    public void DetachAffectedRegions(IEnumerable<Item> removed)
    {
        var borders = removed.Where(i => i.Kind == Kind.Border).Select(i => i.Id).ToHashSet();
        if (borders.Count == 0) return;
        foreach (var layer in Document.Layers)
            for (int j = 0; j < layer.Items.Count; j++)
            {
                var region = layer.Items[j];
                if (region.BorderIds?.Any(borders.Contains) == true)
                    layer.Items[j] = region with { Secret = WorldAtlas.Restricted(Document, region), BorderIds = null, SplitOutlines = null, Detached = true };
            }
    }
    public void Delete()
    {
        if (Writable && Selection.Any(i => !i.Locked))
            Edit(() =>
            {
                DetachAffectedRegions(Selection.Where(i => !i.Locked));
                Layer.Items.RemoveAll(i => !i.Locked && Selected.Contains(i.Id));
                Selected.Clear();
            });
    }
    public static (Pt min, Pt max) Bounds(IEnumerable<Item> items)
    {
        float l = float.MaxValue, t = l, r = float.MinValue, b = r;
        foreach (var i in items)
        {
            float x = i.Kind == Kind.Text ? i.Size * Math.Max(.5f, i.Text.Length * .34f) : i.Size / 2;
            float y = i.Kind == Kind.Text ? i.Size * .65f : i.Size / 2;
            IEnumerable<Pt> controls = i.HandlesIn == null ? i.Points : i.Points.Concat(i.HandlesIn).Concat(i.HandlesOut!);
            foreach (var p in controls)
            {
                l = Math.Min(l, p.X - x); r = Math.Max(r, p.X + x); t = Math.Min(t, p.Y - y); b = Math.Max(b, p.Y + y);
            }
        }
        return (new(l, t), new(r, b));
    }
    public static bool Hit(Item item, Pt p, float margin)
    {
        if (item.Kind is Kind.Text or Kind.Stamp)
        {
            var q = p - item.Points[0];
            var a = item.Angle * MathF.PI / 180;
            return Math.Abs(q.X * Math.Cos(a) + q.Y * Math.Sin(a)) <= (item.Kind == Kind.Text ? item.Text.Length * .34f : .5f) * item.Size + margin &&
                Math.Abs(q.Y * Math.Cos(a) - q.X * Math.Sin(a)) <= .6f * item.Size + margin;
        }
        if (item.Points.Length == 1) return p.Distance(item.Points[0]) <= item.Size * (item.Pressure?[0] ?? 1) / 2 + margin;
        if (item.Kind is Kind.Road or Kind.River or Kind.Region or Kind.Line or Kind.Border)
            return Curves.Nearest(item, p).distance <= item.Size / 2 + margin;
        for (int k = 1; k < item.Points.Length; k++)
        {
            var start = item.Points[k - 1]; var d = item.Points[k] - start; var v = p - start;
            var s = Math.Clamp((d.X * v.X + d.Y * v.Y) / Math.Max(.001f, d.X * d.X + d.Y * d.Y), 0, 1);
            float pressure = item.Pressure is { } profile ? profile[k - 1] + (profile[k] - profile[k - 1]) * s : 1;
            if (p.Distance(start + new Pt(d.X * s, d.Y * s)) <= item.Size * pressure / 2 + margin) return true;
        }
        return false;
    }
    public static Pt Snap(Pt p, GridKind kind, float size)
    {
        if (kind is GridKind.None or GridKind.Square) return new(MathF.Round(p.X / size) * size, MathF.Round(p.Y / size) * size);
        bool transpose = kind == GridKind.HexFlat;
        var q = transpose ? new Pt(p.Y, p.X) : p;
        float step = kind == GridKind.Isometric ? size / 4 : size * MathF.Sqrt(3) / 2;
        int first = (int)MathF.Round(q.Y / step) - 1;
        Pt best = default; float dist = float.MaxValue;
        for (int row = first; row <= first + 2; row++)
        {
            float offset = (row & 1) * .5f;
            Pt candidate = new(size * (MathF.Round(q.X / size - offset) + offset), step * row);
            if (q.Distance(candidate) < dist) { dist = q.Distance(candidate); best = candidate; }
        }
        return transpose ? new(best.Y, best.X) : best;
    }
}
