using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Export;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class GroundBiomeArchiveTests : IDisposable
{
    readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ZHAtlas.BiomeArchive-");
    public void Dispose() => folder.Delete(true);
    string FileAt(string name) => Path.Combine(folder.FullName, name);

    static readonly BiomeDefinition Dunes = new("bio-dunes", "Sables du nord", "sand", Roughness: .3f, Transition: .72f);
    static readonly BiomeDefinition Private = new("bio-crater", "Soufre secret", "lava", Transition: .5f);
    static Item Biome(string id) => new()
    {
        Kind = Kind.Biome, Asset = id, Size = 64, Clip = Clip.Land,
        Points = [new(96, 64), new(158, 64)]
    };

    static Map Scene()
    {
        var map = new Map { Width = 192, Height = 128, Coast = 0 };
        map.Biomes.AddRange([Dunes, Private]);
        map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Land, Size = 410, Roughness = 0, Points = [new(96, 64)]
        });
        map.Layers.Add(new Layer
        {
            Ground =
            [
                new() { Kind = Kind.Paint, Color = "#315AC2", Clip = Clip.Land, NaturalEdge = .81f,
                    Points = [new(30, 45), new(32, 96)], Size = 53, Pressure = [.5f, 1] },
                Biome(Dunes.Id),
                new() { Kind = Kind.Erase, Clip = Clip.Land, Points = [new(145, 64)], Size = 28, NaturalEdge = .4f }
            ]
        });
        return map;
    }

    static void Save(Map map, string path)
    {
        using var tiny = new SKBitmap(12, 12);
        tiny.Erase(SKColors.Blue);
        using var thumbnail = tiny.Encode(SKEncodedImageFormat.Png, 100);
        AtlasFile.Save(path, map, thumbnail.ToArray());
    }

    [Fact]
    public void NaturalEdgesAndGroundBiomesRoundTripWithoutMigratingArtwork()
    {
        var map = Scene();
        var log = map.Layers[1].Ground;
        log[1] = log[1] with { Smooth = false, Roughness = .75f, Softness = .6f, Opacity = .8f, Color = "#5B3E27" };
        log.Add(log[0] with { Id = Guid.NewGuid(), NaturalEdge = 0 });
        log.Add(log[2] with { Id = Guid.NewGuid(), NaturalEdge = 1 });
        log.Add(log[0] with { Id = Guid.NewGuid(), NaturalEdge = null });
        var old = Biome(Private.Id) with { Angle = 15, Locked = true, Group = Guid.NewGuid() };
        map.Layers[1].Items.Add(old);
        string path = FileAt("mixed.zhatlas");
        Save(map, path);
        var loaded = AtlasFile.Load(path);
        Assert.Equal(JsonSerializer.Serialize(map.Layers), JsonSerializer.Serialize(loaded.Layers));
        Assert.Equal(map.Biomes, loaded.Biomes);
        Assert.Equal(old.Id, Assert.Single(loaded.Layers[1].Items).Id);
        Assert.Null(loaded.Layers[1].Ground[1].NaturalEdge);
        Assert.Equal(0f, loaded.Layers[1].Ground[3].NaturalEdge);
        Assert.Equal(1f, loaded.Layers[1].Ground[4].NaturalEdge);
        Assert.Null(loaded.Layers[1].Ground[5].NaturalEdge);
        using var zip = ZipFile.OpenRead(path);
        using var stream = zip.GetEntry($"layers/{map.Layers[1].Id:N}.json")!.Open();
        var data = JsonNode.Parse(stream)!;
        Assert.False(data["Ground"]![1]!.AsObject().ContainsKey("NaturalEdge"));
        Assert.False(data["Ground"]![5]!.AsObject().ContainsKey("NaturalEdge"));
    }

    [Fact]
    public void OnlyGroundPaintAndErasersAcceptFiniteNaturalEdges()
    {
        var map = Scene();
        var layer = map.Layers[1];
        foreach (var index in new[] { 0, 2 })
        {
            var item = layer.Ground[index];
            foreach (float bad in new[] { -.01f, 1.01f, float.NaN, float.PositiveInfinity })
            {
                layer.Ground[index] = item with { NaturalEdge = bad };
                Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
            }
            layer.Ground[index] = item;
            layer.Items = [item with { Id = Guid.NewGuid(), NaturalEdge = 0 }];
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
            layer.Items.Clear();
        }
        layer.Items = [Biome(Dunes.Id) with { NaturalEdge = .1f }];
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        layer.Items.Clear();
        map.Layers[0].Items[0] = map.Layers[0].Items[0] with { NaturalEdge = 1 };
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
    }

    [Fact]
    public void PresetsKeepPaintAndEraseTransitionsWhileLegacyPresetsStayUnchanged()
    {
        var map = Scene();
        var preset = new BrushPreset("Dune", Kind.Paint, "sand", "#624935", 80, 1, 0, .4f, 0, Clip.Land, false);
        map.Brushes = [preset, preset with { NaturalEdge = .54f }, preset with { Kind = Kind.Erase, Texture = "", NaturalEdge = 1 }];
        string file = FileAt("presets.zhatlas");
        Save(map, file);
        var loaded = AtlasFile.Load(file);
        Assert.Equal(map.Brushes, loaded.Brushes);
        Assert.Empty(WorldAtlas.Project(loaded, true).Brushes);
        foreach (var other in new[] { Kind.Land, Kind.Water, Kind.MaskHide, Kind.MaskReveal })
        {
            map.Brushes[0] = preset with { Kind = other, NaturalEdge = 0 };
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        }
        foreach (float bad in new[] { -.1f, 1.1f, float.NaN, float.NegativeInfinity })
        {
            map.Brushes[0] = preset with { NaturalEdge = bad };
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        }
    }

    [Fact]
    public void GroundBiomeMustReferenceADefinitionAndCarryOnlyStrokeData()
    {
        var map = Scene();
        var layer = map.Layers[1];
        Item b = layer.Ground[1];
        void Reject(Item invalid)
        {
            layer.Ground[1] = invalid;
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
            layer.Ground[1] = b;
        }
        Reject(b with { Id = layer.Ground[0].Id });
        Reject(b with { Id = Guid.Empty });
        Reject(b with { Asset = "bio-lost" });
        Reject(b with { Asset = "u-absent" });
        Reject(b with { Clip = Clip.None });
        Reject(b with { Clip = Clip.Water });
        Reject(b with { Size = .8f });
        Reject(b with { Points = new Pt[65537] });
        Reject(b with { Points = [new(float.NaN, 2)] });
        Reject(b with { Pressure = [.5f, 1f] });
        Reject(b with { HandlesIn = b.Points, HandlesOut = b.Points });
        Reject(b with { Group = Guid.NewGuid() });
        Reject(b with { Locked = true });
        Reject(b with { Text = "metadata" });
        Reject(b with { TextureScale = 2 });
        Reject(b with { TextureOffset = new Pt(1, 2) });
        Reject(b with { Angle = 3 });
        Reject(b with { NaturalEdge = 0 });
        Reject(b with { NaturalEdge = .9f });
        layer.Ground[1] = b with { Size = 1, Points = new Pt[65536], Secret = true };
        AtlasFile.Validate(map);
    }

    [Theory]
    [InlineData(0, "NaturalEdge", 1.1)]
    [InlineData(1, "NaturalEdge", 0)]
    [InlineData(1, "Asset", "bio-lost")]
    [InlineData(1, "Clip", 2)]
    [InlineData(1, "Locked", true)]
    [InlineData(2, "NaturalEdge", -.1)]
    public void ChecksumAloneCannotAuthorizeInvalidGroundSettings(int entry, string field, object bad)
    {
        var map = Scene();
        string file = FileAt("changed.zhatlas");
        Save(map, file);
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Update))
        {
            JsonObject Read(string name)
            {
                using var input = zip.GetEntry(name)!.Open();
                return JsonNode.Parse(input)!.AsObject();
            }
            byte[] Write(string name, JsonObject value)
            {
                zip.GetEntry(name)!.Delete();
                byte[] json = JsonSerializer.SerializeToUtf8Bytes(value);
                using var output = zip.CreateEntry(name).Open();
                output.Write(json);
                return json;
            }
            string layerName = $"layers/{map.Layers[1].Id:N}.json";
            var layer = Read(layerName);
            layer["Ground"]![entry]![field] = JsonSerializer.SerializeToNode(bad);
            var manifest = Read("manifest.json");
            manifest["Sha256"]![layerName] = Convert.ToHexStringLower(SHA256.HashData(Write(layerName, layer)));
            Write("manifest.json", manifest);
        }
        var error = Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file));
        Assert.DoesNotContain("Integrity failure", error.Message);
    }

    [Fact]
    public void UniformAndCanvasResizesPreserveIntensityAndTheOriginalJournalThroughUndo()
    {
        var map = Scene();
        map.Layers[1].Ground.Add(Biome(Dunes.Id) with { Size = 1, Secret = true });
        map.Layers[1].Locked = true;
        var before = JsonSerializer.Serialize(map);
        var smaller = MapSize.Resize(map, 96, 64, ResizeKind.Uniform);
        var cropped = MapSize.Resize(map, 128, 96, ResizeKind.Canvas);
        AtlasFile.Validate(smaller);
        AtlasFile.Validate(cropped);
        var scaled = smaller.Layers[1].Ground;
        Assert.Equal(32, scaled[1].Size);
        Assert.Equal(1, scaled[3].Size);
        Assert.Equal(new Pt(48, 32), scaled[1].Points[0]);
        Assert.Equal(14, scaled[2].Size);
        Assert.Equal(new Pt(64, 48), cropped.Layers[1].Ground[1].Points[0]);
        Assert.Equal(64, cropped.Layers[1].Ground[1].Size);
        for (int i = 0; i < scaled.Count; ++i)
        {
            var original = map.Layers[1].Ground[i];
            Assert.NotSame(original.Points, scaled[i].Points);
            Assert.Equal(original.Id, scaled[i].Id);
            Assert.Equal(original.NaturalEdge, scaled[i].NaturalEdge);
            Assert.Equal(original.NaturalEdge, cropped.Layers[1].Ground[i].NaturalEdge);
        }
        Assert.Equal(before, JsonSerializer.Serialize(map));
        var session = new Session();
        session.Open(map);
        session.Edit(() => session.Document = smaller);
        session.Undo();
        Assert.Equal(before, JsonSerializer.Serialize(session.Document));
        session.Redo();
        Assert.Equal(JsonSerializer.Serialize(smaller), JsonSerializer.Serialize(session.Document));
    }

    [Fact]
    public void PlayerProjectionRetainsVisibleGroundBiomesAndDropsClassifiedOrInvisibleDefinitions()
    {
        var map = Scene();
        var linked = Biome(Private.Id);
        map.World.Add(new("État", "Secret", "", new(5, 8), true, 403));
        map.Campaign.Subjects.Add(linked.Id, 0);
        map.Layers[1].Ground.AddRange([linked, Biome(Private.Id) with { Secret = true }, Biome(Private.Id) with { Opacity = 0 }]);
        map.Layers.Add(new Layer { Secret = true, Ground = [Biome(Private.Id)] });
        map.Layers.Add(new Layer { Clip = Clip.Water, Ground = [Biome(Private.Id)] });
        map.Layers.Add(new Layer { Visible = false, Ground = [Biome(Private.Id)] });
        var publicMap = WorldAtlas.Project(map, true);
        var visible = Assert.Single(publicMap.Biomes);
        Assert.Equal(Dunes.Id, visible.Id);
        Assert.Equal("Biome", visible.Name);
        Assert.Equal(Dunes.Transition, visible.Transition);
        Assert.Equal(3, publicMap.Layers[1].Ground.Count);
        Assert.Empty(publicMap.Layers[2].Ground);
        Assert.DoesNotContain(Private.Id, JsonSerializer.Serialize(publicMap));
        map.Campaign.Year = 402;
        Assert.DoesNotContain(WorldAtlas.Project(map, false).Layers[1].Ground, i => i.Id == linked.Id);
        map.Campaign.Year = 403;
        Assert.Contains(WorldAtlas.Project(map, false).Layers[1].Ground, i => i.Id == linked.Id);
        WorldAtlas.DeleteRecord(map, 0);
        Assert.True(map.Layers[1].Ground.Single(i => i.Id == linked.Id).Secret);
        Assert.Equal(Dunes.Id, Assert.Single(WorldAtlas.Project(map, true).Biomes).Id);
    }

    static SKBitmap ReadImage(XDocument svg)
    {
        var image = Assert.Single(svg.Descendants(), e => e.Name.LocalName == "image");
        string uri = image.Attributes().Single(a => a.Name.LocalName == "href").Value;
        Assert.StartsWith("data:image/png;base64,", uri);
        return SKBitmap.Decode(Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]));
    }

    [Fact]
    public void SvgKeepsBiomeInBackdropAndPlayerViewContainsOnlyItsPublishedPixels()
    {
        var map = Scene();
        var clean = map.Copy();
        clean.Layers[1].Ground.RemoveAt(1);
        using var soil = SKBitmap.Decode(Exporter.Preview(clean, 192));
        using var known = SKBitmap.Decode(Exporter.Preview(map, 192));
        Assert.NotEqual(soil.GetPixel(96, 64), known.GetPixel(96, 64));
        map.Layers[0].Items.Add(new()
        {
            Kind = Kind.Line, Points = [new(10, 6), new(182, 6)], Size = 2, Smooth = false
        });
        string path = FileAt("terrain.svg");
        Exporter.Save(path, map, new(192, 128));
        var svg = XDocument.Load(path);
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "path");
        using var backdrop = ReadImage(svg);
        Assert.True(known.GetPixelSpan().SequenceEqual(backdrop.GetPixelSpan()));
        using var expected = SKBitmap.Decode(Exporter.Preview(map, 192));
        map.Layers[1].Ground.Add(Biome(Private.Id) with { Secret = true, Size = 112 });
        using var master = SKBitmap.Decode(Exporter.Preview(map, 192));
        Assert.NotEqual(expected.GetPixel(96, 64), master.GetPixel(96, 64));
        Exporter.Save(path, map, new(192, 128, Player: true));
        svg = XDocument.Load(path);
        Assert.Equal("image", Assert.Single(svg.Root!.Elements()).Name.LocalName);
        Assert.DoesNotContain(Private.Name, File.ReadAllText(path));
        using var player = ReadImage(svg);
        Assert.True(expected.GetPixelSpan().SequenceEqual(player.GetPixelSpan()));
    }

    [Fact]
    public void TiledAndIsolatedLayerExportsMatchGroundPngWithoutPrivateBiomes()
    {
        var map = Scene();
        var options = new Options(1152, 768, Player: true);
        string png = FileAt("base.png");
        Exporter.Save(png, map, options);
        using var reference = SKBitmap.Decode(png);
        map.Layers[1].Ground.Add(Biome(Private.Id) with { Secret = true, Size = 112 });
        var tiles = FileAt("tiles.zip");
        Exporter.SaveArchive(tiles, map, options, false);
        using var archive = ZipFile.OpenRead(tiles);
        foreach (int x in new[] { 0, 1024 })
        {
            using var stream = archive.GetEntry($"x{x:D5}-y00000.png")!.Open();
            using var tile = SKBitmap.Decode(stream);
            Assert.Equal(Math.Min(reference.Width - x, 1024), tile.Width);
            Assert.Equal(reference.Height, tile.Height);
            for (int y = 0; y < tile.Height; y++)
            {
                var expected = reference.GetPixelSpan().Slice(y * reference.RowBytes + x * 4, tile.RowBytes);
                Assert.True(expected.SequenceEqual(tile.GetPixelSpan().Slice(y * tile.RowBytes, tile.RowBytes)));
            }
        }
        var layers = FileAt("layers.zip");
        Exporter.SaveArchive(layers, map, options, true);
        using var split = ZipFile.OpenRead(layers);
        using var top = split.GetEntry("layer-0002.png")!.Open();
        using var terrain = SKBitmap.Decode(top);
        Assert.True(reference.GetPixelSpan().SequenceEqual(terrain.GetPixelSpan()));
        using var bottom = split.GetEntry("layer-0001.png")!.Open();
        using var plain = SKBitmap.Decode(bottom);
        Assert.NotEqual(terrain.GetPixel(576, 384), plain.GetPixel(576, 384));
    }
}
