using Xunit;
using SkiaSharp;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public class BorderRegionsTests
{
    static Item Border(params Pt[] p) => new() { Kind = Kind.Border, Points = p, Smooth = false };
    static Item Box(int x, int y, int w, int h) => Border(new(x, y), new(x + w, y), new(x + w, y + h),
        new(x, y + h), new(x, y));
    static bool Contains(Pt[] ring, float x, float y) => WorldAtlas.Inside(new(x, y), ring);
    static bool Island(Pt p) => p.X is >= 10 and < 110 && p.Y is >= 10 and < 90;
    static Pt[][] Find(Item added, Item[]? existing = null, CoastSide side = CoastSide.Smaller) =>
        BorderRegions.Find(120, 100, Island, existing ?? [], added, side);

    [Fact]
    public void OpenLinesAndRetracingPreviousLoopsNeverCreateTerritories()
    {
        var shore = Border(new(31, 10), new(31, 89));
        var loop = Box(40, 18, 30, 60);
        Assert.Empty(Find(Border(new(70, 12), new(60, 73)), [loop, shore]));
        Assert.Empty(Find(Border(new(34, 24), new(85, 39), new(80, 70), new(37, 30))));
        Assert.Empty(Find(shore, [shore]));
        Assert.Empty(Find(loop with { Points = loop.Points.Reverse().ToArray() }, [loop]));
        Assert.Empty(Find(loop with { Kind = Kind.River }));
        Assert.Empty(BorderRegions.Find(120, 100, _ => false, [], loop));
    }

    [Theory]
    [InlineData(CoastSide.Smaller)]
    [InlineData(CoastSide.Larger)]
    [InlineData(CoastSide.Both)]
    public void LoopLargerThanItsComplementAlwaysKeepsOnlyItsInterior(CoastSide side)
    {
        var box = Box(15, 15, 90, 70);
        var ring = Assert.Single(Find(box, side: side));
        Assert.True(Contains(ring, 65, 60));
        Assert.False(Contains(ring, 13, 35));
        Assert.InRange(ring.Length, 4, 8);
        var prior = Border(new(15, 15), new(105, 15), new(105, 85));
        var added = Border(new(15, 15), new(15, 85), new(105, 85));
        var joined = Assert.Single(Find(added, [prior], side));
        Assert.True(Contains(joined, 65, 60));
        Assert.False(Contains(joined, 13, 35));
        Assert.Empty(Find(added, [prior with { Kind = Kind.Road }], side));
    }

    [Fact]
    public void CoastalCutUsesActualCovesAndToleratesTheLastLandPixel()
    {
        static bool Bay(Pt p) => Island(p) && !(p.X < 27 && p.Y is >= 32 and < 49);
        var line = Border(new(40, 11), new(40, 89));
        Pt[][] Cut(CoastSide side) => BorderRegions.Find(120, 100, Bay, [], line, side);
        var smaller = Assert.Single(Cut(CoastSide.Smaller));
        var larger = Assert.Single(Cut(CoastSide.Larger));
        Assert.Equal(2, Cut(CoastSide.Both).Length);
        Assert.True(Contains(smaller, 18, 28));
        Assert.True(Contains(smaller, 18, 58));
        Assert.False(Contains(smaller, 18, 39));
        Assert.False(Contains(smaller, 82, 39));
        Assert.True(Contains(larger, 82, 39));
        Assert.False(Contains(larger, 18, 28));
        Assert.True(Contains(smaller, 39.5f, 53));
        Assert.True(Contains(larger, 40.5f, 53));
    }

    [Theory]
    [InlineData(CoastSide.Smaller)]
    [InlineData(CoastSide.Larger)]
    [InlineData(CoastSide.Both)]
    public void ClosedStrokeSharingAnEntireShoreAndOldEdgeCannotSelectTheComplement(CoastSide side)
    {
        var box = Box(10, 10, 84, 67);
        var existing = Border(new(94, 60), new(94, 77));
        var ring = Assert.Single(Find(box, [existing], side));
        Assert.True(Contains(ring, 14, 16));
        Assert.True(Contains(ring, 89, 65));
        Assert.False(Contains(ring, 99, 72));
    }

    [Theory]
    [InlineData(CoastSide.Smaller)]
    [InlineData(CoastSide.Larger)]
    [InlineData(CoastSide.Both)]
    public void ALoopMadeOfThreeBordersAlongTheShoreAlwaysKeepsItsInterior(CoastSide side)
    {
        Item[] old = [Border(new(10, 10), new(94, 10)), Border(new(94, 10), new(94, 61))];
        var closing = Border(new(10, 10), new(10, 67), new(94, 67), new(94, 61));
        var ring = Assert.Single(Find(closing, old, side));
        Assert.True(Contains(ring, 14, 16));
        Assert.True(Contains(ring, 89, 65));
        Assert.False(Contains(ring, 99, 72));
    }

    [Fact]
    public void BothSidesRetainTheExactSameSimplifiedCoastToCoastCurve()
    {
        var curve = Border(new(57, 10), new(72, 29), new(45, 44), new(78, 61), new(42, 90)) with { Smooth = true };
        var parts = Find(curve, side: CoastSide.Both);
        Assert.Equal(2, parts.Length);
        static Pt[] Shared(Pt[] ring) => ring.Where(p => p.X is > 10 and < 110)
            .OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
        Assert.Equal(Shared(parts[0]), Shared(parts[1]));
        for (int y = 10; y < 90; ++y)
            for (int x = 10; x < 110; ++x)
                Assert.NotEqual(Contains(parts[0], x + .37f, y + .19f), Contains(parts[1], x + .37f, y + .19f));
    }

    [Fact]
    public void ThreeExistingSegmentsAndAnInteriorIntersectionCloseOnlyTheNewFace()
    {
        Item[] existing = [Box(70, 50, 24, 23), Border(new(26, 25), new(54, 25)),
            Border(new(26, 21), new(26, 62)), Border(new(26, 62), new(56, 62))];
        var ring = Assert.Single(Find(Border(new(52, 20), new(52, 72)), existing));
        Assert.True(Contains(ring, 40, 45));
        Assert.False(Contains(ring, 80, 60));
        Assert.False(Contains(ring, 57, 50));
    }

    [Fact]
    public void AnOpenNewBorderBetweenExistingBordersSplitsOnlyItsOriginalFace()
    {
        var existing = new[] { Border(new(33, 10), new(33, 90)), Border(new(74, 10), new(74, 90)) };
        var parts = Find(Border(new(33, 36), new(74, 36)), existing, CoastSide.Both);
        Assert.Equal(2, parts.Length);
        Assert.All(parts, p => Assert.All(p, v => Assert.InRange(v.X, 33, 74)));
    }

    [Fact]
    public void ManualBezierHandlesAndAutomaticCurvesFollowTheRenderedPath()
    {
        var line = Border(new(30, 10), new(30, 90)) with
        {
            Smooth = true, HandlesOut = [new(60, 28), new(30, 90)], HandlesIn = [new(30, 10), new(60, 72)]
        };
        var ring = Assert.Single(Find(line));
        Assert.True(Contains(ring, 48, 50));
        Assert.False(Contains(ring, 48, 16));
        var auto = Border(new(25, 10), new(52, 50), new(25, 90)) with { Smooth = true };
        var smooth = Assert.Single(Find(auto));
        Assert.True(Contains(smooth, 48, 50));
        Assert.False(Contains(smooth, 48, 15));
        Assert.InRange(smooth.Length, 5, 64);
    }

    [Fact]
    public void TwoIslandsNeverShareAPolygonOrAStitchAcrossOpenWater()
    {
        static bool Archipelago(Pt p) => Island(p) && p.X is < 49 or >= 67;
        var cut = Border(new(11, 30), new(109, 30));
        var regions = BorderRegions.Find(120, 100, Archipelago, [], cut);
        Assert.Equal(2, regions.Length);
        Assert.Contains(regions, r => Contains(r, 31, 20));
        Assert.Contains(regions, r => Contains(r, 83, 20));
        Assert.All(regions, p => Assert.True(p.All(v => v.X <= 49) || p.All(v => v.X >= 67)));
    }

    [Fact]
    public void LakesAndAnExistingEnclaveStayOutOfTheRegion()
    {
        static bool Lakes(Pt p) => Island(p) && !(p.X is >= 28 and < 57 && p.Y is >= 23 and < 34 or >= 41 and < 51);
        var enclave = Box(31, 58, 32, 17);
        var ring = Assert.Single(BorderRegions.Find(120, 100, Lakes, [enclave], Box(15, 15, 90, 70)));
        for (int y = 17; y < 83; y += 2)
            for (int x = 17; x < 102; x += 2)
            {
                Pt p = new(x + .5f, y + .5f);
                Assert.Equal(Lakes(p) && !Contains(enclave.Points, p.X, p.Y), WorldAtlas.Inside(p, ring));
            }
    }

    [Fact]
    public void SelfCrossingStrokeCanCreateTwoSeparateFaces()
    {
        var eight = Border(new(25, 25), new(92, 75), new(25, 75), new(92, 25), new(25, 25));
        var parts = Find(eight);
        Assert.Equal(2, parts.Length);
        Assert.Contains(parts, p => Contains(p, 56, 35));
        Assert.Contains(parts, p => Contains(p, 56, 67));
    }

    [Fact]
    public void LargeDocumentHasABoundedNumberOfMaskProbes()
    {
        int calls = 0;
        var map = BorderRegions.Find(16384, 16384, p =>
        {
            ++calls;
            return true;
        }, [], Box(4096, 4096, 8192, 8192));
        var ring = Assert.Single(map);
        Assert.True(Contains(ring, 8192, 8192));
        Assert.InRange(calls, 1, 2_097_152);
    }

    [Fact]
    public void AnIsolatedPuddleMayReachNearbySeaButDoesNotExtendOrdinaryOpenBorders()
    {
        static bool Puddle(Pt p) => Island(p) && !(p.X is >= 40 and < 42 && p.Y is >= 17 and < 19);
        var cut = Border(new(40, 19), new(40, 89));
        var part = Assert.Single(BorderRegions.Find(120, 100, Puddle, [], cut));
        Assert.True(Contains(part, 19, 50));
        Assert.False(Contains(part, 60, 50));
        Assert.Empty(BorderRegions.Find(120, 100, Island, [], cut));
        Assert.Empty(BorderRegions.Find(120, 100, Puddle, [], Border(new(40, 19), new(40, 84))));
    }

    [Fact]
    public void OrvalFractalShoreClosesBothProvincesAtTheFirstWetPixel()
    {
        var map = new Map { Width = 1800, Height = 1200, Coast = 1.28f, Seed = 839 };
        void Island(params Pt[] points) => map.Layers[0].Items.Add(
            new() { Kind = Kind.Land, Points = points, Size = 0, Roughness = .97f });
        Island(new(35, 712), new(125, 545), new(100, 439), new(326, 354), new(457, 242), new(621, 274),
            new(700, 102), new(897, 37), new(1045, 93), new(1135, 71), new(1267, 171), new(1480, 169),
            new(1610, 254), new(1590, 345), new(1745, 472), new(1670, 609), new(1682, 766), new(1524, 818),
            new(1449, 960), new(1228, 1022), new(1082, 1119), new(940, 1042), new(862, 1068), new(803, 974),
            new(700, 995), new(530, 944), new(467, 860), new(302, 915), new(239, 783), new(141, 800));
        Island(new(1552, 1066), new(1619, 954), new(1660, 979), new(1745, 943), new(1721, 1096), new(1620, 1130));
        Island(new(341, 1042), new(392, 990), new(452, 1047), new(387, 1091));
        using var renderer = new MapRenderer();
        using var image = new SKBitmap(map.Width, map.Height);
        using var canvas = new SKCanvas(image);
        renderer.Draw(canvas, map);
        var land = renderer.CaptureLand();
        Item Cut(params Pt[] p)
        {
            p[0] = LandPaths.Shore(p[1], p[0], land.Contains)!.Value;
            p[^1] = LandPaths.Shore(p[^2], p[^1], land.Contains)!.Value;
            return Border(p);
        }
        var west = Cut(new(872, 3), new(806, 277), new(925, 435),
            new(876, 590), new(914, 676), new(770, 807), new(790, 1135));
        var east = Cut(new(1236, 9), new(1225, 330), new(1320, 481), new(1437, 502), new(1513, 604), new(1778, 632));
        var a = Assert.Single(BorderRegions.Find(map.Width, map.Height, land.Contains, [], west));
        Assert.True(Contains(a, 488, 590));
        var b = Assert.Single(BorderRegions.Find(map.Width, map.Height, land.Contains, [west], east));
        Assert.True(Contains(b, 1522, 420));
        Assert.False(Contains(b, 1100, 652));
        Assert.False(Contains(b, 487, 590));
    }
}
