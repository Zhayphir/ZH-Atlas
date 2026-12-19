using System.Text.Json;

namespace ZHAtlas.Storage;

public sealed record BuiltInPack(string Id, string NameFr, string NameEn, string CategoryFr, string CategoryEn,
    string Collection, string[] Stamps, string[] Textures)
{
    public bool IsNew { get; init; }
}

/// <summary>Curated, language-independent subsets of the bundled catalogs. Never reads private imports.</summary>
public static partial class BuiltInPacks
{
    private sealed record Entry(string Id, string Collection, string? Category, string? RendererKey);
    private sealed record Category(string Fr, string En);
    private sealed record Theme(string Id, string Fr, string En, Category Category, string Collection,
        Func<Entry, bool>? Includes = null);

    private const string World = "ZH Fantasy World", Cities = "ZH Medieval Cities", Dark = "ZH Dark Fantasy",
        Parchment = "ZH Ancient Parchment", Iso = "ZH Isometric Miniatures";

    private static readonly Category Landscapes = new("Paysages", "Landscapes");
    private static readonly Category Sites = new("Sites et biomes", "Sites and biomes");
    private static readonly Category Towns = new("Villes et forts", "Towns and forts");
    private static readonly Category Exploration = new("Exploration", "Exploration");
    private static readonly Category Routes = new("Itinéraires", "Routes");
    private static readonly Category Construction = new("Constructions", "Construction");
    private static readonly Category Interiors = new("Intérieurs", "Interiors");
    private static readonly Category Textures = new("Textures", "Textures");

    // IDs are stored by the editor. Keep them stable when labels or file order change.
    private static readonly Theme[] Themes =
    [
        new("world-wilds", "Reliefs et forêts", "Mountains and forests", Landscapes, World,
            e => e.Id is "zh-peak" or "zh-ridge" or "zh-hills" or "zh-volcano" or "zh-fir" or "zh-oak"
                or "zh-forest" or "zh-palm" or "zh-cave" or "zh-stones" or "zh-mushrooms" or "zh-islet"),
        new("dark-lands", "Contrées enchantées", "Enchanted lands", Landscapes, Dark, e => e.Category == null),
        new("parchment-wilds", "Nature à l’encre", "Ink landscapes", Landscapes, Parchment,
            e => e.Category is "flora" or "relief"),

        new("dark-sites", "Lieux maudits", "Cursed sites", Sites, Dark, e => e.Category == "cursed-sites"),
        new("regional-biomes", "Terres sauvages", "Wild landscapes", Sites, "ZH Fantasy Regional",
            e => e.Category == "biomes"),

        new("world-realms", "Cités et monuments", "Cities and monuments", Towns, World,
            e => e.Id is "zh-village" or "zh-city" or "zh-castle" or "zh-ruin" or "zh-obelisk" or "zh-mill"
                or "zh-temple" or "zh-fort" or "zh-cathedral" or "zh-tower" or "zh-pyramid"),
        new("medieval-districts", "Quartiers médiévaux", "Medieval districts", Towns, Cities),
        new("regional-bastions", "Bastions des hautes terres", "Highland strongholds", Towns, "ZH Fantasy Regional",
            e => e.Category == "bastions"),
        new("parchment-settlements", "Villages et repères à l’encre", "Ink villages and landmarks", Towns, Parchment,
            e => e.Category is "settlements" or "landmarks"),
        new("parchment-forts", "Fortifications à l’encre", "Ink fortifications", Towns, Parchment,
            e => e.Category == "fortifications"),

        new("world-voyages", "Voyages et créatures", "Voyages and creatures", Exploration, World,
            e => e.Id is "zh-ship" or "zh-bridge" or "zh-compass" or "zh-dragon" or "zh-lighthouse"
                or "zh-port" or "zh-kraken" or "zh-longship" or "zh-airship"),
        new("maritime-fleet", "Ports et flottes", "Harbors and fleets", Exploration, "ZH Maritime",
            e => e.Category == "fleet"),
        new("parchment-waters", "Navigation et symboles à l’encre", "Ink waterways and symbols", Exploration, Parchment,
            e => e.Category is "water" or "symbols"),

        new("parchment-paths", "Chemins à l’encre", "Ink paths", Routes, Parchment, e => e.Category == "paths"),
        new("parchment-arrows", "Flèches tactiques", "Tactical arrows", Routes, Parchment, e => e.Category == "arrows"),

        new("iso-paving", "Sols, ponts et escaliers", "Floors, bridges and stairs", Construction, Iso,
            e => e.Category == "dungeon" && Floor(e.Id)),
        new("iso-masonry", "Murailles et portes", "Walls and gates", Construction, Iso,
            e => e.Category == "dungeon" && !Floor(e.Id) && !Furniture(e.Id)),
        new("iso-timber", "Granges et charpentes", "Barns and timber frames", Construction, Iso,
            e => e.Category == "farm" && !Fields(e.Id)),
        new("iso-fields", "Champs et clôtures", "Fields and fences", Construction, Iso,
            e => e.Category == "farm" && Fields(e.Id)),

        new("iso-furniture", "Taverne et réserves", "Tavern and storeroom", Interiors, Iso,
            e => e.Category == "dungeon" && Furniture(e.Id)),
        new("iso-archives", "Bibliothèque et archives", "Library and archives", Interiors, Iso,
            e => e.Category == "library"),

        new("textures-biomes", "Sols et biomes", "Terrain and biomes", Textures, World),
        new("textures-water", "Mers et rivières", "Seas and rivers", Textures, "ZH Maritime"),
        new("textures-volcanic", "Volcan et lave", "Volcano and lava", Textures, Dark),
        new("textures-streets", "Bois et pavés", "Wood and cobbles", Textures, Cities),
        new("textures-dungeon", "Sol de donjon", "Dungeon floor", Textures, "ZH Dungeon"),
        new("textures-parchment", "Parchemin", "Parchment", Textures, Parchment)
    ];

    private static bool Floor(string id) => id is
        "iso-broken-bridge" or "iso-plank-bridge" or "iso-scattered-pavers" or "iso-dirt-floor" or "iso-broken-planks"
        or "iso-trapdoor-opening" or "iso-wood-floor" or "iso-worn-stairs" or "iso-corner-stairs" or "iso-spiral-stairs"
        or "iso-stone-stairs" or "iso-curved-paving" or "iso-recessed-paving" or "iso-paving-corner" or "iso-missing-pavers"
        or "iso-worn-paving-edge" or "iso-paving-edge" or "iso-stone-dais" or "iso-stone-step" or "iso-loose-tile"
        or "iso-uneven-paving" or "iso-stone-floor";

    private static bool Furniture(string id) => id is
        "iso-stacked-barrels" or "iso-barrel-group" or "iso-barrel" or "iso-tavern-chair" or "iso-closed-chest"
        or "iso-open-chest" or "iso-broken-furniture" or "iso-round-table-and-chairs" or "iso-laid-table"
        or "iso-round-table" or "iso-tavern-table" or "iso-workbench" or "iso-crate-stack" or "iso-crate" or "iso-storage-pile";

    private static bool Fields(string id) => id is
        "iso-cornfield" or "iso-seedlings" or "iso-furrows" or "iso-paddock-fence" or "iso-broken-fence"
        or "iso-pasture-fence" or "iso-haystack" or "iso-hay-bales" or "iso-hay-bale" or "iso-grain-sacks" or "iso-grain-sack";

    private static readonly string[] Files =
        ["zh-1.json", "zh-2.json", "zh-3.json", "zh-4.json", "zh-5.json", "zh-6.json", "zh-7.json", "zh-8.json",
            "kenney-catalog.json", "routes-catalog.json", "iso-catalog.json", "textures.json"];

    public static IReadOnlyList<BuiltInPack> Read(string assetsDirectory)
    {
        var buckets = Themes.ToDictionary(t => t, _ => new List<string>());
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var textureKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Files)
        {
            using var stream = File.OpenRead(Path.Combine(assetsDirectory, file));
            var entries = JsonSerializer.Deserialize<Entry[]>(stream, JsonSerializerOptions.Web)
                ?? throw new InvalidDataException($"Empty asset catalog {file}.");
            bool texture = file == "textures.json";
            foreach (var entry in entries)
            {
                if (entry == null || !ValidKey(entry.Id) || !ids.Add(entry.Id))
                    throw new InvalidDataException($"Invalid or duplicate asset identifier in {file}.");
                if (texture != (entry.RendererKey != null) ||
                    texture && (!ValidKey(entry.RendererKey) || !textureKeys.Add(entry.RendererKey!)))
                    throw new InvalidDataException($"Invalid or duplicate renderer key for {entry.Id}.");

                Theme? match = null;
                foreach (var theme in Themes)
                {
                    if ((theme.Category == Textures) != texture || theme.Collection != entry.Collection ||
                        theme.Includes?.Invoke(entry) == false) continue;
                    if (match != null) throw new InvalidDataException($"Multiple built-in packs for {entry.Id}.");
                    match = theme;
                }
                if (match == null) throw new InvalidDataException($"No built-in pack for {entry.Id}.");
                buckets[match].Add(entry.RendererKey ?? entry.Id);
            }
        }
        var result = new List<BuiltInPack>();
        foreach (var theme in Themes)
        {
            var keys = buckets[theme];
            if (keys.Count == 0) continue;
            bool texture = theme.Category == Textures;
            result.Add(new(theme.Id, theme.Fr, theme.En, theme.Category.Fr, theme.Category.En, theme.Collection,
                texture ? [] : keys.ToArray(), texture ? keys.ToArray() : []));
        }
        foreach (var sheet in NewSheets())
        {
            // Only the explicit official inventory is read. Do not discover user-supplied catalogs here.
            var path = Path.Combine(assetsDirectory, $"zh-{sheet.Series}.json");
            using var input = File.OpenRead(path);
            var entries = JsonSerializer.Deserialize<Entry[]>(input, JsonSerializerOptions.Web);
            if (entries is not { Length: 16 } || entries.Any(e => e == null || !ValidKey(e.Id) ||
                    !ids.Add(e.Id) || e.RendererKey != null || string.IsNullOrWhiteSpace(e.Collection) ||
                    e.Collection != entries[0].Collection || e.Category != entries[0].Category))
                throw new InvalidDataException($"Invalid illustrated pack {sheet.Id}.");
            result.Add(new(sheet.Id, sheet.Fr, sheet.En, sheet.Category.Fr, sheet.Category.En, entries[0].Collection,
                entries.Select(e => e.Id).ToArray(), []) { IsNew = true });
        }
        return result;
    }

    private static bool ValidKey(string? key) => key is { Length: > 0 and <= 155 } &&
        key.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
}
