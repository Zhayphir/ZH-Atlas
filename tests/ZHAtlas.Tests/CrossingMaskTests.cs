using System.Diagnostics;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class CrossingMaskTests(ITestOutputHelper output)
{
    private const int X = 214, Y = 124;

    private static Item Road() => new()
    {
        Kind = Kind.Road, Style = PathStyle.Railway, Size = 24, Color = "#877258",
        Points = [new(32, Y), new(428, Y)]
    };

    private static Item River(int x = X) => new()
    {
        Kind = Kind.River, Style = PathStyle.River, Size = 62, Color = "#2E97BC",
        Points = [new(x, 32), new(x, 246)]
    };

    private static Item Mark(Kind kind, int x = X, int y = Y) => new()
    {
        Kind = kind, Size = 42, Softness = 0, Points = [new(x, y)]
    };

    private static Map Scene(bool roadFirst, params Item[] marks)
    {
        var first = roadFirst ? Road() : River();
        var last = roadFirst ? River() : Road();
        return new Map
        {
            Width = 640, Height = 320,
            Layers = [new() { Items = [first, .. marks] }, new() { Items = [last] }]
        };
    }

    private static SKBitmap Surface() => new(640, 320, SKColorType.Bgra8888, SKAlphaType.Premul);

    private static SKBitmap Render(Map map, bool player = false, bool omitDeck = false)
    {
        if (omitDeck)
        {
            map = map.Copy();
            foreach (var layer in map.Layers)
                layer.Items = layer.Items.Select(i => i.HasBridges ? i with { AutoBridge = false } : i).ToList();
        }
        var image = Surface();
        using var renderer = new MapRenderer();
        using var c = new SKCanvas(image);
        c.Clear(SKColors.Transparent);
        renderer.Draw(c, map, player: player, transparent: true);
        return image;
    }

    private static void ExpectDeck(Map map, bool present, bool player = false)
    {
        using var actual = Render(map, player);
        using var baseline = Render(map, player, omitDeck: true);
        if (present) Assert.NotEqual(baseline.GetPixel(X, Y), actual.GetPixel(X, Y));
        else Assert.True(baseline.GetPixelSpan().SequenceEqual(actual.GetPixelSpan()),
            "A fully hidden center must not leave a deck or detached abutments.");
    }

    [Theory]
    [InlineData(true, Kind.Erase)]
    [InlineData(false, Kind.Erase)]
    [InlineData(true, Kind.MaskHide)]
    [InlineData(false, Kind.MaskHide)]
    public void HiddenCenterSuppressesTheEntireBridgeInEitherOrder(bool roadFirst, Kind kind)
    {
        var map = Scene(roadFirst, Mark(kind));
        ExpectDeck(map, false);
        map.Layers[0].Items[1] = Mark(kind) with { Secret = true };
        ExpectDeck(map, false);
        ExpectDeck(map, true, player: true);
        Assert.Equal(Exporter.Preview(Scene(roadFirst), 320, new Options(640, 320, Player: true)),
            Exporter.Preview(map, 320, new Options(640, 320, Player: true)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InversionAndRevealUseChronologicalMaskOrderAndIgnoreDisabledMasks(bool roadFirst)
    {
        var hide = Mark(Kind.MaskHide, X, Y + 8);
        var reveal = Mark(Kind.MaskReveal, X, Y - 8);
        var map = Scene(roadFirst, hide, reveal);
        var layer = map.Layers[0];
        layer.SortY = true;
        ExpectDeck(map, true);
        layer.MaskInverted = true;
        ExpectDeck(map, false);
        layer.Items[2] = reveal with { Secret = true };
        ExpectDeck(map, true, player: true);
        layer.MaskEnabled = false;
        ExpectDeck(map, true);
        layer.MaskEnabled = true;
        layer.Items.RemoveAt(2);
        ExpectDeck(map, true);
        layer.Items[1] = Mark(Kind.MaskHide, X + 95);
        ExpectDeck(map, false);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SameLayerOnlyReplaysErasersBetweenTheTwoParticipants(bool roadFirst)
    {
        var map = Scene(roadFirst);
        var first = map.Layers[0].Items[0];
        var last = map.Layers[1].Items[0];
        var erase = Mark(Kind.Erase);
        map.Layers = [new() { Items = [first, erase, last] }];
        ExpectDeck(map, false);
        map.Layers[0].Items = [erase, first, last];
        ExpectDeck(map, true);
        map.Layers[0].Items = [erase with { Points = [new(X, Y - 6)] }, Road(), River()];
        map.Layers[0].SortY = true; // River, eraser, then road.
        ExpectDeck(map, false);
        map.Layers[0].Items[0] = erase with { Points = [new(X, 14), new(X, Y)] };
        ExpectDeck(map, true);
    }

    [Theory]
    [InlineData(Kind.Erase)]
    [InlineData(Kind.MaskHide)]
    public void PartialMaskOnlyRemovesItsOwnPixelsAndNeverErasesTheOtherLayer(Kind kind)
    {
        var cut = Mark(kind, X + 32) with { Size = 23 };
        var map = Scene(false, cut);
        using var partial = Render(map);
        using var baseline = Render(map, omitDeck: true);
        using var full = Render(Scene(false));
        Assert.Equal(baseline.GetPixel(X + 32, Y), partial.GetPixel(X + 32, Y));
        Assert.NotEqual(full.GetPixel(X + 32, Y), partial.GetPixel(X + 32, Y));
        Assert.Equal(full.GetPixel(X, Y), partial.GetPixel(X, Y));
        Assert.Equal(255, partial.GetPixel(X + 32, Y).Alpha);
        map.Layers[0].Items[1] = Mark(kind) with { Opacity = .5f };
        using var faded = Render(map);
        Assert.NotEqual(full.GetPixel(X, Y), faded.GetPixel(X, Y));
        Assert.NotEqual(baseline.GetPixel(X, Y), faded.GetPixel(X, Y));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ErasedBranchDoesNotLengthenTheSurvivingBridgeAtAConfluence(bool last)
    {
        var hidden = River(X + 52);
        var map = Scene(false);
        map.Layers.Insert(last ? 2 : 0, new Layer { Items = [hidden, Mark(Kind.Erase, X + 52) with { Size = 1000 }] });
        using var visible = Render(map);
        using var expected = Render(Scene(false));
        Assert.True(expected.GetPixelSpan().SequenceEqual(visible.GetPixelSpan()));
    }

    [Fact]
    public void IncrementalEditsRemoveAndRestoreTheDeckWithoutAStaleTerrainMask()
    {
        var eraser = Mark(Kind.Erase, X + 145) with { Size = 36, Clip = Clip.Land };
        var map = Scene(true, eraser);
        using var renderer = new MapRenderer();
        using var image = Surface();
        SKRectI Check(bool expected, bool player = false)
        {
            var dirty = renderer.DrawIncremental(image, map, player: player, transparent: true);
            Assert.False(dirty.IsEmpty);
            using var reference = Render(map, player);
            using var without = Render(map, player, omitDeck: true);
            Assert.True(reference.GetPixelSpan().SequenceEqual(image.GetPixelSpan()), "Stale preview pixels");
            Assert.Equal(!expected, image.GetPixelSpan().SequenceEqual(without.GetPixelSpan()));
            Assert.True(renderer.DrawIncremental(image, map, player: player, transparent: true).IsEmpty);
            return dirty;
        }

        Check(true);
        var items = map.Layers[0].Items;
        items[1] = eraser with { Points = [new(X, Y)] };
        Check(true); // Eraser only touches land. The current map is ocean.
        items.Add(Mark(Kind.Land) with { Size = 164, Roughness = 0 });
        Check(false);
        items[1] = eraser;
        var changed = Check(true);
        Assert.InRange(changed.Width, 1, map.Width - 1);
        Assert.InRange(changed.Height, 1, map.Height - 1);
        items[1] = eraser with { Points = [new(X, Y)], Secret = true };
        Check(false);
        Check(true, player: true);
        Check(false);
        items.RemoveAt(2);
        Check(true);
        items[1] = Mark(Kind.MaskHide);
        Check(false);
        map.Layers[0].MaskInverted = true;
        Check(true);
    }

    [Fact]
    public void SoftClippedDeckIsStableAcrossTranslatedExportBands()
    {
        var map = Scene(false, Mark(Kind.MaskHide, X + 30) with
        {
            Size = 24, Pressure = [.71f, 1], Softness = .6f, Points = [new(X + 30, Y - 12), new(X + 27, Y + 11)]
        });
        var options = new Options(2560, 1280, Transparent: true,
            Region: SKRect.Create(0, -132, 640, 320)); // The deck center lands on y = 1024.
        var dir = Directory.CreateTempSubdirectory("AtlasMaskedBridge-");
        try
        {
            string path = Path.Combine(dir.FullName, "deck.png");
            Exporter.Save(path, map, options);
            using var banded = SKBitmap.Decode(path);
            using var full = SKBitmap.Decode(Exporter.Preview(map, options.Width, options));
            int worst = 0, sum = 0;
            for (int y = 1016; y < 1032; ++y)
                for (int i = 640 * 4; i < 1080 * 4; ++i)
                {
                    int p = y * full.RowBytes + i;
                    int d = Math.Abs(full.GetPixelSpan()[p] - banded.GetPixelSpan()[p]);
                    sum += d;
                    worst = Math.Max(worst, d);
                }
            double average = sum / (440d * 16 * 4);
            output.WriteLine($"Guarded bridge strip: peak {worst}, mean {average:F5}.");
            Assert.True(worst <= 8 && average < .02, $"peak {worst}, mean {average:F5}");
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void ReplanningMaskedNetworkLeavesDistantDecksIntact()
    {
        var map = Scene(false);
        map.Layers[0].Items = Enumerable.Range(0, 16)
            .Select(i => River(44 + 35 * i) with { Size = 9, Smooth = false }).ToList();
        map.Layers[0].Items.Add(Mark(Kind.MaskHide, 235, 166) with { Softness = .35f });
        map.Layers[1].Items = Enumerable.Range(0, 9).Select(i => Road() with
        {
            Points = [new(21, 47 + i * 22), new(596, 47 + i * 22)], Size = 5, Smooth = false
        }).ToList();
        using var renderer = new MapRenderer();
        using var image = Surface();
        renderer.DrawIncremental(image, map, transparent: true);
        long ticks = 0;
        for (int i = 0; i < 20; i++)
        {
            map.Layers[1].Items[0] = Road() with
            {
                Points = [new(21, 47 + (i % 2)), new(596, 47)], Size = 5, Smooth = false
            };
            long t = Stopwatch.GetTimestamp();
            var delta = renderer.DrawIncremental(image, map, transparent: true);
            ticks += Stopwatch.GetTimestamp() - t;
            Assert.InRange(delta.Height, 1, 100);
        }
        output.WriteLine($"144 crossings with a soft mask, moving one road, mean {ticks * 50d / Stopwatch.Frequency:F3} ms.");
        using var expected = Render(map);
        Assert.True(expected.GetPixelSpan().SequenceEqual(image.GetPixelSpan()));
    }
}
