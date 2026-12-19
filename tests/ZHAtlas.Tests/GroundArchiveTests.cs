using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class GroundArchiveTests : IDisposable
{
    readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ZHAtlas.Ground-");
    public void Dispose() => folder.Delete(true);
    string FileAt(string name) => Path.Combine(folder.FullName, name);

    static byte[] Png(SKColor color)
    {
        using var image = new SKBitmap(12, 12);
        image.Erase(color);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    static Item Fill(string color, int left = 0, int right = 192) => new()
    {
        Kind = Kind.Paint, Color = color, Size = 0, Clip = Clip.Land, Softness = 0, Roughness = 0,
        Points = [new(left, 0), new(right, 0), new(right, 128), new(left, 128)]
    };

    static Map Scene()
    {
        var map = new Map { Width = 192, Height = 128, Coast = 0 };
        string blue = AtlasFile.Add(map, Png(new SKColor(25, 55, 230)), "Ocean blue");
        map.Layers[0].Items.Add(Fill("#000000") with { Kind = Kind.Land, Clip = Clip.None });
        map.Layers[0].Ground.Add(Fill("#000000") with { Asset = blue });
        map.Layers.Add(new Layer
        {
            Name = "Upper ground",
            Ground =
            [
                Fill("#E42432", 64),
                new Item { Kind = Kind.Erase, Size = 24, Softness = 0, Points = [new(97, 67)] }
            ]
        });
        return map;
    }

    [Fact]
    public void ArchivesPreserveLogOrderPressureTextureAndObjectPaintWithoutCombiningThem()
    {
        var map = Scene();
        var original = new Item
        {
            Kind = Kind.Paint, Asset = "grass", Color = "#334455", Points = [new(2, 4), new(50, 73)],
            TextureScale = 1.6f, TextureOffset = new(8, -28), Angle = -30, Pressure = [.3f, .8f]
        };
        map.Layers[0].Ground.Add(original);
        map.Layers[0].Items.Add(original with { Id = Guid.NewGuid() });
        map.Layers[1].Ground.Add(Fill("#113366") with { Secret = true });
        string file = FileAt("ground.zhatlas");
        AtlasFile.Save(file, map, Png(SKColors.Green));
        var read = AtlasFile.Load(file);
        Assert.Equal(JsonSerializer.Serialize(map.Layers), JsonSerializer.Serialize(read.Layers));
        Assert.Equal(map.Assets.Single().Value, read.Assets.Single().Value);
        Assert.Equal(original.Id, read.Layers[0].Ground[1].Id);
        Assert.NotEqual(original.Id, read.Layers[0].Items[1].Id);
        var clone = read.Copy();
        clone.Layers[0].Ground.Clear();
        clone.Layers[1].Ground.Reverse();
        Assert.Equal(2, read.Layers[0].Ground.Count);
        Assert.Equal(Kind.Paint, read.Layers[1].Ground[0].Kind);
        Assert.True(read.Layers[1].Ground[^1].Secret);
    }

    [Fact]
    public void JournalRejectsNonPaintingFieldsReferencesAndInvalidGeometry()
    {
        var map = Scene();
        var log = map.Layers[0].Ground;
        var entry = log[0];
        void Reject(Item? bad)
        {
            log[0] = bad!;
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
            log[0] = entry;
        }
        AtlasFile.Validate(map);
        Reject(null);
        Reject(entry with { Kind = Kind.Stamp, Size = 23 });
        Reject(entry with { Kind = Kind.Land });
        Reject(entry with { Kind = Kind.MaskHide });
        Reject(entry with { Kind = Kind.Erase }); // Carries an image reference.
        Reject(entry with { Group = Guid.NewGuid() });
        Reject(entry with { Locked = true });
        Reject(entry with { Text = "Unused payload" });
        Reject(entry with { Id = Guid.Empty });
        Reject(entry with { Id = map.Layers[1].Id });
        Reject(entry with { Id = map.Layers[0].Items[0].Id });
        Reject(entry with { Id = map.Layers[1].Ground[1].Id });
        Reject(entry with { Asset = "u-absent" });
        Reject(entry with { Asset = "unknown-material" });
        Reject(entry with { Asset = "../outside" });
        Reject(entry with { Style = PathStyle.Dirt });
        Reject(entry with { Grounding = new() });
        Reject(entry with { HandlesIn = entry.Points, HandlesOut = entry.Points });
        Reject(entry with { Clip = (Clip)93 });
        Reject(entry with { TextureScale = float.NaN });
        Reject(entry with { TextureOffset = new(-16385, 6) });
        Reject(entry with { Softness = 1.1f });
        Reject(entry with { Opacity = float.NaN });
        Reject(entry with { Size = -1 });
        Reject(entry with { Color = "#BAD" });
        Reject(entry with { Points = [] });
        Reject(entry with { Points = [new(0, 1), new(3, 2), new(0, 1)] });
        Reject(entry with { Points = [new(0, 1), new(3, 2), new(float.NaN, 20)] });
        Reject(entry with { Size = 18, Pressure = [.5f] });
        Reject(entry with { Size = 18, Pressure = [1, 0, 1, 1] });
        map.Layers[0].Ground = null!;
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
    }

    [Fact]
    public void ALongConnectedAreaFillRetainsTheHistoricalBrushBudget()
    {
        var map = Scene();
        map.Layers[0].Ground[0] = Fill("#123456") with
        {
            Points = Enumerable.Range(0, 65537).Select(i => new Pt(i % 190, i % 123)).ToArray()
        };
        AtlasFile.Validate(map);
    }

    static void RewriteLayer(string file, Guid id, Action<JsonObject> edit, int version = 2)
    {
        using var zip = ZipFile.Open(file, ZipArchiveMode.Update);
        JsonObject Read(string name)
        {
            using var stream = zip.GetEntry(name)!.Open();
            return JsonNode.Parse(stream)!.AsObject();
        }
        string Replace(string name, JsonObject data)
        {
            zip.GetEntry(name)!.Delete();
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(data);
            using var output = zip.CreateEntry(name).Open();
            output.Write(bytes);
            return Convert.ToHexStringLower(SHA256.HashData(bytes));
        }
        var manifest = Read("manifest.json");
        string name = $"layers/{id:N}.json";
        var layer = Read(name);
        edit(layer);
        manifest["Version"] = version;
        var hashes = manifest["Sha256"]!.AsObject();
        hashes[name] = Replace(name, layer);
        if (version == 1)
        {
            const string history = "worldbuilding/campaign.json";
            zip.GetEntry(history)!.Delete();
            hashes.Remove(history);
        }
        Replace("manifest.json", manifest);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void LegacyArchivesWithoutTheFieldRetainObjectPaintAndErasers(int version)
    {
        var map = new Map();
        map.Layers[0].Items = [Fill("#654321"), Fill("#000000") with { Kind = Kind.Erase }];
        string file = FileAt("legacy.zhatlas");
        AtlasFile.Save(file, map, Png(SKColors.Blue));
        RewriteLayer(file, map.Layers[0].Id, layer => layer.Remove("Ground"), version);
        var read = AtlasFile.Load(file);
        Assert.Empty(read.Layers[0].Ground);
        Assert.Equal(JsonSerializer.Serialize(map.Layers[0].Items), JsonSerializer.Serialize(read.Layers[0].Items));
    }

    [Theory]
    [InlineData("null-log")]
    [InlineData("not-paint")]
    [InlineData("missing-image")]
    [InlineData("missing-id")]
    [InlineData("duplicate")]
    public void ACorrectChecksumCannotBypassLogValidation(string problem)
    {
        var map = Scene();
        string file = FileAt("invalid.zhatlas");
        AtlasFile.Save(file, map, Png(SKColors.Blue));
        RewriteLayer(file, map.Layers[0].Id, layer =>
        {
            var item = layer["Ground"]![0]!;
            switch (problem)
            {
                case "null-log": layer["Ground"] = null; break;
                case "not-paint": item["Kind"] = (int)Kind.Land; break;
                case "missing-image": item["Asset"] = "u-absent"; break;
                case "missing-id": item.AsObject().Remove("Id"); break;
                case "duplicate": item["Id"] = map.Layers[1].Ground[0].Id; break;
            }
        });
        var exception = Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file));
        Assert.DoesNotContain("Integrity failure", exception.Message);
    }

    [Fact]
    public void ProjectionFiltersHiddenGroundAndItsImagesEvenAfterDeletingAPrivateRecord()
    {
        var map = Scene();
        string blue = map.Assets.Single().Key;
        string green = AtlasFile.Add(map, Png(SKColors.Green), "Confidential");
        var secret = Fill("#000000") with { Asset = green };
        var hidden = Fill("#000000") with { Asset = green, Secret = true };
        var invisible = Fill("#000000") with { Asset = green, Opacity = 0 };
        map.Layers[1].Ground.AddRange([secret, hidden, invisible]);
        map.Layers.Add(new Layer { Secret = true, Ground = [Fill("#000000") with { Asset = green }] });
        map.Layers.Add(new Layer { Visible = false, Ground = [Fill("#000000") with { Asset = green }] });
        map.World.Add(new("Empire", "Ambre", "", new(10, 10), true, 42));
        map.Campaign.Subjects[secret.Id] = 0;
        map.Brushes.Add(new("Private brush", Kind.Paint, green, "#000000", 24, 1, 0, 0, 0, Clip.Land, false));
        AtlasFile.Validate(map);
        void Player()
        {
            var safe = WorldAtlas.Project(map, true);
            Assert.Equal(2, safe.Layers.Count);
            Assert.Equal(2, safe.Layers[1].Ground.Count);
            Assert.Equal(blue, Assert.Single(safe.Assets).Key);
            Assert.Empty(safe.AssetNames);
            Assert.Empty(safe.Catalog);
            Assert.Empty(safe.Brushes);
            safe.Layers[0].Ground.Clear();
            Assert.Single(map.Layers[0].Ground);
        }
        Player();
        map.Campaign.Year = 41;
        Assert.DoesNotContain(WorldAtlas.Project(map, false).Layers[1].Ground, i => i.Id == secret.Id);
        map.Campaign.Year = 42;
        Assert.Contains(WorldAtlas.Project(map, false).Layers[1].Ground, i => i.Id == secret.Id);
        WorldAtlas.DeleteRecord(map, 0);
        Assert.True(map.Layers[1].Ground.Single(i => i.Id == secret.Id).Secret);
        Player();
        AtlasFile.Validate(map);
    }

    static SKBitmap ReadPng(ZipArchive zip, string entry)
    {
        using var stream = zip.GetEntry(entry)!.Open();
        return SKBitmap.Decode(stream);
    }

    static SKBitmap EmbeddedPng(XElement node)
    {
        string uri = node.Attributes().Single(a => a.Name.LocalName == "href").Value;
        Assert.StartsWith("data:image/png;base64,", uri);
        return SKBitmap.Decode(Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]));
    }

    static void Blue(SKBitmap image, int x, int y)
    {
        var pixel = image.GetPixel(x, y);
        Assert.True(pixel.Blue > pixel.Red + 90, $"Expected blue at {x},{y}, got {pixel}");
    }
    static void Red(SKBitmap image, int x, int y)
    {
        var pixel = image.GetPixel(x, y);
        Assert.True(pixel.Red > pixel.Blue + 90, $"Expected red at {x},{y}, got {pixel}");
    }

    [Fact]
    public void PngAndTileExportUseTheSameGroundAndExcludePlayerSecrets()
    {
        var map = Scene();
        map.Layers[1].Ground.Add(Fill("#10EE12") with { Secret = true });
        var o = new Options(1152, 768, Player: true);
        var png = FileAt("public.png");
        var file = FileAt("tiles.zip");
        Exporter.Save(png, map, o);
        Exporter.SaveArchive(file, map, o, false);
        using var full = SKBitmap.Decode(png);
        Blue(full, 120, 360);
        Blue(full, 582, 402);
        Red(full, 880, 360);
        using var zip = ZipFile.OpenRead(file);
        using var a = ReadPng(zip, "x00000-y00000.png");
        using var b = ReadPng(zip, "x01024-y00000.png");
        Assert.Equal(1024, a.Width);
        Assert.Equal(128, b.Width);
        for (int y = 0; y < full.Height; y++)
        {
            var row = full.GetPixelSpan().Slice(y * full.RowBytes, full.RowBytes);
            Assert.True(row[..a.RowBytes].SequenceEqual(a.GetPixelSpan().Slice(y * a.RowBytes, a.RowBytes)));
            Assert.True(row[a.RowBytes..].SequenceEqual(b.GetPixelSpan().Slice(y * b.RowBytes, b.RowBytes)));
        }
    }

    [Fact]
    public void IndividualLayerPngsRetainAllCoastsButOnlyTheirOwnGround()
    {
        var map = Scene();
        map.Layers.Add(new Layer { Secret = true, Ground = [Fill("#112233")] });
        var file = FileAt("layers.zip");
        Exporter.SaveArchive(file, map, new Options(192, 128, Player: true), true);
        using var zip = ZipFile.OpenRead(file);
        Assert.Equal(2, zip.Entries.Count);
        using var lower = ReadPng(zip, "layer-0001.png");
        using var upper = ReadPng(zip, "layer-0002.png");
        Blue(lower, 22, 60);
        Blue(lower, 150, 60);
        Red(upper, 150, 60);
        using var baseline = SKBitmap.Decode(Exporter.Preview(new Map
        {
            Width = 192, Height = 128, Coast = 0,
            Layers = [map.Layers[0] with { Ground = [] }]
        }, 192));
        Assert.Equal(baseline.GetPixel(22, 60), upper.GetPixel(22, 60));
        Assert.Equal(baseline.GetPixel(97, 67), upper.GetPixel(97, 67));
    }

    [Fact]
    public void SvgContainsOneGroundBackdropEvenWithLaterRasterAndVectorRuns()
    {
        var map = Scene();
        map.Layers[0].Items.Add(new Item { Kind = Kind.Line, Points = [new(4, 22), new(178, 22)], Size = 3, Smooth = false });
        map.Layers[1].Items.Add(new Item { Kind = Kind.Paint, Color = "#8899AA", Points = [new(42, 77)], Size = 12, Softness = 0 });
        var file = FileAt("map.svg");
        Exporter.Save(file, map, new(192, 128));
        var doc = XDocument.Load(file);
        Assert.Contains(doc.Descendants(), e => e.Name.LocalName == "path");
        var images = doc.Descendants().Where(e => e.Name.LocalName == "image").ToList();
        Assert.Equal(2, images.Count);
        using var baseLayer = EmbeddedPng(images[0]);
        using var details = EmbeddedPng(images[1]);
        Blue(baseLayer, 22, 77);
        Red(baseLayer, 150, 77);
        Assert.Equal(0, details.GetPixel(150, 77).Alpha);
        Assert.Equal(255, details.GetPixel(42, 77).Alpha);
        map.Layers[1].Ground.Add(Fill("#16FC00") with { Secret = true });
        Exporter.Save(file, map, new(192, 128, Player: true));
        var flattened = Assert.Single(XDocument.Load(file).Root!.Elements());
        Assert.Equal("image", flattened.Name.LocalName);
        using var publicView = EmbeddedPng(flattened);
        Red(publicView, 150, 77);
        Blue(publicView, 97, 67);
    }
}
