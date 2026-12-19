using System.Text.Json;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class BiomeTransitionTests(ITestOutputHelper log)
{
    static readonly string Art = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps"));

    static Map Meadow(float? transition, float spacing = 1, bool trees = false)
    {
        var m = new Map { Width = 512, Height = 240, Seed = 247, Coast = 0, Land = "lava" };
        m.Biomes = [
            new("bio-wood", "Bois", "forest", trees ? BiomeDecor.Broadleaf : BiomeDecor.None, Density: 1,
                Roughness: trees ? .65f : 0, Transition: transition, Spacing: spacing),
            new("bio-grass", "Pré", "grass", Roughness: trees ? .55f : 0, Transition: transition)
        ];
        m.Layers[0].Items = [new() { Kind = Kind.Land, Size = 1024, Roughness = 0, Points = [new(256, 120)] }];
        m.Layers.Add(new() { Items =
        [
            new() { Kind = Kind.Biome, Asset = "bio-wood", Clip = Clip.Land, Size = 256, Points = [new(128, 0), new(128, 240)] },
            new() { Kind = Kind.Biome, Asset = "bio-grass", Clip = Clip.Land, Size = 256, Points = [new(384, 0), new(384, 240)] }
        ] });
        return m;
    }

    static SKBitmap Draw(Map m, bool player = false)
    {
        using var renderer = new MapRenderer(Art);
        var image = new SKBitmap(m.Width, m.Height);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, m, player: player);
        return image;
    }

    static int Difference(SKColor a, SKColor b) =>
        Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue);

    [Fact]
    public void TouchingRegionsBlendIntoEachOtherInsteadOfTheUnderlyingLava()
    {
        var m = Meadow(.85f);
        using var two = Draw(m);
        var baseStroke = m.Layers[1].Items[0];
        m.Layers[1].Items[0] = baseStroke with { Size = 850 };
        using var underpaint = Draw(m);
        int peak = 0;
        for (int y = 0; y < m.Height; y++)
        for (int x = 240; x < 273; x++)
            peak = Math.Max(peak, Difference(underpaint.GetPixel(x, y), two.GetPixel(x, y)));
        log.WriteLine("Peak difference in the transition vs. a full undercoat: {0} / 765", peak);
        Assert.InRange(peak, 0, 3);
    }

    [Fact]
    public void NarrowSharpBrushMeetsWiderFadeWithoutFloodingAnActualGap()
    {
        var m = Meadow(.98f);
        m.Biomes[0] = m.Biomes[0] with { Transition = .05f };
        var marks = m.Layers[1].Items;
        var small = marks[0] with { Size = 96, Points = [new(208, 0), new(208, 240)] };
        marks[0] = small;
        using var narrow = Draw(m);
        marks[0] = small with { Size = 900 };
        using var full = Draw(m);
        int peak = 0;
        for (int x = 256; x < 321; x++)
            peak = Math.Max(peak, Difference(full.GetPixel(x, 120), narrow.GetPixel(x, 120)));
        log.WriteLine("Peak RGB difference at the asymmetric join: {0} / 765", peak);
        Assert.InRange(peak, 0, 3);
        marks[0] = small;
        marks[1] = marks[1] with { Points = [new(418, 0), new(418, 240)] };
        using var gap = Draw(m);
        marks.RemoveAt(0);
        using var right = Draw(m);
        Assert.Equal(right.GetPixel(273, 120), gap.GetPixel(273, 120));
    }

    [Fact]
    public void WidthAffectsOnlyTheRim()
    {
        using var sharp = Draw(Meadow(0));
        using var soft = Draw(Meadow(1));
        var one = Meadow(.7f);
        one.Layers[1].Items.RemoveAt(1);
        one.Layers[1].Items[0] = one.Layers[1].Items[0] with { Size = 1024 };
        using var forest = Draw(one);
        one.Layers[1].Items[0] = one.Layers[1].Items[0] with { Asset = "bio-grass" };
        using var grass = Draw(one);
        int Mixed(SKBitmap view) => Enumerable.Range(192, 128).Count(x =>
            Difference(view.GetPixel(x, 120), forest.GetPixel(x, 120)) > 5 &&
            Difference(view.GetPixel(x, 120), grass.GetPixel(x, 120)) > 5);
        int narrow = Mixed(sharp), wide = Mixed(soft);
        log.WriteLine("Transition span at 0% and 100%: {0} and {1} pixels", narrow, wide);
        Assert.True(narrow < 8 && wide > 24);
        Assert.Equal(sharp.GetPixel(128, 120), soft.GetPixel(128, 120));
        Assert.Equal(sharp.GetPixel(384, 120), soft.GetPixel(384, 120));
    }

    [Fact]
    public void SpacingAndThinningReduceDecoratedAreaWithoutChangingTerrain()
    {
        var m = Meadow(.92f, trees: true);
        using var dense = Draw(m);
        m.Biomes[0] = m.Biomes[0] with { Spacing = 2 };
        using var sparse = Draw(m);
        m.Biomes[0] = m.Biomes[0] with { Density = 0 };
        using var bare = Draw(m);
        m.Biomes[0] = m.Biomes[0] with { Spacing = .5f };
        using var bareAgain = Draw(m);
        Assert.True(bare.GetPixelSpan().SequenceEqual(bareAgain.GetPixelSpan()));
        int Changed(SKBitmap image, int start, int end)
        {
            int result = 0;
            for (int y = 0; y < m.Height; y++)
            for (int x = start; x < end; x++)
                if (Difference(image.GetPixel(x, y), bare.GetPixel(x, y)) > 5) result++;
            return result;
        }
        int interior = Changed(dense, 60, 84), edge = Changed(dense, 251, 275), distant = Changed(sparse, 60, 84);
        log.WriteLine("Pixels showing trees in equal-sized crops, centre / edge / centre at 200% spacing: {0} / {1} / {2}",
            interior, edge, distant);
        Assert.True(interior > 0 && distant < interior * .6 && edge < interior * .65);
    }

    [Fact]
    public void HiddenOrErasedNeighbourCannotInfluenceThePublicJoin()
    {
        var m = Meadow(.7f, trees: true);
        var parts = m.Layers[1].Items;
        var right = parts[1];
        parts.RemoveAt(1);
        using var alone = Draw(m);
        parts.Add(right with { Secret = true });
        using var direct = Draw(m, true);
        using var projected = Draw(WorldAtlas.Project(m, true), true);
        Assert.True(alone.GetPixelSpan().SequenceEqual(direct.GetPixelSpan()));
        Assert.True(alone.GetPixelSpan().SequenceEqual(projected.GetPixelSpan()));
        parts[1] = new Item { Kind = Kind.Erase, Size = 14, Points = [new(1000, 1000)] };
        parts.Add(right);
        using var isolated = Draw(m);
        parts.RemoveAt(1);
        m.Layers.Add(new() { Items = [right] });
        parts.RemoveAt(1);
        using var separated = Draw(m);
        // The eraser forces the whole layer into an intermediate premultiplied
        // surface. Its final source-over pass can add one rounding step.
        int maximum = 0;
        for (int y = 0; y < m.Height; y++)
        for (int x = 0; x < m.Width; x++)
            maximum = Math.Max(maximum, Difference(isolated.GetPixel(x, y), separated.GetPixel(x, y)));
        log.WriteLine("Peak RGB rounding difference from isolated composition: {0} / 765", maximum);
        Assert.InRange(maximum, 0, 6);
    }

    [Fact]
    public void StationaryFieldRebuildsAfterNeighbourMovesAndBandsAgree()
    {
        using var renderer = new MapRenderer(Art);
        var m = Meadow(.88f, .57f, true);
        using var image = new SKBitmap(m.Width, m.Height);
        renderer.DrawIncremental(image, m);
        var parts = m.Layers[1].Items;
        parts[1] = parts[1] with { Points = [new(426, 0), new(346, 240)] };
        Assert.False(renderer.DrawIncremental(image, m).IsEmpty);
        using var full = Draw(m);
        Assert.True(image.GetPixelSpan().SequenceEqual(full.GetPixelSpan()));
        for (int y = 0; y < m.Height; y += 30)
        {
            using var strip = new SKBitmap(m.Width, 30);
            using var canvas = new SKCanvas(strip);
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(0, -y);
            renderer.Draw(canvas, m);
            canvas.Flush();
            var expected = full.GetPixelSpan().Slice(y * full.RowBytes, strip.ByteCount);
            var actual = strip.GetPixelSpan();
            long error = 0;
            for (int p = 0; p < actual.Length; p++) error += Math.Abs(actual[p] - expected[p]);
            Assert.InRange(error / (double)actual.Length, 0, .05);
        }
    }

    [Fact]
    public void OldDefinitionsUseOriginalCoverageAndNewParametersRoundTrip()
    {
        var legacy = JsonSerializer.Deserialize<BiomeDefinition>(
            """{"Id":"bio-wood","Name":"Bois","Texture":"forest","Density":1,"Roughness":0}""")!;
        Assert.Null(legacy.Transition);
        Assert.Equal(1, legacy.Spacing);
        var m = Meadow(null);
        Assert.Equal(legacy, m.Biomes[0]);
        using var old = Draw(m);
        var right = m.Layers[1].Items[1];
        m.Layers[1].Items.RemoveAt(1);
        m.Layers.Add(new() { Items = [right] });
        using var separate = Draw(m);
        Assert.True(old.GetPixelSpan().SequenceEqual(separate.GetPixelSpan()));
        m.Biomes[1] = m.Biomes[1] with { Transition = .8f, Spacing = 1.37f };
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.zhatlas");
        try
        {
            using var data = old.Encode(SKEncodedImageFormat.Png, 100);
            AtlasFile.Save(path, m, data.ToArray());
            Assert.Equal(m.Biomes, AtlasFile.Load(path).Biomes);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SessionAndArchiveRejectInvalidParameters()
    {
        var session = new Session();
        var m = Meadow(.5f);
        var original = m.Biomes[0];
        foreach (var invalid in new[]
        {
            original with { Transition = float.NaN }, original with { Transition = -.01f },
            original with { Transition = 1.001f }, original with { Spacing = .499f },
            original with { Spacing = 2.001f }, original with { Spacing = float.PositiveInfinity }
        })
        {
            Assert.False(session.SaveBiome(invalid, true));
            m.Biomes[0] = invalid;
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(m));
        }
        Assert.True(session.SaveBiome(original, true));
        Assert.True(session.SaveBiome(original with { Transition = null, Spacing = 2 }, false));
        session.Undo();
        Assert.Equal(original, session.Document.Biomes.Last());
    }

    [Fact]
    public void EdgePreviewSupportsAnIndependentBackgroundBiome()
    {
        using var engine = new MapRenderer(Art);
        var map = Meadow(.8f, trees: true);
        using var grey = engine.BiomePreview(map.Biomes[0], 224, true);
        using var natural = engine.BiomePreview(map.Biomes[0], 224, true, map.Biomes[1]);
        Assert.NotEqual(grey.GetPixel(0, 0), natural.GetPixel(0, 0));
        Assert.Equal(grey.GetPixel(69, 139), natural.GetPixel(69, 139));
        if (Environment.GetEnvironmentVariable("ZHATLAS_BIOME_CAPTURE") != "1") return;
        using var proof = new SKBitmap(512, 960);
        using var canvas = new SKCanvas(proof);
        int y = 0;
        foreach (var scene in new[] { Meadow(null, trees: true), Meadow(.15f, trees: true),
                                     Meadow(.8f, trees: true), Meadow(.8f, 1.5f, true) })
        {
            using var sample = Draw(scene);
            canvas.DrawBitmap(sample, 0, y, new SKSamplingOptions(SKFilterMode.Nearest));
            y += 240;
        }
        using var png = proof.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "biome-comparison.png"), png.ToArray());
    }
}
