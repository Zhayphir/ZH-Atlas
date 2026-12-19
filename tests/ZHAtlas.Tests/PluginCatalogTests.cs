using System.Text.Json;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class PluginCatalogTests : IDisposable
{
    readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ZHAtlasCatalog-");
    string Settings => Path.Combine(folder.FullName, "disabled.json");
    public void Dispose() => folder.Delete(recursive: true);

    PluginCatalog Open(bool english = false) => new(folder.FullName,
    [
        new("forest", "Forêts anciennes", "Ancient forests", "Végétation", "Plants",
            "ZH Bois", ["oak", "fir"], ["grass"]),
        new("garden", "Jardin", "Garden", "Végétation", "Plants",
            "ZH Cité", ["oak", "pine"], ["grass", "earth"]),
        new("town", "Cités", "Cities", "Bâtiments", "Buildings",
            "ZH Cité", ["chapel"], [])
    ], english);

    static ResourcePack Pack(PluginCatalog catalog, string id) => Assert.Single(catalog.Packs, p => p.Id == id);

    static string Add(Map map, string label, string color)
    {
        string svg = $"""<svg xmlns="http://www.w3.org/2000/svg" width="8" height="8"><rect width="8" height="8" fill="{color}"/></svg>""";
        byte[] png = SafeSvg.Rasterize(System.Text.Encoding.UTF8.GetBytes(svg));
        string id = AtlasFile.Add(map, png, label);
        map.Catalog[id] = new(Author: "Noémie", Tags: "boréal, végétal");
        return id;
    }

    PluginPack Install(PluginCatalog catalog, Map map, string name, string category = "")
    {
        string path = Path.Combine(folder.FullName, $"{Guid.NewGuid():N}.zhpack");
        AtlasFile.SavePack(path, map);
        return catalog.Store.InstallPack(path, name, category);
    }

    [Fact]
    public void SearchIgnoresCaseAndAccentsAndCombinesMetadataCategoryOriginAndState()
    {
        var catalog = Open();
        var source = new Map();
        Add(source, "Érable", "#356810");
        string local = Install(catalog, source, "Forêts nordiques", "Végétation").Id;
        catalog.Reload(false);
        Assert.Empty(catalog.Errors);
        Assert.Equal(2, catalog.Filter("   FORETS  ").Count());
        Assert.Equal(3, catalog.Filter("vegetation").Count());
        Assert.Equal(2, catalog.Filter("zh cite").Count());
        foreach (string query in new[] { "forets", "  ERABLE ", "boreal", "NOEMIE" })
            Assert.Equal(local, Assert.Single(catalog.Filter(query, "VÉGÉTATION",
                PackOrigin.Personal, PackState.Enabled)).Id);
        Assert.Empty(catalog.Filter("erable", "Bâtiments"));
        Assert.Empty(catalog.Filter("erable", origin: PackOrigin.Bundled));
        catalog.SetEnabled([Pack(catalog, local)], false);
        Assert.Empty(catalog.Filter("forets", "Végétation", PackOrigin.Personal, PackState.Enabled));
        Assert.Equal(local, Assert.Single(catalog.Filter("forets", "Végétation",
            PackOrigin.Personal, PackState.Disabled)).Id);
        Assert.Equal("forest", Assert.Single(catalog.Filter("forets", "Végétation",
            PackOrigin.Bundled, PackState.Enabled)).Id);
    }

    [Fact]
    public void TranslatedStampAndTextureTitlesParticipateInSearch()
    {
        var catalog = Open();
        static string Title(string id) => id switch { "fir" => "Épicéa", "earth" => "Terre brûlée", _ => id };
        Assert.Equal("forest", Assert.Single(catalog.Filter("epicea", title: Title)).Id);
        Assert.Equal("garden", Assert.Single(catalog.Filter("BRULEE", title: Title)).Id);
        Assert.Equal(3, Pack(catalog, "forest").Count);
        Assert.Equal(4, Pack(catalog, "garden").Count);
        Assert.Empty(catalog.Filter("BRULEE", "Bâtiments", title: Title));
    }

    [Fact]
    public void MultipleSelectionsPersistByStableIdsAcrossRestartRenameAndLanguageChange()
    {
        var catalog = Open();
        var source = new Map();
        string stamp = Add(source, "Érable", "#356810");
        string local = Install(catalog, source, "Mes érables").Id;
        catalog.Reload(false);
        Assert.Equal("Personnel", Pack(catalog, local).Category);
        var forest = Pack(catalog, "forest");
        catalog.SetEnabled([forest, Pack(catalog, local), forest], false);
        Assert.Equal(new[] { "forest", local }, JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(Settings)));
        catalog.Store.Update(local, "Mon jardin", "");
        var english = Open(english: true);
        Assert.Equal("Ancient forests", Pack(english, "forest").Name);
        Assert.Equal("Plants", Pack(english, "forest").Category);
        Assert.Equal("Personal", Pack(english, local).Category);
        Assert.Equal("Mon jardin", Pack(english, local).Name);
        Assert.False(english.Available("fir"));
        Assert.False(english.Available(stamp));
        Assert.True(english.Available("pine"));
        english.SetEnabled(english.Filter("", state: PackState.Disabled), true);
        catalog.Reload(false);
        Assert.Equal("Forêts anciennes", Pack(catalog, "forest").Name);
        Assert.All(catalog.Packs, p => Assert.True(catalog.Enabled(p)));
        Assert.True(catalog.Available(stamp));
        Assert.Empty(catalog.Errors);
    }

    [Fact]
    public void SharedStampAndTextureRemainAvailableWhileAnyOwnerIsEnabled()
    {
        var catalog = Open();
        var forest = Pack(catalog, "forest");
        var garden = Pack(catalog, "garden");
        catalog.SetEnabled([forest], false);
        foreach (string id in new[] { "oak", "grass" })
        {
            Assert.True(catalog.Available(id));
            Assert.Same(garden, catalog.FindActive(id));
        }
        Assert.False(catalog.Available("fir"));
        catalog.SetEnabled([garden], false);
        Assert.False(catalog.Available("oak"));
        Assert.False(catalog.Available("grass"));
        Assert.Null(catalog.FindActive("grass"));
        catalog.SetEnabled([forest], true);
        Assert.Same(forest, catalog.FindActive("grass"));
        Assert.True(catalog.Available("project-only"));
        Assert.Null(catalog.FindActive("project-only"));
    }

    [Fact]
    public void SharedLocalImageUsesRemainingOwnerAfterDisableAndRemoval()
    {
        var catalog = Open();
        Map map = new();
        string common = Add(map, "Érable", "#356810");
        string first = Install(catalog, map, "A").Id;
        string extra = Add(map, "Noyer", "#236482");
        string second = Install(catalog, map, "B").Id;
        catalog.Reload(false);
        catalog.SetEnabled([Pack(catalog, second)], false);
        Assert.Equal(first, catalog.FindActive(common)?.Id);
        Assert.False(catalog.Available(extra));
        catalog.SetEnabled([Pack(catalog, first)], false);
        Assert.False(catalog.Available(common));
        catalog.SetEnabled([Pack(catalog, second)], true);
        Assert.Equal(second, catalog.FindActive(common)?.Id);
        Assert.True(catalog.Store.Remove(first));
        var reopened = Open();
        Assert.Empty(reopened.Errors);
        Assert.DoesNotContain(reopened.Packs, p => p.Id == first);
        Assert.Equal(second, reopened.FindActive(common)?.Id);
        Assert.True(reopened.Available(extra));
        Assert.Equal(map.Assets[common], reopened.Store.LoadAsset(second, common).Bytes);
    }

    [Fact]
    public void TwoOpenCatalogsMergeIndependentEditsAndPreserveUnknownPreferences()
    {
        File.WriteAllText(Settings, """["future-pack"]""");
        var first = Open();
        var second = Open(english: true);
        first.SetEnabled([Pack(first, "town")], false);
        second.SetEnabled([Pack(second, "forest")], false);
        Assert.Equal(new[] { "forest", "future-pack", "town" },
            JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(Settings)));
        first.SetEnabled([Pack(first, "town")], true);
        second.Reload(true);
        Assert.Equal("forest", Assert.Single(second.Filter("", state: PackState.Disabled)).Id);
        Assert.Equal(new[] { "forest", "future-pack" },
            JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(Settings)));
    }

    [Fact]
    public void EmptyOrUnknownSelectionsNeverPartiallyChangeState()
    {
        var catalog = Open();
        catalog.SetEnabled([], false);
        Assert.False(File.Exists(Settings));
        var town = Pack(catalog, "town");
        Assert.Throws<ArgumentException>(() => catalog.SetEnabled([town, town with { Id = "removed" }], false));
        Assert.True(catalog.Enabled(town));
        Assert.False(File.Exists(Settings));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[\"forest\",\"  \"]")]
    [InlineData("[123]")]
    public void CorruptSettingsAreReportedAndNeverOverwritten(string damaged)
    {
        var catalog = Open();
        catalog.SetEnabled([Pack(catalog, "forest")], false);
        File.WriteAllText(Settings, damaged);
        byte[] original = File.ReadAllBytes(Settings);
        catalog.Reload(true);
        Assert.Equal("disabled.json", Assert.Single(catalog.Errors).File);
        Assert.False(catalog.Enabled(Pack(catalog, "forest")));
        Assert.Equal("disabled.json", Assert.Single(Open().Errors).File);
        var failure = Record.Exception(() => catalog.SetEnabled([Pack(catalog, "town")], false));
        Assert.True(failure is InvalidDataException or JsonException);
        Assert.True(catalog.Enabled(Pack(catalog, "town")));
        Assert.Equal(original, File.ReadAllBytes(Settings));
        Assert.Empty(folder.EnumerateFiles("*.tmp"));
    }
}
