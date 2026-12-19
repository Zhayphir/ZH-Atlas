using Change = ZHAtlas.Editor.Session.Replacement;
using Ground = ZHAtlas.Core.Clip;

namespace ZHAtlas.App;

sealed partial class Studio
{
    bool PrivateTerrain() => Map.Layers.Any(l => l.Visible && l.Opacity > 0 &&
        l.Items.Any(i => i.Kind is Kind.Land or Kind.Water && i.Opacity > 0 &&
            (l.Secret || WorldAtlas.Restricted(Map, i))));

    static Guid[] BorderParents(Item closing, IEnumerable<Item> existing, Pt[] ring, int width, int height)
    {
        Guid[] links = [closing.Id, .. existing.Where(b => b.Id != closing.Id &&
            RegionLinks.Touches(b, ring, width, height)).Select(b => b.Id).Distinct()];
        if (links.Length > 2048) throw new InvalidDataException(L("Trop de segments liés.", "Too many linked strokes."));
        return links;
    }

    // A dragged shore-to-shore border still meets the shore if the coast curves
    // away. Extend the last dry segment, stopping at its first contact with water.
    Item AnchorEnds(Item old, Item next, LandSurface land)
    {
        if (old.Points.Length < 2 || next.Points.Length < 2) return next;
        if (old.Points[0] == old.Points[^1])
        {
            if (next.Points[0] == next.Points[^1]) return next;
            return next.Points[0] != old.Points[0]
                ? Curves.Move(next, next.Points.Length - 1, next.Points[0])
                : Curves.Move(next, 0, next.Points[^1]);
        }
        var coast = ShoreOf(land);
        float tolerance = (float)(2.5 * Math.Max(1, Math.Sqrt((double)Map.Width * Map.Height / 2097152)));
        foreach (bool first in new[] { true, false })
        {
            var end = first ? 0 : next.Points.Length - 1;
            var from = first ? old.Points[0] : old.Points[^1];
            var to = next.Points[end];
            if (from == to || coast.Snap(from, tolerance) == null) continue;
            var fixedPoint = coast.Snap(to, Math.Max(tolerance, catchRadius));
            if (fixedPoint == null)
            {
                var inner = next.Points[first ? 1 : end - 1];
                Pt source = new((to.X + inner.X) / 2, (to.Y + inner.Y) / 2);
                if (!land.Contains(source)) source = inner;
                var d = to - source;
                float length = source.Distance(to);
                if (length < .01f || !land.Contains(source)) continue;
                float extent = (Map.Width + Map.Height) / length;
                var far = new Pt(to.X + d.X * extent, to.Y + d.Y * extent);
                fixedPoint = LandPaths.Shore(source, far, land.Contains);
            }
            if (fixedPoint is not { } p) continue;
            var neighbour = next.Points[first ? 1 : end - 1];
            if (land.Contains(neighbour))
            {
                if (coast.Approach(neighbour, p, out _, out var dry)) p = dry;
                else if (LandPaths.Shore(neighbour, p, land.Contains) is { } hit &&
                    hit.Distance(p) <= Math.Max(2 * tolerance, catchRadius)) p = hit;
            }
            next = Curves.Move(next, end, p);
        }
        bool firstMoved = old.Points[0] != next.Points[0] && coast.Snap(old.Points[0], tolerance) != null;
        bool lastMoved = old.Points[^1] != next.Points[^1] && coast.Snap(old.Points[^1], tolerance) != null;
        if (next.HandlesIn != null && (firstMoved || lastMoved))
            return Curves.FitToLand(next, i => LandPaths.OnLand(i, land.Contains), firstMoved, lastMoved) ?? next;
        return next;
    }

    // Reuse the old segment parameter for a T junction. Shared endpoints
    // follow exactly, even if the neighbouring border lives on another layer.
    static Item JoinEnds(Item old, Item moved, Item neighbour)
    {
        if (old.Points.Length < 2 || moved.Points.Length < 2 || neighbour.Points.Length < 2) return neighbour;
        foreach (var end in new[] { 0, neighbour.Points.Length - 1 })
        {
            var p = neighbour.Points[end];
            Pt target;
            if (p.Distance(old.Points[0]) < .05f) target = moved.Points[0];
            else if (p.Distance(old.Points[^1]) < .05f) target = moved.Points[^1];
            else
            {
                if (old.Points.Length != moved.Points.Length || LandPaths.Snap(old, p, .25f) == null) continue;
                var (index, t, _) = Curves.Nearest(old, p);
                target = Curves.Evaluate(moved.Smooth && moved.HandlesIn == null ? Curves.Manual(moved) : moved, index, t);
            }
            if (target.Distance(p) > .001f) neighbour = Curves.Move(neighbour, end, target);
        }
        return neighbour;
    }

    // Files saved in 0.5.1 had no links. Only infer one for an exact match
    // against the original, unedited cut. Never adopt a hand-drawn polygon.
    Guid[]? LegacyParents(Change region, Change[] before, HashSet<Guid> moved, LandSurface land)
    {
        var r = region.Original;
        if (r.Detached || r.Outline || r.Smooth || r.Clip != Ground.Land ||
            !(r.Text.StartsWith("Territoire ", StringComparison.Ordinal) || r.Text.StartsWith("Territory ", StringComparison.Ordinal)))
            return null;
        bool Touches(Change c) => RegionLinks.Touches(c.Original, r.Points, Map.Width, Map.Height);
        if (!before.Any(b => moved.Contains(b.Original.Id) && Touches(b))) return null;
        var relevant = before.Where(b => (region.Layer.Secret || r.Secret ||
            !b.Layer.Secret && !WorldAtlas.Restricted(Map, b.Original)) && Touches(b)).ToArray();
        var last = relevant.LastOrDefault(c => ReferenceEquals(c.Layer, region.Layer));
        if (last.Layer == null || relevant.Length > 2048) return null;
        var rest = relevant.Where(c => c.Original.Id != last.Original.Id).Select(c => c.Original).ToArray();
        var candidates = BorderRegions.Find(Map.Width, Map.Height, land.Contains, rest, last.Original, CoastSide.Both);
        return candidates.Any(p => RegionLinks.SameContour(p, r.Points)) ? [last.Original.Id, .. rest.Select(b => b.Id)] : null;
    }

    bool AdaptBorders(List<Change> edits)
    {
        bool Reject(string fr, string en) { status.Text = L(fr, en); return false; }
        if (CurrentGround() is not { } land) return false;
        var moved = edits.Where(c => c.Value.Kind == Kind.Border && c.GeometryChanged)
            .Select(c => c.Value.Id).ToHashSet();
        for (int k = 0; k < edits.Count; k++)
        {
            var c = edits[k];
            if (!c.GeometryChanged) continue;
            if (c.Value.Kind == Kind.River && c.Value.Clip == Ground.Land)
            {
                edits[k] = c with { Value = AnchorEnds(c.Original, c.Value, land) };
                continue;
            }
            if (c.Value.Kind != Kind.Region) continue;
            if (c.Original.BorderIds is { } ids)
            {
                if (!ids.Any(moved.Contains))
                    return Reject("Déplace la frontière liée ou détache le territoire.", "Move the linked border or detach this territory.");
                continue;
            }
            // Moving one manual point also snaps. Do not distort a whole translated polygon.
            if (!followCoast || c.Value.Clip != Ground.Land || c.Original.Points.Length != c.Value.Points.Length) continue;
            int changed = -1;
            for (int n = 0; n < c.Value.Points.Length; n++)
                if (c.Original.Points[n] != c.Value.Points[n])
                {
                    if (changed != -1) { changed = -1; break; }
                    changed = n;
                }
            if (changed >= 0 && TerritorySnap(c.Value.Points[changed], land) is { } bank)
                edits[k] = c with { Value = Curves.Move(c.Value, changed, bank) };
        }
        if (moved.Count == 0) return true;

        Dictionary<Guid, Change> borders = [];
        List<Change> regions = [];
        foreach (var l in Map.Layers)
            for (int i = 0; i < l.Items.Count; i++)
            {
                var item = l.Items[i];
                if (item.Kind == Kind.Border) borders.Add(item.Id, new(l, i, item));
                if (item.Kind == Kind.Region) regions.Add(new(l, i, item));
            }
        var dividers = regions.Where(c => c.Value.SplitOutlines != null)
            .SelectMany(c => c.Value.BorderIds!.Take(c.Value.SplitOutlines!.Length)).ToHashSet();
        var before = borders.Values.ToArray();
        var updates = edits.ToDictionary(c => c.Value.Id);
        foreach (var id in moved)
        {
            var c = updates[id];
            borders[id] = c with { Value = c.Value.Clip == Ground.Land && !dividers.Contains(id) ? AnchorEnds(c.Original, c.Value, land) : c.Value };
        }
        List<Change> linked = [];
        foreach (var c in regions)
        {
            var ids = c.Original.BorderIds ?? LegacyParents(c, before, moved, land);
            if (ids is not { Length: > 0 }) continue;
            var value = updates.GetValueOrDefault(c.Value.Id, c).Value;
            linked.Add(c with { Value = value with { BorderIds = ids } });
        }
        // Only propagate endpoints through genuine shared region edges.
        foreach (var origin in moved.ToArray())
        {
            if (dividers.Contains(origin)) continue;
            var c = borders[origin];
            var neighbours = linked.Select(r => r.Value.BorderIds!).Where(ids => ids.Contains(origin))
                .SelectMany(ids => ids).Distinct();
            foreach (var id in neighbours)
            {
                if (dividers.Contains(id) || updates.ContainsKey(id) || !borders.TryGetValue(id, out var other)) continue;
                var next = JoinEnds(c.Original, c.Value, other.Value);
                if (ReferenceEquals(next, other.Value)) continue;
                borders[id] = other with { Value = next };
                moved.Add(id);
            }
        }
        foreach (var id in moved)
        {
            var c = borders[id];
            if (c.Original.Locked || c.Layer.Locked) return Reject("Frontière voisine verrouillée.", "Neighbouring border is locked.");
            if (c.Value.Clip == Ground.Land && !dividers.Contains(id))
            {
                var fit = Curves.FitToLand(c.Value, i => LandPaths.OnLand(i, land.Contains));
                if (fit == null) return Reject("Déplacement refusé · la frontière traverserait l’eau.", "Move rejected · border would cross water.");
                borders[id] = c = c with { Value = fit };
            }
            updates[id] = c;
        }

        int count = RebuildTerritories(land, linked, moved, borders, updates);
        if (count < 0) return false;
        edits.Clear();
        edits.AddRange(updates.Values);
        if (count > 0) status.Text = L("Territoires ajustés", "Territories updated") + " · " + count;
        return true;
    }
}
