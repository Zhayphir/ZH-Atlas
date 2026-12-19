using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SkiaSharp;
using Xunit;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class BuiltInPacksTests
{
    private static readonly string Assets = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets"));

    [Fact]
    public void EveryStampAndEveryRendererTextureOccursExactlyOnce()
    {
        var packs = BuiltInPacks.Read(Assets);
        var stamps = packs.SelectMany(p => p.Stamps).ToArray();
        var textures = packs.SelectMany(p => p.Textures).ToArray();
        var pngs = Directory.EnumerateFiles(Path.Combine(Assets, "stamps"), "*.png")
            .Select(path => Path.GetFileNameWithoutExtension(path));
        Assert.Equal(982, stamps.Length);
        Assert.Equal(18, textures.Length);
        Assert.Equal(stamps.Length, stamps.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(textures.Length, textures.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(pngs.Order(StringComparer.Ordinal), stamps.Order(StringComparer.Ordinal));
        Assert.Equal(MapRenderer.Textures.Order(StringComparer.Ordinal), textures.Order(StringComparer.Ordinal));
        Assert.All(packs, p =>
        {
            Assert.True((p.Stamps.Length == 0) != (p.Textures.Length == 0));
            Assert.Equal(p.CategoryEn == "Textures", p.Textures.Length > 0);
        });
    }

    [Fact]
    public void PacksDoNotCrossSourceCollectionsOrExposePrivateAssets()
    {
        var stamps = new Dictionary<string, string>();
        var textures = new Dictionary<string, string>();
        foreach (var file in Directory.EnumerateFiles(Assets, "*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            foreach (var entry in doc.RootElement.EnumerateArray())
            {
                Assert.True(entry.GetProperty("redistributionAllowed").GetBoolean());
                string collection = entry.GetProperty("collection").GetString()!;
                if (entry.TryGetProperty("rendererKey", out var texture))
                    textures.Add(texture.GetString()!, collection);
                else stamps.Add(entry.GetProperty("id").GetString()!, collection);
            }
        }
        foreach (var pack in BuiltInPacks.Read(Assets))
        {
            foreach (var id in pack.Stamps)
            {
                Assert.DoesNotMatch("^u-", id);
                Assert.Equal(pack.Collection, stamps[id]);
            }
            foreach (var key in pack.Textures) Assert.Equal(pack.Collection, textures[key]);
        }
    }

    [Fact]
    public void NewPacksRemainIndependentOfExistingGroupsAndSiblingCollections()
    {
        var bundled = BuiltInPacks.Read(Assets);
        var folder = Directory.CreateTempSubdirectory("AtlasIllustratedPacks-");
        try
        {
            var catalog = new PluginCatalog(folder.FullName, bundled, false);
            var added = catalog.Filter("", origin: PackOrigin.New).ToArray();
            Assert.Equal(40, added.Length);
            Assert.All(added, pack => Assert.Equal(16, pack.Count));
            Assert.Equal(640, added.Sum(p => p.Count));
            Assert.Equal(13, catalog.Filter("", "Paysages").Count());
            var sites = catalog.Filter("", "Sites et biomes").ToArray();
            Assert.Equal(4, sites.Length);
            catalog.SetEnabled(sites, false);
            var reopened = new PluginCatalog(folder.FullName, bundled, true);
            Assert.Equal(4, reopened.Filter("", "Sites and biomes", state: PackState.Disabled).Count());
            Assert.False(reopened.Available("zh-necropolis"));
            Assert.False(reopened.Available("zh-hot-springs"));
            Assert.True(reopened.Available("zh-worldtree"));
            Assert.True(reopened.Available("zh-mountain-pass"));
            reopened.SetEnabled([reopened.Packs.Single(p => p.Id == "maritime-fleet")], false);
            Assert.False(reopened.Available("zh-dhow"));
            Assert.True(reopened.Available("ocean"));
            Assert.Empty(reopened.Errors);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public void BilingualFilterHasStablePackIdsAndConsistentCategoryNames()
    {
        var packs = BuiltInPacks.Read(Assets);
        string[] expected =
        [
            "world-wilds", "dark-lands", "parchment-wilds",
            "dark-sites", "regional-biomes",
            "world-realms", "medieval-districts", "regional-bastions", "parchment-settlements", "parchment-forts",
            "world-voyages", "maritime-fleet", "parchment-waters", "parchment-paths", "parchment-arrows",
            "iso-paving", "iso-masonry", "iso-timber", "iso-fields", "iso-furniture", "iso-archives",
            "textures-biomes", "textures-water", "textures-volcanic", "textures-streets", "textures-dungeon",
            "textures-parchment",
            "world-wonders",
            "world-frontiers",
            "nile-kingdoms",
            "aegean-cities",
            "silk-road",
            "island-shoguns",
            "guild-streets",
            "royal-quarter",
            "alpine-hamlets",
            "delta-villages",
            "zh-night",
            "zh-blight",
            "zh-fey",
            "zh-bloom",
            "zh-star",
            "zh-gate",
            "zh-des",
            "zh-rift",
            "zh-quest",
            "zh-wild",
            "alpine",
            "geology",
            "broadleaf",
            "woodlands",
            "waterways",
            "wetlands",
            "drylands",
            "polar",
            "shores",
            "islands",
            "rail-stations",
            "rail-engines",
            "viaducts",
            "highways",
            "fluvial",
            "farming",
            "mines",
            "airports",
            "standards",
            "regalia",
        ];
        Assert.Equal(expected, packs.Select(p => p.Id));
        Assert.Equal(14, packs.Select(p => p.CategoryFr).Distinct().Count());
        Assert.Equal(14, packs.Select(p => p.CategoryEn).Distinct().Count());
        Assert.Equal(14, packs.Select(p => (p.CategoryFr, p.CategoryEn)).Distinct().Count());
        Assert.Equal(packs.Count, packs.Select(p => p.NameFr).Distinct().Count());
        Assert.Equal(packs.Count, packs.Select(p => p.NameEn).Distinct().Count());
        Assert.All(packs, p =>
        {
            Assert.Matches("^[a-z][a-z0-9-]+$", p.Id);
            Assert.All(new[] { p.NameFr, p.NameEn, p.CategoryFr, p.CategoryEn, p.Collection },
                name => Assert.False(string.IsNullOrWhiteSpace(name)));
        });
    }

    [Theory]
    [InlineData("world-wilds", "zh-peak", "zh-mushrooms")]
    [InlineData("world-realms", "zh-castle", "zh-pyramid")]
    [InlineData("world-voyages", "zh-ship", "zh-kraken")]
    [InlineData("maritime-fleet", "zh-cog", "zh-shipyard")]
    [InlineData("regional-bastions", "zh-mountain-pass", "zh-trebuchet")]
    [InlineData("dark-sites", "zh-crimson-rift", "zh-necropolis")]
    [InlineData("regional-biomes", "zh-hot-springs", "zh-mangroves")]
    [InlineData("parchment-waters", "kenney-lake", "kenney-compass-rose")]
    [InlineData("parchment-wilds", "kenney-poplar", "kenney-ridge")]
    [InlineData("parchment-paths", "kenney-path-corner", "kenney-path-straight")]
    [InlineData("parchment-arrows", "kenney-arrow-head", "kenney-arrow-crossing")]
    [InlineData("iso-paving", "iso-stone-stairs", "iso-plank-bridge")]
    [InlineData("iso-masonry", "iso-stone-wall", "iso-closed-oak-door")]
    [InlineData("iso-timber", "iso-gable-roof", "iso-timber-portal")]
    [InlineData("iso-fields", "iso-cornfield", "iso-haystack")]
    [InlineData("iso-furniture", "iso-tavern-table", "iso-barrel")]
    [InlineData("iso-archives", "iso-bookshelf", "iso-open-grimoire")]
    [InlineData("textures-water", "ocean", "river")]
    [InlineData("textures-volcanic", "volcano", "lava")]
    public void RelatedEntriesStayTogether(string id, string a, string b)
    {
        var pack = Assert.Single(BuiltInPacks.Read(Assets), p => p.Id == id);
        Assert.Contains(a, pack.Stamps.Concat(pack.Textures));
        Assert.Contains(b, pack.Stamps.Concat(pack.Textures));
    }

    [Theory]
    [InlineData(5, "maritime-fleet")]
    [InlineData(6, "regional-bastions")]
    [InlineData(7, "dark-sites")]
    [InlineData(8, "regional-biomes")]
    [InlineData(9, "world-wonders")]
    [InlineData(10, "world-frontiers")]
    [InlineData(11, "nile-kingdoms")]
    [InlineData(12, "aegean-cities")]
    [InlineData(13, "silk-road")]
    [InlineData(14, "island-shoguns")]
    [InlineData(15, "guild-streets")]
    [InlineData(16, "royal-quarter")]
    [InlineData(17, "alpine-hamlets")]
    [InlineData(18, "delta-villages")]
    [InlineData(19, "zh-night")]
    [InlineData(20, "zh-blight")]
    [InlineData(21, "zh-fey")]
    [InlineData(22, "zh-bloom")]
    [InlineData(23, "zh-star")]
    [InlineData(24, "zh-gate")]
    [InlineData(25, "zh-des")]
    [InlineData(26, "zh-rift")]
    [InlineData(27, "zh-quest")]
    [InlineData(28, "zh-wild")]
    [InlineData(29, "alpine")]
    [InlineData(30, "geology")]
    [InlineData(31, "broadleaf")]
    [InlineData(32, "woodlands")]
    [InlineData(33, "waterways")]
    [InlineData(34, "wetlands")]
    [InlineData(35, "drylands")]
    [InlineData(36, "polar")]
    [InlineData(37, "shores")]
    [InlineData(38, "islands")]
    [InlineData(39, "rail-stations")]
    [InlineData(40, "rail-engines")]
    [InlineData(41, "viaducts")]
    [InlineData(42, "highways")]
    [InlineData(43, "fluvial")]
    [InlineData(44, "farming")]
    [InlineData(45, "mines")]
    [InlineData(46, "airports")]
    [InlineData(47, "standards")]
    [InlineData(48, "regalia")]
    public void IllustratedSheetKeepsUniqueUnclippedStampsAndDocumentedSource(int series, string id)
    {
        var pack = Assert.Single(BuiltInPacks.Read(Assets), p => p.Id == id);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Assets, $"zh-{series}.json")));
        var entries = doc.RootElement.EnumerateArray().ToArray();
        Assert.Equal(16, entries.Length);
        Assert.Equal(pack.Stamps, entries.Select(e => e.GetProperty("id").GetString()));
        Assert.Single(entries.Select(e => e.GetProperty("sourceSha256").GetString()).Distinct());
        var hashes = new HashSet<string>();
        foreach (var entry in entries)
        {
            string stamp = entry.GetProperty("id").GetString()!;
            var docName = series switch
            {
                < 9 => "ARTWORK", <= 18 => "ART_09_18", <= 28 => "ART_19_28", <= 38 => "ART_29_38", _ => "ART_39_48"
            };
            Assert.Equal($"docs/{docName}.md#{series}", entry.GetProperty("source").GetString());
            Assert.Matches("^[0-9a-f]{64}$", entry.GetProperty("sourceSha256").GetString()!);
            var rect = entry.GetProperty("sourceBounds").EnumerateArray().Select(n => n.GetInt32()).ToArray();
            byte[] bytes = File.ReadAllBytes(Path.Combine(Assets, "stamps", stamp + ".png"));
            string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            Assert.Equal(hash, entry.GetProperty("sha256").GetString());
            Assert.True(hashes.Add(hash), stamp);
            using var image = SKBitmap.Decode(bytes);
            Assert.Equal((rect[2], rect[3]), (image.Width, image.Height));
            Assert.Equal((entry.GetProperty("width").GetInt32(), entry.GetProperty("height").GetInt32()),
                (image.Width, image.Height));

            // The original alpha channel contains a faint 1–4/255 fringe.
            // Require a clear two-pixel gutter on every side of the artwork.
            Assert.Equal(4, image.BytesPerPixel);
            int visible = 0;
            for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                {
                    byte alpha = image.GetPixelSpan()[y * image.RowBytes + x * 4 + 3];
                    if (alpha >= 128) visible++;
                    if (x < 2 || y < 2 || x >= image.Width - 2 || y >= image.Height - 2)
                        Assert.True(alpha <= (series < 9 ? 4 : 16), $"{stamp} touches the edge at {x},{y}");
                }
            Assert.InRange((double)visible / (image.Width * image.Height), .12, .86);
        }
    }

    [Theory]
    [InlineData("zh-1.json", "id", "zh-ridge")]
    [InlineData("zh-1.json", "id", "../escape")]
    [InlineData("zh-1.json", "id", "zh-unclassified")]
    [InlineData("textures.json", "rendererKey", "forest")]
    [InlineData("textures.json", "rendererKey", "")]
    public void RejectsAmbiguousOrInvalidEntriesInOfficialCatalogs(string file, string field, string value)
    {
        var copy = Directory.CreateTempSubdirectory("AtlasCatalog-");
        try
        {
            foreach (var f in Directory.EnumerateFiles(Assets, "*.json"))
                File.Copy(f, Path.Combine(copy.FullName, Path.GetFileName(f)));
            File.WriteAllText(Path.Combine(copy.FullName, "private.json"), "Not a built-in catalog");
            Assert.Equal(67, BuiltInPacks.Read(copy.FullName).Count);
            string path = Path.Combine(copy.FullName, file);
            var catalog = JsonNode.Parse(File.ReadAllBytes(path))!.AsArray();
            catalog[0]![field] = value;
            File.WriteAllText(path, catalog.ToJsonString());
            Assert.Throws<InvalidDataException>(() => BuiltInPacks.Read(copy.FullName));
        }
        finally { copy.Delete(true); }
    }
}
