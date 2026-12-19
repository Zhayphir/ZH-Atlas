using Change = ZHAtlas.Editor.Session.Replacement;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // Only leaves are real layer items. Recover the original face once for
    // each divider from the immutable outlines saved with its descendants.
    sealed class FaceNode(Item shape, Change? leaf = null)
    {
        public readonly Item Shape = shape;
        public readonly Change? Leaf = leaf;
        public readonly List<FaceNode> Children = [];
    }

    static List<FaceNode> DivisionRoots(List<Change> linked)
    {
        List<FaceNode> roots = [];
        Dictionary<Guid, FaceNode> parents = [];
        foreach (var c in linked)
        {
            var source = c.Value;
            var links = source.BorderIds!;
            var outlines = source.SplitOutlines;
            var node = new FaceNode(c.Original with { BorderIds = links }, c);
            for (int j = 0; j < (outlines?.Length ?? 0); j++)
            {
                if (parents.TryGetValue(links[j], out var known))
                {
                    known.Children.Add(node);
                    node = null;
                    break;
                }
                var parent = new FaceNode(source with
                {
                    Id = links[j], Points = outlines![j],
                    BorderIds = links.Length == j + 1 ? null : links[(j + 1)..],
                    SplitOutlines = outlines.Length == j + 1 ? null : outlines[(j + 1)..]
                });
                parent.Children.Add(node);
                parents.Add(links[j], parent);
                node = parent;
            }
            if (node != null) roots.Add(node);
        }
        return roots;
    }

    int RebuildTerritories(LandSurface land, List<Change> linked, HashSet<Guid> moved,
        Dictionary<Guid, Change> borders, Dictionary<Guid, Change> updates)
    {
        var roots = DivisionRoots(linked);
        bool hidden = PrivateTerrain();
        int count = 0;
        string issue = L("Déplacement refusé · territoire ouvert ou découpe ambiguë.",
            "Move rejected · open region or ambiguous split.");
        bool Locked(Change c)
        {
            if (!c.Layer.Locked && !c.Original.Locked) return false;
            issue = L("Territoire ou frontière liée verrouillés.", "A linked region or border is locked.");
            return true;
        }

        bool Apply(FaceNode node, Pt[]? contour, Pt[][]? ancestors = null)
        {
            if (node.Leaf is { } c)
            {
                if (contour == null) return true;
                if (Locked(c) || ancestors?.Sum(p => (long)p.Length) > 250000) return false;
                updates[c.Value.Id] = c with { Value = c.Value with
                {
                    Points = contour, SplitOutlines = ancestors, Smooth = false, Secret = c.Value.Secret || hidden,
                    HandlesIn = null, HandlesOut = null, Pressure = null
                }};
                count++;
                return true;
            }
            var parent = node.Shape;
            if (contour == null && !moved.Contains(parent.Id))
                return node.Children.All(n => Apply(n, null));
            if (!borders.TryGetValue(parent.Id, out var line) || Locked(line)) return false;
            if (contour != null) parent = parent with { Points = contour, SplitOutlines = ancestors };
            var divider = FitDivider(parent, line.Value, land, contour != null);
            if (divider == null) return false;
            var pieces = RegionSplit.Compute(Map.Width, Map.Height, land.Contains, parent, divider,
                node.Children.Select(n => n.Shape).ToArray(), line.Original);
            if (pieces == null) return false;
            updates[parent.Id] = borders[parent.Id] = line with { Value = divider };
            Pt[][] outlines = [parent.Points, .. parent.SplitOutlines ?? []];
            for (int j = 0; j < node.Children.Count; j++)
                if (!Apply(node.Children[j], pieces[j], outlines)) return false;
            return true;
        }

        bool Rebuild()
        {
            foreach (var group in roots.GroupBy(n => n.Shape.BorderIds?.FirstOrDefault() ?? Guid.Empty))
            {
                var faces = group.ToArray();
                var ids = faces.SelectMany(n => n.Shape.BorderIds ?? []).Distinct().ToArray();
                Pt[][]? rings = null;
                if (ids.Any(moved.Contains))
                {
                    if (ids.Any(id => !borders.ContainsKey(id))) return false;
                    var line = borders[group.Key];
                    var network = ids.Where(id => id != group.Key).Select(id => borders[id].Value).ToArray();
                    rings = RegionLinks.Rebuild(Map.Width, Map.Height, land.Contains, network, line.Value,
                        faces.Select(n => n.Shape).ToArray(), line.Original);
                    if (rings == null) return false;
                }
                for (int j = 0; j < faces.Length; j++)
                    if (!Apply(faces[j], rings?[j])) return false;
            }
            return true;
        }
        if (Rebuild()) return count;
        status.Text = issue;
        return -1;
    }
}
