using System.IO.Compression;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class ArchiveTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("AtlasArchive").FullName;
    string At(string file) => Path.Combine(dir, file);
    public void Dispose() => Directory.Delete(dir, true);

    [Fact]
    public void AllTilesMatchContiguousPixels()
    {
        var map = new Map { Width = 350, Height = 265 };
        map.Layers[0].Items.Add(new() { Kind = Kind.Land, Points = [new(175, 178)], Size = 140 });
        map.Layers[0].Items.Add(new() { Kind = Kind.Line, Points = [new(0, 200), new(250, 180)], Size = 14 });
        var options = new Options(2100, 1590);
        Exporter.Save(At("large.png"), map, options);
        Exporter.SaveArchive(At("tiles.zip"), map, options, false);
        using var source = SKBitmap.Decode(At("large.png"));
        using var tiles = ZipFile.OpenRead(At("tiles.zip"));
        Assert.Equal(7, tiles.Entries.Count);
        long pixels = 0;
        foreach (var tile in tiles.Entries.Where(e => e.Name.EndsWith(".png")))
        {
            int x = int.Parse(tile.Name.Substring(1, 5)), y = int.Parse(tile.Name.Substring(8, 5));
            using var stream = tile.Open();
            using var part = SKBitmap.Decode(stream);
            pixels += part.Width * part.Height;
            using var expected = new SKBitmap();
            Assert.True(source.ExtractSubset(expected, SKRectI.Create(x, y, part.Width, part.Height)));
            Assert.True(expected.Pixels.AsSpan().SequenceEqual(part.Pixels));
        }
        Assert.Equal(2100L * 1590, pixels);
    }
    [Fact]
    public void OnlyVisiblePublicLayers()
    {
        var map = new Map { Layers = [new(), new() { Secret = true }, new() { Visible = false }, new()] };
        Exporter.SaveArchive(At("layers.zip"), map, new(240, 160, Player: true), true);
        using var archive = ZipFile.OpenRead(At("layers.zip"));
        Assert.Equal(["layer-0001.png", "layer-0002.png"], archive.Entries.Select(e => e.Name));
    }
    [Fact]
    public void PackRoundtripWithMetadata()
    {
        var m = new Map();
        var svg = At("tree.svg");
        File.WriteAllText(svg, "<svg xmlns='http://www.w3.org/2000/svg' width='100' height='100'><circle cx='50' cy='50' r='48' fill='#116655'/></svg>");
        var id = AtlasFile.Import(m, svg); m.Catalog[id] = new("ZH", "CC0", "Trees", "green", true, 53);
        AtlasFile.SavePack(At("trees.zhpack"), m);
        var other = new Map();
        Assert.Equal(1, AtlasFile.LoadPack(At("trees.zhpack"), other));
        Assert.Equal(0, AtlasFile.LoadPack(At("trees.zhpack"), other));
        Assert.Equal(m.Catalog[id], other.Catalog[id]);
        Assert.Equal(m.Assets[id], other.Assets[id]);
    }
}
