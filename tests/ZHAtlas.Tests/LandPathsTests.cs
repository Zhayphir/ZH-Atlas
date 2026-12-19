using System.Diagnostics;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public class LandPathsTests(ITestOutputHelper output)
{
    static Item Route(params Pt[] points) => new() { Kind = Kind.Road, Points = points };
    static readonly Item Arch = Route(new(0, 0), new(100, 0)) with
    {
        HandlesOut = [new(0, 80), new(100, 0)],
        HandlesIn = [new(0, 0), new(100, 80)]
    };

    [Theory]
    [InlineData(Kind.Road, PathStyle.Dirt)]
    [InlineData(Kind.Road, PathStyle.Railway)]
    [InlineData(Kind.River, PathStyle.Rapids)]
    [InlineData(Kind.Border, PathStyle.Frontier)]
    public void AllStylesCatchNarrowWaterBetweenDryKnots(Kind kind, PathStyle style)
    {
        var item = Route(new(15, 150), new(140, 30), new(400, 110)) with
        {
            Kind = kind, Style = style, Size = 70, Pressure = [.4f, 1, .2f], Dashed = true
        };
        static bool Dry(Pt p) => p.X is < 81.36f or >= 81.51f;
        Assert.All(item.Points, p => Assert.True(Dry(p)));
        Assert.False(LandPaths.OnLand(item, Dry));
        Assert.False(LandPaths.OnLand(item with { Smooth = false }, Dry));
        Assert.True(LandPaths.OnLand(item, p => true));
    }

    [Fact]
    public void DetectsActualSmoothPathAndDoesNotUseTheHandlePolygon()
    {
        var bend = Route(new(0, 0), new(50, 100), new(100, 100));
        Assert.True(LandPaths.OnLand(bend with { Smooth = false }, p => p.Y <= 100));
        Assert.False(LandPaths.OnLand(bend, p => p.Y <= 100));
        Assert.True(LandPaths.OnLand(Arch, p => p.Y <= 60));
        Assert.False(LandPaths.OnLand(Arch, p => p.Distance(new(50, 60)) > .09f));
        Assert.True(LandPaths.OnLand(Arch with { Smooth = false }, p => p.Y == 0));
        var loop = Arch with { Points = [new(0, 0), new(0, 0)] };
        Assert.False(LandPaths.OnLand(loop, p => p.Y < 45));
    }

    [Fact]
    public void OnlyRegionsIncludeTheClosingSegment()
    {
        var item = Route(new(0, 0), new(80, 0), new(80, 80)) with { Kind = Kind.Border };
        // The closing cubic passes through (35,45), the straight side through (40,40).
        static bool Dry(Pt p) => p.Distance(new(40, 40)) > 8;
        Assert.True(LandPaths.OnLand(item, Dry));
        Assert.False(LandPaths.OnLand(item with { Kind = Kind.Region }, Dry));
        Assert.False(LandPaths.OnLand(item with { Kind = Kind.Region, Smooth = false }, Dry));
    }

    [Fact]
    public void ShoreTraversesInOrderEvenIfTheEndpointIsDryAgain()
    {
        Pt a = new(-5, 2), b = new(250, 2);
        static bool Dry(Pt p) => p.X is < 12.32f or >= 12.49f and < 88.2f or >= 91;
        var first = Assert.IsType<Pt>(LandPaths.Shore(a, b, Dry));
        var last = Assert.IsType<Pt>(LandPaths.Shore(b, a, Dry));
        Assert.InRange(first.X, 12.319f, 12.32f);
        Assert.InRange(last.X, 91, 91.001f);
        Assert.True(Dry(first) && Dry(last));
        Assert.True(LandPaths.OnLand(Route(a, first), Dry));
        Assert.Null(LandPaths.Shore(new(90, 2), a, Dry));
        Assert.Equal(b, LandPaths.Shore(a, b, _ => true));
        Assert.Equal(a, LandPaths.Shore(a, a, Dry));
    }

    [Fact]
    public void CrossingOnlyThreeThousandthsOfAPixelStillFindsTheFirstWetCorner()
    {
        Pt a = new(0, .003f), b = new(10, 10.003f);
        static bool Dry(Pt p) => MathF.Floor(p.X) != 4 || MathF.Floor(p.Y) != 5;
        var straight = Route(a, b);
        Assert.False(LandPaths.OnLand(straight, Dry));
        Assert.False(LandPaths.OnLand(ZHAtlas.Editor.Curves.Manual(straight), Dry));
        var fromLeft = Assert.IsType<Pt>(LandPaths.Shore(a, b, Dry));
        var fromRight = Assert.IsType<Pt>(LandPaths.Shore(b, a, Dry));
        Assert.InRange(fromLeft.X, 4.9965f, 4.997f);
        Assert.InRange(fromRight.X, 5, 5.0005f);
        Assert.True(Dry(fromLeft) && Dry(fromRight));
        Assert.True(LandPaths.OnLand(Route(a, fromLeft), Dry));
    }

    [Fact]
    public void MarineSearchChecksSeveralShoresAndHonorsTheRadius()
    {
        Pt center = new(60, 60);
        static bool Islands(Pt p) => p.Distance(new(76, 72)) <= 2 || p.X <= 41.55f;
        var snapped = Assert.IsType<Pt>(LandPaths.NearLand(center, 36, Islands));
        Assert.True(Islands(snapped));
        Assert.InRange(snapped.Distance(center), 17.999f, 18.02f);
        Assert.Null(LandPaths.NearLand(center, 17.9f, Islands));
        Assert.Equal(center, LandPaths.NearLand(center, 0, _ => true));
        Assert.Null(LandPaths.NearLand(center, 0, Islands));
        Assert.Equal(new Pt(60, 64), LandPaths.NearLand(center, 4, p => p.Y >= 64));
    }

    [Fact]
    public void SnapProjectsOntoFiniteSegmentsInRangeAndChoosesTheClosestOne()
    {
        var path = Route(new(3, 2), new(3, 2), new(13, 2), new(13, 12)) with { Smooth = false };
        Assert.Equal(new Pt(3, 2), LandPaths.Snap(path, new(0, 2), 3));
        Assert.Null(LandPaths.Snap(path, new(0, 2), 2.99f));
        Assert.Equal(new Pt(13, 7), LandPaths.Snap(path, new(12, 7), 10));
        Assert.Equal(new Pt(8, 2), LandPaths.Snap(path, new(8, 2), 0));
        Assert.Equal(new Pt(8, 7), LandPaths.Snap(path with { Kind = Kind.Region }, new(8, 7), 0));
        Assert.Null(LandPaths.Snap(path, default, -1));
        Assert.Null(LandPaths.Snap(path, default, float.NaN));
        Assert.Null(LandPaths.Snap(Route(), default, 2));
    }

    [Fact]
    public void SnapIncludesAutomaticAndManualCurvesAtArbitraryParameters()
    {
        Assert.Equal(new Pt(50, 60), LandPaths.Snap(Arch, new(50, 63), 3));
        Assert.Null(LandPaths.Snap(Arch, new(50, 63), 2.99f));
        Assert.Null(LandPaths.Snap(Arch, new(50, 0), 15));
        Assert.Equal(new Pt(15.625f, 45), LandPaths.Snap(Arch, new(15.625f, 45), 0));
        var bend = Route(new(0, 0), new(50, 100), new(100, 100));
        var loop = Arch with { Points = [new(0, 0), new(0, 0)] };
        foreach (var path in new[] { Arch, bend, loop, bend with { Kind = Kind.Region } })
        {
            var manual = ZHAtlas.Editor.Curves.Manual(path);
            for (int i = 0; i < path.Points.Length - (path.Kind == Kind.Region ? 0 : 1); i++)
            {
                var q = ZHAtlas.Editor.Curves.Evaluate(manual, i, .739f);
                var hit = Assert.IsType<Pt>(LandPaths.Snap(path, q, .001f));
                Assert.InRange(q.Distance(hit), 0, .0001f);
            }
        }
    }

    [Fact]
    public void InvalidOrPathologicalInputIsBounded()
    {
        int probes = 0;
        bool Dry(Pt p) { probes++; return true; }
        Assert.False(LandPaths.OnLand(Route(), Dry));
        Assert.True(LandPaths.OnLand(Route(new Pt(1, 0)), Dry));
        Assert.False(LandPaths.OnLand(Arch with { HandlesIn = null }, Dry));
        Assert.False(LandPaths.OnLand(Route(new(1, 0), new(float.PositiveInfinity, 0)), Dry));
        Assert.Null(LandPaths.Shore(new(1, 0), new(float.MaxValue, 0), Dry));
        Assert.Null(LandPaths.NearLand(default, float.NaN, Dry));
        Assert.Null(LandPaths.NearLand(default, float.MaxValue, p => { probes++; return false; }));
        Assert.InRange(probes, 1, 65545);
    }

    [Fact]
    public void LiveMaskKeepsAOnePixelCanalAndBoundsPointerWork()
    {
        using var bitmap = new SKBitmap(2048, 96);
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new MapRenderer();
        var map = new Map { Width = 2048, Height = 96 };
        map.Layers[0].Items.Add(new Item { Kind = Kind.Land, Size = 0, Roughness = 0,
            Points = [new(0, 0), new(2048, 0), new(2048, 96), new(0, 96)] });
        map.Layers[0].Items.Add(new Item { Kind = Kind.Water, Size = 0, Roughness = 0,
            Points = [new(1753, 0), new(1754, 0), new(1754, 96), new(1753, 96)] });
        map.Layers[0].Items.Add(new Item { Kind = Kind.Water, Size = 0, Roughness = 0,
            Points = [new(1860, 0), new(1980, 0), new(1980, 96), new(1860, 96)] });
        renderer.Draw(canvas, map);
        Pt start = new(0, 45), end = new(2047, 54);
        Assert.False(LandPaths.OnLand(Route(start, end), renderer.IsLand));
        int probes = 0;
        Pt shore = Assert.IsType<Pt>(LandPaths.Shore(start, end, p => { probes++; return renderer.IsLand(p); }));
        Assert.InRange(probes, 1, 14100);
        Assert.InRange(shore.X, 1752.999f, 1753);
        Assert.True(renderer.IsLand(shore));
        Assert.True(LandPaths.OnLand(Route(start, shore), renderer.IsLand));
        bool IsDry(Pt p) => renderer.IsLand(p);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++) LandPaths.Shore(start, end, IsDry);
        output.WriteLine($"First shore {probes} probes, {watch.Elapsed.TotalMilliseconds / 100:F3} ms mean over 100 segments.");
        watch.Restart();
        for (int i = 0; i < 100; i++) LandPaths.NearLand(new(1920, 45), 36, IsDry);
        output.WriteLine($"36-unit marine search, {watch.Elapsed.TotalMilliseconds / 100:F3} ms mean over 100 misses.");
    }
}
