using System.Globalization;
using System.Text.Json;

namespace ZHAtlas.Storage;

public sealed record ResourcePack(string Id, string Name, string Category, string Collection,
    string[] Stamps, string[] Textures, PluginPack? Local = null)
{
    public bool Personal => Local != null;
    public bool IsNew { get; init; }
    public int Count => Stamps.Length + Textures.Length;
}

public enum PackOrigin { Any, Bundled, Personal, New }
public enum PackState { Any, Enabled, Disabled }

// Filtering applies only to the palette. Renderers and archives resolve IDs independently.
public sealed class PluginCatalog
{
    readonly string settings;
    readonly IReadOnlyList<BuiltInPack> builtIns;
    readonly Dictionary<string, List<ResourcePack>> owners = new(StringComparer.Ordinal);
    HashSet<string> disabled = new(StringComparer.Ordinal);
    public PluginStore Store { get; }
    public IReadOnlyList<ResourcePack> Packs { get; private set; } = [];
    public IReadOnlyList<PluginError> Errors { get; private set; } = [];
    public PluginCatalog(string folder, IReadOnlyList<BuiltInPack> bundled, bool english)
    {
        settings = Path.Combine(folder, "disabled.json");
        Store = new PluginStore(Path.Combine(folder, "Packs"));
        builtIns = bundled;
        Reload(english);
    }

    public void Reload(bool english)
    {
        var index = Store.List();
        var errors = index.Errors.ToList();
        try { disabled = ReadDisabled(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            errors.Add(new PluginError(Path.GetFileName(settings), e.Message));
        }
        Errors = errors;
        Packs = builtIns.Select(b => new ResourcePack(b.Id, english ? b.NameEn : b.NameFr,
            english ? b.CategoryEn : b.CategoryFr, b.Collection, b.Stamps, b.Textures) { IsNew = b.IsNew })
            .Concat(index.Packs.Select(p => new ResourcePack(p.Id, p.Name,
                string.IsNullOrWhiteSpace(p.Category) ? (english ? "Personal" : "Personnel") : p.Category,
                "", p.Assets.Select(a => a.Id).ToArray(), [], p))).ToArray();
        owners.Clear();
        foreach (var pack in Packs)
            foreach (var id in pack.Stamps.Concat(pack.Textures))
            {
                if (!owners.TryGetValue(id, out var list)) owners[id] = list = [];
                list.Add(pack);
            }
    }

    HashSet<string> ReadDisabled()
    {
        if (!File.Exists(settings)) return new(StringComparer.Ordinal);
        using var file = File.OpenRead(settings);
        var ids = JsonSerializer.Deserialize<string[]>(file);
        if (ids == null || ids.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException("Invalid disabled.json");
        return new(ids, StringComparer.Ordinal);
    }

    public bool Enabled(ResourcePack pack) => !disabled.Contains(pack.Id);
    public bool Available(string id) => !owners.TryGetValue(id, out var group) || group.Any(Enabled);
    public ResourcePack? FindActive(string id) => owners.GetValueOrDefault(id)?.FirstOrDefault(Enabled);

    public void SetEnabled(IEnumerable<ResourcePack> selection, bool enable)
    {
        var keys = selection.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        if (keys.Count == 0) return;
        if (!keys.IsSubsetOf(Packs.Select(p => p.Id))) throw new ArgumentException(nameof(selection));
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        // Re-read under an exclusive lock to keep independent edits by other windows.
        using var guard = new FileStream(settings + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var next = ReadDisabled();
        if (enable) next.ExceptWith(keys); else next.UnionWith(keys);
        string temp = settings + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(next.Order(StringComparer.Ordinal)));
            File.Move(temp, settings, true);
            disabled = next;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public IEnumerable<ResourcePack> Filter(string query, string? category = null, PackOrigin origin = PackOrigin.Any,
        PackState state = PackState.Any, Func<string, string>? title = null)
    {
        string term = query.Trim();
        bool Matches(string value) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(value, term,
            CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreCase) >= 0;
        foreach (var p in Packs)
        {
            if (category != null && !string.Equals(category, p.Category, StringComparison.CurrentCultureIgnoreCase)) continue;
            if (origin == PackOrigin.New && !p.IsNew || origin == PackOrigin.Bundled && p.Personal ||
                origin == PackOrigin.Personal && !p.Personal) continue;
            if (state != PackState.Any && Enabled(p) != (state == PackState.Enabled)) continue;
            if (term.Length == 0 || Matches(p.Name) || Matches(p.Category) || Matches(p.Collection) ||
                (p.Local != null ? p.Local.Assets.Any(a => Matches(a.Name) || Matches(a.Info.Tags) || Matches(a.Info.Author)) :
                title != null && p.Stamps.Concat(p.Textures).Any(id => Matches(title(id)))))
                yield return p;
        }
    }
}
