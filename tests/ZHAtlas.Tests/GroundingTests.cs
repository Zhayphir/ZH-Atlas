using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class GroundingTests(ITestOutputHelper output)
{
    static byte[] Image(SKColor color, bool padded = true)
    {
        using var image = new SKBitmap(128, 128);
        image.Erase(SKColors.Transparent);
        using (var canvas = new SKCanvas(image))
        using (var paint = new SKPaint { Color = color })
            canvas.DrawRect(padded ? new SKRect(16, 16, 112, 96) : SKRect.Create(128, 128), paint);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    static Item Stamp(GroundingSettings? options = null) => new()
    {
        Kind = Kind.Stamp, Points = [new(90, 90)], Asset = "u-city", Size = 128,
        Shadow = false, Outline = false, Grounding = options
    };

    static Map Scene(Item stamp, SKColor? floor = null)
    {
        var map = new Map { Width = 180, Height = 180 };
        map.Assets["u-city"] = Image(new(162, 83, 57));
        if (floor.HasValue)
        {
            map.Assets["u-floor"] = Image(floor.Value, false);
            map.Layers[0].Items.Add(Stamp() with { Asset = "u-floor", Size = 180 });
            map.Layers.Add(new());
        }
        map.Layers[^1].Items.Add(stamp);
        return map;
    }

    static SKBitmap Draw(Map map)
    {
        var result = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var renderer = new MapRenderer();
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, WorldAtlas.Project(map, false), transparent: true);
        return result;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FadesAtTheVisibleFootAndPreservesRoofPixelsWithoutAnOutlineFringe(bool decorate)
    {
        var item = Stamp() with { Shadow = decorate, Outline = decorate };
        var map = Scene(item);
        using var original = Draw(map);
        map.Layers[0].Items[0] = item with { Grounding = new(0, .4f, 0) };
        using var zero = Draw(map);
        Assert.True(original.GetPixelSpan().SequenceEqual(zero.GetPixelSpan()));
        map.Layers[0].Items[0] = item with { Grounding = new(1, .4f, .32f) };
        using var result = Draw(map);
        Assert.True(original.GetPixelSpan()[..(87 * original.RowBytes)].SequenceEqual(
            result.GetPixelSpan()[..(87 * result.RowBytes)]));
        Assert.Equal(255, result.GetPixel(78, 73).Alpha);
        Assert.Equal(0, result.GetPixel(78, 121).Alpha);
        Assert.Equal(0, result.GetPixel(78, 122).Alpha);
        Assert.Equal(0, result.GetPixel(78, 127).Alpha);
        Assert.Equal(0, result.GetPixel(30, 103).Alpha);
        var edge = Enumerable.Range(52, 72).Select(x => result.GetPixel(x, 104).Alpha).ToArray();
        Assert.True(edge.Max() - edge.Min() > 8);
        Assert.InRange(edge.Average(x => (double)x), 30, 222);
    }

    [Fact]
    public void LocalTintPicksUpThePaintedSurfaceWithoutAffectingTheRoofOrMakingItTransparent()
    {
        var item = Stamp(new(0, .35f, 1));
        using var warm = Draw(Scene(item, new SKColor(225, 124, 20)));
        using var cool = Draw(Scene(item, new SKColor(38, 121, 198)));
        using var clear = Draw(Scene(item));
        Assert.Equal(warm.GetPixel(90, 77), cool.GetPixel(90, 77));
        Assert.Equal(255, clear.GetPixel(90, 121).Alpha);
        Assert.Equal(0, clear.GetPixel(31, 121).Alpha);
        Assert.True(cool.GetPixel(90, 121).Blue - warm.GetPixel(90, 121).Blue > 70);
        Assert.True(warm.GetPixel(90, 121).Red - cool.GetPixel(90, 121).Red > 70);
    }

    [Fact]
    public void TintAndFadeRespectStampOpacityEvenAcrossEditsAndSharedCacheEntries()
    {
        using var renderer = new MapRenderer();
        using var image = new SKBitmap(180, 180, SKColorType.Bgra8888, SKAlphaType.Premul);
        var item = Stamp();
        var map = Scene(item);
        void Frame(GroundingSettings? effect, float opacity, int expected)
        {
            map.Layers[0].Items[0] = item with { Grounding = effect, Opacity = opacity };
            Assert.False(renderer.DrawIncremental(image, map, transparent: true).IsEmpty);
            using var fresh = Draw(map);
            Assert.True(image.GetPixelSpan().SequenceEqual(fresh.GetPixelSpan()));
            Assert.InRange(image.GetPixel(76, 121).Alpha, expected - 2, expected + 2);
            Assert.InRange(image.GetPixel(76, 64).Alpha, 255 * opacity - 2, 255 * opacity + 2);
        }
        Frame(null, 1, 255);
        Frame(new(.5f, .3f, 1), 1, 128);
        Frame(new(.5f, .3f, 1), .5f, 64);
        Frame(new(.75f, .24f, 0), .5f, 32);
        Frame(null, 1, 255);
    }

    [Fact]
    public void RotationsAndFlipsMoveTheFadeAndHitMaskWithTheDrawing()
    {
        var hit = new StampHitCache();
        var normal = Stamp(new(1, .38f, .5f));
        var map = Scene(normal);
        foreach (var (item, point) in new[]
        {
            (normal, new Pt(90.5f, 121.5f)),
            (normal with { FlipY = true }, new Pt(90.5f, 58.5f)),
            (normal with { Angle = 90 }, new Pt(58.5f, 90.5f)),
            (normal with { Angle = 90, FlipY = true }, new Pt(121.5f, 90.5f))
        })
        {
            map.Layers[0].Items[0] = item;
            using var image = Draw(map);
            Assert.True(hit.Hit(map, item with { Grounding = null }, point));
            Assert.False(hit.Hit(map, item, point));
            Assert.True(hit.Hit(map, item, new(90, 90)));
            Assert.Equal(0, image.GetPixel((int)point.X, (int)point.Y).Alpha);
        }
        Assert.Equal(1, hit.Decodes);
    }

    [Fact]
    public void DenseCachesCannotFlattenTintedStampsOntoEmptyPixels()
    {
        var item = Stamp(new(0, .25f, 1));
        var map = Scene(item, new SKColor(48, 145, 74));
        using var reference = Draw(map);
        for (int n = 1; n < 1024; n++)
            map.Layers[1].Items.Add(Stamp() with { Points = [new(260, 260)] });
        using var full = Draw(map);
        Assert.True(reference.GetPixelSpan().SequenceEqual(full.GetPixelSpan()));
        using var renderer = new MapRenderer();
        using var live = new SKBitmap(full.Info);
        renderer.DrawIncremental(live, map, transparent: true);
        Assert.True(full.GetPixelSpan().SequenceEqual(live.GetPixelSpan()));
        map.Layers[1].Items[0] = item with { Grounding = null };
        renderer.DrawIncremental(live, map, transparent: true);
        Assert.NotEqual(full.GetPixel(90, 121), live.GetPixel(90, 121));
        map.Layers[1].Items[0] = item;
        renderer.DrawIncremental(live, map, transparent: true);
        Assert.True(full.GetPixelSpan().SequenceEqual(live.GetPixelSpan()));
    }

    [Fact]
    public void IllustratedTownsRetainUpperDetailsAndAdoptTheGrassAtTheirFoot()
    {
        string art = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps"));
        var map = new Map { Width = 1536, Height = 848, Ocean = "grass" };
        string[] subjects = ["zh-city", "zh-rail-stations-1", "zh-alpine-village"];
        GroundingSettings?[] levels = [null, new(), new(.85f, .35f, .68f)];
        for (int row = 0; row < subjects.Length; row++)
            for (int i = 0; i < levels.Length; i++)
                map.Layers[0].Items.Add(Stamp(levels[i]) with
                {
                    Points = [new(256 + 512 * i, 145 + row * 277)], Asset = subjects[row],
                    Shadow = true, Outline = row != 2, Size = 280
                });
        using var renderer = new MapRenderer(art);
        using var plate = new SKBitmap(map.Width, map.Height);
        using (var canvas = new SKCanvas(plate)) renderer.Draw(canvas, WorldAtlas.Project(map, false));
        if (Environment.GetEnvironmentVariable("ZHATLAS_GROUNDING_CAPTURE") == "1")
        {
            using var png = plate.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "grounding.png"), png.ToArray());
        }
        // Compare at identical device coordinates. Shifting a sprite by one
        // texture period can change Skia's sampling rounding at antialiased edges.
        using var baseline = new SKBitmap(map.Width, map.Height);
        map.Layers[0].Items = map.Layers[0].Items.Select(i => i with { Grounding = null }).ToList();
        using (var canvas = new SKCanvas(baseline)) renderer.Draw(canvas, WorldAtlas.Project(map, false));
        for (int row = 0; row < subjects.Length; row++)
        {
            int high = 0, low = 0;
            int center = 145 + row * 277;
            for (int y = center - 108; y < center + 116; ++y)
                for (int x = 622; x < 914; ++x)
                {
                    if (baseline.GetPixel(x, y) == plate.GetPixel(x, y)) continue;
                    if (y < center - 30) high++;
                    if (y > center) low++;
                }
            output.WriteLine($"{subjects[row]} · changed above {high}, below {low}");
            Assert.Equal(0, high);
            Assert.True(low > 100);
        }
    }

    [Fact]
    public void PlacementGhostAndBandedPngExportKeepTheFadedFoot()
    {
        var item = Stamp(new(.76f, .46f, .65f)) with
        {
            Shadow = true, Outline = true, Angle = -8, Size = 192, Points = [new(128, 216)]
        };
        var map = Scene(item) with { Width = 256, Height = 512 };
        var data = map.Assets[item.Asset];
        var ghost = PlacementOverlay.Stamp(item.Asset, data, true, true, grounding: item.Grounding)!;
        var plain = PlacementOverlay.Stamp(item.Asset, data, true, true)!;
        Assert.Equal(ghost.Bounds, plain.Bounds);
        Assert.True(ghost.Pixels.Where((_, i) => i % 4 == 3).Sum(x => (long)x) <
                    plain.Pixels.Where((_, i) => i % 4 == 3).Sum(x => (long)x));
        var options = new Options(1024, 2048);
        string outputFile = Path.Combine(Path.GetTempPath(), "zh-ground-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            using var full = SKBitmap.Decode(Exporter.Preview(map, 2048, options));
            Exporter.Save(outputFile, map, options);
            using var bands = SKBitmap.Decode(outputFile);
            var a = full.GetPixelSpan();
            var b = bands.GetPixelSpan();
            int worst = 0, high = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int d = Math.Abs(a[i] - b[i]);
                if (d > 8) high++;
                worst = Math.Max(worst, d);
            }
            output.WriteLine($"Grounded 1024x2048, max {worst}, channels > 8: {high}");
            Assert.True(worst <= 10 && high < 10);
        }
        finally { File.Delete(outputFile); }
    }
}
