using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class PlacementOverlayTests
{
    static byte Alpha(PlacementRaster image, float x, float y)
    {
        var bounds = image.Bounds;
        int column = (int)Math.Floor((x - bounds.Left) * image.Width / bounds.Width);
        int row = (int)Math.Floor((y - bounds.Top) * image.Height / bounds.Height);
        if (column < 0 || column >= image.Width || row < 0 || row >= image.Height) return 0;
        return image.Pixels[(row * image.Width + column) * 4 + 3];
    }

    [Fact]
    public void CachedImagePreservesRealPixelsAndAspectIncludingEffectMargins()
    {
        using var art = new SKBitmap(120, 60);
        art.Erase(SKColors.Transparent);
        using (var c = new SKCanvas(art))
        using (var pen = new SKPaint { Color = SKColors.Red })
            c.DrawRect(0, 0, 60, 60, pen);
        using var png = art.Encode(SKEncodedImageFormat.Png, 100);
        var data = png.ToArray();
        var normal = Assert.IsType<PlacementRaster>(PlacementOverlay.Stamp("u-private", data, false, false));
        Assert.Equal(1, normal.Bounds.Width);
        Assert.Equal(.5f, normal.Bounds.Height);
        Assert.Equal(255, Alpha(normal, -.22f, .1f));
        Assert.Equal(0, Alpha(normal, .22f, .1f));
        Assert.Equal(255, normal.Pixels[((normal.Height / 2) * normal.Width + normal.Width / 4) * 4 + 2]);
        var styled = Assert.IsType<PlacementRaster>(PlacementOverlay.Stamp("u-private", data, true, true));
        Assert.Equal(128f / 120, styled.Bounds.Width, 5);
        Assert.Equal(68f / 120, styled.Bounds.Height, 5);
        Assert.True(Alpha(styled, .005f, .1f) > 0);
        Assert.InRange(styled.Width * styled.Height, 1, 768 * 768);
        Assert.Null(PlacementOverlay.Stamp("../outside", null, false, false));
    }

    [Theory]
    [InlineData(Kind.Land)]
    [InlineData(Kind.Water)]
    public void WindingContoursRetainHolesAndRetracedBridges(Kind kind)
    {
        var shape = new Item
        {
            Kind = kind, Size = 0,
            Points = [new(0, 0), new(180, 0), new(180, 160), new(0, 160), new(0, 0),
                new(56, 56), new(56, 106), new(106, 106), new(106, 56), new(56, 56), new(0, 0)]
        };
        var image = PlacementOverlay.Terrain(shape, 1);
        Assert.Equal(0, Alpha(image, 75, 75));
        Assert.InRange(Alpha(image, 26, 60), 50, 80);
        Assert.InRange(Alpha(image, 26, 26), 50, 80);
        Assert.True(Alpha(image, 0, 78) > 200);
        Assert.True(Alpha(image, 56, 78) > 200);
    }

    [Fact]
    public void VariableWidthBrushUsesTruePressureAndBoundsEvenOffMap()
    {
        var brush = new Item
        {
            Kind = Kind.Land, Size = 60, Points = [new(-60, 10), new(140, 10)], Pressure = [.1f, 1f]
        };
        var image = PlacementOverlay.Terrain(brush, 2);
        Assert.True(Alpha(image, -60, 10) > 0);
        Assert.Equal(0, Alpha(image, -60, 23));
        Assert.True(Alpha(image, 140, 23) > 0);
        Assert.Equal(0, Alpha(image, 140, 43));
        Assert.True(image.Bounds.Left < -63 && image.Bounds.Right > 170);
    }

    [Fact]
    public void SingleDabAndHugePolygonStayWithinTheRequestedBitmapBudget()
    {
        var dab = new Item { Kind = Kind.Water, Size = 120, Points = [new(32, 10)] };
        var stamp = PlacementOverlay.Terrain(dab, 1);
        Assert.True(Alpha(stamp, 32, 10) > 0);
        Assert.Equal(0, Alpha(stamp, 80, 58));
        var lake = dab with { Size = 0, Points = [new(0, 0), new(16384, 0), new(16000, 16000)] };
        var mask = PlacementOverlay.Terrain(lake, 12, 384);
        Assert.InRange(mask.Width, 1, 384);
        Assert.InRange(mask.Height, 1, 384);
        Assert.True(Alpha(mask, 10000, 8000) > 0);
        Assert.Equal(0, Alpha(mask, 1000, 8000));
    }
}
