using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public class RegionLinksTests
{
    const int W = 240, H = 160;
    static bool Island(Pt p) => p.X is >= 10 and < 230 && p.Y is >= 10 and < 150;
    static Item Border(params Pt[] points) => new() { Points = points, Kind = Kind.Border, Smooth = false };
    static Item Vertical(int x) => Border(new(x, 10), new(x, 149));
    static Item Box(int x, int y) => Border(new(x, y), new(x + 46, y), new(x + 46, y + 40),
        new(x, y + 40), new(x, y));
    static Item Region(Pt[] points) => new() { Kind = Kind.Region, Clip = Clip.Land, Points = points, Smooth = false };
    static bool In(Pt[] ring, float x, float y = 70) => WorldAtlas.Inside(new(x, y), ring);
    static Item[] Cut(Item closing, params Item[] network) =>
        BorderRegions.Find(W, H, Island, network, closing, CoastSide.Both).Select(Region).ToArray();

    [Theory]
    [InlineData(30, 184)]
    [InlineData(222, 18)]
    [InlineData(18, 222)]
    public void AProvinceKeepsItsSideWhenAreasInvertEvenWhenAlone(int x, int destination)
    {
        var old = Vertical(x);
        var next = Vertical(destination);
        var prior = Cut(old);
        Assert.Equal(2, prior.Length);
        foreach (var region in prior)
        {
            bool west = In(region.Points, 12);
            foreach (var previous in new Item?[] { old, null })
            {
                var result = RegionLinks.Rebuild(W, H, Island, [], next, [region], previous);
                var newRing = Assert.Single(Assert.IsType<Pt[][]>(result));
                Assert.Equal(west, In(newRing, 12));
                Assert.Equal(!west, In(newRing, 228));
                Assert.Equal(west, In(newRing, destination - 1));
                Assert.Equal(!west, In(newRing, destination + 1));
            }
        }
    }

    [Fact]
    public void OneToOneMatchingKeepsTheOrderOfTheCallerWhenTheBorderWasReversed()
    {
        var old = Vertical(70);
        var next = Border(new(188, 149), new(188, 10));
        var regions = Cut(old).Reverse().ToArray();
        var rings = Assert.IsType<Pt[][]>(RegionLinks.Rebuild(W, H, Island, [], next, regions, old));
        Assert.Equal(2, rings.Length);
        for (int i = 0; i < rings.Length; ++i)
        {
            bool west = In(regions[i].Points, 19);
            Assert.Equal(west, In(rings[i], 165));
            Assert.Equal(!west, In(rings[i], 210));
        }
    }

    [Fact]
    public void TranslatedClosedLoopDoesNotRequireItsPreviousPositionToOverlap()
    {
        var old = Box(18, 20);
        var next = Box(132, 60);
        var region = Assert.Single(Cut(old));
        var result = Assert.Single(Assert.IsType<Pt[][]>(RegionLinks.Rebuild(W, H, Island, [], next, [region], old)));
        Assert.True(In(result, 145, 76));
        Assert.False(In(result, 42, 42));
        Assert.True(In(region.Points, 42, 42));
        Assert.NotSame(result, region.Points);
    }

    [Fact]
    public void MovingTheCommonEndpointOnlyRebuildsTheLoopWhenBothEndsMeet()
    {
        var left = Border(new(32, 35), new(32, 135));
        var bottom = Border(new(32, 135), new(130, 135));
        var old = Border(new(130, 135), new(130, 35), new(32, 35));
        var prior = Cut(old, left, bottom);
        Assert.Single(prior);
        var moved = Border(new(130, 135), new(145, 35), new(55, 25));
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [left, bottom], moved, prior, old));
        var join = Border(new(55, 25), new(32, 135));
        var after = Assert.Single(Assert.IsType<Pt[][]>(RegionLinks.Rebuild(W, H, Island, [join, bottom], moved, prior, old)));
        Assert.True(In(after, 103, 67));
        Assert.True(In(after, 140, 41));
        Assert.False(In(after, 40, 43));
    }

    [Fact]
    public void AnUnmovedClosingStrokeTakesTheDisplacementOfAnotherBorderIntoAccount()
    {
        var closing = Border(new(50, 35), new(139, 35));
        var old = Border(new(50, 35), new(50, 98), new(139, 98), new(139, 35));
        var prior = Cut(closing, old);
        var next = Border(new(50, 35), new(50, 130), new(139, 130), new(139, 35));
        var result = RegionLinks.Rebuild(W, H, Island, [next], closing, prior, closing);
        var ring = Assert.Single(Assert.IsType<Pt[][]>(result));
        Assert.True(In(ring, 80, 112));
        Assert.False(In(prior.Single().Points, 80, 112));
    }

    [Fact]
    public void CrossingTwoIslandsPreservesTheirIdentityAndTheirNorthSouthSides()
    {
        static bool Two(Pt p) => Island(p) && p.X is < 102 or > 144;
        var old = Border(new(10, 27), new(229, 27));
        var next = Border(new(10, 130), new(229, 130));
        var previous = BorderRegions.Find(W, H, Two, [], old, CoastSide.Both).Select(Region).Reverse().ToArray();
        Assert.Equal(4, previous.Length);
        var rings = Assert.IsType<Pt[][]>(RegionLinks.Rebuild(W, H, Two, [], next, previous, old));
        Assert.Equal(4, rings.Length);
        for (int i = 0; i < rings.Length; i++)
            foreach (int x in new[] { 55, 170 })
                foreach (int y in new[] { 18, 142 })
                    Assert.Equal(In(previous[i].Points, x, y), In(rings[i], x, y));
    }

    [Fact]
    public void MissingFacesAndInvalidGeometryFailWithoutPartialUpdates()
    {
        var edge = Vertical(60);
        var previous = Cut(edge);
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [], Box(51, 40), previous, edge));
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [], Border(new(50, 12), new(53, 125)), previous, edge));
        Assert.Null(RegionLinks.Rebuild(W, H, _ => false, [], edge, previous, edge));
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [], edge, [previous[0], previous[0]], edge));
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [], edge, [Region([])]));
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [], edge with { Smooth = true, HandlesIn = [] }, previous));
    }

    [Fact]
    public void TouchRequiresARealSharedArcRatherThanACrossingOrANearbyParallel()
    {
        var points = Box(30, 40).Points;
        bool Has(Item b) => RegionLinks.Touches(b, points, W, H);
        Assert.True(Has(Border(new(30, 63), new(30, 100))));
        Assert.True(Has(Border(new(63, 40), new(44, 40))));
        Assert.False(Has(Border(new(44, 26), new(44, 121))));
        Assert.False(Has(Border(new(12, 22), new(30, 40))));
        Assert.False(Has(Border(new(30, 100), new(30, 80))));
        Assert.False(Has(Border(new(29, 40), new(29, 96))));
        Assert.False(Has(Border(new(60, 50), new(60, 69))));
        Assert.False(Has(Border(new(30, 40), new(30, 80)) with { Kind = Kind.River }));
    }

    [Fact]
    public void CubicContactUsesTheSameManualHandlesAsTheCut()
    {
        var curved = Vertical(65) with
        {
            Smooth = true, HandlesIn = [new(65, 10), new(205, 135)], HandlesOut = [new(215, 48), new(65, 149)]
        };
        var regions = Cut(curved);
        Assert.Equal(2, regions.Length);
        foreach (var r in regions)
        {
            Assert.True(RegionLinks.Touches(curved, r.Points, W, H));
            Assert.False(RegionLinks.Touches(Vertical(65), r.Points, W, H));
        }
    }

    [Fact]
    public void RetracedCutJoiningALakeIsNotALinkedFrontier()
    {
        static bool Lake(Pt p) => Island(p) && !(p.X is >= 54 and < 94 && p.Y is >= 29 and < 60);
        var r = Assert.Single(BorderRegions.Find(W, H, Lake, [], Vertical(126), CoastSide.Both), p => In(p, 30));
        var seam = r.GroupBy(p => p).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        Assert.Equal(2, seam.Length);
        Assert.False(RegionLinks.Touches(Border(seam), r, W, H));
    }

    [Fact]
    public void AFormerRegionThatMatchesBothNewCandidatesEquallyIsNotAssignedByIndex()
    {
        var whole = Region([new(10, 10), new(230, 10), new(230, 150), new(10, 150)]);
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [], Vertical(120), [whole]));
        Assert.Null(RegionLinks.Rebuild(W, H, Island, [], Vertical(120), [whole, whole]));
    }

    [Fact]
    public void CurvedProvinceRemainsWestOfTheNewCubicEvenWhenItsAreaDropsDrastically()
    {
        var prior = Vertical(120) with
        {
            Smooth = true, HandlesOut = [new(240, 26), new(120, 149)], HandlesIn = [new(120, 10), new(240, 131)]
        };
        var next = prior with { HandlesOut = [new(0, 26), new(120, 149)], HandlesIn = [new(120, 10), new(0, 131)] };
        var west = Assert.Single(Cut(prior), region => In(region.Points, 16));
        var ring = Assert.Single(Assert.IsType<Pt[][]>(RegionLinks.Rebuild(W, H, Island, [], next, [west], prior)));
        Assert.True(In(west.Points, 165));
        Assert.False(In(ring, 165));
        Assert.False(In(ring, 65));
        Assert.True(In(ring, 16));
        Assert.True(RegionLinks.Touches(next, ring, W, H));
    }

    [Fact]
    public void ExactComparisonRecognisesTheSameProvinceAfterAnUnchangedRebuild()
    {
        var cut = Border(new(101, 10), new(42, 64), new(112, 92), new(80, 149)) with { Smooth = true };
        var initial = Cut(cut);
        var result = Assert.IsType<Pt[][]>(RegionLinks.Rebuild(W, H, Island, [], cut, initial, cut));
        Assert.Equal(2, result.Length);
        Assert.True(RegionLinks.SameContour(initial[0].Points, result[0]));
        Assert.True(RegionLinks.SameContour(initial[1].Points, result[1]));
    }

    [Fact]
    public void LegacyComparisonsAreCyclicButNeverApproximate()
    {
        var points = Cut(Vertical(59))[0].Points;
        var shifted = points.Skip(2).Concat(points.Take(2)).ToArray();
        Assert.True(RegionLinks.SameContour(points, shifted));
        Assert.True(RegionLinks.SameContour(points, shifted.Reverse().ToArray()));
        shifted[1] += new Pt(.001f, 0);
        Assert.False(RegionLinks.SameContour(points, shifted));
        Assert.False(RegionLinks.SameContour(points, points[..^1]));
        Assert.False(RegionLinks.SameContour([], []));
    }
}
