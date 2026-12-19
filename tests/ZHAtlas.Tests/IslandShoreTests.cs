using System.Diagnostics;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public class IslandShoreTests(ITestOutputHelper output)
{
    const int Width = 161, Height = 113;
    static Item Shape(Kind kind, params Pt[] points) =>
        new() { Kind = kind, Size = 0, Roughness = 0, Points = points };

    static Item Rect(int x0, int y0, int x1, int y1, Kind kind = Kind.Land) =>
        Shape(kind, new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1));

    static LandSurface Capture(int width, int height, params Item[] shapes)
    {
        var map = new Map { Width = width, Height = height };
        map.Layers[0].Items.AddRange(shapes);
        using var bitmap = new SKBitmap(1, 1);
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new MapRenderer();
        renderer.Draw(canvas, map);
        return renderer.CaptureLand();
    }

    static void DryArc(LandSurface land, Pt[] path)
    {
        Assert.InRange(path.Length, 2, 65536);
        Assert.All(path, p => Assert.True(land.Contains(p), $"Wet point {p}"));
        for (int i = 1; i < path.Length; i++)
        {
            Assert.NotEqual(path[i - 1], path[i]);
            Assert.True(LandPaths.Shore(path[i - 1], path[i], land.Contains) == path[i],
                $"Wet shortcut {path[i - 1]} -> {path[i]}");
        }
    }

    static double Length(Pt[] points) => points.Skip(1).Select((p, i) => p.Distance(points[i])).Sum();

    [Fact]
    public void SeawardAndInlandClicksSnapToTheSameDryShoreWithoutGrabbingSpecks()
    {
        var land = Capture(Width, Height, Rect(20, 12, 120, 84), Rect(15, 37, 17, 39),
            Rect(23, 37, 24, 38, Kind.Water));
        var shore = new IslandShore(land, Width, Height);
        var sea = Assert.IsType<Pt>(shore.Snap(new(17.25f, 37.5f), 3));
        var inland = Assert.IsType<Pt>(shore.Snap(new(24.25f, 37.5f), 5));
        Assert.Equal(sea, inland);
        Assert.InRange(sea.X, 20, 20.05f);
        Assert.Equal(37.5f, sea.Y);
        Assert.True(land.Contains(sea));
        Assert.Equal(sea, shore.Snap(sea, 1));
        Assert.Equal(50, shore.Snap(new(50, 12), 0)!.Value.X);
        Assert.Equal(50.01f, shore.Snap(new(50.01f, 14), 3)!.Value.X);
        Assert.Null(shore.Snap(new(17.25f, 37.5f), 2));
        Assert.Null(shore.Snap(new(24.25f, 37.5f), 3));
        Assert.Null(shore.Snap(new(65, 50), 12));
        Assert.Null(shore.Snap(new(float.NaN, 15), 4));
        Assert.Null(shore.Snap(new(20, 39), float.PositiveInfinity));
        Assert.Null(shore.Snap(new(20, 39), -1));
    }

    [Fact]
    public void ShortAndLongArcsAreComplementaryAndKeepChainedEndpoints()
    {
        var land = Capture(Width, Height, Rect(20, 12, 120, 84));
        var shore = new IslandShore(land, Width, Height);
        var a = Assert.IsType<Pt>(shore.Snap(new(48, 9), 3));
        var b = Assert.IsType<Pt>(shore.Snap(new(121, 48), 2));
        var c = Assert.IsType<Pt>(shore.Snap(new(97, 81), 4));
        var shortPath = Assert.IsType<Pt[]>(shore.Follow(a, b));
        var longPath = Assert.IsType<Pt[]>(shore.Follow(a, b, true));
        var next = Assert.IsType<Pt[]>(shore.Follow(b, c));
        Assert.Equal(3, shortPath.Length);
        Assert.Equal(5, longPath.Length);
        Assert.Equal(a, shortPath[0]);
        Assert.Equal(b, shortPath[^1]);
        Assert.Equal(b, longPath[^1]);
        Assert.Equal(b, next[0]);
        Assert.Equal(c, next[^1]);
        Assert.True(Length(shortPath) < Length(longPath));
        Assert.Equal(shortPath.Reverse(), shore.Follow(b, a));
        Assert.Equal(longPath.Reverse(), shore.Follow(b, a, true));
        Assert.Equal(2, shore.Follow(new(22.12f, 12), new(22.80f, 12))!.Length);
        Assert.Equal(6, shore.Follow(new(22.80f, 12), new(22.12f, 12), true)!.Length);
        Assert.Null(shore.Follow(a, a));
        Assert.Null(shore.Follow(a, new(47, 33)));
        Assert.Null(shore.Follow(new(48, 8), b));
        DryArc(land, shortPath);
        DryArc(land, longPath);
        DryArc(land, next);
    }

    [Fact]
    public void TheShorterArcActuallyEntersANarrowInlet()
    {
        var land = Capture(Width, Height, Rect(20, 12, 120, 84), Rect(54, 0, 56, 60, Kind.Water));
        var shore = new IslandShore(land, Width, Height);
        var shortPath = Assert.IsType<Pt[]>(shore.Follow(new(34, 11), new(90, 13)));
        Assert.Contains(shortPath, p => p.Y >= 60);
        Assert.NotEqual(shortPath[^1], LandPaths.Shore(shortPath[0], shortPath[^1], land.Contains));
        Assert.Equal(6, shortPath.Length);
        DryArc(land, shortPath);
        var other = Assert.IsType<Pt[]>(shore.Follow(shortPath[0], shortPath[^1], true));
        Assert.Contains(other, p => p.Y > 83);
        DryArc(land, other);
    }

    [Fact]
    public void LakeRingsAreDistinctFromEachOtherAndFromTheEnclosingIsland()
    {
        var land = Capture(Width, Height, Rect(15, 10, 140, 99),
            Rect(30, 30, 60, 56, Kind.Water), Rect(80, 30, 110, 56, Kind.Water));
        var shore = new IslandShore(land, Width, Height);
        Pt a = new(30, 39), b = new(60, 39);
        var north = Assert.IsType<Pt[]>(shore.Follow(a, b));
        var south = Assert.IsType<Pt[]>(shore.Follow(a, b, true));
        Assert.Contains(north, p => p.Y < 30);
        Assert.Contains(south, p => p.Y >= 56);
        Assert.Null(shore.Follow(a, new(80, 39)));
        Assert.Null(shore.Follow(a, new(15, 39)));
        Assert.Null(shore.Follow(new(15, 39), b, true));
        Assert.Equal(north, shore.Follow(a, b));
        DryArc(land, north);
        DryArc(land, south);
    }

    [Fact]
    public void MapEdgesAreSafeAndDiagonalContactDoesNotJoinIslands()
    {
        var land = Capture(Width, Height, Rect(0, 0, 60, 60), Rect(60, 60, Width, Height));
        var shore = new IslandShore(land, Width, Height);
        var left = Assert.IsType<Pt>(shore.Snap(new(-1, 27), 2));
        var bottom = Assert.IsType<Pt>(shore.Snap(new(113, Height + 1), 2));
        Assert.InRange(left.X, 0, .05f);
        Assert.InRange(bottom.Y, Height - .05f, Height);
        Assert.Null(shore.Follow(left, bottom));
        Assert.Null(shore.Follow(bottom, left, true));
        var southeast = Assert.IsType<Pt[]>(shore.Follow(bottom, new(Width, 80)));
        var northwest = Assert.IsType<Pt[]>(shore.Follow(left, new(37, 0)));
        Assert.Equal(3, southeast.Length);
        Assert.Equal(3, northwest.Length);
        DryArc(land, southeast);
        DryArc(land, northwest);
    }

    [Fact]
    public void StairStepsAreSimplifiedAndReversingAnEqualLengthArcIsStable()
    {
        var land = Capture(Width, Height, Shape(Kind.Land,
            new(80, 6), new(130, 56), new(80, 106), new(30, 56)));
        var shore = new IslandShore(land, Width, Height);
        var top = Assert.IsType<Pt>(shore.Snap(new(80, 4), 5));
        var bottom = Assert.IsType<Pt>(shore.Snap(new(80, 108), 5));
        var first = Assert.IsType<Pt[]>(shore.Follow(top, bottom));
        var other = Assert.IsType<Pt[]>(shore.Follow(top, bottom, true));
        Assert.InRange(first.Length, 3, 16);
        Assert.InRange(other.Length, 3, 16);
        Assert.Equal(first.Reverse(), new IslandShore(land, Width, Height).Follow(bottom, top));
        DryArc(land, first);
        DryArc(land, other);
    }

    [Fact]
    public void TerritoryWithAllAnchorsOnOneShortShoreUsesTheWholeIslandExactlyOnce()
    {
        var land = Capture(Width, Height, Rect(20, 12, 120, 84));
        var shore = new IslandShore(land, Width, Height);
        var a = shore.Snap(new(38, 9), 4)!.Value;
        var b = shore.Snap(new(28, 9), 4)!.Value;
        var c = shore.Snap(new(33, 9), 4)!.Value;
        var ring = Assert.IsType<Pt[]>(shore.Territory([a, a, c, b, a]));
        Assert.Equal(a, ring[0]);
        Assert.NotEqual(a, ring[^1]);
        Assert.Contains(b, ring);
        Assert.Contains(c, ring);
        Assert.Equal(7, ring.Length);
        Assert.Equal(ring, shore.Territory([a, b, c]));
        Assert.InRange(Length([.. ring, ring[0]]), 343.5, 344);
        DryArc(land, [.. ring, ring[0]]);
    }

    [Fact]
    public void ClosingCoastalEdgeWrapsAroundAnInletAndInternalEdgesCannotCrossWater()
    {
        var land = Capture(Width, Height, Rect(20, 12, 120, 94), Rect(54, 0, 56, 59, Kind.Water));
        var shore = new IslandShore(land, Width, Height);
        Pt a = new(32, 12), b = new(90, 12);
        var ring = Assert.IsType<Pt[]>(shore.Territory([a, new(35, 76), new(87, 76), b]));
        Assert.Contains(ring, p => p.X is > 53 and < 57 && p.Y is >= 59 and <= 60);
        Assert.NotEqual(ring[0], ring[^1]);
        DryArc(land, [.. ring, ring[0]]);
        Assert.Null(shore.Territory([a, new(35, 40), new(87, 40), b]));
        Assert.Null(shore.Territory([new(35, 40), new(38, 72), new(87, 75), new(87, 40)]));
        Assert.Null(shore.Territory([a, new(4, 36), b]));
    }

    [Fact]
    public void ALoopAroundOnlyLakeWaterDoesNotCreateAnInvisibleTerritory()
    {
        var land = Capture(Width, Height, Rect(8, 8, 142, 104), Rect(55, 36, 94, 69, Kind.Water));
        var shore = new IslandShore(land, Width, Height);
        Assert.Null(shore.Territory([new(55, 55), new(73, 36), new(94, 53)]));
        Assert.False(shore.Approach(new(54.96f, 48), new(94.05f, 48), out _, out _));
    }

    [Fact]
    public void TerritoryRejectsWetBridgesDegeneratePolygonsAndExcessiveInput()
    {
        var land = Capture(Width, Height, Rect(8, 8, 60, 98), Rect(75, 8, 145, 98));
        var shore = new IslandShore(land, Width, Height);
        Pt a = new(20, 20), b = new(39, 20), c = new(37, 69);
        Assert.Equal(new[] { a, b, c }, shore.Territory([a, b, c, a]));
        Assert.Null(shore.Territory([new(60, 28), new(75, 28), new(75, 67), new(60, 67)]));
        Assert.Null(shore.Territory([a, b, a]));
        Assert.Null(shore.Territory([a, b, new(48, 20)]));
        Assert.Null(shore.Territory([a, b, new(float.NaN, 20)]));
        Assert.Null(shore.Territory(new Pt[65538]));
    }

    [Fact]
    public void ReducedMaskKeepsMapCoordinatesAndAnUnbrokenSharedJoin()
    {
        // Above the native mask budget, neither cell dimension is an integer
        // number of map units. Only the tiny destination surface is rendered.
        const int width = 4096, height = 2400;
        var land = Capture(width, height, Rect(800, 540, 3270, 1850));
        var shore = new IslandShore(land, width, height);
        var a = Assert.IsType<Pt>(shore.Snap(new(1000.25f, 541), 8));
        var b = Assert.IsType<Pt>(shore.Snap(new(3271, 1454), 8));
        var c = Assert.IsType<Pt>(shore.Snap(new(2980, 1852), 8));
        Assert.InRange(a.Y, 539, 541);
        Assert.InRange(b.X, 3269, 3271);
        Assert.InRange(c.Y, 1849, 1851);
        var first = Assert.IsType<Pt[]>(shore.Follow(a, b));
        var second = Assert.IsType<Pt[]>(shore.Follow(b, c));
        Assert.Equal(a, first[0]);
        Assert.Equal(b, first[^1]);
        Assert.Equal(b, second[0]);
        Assert.Equal(c, second[^1]);
        DryArc(land, first);
        DryArc(land, second);
    }

    [Fact]
    public void RepeatedPreviewOnARuggedIslandUsesTheCapturedFrameAfterDisposal()
    {
        const int width = 1600, height = 1000;
        var island = Shape(Kind.Land, new(242, 170), new(625, 248), new(915, 103), new(1335, 208),
            new(1431, 594), new(1130, 831), new(678, 701), new(490, 886), new(113, 598)) with { Roughness = .8f };
        var land = Capture(width, height, island);
        var shore = new IslandShore(land, width, height);
        var a = Assert.IsType<Pt>(shore.Snap(new(413, 205), 36));
        var b = Assert.IsType<Pt>(shore.Snap(new(1300, 700), 36));
        var clock = Stopwatch.StartNew();
        var path = Assert.IsType<Pt[]>(shore.Follow(a, b));
        output.WriteLine($"First arc {clock.Elapsed.TotalMilliseconds:F3} ms, {path.Length} points.");
        DryArc(land, path);
        Assert.Equal(a, path[0]);
        Assert.Equal(b, path[^1]);
        clock.Restart();
        for (int i = 0; i < 100; i++)
        {
            var point = shore.Snap(new(1300 + i % 10, 700), 36);
            if (point != null) shore.Follow(a, point.Value);
        }
        output.WriteLine($"100 snapshots, radius 36 plus arc, mean {clock.Elapsed.TotalMilliseconds / 100:F3} ms.");
    }
}
