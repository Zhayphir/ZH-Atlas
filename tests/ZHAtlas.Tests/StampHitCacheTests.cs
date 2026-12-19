using System.Diagnostics;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class StampHitCacheTests(ITestOutputHelper output)
{
    static readonly string Stamps = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps"));
    static Item ItemAt(string asset = "u-local", float x = 50, float y = 50) => new()
    {
        Kind = Kind.Stamp,
        Points = [new(x, y)],
        Asset = asset,
        Size = 20,
        Shadow = false,
        Outline = false
    };

    static byte[] Quarter(int width = 20, int height = 40, bool right = false,
        SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var pixels = new SKBitmap(width, height);
        pixels.Erase(SKColors.Transparent);
        using var canvas = new SKCanvas(pixels);
        using var pen = new SKPaint { Color = SKColors.Red };
        canvas.DrawRect(right ? width / 2 : 0, 0, width / 2, height / 2, pen);
        using var data = pixels.Encode(format, 100);
        return data.ToArray();
    }

    [Fact]
    public void RotationsAndReflectionsUseTheActualNonSquareAlpha()
    {
        var cache = new StampHitCache();
        var item = ItemAt();
        var map = new Map { Assets = { [item.Asset] = Quarter() } };
        Assert.Equal(2, cache.Aspect(map, item));
        Assert.Equal((new Pt(40, 30), new Pt(60, 70)), cache.Bounds(map, item));
        Assert.False(cache.Hit(map, item, new(41, 20)));
        Assert.Equal(0, cache.Decodes);
        Assert.True(cache.Hit(map, item, new(45, 35)));
        Assert.False(cache.Hit(map, item, new(55, 35)));
        Assert.False(cache.Hit(map, item, new(45, 65)));
        Assert.True(cache.Hit(map, item with { FlipX = true }, new(55, 35)));
        Assert.True(cache.Hit(map, item with { FlipX = true, FlipY = true }, new(55, 65)));
        var rotated = item with { Angle = 90 };
        Assert.True(cache.Hit(map, rotated, new(65, 45)));
        Assert.False(cache.Hit(map, rotated, new(35, 45)));
        var (min, max) = cache.Bounds(map, rotated with { Shadow = true, Outline = true });
        Assert.Equal(26, min.X, 3);
        Assert.Equal(36, min.Y, 3);
        Assert.Equal(74, max.X, 3);
        Assert.Equal(64, max.Y, 3);
        Assert.False(cache.Hit(map, item with { Shadow = true }, new(52, 52)));
        Assert.False(cache.Hit(map, item with { Opacity = 0 }, new(45, 35)));
        Assert.False(cache.Hit(map, item with { Opacity = .001f }, new(45, 35)));
        Assert.Equal(1, cache.Decodes);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Webp, true)]
    [InlineData(SKEncodedImageFormat.Jpeg, false)]
    public void ImportedAspectAndOpacitySurviveDownsampling(SKEncodedImageFormat format, bool transparent)
    {
        var cache = new StampHitCache();
        var item = ItemAt();
        var map = new Map { Assets = { [item.Asset] = Quarter(220, 440, format: format) } };
        Assert.Equal(2, cache.Aspect(map, item));
        Assert.True(cache.Hit(map, item, new(45, 35)));
        Assert.Equal(!transparent, cache.Hit(map, item, new(55, 65)));
        Assert.False(cache.Hit(map, item, new(55, 75)));
        Assert.Equal(transparent ? 1 : 0, cache.Decodes);
    }

    [Fact]
    public void TransparentTopStampLetsTheClickReachTheUnderlyingItem()
    {
        var cache = new StampHitCache();
        var back = ItemAt();
        var front = back with { Id = Guid.NewGuid(), FlipX = true };
        var map = new Map { Assets = { [back.Asset] = Quarter() } };
        map.Layers[0].Items.AddRange([back, front]);
        var hit = map.Layers[0].Items.LastOrDefault(i => cache.Hit(map, i, new(45, 35)));
        Assert.Same(back, hit);
        Assert.Same(front, map.Layers[0].Items.LastOrDefault(i => cache.Hit(map, i, new(55, 35))));
        Assert.Null(map.Layers[0].Items.LastOrDefault(i => cache.Hit(map, i, new(45, 65))));
        Assert.Equal(1, cache.Decodes);
    }

    [Fact]
    public void ReplacedImagesRefreshButSharedProjectCopiesReuseManagedAlpha()
    {
        var cache = new StampHitCache();
        var item = ItemAt();
        var first = new Map { Assets = { [item.Asset] = Quarter() } };
        var second = first.Copy();
        Assert.True(cache.Hit(first, item, new(45, 42)));
        Assert.True(cache.Hit(second, item, new(45, 42)));
        Assert.Equal(1, cache.Decodes);
        second.Assets[item.Asset] = Quarter(20, 20, true);
        Assert.False(cache.Hit(second, item, new(45, 42)));
        Assert.Equal(1, cache.Aspect(second, item));
        Assert.True(cache.Hit(second, item, new(55, 42)));
        Assert.True(cache.Hit(first, item, new(45, 42)));
        Assert.Equal(3, cache.Decodes);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void CacheEvictsOldPlanesAndRejectedCandidatesPerformNoFileWork()
    {
        var cache = new StampHitCache();
        var map = new Map();
        for (int i = 0; i < 1000; i++)
            Assert.False(cache.Hit(map, ItemAt("missing" + i), new(600, 50)));
        Assert.Equal(0, cache.Count);
        Assert.True(cache.Hit(map, ItemAt("missing"), new(50, 50)));
        Assert.Equal(0, cache.Decodes);
        var source = Quarter(200, 180);
        for (int i = 0; i < 300; i++)
        {
            var item = ItemAt("u-" + i);
            map.Assets[item.Asset] = source;
            Assert.True(cache.Hit(map, item, new(45, 45)));
        }
        Assert.InRange(cache.Count, 1, 256);
        Assert.True(cache.Hit(map, ItemAt("u-0"), new(45, 45)));
        Assert.Equal(301, cache.Decodes);
    }

    [Fact]
    public void OneColdClickAcross10000StampsDecodesOnlyNearbyImages()
    {
        var names = Directory.EnumerateFiles(Stamps, "*.png").Select(path => Path.GetFileNameWithoutExtension(path))
            .Order(StringComparer.Ordinal).ToArray();
        Assert.NotEmpty(names);
        var map = new Map();
        var items = map.Layers[0].Items;
        for (int row = 0; row < 100; row++)
            for (int col = 0; col < 100; col++)
                items.Add(ItemAt(names[(col * 100 + row) % names.Length], col * 24 + 12, row * 16 + 8) with { Size = 17 });
        items[0] = ItemAt("u-local", 12, 8) with { Size = 17 };
        map.Assets["u-local"] = Quarter();
        var cache = new StampHitCache(Stamps);
        bool Click() => items.LastOrDefault(i => cache.Hit(map, i, new(8, 4))) != null;
        long started = Stopwatch.GetTimestamp();
        bool hit = Click();
        var elapsed = Stopwatch.GetElapsedTime(started);
        Assert.True(hit);
        Assert.InRange(cache.Decodes, 1, 5);
        Assert.InRange(cache.Count, 1, 100);
        long first = cache.Decodes;
        var times = new List<double>();
        for (int i = 0; i < 31; i++)
        {
            started = Stopwatch.GetTimestamp();
            hit = Click();
            times.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            Assert.True(hit);
        }
        Assert.Equal(first, cache.Decodes);
        times.Sort();
        output.WriteLine($"10,000 stamps · first {elapsed.TotalMilliseconds:F2} ms · warm median {times[15]:F2} ms · " +
            $"{cache.Count} headers · {first} alpha decodes");
    }
}
