using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public class RegionSplitTests
{
    const int W = 240, H = 160;
    static Item Area(params Pt[] points) => new() { Kind = Kind.Region, Clip = Clip.Land, Smooth = false, Points = points };
    static Item Rect() => Area(new(20, 20), new(200, 20), new(200, 140), new(20, 140));
    static Item Line(params Pt[] points) => new() { Kind = Kind.Border, Clip = Clip.Land, Smooth = false, Points = points };
    static Item Divide(float x) => Line(new(x, 20), new(x, 140));
    static bool Dry(Pt _) => true;
    static bool Lake(Pt p) => !(p.X is >= 120 and < 155 && p.Y is >= 55 and < 105);
    static Pt[][] Cut(Item region, Item divider, Func<Pt, bool>? land = null) =>
        Assert.IsType<Pt[][]>(RegionSplit.Compute(W, H, land ?? Dry, region, divider));

    static void CoversEveryCell(Item source, Pt[][] parts, Func<Pt, bool>? land = null)
    {
        Assert.Equal(2, parts.Length);
        static SKRegion Fill(Pt[] p)
        {
            using var builder = new SKPathBuilder();
            builder.MoveTo(p[0].X, p[0].Y);
            foreach (var point in p.Skip(1)) builder.LineTo(point.X, point.Y);
            builder.Close();
            using var path = builder.Detach();
            return new SKRegion(path);
        }
        using var initial = Fill(source.Points);
        using var first = Fill(parts[0]);
        using var second = Fill(parts[1]);
        Assert.False(first.Intersects(second));
        first.Op(second, SKRegionOperation.Union);
        for (int y = 0; y < H; ++y)
            for (int x = 0; x < W; ++x)
                Assert.Equal(initial.Contains(x, y) && (land == null || land(new(x + .5f, y + .5f))), first.Contains(x, y));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-2, 2)]
    [InlineData(2, -2)]
    [InlineData(-1, -1)]
    public void TwoComplementaryTerritoriesWithTheLargerFirstAndTwoCellSnapTolerance(int dy1, int dy2)
    {
        var region = Rect();
        var cut = Line(new(78, 20 + dy1), new(78, 140 + dy2));
        var parts = Cut(region, cut);
        CoversEveryCell(region, parts);
        Assert.True(WorldAtlas.Inside(new(170, 55), parts[0]));
        Assert.True(WorldAtlas.Inside(new(42, 55), parts[1]));
        Assert.All(parts, p => Assert.Equal(4, p.Length));
    }

    [Fact]
    public void JaggedExteriorAndAWetEnclaveKeepExactlyTheSameCoverage()
    {
        var region = Area(new(20, 20), new(111, 20), new(218, 83), new(185, 108),
            new(214, 124), new(169, 140), new(20, 140), new(37, 96), new(19, 65));
        static bool Terrain(Pt p) => Lake(p) && !(p.X > 174 && p.Y > 90 && p.Y < 100);
        var parts = Cut(region, Line(new(72, 20), new(93, 58), new(47, 93), new(63, 140)), Terrain);
        CoversEveryCell(region, parts, Terrain);
        Assert.All(parts, p => Assert.False(WorldAtlas.Inside(new(135, 72), p)));
    }

    [Fact]
    public void SnappingUsesRealEdgesIncludingLakesButIgnoresTheirRetracedSeams()
    {
        var closed = Line([.. Rect().Points, new(20, 20)]);
        var region = Area(Assert.Single(BorderRegions.Find(W, H, Lake, [], closed)));
        var seam = region.Points.GroupBy(p => p).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        Assert.Equal(2, seam.Length);
        Pt middle = new(seam[0].X, (seam[0].Y + seam[1].Y) * .5f);
        Assert.True(RegionSplit.Contains(region, middle));
        Assert.False(RegionSplit.Contains(region, new(129, 91)));
        Assert.True(RegionSplit.Contains(region, new(155, 80)));
        Assert.Null(RegionSplit.Snap(region, middle, 3));
        Assert.Equal(new Pt(120, 72), RegionSplit.Snap(region, new(122, 72), 2));
        Assert.Equal(new Pt(46, 20), RegionSplit.Snap(region, new(46, 17), 3));
        Assert.Null(RegionSplit.Snap(region, new(46, 17), 2));
        var parts = Cut(region, Line(new(20, 123), new(200, 123)));
        CoversEveryCell(region, parts);
        Assert.Null(RegionSplit.Compute(W, H, Dry, region, Line(new(20, 75), new(200, 75))));
    }

    [Fact]
    public void MultipleLandMassesAndTinyFragmentsCannotDisappearFromTheOriginalRegion()
    {
        static bool Disconnected(Pt p) => p.X < 156 || p.X >= 183;
        Assert.Null(RegionSplit.Compute(W, H, Disconnected, Rect(), Divide(80)));
        Assert.Null(RegionSplit.Compute(W, H, Disconnected, Rect(), Line(new(20, 95), new(200, 95))));
        static bool Speck(Pt p) => p.X < 194 || p.X > 198 && p.Y < 22;
        Assert.Null(RegionSplit.Compute(W, H, Speck, Rect(), Divide(80)));
        Assert.Null(RegionSplit.Compute(W, H, Dry, Rect(), Line(new(20, 22), new(22, 20))));
        Assert.Null(RegionSplit.Compute(W, H, _ => false, Rect(), Divide(90)));
    }

    [Fact]
    public void RejectsOpenEndedClosedRetracedOverhangingAndSelfCrossingDividers()
    {
        Item[] bad =
        [
            Line(new(50, 24), new(50, 140)), Line(new(50, 20), new(50, 137)),
            Line(new(55, 20), new(70, 88), new(79, 20), new(55, 20)),
            Line(new(55, 44), new(70, 88), new(79, 41), new(55, 44)),
            Line(new(48, 20), new(48, 81), new(109, 81), new(48, 81), new(48, 140)),
            Line(new(49, 20), new(49, 79), new(49, 40), new(49, 140)),
            Line(new(20, 25), new(20, 68), new(200, 98)),
            Line(new(55, 20), new(125, 108), new(49, 91), new(131, 20)),
            Line(new(40, 20), new(31, 64), new(17, 90), new(29, 125), new(48, 140)),
            Divide(80) with { Kind = Kind.Road }, Divide(80) with { Smooth = true, HandlesIn = [] }
        ];
        Assert.All(bad, divider => Assert.Null(RegionSplit.Compute(W, H, Dry, Rect(), divider)));
        Assert.Null(RegionSplit.Compute(W, H, Lake, Rect(), Line(new(20, 80), new(200, 80))));
    }

    [Fact]
    public void ManualCubicUsesItsRealHandlesAndCannotLeaveTheAreaBetweenKnots()
    {
        var cut = Divide(55) with
        {
            Smooth = true, HandlesIn = [new(55, 20), new(126, 124)], HandlesOut = [new(122, 53), new(55, 140)]
        };
        var region = Rect();
        var parts = Cut(region, cut);
        CoversEveryCell(region, parts);
        var west = Assert.Single(parts, p => WorldAtlas.Inside(new(35, 45), p));
        Assert.True(WorldAtlas.Inside(new(84, 86), west));
        Assert.False(WorldAtlas.Inside(new(84, 27), west));
        var outside = cut with { HandlesOut = [new(-171, 30), new(55, 140)] };
        Assert.Null(RegionSplit.Compute(W, H, Dry, region, outside));
    }

    [Fact]
    public void MovingACutRetainsPriorSideOrderEvenIfOneTerritoryHasBeenDetached()
    {
        var parent = Rect();
        var before = Divide(41);
        var after = Divide(181);
        var initial = Cut(parent, before).Select(p => Area(p)).ToArray();
        var both = Assert.IsType<Pt[][]>(RegionSplit.Compute(W, H, Dry, parent, after, initial, before));
        CoversEveryCell(parent, both);
        Assert.True(WorldAtlas.Inside(new(195, 70), both[0]));
        Assert.False(WorldAtlas.Inside(new(85, 70), both[0]));
        for (int i = 0; i < 2; ++i)
        {
            var only = Assert.Single(Assert.IsType<Pt[][]>(RegionSplit.Compute(W, H, Dry, parent, after, [initial[i]], before)));
            Assert.Equal(both[i], only);
        }
        Assert.Null(RegionSplit.Compute(W, H, Dry, parent, after, [initial[0], initial[0]], before));
        Assert.Null(RegionSplit.Compute(W, H, Dry, parent, after, [.. initial, initial[1]], before));
    }

    [Fact]
    public void LargeDocumentSamplesOnlyCoveredCellsAndKeepsCoordinatesInMapSpace()
    {
        const int size = 16384;
        var region = Area(new(1024, 512), new(14000, 512), new(15000, 13500), new(780, 13500));
        var line = Line(new(5200, 512), new(7523, 5700), new(6280, 13500));
        int calls = 0;
        var parts = Assert.IsType<Pt[][]>(RegionSplit.Compute(size, size, _ => { calls++; return true; }, region, line));
        Assert.InRange(calls, 1, 2_097_152);
        Assert.Equal(2, parts.Length);
        Assert.True(WorldAtlas.Inside(new(11000, 7100), parts[0]));
        Assert.True(WorldAtlas.Inside(new(1400, 5600), parts[1]));
        Assert.All(parts, p => Assert.False(WorldAtlas.Inside(new(9500, 14700), p)));
    }

    [Fact]
    public void ProjectionOnLongObliqueEdgesIsStillAValidHitAtSixteenK()
    {
        var area = Area(new(1025, 1024), new(15361, 13990), new(1800, 14800));
        for (int i = 1; i < 50; ++i)
        {
            var point = new Pt(1025 + i * 286.72f, 1024 + i * 259.32f - 2);
            var snapped = RegionSplit.Snap(area, point, 3);
            Assert.NotNull(snapped);
            Assert.True(RegionSplit.Contains(area, snapped.Value));
            Assert.False(RegionSplit.Contains(area, point));
        }
    }

    [Fact]
    public void MonotoneObliqueCutsDoNotDependOnTheDirectionOfTraversal()
    {
        var r = Rect();
        var random = new Random(741);
        for (int i = 0; i < 32; ++i)
        {
            var points = new Pt[] { new(random.Next(60, 170), 20), new(random.Next(60, 170), 62),
                new(random.Next(60, 170), 111), new(random.Next(60, 170), 140) };
            foreach (bool smooth in new[] { false, true })
            {
                var next = Line(points) with { Smooth = smooth };
                var a = RegionSplit.Compute(W, H, Dry, r, next);
                var b = RegionSplit.Compute(W, H, Dry, r, next with { Points = points.Reverse().ToArray() });
                Assert.True(a?.Length == 2 && b?.Length == 2, $"Cut {i}, smooth={smooth}, xs={string.Join(',', points.Select(p => p.X))}");
                Assert.Contains(a, p => WorldAtlas.Inside(new(36, 82), p));
                Assert.Contains(b, p => WorldAtlas.Inside(new(36, 82), p));
            }
        }
    }

    [Fact]
    public void InvalidOrUnsupportedInputsFailWithoutEditingTheSource()
    {
        var r = Rect();
        var points = r.Points.ToArray();
        var line = Divide(51);
        Assert.Null(RegionSplit.Compute(W, H, Dry, r with { Smooth = true }, line));
        Assert.Null(RegionSplit.Compute(W, H, Dry, r with { Clip = Clip.None }, line));
        Assert.Null(RegionSplit.Compute(W, H, Dry, r with { Kind = Kind.Line }, line));
        Assert.Null(RegionSplit.Compute(W, H, Dry, Area(new(2, 2), new(3, 3), new(4, 4)), line));
        Assert.Null(RegionSplit.Compute(0, H, Dry, r, line));
        Assert.Null(RegionSplit.Snap(r, new(float.NaN, 22), 2));
        Assert.False(RegionSplit.Contains(r, new(90, float.PositiveInfinity)));
        Assert.Equal(points, r.Points);
    }
}
