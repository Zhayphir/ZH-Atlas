using System.Text.Json;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class TypographyTests : IDisposable
{
    static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("AtlasTypography-");
    public void Dispose() => directory.Delete(true);

    static Item Label(string text = "Vallée") => new()
    {
        Text = text,
        Kind = Kind.Text,
        Size = 26,
        Points = [new(160, 100)],
        Font = "Georgia",
        Shadow = false,
        Outline = false,
        Color = "#372B24"
    };

    static Map Chart(params Item[] items) => new()
    {
        Width = 320,
        Height = 200,
        Layers = [new() { Name = "Noms", Items = [.. items] }]
    };

    XDocument WriteSvg(Map map, bool player = false)
    {
        var path = Path.Combine(directory.FullName, "test.svg");
        Exporter.Save(path, map, new(map.Width, map.Height, Player: player));
        return XDocument.Load(path);
    }

    static SKColor[] Pixels(Item item)
    {
        using var bmp = new SKBitmap(320, 200);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        LabelTypesetter.Draw(canvas, item);
        return bmp.Pixels;
    }

    [Fact]
    public void PreTypographyLabelKeepsExactCenteredMultilinePixels()
    {
        var item = JsonSerializer.Deserialize<Item>("""
            {"Kind":5,"Text":"Les Îles\r\ndes Brumes","Size":26,"Angle":15,"Font":"Georgia",
             "Points":[{"X":160,"Y":100}],"Shadow":false,"Outline":false}
            """)!;
        Assert.Equal(Kind.Text, item.Kind);
        Assert.Equal(1, item.TextAlign);
        Assert.Equal(1, item.LineHeight);
        Assert.Equal(0, item.Tracking);
        Assert.Equal(0, item.Glow);
        Assert.Equal(0, item.Arc);
        using var bmp = new SKBitmap(320, 200);
        using var canvas = new SKCanvas(bmp);
        using var face = SKTypeface.FromFamilyName("Georgia");
        using var font = new SKFont(face, item.Size)
        {
            Edging = SKFontEdging.Antialias,
            Subpixel = true,
            Hinting = SKFontHinting.None
        };
        using var ink = new SKPaint { IsAntialias = true, Color = new SKColor(55, 43, 36) };
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(160, 100);
        canvas.RotateDegrees(15);
        var y = -(font.Metrics.Ascent + font.Metrics.Descent + font.Spacing) / 2;
        canvas.DrawText("Les Îles", 0, y, SKTextAlign.Center, font, ink);
        canvas.DrawText("des Brumes", 0, y + font.Spacing, SKTextAlign.Center, font, ink);
        Assert.True(bmp.Pixels.AsSpan().SequenceEqual(Pixels(item)));
    }

    [Fact]
    public void AlignTrackingAndLeadingUseMapCoordinates()
    {
        var label = Label("ABCD");
        var (l, r) = LabelTypesetter.Bounds(label);
        Assert.Equal(320, l.X + r.X, 2);
        Assert.Equal(160, LabelTypesetter.Bounds(label with { TextAlign = 0 }).min.X, 2);
        Assert.Equal(160, LabelTypesetter.Bounds(label with { TextAlign = 2 }).max.X, 2);
        var (a, b) = LabelTypesetter.Bounds(label with { Tracking = .25f });
        Assert.Equal(3 * .25f * label.Size, (b.X - a.X) - (r.X - l.X), 2);
        var rows = label with { Text = "A\nB" };
        var normal = LabelTypesetter.Bounds(rows);
        var loose = LabelTypesetter.Bounds(rows with { LineHeight = 2 });
        Assert.True(loose.min.Y < normal.min.Y && loose.max.Y > normal.max.Y);
        Assert.True(LabelTypesetter.Hit(label with { TextAlign = 0, Angle = 90 }, new(160, 130), 0));
        Assert.False(LabelTypesetter.Hit(label with { TextAlign = 0, Angle = 90 }, new(160, 70), 0));
    }

    [Fact]
    public void ArcSignFlipsBendAndGlowExpandsCoverage()
    {
        var label = Label("MMMMMMMM") with { Arc = 110 };
        double Centre(Item item)
        {
            double s = 0, count = 0;
            var pixels = Pixels(item);
            for (int p = 0; p < pixels.Length; p++)
            {
                s += pixels[p].Alpha * (p / 320);
                count += pixels[p].Alpha;
            }
            return s / count;
        }
        Assert.True(Centre(label) > Centre(label with { Arc = -110 }) + 10);
        int Coverage(Item item) => Pixels(item).Count(p => p.Alpha > 0);
        Assert.True(Coverage(label with { Glow = 1 }) > Coverage(label));
        Assert.Equal(0, Coverage(label with { Glow = 1, Opacity = 0 }));
    }

    static Item Cubic(string value) => Label(value) with
    {
        Points = [new(40, 160), new(280, 160)],
        HandlesOut = [new(40, 40), new(280, 160)],
        HandlesIn = [new(40, 160), new(280, 40)]
    };

    [Fact]
    public void BezierLabelAndHitTestFollowExplicitHandles()
    {
        var point = new Pt(160, 70);
        var label = Cubic("X");
        Assert.True(LabelTypesetter.Hit(label, point, 0));
        Assert.False(LabelTypesetter.Hit(label, new(160, 160), 0));
        Assert.False(LabelTypesetter.Hit(label with { Smooth = false }, point, 0));
        var pixels = Pixels(label);
        Assert.Contains(pixels.Take(320 * 100), p => p.Alpha > 0);
        Assert.DoesNotContain(pixels.Skip(320 * 130), p => p.Alpha > 0);
        Assert.Contains(Pixels(label with { Points = [point, point], HandlesIn = null, HandlesOut = null }), p => p.Alpha > 0);
    }

    [Fact]
    public void PathUsesStartMiddleEndAndOnlyScalesDownWhenNecessary()
    {
        var item = Label("X") with { Points = [new(100, 10), new(100, 190)] };
        Assert.True(LabelTypesetter.Bounds(item with { TextAlign = 0 }).max.Y < 60);
        Assert.True(LabelTypesetter.Hit(item, new(100, 100), 0));
        Assert.True(LabelTypesetter.Bounds(item with { TextAlign = 2 }).min.Y > 140);
        var (min, max) = LabelTypesetter.Bounds(item with { Text = new string('A', 50) });
        Assert.Equal(10, min.Y, 2);
        Assert.Equal(190, max.Y, 2);
        Assert.InRange(max.X - min.X, 1, 10);
    }

    [Fact]
    public void ProjectPreservesCurvesTrackingGlowAndCustomFontName()
    {
        var file = Path.Combine(directory.FullName, "text.zhatlas");
        var label = Cubic("Citadelle\nOrientale") with
        {
            Tracking = .12f,
            LineHeight = 1.6f,
            Glow = .4f,
            Font = "Cambria",
            Bold = true,
            Italic = true,
            TextAlign = 2
        };
        var arc = Label("Vignes") with { Arc = -85 };
        var map = Chart(label, arc);
        var png = Exporter.Preview(map, 320);
        AtlasFile.Save(file, map, png);
        var result = AtlasFile.Load(file);
        Assert.Equal(JsonSerializer.Serialize(label), JsonSerializer.Serialize(result.Layers[0].Items[0]));
        Assert.Equal(-85, result.Layers[0].Items[1].Arc);
        Assert.Equal(png, Exporter.Preview(result, 320));
    }

    [Fact]
    public void RejectMalformedTypographyBeforeRendering()
    {
        var item = Cubic("Fleuve");
        foreach (var invalid in new[]
        {
            item with { Tracking = float.NaN }, item with { LineHeight = 0 }, item with { TextAlign = 3 },
            item with { Arc = -331 }, item with { Glow = float.PositiveInfinity }, item with { HandlesIn = [new(0, 0)] }
        })
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(Chart(invalid)));
    }

    [Fact]
    public void SvgUsesRealBezierGeometryAndKeepsGraphemesTogether()
    {
        var line = Cubic("") with { Kind = Kind.Line, Size = 3 };
        var item = Cubic("e\u0301🌙&") with { Tracking = .2f, Bold = true, Italic = true, Outline = true };
        var doc = WriteSvg(Chart(line, item));
        using var path = LabelTypesetter.Path(line);
        Assert.Equal(path.ToSvgPathData(), Assert.Single(doc.Descendants(Svg + "path")).Attribute("d")!.Value);
        var glyphs = doc.Descendants(Svg + "text").ToList();
        Assert.Equal(new[] { "e\u0301", "🌙", "&" }, glyphs.Select(t => t.Value));
        Assert.All(glyphs, t => Assert.NotNull(t.Attribute("stroke")));
        Assert.All(glyphs, t => Assert.Equal("spacingAndGlyphs", t.Attribute("lengthAdjust")?.Value));
        Assert.Equal(3, glyphs.Select(t => t.Parent!.Attribute("transform")!.Value).Distinct().Count());
        Assert.Contains(doc.Descendants(Svg + "g"), g => g.Attribute("font-weight")?.Value == "bold" &&
            g.Attribute("font-style")?.Value == "italic");
    }

    [Fact]
    public void SvgGlowIsLocalAndPlayerContainsNoVectorSource()
    {
        var map = Chart(Label("Écume") with { Arc = 62, Glow = .7f, Shadow = true, Outline = true });
        var doc = WriteSvg(map);
        var effect = Assert.Single(doc.Descendants(Svg + "filter"));
        Assert.Single(effect.Descendants(Svg + "feGaussianBlur"));
        Assert.Equal(5, doc.Descendants(Svg + "text").Count(t => t.Attribute("filter")?.Value == $"url(#{effect.Attribute("id")!.Value})"));
        map.Layers[0].Items.Add(Cubic("SECRET_LABEL") with { Secret = true });
        var player = WriteSvg(map, true);
        Assert.Equal(Svg + "image", Assert.Single(player.Root!.Elements()).Name);
        Assert.DoesNotContain("SECRET_LABEL", player.ToString());
    }

    [Theory]
    [InlineData(Clip.None, Kind.MaskHide)]
    [InlineData(Clip.None, Kind.MaskReveal)]
    [InlineData(Clip.Land, null)]
    [InlineData(Clip.Water, null)]
    public void SvgFlattensMaskedLayersWhileRetainingEditableLabelsAbove(Clip clip, Kind? stroke)
    {
        var map = Chart(Label("MASKED"));
        map.Layers[0].Clip = clip;
        if (stroke.HasValue) map.Layers[0].Items.Add(new() { Kind = stroke.Value, Size = 250, Points = [new(160, 100)] });
        map.Layers.Add(new() { Name = "Dessus", Items = [Label("VISIBLE")] });
        var doc = WriteSvg(map);
        Assert.Equal("VISIBLE", Assert.Single(doc.Descendants(Svg + "text")).Value);
        Assert.DoesNotContain("MASKED", doc.ToString());
    }

    [Fact]
    public void SvgFlattensLayerColorAdjustments()
    {
        var map = Chart(Label("Filtered"));
        map.Layers[0].Sepia = .5f;
        var doc = WriteSvg(map);
        Assert.Empty(doc.Descendants(Svg + "text"));
        Assert.Single(doc.Descendants(Svg + "image"));
    }
}
