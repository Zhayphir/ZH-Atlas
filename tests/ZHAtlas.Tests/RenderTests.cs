using System.Diagnostics;
using System.Security.Cryptography;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Generation;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public class RenderTests(ITestOutputHelper report)
{
    static readonly string Stamps = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps"));

    static Map Scene(params Item[] items)
    {
        var map = new Map { Width = 256, Height = 192 };
        map.Layers[0].Items.AddRange(items);
        return map;
    }

    static Item Point(Kind kind, int x = 128, int y = 96, float size = 96) =>
        new() { Kind = kind, Size = size, Points = [new(x, y)], Roughness = 0, Softness = 0 };

    static SKBitmap Draw(MapRenderer renderer, Map map, bool transparent = false, bool player = false,
        bool labels = true, bool grid = true)
    {
        var image = new SKBitmap(map.Width, map.Height);
        using var c = new SKCanvas(image);
        c.Clear(SKColors.Transparent);
        int initial = c.SaveCount;
        renderer.Draw(c, map, grid, labels, player, transparent);
        Assert.Equal(initial, c.SaveCount);
        return image;
    }

    static string Hash(SKBitmap bitmap) => Convert.ToHexString(SHA256.HashData(bitmap.GetPixelSpan()));

    [Fact]
    public void LandAndLakesPreserveTransparentSeaAndPickMask()
    {
        var map = Scene(Point(Kind.Land), Point(Kind.Water, size: 24));
        using var renderer = new MapRenderer();
        using var image = Draw(renderer, map, true);
        Assert.Equal(0, image.GetPixel(0, 0).Alpha);
        Assert.Equal(0, image.GetPixel(128, 96).Alpha);
        Assert.Equal(255, image.GetPixel(153, 96).Alpha);
        Assert.False(renderer.IsLand(new(128, 96)));
        Assert.True(renderer.IsLand(new(153, 96)));
        Assert.False(renderer.IsLand(new(-1, 96)));
        Assert.False(renderer.IsLand(new(256, 96)));
        using var opaque = Draw(renderer, map);
        Assert.Equal(255, opaque.GetPixel(128, 96).Alpha);
    }

    [Fact]
    public void BucketPreservesEnclosedWaterIslandsAndMapEdges()
    {
        using var renderer = new MapRenderer();
        Assert.Empty(renderer.FillContour(new(15, 15)));
        var map = Scene(Point(Kind.Land, size: 160), Point(Kind.Water, size: 84), Point(Kind.Land, size: 28));
        using var initial = Draw(renderer, map);
        Assert.Empty(renderer.FillContour(new(map.Width, 10)));
        Assert.Empty(renderer.FillContour(new(10, -1)));
        var ring = renderer.FillContour(new(128, 42));
        var sea = renderer.FillContour(new(0, 0));
        var lake = renderer.FillContour(new(128, 73));
        Assert.All(sea, p =>
        {
            Assert.InRange(p.X, 0, map.Width);
            Assert.InRange(p.Y, 0, map.Height);
        });
        map.Layers[0].Items.Add(new() { Kind = Kind.Paint, Color = "#ff0000", Size = 0, Points = ring });
        map.Layers[0].Items.Add(new() { Kind = Kind.Paint, Color = "#0000ff", Size = 0, Points = sea });
        using var filled = Draw(renderer, map);
        Assert.Equal(SKColors.Red, filled.GetPixel(128, 42));
        Assert.Equal(SKColors.Blue, filled.GetPixel(0, 0));
        Assert.Equal(SKColors.Blue, filled.GetPixel(map.Width - 1, map.Height - 1));
        Assert.Equal(initial.GetPixel(128, 73), filled.GetPixel(128, 73));
        Assert.Equal(initial.GetPixel(128, 96), filled.GetPixel(128, 96));
        map.Layers[0].Items.Add(new() { Kind = Kind.Land, Roughness = 0, Size = 0, Points = lake });
        using var dry = Draw(renderer, map);
        Assert.True(renderer.IsLand(new(128, 73)));
        Assert.False(renderer.IsLand(new(0, 0)));
    }

    [Fact]
    public void BucketDoesNotCrossDiagonalContacts()
    {
        static Item Block(int s) => new()
        {
            Kind = Kind.Land,
            Size = 0,
            Roughness = 0,
            Points = [new(s, s), new(s + 16, s), new(s + 16, s + 16), new(s, s + 16)]
        };
        using var renderer = new MapRenderer();
        var map = Scene(Block(0), Block(16));
        using var original = Draw(renderer, map);
        var first = renderer.FillContour(new(5, 5));
        Assert.Equal(4, first.Length);
        Assert.All(first, p => Assert.True(p.X <= 16 && p.Y <= 16));
        var outside = renderer.FillContour(new(60, 28));
        map.Layers[0].Items.Add(new() { Kind = Kind.Paint, Size = 0, Color = "#00ff00", Points = outside });
        using var filled = Draw(renderer, map);
        Assert.NotEqual(SKColors.Lime, filled.GetPixel(7, 7));
        Assert.NotEqual(SKColors.Lime, filled.GetPixel(23, 23));
        Assert.Equal(SKColors.Lime, filled.GetPixel(7, 23));
        Assert.Equal(SKColors.Lime, filled.GetPixel(23, 7));
    }

    [Fact]
    public void PrivateBrushRepeatsAtNativeScaleAndRespectsTheMask()
    {
        using var renderer = new MapRenderer();
        var map = Scene(Point(Kind.Land, size: 128));
        using var original = Draw(renderer, map);
        using var source = new SKBitmap(12, 8);
        source.Erase(SKColors.Blue);
        source.Erase(SKColors.Yellow, SKRectI.Create(6, 8));
        using var encoded = source.Encode(SKEncodedImageFormat.Png, 100);
        string id = "u-" + Convert.ToHexStringLower(SHA256.HashData(encoded.ToArray()));
        map.Assets[id] = encoded.ToArray();
        map.Layers[0].Items.Add(Point(Kind.Paint, size: 200) with { Asset = id, Clip = Clip.Land });
        using var filled = Draw(renderer, map);
        Assert.Equal(SKColors.Yellow, filled.GetPixel(122, 98));
        Assert.Equal(SKColors.Blue, filled.GetPixel(128, 98));
        Assert.Equal(SKColors.Yellow, filled.GetPixel(134, 98));
        Assert.Equal(original.GetPixel(200, 98), filled.GetPixel(200, 98));
    }

    [Fact]
    public void MaskedBrushClipsOnTheCorrectSideAndEraserKeepsBackdrop()
    {
        using var renderer = new MapRenderer();
        var map = Scene(Point(Kind.Land));
        using var original = Draw(renderer, map);
        var items = map.Layers[0].Items;
        var brush = Point(Kind.Paint, size: 180) with { Color = "#FF0000", Clip = Clip.Land };
        items.Add(brush);
        using var land = Draw(renderer, map);
        Assert.Equal(SKColors.Red, land.GetPixel(128, 96));
        Assert.Equal(original.GetPixel(195, 96), land.GetPixel(195, 96));
        items[1] = brush with { Clip = Clip.Water };
        using var water = Draw(renderer, map);
        Assert.Equal(original.GetPixel(128, 96), water.GetPixel(128, 96));
        Assert.Equal(SKColors.Red, water.GetPixel(195, 96));
        items.Add(Point(Kind.Erase, 195, 96, 12));
        using var erased = Draw(renderer, map);
        Assert.Equal(original.GetPixel(195, 96), erased.GetPixel(195, 96));
        Assert.Equal(SKColors.Red, erased.GetPixel(208, 96));
    }

    [Fact]
    public void HiddenAndSecretLayersAndItemsDoNotLeakIntoPlayerImage()
    {
        var map = Scene(Point(Kind.Land));
        using var renderer = new MapRenderer();
        using var before = Draw(renderer, map);
        map.Layers.Add(new() { Secret = true, Items = [Point(Kind.Light), Point(Kind.Land, 0, 0)] });
        map.Layers.Add(new() { Visible = false, Items = [Point(Kind.Water)] });
        map.Layers[0].Items.Add(Point(Kind.Water) with { Secret = true });
        map.Layers[0].Items.Add(Point(Kind.Text) with { Text = "Secret", Secret = true });
        using var master = Draw(renderer, map);
        Assert.NotEqual(Hash(before), Hash(master));
        using var player = Draw(renderer, map, player: true);
        Assert.Equal(Hash(before), Hash(player));
        Assert.True(renderer.IsLand(new(128, 96)));
    }

    [Fact]
    public void AllProceduralPigmentsAreDeterministicAndDistinct()
    {
        HashSet<string> hashes = [];
        foreach (string name in MapRenderer.Textures)
        {
            using var a = MapRenderer.TexturePreview(name);
            using var b = MapRenderer.TexturePreview(name);
            Assert.Equal(Hash(a), Hash(b));
            Assert.True(hashes.Add(Hash(a)), name);
        }
        Assert.Equal(18, hashes.Count);
    }

    [Fact]
    public void EveryProceduralTextureHasOneRedistributableCatalogEntry()
    {
        using var catalog = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(Stamps, "..", "textures.json")));
        var entries = catalog.RootElement.EnumerateArray().ToArray();
        Assert.Equal(MapRenderer.Textures, entries.Select(t => t.GetProperty("rendererKey").GetString()));
        Assert.Equal(entries.Length, entries.Select(t => t.GetProperty("id").GetString()).Distinct().Count());
        foreach (var entry in entries)
        {
            Assert.True(entry.GetProperty("redistributionAllowed").GetBoolean());
            Assert.True(entry.GetProperty("commercialUseAllowed").GetBoolean());
            Assert.False(entry.GetProperty("attributionRequired").GetBoolean());
            Assert.Equal("CC0-1.0", entry.GetProperty("license").GetString());
            Assert.Equal(512, entry.GetProperty("tileSize").GetInt32());
            foreach (string key in new[] { "name", "nameFr", "author", "source", "collection" })
                Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty(key).GetString()));
        }
    }

    [Fact]
    public void RedrawingChangedMaskMatchesAColdRenderer()
    {
        using var renderer = new MapRenderer();
        using var other = new MapRenderer();
        var map = Scene(Point(Kind.Land, 300, 260, 465) with { Roughness = .65f }) with { Width = 700, Height = 510 };
        using var initial = Draw(renderer, map);
        map.Layers[0].Items.Add(Point(Kind.Water, 415, 93, 40) with { Roughness = .8f });
        using var fresh = Draw(other, map);
        using var cached = Draw(renderer, map);
        Assert.Equal(Hash(fresh), Hash(cached));
        map.Layers[0].Items.RemoveAt(1);
        using var undone = Draw(renderer, map);
        Assert.Equal(Hash(initial), Hash(undone));
    }

    [Fact]
    public void GridModesFilteringAndTextCanBeSuppressedIndependently()
    {
        using var renderer = new MapRenderer();
        var map = Scene(Point(Kind.Text, size: 21) with { Text = "Terres\nbrûlées", Bold = true, Angle = 17 });
        using var labels = Draw(renderer, map);
        using var clean = Draw(renderer, map, labels: false);
        Assert.NotEqual(Hash(clean), Hash(labels));
        HashSet<string> hashes = [];
        foreach (var grid in Enum.GetValues<GridKind>())
        {
            map.Grid = grid;
            using var version = Draw(renderer, map);
            Assert.True(hashes.Add(Hash(version)), grid.ToString());
            using var hidden = Draw(renderer, map, grid: false);
            Assert.Equal(Hash(labels), Hash(hidden));
        }
        map.Saturation = 0;
        using var mono = Draw(renderer, map, grid: false);
        var pixel = mono.GetPixel(20, 40);
        Assert.Equal(pixel.Red, pixel.Green);
        Assert.Equal(pixel.Blue, pixel.Green);
    }

    [Fact]
    public void EmbeddedStampTransformsAndBlendingAreNonDestructive()
    {
        using var renderer = new MapRenderer();
        var stamp = Point(Kind.Stamp, size: 48) with { Asset = "local", Shadow = false, Outline = false };
        var map = Scene(stamp);
        using var symbol = new SKBitmap(32, 16);
        symbol.Erase(SKColors.Yellow);
        symbol.Erase(SKColors.Blue, SKRectI.Create(16, 16));
        using var bytes = symbol.Encode(SKEncodedImageFormat.Png, 100);
        map.Assets.Add(stamp.Asset, bytes.ToArray());
        using var original = Draw(renderer, map, transparent: true);
        Assert.Equal(SKColors.Blue, original.GetPixel(117, 96));
        Assert.Equal(SKColors.Yellow, original.GetPixel(139, 96));
        Assert.Equal(0, original.GetPixel(128, 113).Alpha);
        var layer = map.Layers[0];
        layer.Items[0] = stamp with { FlipX = true };
        using var flipped = Draw(renderer, map, transparent: true);
        Assert.Equal(SKColors.Blue, flipped.GetPixel(139, 96));
        layer.Items[0] = stamp with { Angle = 90 };
        using var rotated = Draw(renderer, map, transparent: true);
        Assert.Equal(SKColors.Blue, rotated.GetPixel(128, 80));
        layer.Opacity = .5f;
        foreach (var blend in Enum.GetValues<Blend>())
        {
            layer.Blend = blend;
            using var alpha = Draw(renderer, map, transparent: true);
            Assert.InRange(alpha.GetPixel(128, 80).Alpha, 126, 129);
        }
        Assert.Equal(bytes.ToArray(), map.Assets[stamp.Asset]);
    }

    [Fact]
    public void GuardedExportBandsMatchFullCanvas()
    {
        var map = Scene(
            Point(Kind.Land) with { Roughness = .75f },
            Point(Kind.Paint) with { Asset = "rock", Clip = Clip.Land, Softness = .45f },
            Point(Kind.River) with { Points = [new(55, 25), new(105, 140), new(211, 40)], Size = 7 },
            Point(Kind.Light, size: 115) with { Color = "#ff9500" },
            Point(Kind.Text, size: 20) with { Text = "Eldoria" });
        map.Vignette = .42f;
        map.Sepia = .3f;
        using var renderer = new MapRenderer();
        using var whole = Draw(renderer, map);
        using var band = new SKBitmap(256, 96);
        using var c = new SKCanvas(band);
        c.Translate(0, -48);
        renderer.Draw(c, map);
        int worst = 0;
        for (int y = 16; y < band.Height - 16; y++)
            for (int x = 0; x < band.Width; x++)
            {
                var a = whole.GetPixel(x, y + 48);
                var b = band.GetPixel(x, y);
                worst = Math.Max(worst, Math.Max(Math.Abs(a.Red - b.Red),
                    Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue))));
            }
        Assert.InRange(worst, 0, 3);
    }

    [Fact]
    public void DescordiaIsRenderable()
    {
        var map = Generator.Descordia();
        using var renderer = new MapRenderer(Stamps);
        var sw = Stopwatch.StartNew();
        using var bitmap = Draw(renderer, map);
        report.WriteLine($"Descordia 2400×1600 cold {sw.Elapsed.TotalMilliseconds:F1} ms");
        Assert.Contains(map.Layers.SelectMany(l => l.Items), i => i.Kind == Kind.Stamp);
        foreach (string stamp in map.Layers.SelectMany(l => l.Items)
                     .Where(i => i.Kind == Kind.Stamp).Select(i => i.Asset).Distinct())
            Assert.True(File.Exists(Path.Combine(Stamps, stamp + ".png")), stamp);
        using var target = new SKBitmap(1200, 800);
        using var canvas = new SKCanvas(target);
        canvas.Scale(.5f);
        const int iterations = 30;
        sw.Restart();
        for (int i = 0; i < iterations; i++)
        {
            canvas.Translate(1, 0);
            renderer.Draw(canvas, map);
            canvas.Flush();
        }
        sw.Stop();
        report.WriteLine($"Descordia 2400×1600 → 1200×800 CPU pan {iterations} frames: " +
            $"{sw.Elapsed.TotalMilliseconds / iterations:F2} ms/frame, {iterations / sw.Elapsed.TotalSeconds:F1} frames/s");
        if (Environment.GetEnvironmentVariable("ZH_RENDER_PREVIEW") == "1")
        {
            using var preview = bitmap.Resize(new SKImageInfo(1200, 800), new SKSamplingOptions(SKFilterMode.Linear));
            using var data = preview.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "descordia-test.png"), data.ToArray());
        }
    }

    [Theory]
    [InlineData(10000)]
    [InlineData(100000)]
    public void StressCachedSpriteNavigation(int count)
    {
        using var renderer = new MapRenderer(Stamps);
        var random = new Random(248);
        var map = new Map();
        for (int i = 0; i < count; i++)
            map.Layers[0].Items.Add(Point(Kind.Stamp, random.Next(map.Width), random.Next(map.Height), 32)
                with
            { Asset = "zh-oak", Outline = false });
        using var bitmap = new SKBitmap(1200, 800);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(.5f, .5f);
        renderer.Draw(canvas, map);
        const int iterations = 30;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            canvas.Translate(1, 0);
            renderer.Draw(canvas, map);
            canvas.Flush();
        }
        sw.Stop();
        using var process = Process.GetCurrentProcess();
        report.WriteLine($"2400×1600 → 1200×800 CPU pan {count:N0} objects, {iterations} frames: " +
            $"{sw.Elapsed.TotalMilliseconds / iterations:F2} ms/frame, {iterations / sw.Elapsed.TotalSeconds:F1} frames/s, " +
            $"testhost peak {process.PeakWorkingSet64 / 1048576d:F1} MiB");
        sw.Restart();
        for (int i = 0; i < iterations; i++)
        {
            var item = map.Layers[0].Items[0];
            map.Layers[0].Items[0] = item with { Points = [new(1240 + 4 * i, 800)] };
            renderer.Draw(canvas, map);
            canvas.Flush();
        }
        sw.Stop();
        report.WriteLine($"Move one sprite in {count:N0}, {iterations} frames: " +
            $"{sw.Elapsed.TotalMilliseconds / iterations:F2} ms/frame, {iterations / sw.Elapsed.TotalSeconds:F1} frames/s");
        Assert.Equal(255, bitmap.GetPixel(640, 400).Alpha);
    }

    [Fact]
    public void DenseLayerRestoresOldFootprintAndHonorsPlayerToggle()
    {
        using var renderer = new MapRenderer(Stamps);
        var map = Scene();
        var objects = map.Layers[0].Items;
        for (int i = 0; i < 1024; i++)
            objects.Add(Point(Kind.Stamp, i % 100, i % 90, 12) with { Asset = "zh-oak" });
        objects.Add(Point(Kind.Stamp, 170, 140, 44) with { Secret = true, Asset = "zh-castle" });
        using var original = Draw(renderer, map);
        objects[^1] = objects[^1] with { Points = [new(220, 43)] };
        using var updated = Draw(renderer, map);
        using var fresh = new MapRenderer(Stamps);
        using var expected = Draw(fresh, map);
        Assert.NotEqual(Hash(original), Hash(updated));
        Assert.Equal(Hash(expected), Hash(updated));
        using var hidden = Draw(renderer, map, player: true);
        Assert.NotEqual(Hash(updated), Hash(hidden));
        objects.RemoveAt(objects.Count - 1);
        using var removed = Draw(renderer, map);
        Assert.Equal(Hash(removed), Hash(hidden));
    }
}
