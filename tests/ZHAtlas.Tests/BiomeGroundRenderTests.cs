using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class BiomeGroundRenderTests
{
    private static readonly string Art = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps"));
    private const string A = "bio-a", B = "bio-b";

    private static Item Dab(float x, string id = A, float size = 96) => new()
    {
        Kind = Kind.Biome, Clip = Clip.Land, Asset = id, Size = size, Points = [new(x, 120)]
    };

    private static Item Stripe(float x, string id, float size = 256) =>
        Dab(x, id, size) with { Points = [new(x, -40), new(x, 280)] };

    private static Item Paint(float x, string color, float size = 80) =>
        Dab(x, A, size) with { Kind = Kind.Paint, Color = color, Asset = "", Softness = 0 };

    private static Map Scene(params Item[] strokes) => new()
    {
        Width = 512, Height = 240, Coast = 0, Seed = 247, Land = "lava",
        Biomes =
        [
            new(A, "Bois", "forest", Roughness: 0, Transition: .85f),
            new(B, "Sable", "sand", Roughness: 0, Transition: .85f)
        ],
        Layers =
        [
            new() { Items = [new() { Kind = Kind.Land, Size = 1024, Roughness = 0, Points = [new(256, 120)] }] },
            new() { Ground = [.. strokes] }
        ]
    };

    private static SKBitmap Render(Map map, bool isolated = false, bool player = false, bool transparent = false,
        int scale = 1)
    {
        using var renderer = new MapRenderer(Art);
        var pixels = new SKBitmap(map.Width * scale, map.Height * scale);
        using var canvas = new SKCanvas(pixels);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        if (isolated) renderer.DrawIsolated(canvas, map);
        else renderer.Draw(canvas, map, player: player, transparent: transparent);
        return pixels;
    }

    private static void Equal(SKBitmap expected, SKBitmap actual, string reason)
    {
        var a = expected.GetPixelSpan();
        var b = actual.GetPixelSpan();
        if (a.SequenceEqual(b)) return;
        Assert.Equal(a.Length, b.Length);
        for (int i = 0; i < a.Length; ++i)
            if (a[i] != b[i])
                Assert.Fail($"{reason} at {i % expected.RowBytes / 4},{i / expected.RowBytes} ({a[i]} vs {b[i]})");
    }

    [Fact]
    public void AdjacentMarksMergeWithoutDoubleOpacityOrBridgingDistantIslands()
    {
        var left = Dab(90) with { Opacity = .57f };
        var map = Scene(left, Dab(192) with { Opacity = .57f }, Dab(420));
        using var joined = Render(map, isolated: true);
        map.Layers[1].Ground.Add(left with { Id = Guid.NewGuid() });
        using var duplicate = Render(map, isolated: true);
        Equal(joined, duplicate, "Duplicated mark");
        Assert.True(joined.GetPixel(141, 120).Alpha > 120);
        Assert.Equal(0, joined.GetPixel(310, 120).Alpha);
        Assert.InRange(joined.GetPixel(90, 120).Alpha, 143, 147);
    }

    [Fact]
    public void TouchingBiomesShareAContinuousTransitionAndLastStrokeWins()
    {
        var map = Scene(Stripe(128, A), Stripe(384, B));
        using var ab = Render(map, isolated: true);
        using var a = Render(Scene(Stripe(256, A, 800)), isolated: true);
        using var b = Render(Scene(Stripe(256, B, 800)), isolated: true);
        int mixed = 0;
        for (int x = 226; x < 286; ++x)
        {
            var value = ab.GetPixel(x, 120);
            Assert.InRange(value.Alpha, 253, 255);
            if (value != a.GetPixel(x, 120) && value != b.GetPixel(x, 120)) mixed++;
        }
        Assert.True(mixed > 25);
        map.Layers[1].Ground.Add(Dab(384, A, 130));
        using var aba = Render(map, isolated: true);
        Assert.Equal(a.GetPixel(384, 120), aba.GetPixel(384, 120));
        Assert.Equal(b.GetPixel(384, 120), ab.GetPixel(384, 120));
        Assert.Equal(ab.GetPixel(124, 120), aba.GetPixel(124, 120));
    }

    [Fact]
    public void TextureAndEraserAffectDecorationsInOrderWithinTheirOwnJournal()
    {
        var map = Scene(Stripe(256, A, 900));
        var top = map.Layers[1];
        map.Biomes[0] = map.Biomes[0] with { Decoration = BiomeDecor.Broadleaf, Density = 1 };
        map.Layers[0].Ground.Add(Paint(180, "#4400AA", 850));
        using var decorated = Render(map);
        var plain = map.Copy();
        plain.Biomes[0] = plain.Biomes[0] with { Density = 0 };
        using var bare = Render(plain);
        Assert.False(bare.GetPixelSpan().SequenceEqual(decorated.GetPixelSpan()));
        top.Ground.Add(Paint(180, "#000000", 210) with { Asset = "wood" });
        top.Ground.Add(Paint(165, "#000000", 78) with { Kind = Kind.Erase });
        using var edited = Render(map);
        var control = map.Copy();
        control.Layers[1].Ground.RemoveAt(0);
        using var noBiome = Render(control);
        for (int x = 100; x < 255; ++x) Assert.Equal(noBiome.GetPixel(x, 120), edited.GetPixel(x, 120));
        Assert.Equal(SKColor.Parse("#4400AA"), edited.GetPixel(165, 120));
        Assert.Equal(decorated.GetPixel(431, 82), edited.GetPixel(431, 82));
        top.Ground.Add(Dab(165, A, 132));
        using var repainted = Render(map);
        Assert.Equal(decorated.GetPixel(165, 120), repainted.GetPixel(165, 120));
    }

    [Fact]
    public void EarlierObjectsAndLegacyBiomesRemainAboveTheWholeJournal()
    {
        var map = Scene(Stripe(256, B, 940));
        map.Layers[0].Items.Add(Dab(300, A, 164));
        map.Layers[0].Items.Add(Paint(82, "#F55B3B"));
        using var upper = Render(map);
        map.Layers[1].Ground.Clear();
        using var onlyObjects = Render(map);
        Assert.Equal(onlyObjects.GetPixel(82, 120), upper.GetPixel(82, 120));
        Assert.Equal(onlyObjects.GetPixel(300, 120), upper.GetPixel(300, 120));
        Assert.NotEqual(onlyObjects.GetPixel(180, 120), upper.GetPixel(180, 120));
    }

    [Theory]
    [InlineData(false, 1f)]
    [InlineData(true, .62f)]
    [InlineData(true, 1f)]
    [InlineData(false, .4f)]
    public void PrefixRestorationAndUndoMatchColdFrames(bool stacked, float opacity)
    {
        var map = Scene(Paint(270, "#BF5093", 486) with { Opacity = .61f });
        var top = map.Layers[1];
        top.Opacity = opacity;
        if (stacked) map.Layers[0].Ground.Add(Paint(210, "#4FB8F2", 410));
        using var renderer = new MapRenderer(Art);
        using var frame = new SKBitmap(map.Width, map.Height);
        void Check(string context)
        {
            renderer.DrawIncremental(frame, map);
            using var fresh = Render(map);
            Equal(fresh, frame, context);
        }
        Check("Prefix");
        var land = renderer.CaptureLand();
        top.Ground.Add(Dab(120, A, 160));
        Check("First biome");
        top.Ground.Add(Dab(232, A, 140) with { Opacity = .53f });
        Check("Merged");
        top.Ground.Add(Dab(366, B, 190));
        Check("Neighbour");
        top.Ground.Add(Dab(355, A));
        Check("Repaint");
        top.Ground.RemoveAt(4);
        Check("Undo");
        top.Ground[2] = Dab(256, A, 340);
        Check("Changed geometry");
        top.Ground.Insert(2, Paint(1200, "#AAAAAA") with { Kind = Kind.Erase });
        Check("Split groups");
        top.Ground.RemoveAt(2);
        Check("Rejoin groups");
        top.Ground.Add(Paint(210, "#273A91"));
        Check("Paint");
        top.Ground.AddRange([Dab(232), Dab(395, B)]);
        Check("Second run");
        top.Ground.Add(Dab(281, B));
        Check("Second merge");
        Assert.Same(land, renderer.CaptureLand());
        top.Ground.Clear();
        Check("Clear");
    }

    [Fact]
    public void DefinitionChangeInvalidatesFieldMaterialAndDetailTiles()
    {
        var map = Scene(Stripe(128, A), Stripe(384, B));
        var grid = new DetailGrid(3);
        var viewport = SKRectI.Create(320, 65, 660, 214);
        using var renderer = new MapRenderer(Art);
        using var image = new SKBitmap(map.Width, map.Height);
        renderer.DrawIncremental(image, map);
        using var first = image.Copy();
        renderer.DrawDetails(grid, viewport);
        Assert.True(renderer.DetailsCached(grid, viewport));
        Assert.True(renderer.DrawIncremental(image, map.Copy()).IsEmpty);
        var original = map.Biomes[1];
        map.Biomes[1] = original with { Texture = "snow", Transition = .11f, Roughness = .82f, Decoration = BiomeDecor.Snow };
        Assert.False(renderer.DrawIncremental(image, map).IsEmpty);
        Assert.False(renderer.DetailsCached(grid, viewport));
        Assert.False(first.GetPixelSpan().SequenceEqual(image.GetPixelSpan()));
        using var changed = Render(map);
        Equal(changed, image, "Definition change");
        map.Biomes[1] = original;
        renderer.DrawIncremental(image, map);
        Equal(first, image, "Definition undo");
        map.Biomes.RemoveAt(1);
        renderer.DrawIncremental(image, map);
        using var missing = Render(map);
        Equal(missing, image, "Removed definition");
    }

    [Fact]
    public void SecretNeighbourAndLayerCannotInfluencePublicMaskOrCachedPigment()
    {
        var map = Scene(Paint(260, "#AB7241", 460), Stripe(128, A));
        using var expected = Render(map);
        map.Layers[1].Ground.Add(Stripe(384, B) with { Secret = true });
        map.Layers.Add(new() { Ground = [Dab(155, B, 160)], Secret = true });
        using var renderer = new MapRenderer(Art);
        using var frame = new SKBitmap(map.Width, map.Height);
        renderer.DrawIncremental(frame, map);
        Assert.False(expected.GetPixelSpan().SequenceEqual(frame.GetPixelSpan()));
        renderer.DrawIncremental(frame, map, player: true);
        Equal(expected, frame, "Player");
        map.Layers.RemoveAt(2);
        renderer.DrawIncremental(frame, map);
        Assert.False(expected.GetPixelSpan().SequenceEqual(frame.GetPixelSpan()));
        renderer.DrawIncremental(frame, map, player: true);
        Equal(expected, frame, "Player without secret layer");
        map.Layers[1].Clip = Clip.Water;
        renderer.DrawIncremental(frame, map);
        using var unpainted = Render(Scene());
        Equal(unpainted, frame, "Conflicting layer clip");
    }

    [Fact]
    public void DownsampledWideMapKeepsLandClipAndPressureAligned()
    {
        // Both terrain and biome fields use coarser, different lattices.
        // Render a small off-origin window against the full map dimensions.
        var map = Scene() with { Width = 4319, Height = 2003 };
        map.Layers[0].Items[0] = new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = 0,
            Points = [new(1100, 460), new(2150, 460), new(2150, 1500), new(1100, 1500)]
        };
        using var renderer = new MapRenderer(Art);
        using var pixels = new SKBitmap(640, 280);
        using var canvas = new SKCanvas(pixels);
        canvas.Translate(-1750, -860);
        renderer.Draw(canvas, map);
        using var clean = pixels.Copy();
        var land = renderer.CaptureLand();
        map.Layers[1].Ground.Add(Dab(0, A, 200) with
        {
            Points = [new(1830, 1000), new(2030, 1000), new(2260, 1000)], Pressure = [.18f, 1, .83f]
        });
        renderer.Draw(canvas, map);
        Assert.Same(land, renderer.CaptureLand());
        Assert.Equal(clean.GetPixel(80, 65), pixels.GetPixel(80, 65));
        Assert.NotEqual(clean.GetPixel(280, 65), pixels.GetPixel(280, 65));
        Assert.NotEqual(clean.GetPixel(388, 140), pixels.GetPixel(388, 140));
        Assert.Equal(clean.GetPixel(411, 140), pixels.GetPixel(411, 140));
        Assert.Equal(clean.GetPixel(508, 140), pixels.GetPixel(508, 140));
        map.Layers[1].Ground.Clear();
        renderer.Draw(canvas, map);
        Equal(clean, pixels, "Undo on reduced backdrop");
    }

    [Fact]
    public void ShorelineTransparencyAndDecoratedExportBandsRemainStable()
    {
        var map = Scene(Stripe(256, A, 850));
        map.Coast = 1.25f;
        map.Biomes[0] = map.Biomes[0] with { Decoration = BiomeDecor.Broadleaf, Density = .93f };
        map.Layers[0].Items[0] = new Item { Kind = Kind.Land, Size = 298, Roughness = .7f, Points = [new(180, 120)] };
        var clean = map.Copy();
        clean.Layers[1].Ground.Clear();
        using var bare = Render(clean, transparent: true);
        using var tinted = Render(map, transparent: true);
        Assert.NotEqual(bare.GetPixel(180, 120), tinted.GetPixel(180, 120));
        for (int i = 3; i < bare.ByteCount; i += 4)
            Assert.Equal(bare.GetPixelSpan()[i], tinted.GetPixelSpan()[i]);
        using var full = Render(map, scale: 3);
        using var renderer = new MapRenderer(Art);
        for (int y = 0; y < full.Height; y += 127)
        {
            using var strip = new SKBitmap(full.Width, Math.Min(127, full.Height - y));
            using var canvas = new SKCanvas(strip);
            canvas.Translate(0, -y);
            canvas.Scale(3);
            renderer.Draw(canvas, map);
            var row = full.GetPixelSpan().Slice(y * full.RowBytes, strip.ByteCount);
            Assert.True(row.SequenceEqual(strip.GetPixelSpan()));
        }
    }
}
