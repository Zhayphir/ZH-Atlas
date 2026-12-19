using System.Diagnostics;
using System.Security.Cryptography;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class GroundMaterialRenderTests(ITestOutputHelper output)
{
    static Item Fill(string ink = "#165B95", Clip clip = Clip.None, Kind kind = Kind.Paint) => new()
    {
        Kind = kind, Size = 0, Clip = clip, Color = ink, Softness = 0, Roughness = 0,
        Points = [new(-20, -20), new(2048, -20), new(2048, 2048), new(-20, 2048)]
    };

    static Item Dab(float x, float y, string ink = "#A84516", Kind kind = Kind.Paint) =>
        Fill(ink, kind: kind) with { Size = 48, Points = [new(x, y)] };

    static Map Bay() => new()
    {
        Width = 512, Height = 320, Seed = 42, Coast = 1.25f,
        Layers =
        [
            new() { Items = [Fill(kind: Kind.Land) with
            {
                Points = [new(18, 33), new(224, 27), new(190, 172), new(246, 286), new(12, 288)],
                Roughness = .69f
            }] },
            new()
        ]
    };

    static SKBitmap Render(Map map, bool transparent = false, bool player = false, bool isolated = false)
    {
        using var renderer = new MapRenderer();
        var pixels = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var c = new SKCanvas(pixels);
        c.Clear(SKColors.Transparent);
        if (isolated) renderer.DrawIsolated(c, map);
        else renderer.Draw(c, map, player: player, transparent: transparent);
        return pixels;
    }

    static void Equal(SKBitmap expected, SKBitmap actual, string context)
    {
        Assert.Equal(expected.Info, actual.Info);
        var a = expected.GetPixelSpan();
        var b = actual.GetPixelSpan();
        if (a.SequenceEqual(b)) return;
        for (int i = 0; i < a.Length; ++i)
            if (a[i] != b[i])
                Assert.Fail($"{context} differs at {i % expected.RowBytes / 4},{i / expected.RowBytes} ({a[i]} vs {b[i]})");
    }

    [Theory]
    [InlineData(Clip.Land)]
    [InlineData(Clip.Water)]
    [InlineData(Clip.None)]
    public void PaintedTerrainIsShadedExactlyLikeChangingTheBaseMaterial(Clip surface)
    {
        var map = Bay();
        var reference = map.Copy();
        if (surface != Clip.Water) reference.Land = "wood";
        if (surface != Clip.Land) reference.Ocean = "wood";
        map.Layers[1].Ground.Add(Fill(clip: surface) with { Asset = "wood" });
        using var actual = Render(map);
        using var expected = Render(reference);
        Equal(expected, actual, "Coastal shading and surf");
        using var painted = Render(map, transparent: true);
        using var original = Render(Bay(), transparent: true);
        for (int i = 3; i < painted.ByteCount; i += 4)
            Assert.Equal(original.GetPixelSpan()[i], painted.GetPixelSpan()[i]);
        if (surface == Clip.Water) Equal(original, painted, "Transparent ocean");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(.61f)]
    public void RepeatedTopLayerEditsMatchFullRenderAfterStackChanges(float opacity)
    {
        var map = Bay();
        var middle = map.Layers[1];
        var top = new Layer { Opacity = opacity };
        map.Layers.Add(top);
        map.Layers[0].Ground.Add(Fill("#D3A834") with { Opacity = .71f });
        middle.Opacity = .55f;
        middle.Ground.Add(Fill("#403812") with { Asset = "snow" });
        top.Ground.Add(Fill("#232C90", Clip.Land) with { Opacity = .42f });
        string asset = Pattern(map);
        using var renderer = new MapRenderer();
        using var frame = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        void Verify(string stage, bool local = false)
        {
            var dirty = renderer.DrawIncremental(frame, map);
            if (local) Assert.InRange(dirty.Width, 1, map.Width / 2);
            using var fresh = Render(map);
            Equal(fresh, frame, stage);
        }
        Verify("Initial stack");
        for (int i = 0; i < 8; ++i)
        {
            top.Ground.Add(Dab(153 + 8 * i, 114 + 3 * i) with
            {
                Asset = i % 2 == 0 ? asset : "forest", Clip = Clip.Land, Softness = .44f, Opacity = .67f
            });
            Verify("Brush above two layers", true);
            top.Ground.Add(Dab(148 + 8 * i, 124 + 3 * i, kind: Kind.Erase) with { Opacity = .63f });
            Verify("Eraser above two layers", true);
        }
        top.Ground.RemoveAt(top.Ground.Count - 1);
        Verify("Undo", true);
        middle.Ground.Add(Dab(157, 123, "#901982"));
        Verify("Edit beneath top", true);
        top.Ground.Add(Dab(159, 121, kind: Kind.Erase));
        Verify("Expose lower edit", true);
        top.Visible = false;
        Verify("Hide top");
        middle.Ground.Add(Dab(99, 119, kind: Kind.Erase));
        Verify("Erase on new top", true);
        top.Visible = true;
        Verify("Show top");
        top.Opacity = .33f;
        Verify("Change opacity");
        top.Ground.Add(Dab(94, 105, "#1144CC"));
        Verify("Resume after opacity change", true);
        map.Layers.Reverse();
        Verify("Reverse stack");
        map.Layers[^1].Ground.Add(Dab(80, 104, kind: Kind.Erase));
        Verify("Reveal former top", true);
        var promoted = new Layer { Opacity = opacity };
        map.Layers.Add(promoted);
        // Changing the number of layers invalidates the entire display list.
        // First render that change, then measure an edit to the existing layer.
        Verify("Add an empty top layer");
        promoted.Ground.Add(Dab(118, 80, "#72AB03"));
        promoted.Ground.Add(Dab(129, 94, "#FF0581"));
        Verify("First edits on a new layer", true);
        promoted.Ground.Add(Dab(120, 82, kind: Kind.Erase));
        Verify("Promoted layer eraser", true);
        map.Layers.RemoveAll(l => l != promoted);
        Verify("Isolate promoted layer");
        promoted.Ground.Add(Dab(152, 127, "#FFC655"));
        Verify("Continue with one journal", true);
    }

    [Fact]
    public void ReducedBackdropRetainsSeededTexelsUnderLocalPaint()
    {
        var map = new Map { Width = 4100, Height = 2160, Coast = 0, Seed = -1948024977, Ocean = "cobble" };
        using var renderer = new MapRenderer();
        using var target = new SKBitmap(490, 350);
        using var canvas = new SKCanvas(target);
        canvas.Translate(-2200, -1600);
        renderer.Draw(canvas, map);
        var before = target.GetPixelSpan().ToArray();
        var dab = Dab(2400, 1750) with { Asset = map.Ocean, Size = 190, Clip = Clip.Water };
        map.Layers[0].Ground.Add(dab);
        renderer.Draw(canvas, map);
        Assert.True(target.GetPixelSpan().SequenceEqual(before));
        map.Layers[0].Ground[0] = dab with { TextureOffset = new(13, -29) };
        renderer.Draw(canvas, map);
        Assert.False(target.GetPixelSpan().SequenceEqual(before));
    }

    [Fact]
    public void LayerClipIntersectsStrokeClipAndEraserCannotTouchOtherLayers()
    {
        var map = Bay();
        map.Layers[0].Ground.Add(Fill("#221144"));
        var top = map.Layers[1];
        top.Clip = Clip.Land;
        top.Ground.Add(Fill("#FF0033"));
        top.Ground.Add(Fill("#99FF00", Clip.Water));
        top.Ground.Add(Dab(110, 132, kind: Kind.Erase));
        top.Ground.Add(Dab(120, 144, "#C5B4A3") with { Size = 9 });
        using var actual = Render(map);
        Assert.Equal(SKColor.Parse("#221144"), actual.GetPixel(110, 132));
        Assert.Equal(SKColor.Parse("#C5B4A3"), actual.GetPixel(120, 144));
        Assert.Equal(SKColor.Parse("#FF0033"), actual.GetPixel(132, 220));
        Assert.Equal(SKColor.Parse("#221144"), actual.GetPixel(352, 220));
        top.Ground.Add(Fill(clip: Clip.Water, kind: Kind.Erase));
        using var conflict = Render(map);
        Equal(actual, conflict, "An excluded eraser");
        // The ordinary object eraser only sees Items. The ground journal survives.
        top.Items.Add(Fill(kind: Kind.Erase));
        using var objectErase = Render(map);
        Equal(actual, objectErase, "Independent erasers");
    }

    [Fact]
    public void LayerOpacityAppliesOnceAndArtisticControlsLeaveGroundAlone()
    {
        var map = Bay();
        map.Layers[0].Ground.Add(Fill("#000000"));
        var l = map.Layers[1];
        l.Ground.Add(Fill("#FFFFFF", Clip.Land));
        l.Ground.Add(Fill("#FFFFFF", Clip.Land));
        l.Ground.Add(Dab(125, 135, kind: Kind.Erase) with { Opacity = .5f });
        l.Opacity = .5f;
        using var result = Render(map);
        Assert.InRange(result.GetPixel(80, 80).Red, 126, 129);
        Assert.InRange(result.GetPixel(125, 135).Red, 62, 65);
        l.Blend = Blend.Multiply;
        l.Sepia = .9f;
        l.Brightness = .17f;
        l.Items.Add(Fill(kind: Kind.MaskHide));
        using var masked = Render(map);
        Equal(result, masked, "Layer object mask or filter");
        l.Ground.RemoveAt(0);
        using var compacted = Render(map);
        Equal(result, compacted, "Removing a fully replaced fill");
    }

    [Fact]
    public void GroundOfTheTopLayerStaysBeneathEveryObjectIncludingBiomes()
    {
        var map = Bay();
        map.Layers[0].Ground.Add(Fill("#FFFFFF"));
        map.Layers[0].Items.AddRange([
            Dab(65, 71, "#832C18"),
            new Item { Kind = Kind.Road, Color = "#444444", Points = [new(312, 88), new(444, 88)], Size = 16, Outline = false },
            Dab(113, 206) with { Kind = Kind.Biome, Size = 111, Asset = "bio-forest", Clip = Clip.Land }
        ]);
        using var before = Render(map);
        map.Layers[1].Ground.Add(Fill("#000000"));
        using var after = Render(map);
        foreach (var p in new[] { new SKPointI(65, 71), new SKPointI(368, 88), new SKPointI(113, 206) })
            Assert.Equal(before.GetPixel(p.X, p.Y), after.GetPixel(p.X, p.Y));
        Assert.NotEqual(before.GetPixel(319, 131), after.GetPixel(319, 131));
    }

    [Fact]
    public void IsolatedLayerShowsTransparentPigmentButNotTheCoastOrNeighboringTerrain()
    {
        var map = Bay();
        map.Layers[1].Ground.Add(Fill("#861BA3", Clip.Land));
        map.Layers[1].Ground.Add(Dab(110, 140, kind: Kind.Erase));
        using var isolated = Render(map, isolated: true);
        Assert.Equal(SKColor.Parse("#861BA3"), isolated.GetPixel(81, 90));
        Assert.Equal(0, isolated.GetPixel(110, 140).Alpha);
        Assert.Equal(0, isolated.GetPixel(400, 90).Alpha);
    }

    static string Pattern(Map map, byte shift = 0)
    {
        using var source = new SKBitmap(16, 8);
        for (int y = 0; y < source.Height; y++)
        for (int x = 0; x < source.Width; x++)
            source.SetPixel(x, y, new SKColor((byte)(x * 15), (byte)(y * 27), (byte)(48 + x + y + shift)));
        using var png = source.Encode(SKEncodedImageFormat.Png, 100);
        var data = png.ToArray();
        string id = "u-" + Convert.ToHexStringLower(SHA256.HashData(data));
        map.Assets[id] = data;
        map.AssetNames[id] = "User texture";
        return id;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PatternMatrixAndPenPressureMatchOrdinaryObjectPaint(bool user)
    {
        var map = new Map { Width = 512, Height = 320, Coast = 0 };
        string asset = user ? Pattern(map) : "cobble";
        var l = map.Layers[0];
        var brush = new Item
        {
            Kind = Kind.Paint, Asset = asset, TextureScale = 1.7f, Angle = 43, TextureOffset = new(61, -19),
            Size = 72, Softness = .37f, Pressure = [.19f, .99f, .44f],
            Points = [new(50, 160), new(256, 160), new(465, 160)]
        };
        l.Items.Add(brush);
        using var traditional = Render(map, isolated: true);
        l.Items.Clear();
        l.Ground.Add(brush);
        using var material = Render(map, isolated: true);
        Equal(traditional, material, "Brush geometry or texture phase");
        Assert.True(material.GetPixel(256, 184).Alpha > 220);
        Assert.True(material.GetPixel(51, 184).Alpha < 12);
    }

    [Fact]
    public void LocalChangesInvalidateOnlyTheirTilesAndPreserveTheLandSurface()
    {
        using var renderer = new MapRenderer();
        var map = Bay();
        var l = map.Layers[1];
        using var image = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        renderer.DrawIncremental(image, map);
        var topology = renderer.CaptureLand();
        var grid = new DetailGrid(2);
        SKRectI zoom = SKRectI.Create(1024, 640);
        var initial = renderer.DrawDetails(grid, zoom);
        Assert.Equal(6, initial.Rendered);
        Assert.Equal(0, renderer.DrawDetails(grid, zoom).Rendered);

        void Refresh(bool tiny = true)
        {
            var dirty = renderer.DrawIncremental(image, map);
            Assert.False(dirty.IsEmpty);
            if (tiny) Assert.True(dirty.Width < map.Width / 2, $"Unexpected redraw {dirty}");
            Assert.Same(topology, renderer.CaptureLand());
            using var reference = Render(map);
            Equal(reference, image, "Incremental journal");
            Assert.True(renderer.DrawIncremental(image, map).IsEmpty);
        }
        l.Ground.Add(Dab(84, 107) with { Clip = Clip.Land });
        Refresh();
        Assert.Equal(1, renderer.DrawDetails(grid, zoom).Rendered);
        Assert.Equal(0, renderer.DrawDetails(grid, zoom).Rendered);
        l.Ground.Add(Dab(144, 129, "#3CC12C") with { Opacity = .54f, Softness = .51f });
        Refresh();
        l.Ground[1] = l.Ground[1] with { Points = [new(122, 154)] };
        Refresh();
        l.Ground.Insert(0, Dab(87, 110, "#883A42"));
        Refresh();
        l.Ground.Add(Dab(98, 130, kind: Kind.Erase) with { Opacity = .68f });
        Refresh();
        l.Ground.Reverse();
        Refresh();
        l.Ground.Clear();
        Refresh();

        l.Ground.Add(Fill(clip: Clip.Land));
        Refresh(false);
        map.Layers[0].Items.Clear();
        renderer.DrawIncremental(image, map);
        Assert.NotSame(topology, renderer.CaptureLand());
        using var flooded = Render(map);
        Equal(flooded, image, "Terrain re-clipping");
    }

    [Fact]
    public void FirstAndLastEraserKeepDistantTranslucentPaintUnchanged()
    {
        using var renderer = new MapRenderer();
        var map = Bay();
        map.Layers[0].Ground.Add(Fill("#A38928") with { Opacity = .87f });
        var top = map.Layers[1].Ground;
        top.Add(Fill("#445511") with { Opacity = .49f });
        top.Add(Fill("#3F3694") with { Opacity = .64f });
        using var target = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        renderer.DrawIncremental(target, map);
        var distant = target.GetPixel(0, 0);
        top.Add(Dab(165, 186, kind: Kind.Erase));
        renderer.DrawIncremental(target, map);
        using var added = Render(map);
        Assert.Equal(distant, added.GetPixel(0, 0));
        Equal(added, target, "First eraser");
        top.RemoveAt(2);
        renderer.DrawIncremental(target, map);
        using var removed = Render(map);
        Equal(removed, target, "Last eraser");
    }

    [Fact]
    public void PlayerFramesAndImportsCannotReusePrivatePigment()
    {
        var map = Bay();
        var key = Pattern(map);
        var layer = map.Layers[1];
        layer.Ground.Add(Fill() with { Asset = key });
        layer.Ground.Add(Dab(74, 86, "#FFAB01") with { Secret = true });
        map.Layers.Add(new() { Ground = [Dab(310, 170, "#AB0400")], Secret = true });
        map.Layers.Add(new() { Ground = [Fill("#112233")], Visible = false });
        using var renderer = new MapRenderer();
        using var image = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        void Frame(bool player)
        {
            renderer.DrawIncremental(image, map, player: player);
            using var clean = Render(WorldAtlas.Project(map, player), player: player);
            Equal(clean, image, "Audience switch");
        }
        Frame(false);
        Assert.Equal(SKColor.Parse("#FFAB01"), image.GetPixel(74, 86));
        Frame(true);
        Assert.NotEqual(SKColor.Parse("#FFAB01"), image.GetPixel(74, 86));
        Assert.NotEqual(SKColor.Parse("#AB0400"), image.GetPixel(310, 170));
        Frame(false);
        var old = image.GetPixel(420, 132);
        map.Assets[key] = map.Assets[Pattern(map, 129)];
        Frame(false);
        Assert.NotEqual(old, image.GetPixel(420, 132));
        layer.Visible = false;
        Frame(true);
        using var reference = Render(Bay());
        Equal(reference, image, "Hidden ground");
    }

    [Fact]
    public void AFailedImportDoesNotPoisonTheExistingCache()
    {
        using var renderer = new MapRenderer();
        var map = Bay();
        var layer = map.Layers[1];
        layer.Ground.Add(Fill("#2476BB"));
        using var surface = new SKBitmap(map.Width, map.Height);
        using var canvas = new SKCanvas(surface);
        renderer.Draw(canvas, map);
        layer.Ground.Add(Fill() with { Asset = "u-" + new string('0', 64) });
        Assert.Throws<InvalidDataException>(() => renderer.Draw(canvas, map));
        layer.Ground.RemoveAt(1);
        renderer.Draw(canvas, map);
        using var clean = Render(map);
        Assert.True(clean.GetPixelSpan().SequenceEqual(surface.GetPixelSpan()));
    }

    [Fact]
    public void PngBandsAtHighZoomPreserveMaterialAcrossTheShore()
    {
        var map = Bay();
        map.Layers[1].Ground.AddRange([
            Fill(clip: Clip.Land) with { Asset = Pattern(map), TextureScale = 2.25f, TextureOffset = new(52, 13), Angle = 32 },
            Fill(clip: Clip.Water) with { Asset = "ice", Angle = -19, TextureScale = .71f },
            Dab(135, 182, kind: Kind.Erase) with { Size = 110, Opacity = .7f, Softness = .46f }
        ]);
        map.Layers[1].Opacity = .78f;
        var settings = new Options(2048, 1280);
        string file = Path.Combine(Path.GetTempPath(), $"ZH-ground-{Guid.NewGuid():N}.png");
        try
        {
            using var image = SKBitmap.Decode(Exporter.Preview(map, settings.Width, settings));
            Exporter.Save(file, map, settings);
            using var bands = SKBitmap.Decode(file);
            Assert.True(image.GetPixelSpan().SequenceEqual(bands.GetPixelSpan()), "Seam in tiled export");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void RepeatedFrameDoesNotDecodeOrReplayAnUnchangedJournal()
    {
        var map = Bay() with { Width = 1200, Height = 750 };
        using var renderer = new MapRenderer();
        using var preview = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        renderer.DrawIncremental(preview, map);
        var surface = renderer.CaptureLand();
        var l = map.Layers[1];
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 32; i++)
        {
            l.Ground.Add(Dab(115 + i * 24, 375) with { Size = 56, Opacity = .78f });
            var dirty = renderer.DrawIncremental(preview, map);
            Assert.InRange(dirty.Width, 56, 84);
        }
        watch.Stop();
        output.WriteLine($"32 local additions, 1200×750 CPU, Debug: {watch.Elapsed.TotalMilliseconds:F1} ms.");
        watch.Restart();
        for (int i = 0; i < 64; i++) Assert.True(renderer.DrawIncremental(preview, map).IsEmpty);
        watch.Stop();
        output.WriteLine($"64 unchanged frames: {watch.Elapsed.TotalMilliseconds:F2} ms.");
        Assert.Same(surface, renderer.CaptureLand());
        using var fresh = Render(map);
        Equal(fresh, preview, "Fast append");
    }
}
