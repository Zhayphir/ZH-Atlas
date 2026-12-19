using System.Diagnostics;
using System.IO.Compression;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class RenderPerformanceTests(ITestOutputHelper output)
{
    private static readonly string Stamps = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps"));

    private static SKBitmap Surface(int width, int height) =>
        new(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);

    private static void Full(MapRenderer renderer, SKBitmap bitmap, Map map,
        bool player = false, bool grid = true, bool labels = true, bool transparent = false)
    {
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale((float)bitmap.Width / map.Width, (float)bitmap.Height / map.Height);
        renderer.Draw(canvas, map, grid, labels, player, transparent);
        canvas.Flush();
    }

    private static void Equal(SKBitmap expected, SKBitmap actual, string step)
    {
        if (expected.GetPixelSpan().SequenceEqual(actual.GetPixelSpan())) return;
        int index = 0;
        var a = expected.GetPixelSpan();
        var b = actual.GetPixelSpan();
        while (index < a.Length && a[index] == b[index]) index++;
        int x = (index % expected.RowBytes) / 4, y = index / expected.RowBytes;
        Assert.Fail($"{step} at {x},{y}, expected {expected.GetPixel(x, y)}, received {actual.GetPixel(x, y)}");
    }

    // Mirrors the desktop drag workload. Both renderers receive exactly the same revision.
    private static (Map map, int[] selection) Mixed()
    {
        var map = new Map();
        var items = map.Layers[0].Items;
        var selected = new List<int>();
        for (int y = 0; y < 100; y++)
            for (int x = 0; x < 100; x++)
            {
                Pt p = new(12 + x * 24, 8 + y * 16);
                if (x is >= 38 and < 63 && y is >= 40 and < 60) selected.Add(items.Count);
                items.Add(((x + 3 * y) % 10) switch
                {
                    0 => new Item { Kind = Kind.Text, Size = 9, Points = [p], Text = "Iris" },
                    1 => new Item { Kind = Kind.River, Size = 2, Points = [p, p + new Pt(11, 5)], Color = "#326C87" },
                    _ => new Item { Kind = Kind.Stamp, Size = 17, Points = [p], Asset = (x + y) % 2 == 0 ? "zh-fir" : "zh-village" }
                });
            }
        return (map, [.. selected]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndexedLayerFlagsFollowReplacementsRemovalAndTerrainChanges(bool player)
    {
        var map = new Map { Width = 400, Height = 240 };
        var layer = map.Layers[0];
        layer.MaskEnabled = true;
        layer.Items = [Dot(Kind.Land, 174), Dot(Kind.Paint, 130) with { Clip = Clip.Land }];
        using var direct = new MapRenderer(Stamps);
        using var preview = new MapRenderer(Stamps);
        using var full = Surface(map.Width, map.Height);
        using var incremental = Surface(map.Width, map.Height);
        void Check(string step)
        {
            Full(direct, full, map, player);
            preview.DrawIncremental(incremental, map.Copy(), player);
            Equal(full, incremental, step);
            var box = SKRectI.Create(0, 0, 384, 240);
            var tile = preview.DrawDetails(new DetailGrid(1), box).Tiles[0];
            for (int y = 0; y < box.Height; ++y)
                Assert.True(full.GetPixelSpan().Slice(y * full.RowBytes, box.Width * 4)
                    .SequenceEqual(tile.Pixels.Span.Slice(y * box.Width * 4, box.Width * 4)), step);
        }

        Check("base");
        layer.Items.Add(Dot(Kind.Erase, 55) with { Secret = true });
        Check("private eraser");
        layer.Items.Add(Dot(Kind.MaskHide, 38, 157));
        Check("mask");
        layer.Items[1] = Dot(Kind.Paint, 82, 168) with { Clip = Clip.Land };
        Check("local change with live mask");
        layer.Items[2] = Dot(Kind.Erase, 40, 147);
        Check("replace eraser");
        layer.Items[0] = Dot(Kind.Land, 130, 226);
        Check("coast and clipping");
        layer.Items.RemoveRange(2, 2);
        Check("remove both strokes");
        layer.Items[1] = Dot(Kind.Paint, 56, 137) with { Clip = Clip.Land };
        Check("local change without isolation");
        layer.Visible = false;
        Check("hidden");
        layer.Visible = true;
        Check("visible again");
    }

    [Fact]
    public void MixedLayerMoves500Of10000()
    {
        var (map, selection) = Mixed();
        Assert.Equal(500, selection.Length);
        Assert.Equal(10000, map.Layers[0].Items.Count);
        using var direct = new MapRenderer(Stamps);
        using var preview = new MapRenderer(Stamps);
        using var full = Surface(map.Width, map.Height);
        using var incremental = Surface(map.Width, map.Height);
        Full(direct, full, map);
        Assert.Equal(SKRectI.Create(map.Width, map.Height), preview.DrawIncremental(incremental, map));
        Equal(full, incremental, "initial");
        List<double> baseline = [], partial = [];
        long coverage = 0;
        int iterations = Environment.GetEnvironmentVariable("ZH_RENDER_BENCH") == "1" ? 24 : 3;
        for (int frame = -3; frame < iterations; frame++)
        {
            Pt delta = (frame & 1) != 0 ? new(-16, -8) : new(16, 8);
            foreach (int index in selection)
            {
                var item = map.Layers[0].Items[index];
                map.Layers[0].Items[index] = item with { Points = item.Points.Select(p => p + delta).ToArray() };
            }
            long start = Stopwatch.GetTimestamp();
            Full(direct, full, map);
            var a = Stopwatch.GetElapsedTime(start);
            start = Stopwatch.GetTimestamp();
            var changed = preview.DrawIncremental(incremental, map);
            var b = Stopwatch.GetElapsedTime(start);
            Equal(full, incremental, $"move {frame}");
            if (frame < 0) continue;
            baseline.Add(a.TotalMilliseconds);
            partial.Add(b.TotalMilliseconds);
            coverage += (long)changed.Width * changed.Height;
        }
        void Stats(string title, List<double> timings)
        {
            timings.Sort();
            output.WriteLine($"{title} n={timings.Count}, median={timings[timings.Count / 2]:F2} ms, " +
                $"p95={timings[(int)Math.Ceiling(timings.Count * .95) - 1]:F2} ms, max={timings[^1]:F2} ms");
        }
        Stats("Full", baseline);
        Stats("Incremental", partial);
        var percent = coverage * 100d / (iterations * map.Width * map.Height);
        output.WriteLine($"Dirty bounding rectangle: {percent:F2}%");
        Assert.InRange(percent, 1, 15);
        Assert.True(preview.DrawIncremental(incremental, map.Copy()).IsEmpty);
    }

    private static Item Dot(Kind kind, float size, float x = 200, float y = 120, float opacity = 1) => new()
    {
        Kind = kind,
        Size = size,
        Points = [new(x, y)],
        Softness = 0,
        Roughness = 0,
        Opacity = opacity,
        Color = "#ff0000"
    };

    [Fact]
    public void LayerMaskHonorsOpacityInversionOrderAndSecretStrokes()
    {
        var map = new Map { Width = 400, Height = 240 };
        var layer = map.Layers[0];
        layer.SortY = true;
        layer.Items.AddRange([Dot(Kind.MaskHide, 150, y: 130), Dot(Kind.MaskReveal, 86, y: 115, opacity: .5f),
            Dot(Kind.MaskReveal, 28) with { Secret = true }, Dot(Kind.Paint, 240)]);
        using var renderer = new MapRenderer(Stamps);
        using var bitmap = Surface(400, 240);
        void Frame(bool player = false) => renderer.DrawIncremental(bitmap, map, player, transparent: true);
        Frame();
        Assert.Equal(255, bitmap.GetPixel(200, 120).Alpha);
        Assert.InRange(bitmap.GetPixel(230, 120).Alpha, 127, 128);
        Assert.Equal(0, bitmap.GetPixel(260, 120).Alpha);
        Assert.Equal(255, bitmap.GetPixel(300, 120).Alpha);
        Frame(true);
        Assert.InRange(bitmap.GetPixel(200, 120).Alpha, 127, 128);
        layer.MaskInverted = true;
        Frame();
        Assert.Equal(0, bitmap.GetPixel(200, 120).Alpha);
        Assert.InRange(bitmap.GetPixel(230, 120).Alpha, 127, 128);
        Assert.Equal(255, bitmap.GetPixel(260, 120).Alpha);
        Assert.Equal(0, bitmap.GetPixel(300, 120).Alpha);
        layer.MaskEnabled = false;
        Frame();
        Assert.Equal(SKColors.Red, bitmap.GetPixel(260, 120));
        layer.MaskEnabled = true;
        layer.MaskInverted = false;
        layer.Items.RemoveAt(0);
        Frame();
        Assert.Equal(SKColors.Red, bitmap.GetPixel(260, 120));
    }

    [Fact]
    public void TerrainClipPreservesOtherLayersAndReactsToLakeEdits()
    {
        var map = new Map { Width = 400, Height = 240 };
        map.Layers[0].Items.Add(Dot(Kind.Land, 130));
        using var renderer = new MapRenderer(Stamps);
        using var backdrop = Surface(400, 240);
        using var target = Surface(400, 240);
        Full(renderer, backdrop, map);
        var layer = new Layer { Clip = Clip.Land, Items = [Dot(Kind.Paint, 220), Dot(Kind.MaskHide, 18, 180)] };
        map.Layers.Add(layer);
        renderer.DrawIncremental(target, map);
        Assert.Equal(SKColors.Red, target.GetPixel(200, 120));
        Assert.Equal(backdrop.GetPixel(180, 120), target.GetPixel(180, 120));
        Assert.Equal(backdrop.GetPixel(285, 120), target.GetPixel(285, 120));
        layer.Clip = Clip.Water;
        renderer.DrawIncremental(target, map);
        Assert.Equal(backdrop.GetPixel(200, 120), target.GetPixel(200, 120));
        Assert.Equal(SKColors.Red, target.GetPixel(285, 120));
        map.Layers[0].Items.Add(Dot(Kind.Water, 20));
        renderer.DrawIncremental(target, map);
        Assert.Equal(SKColors.Red, target.GetPixel(200, 120));
        Assert.False(renderer.IsLand(new(200, 120)));
    }

    [Theory]
    [InlineData(580, 340)]
    [InlineData(391, 199)]
    [InlineData(1042, 495)]
    public void LocalEditsMatchFullDrawThroughFiltersAndTransformations(int width, int height)
    {
        using var preview = new MapRenderer(Stamps);
        using var full = new MapRenderer(Stamps);
        using var expected = Surface(width, height);
        using var target = Surface(width, height);
        var all = SKRectI.Create(width, height);
        Map map = new()
        {
            Width = 580,
            Height = 340,
            Vignette = .67f,
            Saturation = .77f,
            Brightness = .98f,
            Grid = GridKind.HexPoint,
            Cell = 20
        };
        map.Layers[0].Items.Add(Dot(Kind.Land, 280, 258, 155));
        var layer = new Layer
        {
            SortY = true,
            Opacity = .6f,
            Blend = Blend.Overlay,
            Clip = Clip.Land,
            Items =
            [
                Dot(Kind.Stamp, 70) with { Asset = "zh-village", Hue = 25, Angle = 58 },
                Dot(Kind.Text, 16, 301, 205) with { Text = "Iris", Angle = 72, Italic = true },
                Dot(Kind.River, 5) with { Points = [new(80, 120), new(280, 119), new(430, 201)] },
                Dot(Kind.Paint, 85, 320, 128) with { Softness = .5f, Clip = Clip.Land, Asset = "rock" },
                Dot(Kind.Erase, 37, 295, 166),
                Dot(Kind.Light, 130) with { Color = "#fffdbe" },
                Dot(Kind.MaskHide, 110, 250, 128) with { Softness = .65f },
                Dot(Kind.MaskReveal, 48, 235, 120, .43f)
            ]
        };
        map.Layers.Add(layer);
        var items = layer.Items;
        SKRectI Check(string label, bool player = false, bool grid = true, bool labels = true, bool transparent = false)
        {
            var rect = preview.DrawIncremental(target, map, player, grid, labels, transparent);
            Full(full, expected, map, player, grid, labels, transparent);
            Equal(expected, target, label);
            return rect;
        }
        Assert.Equal(all, Check("first frame"));
        Assert.True(Check("unchanged").IsEmpty);
        items[0] = items[0] with { Points = [new(274, 180)], Angle = 125, FlipX = true };
        var local = Check("stamp");
        Assert.False(local.IsEmpty);
        Assert.NotEqual(all, local);
        items[1] = items[1] with { Text = "Les terres oubliées", Size = 26, Angle = -55 };
        Check("changed text");
        items[2] = items[2] with { Dashed = true, Points = [new(120, 58), new(340, 110), new(490, 312)] };
        Check("dashed path");
        items[3] = items[3] with { Points = [new(157, 163)] };
        Check("soft paint");
        items[4] = items[4] with { Points = [new(160, 155)] };
        Check("eraser");
        items[5] = items[5] with { Points = [new(190, 181)] };
        Check("light");
        items[6] = items[6] with { Opacity = .58f };
        Check("mask");
        layer.SortY = false;
        Assert.Equal(all, Check("layer order"));
        layer.Clip = Clip.Water;
        Assert.Equal(all, Check("layer clip"));
        layer.MaskInverted = true;
        Assert.Equal(all, Check("mask polarity"));
        layer.MaskEnabled = false;
        Assert.Equal(all, Check("mask disabled"));
        items[0] = items[0] with { Secret = true };
        Assert.Equal(all, Check("player", player: true));
        Assert.Equal(all, Check("without grid", player: true, grid: false));
        Assert.Equal(all, Check("without text", player: true, grid: false, labels: false));
        Assert.Equal(all, Check("transparent", transparent: true));
        layer.Visible = false;
        Assert.Equal(all, Check("hidden"));
        map.Layers.Reverse();
        Assert.Equal(all, Check("reordered"));
        map.Seed++;
        Assert.Equal(all, Check("seed"));
        map.Sepia = .7f;
        Assert.Equal(all, Check("sepia"));
    }

    [Fact]
    public void NewTargetsAndAssetReplacementsAreFullyRefreshed()
    {
        using var preview = new MapRenderer(Stamps);
        using var target = Surface(400, 240);
        using var other = Surface(400, 240);
        Map map = new() { Width = 400, Height = 240 };
        map.Layers[0].Items.Add(Dot(Kind.Stamp, 40) with { Asset = "local" });
        using var png = Surface(64, 25);
        void Set(SKColor color)
        {
            png.Erase(color);
            using var data = png.Encode(SKEncodedImageFormat.Png, 100);
            map.Assets["local"] = data.ToArray();
        }
        var all = SKRectI.Create(400, 240);
        Set(SKColors.Red);
        Assert.Equal(all, preview.DrawIncremental(target, map));
        Assert.Equal(SKColors.Red, target.GetPixel(200, 120));
        Assert.Equal(all, preview.DrawIncremental(other, map));
        Assert.Equal(SKColors.Red, other.GetPixel(200, 120));
        Set(SKColors.Blue);
        Assert.Equal(all, preview.DrawIncremental(other, map));
        Assert.Equal(SKColors.Blue, other.GetPixel(200, 120));
        Full(preview, target, map);
        Assert.Equal(all, preview.DrawIncremental(other, map));
        map.Layers[0].Items.Add(Dot(Kind.Paint, 42) with { Asset = "u-missing" });
        Assert.Throws<InvalidDataException>(() => preview.DrawIncremental(other, map));
        map.Layers[0].Items.RemoveAt(1);
        Assert.Equal(all, preview.DrawIncremental(other, map));
        Equal(target, other, "recovery after a failed update");
    }

    [Fact]
    public void DistantHandlesAndPressureChangesNeverLeaveStalePixels()
    {
        using var preview = new MapRenderer(Stamps);
        using var full = new MapRenderer(Stamps);
        using var expected = Surface(400, 240);
        using var target = Surface(400, 240);
        var map = new Map { Width = 400, Height = 240 };
        var items = map.Layers[0].Items;
        items.Add(Dot(Kind.Line, 10) with
        {
            Points = [new(50, 200), new(350, 200)],
            Shadow = false,
            Outline = false,
            HandlesOut = [new(50, 0), new(350, 200)],
            HandlesIn = [new(50, 200), new(350, 0)]
        });
        preview.DrawIncremental(target, map, transparent: true);
        Assert.Equal(SKColors.Red, target.GetPixel(200, 50));
        items[0] = items[0] with { HandlesIn = null, HandlesOut = null };
        preview.DrawIncremental(target, map, transparent: true);
        Assert.Equal(0, target.GetPixel(200, 50).Alpha);
        items.Add(Dot(Kind.Paint, 60) with { Points = [new(100, 90), new(300, 90)], Pressure = [.1f, 1] });
        preview.DrawIncremental(target, map, transparent: true);
        Assert.Equal(0, target.GetPixel(100, 105).Alpha);
        Assert.Equal(255, target.GetPixel(300, 105).Alpha);
        items[1] = items[1] with { Pressure = [1, .1f] };
        preview.DrawIncremental(target, map, transparent: true);
        Full(full, expected, map, transparent: true);
        Equal(expected, target, "pressure revision");
        Assert.Equal(255, target.GetPixel(100, 105).Alpha);
        Assert.Equal(0, target.GetPixel(300, 105).Alpha);
    }

    [Fact]
    public void LayerEffectsRetainColorSourcesAndRespectOtherLayersAndTheMask()
    {
        Map map = new() { Width = 400, Height = 240 };
        var background = Dot(Kind.Paint, 100, 110) with { Color = "#00ff00" };
        var source = Dot(Kind.Paint, 160, 200) with { Color = "#ff5500" };
        map.Layers[0].Items.Add(background);
        var l = new Layer { Items = [source, Dot(Kind.MaskHide, 22, 140)] };
        map.Layers.Add(l);
        using var target = Surface(400, 240);
        using var renderer = new MapRenderer();
        SKColor Update()
        {
            Assert.Equal(SKRectI.Create(400, 240), renderer.DrawIncremental(target, map, transparent: true));
            Assert.Equal(SKColors.Lime, target.GetPixel(110, 120));
            Assert.Equal(SKColors.Lime, target.GetPixel(140, 120));
            return target.GetPixel(200, 120);
        }
        Assert.Equal(new SKColor(255, 85, 0), Update());
        l.Saturation = 0;
        var gray = Update();
        Assert.Equal(gray.Red, gray.Green);
        Assert.Equal(gray.Blue, gray.Green);
        l.Brightness = .5f;
        var darker = Update();
        Assert.InRange(Math.Abs(gray.Red - 2 * darker.Red), 0, 1);
        l.Sepia = 1;
        var sepia = Update();
        Assert.True(sepia.Red > sepia.Green && sepia.Green > sepia.Blue);
        l.Opacity = .5f;
        Assert.InRange(Update().Alpha, 127, 128);
        l.Opacity = 1;
        l.Saturation = l.Brightness = 1;
        l.Sepia = 0;
        Assert.Equal(new SKColor(255, 85, 0), Update());
        Assert.Same(source, l.Items[0]);
        Assert.True(renderer.DrawIncremental(target, map, transparent: true).IsEmpty);
    }

    [Fact]
    public void LayerDefaultsAndSavedFiltersRemainEditable()
    {
        var legacy = System.Text.Json.JsonSerializer.Deserialize<Layer>("{}")!;
        Assert.True(legacy.MaskEnabled);
        Assert.False(legacy.MaskInverted);
        Assert.Equal((1f, 1f, 0f, Clip.None), (legacy.Brightness, legacy.Saturation, legacy.Sepia, legacy.Clip));
        var map = new Map { Width = 250, Height = 190 };
        map.Layers.Add(new Layer
        {
            Brightness = .75f,
            Saturation = .4f,
            Sepia = .6f,
            Clip = Clip.Water,
            MaskInverted = true,
            Items = [Dot(Kind.Paint, 90), Dot(Kind.MaskHide, 53), Dot(Kind.MaskReveal, 18)]
        });
        string dir = Directory.CreateTempSubdirectory("AtlasLayerEffects").FullName;
        try
        {
            string project = Path.Combine(dir, "effects.zhatlas");
            byte[] before = Exporter.Preview(map, 250);
            AtlasFile.Save(project, map, before);
            var reopened = AtlasFile.Load(project);
            Assert.Equal(before, Exporter.Preview(reopened, 250));
            var layer = reopened.Layers[1];
            Assert.Equal((.75f, .4f, .6f, Clip.Water), (layer.Brightness, layer.Saturation, layer.Sepia, layer.Clip));
            Assert.True(layer.MaskInverted);
            Assert.Equal(Kind.MaskHide, layer.Items[1].Kind);
            Assert.Equal(Kind.MaskReveal, layer.Items[2].Kind);
            layer.MaskEnabled = false;
            Assert.False(before.AsSpan().SequenceEqual(Exporter.Preview(reopened, 250)));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void DenseStampLayerCanBeClippedAndSwitchBetweenCachePaths()
    {
        using var preview = new MapRenderer(Stamps);
        using var target = Surface(400, 240);
        using var expected = Surface(400, 240);
        var map = new Map { Width = 400, Height = 240 };
        map.Layers[0].Items.Add(Dot(Kind.Land, 160));
        var layer = new Layer { Clip = Clip.Land };
        map.Layers.Add(layer);
        for (int i = 0; i < 1024; i++)
            layer.Items.Add(Dot(Kind.Stamp, 18, 4 + i % 50 * 8, 10 + i / 50 * 10) with { Asset = "zh-fir" });
        void Check(string name)
        {
            using var reference = new MapRenderer(Stamps);
            preview.DrawIncremental(target, map, transparent: true);
            Full(reference, expected, map, transparent: true);
            Equal(expected, target, name);
            Assert.Equal(0, target.GetPixel(4, 10).Alpha);
        }
        Check("pure stamp cache");
        layer.Items.Add(Dot(Kind.MaskHide, 45));
        Check("new mixed mask");
        layer.Items.RemoveAt(1024);
        Check("pure cache restored");
    }

    [Fact]
    public void LayerMasksAndTerrainClippingAreStableAcrossExportTiles()
    {
        var map = new Map { Width = 610, Height = 584 };
        map.Layers[0].Items.Add(Dot(Kind.Land, 415, 256, 256) with { Roughness = .45f });
        map.Layers.Add(new()
        {
            Clip = Clip.Land,
            Opacity = .8f,
            Blend = Blend.Multiply,
            Saturation = .7f,
            Brightness = 1.2f,
            Sepia = .32f,
            Items =
            [
                Dot(Kind.Paint, 460, 250, 250) with { Asset = "ice" },
                Dot(Kind.MaskHide, 156, 248, 261) with { Softness = .75f },
                Dot(Kind.MaskReveal, 44, 264, 254, .55f),
                Dot(Kind.MaskReveal, 35, 300, 300) with { Secret = true }
            ]
        });
        string dir = Directory.CreateTempSubdirectory("AtlasMaskedTiles").FullName;
        try
        {
            string png = Path.Combine(dir, "whole.png"), path = Path.Combine(dir, "tiles.zip");
            var options = new Options(2440, 2336, Player: true);
            Exporter.Save(png, map, options);
            Exporter.SaveArchive(path, map, options, false);
            using var whole = SKBitmap.Decode(png);
            using var tiles = ZipFile.OpenRead(path);
            int covered = 0;
            foreach (var entry in tiles.Entries.Where(e => e.Name.EndsWith(".png")))
            {
                int x = int.Parse(entry.Name.AsSpan(1, 5)), y = int.Parse(entry.Name.AsSpan(8, 5));
                using var stream = entry.Open();
                using var tile = SKBitmap.Decode(stream);
                for (int y0 = 0; y0 < tile.Height; y0++)
                {
                    var row = whole.GetPixelSpan().Slice((y + y0) * whole.RowBytes + x * 4, tile.Width * 4);
                    Assert.True(row.SequenceEqual(tile.GetPixelSpan().Slice(y0 * tile.RowBytes, tile.Width * 4)));
                }
                covered += tile.Width * tile.Height;
            }
            Assert.Equal(options.Width * options.Height, covered);
            using var clean = SKBitmap.Decode(Exporter.Preview(map, 2440, options));
            // Unlike the tile comparison, this reference is a single raster pass.
            for (int y = 1022; y <= 1026; y++)
                for (int x = 940; x <= 1080; x++)
                {
                    var a = clean.GetPixel(x, y);
                    var b = whole.GetPixel(x, y);
                    Assert.InRange(Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue), 0, 9);
                }
        }
        finally { Directory.Delete(dir, true); }
    }
}
