using ZHAtlas.Core;

namespace ZHAtlas.Editor;

public sealed partial class Session
{
    // A dialog may outlive a layer change or a history step. Never resolve an
    // old source to a newer object just because it still has the same ID.
    Layer? VisibleOwner(Item source)
    {
        foreach (var layer in Document.Layers)
            if (layer.Visible)
                foreach (var item in layer.Items)
                    if (ReferenceEquals(item, source)) return layer;
        return null;
    }

    Layer? VisibleTerritoryOwner(Item source) =>
        source is { Kind: Kind.Border or Kind.Region } ? VisibleOwner(source) : null;

    public bool CanRestyle(Item item) =>
        item is { Locked: false } && VisibleTerritoryOwner(item) is { Locked: false };

    internal static bool SupportsPathAppearance(Kind kind) => kind is Kind.Road or Kind.River or Kind.Line;

    public bool CanRestylePath(Item item) =>
        item is { Locked: false } && SupportsPathAppearance(item.Kind) && VisibleOwner(item) is { Locked: false };

    /// <summary>Directly adjacent surfaces in document order, including all children of a cut.</summary>
    public IReadOnlyList<Item> RelatedTerritories(Item source)
    {
        if (VisibleTerritoryOwner(source) == null) return [];
        if (source.Kind == Kind.Region) return [source];
        return Document.Layers.Where(l => l.Visible).SelectMany(l => l.Items)
            .Where(i => i.Kind == Kind.Region && i.BorderIds?.Contains(source.Id) == true)
            .DistinctBy(i => i.Id).ToList();
    }

    /// <summary>Keep the closing stroke first, followed by ancestor cuts and contributing boundaries.</summary>
    public IReadOnlyList<Item> RelatedBorders(Item source)
    {
        if (VisibleTerritoryOwner(source) == null) return [];
        if (source.Kind == Kind.Border) return [source];
        if (source.BorderIds is not { Length: > 0 } ids) return [];
        var wanted = ids.ToHashSet();
        Dictionary<Guid, Item> found = [];
        foreach (var layer in Document.Layers)
            if (layer.Visible)
                foreach (var i in layer.Items)
                    if (i.Kind == Kind.Border && wanted.Remove(i.Id)) found.Add(i.Id, i);
        List<Item> ordered = new(found.Count);
        foreach (var id in ids)
            if (found.Remove(id, out var border)) ordered.Add(border);
        return ordered;
    }

    internal static bool ValidDraftAppearance(Item item)
    {
        if (item is not { Color.Length: 7, Size: >= 0 and <= 32768,
            Opacity: >= 0 and <= 1, Text.Length: <= 4096 } || item.Id == Guid.Empty || item.Color[0] != '#') return false;
        for (int n = 1; n < item.Color.Length; ++n)
            if (!char.IsAsciiHexDigit(item.Color[n])) return false;
        return item.Kind switch
        {
            Kind.Region => item.FillOpacity is null or (>= 0 and <= 1),
            Kind.Border => item.FillOpacity == null,
            _ => SupportsPathAppearance(item.Kind) && item.FillOpacity == null && item.TextureScale is >= .05f and <= 8
        };
    }

    // Keep preview and commit on the same allowlist. Record equality checks
    // all other fields, including geometry, parent arrays and access flags.
    internal static bool OnlyDraftStyleChanged(Item current, Item next)
    {
        bool region = current.Kind == Kind.Region;
        var allowed = current with
        {
            Color = next.Color, Opacity = next.Opacity, Size = next.Size,
            TextureScale = SupportsPathAppearance(current.Kind) ? next.TextureScale : current.TextureScale,
            Text = region ? next.Text : current.Text,
            FillOpacity = region ? next.FillOpacity : current.FillOpacity,
            Outline = region ? next.Outline : current.Outline
        };
        return allowed == next;
    }

    /// <summary>Apply only appearance changes, across visible layers, without rebuilding any contour.</summary>
    public bool RestyleTerritory(params Item[] replacements) =>
        replacements != null && replacements.All(i => i is { Kind: Kind.Border or Kind.Region }) && ApplyStyleDraft(replacements);

    internal bool ApplyStyleDraft(Item[] replacements)
    {
        if (replacements.Length == 0) return true;
        Dictionary<Guid, Item> requested = new(replacements.Length);
        foreach (var next in replacements)
            if (!ValidDraftAppearance(next) || !requested.TryAdd(next.Id, next)) return false;

        // Resolve the entire batch before Edit. A missing or locked stroke must
        // not apply half a palette, dirty the map or discard the redo stack.
        List<Replacement> changes = new(replacements.Length);
        HashSet<Guid> matched = [];
        foreach (var layer in Document.Layers)
        for (int slot = 0; slot < layer.Items.Count; slot++)
        {
            var current = layer.Items[slot];
            if (!requested.TryGetValue(current.Id, out var next)) continue;
            if (!matched.Add(current.Id) || !layer.Visible || layer.Locked || current.Locked || current.Kind != next.Kind)
                return false;
            if (current == next) continue;
            if (!OnlyDraftStyleChanged(current, next)) return false;
            changes.Add(new(layer, slot, next));
        }
        if (matched.Count != requested.Count) return false;
        if (changes.Count != 0)
            Edit(() =>
            {
                foreach (var change in changes) change.Layer.Items[change.Slot] = change.Value;
            });
        return true;
    }
}
