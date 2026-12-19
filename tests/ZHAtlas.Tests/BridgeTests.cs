using System.Diagnostics;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class BridgeTests(ITestOutputHelper output)
{
    private static Item Road(PathStyle style = PathStyle.Dirt) => new()
    {
        Kind = Kind.Road, Size = 30, Style = style,
        Color = style switch
        {
            PathStyle.Railway => "#776457", PathStyle.Cobbles => "#AB9F89",
            PathStyle.Trail => "#AF723F", _ => "#C28C52"
        },
        Points = [new(12, 112), new(500, 112)]
    };

    private static Item River(float x = 256) => new()
    {
        Kind = Kind.River, Size = 82, Color = "#358EB4", Style = PathStyle.River,
        Points = [new(x, 0), new(x, 224)]
    };

    private static SKBitmap Render(Item road, Item river, SKShader? mask = null)
    {
        var result = new SKBitmap(512, 224);
        using var c = new SKCanvas(result);
        c.Clear(SKColors.Transparent);
        Bridges.Draw(c, road, [river], mask);
        return result;
    }

    [Fact]
    public void CountsSeparateCrossingsOnlyOnceEvenAtSharedVertices()
    {
        var road = Road() with { Points = [new(12, 112), new(256, 112), new(500, 112)] };
        var river = River() with { Points = [new(256, 0), new(256, 112), new(256, 224)] };
        Assert.Equal(1, Bridges.Count(road, [river, river, River(259)]));
        Assert.Equal(2, Bridges.Count(road, [River(130), River(345)]));
        Assert.Equal(1, Bridges.Count(road, [
            river with { Points = [new(256, 112), new(256, 224)] },
            river with { Points = [new(256, 0), new(256, 112)] }]));
        using var single = Render(road, river);
        Assert.Equal(255, single.GetPixel(256, 112).Alpha);
        Assert.Equal(0, single.GetPixel(20, 112).Alpha);
        Assert.Equal(0, single.GetPixel(256, 15).Alpha);
    }

    [Fact]
    public void IgnoresParallelGrazingAndInvisibleRoadsAndRivers()
    {
        var road = Road();
        var river = River();
        Assert.Equal(0, Bridges.Count(road, [river with { Points = [new(0, 101), new(480, 120)] }]));
        Assert.Equal(0, Bridges.Count(road, [river with { Points = [new(125, 0), new(256, 112), new(380, 0)] }]));
        Assert.Equal(0, Bridges.Count(road, [river with { Points = [new(256, 100), new(256, 100)] }]));
        Assert.Equal(0, Bridges.Count(road, [river with { Dashed = true }, road, river with { Opacity = 0 }]));
        Assert.Equal(0, Bridges.Count(road with { Dashed = true }, [river]));
        Assert.Equal(0, Bridges.Count(road with { Clip = Clip.Land }, [river with { Clip = Clip.Water }]));
        Assert.Equal(0, Bridges.Count(road with { Points = [] }, [river]));
    }

    [Fact]
    public void ActualBezierMeetsRiverTwiceWhereStraightChordMissesBoth()
    {
        var road = Road(PathStyle.Cobbles) with
        {
            Points = [new(30, 20), new(482, 20)],
            HandlesOut = [new(72, 260), new(482, 20)],
            HandlesIn = [new(30, 20), new(440, 260)]
        };
        var river = River() with { Size = 58, Points = [new(0, 112), new(512, 112)] };
        Assert.Equal(2, Bridges.Count(road, [river]));
        Assert.Equal(0, Bridges.Count(road with { Smooth = false }, [river]));
        using var image = Render(road, river);
        Assert.Equal(0, image.GetPixel(256, 112).Alpha);
        Assert.Contains(Enumerable.Range(1, 200), x => image.GetPixel(x, 112).Alpha > 200);
        Assert.Contains(Enumerable.Range(312, 200), x => image.GetPixel(x, 112).Alpha > 200);
    }

    [Theory]
    [InlineData(PathStyle.Dirt)]
    [InlineData(PathStyle.Cobbles)]
    [InlineData(PathStyle.Trail)]
    [InlineData(PathStyle.Railway)]
    [InlineData(PathStyle.Classic)]
    public void UsesLocalPressureAndObliqueWaterWidth(PathStyle style)
    {
        var road = Road(style) with { AutoBridge = true };
        var river = River() with { Style = PathStyle.Canal };
        using var narrow = Render(road, river with { Pressure = [.1f, .1f] });
        using var normal = Render(road, river);
        using var diagonal = Render(road, river with { Points = [new(155, 0), new(357, 224)] });
        using var taper = Render(road with { Pressure = [.15f, .35f] }, river);
        int Span(SKBitmap image) => Enumerable.Range(0, 512).Count(x => image.GetPixel(x, 112).Alpha > 160);
        int Gauge(SKBitmap image) => Enumerable.Range(0, 224).Count(y => image.GetPixel(256, y).Alpha > 160);
        Assert.True(Span(normal) > Span(narrow) + 50);
        Assert.True(Span(diagonal) > Span(normal) + 30);
        Assert.True(Gauge(taper) < Gauge(normal) * .55f);
    }

    [Fact]
    public void DefaultAndExplicitSwitchesMatchOldProjects()
    {
        var classic = Road(PathStyle.Classic);
        Assert.Equal(0, Bridges.Count(classic, [River()]));
        Assert.Equal(1, Bridges.Count(classic with { AutoBridge = true }, [River()]));
        Assert.Equal(1, Bridges.Count(classic with { Clip = Clip.Land }, [River()]));
        Assert.Equal(0, Bridges.Count(Road() with { AutoBridge = false }, [River()]));
    }

    [Theory]
    [InlineData(PathStyle.Classic, "#D2965F", "#C18D55")]
    [InlineData(PathStyle.Dirt, "#C28C52", "#C18D55")]
    [InlineData(PathStyle.Trail, "#AF723F", "#C18D55")]
    [InlineData(PathStyle.Cobbles, "#AB9F89", "#9D917C")]
    [InlineData(PathStyle.Railway, "#776457", "#37393B")]
    public void DefaultOverviewPreservesHistoricalDeckPigments(PathStyle style, string color, string pigment)
    {
        var road = Road(style) with { Size = 5.5f, Color = color, AutoBridge = true };
        using var image = Render(road, River());
        Assert.Equal(SKColor.Parse(pigment), image.GetPixel(256, 112));
    }

    [Theory]
    [InlineData(PathStyle.Classic, false)]
    [InlineData(PathStyle.Dirt, false)]
    [InlineData(PathStyle.Trail, false)]
    [InlineData(PathStyle.Cobbles, false)]
    [InlineData(PathStyle.Railway, false)]
    [InlineData(PathStyle.Railway, true)]
    public void DeckFollowsRoadInkAtOverviewAndDetailWithoutChangingCoverage(PathStyle style, bool modern)
    {
        var river = River() with { Opacity = .6f };
        foreach (float width in new[] { 5.5f, 30f })
        {
            var road = Road(style) with
            {
                Size = width, AutoBridge = true, Opacity = .5f, RailBridge = modern ? new() : null
            };
            using var red = Render(road with { Color = "#FF0010" }, river);
            using var blue = Render(road with { Color = "#1000FF" }, river);
            int shifted = 0;
            // Sample only the crossing, away from ramps, piers and shoulders.
            for (int x = 224; x < 288; x++)
            {
                var a = red.GetPixel(x, 112);
                var b = blue.GetPixel(x, 112);
                Assert.Equal(77, a.Alpha);
                Assert.Equal(a.Alpha, b.Alpha);
                if (a.Red > b.Red + 8 && b.Blue > a.Blue + 8) shifted++;
            }
            Assert.True(shifted > 16, $"{style}, width {width}: only {shifted} samples changed hue");
        }
    }

    [Fact]
    public void AdjacentRoadPiecesLeaveNoGapOnTheWaterAxis()
    {
        var first = Road(PathStyle.Railway) with { Points = [new(12, 112), new(256, 112)] };
        var last = Road(PathStyle.Railway) with { Points = [new(256, 112), new(500, 112)] };
        using var image = Render(first, River());
        using var c = new SKCanvas(image);
        Bridges.Draw(c, last, [River()], null);
        for (int x = 246; x < 266; ++x)
        {
            Assert.Equal(255, image.GetPixel(x, 112).Alpha);
            Assert.True(image.GetPixel(x, 104).Blue > 120);
        }
    }

    [Fact]
    public void ClippingAndOpacityApplyToTheWholeDeckAsOneObject()
    {
        using var alpha = new SKBitmap(512, 224);
        using (var c = new SKCanvas(alpha))
        using (var paint = new SKPaint { Color = SKColors.White })
        {
            c.Clear(SKColors.Transparent);
            c.DrawRect(0, 0, 256, 224, paint);
        }
        using var mask = alpha.ToShader();
        var road = Road() with { Clip = Clip.Land, Opacity = .5f };
        var river = River() with { Opacity = .6f };
        using var land = Render(road, river, mask);
        using var sea = Render(road with { Clip = Clip.Water }, river, mask);
        Assert.Equal(77, land.GetPixel(238, 112).Alpha);
        Assert.Equal(0, land.GetPixel(276, 112).Alpha);
        Assert.Equal(0, sea.GetPixel(238, 112).Alpha);
        Assert.Equal(77, sea.GetPixel(276, 112).Alpha);
        Assert.True(land.Pixels.All(p => p.Alpha <= 77));
    }

    [Fact]
    public void ReusesSpatialBoundsForLongPaths()
    {
        var points = Enumerable.Range(0, 10_001).Select(i => new Pt(i, 120)).ToArray();
        var road = Road() with { Points = points, Smooth = false };
        var river = River() with { Points = points.Select(p => new Pt(4123, p.X - 4000)).ToArray(), Smooth = false };
        Assert.Equal(1, Bridges.Count(road, [river]));
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 100; ++i) Assert.Equal(1, Bridges.Count(road, [river]));
        timer.Stop();
        output.WriteLine($"10k x 10k segments, 100 warm queries: {timer.Elapsed.TotalMilliseconds:F2} ms.");
    }

    [Theory]
    [InlineData(.01f)]
    [InlineData(.1f)]
    [InlineData(1f)]
    public void PressureExtremesRemainBoundedAndReadableAtSmallZoom(float pressure)
    {
        var road = Road(PathStyle.Railway) with { Size = 32, Pressure = [pressure, pressure] };
        var river = River() with { Size = 225, Pressure = [.01f, 1] };
        using var image = new SKBitmap(64, 28);
        using var c = new SKCanvas(image);
        c.Clear(SKColors.Transparent);
        c.Scale(.125f);
        Assert.Equal(1, Bridges.Count(road, [river]));
        Bridges.Draw(c, road, [river], null);
        Assert.Contains(image.Pixels, p => p.Alpha > 0);
        Assert.Equal(0, image.GetPixel(32, 7).Alpha);
        Assert.Equal(0, image.GetPixel(4, 14).Alpha);
    }

    [Fact]
    public void DetailedBridgePlateAndTranslatedBands()
    {
        const int width = 1536, height = 960;
        using var plate = new SKBitmap(width, height);
        static void Draw(SKCanvas c, int yOffset)
        {
            c.Clear(new SKColor(191, 180, 124));
            c.Translate(0, -yOffset);
            var styles = new[] { PathStyle.Dirt, PathStyle.Cobbles, PathStyle.Trail, PathStyle.Railway };
            var rivers = new[] { PathStyle.River, PathStyle.Canal, PathStyle.Rapids };
            for (int col = 0; col < 3; col++)
            {
                float x = 256 + 512 * col;
                float scale = col == 2 ? .38f : 1;
                var river = River(x) with
                {
                    Size = col == 0 ? 204 : col == 1 ? 119 : 69,
                    Style = rivers[col],
                    Points = [new(x + 51, -128), new(x - 27, 257), new(x + 44, 618), new(x - 31, 1088)]
                };
                PathArt.Draw(c, river);
                for (int row = 0; row < 4; row++)
                {
                    int y = row * 240 + 120;
                    var road = Road(styles[row]) with
                    {
                        Size = (row == 2 ? 45 : 68) * scale,
                        Points = [new(x - 230, y + 17), new(x - 80, y - 12), new(x + 146, y + 14), new(x + 230, y - 26)]
                    };
                    PathArt.Draw(c, road);
                    Bridges.Draw(c, road, [river], null);
                }
            }
        }
        using (var c = new SKCanvas(plate)) Draw(c, 0);
        if (Environment.GetEnvironmentVariable("ZHATLAS_BRIDGE_PLATE") == "1")
        {
            var folder = Directory.CreateDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/bridges")));
            using var png = plate.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(folder.FullName, "Bridges.png"), png.ToArray());
        }
        using var band = new SKBitmap(width, 544);
        using (var c = new SKCanvas(band)) Draw(c, 168);
        // Compare the middle two spans at the same 160-pixel guard used by PNG exports.
        int worst = 0, errors = 0;
        for (int y = 330; y < 540; y++)
            for (int i = 0; i < width * 4; i++)
            {
                int d = Math.Abs(plate.GetPixelSpan()[y * plate.RowBytes + i] -
                    band.GetPixelSpan()[(y - 168) * band.RowBytes + i]);
                worst = Math.Max(worst, d);
                if (d > 8) errors++;
            }
        output.WriteLine($"Band max {worst}, channels > 8: {errors}");
        Assert.True(worst <= 10 && errors < 10, $"max {worst}, >8 {errors}");
    }
}
