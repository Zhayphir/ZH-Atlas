using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class RailLandingTests
{
    [Theory]
    [InlineData(271, 299, 979, 250, 8, 1)]
    [InlineData(271, 308, 979, 259, 8, 1)]
    [InlineData(281, 308, 989, 259, 8, 1)]
    [InlineData(287, 546, 935, 536, 6.5f, 2)]
    public void RoughCoastDemo(float x0, float y0, float x1, float y1, float width, int count)
    {
        var map = new Map { Name = "Les îles de Verre", Width = 1200, Height = 750,
            Seed = 146, Coast = 1.34f, Vignette = .23f };
        void Island(params Pt[] pts) => map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = .87f, Points = pts
        });
        Island(new(33, 271), new(108, 195), new(159, 96), new(275, 79), new(340, 119),
            new(329, 156), new(443, 229), new(395, 305), new(433, 366), new(384, 418),
            new(454, 487), new(436, 597), new(356, 630), new(285, 611), new(255, 674),
            new(136, 690), new(84, 629), new(121, 539), new(41, 502), new(62, 415), new(125, 354));
        Island(new(763, 119), new(882, 62), new(946, 135), new(1011, 94), new(1161, 201),
            new(1120, 301), new(1188, 389), new(1123, 434), new(1163, 534), new(1088, 633),
            new(994, 595), new(903, 654), new(832, 610), new(764, 630), new(733, 552),
            new(775, 456), new(906, 393), new(807, 334), new(753, 296), new(805, 196));
        Island(new(523, 523), new(562, 459), new(647, 480), new(691, 538), new(644, 600),
            new(568, 605), new(536, 562));
        Island(new(424, 121), new(471, 88), new(513, 132), new(488, 176), new(439, 168));
        var rail = Line(0, width) with { Points = [new(x0, y0), new(x1, y1)] };
        using var renderer = new MapRenderer();
        using var image = new SKBitmap(1, 1);
        using var canvas = new SKCanvas(image);
        renderer.Draw(canvas, map);
        var surface = renderer.CaptureLand();
        Assert.Equal(count, IslandRails.Count(rail, surface));
        Assert.Equal(count, IslandRails.Count(rail with { Smooth = true }, surface));
    }

    static Item Land(float a, float b) => new()
    {
        Kind = Kind.Land, Size = 0, Roughness = 0,
        Points = [new(a, 0), new(b, 0), new(b, 448), new(a, 448)]
    };

    static Item Line(float y = 128, float width = 64) => new()
    {
        Kind = Kind.Road, Style = PathStyle.Railway, Color = "#756054", Size = width,
        Smooth = false, Shadow = false, Outline = false, Clip = Clip.Land,
        IslandRail = true, RailBridge = new(), Points = [new(16, y), new(704, y)]
    };

    static Item River() => new()
    {
        Kind = Kind.River, Style = PathStyle.River, Size = 160, Color = "#559CCC",
        Points = [new(360, 0), new(360, 448)], Smooth = false
    };

    static Map Sea(params Item[] items) => new()
    {
        Width = 720, Height = 448,
        Layers = [new() { Items = [Land(0, 200), Land(520, 720)] }, new() { Items = [.. items] }]
    };

    static SKBitmap Draw(Map map, bool player = false, int scale = 1, int top = 0, int height = 0, bool clear = true)
    {
        var image = new SKBitmap(map.Width * scale, height == 0 ? map.Height * scale : height,
            SKColorType.Bgra8888, SKAlphaType.Premul);
        using var renderer = new MapRenderer();
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(0, -top);
        canvas.Scale(scale);
        renderer.Draw(canvas, map, player: player, transparent: clear);
        return image;
    }

    [Theory]
    [InlineData(181, 191, 89, 196)]
    [InlineData(192, 195, 125, 132)]
    [InlineData(192, 194, 35, 185)]
    [InlineData(178, 184, 123, 134)]
    public void AnEnclosedLakeBesideTheLandingIsStillRejected(int a, int b, int top, int bottom)
    {
        var route = Line(128, 8);
        var sea = Sea(route);
        sea.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Water, Size = 0, Roughness = 0,
            Points = [new(a, top), new(b, top), new(b, bottom), new(a, bottom)]
        });
        using var renderer = new MapRenderer();
        using var image = new SKBitmap(1, 1);
        using var canvas = new SKCanvas(image);
        renderer.Draw(canvas, sea);
        Assert.False(IslandRails.Allowed(route, renderer.CaptureLand()));
    }

    [Theory]
    [InlineData(1f, .5f)]
    [InlineData(1.18f, 1f)]
    [InlineData(1.7f, 1.75f)]
    public void RailHeadsAndWoodenTiesKeepTheirLandTexturePhase(float deck, float grain)
    {
        var route = Line() with { TextureScale = grain, RailBridge = new(deck, 1.65f, 12) };
        using var actual = Draw(Sea(route));
        var land = Sea(route with { IslandRail = false });
        land.Layers[0].Items = [Land(0, 720)];
        using var expected = Draw(land);
        int maximum = 0, ties = 0;
        for (int x = 20; x < 700; x++)
        {
            foreach (int y in new[] { 110, 111, 144, 145 })
            {
                var a = actual.GetPixel(x, y);
                var b = expected.GetPixel(x, y);
                maximum = Math.Max(maximum, Math.Max(Math.Abs(a.Red - b.Red),
                    Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue))));
            }
            if (x > 200 && x < 520 && expected.GetPixel(x, 128).Red > 90 &&
                expected.GetPixel(x, 128) == actual.GetPixel(x, 128)) ties++;
        }
        Assert.True(maximum <= 3, $"Gauge or joint changed at a landing (max {maximum})");
        Assert.True(ties > 45, $"Sleeper phase differs ({ties} matching samples)");
        int thickness = Enumerable.Range(0, 256).Count(y => actual.GetPixel(360, y).Alpha > 127);
        Assert.InRange(thickness, (int)(64 * deck) - 1, (int)(64 * deck) + 2);
    }

    [Fact]
    public void ApproachIsAContinuousRampAndZeroLeavesTheLegacyLandingStation()
    {
        static SKBitmap Overlay(float approach)
        {
            var b = new SKBitmap(720, 256);
            using var c = new SKCanvas(b);
            c.Clear(SKColors.Transparent);
            Bridges.Draw(c, Line() with { RailBridge = new(1.55f, approach, 8) }, [River()], null);
            return b;
        }
        using var abutment = Overlay(0);
        using var ramp = Overlay(2);
        // Crossing station 360, river half-span 88, seat 33.28, ramp length 128.
        Assert.Equal(0, abutment.GetPixel(218, 128).Alpha);
        Assert.Equal(0, ramp.GetPixel(98, 128).Alpha);
        int a = ramp.GetPixel(139, 128).Alpha;
        int b = ramp.GetPixel(175, 128).Alpha;
        int c = ramp.GetPixel(212, 128).Alpha;
        Assert.True(a > 0 && a < b && b < c && c < 255, $"Ramp alpha {a} {b} {c}");
        Assert.Equal(255, ramp.GetPixel(261, 128).Alpha);
        Assert.InRange(Math.Abs(b - ramp.GetPixel(544, 128).Alpha), 0, 4);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplacingOneRailParameterRedrawsApproachesAndSupportsEvenWhenRiverOwnsDeck(bool islands)
    {
        var rail = Line(224, 24) with { IslandRail = islands };
        var map = Sea(rail);
        if (!islands)
        {
            map.Layers[0].Items = [Land(0, 720)];
            map.Layers.Add(new Layer { Items = [River()] });
        }
        using var renderer = new MapRenderer();
        using var preview = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        byte[]? last = null;
        void Check(Item next, bool player = false)
        {
            map.Layers[1].Items[0] = next;
            Assert.False(renderer.DrawIncremental(preview, map, player: player, transparent: true).IsEmpty);
            using var reference = Draw(map, player);
            var bytes = preview.GetPixelSpan();
            Assert.True(bytes.SequenceEqual(reference.GetPixelSpan()), "A previous deck or ramp is still visible");
            if (last != null) Assert.False(bytes.SequenceEqual(last), "Rail parameter ignored");
            last = bytes.ToArray();
            Assert.True(renderer.DrawIncremental(preview, map, player: player, transparent: true).IsEmpty);
        }
        Check(rail);
        Check(rail with { Color = "#DB2B17" });
        Check(rail with { Color = "#DB2B17", Opacity = .4f });
        Check(rail with { Opacity = 0 });
        Check(rail);
        if (!islands)
        {
            var rivers = map.Layers[2].Items;
            var original = rivers[0];
            rivers[0] = original with { Color = "#217463" };
            Check(rail);
            rivers[0] = rivers[0] with { Opacity = .35f };
            Check(rail);
            rivers[0] = original;
            Check(rail);
        }
        Check(rail with { RailBridge = new(1.7f) });
        Check(rail with { RailBridge = new(1.7f, 4) });
        Check(rail with { RailBridge = new(1.7f, 4, 2) });
        Check(rail with { RailBridge = null });
        Check(rail with { RailBridge = null, Color = "#1867D9" });
        Check(rail with { Secret = true }, true);
        Check(rail);
    }

    [Fact]
    public void IslandTrackIsClippedOverALakeAndPiersRespectSpacing()
    {
        var track = Line(128, 20) with { RailBridge = new(1.18f, 2, 2) };
        using var close = Draw(Sea(track));
        using var far = Draw(Sea(track with { RailBridge = new(1.18f, 2, 12) }));
        static int Tips(SKBitmap bitmap) => Enumerable.Range(210, 300).Count(x => bitmap.GetPixel(x, 114).Alpha > 20);
        Assert.True(Tips(close) > Tips(far) && Tips(far) > 0);
        var lake = Sea(track);
        lake.Layers[0].Items.Add(Land(0, 720) with { Points = [new(0, 354), new(720, 354), new(720, 448), new(0, 448)] });
        using var blocked = Draw(lake);
        Assert.Equal(0, blocked.GetPixel(360, 128).Alpha);
    }

    [Fact]
    public void CurvedPressureAndOverlappingLandingsAgreeAcrossGuardedBands()
    {
        Item Curve(float y, float width) => Line(y, width) with
        {
            Points = [new(22, y + 23), new(132, y - 23), new(600, y + 17), new(706, y - 8)],
            Pressure = [.6f, .91f, .68f, 1], Smooth = true, Shadow = true,
            RailBridge = new(1.47f, 4, 3)
        };
        var map = Sea(Line(42, 27) with { RailBridge = null }, Line(118, 27), Curve(217, 26),
            Line(310, 8), Line(377, 9) with { RailBridge = new(1.32f, 2, 3.3f) });
        map.Layers[0].Items.Add(Land(329, 387) with { Points = [new(329, 173), new(387, 173), new(387, 440), new(329, 440)] });
        using var full = Draw(map, scale: 2, clear: false);
        if (Environment.GetEnvironmentVariable("ZHATLAS_RAIL_PLATE") == "1")
        {
            string folder = Directory.CreateDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/bridges"))).FullName;
            using var png = full.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(folder, "RailLandings.png"), png.ToArray());
        }
        using var band = Draw(map, scale: 2, top: 144, height: 580, clear: false);
        int max = 0, errors = 0;
        for (int y = 304; y < 564; y++)
        for (int x = 0; x < full.RowBytes; x++)
        {
            int d = Math.Abs(full.GetPixelSpan()[y * full.RowBytes + x] - band.GetPixelSpan()[(y - 144) * band.RowBytes + x]);
            max = Math.Max(max, d);
            if (d > 8) errors++;
        }
        Assert.True(max <= 10 && errors < 10, $"Band deviation max={max} channels >8={errors}");
    }
}
