using System.IO.Compression;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Export;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class VariableWidthTests
{
    private static Item Line(Kind kind = Kind.Line) => new()
    {
        Kind = kind,
        Color = "#613824",
        Size = 40,
        Shadow = false,
        Outline = false,
        Points = [new(24, 80), new(160, 80), new(296, 80)],
        Pressure = [.2f, 1, .2f]
    };

    private static Map Scene(Item item) => new()
    {
        Width = 320,
        Height = 160,
        Layers = [new() { Items = [item] }]
    };

    private static SKBitmap Render(Item item)
    {
        using var renderer = new MapRenderer();
        var map = Scene(item);
        var bitmap = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, map, transparent: true);
        return bitmap;
    }

    private static int Diameter(SKBitmap bitmap, int x) =>
        Enumerable.Range(0, bitmap.Height).Count(y => bitmap.GetPixel(x, y).Alpha >= 128);

    [Fact]
    public void WidthAtUsesTheSameMonotoneProfileForNodeInsertion()
    {
        Assert.Equal(.7f, WidthProfile.WidthAt([.2f, 1, .2f], 0, .5f), 5);
        var road = Line(Kind.Road) with { Smooth = false };
        var inserted = Curves.Insert(road, new(92, 80));
        Assert.Equal(4, inserted.Pressure!.Length);
        Assert.Equal(.7f, inserted.Pressure[1], 5);
        Assert.Equal(road.Pressure, Curves.Remove(inserted, 1).Pressure);
        float[] widths = [.1f, .22f, .99f, 1, .01f, .01f, .9f, .02f];
        for (int i = 0; i < widths.Length - 1; i++)
        {
            float start = widths[i], end = widths[i + 1];
            Assert.Equal(start, WidthProfile.WidthAt(widths, i, 0));
            Assert.Equal(end, WidthProfile.WidthAt(widths, i, 1));
            float last = start;
            for (int j = 1; j <= 128; j++)
            {
                float value = WidthProfile.WidthAt(widths, i, j / 128f);
                Assert.InRange(value, Math.Min(last, end), Math.Max(last, end));
                last = value;
            }
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => WidthProfile.WidthAt(widths, -1, .5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => WidthProfile.WidthAt(widths, widths.Length - 1, .5f));
    }

    [Fact]
    public void PortableProjectKeepsProfilesAndControlPointsEditable()
    {
        var river = Line(Kind.River) with
        {
            Pressure = [.01f, .36f, 1],
            HandlesOut = [new(50, 25), new(190, 145), new(296, 80)],
            HandlesIn = [new(24, 80), new(80, 65), new(256, 85)]
        };
        var map = Scene(river);
        var dir = Directory.CreateTempSubdirectory("AtlasRibbonProject-");
        try
        {
            string file = Path.Combine(dir.FullName, "editable.zhatlas");
            AtlasFile.Save(file, map, Exporter.Preview(map));
            var reopened = AtlasFile.Load(file).Layers.Single().Items.Single();
            Assert.Equal(river.Pressure, reopened.Pressure);
            Assert.Equal(river.HandlesIn, reopened.HandlesIn);
            Assert.Equal(river.HandlesOut, reopened.HandlesOut);
            using var original = Render(river);
            using var loaded = Render(reopened);
            Assert.True(original.GetPixelSpan().SequenceEqual(loaded.GetPixelSpan()));
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData(Kind.Line)]
    [InlineData(Kind.Road)]
    [InlineData(Kind.River)]
    [InlineData(Kind.Border)]
    public void WidthInterpolatesMonotonicallyAndFlattensAtPeaks(Kind kind)
    {
        using var bitmap = Render(Line(kind) with { Smooth = false });
        Assert.InRange(Diameter(bitmap, 24), 8, 10);
        Assert.Equal(40, Diameter(bitmap, 160));
        Assert.InRange(Diameter(bitmap, 296), 8, 10);
        // Midpoint 0.70 from the monotone cubic, not a linear 0.60.
        Assert.InRange(Diameter(bitmap, 92), 27, 29);
        for (int x = 24; x <= 160; x += 4)
        {
            Assert.InRange(Diameter(bitmap, x), 8, 40);
            Assert.InRange(Math.Abs(Diameter(bitmap, x) - Diameter(bitmap, 319 - x)), 0, 1);
            if (x > 24) Assert.True(Diameter(bitmap, x) >= Diameter(bitmap, x - 4));
        }
    }

    [Fact]
    public void ManualAndAutomaticCubicsUseTheSameCentersAsUniformPaths()
    {
        var manual = Line() with
        {
            Points = [new(20, 120), new(300, 120)],
            Pressure = [.1f, 1],
            HandlesOut = [new(20, 0), new(300, 120)],
            HandlesIn = [new(20, 120), new(300, 0)]
        };
        using var curved = Render(manual);
        Assert.Equal(255, curved.GetPixel(160, 30).Alpha);
        Assert.InRange(Diameter(curved, 160), 21, 23);
        Assert.Equal(0, curved.GetPixel(160, 120).Alpha);
        using var straight = Render(manual with { Smooth = false });
        Assert.Equal(255, straight.GetPixel(160, 120).Alpha);
        Assert.Equal(0, straight.GetPixel(160, 30).Alpha);

        var auto = Line() with
        {
            Points = [new(20, 140), new(100, 45), new(220, 45), new(300, 140)],
            Pressure = [1, .5f, .5f, 1],
            Size = 12
        };
        using var catmull = Render(auto);
        // The central Catmull–Rom segment bends up by 95/8.
        Assert.Equal(255, catmull.GetPixel(160, 33).Alpha);
        Assert.Equal(0, catmull.GetPixel(160, 45).Alpha);
        Assert.InRange(Diameter(catmull, 160), 5, 7);
    }

    [Fact]
    public void CoincidentNodesReversalsAndOverlapsOnlyApplyOpacityOnce()
    {
        using var bitmap = Render(Line() with
        {
            Smooth = false,
            Opacity = .5f,
            Points = [new(24, 80), new(160, 80), new(160, 80), new(161, 80), new(24, 80)],
            Pressure = [.3f, .01f, 1, .1f, .5f]
        });
        for (int x = 24; x <= 160; x++)
            Assert.InRange((int)bitmap.GetPixel(x, 80).Alpha, 126, 129);
        Assert.InRange((int)bitmap.GetPixel(160, 64).Alpha, 126, 129);
        Assert.Equal(0, bitmap.GetPixel(160, 58).Alpha);
    }

    [Theory]
    [InlineData(Kind.Road, true)]
    [InlineData(Kind.River, true)]
    [InlineData(Kind.Region, false)]
    [InlineData(Kind.Line, false)]
    public void UnsupportedOrUnitProfilesKeepLegacyRendering(Kind kind, bool dashed)
    {
        var item = Line(kind) with
        {
            Dashed = dashed,
            Points = [new(30, 120), new(160, 40), new(290, 120)],
            Outline = true,
            Shadow = true
        };
        if (kind == Kind.Line) item = item with { Pressure = [1, 1, 1] };
        using var legacy = Render(item with { Pressure = null });
        using var profiled = Render(item);
        Assert.True(legacy.GetPixelSpan().SequenceEqual(profiled.GetPixelSpan()));
    }

    [Fact]
    public void IncrementalEditInvalidatesTheOldAndNewWidth()
    {
        var item = Line(Kind.River) with { Shadow = true, Outline = true };
        var map = Scene(item);
        using var renderer = new MapRenderer();
        using var bitmap = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        renderer.DrawIncremental(bitmap, map, transparent: true);
        var before = bitmap.GetPixelSpan().ToArray();
        var edit = item with { Pressure = [1, .01f, .05f] };
        map.Layers[0].Items[0] = edit;
        renderer.DrawIncremental(bitmap, map, transparent: true);
        using var reference = Render(edit);
        Assert.False(before.AsSpan().SequenceEqual(bitmap.GetPixelSpan()));
        Assert.True(reference.GetPixelSpan().SequenceEqual(bitmap.GetPixelSpan()));
    }

    [Fact]
    public void HybridSvgContainsVariableOutlinesAndRetainsOrdinaryStrokes()
    {
        XNamespace svg = "http://www.w3.org/2000/svg";
        var river = Line(Kind.River) with { Outline = true, Shadow = true, Secret = true };
        var map = Scene(river);
        map.Layers[0].Items.Add(Line(Kind.Road) with { Size = 4, Dashed = true });
        var dir = Directory.CreateTempSubdirectory("AtlasRibbonSvg-");
        try
        {
            string path = Path.Combine(dir.FullName, "rivers.svg");
            Exporter.Save(path, map, new Options(320, 160));
            var doc = XDocument.Load(path);
            Assert.Single(doc.Descendants(svg + "image"));
            var paths = doc.Descendants(svg + "path").ToArray();
            Assert.Equal(6, paths.Length);
            Assert.StartsWith("translate(", (string?)paths[0].Attribute("transform"));
            foreach (var entry in paths.Take(4))
            {
                Assert.Equal("nonzero", (string?)entry.Attribute("fill-rule"));
                Assert.Null(entry.Attribute("stroke"));
                using var outline = SKPath.ParseSvgPathData(entry.Attribute("d")!.Value);
                Assert.NotNull(outline);
                Assert.True(outline.Contains(160, 80));
                Assert.False(outline.Contains(24, 91));
                Assert.False(outline.Contains(160, 115));
            }
            using var main = SKPath.ParseSvgPathData(paths[2].Attribute("d")!.Value);
            Assert.True(main.Contains(160, 96));
            Assert.All(paths.Skip(4), p => Assert.NotNull(p.Attribute("stroke-dasharray")));
            Exporter.Save(path, map, new Options(320, 160, Player: true));
            var player = XDocument.Load(path);
            Assert.Single(player.Descendants(svg + "image"));
            Assert.Empty(player.Descendants(svg + "path"));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void CurvedVariableWidthsMeetAcrossBandsAndBothTileAxes()
    {
        var river = Line(Kind.River) with
        {
            Points = [new(200, 32), new(256, 256), new(290, 480)],
            Pressure = [.15f, .9f, .45f],
            HandlesIn = [new(200, 32), new(52, 156), new(95, 424)],
            HandlesOut = [new(414, 82), new(460, 356), new(290, 480)],
            Shadow = true,
            Outline = true,
            Size = 24,
            Opacity = .88f
        };
        var map = Scene(river) with { Width = 520, Height = 512 };
        var dir = Directory.CreateTempSubdirectory("AtlasRibbonTile-");
        try
        {
            var options = new Options(2080, 2048, Transparent: true);
            string path = Path.Combine(dir.FullName, "curve.png");
            string tiles = Path.Combine(dir.FullName, "curve.zip");
            Exporter.Save(path, map, options);
            Exporter.SaveArchive(tiles, map, options, false);
            using var whole = SKBitmap.Decode(path);
            using var single = SKBitmap.Decode(Exporter.Preview(map, 2080, options));
            using var archive = ZipFile.OpenRead(tiles);
            Assert.True(single.GetPixel(1024, 1024).Alpha > 220);
            int count = 0;
            foreach (var entry in archive.Entries.Where(e => e.Name.EndsWith(".png")))
            {
                int x = int.Parse(entry.Name.AsSpan(1, 5)), y = int.Parse(entry.Name.AsSpan(8, 5));
                using var stream = entry.Open();
                using var tile = SKBitmap.Decode(stream);
                count += tile.Width * tile.Height;
                for (int row = 0; row < tile.Height; row++)
                {
                    var expected = whole.GetPixelSpan().Slice((y + row) * whole.RowBytes + x * 4, tile.Width * 4);
                    Assert.True(expected.SequenceEqual(tile.GetPixelSpan().Slice(row * tile.RowBytes, tile.Width * 4)));
                }
            }
            Assert.Equal(options.Width * options.Height, count);
            int max = 0, affected = 0, total = 0;
            string worst = "";
            for (int y = 1020; y <= 1028; y++)
                for (int x = 810; x <= 1230; x++)
                {
                    int offset = y * whole.RowBytes + x * 4;
                    for (int c = 0; c < 4; c++)
                    {
                        int d = Math.Abs(single.GetPixelSpan()[offset + c] - whole.GetPixelSpan()[offset + c]);
                        if (d > max) { max = d; worst = $"{x},{y} {single.GetPixel(x, y)} vs {whole.GetPixel(x, y)}"; }
                        if (d > 4) affected++;
                        total += d;
                    }
                }
            // A different Skia clip can change edge coverage at subpixel level.
            // Require peak error <= 8/255 and mean < .01/255 on premultiplied
            // RGBA in this 421 x 9 strip. The tile comparison above is exact.
            Assert.True(max <= 8 && total < .01 * 421 * 9 * 4,
                $"Max {max} at {worst}, channels > 4: {affected}, total {total}");
        }
        finally { dir.Delete(true); }
    }
}
