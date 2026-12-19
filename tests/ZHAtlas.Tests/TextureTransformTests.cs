using System.Security.Cryptography;
using System.Text.Json;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class TextureTransformTests
{
    private static Map Scene(bool custom)
    {
        var map = new Map { Width = 320, Height = 288 };
        string asset = "wood";
        if (custom)
        {
            using var source = new SKBitmap(18, 12);
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 18; x++)
                    source.SetPixel(x, y, new SKColor((byte)(x * 11), (byte)(y * 19), (byte)(x + y)));
            using var data = source.Encode(SKEncodedImageFormat.Png, 100);
            byte[] bytes = data.ToArray();
            asset = "u-" + Convert.ToHexStringLower(SHA256.HashData(bytes));
            map.Assets.Add(asset, bytes);
            map.AssetNames.Add(asset, "Gradient");
        }
        map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Paint,
            Asset = asset,
            Size = 0,
            Softness = 0,
            Points = [new(0, 0), new(320, 0), new(320, 288), new(0, 288)]
        });
        return map;
    }

    private static SKBitmap Draw(MapRenderer renderer, Map map)
    {
        var bitmap = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, map, transparent: true);
        return bitmap;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextureOriginIsInMapSpaceAfterScaleAndRotation(bool custom)
    {
        var map = Scene(custom);
        var items = map.Layers[0].Items;
        using var renderer = new MapRenderer();
        using var original = Draw(renderer, map);
        items[0] = items[0] with { TextureScale = 3, Angle = 90, TextureOffset = new(250, -11) };
        using var transformed = Draw(renderer, map);
        // Integer texel centers map to pixel centers because the scale is odd.
        for (int y = 4; y < 75; y += 3)
            for (int x = 10; x < 88; x += 3)
            {
                var a = original.GetPixel(x, y);
                var b = transformed.GetPixel(248 - 3 * y, -10 + 3 * x);
                Assert.Equal(a, b);
            }
        Assert.False(original.GetPixelSpan().SequenceEqual(transformed.GetPixelSpan()));
    }

    [Theory]
    [InlineData(false, 256, 256)]
    [InlineData(true, 9, 6)]
    public void RepetitionDoesNotDependOnStrokeOrBrushDiameter(bool custom, int periodX, int periodY)
    {
        var map = Scene(custom);
        var items = map.Layers[0].Items;
        using var renderer = new MapRenderer();
        items[0] = items[0] with { TextureScale = .5f, TextureOffset = new(-13, 16) };
        using var fill = Draw(renderer, map);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 64; x++)
            {
                var pixel = fill.GetPixel(x, y);
                Assert.Equal(pixel, fill.GetPixel(x + periodX, y));
                Assert.Equal(pixel, fill.GetPixel(x, y + periodY));
            }

        items[0] = items[0] with { Size = 90, Points = [new(65, 144), new(147, 144)] };
        items.Add(items[0] with { Id = Guid.NewGuid(), Size = 54, Points = [new(140, 144), new(260, 144)] });
        using var strokes = Draw(renderer, map);
        for (int y = 120; y < 169; y += 4)
            for (int x = 66; x < 260; x++)
            {
                var expected = fill.GetPixel(x, y);
                var actual = strokes.GetPixel(x, y);
                // Skia can round a bilinear half-texel sample differently on
                // non-power-of-two images across scanlines of different lengths.
                if (custom)
                {
                    Assert.Equal(expected.Alpha, actual.Alpha);
                    Assert.InRange(Math.Abs(expected.Red - actual.Red), 0, 1);
                    Assert.InRange(Math.Abs(expected.Green - actual.Green), 0, 1);
                    Assert.InRange(Math.Abs(expected.Blue - actual.Blue), 0, 1);
                }
                else Assert.Equal(expected, actual);
            }
        Assert.Equal(0, strokes.GetPixel(160, 15).Alpha);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyMotifsKeepTheirOriginalAngleAndNativeScale(bool custom)
    {
        var map = Scene(custom);
        var items = map.Layers[0].Items;
        var legacy = JsonSerializer.Deserialize<Item>("{\"Angle\":32}")!;
        var preset = JsonSerializer.Deserialize<BrushPreset>("{\"Angle\":32}")!;
        Assert.Equal(1, legacy.TextureScale);
        Assert.Equal(default, legacy.TextureOffset);
        Assert.Equal(1, preset.TextureScale);
        Assert.Equal(default, preset.TextureOffset);
        using var renderer = new MapRenderer();
        using var tile = Draw(renderer, map);
        items[0] = legacy with { Kind = Kind.Paint, Size = 0, Asset = items[0].Asset, Points = items[0].Points };
        using var rotated = Draw(renderer, map);
        // Compare the old raw Skia rotation shader away from the source edges.
        using var shader = tile.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat,
            new SKSamplingOptions(SKFilterMode.Linear), SKMatrix.CreateRotationDegrees(32));
        using var reference = new SKBitmap(320, 288);
        using var paint = new SKPaint { Shader = shader };
        using var canvas = new SKCanvas(reference);
        canvas.DrawPaint(paint);
        for (int y = 126; y < 191; y++)
            for (int x = 100; x < 166; x++)
                Assert.Equal(reference.GetPixel(x, y), rotated.GetPixel(x, y));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IncrementalPreviewAndSavedPresetKeepTransform(bool custom)
    {
        var map = Scene(custom);
        var items = map.Layers[0].Items;
        items[0] = items[0] with { Size = 80, Points = [new(135, 118)] };
        using var renderer = new MapRenderer();
        using var preview = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        renderer.DrawIncremental(preview, map, transparent: true);
        byte[] before = preview.GetPixelSpan().ToArray();
        var edited = items[0] = items[0] with { TextureOffset = new(17, -3.5f), TextureScale = 1.75f };
        renderer.DrawIncremental(preview, map, transparent: true);
        Assert.False(before.AsSpan().SequenceEqual(preview.GetPixelSpan()));
        using var reference = Draw(renderer, map);
        Assert.True(reference.GetPixelSpan().SequenceEqual(preview.GetPixelSpan()));

        map.Brushes.Add(new("Grain", Kind.Paint, edited.Asset, edited.Color, 50, 1, .2f, .3f, 25,
            Clip.None, false, edited.TextureScale, edited.TextureOffset));
        var dir = Directory.CreateTempSubdirectory("AtlasTextureTransform-");
        try
        {
            string path = Path.Combine(dir.FullName, "pattern.zhatlas");
            AtlasFile.Save(path, map, Exporter.Preview(map));
            var loaded = AtlasFile.Load(path);
            Assert.Equal(map.Brushes.Single(), loaded.Brushes.Single());
            using var restored = Draw(renderer, loaded);
            Assert.True(reference.GetPixelSpan().SequenceEqual(restored.GetPixelSpan()));
        }
        finally { dir.Delete(true); }
    }
}
