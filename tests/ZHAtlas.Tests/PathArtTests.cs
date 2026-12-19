using System.IO.Compression;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class PathArtTests(ITestOutputHelper output)
{
    private static Map Scene(params Item[] items) => new()
    {
        Width = 512, Height = 512,
        Layers = [new() { Name = "Atlas", Items = [.. items] }]
    };

    private static Item Line(PathStyle style) => new()
    {
        Kind = style switch
        {
            PathStyle.River or PathStyle.Rapids or PathStyle.Canal => Kind.River,
            PathStyle.Frontier => Kind.Border,
            _ => Kind.Road
        },
        Style = style, Color = "#CC283A", Size = 40,
        Points = [new(40, 80), new(160, 80), new(450, 80)],
        Outline = false, Shadow = false
    };

    private static Item Area(PathStyle style = PathStyle.Province) => new()
    {
        Kind = Kind.Region, Style = style, Color = "#2040D0", Size = 4,
        Points = [new(10, 10), new(500, 10), new(500, 500), new(10, 500)],
        Smooth = false, Outline = false, FillOpacity = .25f
    };

    private static Item Land() => new()
    {
        Kind = Kind.Land, Size = 0, Roughness = 0, Smooth = false,
        Points = [new(20, 20), new(250, 20), new(250, 490), new(20, 490)]
    };

    private static SKBitmap Render(Map map, bool player = false) =>
        SKBitmap.Decode(Exporter.Preview(map, 512, new Options(512, 512, Player: player, Transparent: true)));

    [Theory]
    [InlineData(PathStyle.Railway)]
    [InlineData(PathStyle.Cobbles)]
    [InlineData(PathStyle.Dirt)]
    [InlineData(PathStyle.Trail)]
    [InlineData(PathStyle.River)]
    [InlineData(PathStyle.Rapids)]
    [InlineData(PathStyle.Canal)]
    [InlineData(PathStyle.Frontier)]
    public void MotifsRetainTheirColorAndFollowLocalWidth(PathStyle style)
    {
        var line = Line(style);
        Assert.True(PathStyles.Supports(line.Kind, style));
        var widths = PathStyles.Taper(line.Points);
        Assert.Equal(.14f, widths[0], 5);
        Assert.Equal(.14f + .86f * 120 / 410, widths[1], 5);
        Assert.Equal(1f, widths[2]);
        var profiled = line with { Pressure = widths };
        using var red = Render(Scene(profiled));
        using var blue = Render(Scene(profiled with { Color = "#2840CC" }));
        using var plain = Render(Scene(profiled with { Style = PathStyle.Classic }));
        Assert.False(plain.GetPixelSpan().SequenceEqual(red.GetPixelSpan()));
        // Look across many track sections so no particular sleeper, stone or ripple is assumed.
        int Count(SKBitmap image, int from, Func<SKColor, bool> matches) =>
            Enumerable.Range(from, 40).Sum(x => Enumerable.Range(40, 80).Count(y => matches(image.GetPixel(x, y))));
        int narrow = Count(red, 50, c => c.Alpha >= 128);
        int wide = Count(red, 400, c => c.Alpha >= 128);
        Assert.True(narrow > 0 && wide > 2 * narrow, $"{style} narrow={narrow}, wide={wide}");
        Assert.True(Count(red, 400, c => c.Alpha > 128 && c.Red > c.Blue + 50) > wide / 5);
        Assert.True(Count(blue, 400, c => c.Alpha > 128 && c.Blue > c.Red + 50) > wide / 5);
    }

    [Fact]
    public void MarchHatchingIsClippedAndIndependentOfTheBorder()
    {
        var area = Area(PathStyle.March);
        using var province = Render(Scene(area with { Style = PathStyle.Province }));
        using var march = Render(Scene(area));
        using var hollow = Render(Scene(area with { FillOpacity = 0, Outline = true }));
        var row = Enumerable.Range(110, 240);
        Assert.All(row, x => Assert.Equal(64, province.GetPixel(x, 160).Alpha));
        int stripes = row.Count(x => march.GetPixel(x, 160).Alpha > 90);
        Assert.InRange(stripes, 20, 100);
        Assert.All(row, x => Assert.Equal(0, march.GetPixel(x, 504).Alpha));
        Assert.All(row, x => Assert.Equal(0, hollow.GetPixel(x, 160).Alpha));
        Assert.Equal(255, hollow.GetPixel(10, 160).Alpha);
        Assert.True(PathArt.Contains(area, new(110, 160)));
        Assert.False(PathArt.Contains(area, new(110, 504)));
    }

    [Theory]
    [InlineData(Clip.Land)]
    [InlineData(Clip.Water)]
    public void CoastClipUsesOnlyTheTerrainVisibleToThePlayer(Clip clip)
    {
        var land = Land() with { Secret = true };
        var province = Area() with { Clip = clip, FillOpacity = 1 };
        var map = Scene(province, land); // Terrain masks must be resolved before earlier items.
        var color = SKColor.Parse(province.Color);
        using var gm = Render(map);
        using var player = Render(map, true);
        using var reference = Render(Scene(province));
        Assert.Equal(color, gm.GetPixel(clip == Clip.Land ? 120 : 380, 240));
        Assert.NotEqual(color, gm.GetPixel(clip == Clip.Land ? 380 : 120, 240));
        Assert.True(reference.GetPixelSpan().SequenceEqual(player.GetPixelSpan()));
        Assert.Equal(clip == Clip.Land ? 0 : 255, player.GetPixel(120, 240).Alpha);
    }

    [Fact]
    public void RejectIncompatibleBrushStylesAndMalformedTerritoryFills()
    {
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(Scene(Line(PathStyle.River) with { Kind = Kind.Road })));
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(Scene(Line(PathStyle.Dirt) with { FillOpacity = .5f })));
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(Scene(Area() with { FillOpacity = 1.1f })));
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(Scene(Area() with { Style = (PathStyle)255 })));
    }

    [Theory]
    [InlineData(PathStyle.Railway, Clip.Land)]
    [InlineData(PathStyle.Railway, Clip.Water)]
    [InlineData(PathStyle.River, Clip.Land)]
    [InlineData(PathStyle.River, Clip.Water)]
    public void CroppingAPathToTheCoastPreservesItsDetailsAndTheUnderlyingMap(PathStyle style, Clip clip)
    {
        var land = Land();
        var path = Line(style) with { Pressure = [.3f, .7f, 1], Outline = true, Shadow = true };
        using var terrain = Render(Scene(land));
        using var full = Render(Scene(path, land));
        using var masked = Render(Scene(path with { Clip = clip }, land));
        foreach (var (x, onLand) in new[] { (140, true), (360, false) })
        {
            bool retained = (clip == Clip.Land) == onLand;
            Assert.NotEqual(terrain.GetPixel(x, 80), full.GetPixel(x, 80));
            for (int y = 40; y < 120; y++)
            {
                var expected = (retained ? full : terrain).GetPixel(x, y);
                var actual = masked.GetPixel(x, y);
                if (!retained) Assert.Equal(expected, actual);
                else
                {
                    // The coast mask introduces an intermediate 8-bit layer.
                    int offset = y * full.RowBytes + x * 4;
                    for (int c = 0; c < 4; c++)
                        Assert.InRange(Math.Abs(masked.GetPixelSpan()[offset + c] - full.GetPixelSpan()[offset + c]), 0, 2);
                }
            }
        }
    }

    [Fact]
    public void ArchivePreservesEditableStyledPathsAndCoastalRegions()
    {
        var map = Crossing();
        var dir = Directory.CreateTempSubdirectory("AtlasPathFile-");
        try
        {
            string file = Path.Combine(dir.FullName, "paths.zhatlas");
            AtlasFile.Save(file, map, Exporter.Preview(map));
            var reopened = AtlasFile.Load(file);
            var expected = map.Layers.Single().Items;
            var actual = reopened.Layers.Single().Items;
            Assert.Equal(expected.Count, actual.Count);
            foreach (var (a, b) in expected.Zip(actual))
            {
                Assert.Equal(a.Id, b.Id);
                Assert.Equal(a.Style, b.Style);
                Assert.Equal(a.FillOpacity, b.FillOpacity);
                Assert.Equal(a.Color, b.Color);
                Assert.Equal(a.Clip, b.Clip);
                Assert.Equal(a.Pressure, b.Pressure);
                Assert.Equal(a.Points, b.Points);
            }
            using var before = Render(map);
            using var after = Render(reopened);
            Assert.True(before.GetPixelSpan().SequenceEqual(after.GetPixelSpan()));
            actual[^1] = actual[^1] with { Style = PathStyle.Canal };
            using var changed = Render(reopened);
            Assert.False(after.GetPixelSpan().SequenceEqual(changed.GetPixelSpan()));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void HybridSvgKeepsTheVectorBetweenIllustratedRunsAndFlattensPlayerPixels()
    {
        XNamespace svg = "http://www.w3.org/2000/svg";
        XNamespace link = "http://www.w3.org/1999/xlink";
        SKBitmap Decode(XElement image)
        {
            const string prefix = "data:image/png;base64,";
            string uri = image.Attribute(link + "href")!.Value;
            Assert.StartsWith(prefix, uri);
            return SKBitmap.Decode(Convert.FromBase64String(uri[prefix.Length..]));
        }

        var province = Area() with { Clip = Clip.Land, FillOpacity = .4f };
        var land = Land();
        var vector = Line(PathStyle.Classic) with { Kind = Kind.Line, Size = 3 };
        var rail = Line(PathStyle.Railway) with { Secret = true, Points = [new(80, 240), new(400, 240)] };
        var map = Scene(province, land);
        map.Layers.Add(new Layer { Items = [vector, rail] });
        var dir = Directory.CreateTempSubdirectory("AtlasPathSvg-");
        try
        {
            var options = new Options(512, 512, Transparent: true);
            string file = Path.Combine(dir.FullName, "paths.svg");
            SKBitmap Standalone(Map content)
            {
                // Compare streamed PNG with streamed PNG. The monolithic Skia preview uses
                // a different device origin and can round antialiased sleepers by one level.
                string path = Path.Combine(dir.FullName, "reference.png");
                Exporter.Save(path, content, options);
                return SKBitmap.Decode(path);
            }
            Exporter.Save(file, map, options);
            var doc = XDocument.Load(file);
            var parts = doc.Descendants().Where(e => e.Name == svg + "image" || e.Name == svg + "path").ToArray();
            Assert.Equal(["image", "path", "image"], parts.Select(e => e.Name.LocalName).ToArray());
            using var coast = Decode(parts[0]);
            using var expectedCoast = Standalone(Scene(province, land));
            Assert.True(expectedCoast.GetPixelSpan().SequenceEqual(coast.GetPixelSpan()));
            using var track = Decode(parts[2]);
            using var expectedTrack = Standalone(Scene(rail));
            Assert.True(expectedTrack.GetPixelSpan().SequenceEqual(track.GetPixelSpan()));
            Assert.Equal(255, track.GetPixel(360, 240).Alpha);

            Exporter.Save(file, map, options with { Player = true });
            var player = XDocument.Load(file);
            Assert.Empty(player.Descendants(svg + "path"));
            using var visible = Decode(Assert.Single(player.Descendants(svg + "image")));
            using var safe = Standalone(Scene(province, land, vector));
            Assert.True(safe.GetPixelSpan().SequenceEqual(visible.GetPixelSpan()));
            Assert.Equal(0, visible.GetPixel(360, 240).Alpha);
        }
        finally { dir.Delete(true); }
    }

    private static Map Crossing()
    {
        // At 3x all four curved paths, the clipped coastline and the hatching cross y=1024.
        var land = Land() with
        {
            Points = [new(275, 12), new(378, 12), new(360, 224), new(403, 432), new(373, 506), new(275, 506)],
            Roughness = .33f
        };
        var province = Area() with
        {
            Points = [new(286, 36), new(452, 36), new(452, 476), new(286, 476)],
            Clip = Clip.Land, Outline = true, FillOpacity = .52f
        };
        var march = Area(PathStyle.March) with
        {
            Points = [new(413, 60), new(484, 23), new(498, 463), new(419, 481)],
            Outline = true, Dashed = true
        };
        Item Curve(PathStyle style, int x) => Line(style) with
        {
            Points = [new(x, 22), new(x + 14, 210), new(x - 7, 361), new(x + 9, 491)],
            Pressure = [.3f, 1, .84f, .45f], Size = 26, Shadow = true, Outline = true, Opacity = .91f,
            Color = style == PathStyle.River ? "#3392B4" : "#986445"
        };
        return Scene(land, province, march, Curve(PathStyle.Railway, 38), Curve(PathStyle.Cobbles, 102),
            Curve(PathStyle.Dirt, 166), Curve(PathStyle.River, 230));
    }

    [Fact]
    public void CurvedDetailsCoastalProvinceAndHatchingMeetAcrossGuardedBandsAndTiles()
    {
        var map = Crossing();
        var options = new Options(1536, 1536, Transparent: true);
        var dir = Directory.CreateTempSubdirectory("AtlasPathTiles-");
        try
        {
            string path = Path.Combine(dir.FullName, "paths.png");
            string tiles = Path.Combine(dir.FullName, "paths.zip");
            Exporter.Save(path, map, options);
            Exporter.SaveArchive(tiles, map, options, false);
            using var banded = SKBitmap.Decode(path);
            using var single = SKBitmap.Decode(Exporter.Preview(map, options.Width, options));
            using var archive = ZipFile.OpenRead(tiles);
            HashSet<(int X, int Y)> origins = [(0, 0), (1024, 0), (0, 1024), (1024, 1024)];
            foreach (var entry in archive.Entries.Where(e => e.Name.EndsWith(".png")))
            {
                int x = int.Parse(entry.Name.AsSpan(1, 5)), y = int.Parse(entry.Name.AsSpan(8, 5));
                Assert.True(origins.Remove((x, y)));
                using var stream = entry.Open();
                using var tile = SKBitmap.Decode(stream);
                Assert.Equal(Math.Min(1024, options.Width - x), tile.Width);
                Assert.Equal(Math.Min(1024, options.Height - y), tile.Height);
                for (int row = 0; row < tile.Height; row++)
                {
                    var expected = banded.GetPixelSpan().Slice((y + row) * banded.RowBytes + x * 4, tile.Width * 4);
                    Assert.True(expected.SequenceEqual(tile.GetPixelSpan().Slice(row * tile.RowBytes, tile.Width * 4)));
                }
            }
            Assert.Empty(origins);
            // Changing a Skia clip can affect subpixel coverage. Check premultiplied channels
            // independently for each detail so an empty part of the map cannot mask a seam.
            var limits = new[] { 0, 210, 402, 594, 810, 1230, 1536 };
            for (int i = 1; i < limits.Length; i++)
            {
                int max = 0, sum = 0, coverage = 0, worstX = 0, worstY = 0;
                for (int y = 1016; y < 1032; y++)
                    for (int x = limits[i - 1]; x < limits[i]; x++)
                    {
                        int offset = y * single.RowBytes + x * 4;
                        if (single.GetPixel(x, y).Alpha > 48) coverage++;
                        for (int c = 0; c < 4; c++)
                        {
                            int d = Math.Abs(single.GetPixelSpan()[offset + c] - banded.GetPixelSpan()[offset + c]);
                            sum += d;
                            if (d > max) { max = d; worstX = x; worstY = y; }
                        }
                    }
                double avg = (double)sum / ((limits[i] - limits[i - 1]) * 16 * 4);
                string report = $"Zone {i}, coverage {coverage}, mean {avg:F5}, max {max} at ({worstX}, {worstY})";
                output.WriteLine(report);
                Assert.True(coverage > 250 && max <= 8 && avg < .02, report);
            }
        }
        finally { dir.Delete(true); }
    }
}
