using ZHAtlas.Core;

namespace ZHAtlas.Editor;

/// <summary>
/// UI-thread territory, border and path edits. Only an independent snapshot goes to the renderer.
/// Discarding the draft leaves the document, selection and history untouched.
/// </summary>
public sealed class TerritoryStyleDraft
{
    readonly record struct Target(int LayerIndex, int Slot, Layer Owner, Item Original, bool ReadOnly);

    readonly Session session;
    readonly Map source;
    readonly Dictionary<Guid, Target> targets = [];
    readonly Dictionary<Guid, Item> edits = [];

    public TerritoryStyleDraft(Session session, IEnumerable<Item> targets)
    {
        this.session = session;
        source = session.Document;
        var wanted = targets.ToDictionary(i => i.Id);
        // Resolve slots once, including strokes on other layers. Never rescan the
        // object lists on a slider tick or to overlay edits on the next snapshot.
        for (int l = 0; l < source.Layers.Count; l++)
        {
            var layer = source.Layers[l];
            for (int slot = 0; slot < layer.Items.Count; slot++)
            {
                var item = layer.Items[slot];
                if (!wanted.TryGetValue(item.Id, out var original)) continue;
                if (!ReferenceEquals(item, original) ||
                    (item.Kind is not (Kind.Region or Kind.Border) && !Session.SupportsPathAppearance(item.Kind)) ||
                    !this.targets.TryAdd(item.Id, new(l, slot, layer, item, !layer.Visible || layer.Locked || item.Locked)))
                    throw new ArgumentException("Expected unique, current territory, border or path objects.", nameof(targets));
            }
        }
        if (this.targets.Count != wanted.Count)
            throw new ArgumentException("Unknown territory, border or path.", nameof(targets));
    }

    public Item this[Guid id] => edits.TryGetValue(id, out var next) ? next : targets[id].Original;
    public bool HasChanges => edits.Count != 0;

    public void Set(Item next)
    {
        if (!Session.ValidDraftAppearance(next) || !targets.TryGetValue(next.Id, out var target))
            throw new ArgumentException("Invalid draft appearance.", nameof(next));
        var original = target.Original;
        if (target.ReadOnly || original == next)
        {
            edits.Remove(next.Id);
            return;
        }

        if (!Session.OnlyDraftStyleChanged(original, next))
            throw new ArgumentException("Only appearance can be edited.", nameof(next));
        edits[next.Id] = next;
    }

    bool Current()
    {
        if (!ReferenceEquals(source, session.Document)) return false;
        foreach (var id in edits.Keys)
        {
            var target = targets[id];
            var layer = target.Owner;
            if (target.LayerIndex >= source.Layers.Count || !ReferenceEquals(layer, source.Layers[target.LayerIndex]) ||
                !layer.Visible || layer.Locked || target.Slot >= layer.Items.Count ||
                !ReferenceEquals(target.Original, layer.Items[target.Slot])) return false;
        }
        return true;
    }

    /// <summary>Copy the current document before projection. Stale drafts contribute no pixels.</summary>
    public Map Snapshot()
    {
        var map = session.Document.Copy();
        if (!Current()) return map;
        foreach (var (id, next) in edits)
        {
            var target = targets[id];
            map.Layers[target.LayerIndex].Items[target.Slot] = next;
        }
        return map;
    }

    public bool Apply()
    {
        if (!HasChanges) return true;
        // Current checks original references by slot. ApplyStyleDraft rechecks
        // permissions and uniqueness in one pass, even for a multi-path edit.
        if (!Current() || !session.ApplyStyleDraft([.. edits.Values])) return false;
        foreach (var (id, next) in edits)
            targets[id] = targets[id] with { Original = next };
        edits.Clear();
        return true;
    }
}
