using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Export;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class TextureOrderTests
{
    static readonly Pt Center = new(72, 64);
    static readonly SKColor Roof = new(178, 23, 38);
    static Item Stroke(Kind kind, float size = 108) => new()
    {
        Kind = kind,
        Points = [Center],
        Size = size,
        Roughness = 0,
        Softness = 0,
        Shadow = false,
        Outline = false,
        Color = "#0055FF",
        Asset = kind == Kind.Paint ? "sand" : ""
    };

    static Session Scene(bool legacy = false)
    {
        var map = new Map { Width = 144, Height = 128 };
        using var stamp = new SKBitmap(28, 28);
        stamp.Erase(Roof);
        using var png = stamp.Encode(SKEncodedImageFormat.Png, 100);
        var id = AtlasFile.Add(map, png.ToArray(), "Town");
        map.Layers[0].Items = [
            Stroke(Kind.Land, 200),
            Stroke(Kind.Stamp, 28) with { Asset = id }
        ];
        if (legacy) map.Layers[0].Items.Add(Stroke(Kind.Paint) with { Clip = Clip.Land });
        var session = new Session();
        session.Open(map);
        return session;
    }

    static SKColor At(Session session, int x = 72, int y = 64)
    {
        using var output = SKBitmap.Decode(Exporter.Preview(session.Document, 144));
        return output.GetPixel(x, y);
    }

    [Fact]
    public void AppendingAStrokeOverTheStampReproducesTheOriginalFailure()
    {
        var s = Scene();
        Assert.Equal(Roof, At(s));
        s.Edit(() => s.Layer.Items.Add(Stroke(Kind.Paint) with { Clip = Clip.Land }));
        Assert.NotEqual(Roof, At(s));
        s.Undo();
        Assert.Equal(Roof, At(s));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PaintAndEraseRespectSceneryAndEachUndoStep(bool fill)
    {
        var s = Scene();
        var old = At(s, 105);
        Item area = fill
            ? Stroke(Kind.Paint, 0) with { Points = [new(0, 0), new(144, 0), new(144, 128), new(0, 128)] }
            : Stroke(Kind.Paint);
        area = area with { Clip = Clip.Land };
        Assert.True(s.Paint(area));
        var painted = At(s, 105);
        Assert.NotEqual(old, painted);
        Assert.Equal(Roof, At(s));
        Assert.True(s.Paint(area with { Id = Guid.NewGuid(), Kind = Kind.Erase, Asset = "" }));
        Assert.Equal(Roof, At(s));
        Assert.Equal(old, At(s, 105));
        Assert.Equal(new[] { Kind.Land, Kind.Paint, Kind.Erase, Kind.Stamp }, s.Layer.Items.Select(i => i.Kind));
        s.Undo();
        Assert.Equal(painted, At(s, 105));
        s.Undo();
        Assert.Equal(old, At(s, 105));
        s.Redo();
        s.Redo();
        Assert.Equal(Roof, At(s));
        Assert.Equal(old, At(s, 105));
    }

    [Fact]
    public void ExplicitOverlayPreservesTheOriginalLayerOperations()
    {
        var s = Scene();
        Assert.False(s.Paint(Stroke(Kind.Erase))); // No background paint to erase.
        Assert.Equal(0, s.UndoCount);
        Assert.True(s.Paint(Stroke(Kind.Paint), underDecor: false));
        Assert.NotEqual(Roof, At(s));
        Assert.Equal(Kind.Paint, s.Layer.Items[^1].Kind);
        Assert.True(s.Paint(Stroke(Kind.Erase), underDecor: false));
        Assert.NotEqual(Roof, At(s));
        Assert.Equal(Kind.Erase, s.Layer.Items[^1].Kind);
        Assert.True(s.MoveTexturesBelowDecor());
        Assert.Equal(Roof, At(s));
    }

    [Fact]
    public void GeneratedLayerStackUsesTheBackgroundWithoutChangingActiveLayer()
    {
        var s = Scene();
        var town = s.Layer.Items[1];
        s.Layer.Items.RemoveAt(1);
        var biome = new Layer { Name = "Biomes", Items = [Stroke(Kind.Paint) with { Asset = "grass" }] };
        var cities = new Layer { Name = "Cités", SortY = true, Items = [town] };
        var notes = new Layer { Name = "Notes" };
        s.Document.Layers.AddRange([biome, cities, notes]);
        s.Current = 3;
        Assert.Same(biome, s.TextureTarget().Layer);
        Assert.True(s.Paint(Stroke(Kind.Paint)));
        Assert.Equal(Roof, At(s));
        Assert.Same(notes, s.Layer);
        Assert.Empty(s.Layer.Items);
        Assert.Equal("sand", biome.Items[^1].Asset);
        Assert.True(s.Paint(Stroke(Kind.Paint), underDecor: false));
        Assert.NotEqual(Roof, At(s));
        Assert.Equal(Kind.Paint, Assert.Single(notes.Items).Kind);
        Assert.True(s.MoveTexturesBelowDecor());
        Assert.Empty(notes.Items);
        Assert.Equal(Roof, At(s));
        Assert.Equal(3, biome.Items.Count);
        s.Undo();
        Assert.NotEqual(Roof, At(s));
        Assert.Equal(notes.Id, s.Layer.Id);
        s.Redo();
        Assert.Equal(Roof, At(s));
        s.Current = 0;
        Assert.True(s.Paint(Stroke(Kind.Paint)));
        Assert.Equal("sand", s.Layer.Items[^1].Asset);
        Assert.Equal(3, s.Document.Layers[1].Items.Count);
    }

    [Fact]
    public void ExplicitLayerPrivacyAndLocksAreHonored()
    {
        var s = Scene();
        s.Layer.Items.Insert(1, Stroke(Kind.Paint));
        var active = new Layer { Name = "Labels", Items = [Stroke(Kind.Paint)] };
        s.Document.Layers.Add(active);
        s.Current = 1;
        var first = s.Document.Layers[0];
        first.Locked = true;
        Assert.False(s.Paint(Stroke(Kind.Paint)));
        Assert.False(s.Paint(Stroke(Kind.Erase)));
        Assert.False(s.MoveTexturesBelowDecor());
        first.Locked = false;
        first.Visible = false;
        Assert.False(s.Paint(Stroke(Kind.Paint)));
        first.Visible = true;
        active.Locked = true;
        Assert.False(s.Paint(Stroke(Kind.Paint)));
        active.Locked = false;
        active.Visible = false;
        Assert.False(s.Paint(Stroke(Kind.Paint)));
        active.Visible = true;
        Assert.Equal(0, s.UndoCount);
        active.Secret = true;
        Assert.True(s.Paint(Stroke(Kind.Paint)));
        Assert.Same(active, s.Layer);
        Assert.True(s.Document.Layers[0].Secret);
        Assert.Equal(Kind.Paint, Assert.Single(s.Document.Layers[0].Items).Kind);
        Assert.Same(first, s.Document.Layers[1]);
        s.Undo();
        Assert.Equal(2, s.Document.Layers.Count);
        Assert.Equal(active.Id, s.Layer.Id);
    }

    [Fact]
    public void YOrderIsKeptAndGroundCreationIsPartOfTheStroke()
    {
        var s = Scene();
        var old = s.Layer;
        old.SortY = true;
        Assert.Null(s.TextureTarget().Layer);
        Assert.False(s.Paint(Stroke(Kind.Erase)));
        Assert.True(s.Paint(Stroke(Kind.Paint)));
        Assert.True(old.SortY);
        Assert.Same(old, s.Layer);
        Assert.Same(s.Document.Layers[0], s.TextureTarget().Layer);
        Assert.Equal(Roof, At(s));
        Assert.Equal(1, s.UndoCount);
        s.Undo();
        Assert.Single(s.Document.Layers);
        Assert.Equal(old.Id, s.Layer.Id);
        s.Redo();
        Assert.Equal(2, s.Document.Layers.Count);
        Assert.True(s.Paint(Stroke(Kind.Erase)));
        Assert.Equal(2, s.Document.Layers.Count);
        Assert.Equal(Roof, At(s));
    }

    [Fact]
    public void LegacyProjectsAreNotRewrittenUntilExplicitRepair()
    {
        var original = Scene(legacy: true);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".zhatlas");
        try
        {
            var pixels = Exporter.Preview(original.Document);
            AtlasFile.Save(path, original.Document, pixels);
            var s = new Session();
            s.Open(AtlasFile.Load(path), path);
            Assert.Equal(pixels, Exporter.Preview(s.Document));
            Assert.False(s.Dirty);
            Assert.Equal(0, s.UndoCount);
            Assert.Equal(TextureRepair.Ready, s.CheckTextureOrder());
            Assert.True(s.MoveTexturesBelowDecor());
            Assert.True(s.Dirty);
            Assert.Equal(Roof, At(s));
            Assert.False(s.MoveTexturesBelowDecor());
            Assert.Equal(1, s.UndoCount);
            s.Undo();
            Assert.Equal(pixels, Exporter.Preview(s.Document));
            s.Redo();
            Assert.Equal(Roof, At(s));
            Assert.Equal(pixels, Exporter.Preview(AtlasFile.Load(path)));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void RepairDoesNotAlterMasksLockedStrokesOrSplitAGraphicGroup()
    {
        var s = Scene(legacy: true);
        var old = s.Layer.Items[^1];
        s.Layer.Items[^1] = old with { Locked = true };
        Assert.Equal(TextureRepair.Locked, s.CheckTextureOrder());
        Assert.False(s.MoveTexturesBelowDecor());
        var group = Guid.NewGuid();
        s.Layer.Items[^1] = old with { Group = group };
        s.Layer.Items[1] = s.Layer.Items[1] with { Group = group };
        s.Layer.SortY = true;
        Assert.Equal(TextureRepair.MixedGroup, s.CheckTextureOrder());
        Assert.False(s.MoveTexturesBelowDecor());
        s.Layer.Items[^1] = old;
        s.Layer.Items.Add(Stroke(Kind.MaskHide));
        s.Layer.Items.Add(Stroke(Kind.MaskReveal));
        Assert.Equal(TextureRepair.LayerEffects, s.CheckTextureOrder());
        Assert.False(s.MoveTexturesBelowDecor());
        s.Layer.SortY = false;
        Assert.True(s.MoveTexturesBelowDecor());
        Assert.Equal(new[] { Kind.Land, Kind.Paint, Kind.Stamp, Kind.MaskHide, Kind.MaskReveal }, s.Layer.Items.Select(i => i.Kind));
        Assert.Same(old, s.Layer.Items[1]);
    }

    [Fact]
    public void RepairKeepsStrokeOrderAndDecorOrderWithIncrementalRendering()
    {
        var s = Scene();
        var remaining = new[] { Kind.Text, Kind.Road, Kind.River, Kind.Line, Kind.Region, Kind.Border, Kind.Light };
        foreach (var kind in remaining)
            s.Layer.Items.Add(Stroke(kind, 3) with { Points = [new(4, 20), new(30, 40), new(10, 70)], Text = "A" });
        s.Layer.Items.Add(Stroke(Kind.Paint));
        s.Layer.Items.Add(Stroke(Kind.Erase, 58));
        s.Layer.Items.Add(Stroke(Kind.Paint, 30) with { Asset = "snow" });
        var ordered = s.Layer.Items.Where(i => i.Kind is Kind.Paint or Kind.Erase).ToArray();
        using var engine = new MapRenderer();
        using var cached = new SKBitmap(144, 128, SKColorType.Bgra8888, SKAlphaType.Premul);
        engine.DrawIncremental(cached, s.Document);
        Assert.True(s.MoveTexturesBelowDecor());
        Assert.Equal(ordered, s.Layer.Items.Skip(1).Take(3));
        Assert.Equal(remaining, s.Layer.Items.Skip(5).Select(i => i.Kind));
        engine.DrawIncremental(cached, s.Document);
        Assert.Equal(Roof, cached.GetPixel(72, 64));
        // Compare like-for-like native BGRA surfaces. The PNG export path
        // intentionally uses RGBA and can round translucent edges differently.
        using var full = new SKBitmap(cached.Info);
        using var canvas = new SKCanvas(full);
        using var reference = new MapRenderer();
        canvas.Clear(SKColors.Transparent);
        reference.Draw(canvas, s.Document);
        canvas.Flush();
        Assert.True(full.GetPixelSpan().SequenceEqual(cached.GetPixelSpan()));
    }

    [Fact]
    public void MaterialSamplingIncludesFilledInteriorsButExcludesIslandsInHoles()
    {
        Assert.False(WorldAtlas.Inside(Center, []));
        Assert.False(WorldAtlas.Inside(Center, [Center, new(55, 50)]));
        var polygon = Stroke(Kind.Paint, 0) with
        {
            Points = [new(0, 0), new(90, 0), new(90, 90), new(0, 90), new(0, 0),
                new(20, 20), new(20, 55), new(55, 55), new(55, 20), new(20, 20), new(0, 0)]
        };
        Assert.True(Session.CoversPaint(polygon, Center));
        Assert.False(Session.CoversPaint(polygon, new(37, 38)));
        Assert.False(Session.CoversPaint(polygon, new(98, 51)));
        Assert.True(Session.CoversPaint(polygon, new(0, 50)));
        Assert.False(Session.CoversPaint(polygon with { Kind = Kind.MaskHide }, Center));
        Assert.False(Session.CoversPaint(polygon with { Kind = Kind.Erase }, Center));
        Assert.True(Session.CoversPaint(Stroke(Kind.Paint, 42), Center));
        Assert.False(Session.Hit(polygon, Center, 0));
    }

    [Fact]
    public void ConnectedLandFillKeepsOtherIslandsAndSymbolsIntact()
    {
        var s = Scene();
        s.Layer.Items[0] = Stroke(Kind.Land, 82);
        s.Layer.Items.Insert(0, Stroke(Kind.Land, 22) with { Points = [new(15, 15)] });
        using var renderer = new MapRenderer();
        using var bitmap = new SKBitmap(144, 128);
        using (var canvas = new SKCanvas(bitmap)) renderer.Draw(canvas, s.Document);
        var fill = Stroke(Kind.Paint, 0) with { Points = renderer.FillContour(Center), Clip = Clip.Land };
        Assert.True(Session.CoversPaint(fill, Center));
        Assert.False(Session.CoversPaint(fill, new(15, 15)));
        var baseColor = At(s, 98);
        var island = At(s, 15, 15);
        Assert.True(s.Paint(fill));
        Assert.Equal(Roof, At(s));
        Assert.NotEqual(baseColor, At(s, 98));
        Assert.Equal(island, At(s, 15, 15));
        Assert.True(s.Paint(fill with { Id = Guid.NewGuid(), Kind = Kind.Erase, Asset = "" }));
        Assert.Equal(baseColor, At(s, 98));
        Assert.Equal(island, At(s, 15, 15));
        Assert.Equal(Roof, At(s));
    }

    [Fact]
    public void EmptyIntermediateLayersDoNotCaptureTheEraser()
    {
        var s = new Session();
        var ground = new Layer { Name = "Custom name", Items = [Stroke(Kind.Paint)] };
        var town = new Layer { Items = [Stroke(Kind.Stamp)] };
        s.Open(new Map { Layers = [ground, new(), new(), town] });
        Assert.Equal(ground.Id, s.TextureTarget().Layer?.Id);
        Assert.True(s.Paint(Stroke(Kind.Erase)));
        Assert.Equal(Kind.Erase, ground.Items[^1].Kind);
        Assert.Empty(s.Document.Layers[1].Items);
        Assert.Empty(s.Document.Layers[2].Items);
        Assert.Same(town, s.Layer);
    }

    [Fact]
    public void ExplicitObjectModeUsesGeneratedBiomeLayerWithoutChangingItsGround()
    {
        var s = new Session();
        s.Open(ZHAtlas.Generation.Generator.Generate("Test", 640, 440));
        var ground = s.Document.Layers.Single(l => l.Name == "Biomes");
        var original = s.Layer;
        Assert.NotEmpty(ground.Ground);
        Assert.Empty(ground.Items);
        var climate = ground.Ground.ToArray();
        Assert.True(s.Paint(Stroke(Kind.Paint)));
        Assert.Equal("sand", ground.Items[^1].Asset);
        Assert.Same(original, s.Layer);
        Assert.True(s.Paint(Stroke(Kind.Erase)));
        Assert.Equal(Kind.Erase, ground.Items[^1].Kind);
        Assert.Equal(climate, ground.Ground);
    }
}
