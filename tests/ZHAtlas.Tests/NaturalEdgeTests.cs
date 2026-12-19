using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class NaturalEdgeTests
{
    static Map MapWithCoast() => new()
    {
        Width = 384, Height = 256, Seed = 867, Coast = 1.2f,
        Layers = [new() { Items = [new() { Kind = Kind.Land, Size = 0, Roughness = 0,
            Points = [new(0, 0), new(248, 0), new(248, 256), new(0, 256)] }] }, new()]
    };

    static Item Brush(float? blend) => new()
    {
        Kind = Kind.Paint, Size = 132, Opacity = 1, Softness = .55f, Color = "#C52456",
        NaturalEdge = blend, Points = [new(113, 126)]
    };

    static SKBitmap Draw(Map map)
    {
        using var engine = new MapRenderer();
        var buffer = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        engine.DrawIncremental(buffer, map);
        return buffer;
    }

    static void Same(SKBitmap a, SKBitmap b) => Assert.True(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()));

    [Fact]
    public void ApplyingNaturalBlendIsLocalUndoableAndDoesNotTouchHardEdges()
    {
        var map = MapWithCoast();
        var vm = new Session();
        map.Layers[0].Ground.Add(Brush(.4f));
        var paint = Brush(null);
        map.Layers[1].Ground.AddRange([paint, Brush(null) with { Softness = 0 },
            Brush(.3f) with { Kind = Kind.Erase }, Brush(null) with { Kind = Kind.Biome, Asset = "bio-rock", Clip = Clip.Land }]);
        vm.Open(map);
        vm.Layer.Locked = true;
        Assert.Equal(0, vm.BlendGround(.8f));
        vm.Layer.Locked = false;
        Assert.Equal(0, vm.BlendGround(float.NaN));
        Assert.Equal(1, vm.BlendGround(.8f));
        Assert.Equal(.8f, vm.Layer.Ground[0].NaturalEdge);
        Assert.Equal(.4f, vm.Document.Layers[0].Ground.Single().NaturalEdge);
        Assert.Equal(0, vm.BlendGround(.8f));
        Assert.Equal(1, vm.UndoCount);
        vm.Undo();
        Assert.Same(paint, vm.Layer.Ground[0]);
        vm.Redo();
        Assert.Equal(1, vm.BlendGround(0));
        Assert.Equal(0f, vm.Layer.Ground[0].NaturalEdge);
    }

    [Fact]
    public void SameLegacyAndZeroEdgesWithUnchangedOpaqueInterior()
    {
        var map = MapWithCoast();
        var list = map.Layers[0].Ground;
        list.Add(Brush(null));
        using var uniform = Draw(map);
        list[0] = Brush(0);
        using var zero = Draw(map);
        Same(uniform, zero);
        list[0] = Brush(.88f);
        using var edge = Draw(map);
        using var again = Draw(map.Copy());
        Same(again, edge);
        Assert.Equal(SKColor.Parse("#C52456"), edge.GetPixel(113, 126));
        Assert.Equal(uniform.GetPixel(370, 42), edge.GetPixel(370, 42));
        int changed = 0, lighter = 0, darker = 0;
        for (int x = 0; x < map.Width; x++)
        {
            int delta = edge.GetPixel(x, 126).Green - uniform.GetPixel(x, 126).Green;
            if (Math.Abs(delta) > 2) changed++;
            if (delta > 8) lighter++;
            if (delta < -8) darker++;
        }
        Assert.True(changed > 20 && lighter > 0 && darker > 0, $"Profile {changed} {lighter} {darker}");
        list[0] = Brush(.88f) with { Softness = 0 };
        using var hard = Draw(map);
        list[0] = list[0] with { NaturalEdge = null };
        using var before = Draw(map);
        Same(before, hard);
    }

    [Theory]
    [InlineData(Clip.Land)]
    [InlineData(Clip.Water)]
    public void ShoreMaskWinsOverNoiseAndEraser(Clip clip)
    {
        var map = MapWithCoast();
        using var baseline = Draw(map);
        var layer = map.Layers[1];
        layer.Clip = clip;
        var mark = Brush(1) with { Asset = "lava", Size = 180, Points = [new(248, 128)] };
        layer.Ground.Add(mark);
        using var painted = Draw(map);
        int x = clip == Clip.Land ? 206 : 290;
        Assert.NotEqual(baseline.GetPixel(x, 128), painted.GetPixel(x, 128));
        layer.Ground.Add(mark with { Kind = Kind.Erase, Id = Guid.NewGuid(), Asset = "", Size = 170, Points = [new(x, 128)] });
        using var removed = Draw(map);
        Assert.Equal(baseline.GetPixel(x, 128), removed.GetPixel(x, 128));
        for (int y = 0; y < map.Height; y++)
        for (int u = clip == Clip.Land ? 249 : 0; u < (clip == Clip.Land ? map.Width : 247); u++)
        {
            Assert.Equal(baseline.GetPixel(u,y), painted.GetPixel(u,y));
            Assert.Equal(baseline.GetPixel(u,y), removed.GetPixel(u,y));
        }
    }

    [Fact]
    public void PartialPressureAndCustomPatternStayIdenticalInTilesAndFreshDraws()
    {
        var map = MapWithCoast();
        using var pattern = new SKBitmap(16, 16);
        pattern.Erase(SKColors.Transparent);
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 16; y++)
            pattern.SetPixel(x, y, new SKColor((byte)(x*15), 82, (byte)(y*15), (byte)(60 + 10*y)));
        using var png = pattern.Encode(SKEncodedImageFormat.Png, 100);
        var id = AtlasFile.Add(map, png.ToArray(), "Hand-painted");
        map.Layers[0].Ground.Add(Brush(.85f) with { Asset = "sand" });
        map.Layers[1].Opacity = .71f;
        var list = map.Layers[1].Ground;
        using var engine = new MapRenderer();
        using var buffer = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        engine.DrawIncremental(buffer, map);
        list.Add(Brush(.94f) with { Angle = 27, Asset = id, TextureOffset = new(-12, 101), TextureScale = 1.36f,
            Points = [new(0, 20),new(180, 117), new(292, 213)], Pressure = [.17f,1,.5f] });
        engine.DrawIncremental(buffer, map);
        list.Add(Brush(.8f) with { Kind = Kind.Erase, Size = 41, Opacity = .64f });
        var dirty = engine.DrawIncremental(buffer, map);
        Assert.InRange(dirty.Width, 40, 110);
        using var fresh = Draw(map);
        Same(fresh, buffer);
        string file = Path.Combine(Path.GetTempPath(), $"zh-edges-{Guid.NewGuid():N}.png");
        try
        {
            var options = new Options(1536, 1024);
            using var full = SKBitmap.Decode(Exporter.Preview(map, options.Width, options));
            Exporter.Save(file, map, options);
            using var strips = SKBitmap.Decode(file);
            Same(full, strips);
        }
        finally { File.Delete(file); }
    }
}
