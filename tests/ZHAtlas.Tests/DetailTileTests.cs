using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class DetailTileTests
{
    static readonly string Stamps = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps"));
    const int Edge = MapRenderer.DetailEdge;
    static readonly SKRectI Center = SKRectI.Create(Edge, Edge, Edge, Edge);
    static readonly DetailGrid Four = new(4);
    static SKBitmap Image(int width, int height) => new(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
    static Map Scene()
    {
        var map = new Map { Width = 600, Height = 400 };
        map.Layers[0].Items =
        [
            new() { Kind = Kind.Land, Size = 295, Points = [new(185, 154)] },
            new() { Kind = Kind.Paint, Size = 35, Points = [new(30, 92), new(225, 110)], Asset = "sand",
                Clip = Clip.Land, TextureScale = .75f, Angle = 32, TextureOffset = new(8, 13) },
            new() { Kind = Kind.River, Size = 6, Color = "#1E97B7", Points = [new(20, 107), new(96, 98), new(260, 142)] },
            new() { Kind = Kind.Text, Text = "Sur la côte", Size = 21, Points = [new(94, 150)] },
            new() { Kind = Kind.Stamp, Asset = "zh-castle", Points = [new(98, 89)], Size = 32 },
        ];
        return map;
    }

    [Theory]
    [InlineData(4f, 0f, 0f)]
    [InlineData(2.25f, .5f, .25f)]
    public void SeparatePansKeepTextureAndVectorEdgesAligned(float scale, float phaseX, float phaseY)
    {
        var map = Scene();
        using var overview = Image(300, 200);
        using var live = new MapRenderer(Stamps);
        using var full = new MapRenderer(Stamps);
        live.DrawIncremental(overview, map);
        var grid = new DetailGrid(scale, phaseX, phaseY);
        // Force four independent draws including AA over each tile boundary.
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                Assert.Equal(1, live.DrawDetails(grid, SKRectI.Create(x * Edge, y * Edge, 50, 50)).Rendered);
        var frame = live.DrawDetails(grid, SKRectI.Create(2 * Edge, 2 * Edge));
        Assert.Equal(0, frame.Rendered);
        using var image = Image(2 * Edge, 2 * Edge);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(phaseX, phaseY);
        canvas.Scale(scale, scale);
        full.Draw(canvas, map);
        canvas.Flush();
        long error = 0, seamError = 0;
        var pixels = image.GetPixelSpan();
        foreach (var block in frame.Tiles)
        {
            var bytes = block.Pixels.Span;
            for (int row = 0; row < Edge; row++)
            {
                int y = block.Bounds.Top + row;
                for (int column = 0; column < Edge * 4; column++)
                {
                    int x = block.Bounds.Left + column / 4;
                    int diff = Math.Abs(pixels[y * image.RowBytes + block.Bounds.Left * 4 + column] - bytes[row * Edge * 4 + column]);
                    error += diff;
                    if (Math.Abs(Edge - x) < 2 || Math.Abs(Edge - y) < 2) seamError += diff;
                }
            }
        }
        Assert.InRange(error / (double)image.ByteCount, 0, .15);
        Assert.InRange(seamError / (double)(image.Width * 6 * 4), 0, .2);
        Assert.True(live.DrawIncremental(overview, map.Copy()).IsEmpty);
    }

    [Fact]
    public void LocalChangeInvalidatesOverlappingTilesAtEveryScale()
    {
        var map = new Map { Width = 650, Height = 400 };
        map.Layers[0].Items.Add(new Item { Kind = Kind.Paint, Points = [new(144, 130)], Size = 14 });
        using var image = Image(325, 200);
        using var live = new MapRenderer(Stamps);
        live.DrawIncremental(image, map);
        var area = SKRectI.Create(3 * Edge, 2 * Edge);
        var other = new DetailGrid(2, .5f, .25f);
        Assert.Equal(6, live.DrawDetails(Four, area).Rendered);
        Assert.Equal(6, live.DrawDetails(other, area).Rendered);
        Assert.True(live.DetailsCached(Four, area));
        map = map.Copy();
        var items = map.Layers[0].Items;
        items[0] = items[0] with { Color = "#CC1122" };
        live.DrawIncremental(image, map);
        Assert.False(live.DetailsCached(Four, Center));
        Assert.Equal(1, live.DrawDetails(Four, area).Rendered);
        Assert.Equal(1, live.DrawDetails(other, area).Rendered);
        Assert.Equal(0, live.DrawDetails(Four, area).Rendered);
        map = map.Copy();
        map.Saturation = .8f;
        live.DrawIncremental(image, map);
        Assert.Equal(6, live.DrawDetails(Four, area).Rendered);
    }

    [Fact]
    public void PlayerSwitchPurgesPrivatePixelsAndCachedScales()
    {
        var map = Scene();
        map.Layers[0].Items.Add(new Item { Kind = Kind.Paint, Points = [new(144, 144)], Size = 75, Color = "#FF0040", Secret = true });
        using var image = Image(600, 400);
        using var live = new MapRenderer(Stamps);
        live.DrawIncremental(image, map);
        var secret = live.DrawDetails(Four, Center);
        live.DrawIncremental(image, map, player: true);
        Assert.False(live.DetailsCached(Four, Center));
        var safe = live.DrawDetails(Four, Center);
        Assert.False(secret.Tiles[0].Pixels.Span.SequenceEqual(safe.Tiles[0].Pixels.Span));
        using var fresh = new MapRenderer(Stamps);
        using var second = Image(600, 400);
        fresh.DrawIncremental(second, map, player: true);
        Assert.True(fresh.DrawDetails(Four, Center).Tiles[0].Pixels.Span.SequenceEqual(safe.Tiles[0].Pixels.Span));
    }

    [Fact]
    public void CacheIsBoundedAndClampsToMap()
    {
        using var image = Image(384, 192);
        using var live = new MapRenderer(Stamps);
        Assert.Throws<InvalidOperationException>(() => live.DrawDetails(Four, Center));
        live.DrawIncremental(image, new Map { Width = 384, Height = 192 });
        Assert.Empty(live.DrawDetails(Four, new(-200, -200, -50, -50)).Tiles);
        Assert.Throws<ArgumentOutOfRangeException>(() => live.DrawDetails(new(64), SKRectI.Create(5000, 5000)));
        Assert.Throws<ArgumentOutOfRangeException>(() => live.DrawDetails(new(float.NaN), Center));
        Assert.Throws<OperationCanceledException>(() => live.DrawDetails(Four, Center, new CancellationToken(true)));
        var first = live.DrawDetails(Four, Center);
        for (int i = 0; i < 8; i++)
            live.DrawDetails(new(4, i / 8f), SKRectI.Create(4 * Edge, 2 * Edge));
        live.DrawDetails(new(4, .99f), Center);
        Assert.False(live.DetailsCached(Four, Center));
        live.ClearDetails();
        Assert.Equal(1, live.DrawDetails(Four, Center).Rendered);
        Assert.Equal(Edge * Edge * 4, first.Tiles[0].Pixels.Length);
        var partial = live.DrawDetails(new(3.1f), SKRectI.Create(1800, 1900));
        Assert.Equal(1191, partial.Bounds.Right);
        Assert.Equal(596, partial.Bounds.Bottom);
    }
}
