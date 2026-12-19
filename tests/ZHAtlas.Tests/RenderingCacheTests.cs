using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class RenderingCacheTests
{
    static SKBitmap Bitmap() => new(680, 280, SKColorType.Bgra8888, SKAlphaType.Premul);

    [Fact]
    public void PagesKeepExactOrderWhenItemsCrossPageBoundaries()
    {
        var scene = new Map { Width = 680, Height = 280 };
        var objects = scene.Layers[0].Items;
        using var actual = Bitmap();
        using var reference = Bitmap();
        using var incremental = new MapRenderer();
        using var full = new MapRenderer();
        void Match()
        {
            incremental.DrawIncremental(actual, scene.Copy());
            using var c = new SKCanvas(reference);
            c.Clear();
            full.Draw(c, scene);
            c.Flush();
            Assert.True(actual.GetPixelSpan().SequenceEqual(reference.GetPixelSpan()));
        }
        for (int i = 0; i < 200; i++)
            objects.Add(new Item
            {
                Kind = Kind.Road,
                Size = 4,
                Shadow = false,
                Color = i % 2 == 0 ? "#674311" : "#006982",
                Points = [new(i * 3, 30 + i % 5), new(i * 3 + 24, 60 + i % 8)]
            });
        Match();
        objects[63] = objects[63] with { Points = [new(52, 250), new(300, 181)] };
        objects[128] = objects[128] with { Opacity = 0 };
        Match();
        objects.RemoveRange(78, 122);
        Match();
        objects.Reverse();
        Match();
        objects.RemoveRange(64, 14);
        Match();
        objects.Insert(0, new Item { Kind = Kind.Text, Text = "Gaël", Points = [new(80, 92)], Size = 28 });
        Match();
        objects.Clear();
        Match();
    }

    [Theory]
    [InlineData("Gué d’Étain", 0, 1)]
    [InlineData("Mill • Ω", 12, 0)]
    [InlineData("Îles de l’ouest", -22, 2)]
    [InlineData("Fjord", 0, 2)]
    public void CachedLabelsMatchTheUncachedTypesetter(string text, int angle, int align)
    {
        var map = new Map { Width = 680, Height = 280 };
        using var actual = Bitmap();
        using var expected = Bitmap();
        using var a = new SKCanvas(actual);
        using var b = new SKCanvas(expected);
        using var renderer = new MapRenderer();
        for (int i = 0; i < 100; i++)
        {
            var label = new Item
            {
                Kind = Kind.Text,
                Text = text,
                TextAlign = align,
                Angle = angle,
                Size = i * .21f + 12,
                Points = [new(339.75f, 113.25f)],
                Italic = i % 2 == 0,
                Glow = i % 11 == 0 ? .35f : 0
            };
            map.Layers[0].Items = [label];
            a.Clear();
            b.Clear();
            renderer.Draw(a, map, transparent: true);
            LabelTypesetter.Draw(b, label);
            a.Flush(); b.Flush();
            Assert.True(actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()), $"Failed at {i}");
        }
    }
}
