using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

// The later of the two visible objects paints the crossing. The bridge therefore stays
// above the water even if the river was drawn last, but beneath later scenery and labels.
internal sealed class CrossingIndex
{
    readonly record struct Entry(Item Item, int Order, SKRect Bounds, Layer Layer,
        CrossingMask.LayerStrokes Strokes, int EraserCount);
    readonly record struct Crossing(Item Road, BridgePath Path, Bridges.Span Span, CrossingMask? Coverage);
    readonly Dictionary<Item, List<Crossing>> crossings = new(ReferenceEqualityComparer.Instance);

    // Bounding volume hierarchy over whole paths. The bridge renderer has a second,
    // finer index for the segments of each candidate. No quadratic crossing table.
    sealed class Tree
    {
        readonly Entry[] data;
        readonly SKRect[] boxes;
        static readonly IComparer<Entry> Horizontal = Comparer<Entry>.Create((a,b) => a.Bounds.MidX.CompareTo(b.Bounds.MidX));
        static readonly IComparer<Entry> Vertical = Comparer<Entry>.Create((a,b) => a.Bounds.MidY.CompareTo(b.Bounds.MidY));
        public Tree(Entry[] entries)
        {
            data = entries;
            boxes = new SKRect[entries.Length * 2 + 2];
            Build(1, 0, entries.Length);
        }
        void Build(int node, int first, int count)
        {
            var rect = data[first].Bounds;
            for (int i = first + 1; i < first + count; i++) rect = SKRect.Union(rect, data[i].Bounds);
            boxes[node] = rect;
            if (count <= 8) return;
            Array.Sort(data, first, count, rect.Width >= rect.Height ? Horizontal : Vertical);
            int left = count / 2;
            Build(node * 2, first, left);
            Build(node * 2 + 1, first + left, count - left);
        }
        public void Visit(Entry target, Action<Entry> match)
        {
            void Search(int node, int first, int count)
            {
                if (!boxes[node].IntersectsWith(target.Bounds)) return;
                if (count <= 8)
                {
                    for (int i = first; i < first + count; i++)
                        if (data[i].Bounds.IntersectsWith(target.Bounds))
                            match(data[i]);
                    return;
                }
                int left = count / 2;
                Search(node * 2, first, left);
                Search(node * 2 + 1, first + left, count - left);
            }
            Search(1, 0, data.Length);
        }
    }

    CrossingIndex(Map map, bool player, SKShader ground)
    {
        List<Entry> land = [], water = [];
        int order = 0;
        foreach (var layer in map.Layers)
        {
            if (!layer.Visible || layer.Opacity <= 0 || layer.Clip == Clip.Water || player && layer.Secret) continue;
            var strokes = new CrossingMask.LayerStrokes(layer, player);
            var visible = layer.Items.Where(i => i.Opacity > 0 && (!player || !i.Secret) &&
                (i.Kind == Kind.Erase && i.Points.Length > 0 ||
                (i.HasBridges || i.Kind == Kind.River) && !i.Dashed && i.Clip != Clip.Water && i.Points.Length >= 2));
            if (layer.SortY) visible = visible.OrderBy(i => i.Points[0].Y);
            foreach (var item in visible)
            {
                if (item.Kind == Kind.Erase) { strokes.Erasers.Add(item); continue; }
                using var curve = Geometry.Curve(item.Points, false, item.Smooth, item.HandlesIn, item.HandlesOut);
                var bounds = curve.Bounds;
                var pad = 2.2f * Math.Max(.5f, item.Size) + 2;
                bounds.Inflate(pad, pad);
                var entry = new Entry(item, order++, bounds, layer, strokes, strokes.Erasers.Count);
                (item.Kind == Kind.Road ? land : water).Add(entry);
            }
        }
        var rivers = new Tree([.. water]);
        List<Entry> matches = [];
        foreach (var road in land)
        {
            matches.Clear();
            rivers.Visit(road, matches.Add);
            if (matches.Count == 0) continue;
            matches.Sort(static (a,b) => a.Order.CompareTo(b.Order));
            CrossingMask?[]? masks = null;
            CrossingMask?[]? owners = null;
            for (int n = 0; n < matches.Count; ++n)
            {
                var waterway = matches[n];
                var (first, owner) = waterway.Order < road.Order ? (waterway, road) : (road, waterway);
                var mask = CrossingMask.Between(first.Strokes, first.EraserCount,
                    ReferenceEquals(first.Layer, owner.Layer) ? owner.EraserCount : null);
                if (mask != null) (masks ??= new CrossingMask?[matches.Count])[n] = mask;
                // A hidden later branch must not extend a visible confluence
                // either. Its own effects already paint over the deck, so use
                // them only for the junction probe, never multiply them again.
                var post = CrossingMask.Between(owner.Strokes, owner.EraserCount, null);
                if (post != null) (owners ??= new CrossingMask?[matches.Count])[n] = post;
            }
            // Plan every crossing of this road together, including branches of a
            // confluence painted later. Keep one span at the last participating stroke.
            var spans = Bridges.Plan(road.Item, matches.Select(m => m.Item).ToArray(), out var path,
                masks == null && owners == null ? null : (n, center) =>
                    masks?[n]?.Visible(center, ground) != false && owners?[n]?.Visible(center, ground) != false);
            if (spans == null) continue;
            foreach (var span in spans)
            {
                var river = matches[span.LastRiver];
                var (earlier, later) = river.Order < road.Order ? (river, road) : (road, river);
                var draw = span;
                if (!ReferenceEquals(earlier.Layer, later.Layer))
                    draw = span with
                    {
                        Opacity = span.Opacity * earlier.Layer.Opacity,
                        Mask = earlier.Layer.Clip == Clip.Land ? Clip.Land : span.Mask
                    };
                if (!crossings.TryGetValue(later.Item, out var list)) crossings.Add(later.Item, list = []);
                list.Add(new(road.Item, path!, draw, masks?[span.LastRiver]));
            }
        }
    }

    public static CrossingIndex? Create(Map map, bool player, SKShader ground)
    {
        bool land = false, water = false;
        foreach (var layer in map.Layers)
        {
            if (!layer.Visible || layer.Opacity <= 0 || layer.Clip == Clip.Water || player && layer.Secret) continue;
            foreach (var item in layer.Items)
            {
                if (item.Dashed || item.Clip == Clip.Water || item.Points.Length < 2 || item.Opacity <= 0 ||
                    player && item.Secret) continue;
                land |= item.HasBridges;
                water |= item.Kind == Kind.River;
                if (land && water) return new CrossingIndex(map, player, ground);
            }
        }
        return null;
    }

    public SKRect? Coverage(Item owner)
    {
        if (!crossings.TryGetValue(owner, out var list)) return null;
        SKRect bounds = SKRect.Empty;
        foreach (var c in list)
        {
            // The maximum displacement from the centre along a curve cannot
            // exceed half its arc length. Allow the largest possible deck width.
            var middle = c.Path.Position((c.Span.From + c.Span.To) * .5f);
            float radius = (c.Span.To - c.Span.From) * .5f + c.Road.Size * 1.8f + 3;
            SKRect area = new(middle.X - radius, middle.Y - radius, middle.X + radius, middle.Y + radius);
            bounds = bounds.IsEmpty ? area : SKRect.Union(bounds, area);
        }
        return bounds;
    }

    public bool Unchanged(Item owner, CrossingIndex? previous) =>
        previous != null && previous.crossings.TryGetValue(owner, out var old) &&
        crossings.TryGetValue(owner, out var current) && old.SequenceEqual(current);

    public void Draw(SKCanvas canvas, Item item, SKShader ground)
    {
        if (!crossings.TryGetValue(item, out var list)) return;
        foreach (var c in list) Bridges.Paint(canvas, c.Road, c.Path, c.Span, ground, c.Coverage);
    }
}
