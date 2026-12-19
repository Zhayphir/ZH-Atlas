using System.Text.Json.Nodes;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class PluginStoreTests : IDisposable
{
    readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("AtlasPlugins-");
    string Local(string name) => Path.Combine(temp.FullName, name);
    string Root => Local("private library");
    string ObjectPath(string id) => Path.Combine(Root, id + ".zhpack");
    string Descriptor(string id) => Path.Combine(Root, id + ".json");
    public void Dispose() => temp.Delete(true);

    string Image(string name, SKColor color, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(32, 16);
        bitmap.Erase(color);
        using var data = bitmap.Encode(format, 96);
        var file = Local(name);
        File.WriteAllBytes(file, data.ToArray());
        return file;
    }

    [Fact]
    public void OfflineLibraryRetainsSelectedNamesAndImportsAllLocalImageTypes()
    {
        var store = new PluginStore(Root);
        Assert.Empty(store.List().Packs);
        Assert.False(Directory.Exists(Root));
        var a = Image("île.PNG", SKColors.Green);
        var b = Image("tour.JpG", SKColors.Black, SKEncodedImageFormat.Jpeg);
        var c = Image("village.webp", SKColors.Yellow, SKEncodedImageFormat.Webp);
        var d = Local("mont.SvG");
        File.WriteAllText(d, "<svg viewBox='0 0 40 40'><path d='M0 40L20 0L40 40Z'/></svg>");
        var first = store.InstallImages([a, b, c, d, a], "Îles de l’Est", "Région");
        Assert.Matches("^p-[a-f0-9]{64}$", first.Id);
        Assert.Equal(4, first.Assets.Count);
        Assert.All(first.Assets, asset => Assert.Matches("^u-[a-f0-9]{64}$", asset.Id));
        var renamed = store.Update(first.Id, "Îles du Nord", "Cartes / Domaines & lieux");
        Assert.Equal(first.Id, renamed.Id);
        var duplicate = store.InstallImages([d, c, b, a], "Nom ignoré", "Autre");
        Assert.Equal(renamed.Id, duplicate.Id);
        Assert.Equal(renamed.Name, duplicate.Name);
        foreach (var source in new[] { a, b, c, d }) File.Delete(source);
        var reopened = new PluginStore(Root);
        var index = reopened.List();
        Assert.Empty(index.Errors);
        var saved = Assert.Single(index.Packs);
        Assert.Equal("Cartes / Domaines & lieux", saved.Category);
        Assert.Equal(renamed.Name, saved.Name);
        Assert.Equal(4, Directory.GetFiles(Root, "*.zhpack").Length);
        var entry = saved.Assets.Single(e => e.Name == "mont");
        var selected = reopened.LoadAsset(saved.Id, entry.Id);
        Assert.Equal(137, selected.Bytes[0]); // New passive raster, no SVG markup copied.
        var project = new Map();
        Assert.Equal(entry.Id, AtlasFile.Add(project, selected.Bytes, selected.Name));
        Assert.Single(project.Assets);
    }

    [Fact]
    public void LicensedMetadataBelongsToThePackEvenWhenPixelsAreShared()
    {
        string original = Image("rocher.png", SKColors.LightGray);
        var shared = new Map();
        var id = AtlasFile.Import(shared, original);
        var credits = new AssetInfo("A & B", "Source privée", "Printemps", "rock,stone", true, 174, .25f, .82f);
        shared.Catalog[id] = credits;
        var a = Local("Minéraux.zhpack");
        AtlasFile.SavePack(a, shared);
        var other = shared.Copy();
        other.AssetNames[id] = "Falaise";
        other.Catalog[id] = credits with { Author = "Autre auteur" };
        var unique = AtlasFile.Import(other, Image("sable.png", SKColors.Beige));
        var b = Local("Côte.zhpack");
        AtlasFile.SavePack(b, other);
        var store = new PluginStore(Root);
        var first = store.InstallPack(a);
        var second = store.InstallPack(b, "Archipel", "Ressources littorales");
        Assert.Equal("Minéraux", first.Name);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, Directory.GetFiles(Root, "*.zhpack").Length);
        Assert.Equal(first.Id, store.InstallImages([original], "Identique").Id);
        Assert.Throws<InvalidDataException>(() => store.LoadAsset(first.Id, unique));
        File.Delete(a);
        File.Delete(b);
        var entry = store.LoadAsset(first.Id, id);
        Assert.Equal(credits, entry.Info);
        Assert.Equal("rocher", entry.Name);
        Assert.Equal("Falaise", store.LoadAsset(second.Id, id).Name);
        Assert.Equal("Autre auteur", store.LoadAsset(second.Id, id).Info.Author);
        Assert.True(store.Remove(second.Id));
        Assert.False(store.Remove(second.Id));
        Assert.False(File.Exists(ObjectPath(unique)));
        Assert.True(File.Exists(ObjectPath(id)));
        Assert.Equal(entry.Bytes, store.LoadAsset(first.Id, id).Bytes);
        Assert.True(store.Remove(first.Id));
        Assert.Empty(Directory.GetFiles(Root));
        Assert.True(File.Exists(original));
    }

    [Fact]
    public void AccessIsLazyAndReinstallationRepairsAnInvalidSharedObject()
    {
        var first = Image("A.png", SKColors.LightGreen);
        var second = Image("B.png", SKColors.DarkGreen);
        var store = new PluginStore(Root);
        var pack = store.InstallImages([first, second], "Forêts");
        var a = pack.Assets[0].Id;
        var b = pack.Assets[1].Id;
        using (var locked = new FileStream(ObjectPath(b), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Single(store.List().Packs);
            Assert.Equal(File.ReadAllBytes(first), store.LoadAsset(pack.Id, a).Bytes);
        }
        // Substituting another valid pack is not enough. The requested digest must match.
        File.Copy(ObjectPath(a), ObjectPath(b), true);
        Assert.Throws<InvalidDataException>(() => store.LoadAsset(pack.Id, b));
        var repaired = store.InstallImages([second, first], "Autre");
        Assert.Equal("Forêts", repaired.Name);
        Assert.Equal(File.ReadAllBytes(second), store.LoadAsset(pack.Id, b).Bytes);
        File.Delete(ObjectPath(b));
        Assert.Single(store.List().Errors);
        Assert.Equal(a, store.LoadAsset(pack.Id, a).Id);
        Assert.Throws<FileNotFoundException>(() => store.LoadAsset(pack.Id, b));
    }

    [Fact]
    public void AFailedBatchRollsBackOnlyNewCopies()
    {
        var original = Image("first.png", SKColors.Blue);
        var second = Image("second.png", SKColors.Green);
        var store = new PluginStore(Root);
        var pack = store.InstallImages([original], "En place");
        string bad = Local("bad.svg");
        File.WriteAllText(bad, "<svg viewBox='0 0 64 64'><script/></svg>");
        Assert.Throws<InvalidDataException>(() => store.InstallImages([original, second, bad], "Invalide"));
        Assert.Throws<InvalidDataException>(() => store.InstallImages([], "Vide"));
        Assert.Throws<InvalidDataException>(() => store.InstallImages([original], "  "));
        Assert.Throws<InvalidDataException>(() => store.InstallImages([Local("code.dll")], "Code"));
        File.WriteAllText(Local("truncated.zhpack"), "bad");
        Assert.Throws<InvalidDataException>(() => store.InstallPack(Local("truncated.zhpack")));
        Assert.Equal(2, Directory.GetFiles(Root).Length);
        Assert.Equal(pack.Id, Assert.Single(store.List().Packs).Id);
        Assert.Equal(File.ReadAllBytes(original), store.LoadAsset(pack.Id, pack.Assets[0].Id).Bytes);
        Assert.True(File.Exists(second));
        Assert.True(File.Exists(bad));
    }

    [Fact]
    public void BrokenDescriptorsAreIsolatedAndCannotRedirectReadsOrDeletes()
    {
        var store = new PluginStore(Root);
        var good = store.InstallImages([Image("healthy.png", SKColors.Green)], "Valide");
        var other = Image("broken.png", SKColors.Magenta);
        var bad = store.InstallImages([other], "Endommagé");
        var json = JsonNode.Parse(File.ReadAllBytes(Descriptor(bad.Id)))!;
        json["Pack"]!["Assets"]![0]!["Id"] = "../healthy.png";
        File.WriteAllText(Descriptor(bad.Id), json.ToJsonString());
        var index = store.List();
        Assert.Equal(good.Id, Assert.Single(index.Packs).Id);
        Assert.Equal(bad.Id + ".json", Assert.Single(index.Errors).File);
        Assert.Throws<InvalidDataException>(() => store.Remove("../healthy.png"));
        Assert.Throws<InvalidDataException>(() => store.Update("../healthy.png", "Foo", "Bar"));
        Assert.Throws<InvalidDataException>(() => store.LoadAsset(good.Id, "../healthy.png"));
        Assert.Throws<InvalidDataException>(() => store.LoadAsset(bad.Id, bad.Assets[0].Id));
        Assert.True(File.Exists(Local("healthy.png")));
        Assert.Equal(bad.Id, store.InstallImages([other], "Restauré").Id);
        Assert.Empty(store.List().Errors);
        Assert.Equal(2, store.List().Packs.Count);
    }

    [Fact]
    public void ANewerFormatIsNeverSilentlyReplaced()
    {
        var store = new PluginStore(Root);
        var file = Image("jade.png", SKColors.LimeGreen);
        var pack = store.InstallImages([file], "Jade");
        var path = Descriptor(pack.Id);
        var json = JsonNode.Parse(File.ReadAllBytes(path))!;
        json["Version"] = 999;
        var value = json.ToJsonString();
        File.WriteAllText(path, value);
        Assert.Single(store.List().Errors);
        Assert.Throws<NotSupportedException>(() => store.InstallImages([file], "Jade"));
        Assert.Equal(value, File.ReadAllText(path));
    }

    [Fact]
    public void AnUnavailableLibraryDoesNotBreakCatalogInitialization()
    {
        File.WriteAllText(Root, "user file");
        var store = new PluginStore(Root);
        var index = store.List();
        Assert.Empty(index.Packs);
        Assert.Equal(Root, Assert.Single(index.Errors).File);
        Assert.ThrowsAny<IOException>(() => store.InstallImages([Image("tree.png", SKColors.Green)], "Tree"));
        Assert.Equal("user file", File.ReadAllText(Root));
    }

    [Fact]
    public void SourcesMustBeLocalAndAnUnrelatedLockFileIsNotRemoved()
    {
        var store = new PluginStore(Root);
        Assert.Throws<InvalidDataException>(() => new PluginStore(@"\\invalid.example\share\images"));
        Assert.Throws<InvalidDataException>(() => store.InstallPack(@"\\invalid.example\share\pack.zhpack"));
        Assert.Throws<InvalidDataException>(() => store.InstallImages(["https://example.invalid/icon.png"], "Web"));
        Directory.CreateDirectory(Root);
        string path = Path.Combine(Root, ".plugin-store.lock");
        File.WriteAllText(path, "occupied");
        Assert.ThrowsAny<IOException>(() => store.InstallImages([Image("tree.png", SKColors.LightGreen)], "Trees"));
        Assert.Equal("occupied", File.ReadAllText(path));
    }
}
