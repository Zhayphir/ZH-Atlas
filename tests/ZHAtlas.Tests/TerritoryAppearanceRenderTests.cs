using System.Globalization;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class TerritoryAppearanceRenderTests(ITestOutputHelper log)
{
    private const string Red = "#D82431", Blue = "#2045DB";
    private const int Width = 544, Height = 352;
    private static readonly Pt[] Ring = [new(100, 84), new(418, 84), new(418, 250), new(100, 250)];

    private static Item Area(PathStyle style = PathStyle.Province) => new()
    {
        Kind = Kind.Region, Style = style, Smooth = false, Points = Ring,
        Size = 4, Color = Red, FillOpacity = .4f, Outline = false, Shadow = false
    };

    private static Item Edge(PathStyle style = PathStyle.Frontier) => new()
    {
        Kind = Kind.Border, Style = style, Points = [Ring[0], Ring[1], Ring[2]], Smooth = false,
        Size = 4, Color = Blue, Outline = false, Shadow = false
    };

    private static Map Scene(params Item[] items) => new()
    {
        Width = Width, Height = Height, Layers = [new() { Items = [.. items] }]
    };

    private static Map Linked()
    {
        var start = Edge() with { Clip = Clip.Land, Outline = true };
        var end = start with { Id = Guid.NewGuid(), Points = [Ring[2], Ring[3], Ring[0]] };
        var province = Area() with { Clip = Clip.Land, BorderIds = [end.Id, start.Id] };
        var land = new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = 0, Smooth = false,
            Points = [new(40, 40), new(470, 40), new(470, 310), new(40, 310)]
        };
        return new Map
        {
            Width = Width, Height = Height, Coast = 0,
            Layers = [new() { Items = [land] }, new() { Items = [province] }, new() { Items = [start, end] }]
        };
    }

    private static SKBitmap Render(Map map)
    {
        using var renderer = new MapRenderer();
        var image = new SKBitmap(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, map, transparent: true);
        return image;
    }

    private static void Equal(SKBitmap expected, SKBitmap actual, string context)
    {
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        var a = expected.GetPixelSpan();
        var b = actual.GetPixelSpan();
        if (a.SequenceEqual(b)) return;
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i])
                Assert.Fail($"{context} at ({i % expected.RowBytes / 4}, {i / expected.RowBytes}) {a[i]} vs {b[i]}");
    }

    [Theory]
    [InlineData(PathStyle.Classic)]
    [InlineData(PathStyle.Province)]
    [InlineData(PathStyle.March)]
    public void FillTintOpacityAndOutlineAreEditableIndependently(PathStyle style)
    {
        var map = Scene(Area(style));
        var items = map.Layers[0].Items;
        using var initial = Render(map);
        items[0] = items[0] with { Color = Blue };
        using var recolored = Render(map);
        for (int x = 148; x < 360; ++x)
        {
            var r = initial.GetPixel(x, 140);
            var b = recolored.GetPixel(x, 140);
            Assert.True(r.Red > r.Blue + 100 && b.Blue > b.Red + 100);
            Assert.Equal(r.Alpha, b.Alpha);
        }
        items[0] = items[0] with { Opacity = .5f };
        using var faded = Render(map);
        var coverage = Enumerable.Range(148, 212).Select(x => faded.GetPixel(x, 140).Alpha).ToArray();
        Assert.Equal(51, coverage.Min()); // .4 fill x .5 opacity
        if (style == PathStyle.March) Assert.True(coverage.Max() > 51);
        else Assert.Equal(51, coverage.Max());
        items[0] = items[0] with { Opacity = 1, FillOpacity = 1 };
        using var solid = Render(map);
        Assert.Equal(SKColor.Parse(Blue), solid.GetPixel(260, 144));
        items[0] = items[0] with { FillOpacity = 0, Outline = true };
        using var hollow = Render(map);
        Assert.Equal(0, hollow.GetPixel(260, 144).Alpha);
        Assert.Equal(255, hollow.GetPixel(260, 84).Alpha);
        Assert.Equal(0, hollow.GetPixel(260, 78).Alpha);
        items[0] = items[0] with { Size = 18 };
        using var thick = Render(map);
        Assert.Equal(255, thick.GetPixel(260, 78).Alpha);
        Assert.Equal(0, thick.GetPixel(260, 144).Alpha);
        items[0] = items[0] with { Opacity = 0 };
        using var hidden = Render(map);
        Assert.Equal(0, hidden.GetPixel(260, 84).Alpha);
    }

    [Theory]
    [InlineData(PathStyle.Classic, false, false)]
    [InlineData(PathStyle.Frontier, false, false)]
    [InlineData(PathStyle.Frontier, true, false)]
    [InlineData(PathStyle.Frontier, false, true)]
    public void ExistingBorderRecolorsAtWorkingWidthAndRetainsItsPattern(PathStyle style, bool dashed, bool tapered)
    {
        var map = Scene(Edge(style) with { Dashed = dashed, Pressure = tapered ? [.5f, 1, .76f] : null });
        var items = map.Layers[0].Items;
        using var blue = Render(map);
        items[0] = items[0] with { Color = Red };
        using var red = Render(map);
        int seen = 0, dyed = 0;
        for (int x = 120; x < 400; ++x)
        for (int y = 78; y < 90; ++y)
        {
            var r = red.GetPixel(x, y);
            var b = blue.GetPixel(x, y);
            Assert.Equal(b.Alpha, r.Alpha);
            if (b.Alpha < 180) continue;
            seen++;
            if (b.Blue > b.Red + 40 && r.Red > r.Blue + 40) dyed++;
        }
        log.WriteLine("{0} dashed={1} taper={2}, 4 px, visible hue change {3}/{4}", style, dashed, tapered, dyed, seen);
        Assert.True(seen > 300 && dyed > seen / 3);
        items[0] = items[0] with { Size = 16, Opacity = .4f };
        using var widened = Render(map);
        int opaque = 0;
        for (int x = 120; x < 400; ++x)
        for (int y = 70; y < 98; ++y)
        {
            var alpha = widened.GetPixel(x, y).Alpha;
            Assert.InRange(alpha, 0, 102);
            if (alpha == 102) opaque++;
        }
        Assert.True(opaque > seen * 2);
        items[0] = items[0] with { Opacity = 0 };
        using var hidden = Render(map);
        Assert.True(hidden.GetPixelSpan().IndexOfAnyExcept((byte)0) < 0);
    }

    [Fact]
    public void LinkedProvinceAndBorderRevisionsInvalidateBothOldAndNewBounds()
    {
        var map = Linked();
        var regions = map.Layers[1].Items;
        var edges = map.Layers[2].Items;
        var original = (Area: regions[0], Edge: edges[0]);
        using var renderer = new MapRenderer();
        using var frame = new SKBitmap(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var grid = new DetailGrid(3);
        var viewport = SKRectI.Create(420, 150, 310, 270);
        renderer.DrawIncremental(frame, map, transparent: true);
        using var initial = frame.Copy();
        var mask = renderer.CaptureLand();
        renderer.DrawDetails(grid, viewport);
        Assert.True(renderer.DetailsCached(grid, viewport));
        void Edit(string context)
        {
            var dirty = renderer.DrawIncremental(frame, map, transparent: true);
            Assert.InRange(dirty.Width, 1, Width - 1);
            Assert.Same(mask, renderer.CaptureLand());
            using var fresh = Render(map);
            Equal(fresh, frame, context);
            Assert.True(renderer.DrawIncremental(frame, map.Copy(), transparent: true).IsEmpty);
        }

        regions[0] = regions[0] with { Color = "#419B48", FillOpacity = .83f, Opacity = .92f };
        Edit("Edited region");
        Assert.False(renderer.DetailsCached(grid, viewport));
        Assert.Equal(initial.GetPixel(218, 84), frame.GetPixel(218, 84));
        Assert.NotEqual(initial.GetPixel(218, 149), frame.GetPixel(218, 149));
        var interior = frame.GetPixel(218, 149);
        edges[0] = edges[0] with { Color = "#8F2380", Size = 25, Opacity = .55f };
        Edit("Wide boundary");
        Assert.NotEqual(initial.GetPixel(218, 75), frame.GetPixel(218, 75));
        Assert.Equal(interior, frame.GetPixel(218, 149));
        Assert.Equal(initial.GetPixel(218, 250), frame.GetPixel(218, 250));
        edges[0] = edges[0] with { Size = 2 };
        Edit("Thin boundary");
        Assert.Equal(initial.GetPixel(218, 75), frame.GetPixel(218, 75));
        edges[0] = edges[0] with { Opacity = 0 };
        Edit("Vanishing boundary");
        regions[0] = original.Area;
        edges[0] = original.Edge;
        Edit("Undo");
        Equal(initial, frame, "Restored frame");
    }

    [Fact]
    public void EditedLinkedAppearanceSurvivesPngAndHybridSvgWhilePlayerHidesProtectedFill()
    {
        var map = Linked();
        var regions = map.Layers[1].Items;
        var edges = map.Layers[2].Items;
        var options = new Options(Width, Height, Transparent: true);
        var directory = Directory.CreateTempSubdirectory("Atlas-Territory-");
        try
        {
            SKBitmap Image(string name, bool player = false)
            {
                string file = Path.Combine(directory.FullName, name);
                Exporter.Save(file, map, options with { Player = player });
                if (name.EndsWith(".png", StringComparison.Ordinal)) return SKBitmap.Decode(file);
                var image = Assert.Single(XDocument.Load(file).Descendants(), x => x.Name.LocalName == "image");
                var uri = image.Attributes().Single(x => x.Name.LocalName == "href").Value;
                return SKBitmap.Decode(Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]));
            }

            using var before = Image("before.png");
            regions[0] = regions[0] with { Color = Blue, FillOpacity = 1, Opacity = 1 };
            edges[0] = edges[0] with { Color = Red, Size = 18, Opacity = .72f };
            using var png = Image("edited.png");
            using var svg = Image("edited.svg");
            Equal(png, svg, "Edited export");
            Assert.Equal(SKColor.Parse(Blue), png.GetPixel(235, 156));
            Assert.NotEqual(before.GetPixel(235, 156), png.GetPixel(235, 156));
            Assert.NotEqual(before.GetPixel(235, 78), png.GetPixel(235, 78));
            edges[0] = edges[0] with { Secret = true };
            using var restricted = Image("player.svg", true);
            regions.Clear();
            edges.RemoveAt(0);
            using var publicOnly = Image("public.png");
            Equal(publicOnly, restricted, "Protected boundary and dependent region");
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public void ClassicSvgExportsEditedVectorStrokeAttributes()
    {
        var map = Scene(Edge(PathStyle.Classic));
        var item = map.Layers[0].Items[0];
        map.Layers[0].Items[0] = item with { Size = 11.5f, Color = Red, Opacity = .34f };
        var directory = Directory.CreateTempSubdirectory("Atlas-ClassicEdges-");
        try
        {
            string file = Path.Combine(directory.FullName, "border.svg");
            Exporter.Save(file, map, new Options(Width, Height, Transparent: true));
            var path = Assert.Single(XDocument.Load(file).Descendants(), x => x.Name.LocalName == "path");
            Assert.Equal(Red, path.Attribute("stroke")!.Value, ignoreCase: true);
            Assert.Equal(11.5f, float.Parse(path.Attribute("stroke-width")!.Value, CultureInfo.InvariantCulture));
            Assert.Equal(.34f, float.Parse(path.Attribute("stroke-opacity")!.Value, CultureInfo.InvariantCulture));
        }
        finally { directory.Delete(true); }
    }
}
