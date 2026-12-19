using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;
using SkiaSharp;

namespace ZHAtlas.Tests;

public sealed class LayerBlendTests
{
    [Theory]
    [InlineData(Blend.Normal)]
    [InlineData(Blend.Multiply)]
    [InlineData(Blend.Screen)]
    [InlineData(Blend.Overlay)]
    [InlineData(Blend.Darken)]
    [InlineData(Blend.Lighten)]
    [InlineData(Blend.SoftLight)]
    [InlineData(Blend.HardLight)]
    [InlineData(Blend.ColorDodge)]
    [InlineData(Blend.ColorBurn)]
    [InlineData(Blend.Difference)]
    [InlineData(Blend.Exclusion)]
    [InlineData(Blend.Hue)]
    [InlineData(Blend.Saturation)]
    [InlineData(Blend.Color)]
    [InlineData(Blend.Luminosity)]
    public void ColoredLayersRespectModeAndOpacity(Blend blend)
    {
        static Item Spot(string ink) => new()
        {
            Kind = Kind.Paint, Points = [new(64, 64)], Size = 56, Softness = 0, Color = ink
        };
        const string ground = "#2D65CF", source = "#CA943A";
        var map = new Map
        {
            Width = 128, Height = 128, Vignette = 0,
            Layers = [new Layer { Items = [Spot(ground)] }, new Layer { Blend = blend, Items = [Spot(source)] }]
        };
        using var renderer = new MapRenderer();
        using var pixels = new SKBitmap(128, 128);
        using var canvas = new SKCanvas(pixels);
        using var expected = new SKBitmap(1, 1);
        using var reference = new SKCanvas(expected);
        var mode = blend == Blend.Normal ? SKBlendMode.SrcOver : Enum.Parse<SKBlendMode>(blend.ToString());
        foreach (byte alpha in new byte[] { 255, 170, 0 })
        {
            map.Layers[1].Opacity = alpha / 255f;
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, map, transparent: true);
            reference.Clear(SKColor.Parse(ground));
            using var paint = new SKPaint { BlendMode = mode, Color = SKColor.Parse(source).WithAlpha(alpha) };
            reference.DrawPaint(paint);
            var a = pixels.GetPixel(64, 64);
            var b = expected.GetPixel(0, 0);
            Assert.Equal(255, a.Alpha);
            Assert.InRange(Math.Abs(a.Red - b.Red), 0, 2);
            Assert.InRange(Math.Abs(a.Green - b.Green), 0, 2);
            Assert.InRange(Math.Abs(a.Blue - b.Blue), 0, 2);
        }
    }
}
