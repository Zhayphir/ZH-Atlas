using ZHAtlas.Core;

namespace ZHAtlas.Editor;

public sealed partial class Session
{
    static bool SplitPoint(Pt p) => Math.Abs(p.X) <= 131072 && Math.Abs(p.Y) <= 131072;
    static bool OutlineOk(Pt[] points) => points.Length is >= 3 and <= 65536 &&
        points.All(SplitPoint) && points.Distinct().Take(3).Count() == 3;

    public bool CanDivide(Item source) => Writable && Layer.Clip != Clip.Water && !source.Locked &&
        source.Kind == Kind.Region && !source.Smooth && source.Clip == Clip.Land &&
        OutlineOk(source.Points) && (source.BorderIds?.Length ?? 0) < 2048 &&
        (source.SplitOutlines?.Length ?? 0) < 16 &&
        source.Points.Length + (source.SplitOutlines?.Sum(p => p.Length) ?? 0) <= 250000 &&
        Layer.Items.Any(i => ReferenceEquals(i, source));

    // Geometry is calculated against an immutable snapshot before entering the UI
    // transaction. Recheck source identity so a stale calculation can never commit.
    public bool Divide(Item source, Item divider, Pt[][] pieces, string name, string color,
        bool keepSmall = false, bool privateGround = false)
    {
        if (!CanDivide(source) || divider.Kind != Kind.Border || divider.Clip != Clip.Land ||
            divider.Id == Guid.Empty || !divider.Points.All(SplitPoint) || divider.Points.Length is < 2 or > 65536 || divider.Points[0] == divider.Points[^1] ||
            pieces.Length != 2 || pieces.Any(p => !OutlineOk(p)) ||
            color.Length != 7 || color[0] != '#' || !color.Skip(1).All(char.IsAsciiHexDigit) ||
            name.Length > 100 || Document.Layers.Any(l => l.Id == divider.Id || l.Items.Any(i => i.Id == divider.Id))) return false;

        var state = Document.Campaign;
        bool hidden = privateGround || Layer.Secret || WorldAtlas.Restricted(Document, source) || divider.Secret;
        var edge = divider with { Secret = hidden };
        var retained = source with
        {
            Points = pieces[keepSmall ? 1 : 0], Secret = hidden, Detached = false,
            BorderIds = [edge.Id, .. source.BorderIds ?? []],
            SplitOutlines = [source.Points, .. source.SplitOutlines ?? []],
            HandlesIn = null, HandlesOut = null, Pressure = null
        };
        var created = retained with
        {
            Id = Guid.NewGuid(), Points = pieces[keepSmall ? 0 : 1],
            Text = name.Trim(), Color = color, Group = null
        };
        int slot = Layer.Items.FindIndex(i => ReferenceEquals(i, source));
        Edit(() =>
        {
            var items = Layer.Items;
            items[slot] = retained;
            items.Insert(slot + 1, created);
            // Put the new political boundary above its fills but below scenery.
            int top = items.FindIndex(slot + 2, i => i.Kind is Kind.Stamp or Kind.Text or Kind.Road or Kind.River);
            items.Insert(top < 0 ? items.Count : top, edge);
            if (state.Subjects.TryGetValue(source.Id, out int subject))
            {
                state.Subjects[created.Id] = subject;
                state.Subjects[edge.Id] = subject;
            }
            Select([created]);
        });
        return true;
    }

    // Reuniting a pair is explicit. Never remove a divider used by another
    // region, a subdivided sibling, a group, or an unrelated campaign record.
    (Item Other, Item Edge)? Sibling(Item source)
    {
        if (!Writable || source.Locked || source.Group.HasValue ||
            source.SplitOutlines == null || source.BorderIds is not { Length: > 0 } ids ||
            !Layer.Items.Any(i => ReferenceEquals(i, source))) return null;
        var state = Document.Campaign;
        int subject = state.Subjects.GetValueOrDefault(source.Id, -1);
        Item? other = null, edge = null;
        foreach (var l in Document.Layers)
            foreach (var i in l.Items)
            {
                if (i.Id == source.Id) continue;
                if (i.Id != ids[0] && i.BorderIds?.Contains(ids[0]) != true) continue;
                if (!ReferenceEquals(l, Layer) || i.Locked || i.Group.HasValue || state.InitialBorders.Contains(i.Id) ||
                    state.Subjects.GetValueOrDefault(i.Id, -1) != subject) return null;
                if (i.Id == ids[0] && i.Kind == Kind.Border) edge = i;
                else if (other == null && i.SplitOutlines != null && ids.SequenceEqual(i.BorderIds!)) other = i;
                else return null;
            }
        return other == null || edge == null ? null : (other, edge);
    }

    public bool CanReunite(Item source) => Sibling(source) != null;

    public bool Reunite(Item source)
    {
        if (Sibling(source) is not { } pair) return false;
        var parent = source with
        {
            Points = source.SplitOutlines![0],
            BorderIds = source.BorderIds!.Length == 1 ? null : source.BorderIds[1..],
            Detached = source.BorderIds.Length == 1,
            SplitOutlines = source.SplitOutlines.Length == 1 ? null : source.SplitOutlines[1..],
            Secret = Layer.Secret || WorldAtlas.Restricted(Document, source) || WorldAtlas.Restricted(Document, pair.Other)
        };
        Edit(() =>
        {
            Layer.Items[Layer.Items.FindIndex(i => i.Id == source.Id)] = parent;
            Layer.Items.RemoveAll(i => i.Id == pair.Other.Id || i.Id == pair.Edge.Id);
            Document.Campaign.Subjects.Remove(pair.Edge.Id);
            Document.Campaign.Subjects.Remove(pair.Other.Id);
            Select([parent]);
        });
        return true;
    }
}
