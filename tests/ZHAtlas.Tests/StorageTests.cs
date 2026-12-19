using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class StorageTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ZHAtlas.Tests-");
    private string FileInTest(string name) => Path.Combine(folder.FullName, name);
    public void Dispose() => folder.Delete(recursive: true);

    private static byte[] Picture(SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(16, 8);
        bitmap.Erase(SKColors.Indigo);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    private static void WriteEntry(ZipArchive zip, string key, byte[] bytes)
    {
        using var output = zip.CreateEntry(key).Open();
        output.Write(bytes);
    }

    private static void ModifyJson(ZipArchive zip, string key, Action<JsonObject> change)
    {
        var entry = zip.GetEntry(key)!;
        JsonObject obj;
        using (var input = entry.Open())
            obj = JsonNode.Parse(input)!.AsObject();
        change(obj);
        entry.Delete();
        WriteEntry(zip, key, JsonSerializer.SerializeToUtf8Bytes(obj));
    }

    [Fact]
    public void RoundTripPreservesEditableLayersGeometryPrivateNotesAndEmbeddedAssets()
    {
        string file = FileInTest("Un royaume égaré.zhatlas");
        string source = FileInTest("Étoile.png");
        var pixels = Picture();
        File.WriteAllBytes(source, pixels);
        Map map = new() { Width = 1920, Height = 1080, Grid = GridKind.HexFlat };
        var id = AtlasFile.Import(map, source);
        map.Layers[0].Items.Add(new() { Kind = Kind.Land, Points = [new(24, 45), new(250, 60)] });
        map.Layers.Add(new()
        {
            Name = "Forteresses",
            Blend = Blend.Multiply,
            Opacity = .45f,
            Locked = true,
            Items = [new() { Kind = Kind.Stamp, Asset = id, Angle = 12.5f, FlipY = true, Points = [new(150, 50)] }]
        });
        map.World.Add(new("Royaume", "Orée", "Secret du MJ", new(25, 80), true, -123));
        AtlasFile.Save(file, map, pixels);
        File.Delete(source);

        using (var zip = ZipFile.OpenRead(file))
        {
            foreach (var name in new[] { "manifest.json", "project.json", "thumbnail.png", "worldbuilding/entities.json", "worldbuilding/campaign.json",
                                         $"layers/{map.Layers[0].Id:N}.json", $"assets/{id}.img" })
                Assert.NotNull(zip.GetEntry(name));
        }
        var loaded = AtlasFile.Load(file, folder.FullName);
        Assert.Equal(JsonSerializer.Serialize(map), JsonSerializer.Serialize(loaded));
        Assert.Equal(pixels, loaded.Assets[id]);
        Assert.Equal(pixels, AtlasFile.Thumbnail(file));
        loaded.Layers[0].Items.Clear();
        Assert.Single(AtlasFile.Load(file).Layers[0].Items);
    }

    [Fact]
    public void ShippingV1MapMigratesAndV2NeverIgnoresMissingCampaign()
    {
        var old = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/Descordia.zhatlas"));
        var map = AtlasFile.Load(old);
        using (var file = ZipFile.OpenRead(old))
        using (var manifest = file.GetEntry("manifest.json")!.Open())
            Assert.Equal(1, JsonNode.Parse(manifest)!["Version"]!.GetValue<int>());
        Assert.NotEmpty(map.Layers);
        Assert.Empty(map.Campaign.Fog);
        var upgraded = FileInTest("modern.zhatlas");
        AtlasFile.Save(upgraded, map, Picture());
        Assert.Equal(JsonSerializer.Serialize(map), JsonSerializer.Serialize(AtlasFile.Load(upgraded)));
        using (var file = ZipFile.Open(upgraded, ZipArchiveMode.Update))
        {
            file.GetEntry("worldbuilding/campaign.json")!.Delete();
            ModifyJson(file, "manifest.json", n => n["Sha256"]!.AsObject().Remove("worldbuilding/campaign.json"));
        }
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(upgraded));
    }

    [Fact]
    public void SelectedPackContainsOnlyCheckedAssetsAndTheirMetadata()
    {
        var map = new Map();
        string first = AtlasFile.Add(map, Picture(), "Cité");
        string second = AtlasFile.Add(map, Picture(SKEncodedImageFormat.Jpeg), "Secret");
        map.Catalog[first] = new("Workshop", "private", "Cities");
        map.Catalog[second] = new("Secret author");
        string file = FileInTest("one.zhpack");
        AtlasFile.SavePack(file, map, [first, first]);
        var target = new Map();
        Assert.Equal(1, AtlasFile.LoadPack(file, target));
        Assert.Equal("Cité", Assert.Single(target.AssetNames).Value);
        Assert.Equal("Workshop", Assert.Single(target.Catalog).Value.Author);
        Assert.False(target.Assets.ContainsKey(second));
        Assert.Throws<InvalidDataException>(() => AtlasFile.SavePack(file, map, []));
        Assert.Equal(2, map.Assets.Count);
    }

    [Fact]
    public void FolderAndFiltersAreUndoableAndValidated()
    {
        var map = new Map();
        var vm = new ZHAtlas.Editor.Session(); vm.Open(map);
        vm.Edit(() => { vm.Layer.Folder = "Terrain"; vm.Layer.Brightness = .5f; vm.Layer.Saturation = .3f; vm.Layer.Sepia = 1; });
        vm.Undo(); Assert.Equal("", vm.Layer.Folder); Assert.Equal(1, vm.Layer.Brightness);
        vm.Redo();
        string file = FileInTest("folder.zhatlas");
        AtlasFile.Save(file, vm.Document, Picture());
        var layer = AtlasFile.Load(file).Layers.Single();
        Assert.Equal("Terrain", layer.Folder);
        Assert.Equal(.3f, layer.Saturation);
        vm.Layer.Sepia = 1.01f;
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(vm.Document));
    }

    [Fact]
    public void NamedSnapshotsKeepUnsavedStateAndNeverOverwriteTheirParent()
    {
        string project = FileInTest("parent.zhatlas");
        var map = new Map { Name = "Original" };
        var png = Picture(); AtlasFile.Save(project, map, png);
        map.Name = "Unsaved changes";
        var one = Snapshots.Save(project, "Act I", map, png);
        var two = Snapshots.Save(project, "Act I", map, png);
        Assert.NotEqual(one, two); Assert.Equal(2, Snapshots.List(project).Length);
        Assert.Equal("Original", AtlasFile.Load(project).Name);
        Assert.Equal("Unsaved changes", AtlasFile.Load(one).Name);
        Assert.Throws<InvalidDataException>(() => Snapshots.Save(project, "../test", map, png));
    }

    [Fact]
    public void ReplacingAProjectBacksUpThePreviousVersionAndRejectsInvalidEdits()
    {
        string file = FileInTest("local.zhatlas");
        Map map = new() { Name = "Ancienne version" };
        var png = Picture();
        AtlasFile.Save(file, map, png);
        map.Name = "Nouvelle version";
        AtlasFile.Save(file, map, png);
        map.Height = -1;
        Assert.Throws<InvalidDataException>(() => AtlasFile.Save(file, map, png));
        Assert.Equal("Nouvelle version", AtlasFile.Load(file).Name);
        Assert.Equal("Ancienne version", AtlasFile.Load(file + ".bak").Name);
        Assert.Empty(folder.GetFiles("*.tmp"));
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public void LocalImportsAreDeduplicatedByDataAndSurvivePackTransfer(SKEncodedImageFormat format)
    {
        Map source = new(), target = new();
        byte[] content = Picture(format);
        var file = FileInTest("image." + format);
        var copy = FileInTest("copy." + format);
        File.WriteAllBytes(file, content);
        File.WriteAllBytes(copy, content);
        string id = AtlasFile.Import(source, file);
        Assert.Equal(id, AtlasFile.Import(source, copy));
        Assert.Equal("image", source.AssetNames[id]);
        Assert.Equal(128L, AtlasFile.CheckImage(content));
        var pack = FileInTest("local.zhpack");
        AtlasFile.SavePack(pack, source);
        Assert.Equal(1, AtlasFile.LoadPack(pack, target));
        Assert.Equal(0, AtlasFile.LoadPack(pack, target));
        Assert.Single(target.Assets);
        Assert.Equal(content, target.Assets[id]);
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(pack));
    }

    [Fact]
    public void InvalidImagesLeaveCatalogUntouched()
    {
        var file = FileInTest("faux.png");
        var map = new Map();
        File.WriteAllText(file, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
        Assert.Throws<InvalidDataException>(() => AtlasFile.Import(map, file));
        Assert.Empty(map.Assets);
        Assert.Empty(map.AssetNames);
    }

    [Fact]
    public void ACorruptSecondAssetRollsBackTheWholePackEvenWithMatchingChecksums()
    {
        var image = Picture();
        byte[] broken = [1, 2, 3];
        string Key(byte[] data) => "u-" + Convert.ToHexStringLower(SHA256.HashData(data));
        var bytes = new Dictionary<string, byte[]>
        {
            ["catalog.json"] = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
            { [Key(image)] = "Arbre", [Key(broken)] = "Pont" }),
            [$"assets/{Key(image)}.img"] = image,
            [$"assets/{Key(broken)}.img"] = broken
        };
        string file = FileInTest("invalide.zhpack");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
        {
            var manifest = new
            {
                Type = "zhpack",
                Version = 1,
                Sha256 = bytes.ToDictionary(p => p.Key, p => Convert.ToHexStringLower(SHA256.HashData(p.Value)))
            };
            WriteEntry(zip, "manifest.json", JsonSerializer.SerializeToUtf8Bytes(manifest));
            foreach (var pair in bytes) WriteEntry(zip, pair.Key, pair.Value);
        }
        var target = new Map();
        Assert.Throws<InvalidDataException>(() => AtlasFile.LoadPack(file, target));
        Assert.Empty(target.Assets);
        Assert.Empty(target.AssetNames);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void UnknownVersionsAreRejected(int version)
    {
        var file = FileInTest("version.zhatlas");
        AtlasFile.Save(file, new Map(), Picture());
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Update))
            ModifyJson(zip, "manifest.json", obj => obj["Version"] = version);
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file));
    }

    [Theory]
    [InlineData("../outside.json")]
    [InlineData("layers/../../outside.json")]
    [InlineData(@".\outside.json")]
    [InlineData("C:/outside.json")]
    [InlineData("/outside.json")]
    [InlineData("assets/tile.img:other")]
    [InlineData("assets/code.exe")]
    [InlineData("manifest.json")]
    public void InvalidPathsAndDuplicateEntriesAreRejected(string name)
    {
        string file = FileInTest("archive.zhatlas");
        AtlasFile.Save(file, new Map(), Picture());
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Update))
            WriteEntry(zip, name, [0]);
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file));
        Assert.Single(folder.GetFiles());
    }

    [Fact]
    public void ChecksumDetectsAValidButTamperedJsonObject()
    {
        string file = FileInTest("tamper.zhatlas");
        AtlasFile.Save(file, new Map(), Picture());
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Update))
            ModifyJson(zip, "project.json", obj => obj["Document"]!["Name"] = "Autre carte");
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file));
    }

    [Fact]
    public void RejectsOversizedUncompressedEntriesBeforeMaterializingThem()
    {
        string file = FileInTest("limite.zhatlas");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
        using (var entry = zip.CreateEntry("project.json", CompressionLevel.Fastest).Open())
        {
            byte[] block = new byte[1024 * 1024];
            for (int i = 0; i < 64; i++) entry.Write(block);
            entry.WriteByte(0);
        }
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file));
    }

    [Fact]
    public void ATruncatedArchiveDoesNotReplaceTheOriginal()
    {
        string file = FileInTest("truncated.zhatlas");
        File.WriteAllBytes(file, "PK"u8.ToArray());
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file));
        Assert.Equal(2, new FileInfo(file).Length);
    }

    [Fact]
    public void ValidationRejectsBadGeometryInvalidReferencesAndRepeatedIds()
    {
        var map = new Map();
        Item value = new() { Kind = Kind.Stamp, Asset = "castle", Points = [new(1, 1)] };
        var layer = map.Layers[0];
        layer.Items = [value, value];
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        foreach (var invalid in new[]
        {
            value with { Points = [] },
            value with { Points = [new(float.NaN, 0)] },
            value with { Opacity = float.PositiveInfinity },
            value with { Asset = "../unsafe" },
            value with { Asset = "u-missing" },
            value with { Kind = Kind.River },
            value with { Kind = (Kind)999 },
            value with { Color = "#FFF" }
        })
        {
            layer.Items = [invalid];
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        }
        layer.Items = [value];
        var file = FileInTest("missing.zhatlas");
        AtlasFile.Save(file, map, Picture());
        Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file, folder.FullName));
    }
}
