using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class CrossingSceneTests
{
    private static Item Road(float y = 112) => new()
    {
        Kind = Kind.Road, Style = PathStyle.Railway, Size = 32,
        Points = [new(15, y), new(480, y)], Color = "#786458"
    };

    private static Item River(float x = 248) => new()
    {
        Kind = Kind.River, Style = PathStyle.Rapids, Size = 70,
        Points = [new(x, 1), new(x, 254)], Color = "#387ABB"
    };

    private static Map Scene(params Item[] items) => new()
    {
        Width = 512, Height = 256,
        Layers = items.Select(i => new Layer { Items = [i] }).ToList()
    };

    private static SKBitmap Surface() => new(512, 256, SKColorType.Bgra8888, SKAlphaType.Premul);

    private static SKBitmap Render(Map map, bool player = false)
    {
        using var renderer = new MapRenderer();
        var image = Surface();
        using var c = new SKCanvas(image);
        c.Clear(SKColors.Transparent);
        renderer.Draw(c, map, player: player, transparent: true);
        return image;
    }

    private static void Same(SKBitmap expected, SKBitmap actual)
    {
        if (expected.GetPixelSpan().SequenceEqual(actual.GetPixelSpan())) return;
        for (int y = 0; y < expected.Height; ++y)
            for (int x = 0; x < expected.Width; ++x)
            {
                var a = expected.GetPixel(x, y);
                var b = actual.GetPixel(x, y);
                Assert.True(a == b, $"Mismatch at ({x},{y}): {a} vs {b}");
            }
        Assert.Fail("Different raw premultiplied pixels.");
    }

    [Fact]
    public void AConfluenceDrawsOneDeckEvenWhenBothRiversWerePaintedLast()
    {
        var road = Road();
        var branches = new[] { River(205), River(267) };
        Assert.Equal(1, Bridges.Count(road, branches));
        using var actual = Render(Scene(road, branches[0], branches[1]));
        using var expected = Render(Scene(road with { AutoBridge = false }, branches[0], branches[1]));
        using (var canvas = new SKCanvas(expected)) Bridges.Draw(canvas, road, branches, null);
        Same(expected, actual);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void HigherObjectDrawsBridgeOverBothParticipants(bool roadFirst, bool singleLayer)
    {
        var road = Road();
        var river = River();
        var map = roadFirst ? Scene(road, river) : Scene(river, road);
        if (singleLayer) map.Layers = [new() { Items = [.. map.Layers.SelectMany(x => x.Items)] }];
        using var enabled = Render(map);
        var first = map.Layers[0];
        var roadLayer = singleLayer || roadFirst ? first : map.Layers[1];
        roadLayer.Items[roadLayer.Items.IndexOf(road)] = road with { AutoBridge = false };
        using var baseline = Render(map);
        Assert.NotEqual(baseline.GetPixel(248, 112), enabled.GetPixel(248, 112));
        using (var canvas = new SKCanvas(baseline)) Bridges.Draw(canvas, road, [river], null);
        Same(baseline, enabled);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void PlayerCannotInferASecretRoadOrRiverFromADeck(bool roadSecret, bool layerSecret)
    {
        var hidden = roadSecret ? Road() : River();
        var visible = roadSecret ? River() : Road();
        var map = Scene(hidden with { Secret = !layerSecret }, visible);
        map.Layers[0].Secret = layerSecret;
        using var gm = Render(map);
        using var safe = Render(Scene(visible));
        using var player = Render(map, player: true);
        Same(safe, player);
        Assert.NotEqual(safe.GetPixel(248, 112), gm.GetPixel(248, 112));
        var options = new Options(512, 256, Player: true, Transparent: true);
        Assert.Equal(Exporter.Preview(Scene(visible), 512, options), Exporter.Preview(map, 512, options));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EarlierLayerClippedAwayAtSeaLeavesNoFloatingBridge(bool hiddenRoad)
    {
        var visible = hiddenRoad ? River() : Road();
        var map = Scene(hiddenRoad ? Road() : River(), visible);
        map.Layers[0].Clip = Clip.Land;
        using var expected = Render(Scene(visible));
        using var actual = Render(map);
        Same(expected, actual);
    }

    [Fact]
    public void EarlierRiverLayerOpacityFadesTheBridgeWithTheWater()
    {
        var map = Scene(River(), Road());
        map.Layers[0].Opacity = .3f;
        using var actual = Render(map);
        using var expected = Render(Scene(River() with { Opacity = .3f }, Road()));
        // The opaque ballast occludes both river layers. Only the deck contributes here.
        for (int x = 226; x < 270; ++x) Assert.Equal(expected.GetPixel(x, 112), actual.GetPixel(x, 112));
    }

    [Fact]
    public void LocalCrossingEditsOnlyInvalidateTheirPartOfTheMap()
    {
        var smallRoad = Road() with { Size = 8, Points = [new(35, 90), new(255, 90)] };
        var water = River() with { Size = 18, Points = [new(115, 40), new(115, 140)] };
        var map = Scene(water, smallRoad);
        using var renderer = new MapRenderer();
        using var image = Surface();
        renderer.DrawIncremental(image, map, transparent: true);
        map.Layers[0].Items[0] = water with { Points = [new(143, 40), new(143, 140)] };
        var delta = renderer.DrawIncremental(image, map, transparent: true);
        Assert.InRange(delta.Width, 1, 210);
        Assert.InRange(delta.Height, 1, 210);
        using var expected = Render(map);
        Same(expected, image);
    }

    [Fact]
    public void NetworkEditsAndAudienceChangesLeaveNoGhostsInThePersistentPreview()
    {
        var map = Scene(Road(), River());
        using var renderer = new MapRenderer();
        using var image = Surface();
        void Check(bool player = false)
        {
            var dirty = renderer.DrawIncremental(image, map, player: player, transparent: true);
            Assert.False(dirty.IsEmpty);
            using var reference = Render(map, player);
            Same(reference, image);
            Assert.True(renderer.DrawIncremental(image, map, player: player, transparent: true).IsEmpty);
        }

        Check();
        var old = image.GetPixel(248, 112);
        map.Layers[1].Items[0] = River(372);
        Check();
        Assert.NotEqual(old, image.GetPixel(248, 112));
        map.Layers[0].Items[0] = Road(180);
        Check();
        map.Layers[1].Items[0] = River(372) with { Secret = true };
        Check();
        Check(player: true);
        Check();
        map.Layers[1].Visible = false;
        Check();
        map.Layers[1].Visible = true;
        Check();
        map.Layers[0].Items[0] = Road(180) with { AutoBridge = false };
        Check();
        map.Layers[0].Items[0] = Road(180) with { AutoBridge = true };
        Check();
        map.Layers.Reverse();
        Check();
        map.Layers[0].Items.Clear();
        Check();
    }

    [Fact]
    public void SortedMixedLayerUsesActualPaintOrderAndSkipsOffScreenCandidates()
    {
        var road = Road();
        var river = River();
        var map = Scene();
        var extras = Enumerable.Range(0, 45).SelectMany(i =>
            new[] { River(700 + i * 17), Road(500 + i * 12) });
        map.Layers.Add(new Layer { SortY = true, Items = [road, .. extras, river] });
        using var actual = Render(map);
        using var expected = Render(Scene(river, road));
        Same(expected, actual);
    }
}
