using System.Diagnostics;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class PathMaterialTests(ITestOutputHelper output)
{
    private static readonly (PathStyle Style, string Ink)[] Swatches = [
        (PathStyle.Dirt, "#C28C52"), (PathStyle.Cobbles, "#AB9F89"), (PathStyle.Trail, "#AF723F"),
        (PathStyle.Railway, "#776457"), (PathStyle.Frontier, "#962F37"), (PathStyle.River, "#358EB4"),
        (PathStyle.Rapids, "#358EB4"), (PathStyle.Canal, "#449F9D")];

    private static Item Stroke(PathStyle style, string color) => new()
    {
        Kind = style switch
        {
            PathStyle.Frontier => Kind.Border,
            PathStyle.River or PathStyle.Rapids or PathStyle.Canal => Kind.River,
            _ => Kind.Road
        },
        Style = style, Color = color, Size = 64,
        Points = [new(0, 48), new(1152, 48)], Shadow = false, Outline = false
    };

    private static SKBitmap Render(Item item, int width = 1152, int height = 96)
    {
        var result = new SKBitmap(width, height);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        if (item.Kind == Kind.Region) PathArt.Territory(canvas, item, null);
        else PathArt.Draw(canvas, item);
        return result;
    }

    [Theory]
    [InlineData(.5f)]
    [InlineData(1f)]
    [InlineData(2f)]
    public void AllEightRastersScaleTheirLongitudinalRepeatWithoutChangingCoverage(float scale)
    {
        int period = (int)(8 * 64 * scale);
        foreach (var (style, color) in Swatches)
        {
            var stroke = Stroke(style, color) with { Opacity = .4f };
            using var picture = Render(stroke with { TextureScale = scale });
            if (scale != 1)
            {
                using var original = Render(stroke);
                Assert.False(original.GetPixelSpan().SequenceEqual(picture.GetPixelSpan()));
            }
            var tones = new HashSet<SKColor>();
            int worst = 0, coverage = 0;
            for (int y = 17; y < 79; ++y)
                for (int x = 0; x < 128; ++x)
                {
                    var a = picture.GetPixel(x, y);
                    if (a.Alpha == 102) coverage++;
                    tones.Add(a);
                    int p = y * picture.RowBytes + x * 4;
                    for (int k = p; k < p + 4; k++)
                        worst = Math.Max(worst, Math.Abs(picture.GetPixelSpan()[k] - picture.GetPixelSpan()[k + period * 4]));
                }
            Assert.True(worst <= 2 && coverage == 128 * 62 && tones.Count > 100,
                $"{style}: max delta {worst}, covered {coverage}, distinct tones {tones.Count}");
            Assert.Equal(0, picture.GetPixel(78, 15).Alpha);
            Assert.Equal(0, picture.GetPixel(78, 80).Alpha);
        }
    }

    [Theory]
    [InlineData(.5f, 28, 6)]
    [InlineData(1f, 56, 12)]
    [InlineData(2f, 112, 24)]
    public void TiledPaperAndEngravedStripesScaleWithoutChangingThePoliticalFillAlpha(float scale, int period, int step)
    {
        var province = new Item
        {
            Kind = Kind.Region, Style = PathStyle.Province, Color = "#29587B",
            Size = 4, FillOpacity = .4f, Outline = false, Smooth = false, TextureScale = scale,
            Points = [new(0, 0), new(192, 0), new(192, 96), new(0, 96)]
        };
        using var image = Render(province, 192, 96);
        var tones = new HashSet<SKColor>();
        for (int y = 10; y < 66; ++y)
            for (int x = 10; x < 66; ++x)
            {
                var p = image.GetPixel(x, y);
                Assert.Equal(102, p.Alpha);
                Assert.Equal(p, image.GetPixel(x + period, y));
                tones.Add(p);
            }
        Assert.True(tones.Count > 30);
        using var march = Render(province with { Style = PathStyle.March }, 192, 96);
        int stripes = Enumerable.Range(1, 168).Count(x => march.GetPixel(x, 42).Alpha > 115 &&
            march.GetPixel(x - 1, 42).Alpha <= 115);
        Assert.Equal(168 / step, stripes);
    }

    [Fact]
    public void RenderDetailedPlateAndMeasureRepaintingWithWarmTextures()
    {
        using var sheet = new SKBitmap(1440, 1380);
        using var canvas = new SKCanvas(sheet);
        var samples = Swatches.Select((entry, i) =>
        {
            int y = 75 + i * 148;
            return Stroke(entry.Style, entry.Ink) with
            {
                Points = [new(63, y + 12), new(410, y - 16), new(880, y + 15), new(1375, y - 13)],
                Pressure = entry.Style == PathStyle.River ? [.15f, .5f, .8f, 1] : null,
                Size = 92, Shadow = true, Outline = true
            };
        }).ToArray();
        void Draw()
        {
            canvas.Clear(new SKColor(227, 209, 170));
            foreach (var sample in samples) PathArt.Draw(canvas, sample);
            for (int n = 0; n < 2; n++)
            {
                int x = 720 * n;
                PathArt.Territory(canvas, new Item
                {
                    Kind = Kind.Region, Size = 8, Style = n == 0 ? PathStyle.Province : PathStyle.March,
                    Color = n == 0 ? "#315B80" : "#962F37", Smooth = false, FillOpacity = .4f,
                    Points = [new(x + 40, 1212), new(x + 357, 1254), new(x + 682, 1210),
                        new(x + 641, 1345), new(x + 74, 1350)]
                }, null);
            }
        }

        Draw();
        var before = sheet.GetPixelSpan().ToArray();
        int index = 0;
        foreach (var item in samples)
        {
            Assert.NotEqual(new SKColor(227, 209, 170), sheet.GetPixel(410, 59 + index * 148));
            index++;
        }
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 10; ++i) Draw();
        timer.Stop();
        Assert.True(sheet.GetPixelSpan().SequenceEqual(before));
        output.WriteLine($"1440 × 1380, eight 92-px curves and two regions, warm CPU mean {timer.Elapsed.TotalMilliseconds / 10:F2} ms.");
        using var small = new SKBitmap(480, 460);
        using var reduced = new SKCanvas(small);
        reduced.Scale(1f / 3);
        timer.Restart();
        for (int i = 0; i < 20; ++i)
        {
            reduced.Clear(new SKColor(227, 209, 170));
            foreach (var sample in samples) PathArt.Draw(reduced, sample);
        }
        timer.Stop();
        output.WriteLine($"480 × 460, eight 31-px curves, warm CPU mean {timer.Elapsed.TotalMilliseconds / 20:F2} ms.");
        if (Environment.GetEnvironmentVariable("ZHATLAS_PATH_PLATE") == "1")
        {
            using var png = sheet.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "PathMaterials.png"), png.ToArray());
            using var miniature = small.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "PathMaterials-small.png"), miniature.ToArray());
        }
    }
}
