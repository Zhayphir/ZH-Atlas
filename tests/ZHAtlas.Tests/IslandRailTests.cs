using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class IslandRailTests(ITestOutputHelper output)
{
    static Item Rect(int x0, int y0, int x1, int y1, Kind kind = Kind.Land) => new()
    {
        Kind = kind, Size = 0, Roughness = 0,
        Points = [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)]
    };

    static Item Rail(params Pt[] nodes) => new()
    {
        Kind = Kind.Road, Style = PathStyle.Railway, Size = 20, Color = "#786458",
        Clip = Clip.Land, AutoBridge = true, IslandRail = true, Smooth = false,
        Points = nodes.Length == 0 ? [new(36, 128), new(476, 128)] : nodes
    };

    static Map Islands(params Item[] items) => new()
    {
        Width = 512, Height = 256,
        Layers =
        [
            new() { Items = [Rect(16, 20, 164, 236), Rect(348, 20, 496, 236)] },
            new() { Items = [.. items] }
        ]
    };

    static LandSurface Surface(Map map)
    {
        using var renderer = new MapRenderer();
        using var image = new SKBitmap(1, 1);
        using var canvas = new SKCanvas(image);
        renderer.Draw(canvas, map);
        return renderer.CaptureLand();
    }

    static SKBitmap Render(Map map, bool player = false)
    {
        using var renderer = new MapRenderer();
        var image = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, map, player: player, transparent: true);
        return image;
    }

    static void Check(LandSurface land, Item rail, bool allowed, int count = 0)
    {
        Assert.Equal(allowed, IslandRails.Allowed(rail, land));
        Assert.Equal(count, IslandRails.Count(rail, land));
    }

    [Fact]
    public void TwoIslandsAllowADryTrackAndASeaBridgeInEitherDirection()
    {
        var rail = Rail();
        var land = Surface(Islands());
        Assert.True(IslandRails.DifferentIslands(rail.Points[0], rail.Points[1], land));
        Check(land, rail, true, 1);
        Check(land, Rail(rail.Points[1], rail.Points[0]), true, 1);
        Check(land, Rail(new(28, 80), new(102, 160), new(136, 100)), true);
        Check(land, rail with { IslandRail = false }, false);
        Check(land, rail with { Clip = Clip.None }, false);
        Check(land, rail with { Dashed = true }, false);
        Check(land, rail with { Style = PathStyle.Dirt }, false);
        Check(land, rail with { Size = 0 }, false);
    }

    [Fact]
    public void EveryClickMustBeOnLandEvenWhenTheOtherEndpointsAreOnDifferentIslands()
    {
        var land = Surface(Islands());
        Pt a = new(36, 128), sea = new(256, 128), b = new(476, 128);
        Assert.False(IslandRails.DifferentIslands(a, sea, land));
        Check(land, Rail(a, sea), false);
        Check(land, Rail(sea, b), false);
        Check(land, Rail(a, sea, b), false);
        Check(land, Rail(a, new(512, 128)), false);
        Check(land, Rail(a, a), false);
        Check(land, Rail(a), false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnInletOrEnclosedLakeWithinOneLandmassReceivesNoBridge(bool lake)
    {
        var rail = Rail();
        var map = Islands(rail);
        if (lake)
            map.Layers[0].Items = [Rect(16, 20, 496, 236), Rect(164, 56, 348, 200, Kind.Water)];
        else
            map.Layers[0].Items.Add(Rect(120, 196, 392, 220)); // Connection below the scanline.
        var land = Surface(map);
        Assert.False(IslandRails.DifferentIslands(rail.Points[0], rail.Points[1], land));
        Check(land, rail, false);
        using var image = Render(map);
        Assert.Equal(0, image.GetPixel(256, 128).Alpha);
    }

    [Fact]
    public void CrossingALakeBeforeARealSeaGapRejectsTheEntireTrack()
    {
        var rail = Rail();
        var map = Islands(rail);
        map.Layers[0].Items.Add(Rect(72, 82, 104, 176, Kind.Water));
        var land = Surface(map);
        Assert.True(IslandRails.DifferentIslands(rail.Points[0], rail.Points[1], land));
        Check(land, rail, false);
        using var image = Render(map);
        Assert.Equal(0, image.GetPixel(88, 128).Alpha);
        Assert.Equal(0, image.GetPixel(256, 128).Alpha);
    }

    [Fact]
    public void CentralIsletSplitsADeckOnlyWhenTheActualCurveTouchesIt()
    {
        var rail = Rail();
        var map = Islands(rail);
        map.Layers[0].Items.Add(Rect(220, 108, 292, 148));
        var land = Surface(map);
        Check(land, rail, true, 2);
        Check(land, Rail(new(36, 128), new(256, 128), new(476, 128)), true, 2);
        var curve = rail with
        {
            Smooth = true,
            HandlesOut = [new(136, 24), new(476, 128)],
            HandlesIn = [new(36, 128), new(376, 24)]
        };
        Check(land, curve, true, 1);
        using var image = Render(map);
        Assert.Equal(255, image.GetPixel(192, 128).Alpha);
        Assert.Equal(255, image.GetPixel(320, 128).Alpha);
        Assert.Equal(0, image.GetPixel(192, 92).Alpha);
        map.Layers[1].Items[0] = curve;
        using var bent = Render(map);
        Assert.Equal(255, bent.GetPixel(256, 50).Alpha);
        Assert.Equal(0, bent.GetPixel(192, 128).Alpha);
    }

    [Fact]
    public void LiveTerrainEditReplansTheSameRailWithoutMutatingThePreviousSnapshot()
    {
        var rail = Rail();
        var map = Islands(rail);
        using var renderer = new MapRenderer();
        using var image = new SKBitmap(512, 256, SKColorType.Bgra8888, SKAlphaType.Premul);
        LandSurface Frame(bool bridge, bool player = false)
        {
            var dirty = renderer.DrawIncremental(image, map, player: player, transparent: true);
            Assert.False(dirty.IsEmpty);
            using var reference = Render(map, player);
            Assert.True(reference.GetPixelSpan().SequenceEqual(image.GetPixelSpan()), "Stale maritime deck");
            Assert.Equal(bridge ? 255 : 0, image.GetPixel(256, 128).Alpha);
            Assert.True(renderer.DrawIncremental(image, map, player: player, transparent: true).IsEmpty);
            return renderer.CaptureLand();
        }
        var old = Frame(true);
        var terrain = map.Layers[0].Items;
        terrain.Add(Rect(120, 196, 392, 220));
        var joined = Frame(false);
        Check(joined, rail, false);
        Check(old, rail, true, 1);
        terrain.RemoveAt(2);
        Check(Frame(true), rail, true, 1);
        map.Layers[1].Items[0] = rail with { Secret = true };
        Frame(false, player: true);
        Frame(true);
        map.Layers[1].Items[0] = rail with { IslandRail = false };
        Frame(false);
    }

    [Fact]
    public void PngBandsMeetInTheMiddleOfADeckLikeTheSinglePassPreview()
    {
        var rail = Rail(new(128, 36), new(128, 476));
        var map = Islands(rail) with { Width = 256, Height = 512 };
        map.Layers[0].Items = [Rect(20, 16, 236, 164), Rect(20, 348, 236, 496)];
        Check(Surface(map), rail, true, 1);
        var options = new Options(1024, 2048, Transparent: true);
        string file = Path.Combine(Path.GetTempPath(), $"ZHAtlas-rail-{Guid.NewGuid():N}.png");
        try
        {
            using var single = SKBitmap.Decode(Exporter.Preview(map, 2048, options));
            Exporter.Save(file, map, options);
            using var strips = SKBitmap.Decode(file);
            Assert.Equal(255, strips.GetPixel(512, 1023).Alpha);
            Assert.Equal(255, strips.GetPixel(512, 1024).Alpha);
            Assert.Equal(0, strips.GetPixel(256, 1024).Alpha);
            var expected = single.GetPixelSpan();
            var actual = strips.GetPixelSpan();
            Assert.Equal(expected.Length, actual.Length);
            int worst = 0, errors = 0;
            for (int i = 0; i < actual.Length; i++)
            {
                int delta = Math.Abs(expected[i] - actual[i]);
                worst = Math.Max(worst, delta);
                if (delta > 8) errors++;
            }
            output.WriteLine($"Band max {worst}, channels > 8: {errors}");
            Assert.True(worst <= 10 && errors < 10, $"max {worst}, >8 {errors}");
        }
        finally { File.Delete(file); }
    }
}
