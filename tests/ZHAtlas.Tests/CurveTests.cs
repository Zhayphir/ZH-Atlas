using Xunit;
using SkiaSharp;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class CurveTests
{
    static Item Route() => new() { Kind = Kind.River, Points = [new(40, 140), new(140, 25), new(270, 160)], Size = 8 };

    [Fact]
    public void ManualHandlesMatchCatmullRomAndDraggingDoesNotMutateHistory()
    {
        var route = Route();
        var path = Curves.Manual(route);
        Assert.Equal(new Pt(40 + 100f / 6, 140 - 115f / 6), path.HandlesOut![0]);
        var altered = Curves.Move(path, 0, new(70, 10), 1);
        Assert.Equal(new Pt(70, 10), altered.HandlesOut![0]);
        Assert.NotEqual(path.HandlesOut![0], altered.HandlesOut![0]);
        var moved = Curves.Move(altered, 0, new(50, 140));
        Assert.Equal(new Pt(80, 10), moved.HandlesOut![0]);
        Assert.Equal(altered.HandlesIn![0] + new Pt(10, 0), moved.HandlesIn![0]);
        Assert.Equal(new Pt(40, 140), route.Points[0]);
        var map = new Map(); map.Layers[0].Items.Add(altered);
        var vm = new Session(); vm.Open(map); vm.Select([altered]); vm.Arrange(2, 0);
        Assert.Equal(60f, (vm.Selection.First().HandlesOut![0] - vm.Selection.First().Points[0]).X);
        vm.Undo(); Assert.Same(altered, vm.Layer.Items[0]);
        vm.Redo(); Assert.NotSame(altered, vm.Layer.Items[0]);
    }

    [Theory]
    [InlineData(Kind.Road, 0)]
    [InlineData(Kind.Region, 2)]
    [InlineData(Kind.Text, 1)]
    public void InsertingSplitsTheActualCubicAndKeepsProfiles(Kind kind, int i)
    {
        var path = Curves.Manual(Route() with { Kind = kind, Pressure = [.25f, .65f, .9f] });
        var query = Curves.Evaluate(path, i, .4f);
        if (kind != Kind.Text) Assert.True(Session.Hit(path, query, .01f));
        var result = Curves.Insert(path, query);
        Assert.Equal(4, result.Points.Length);
        Assert.Equal(4, result.Pressure!.Length);
        for (int k = 0; k <= 50; k++)
        {
            float t = k / 50f;
            Pt b = t <= .4f ? Curves.Evaluate(result, i, t / .4f) : Curves.Evaluate(result, i + 1, (t - .4f) / .6f);
            Assert.InRange(b.Distance(Curves.Evaluate(path, i, t)), 0, .015f);
        }
        var back = Curves.Remove(result, i + 1);
        Assert.Equal(path.Points, back.Points);
        Assert.Equal(path.Pressure, back.Pressure);
    }

    [Fact]
    public void PenWidthsChangeCoverageWithoutMultiplyingOpacity()
    {
        var stroke = new Item
        {
            Kind = Kind.Paint,
            Points = [new(32, 64), new(126, 64), new(220, 64)],
            Size = 48,
            Pressure = [.1f, .5f, 1],
            Softness = 0,
            Opacity = .5f,
            Color = "#41211D"
        };
        var map = new Map { Width = 256, Height = 128 }; map.Layers[0].Items.Add(stroke);
        using var bitmap = new SKBitmap(256, 128);
        bitmap.Erase(SKColors.Transparent);
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new MapRenderer();
        renderer.Draw(canvas, map, transparent: true);
        Assert.Equal(0, bitmap.GetPixel(32, 79).Alpha);
        Assert.InRange(bitmap.GetPixel(220, 79).Alpha, 127, 128);
        for (int i = 32; i < 221; i++) Assert.InRange(bitmap.GetPixel(i, 64).Alpha, 127, 128);
        map.Layers[0].Items[0] = stroke with { Kind = Kind.Land, Roughness = 0 };
        renderer.Draw(canvas, map);
        Assert.False(renderer.IsLand(new(32, 79)));
        Assert.True(renderer.IsLand(new(220, 79)));
    }

    [Fact]
    public void BadPressureOrMissingTangentIsRejected()
    {
        var map = new Map();
        var bad = Route() with { Pressure = [1, .4f] };
        map.Layers[0].Items.Add(bad);
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        map.Layers[0].Items[0] = Curves.Manual(Route()) with { HandlesIn = null };
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
    }
}
