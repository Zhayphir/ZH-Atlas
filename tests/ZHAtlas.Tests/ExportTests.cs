using System.Diagnostics;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Generation;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class ExportTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("AtlasExport").FullName;
    string Target(string name) => Path.Combine(dir, name);
    public void Dispose() => Directory.Delete(dir, true);

    [Theory]
    [InlineData(".png")]
    [InlineData(".jpg")]
    [InlineData(".webp")]
    [InlineData(".pdf")]
    public void Formats(string ext)
    {
        Map map = new() { Width = 512, Height = 320 };
        map.Layers[0].Items.Add(new Item { Kind = Kind.Text, Points = [new(120, 90)], Text = "ZH Atlas", Size = 26 });
        var file = Target("test" + ext);
        Exporter.Save(file, map, new(800, 500));
        if (ext == ".pdf") { Assert.True(File.ReadAllBytes(file).AsSpan().StartsWith("%PDF"u8)); return; }
        using var image = SKBitmap.Decode(file);
        Assert.Equal((800, 500), (image.Width, image.Height));
    }
    [Fact]
    public void CancelPreservesOriginal()
    {
        var cts = new CancellationTokenSource();
        var f = Target("old.png"); File.WriteAllText(f, "prior");
        Assert.Throws<OperationCanceledException>(() => Exporter.Save(f, new Map(), new(1024, 2048), new CancelAfterBand(cts), cts.Token));
        Assert.Equal("prior", File.ReadAllText(f)); Assert.Single(Directory.GetFiles(dir));
    }
    sealed class CancelAfterBand(CancellationTokenSource cts) : IProgress<int>
    { public void Report(int value) => cts.Cancel(); }

    [Fact]
    public void PlayerPngMatchesCleanDocument()
    {
        Map map = new() { Width = 400, Height = 260 };
        var before = Target("before.png");
        Exporter.Save(before, map, new(800, 520));
        map.Layers[0].Items.Add(new() { Kind = Kind.Text, Text = "Secret", Secret = true, Points = [new(155, 130)] });
        map.Layers.Add(new() { Secret = true, Items = [new() { Kind = Kind.Land, Points = [new(210, 180)], Size = 150 }] });
        var after = Target("after.png");
        Exporter.Save(after, map, new(800, 520, Player: true));
        Assert.Equal(File.ReadAllBytes(before), File.ReadAllBytes(after));
    }
    [Fact]
    public void TransparentBandBoundary()
    {
        Map map = new() { Width = 800, Height = 1400 };
        map.Layers[0].Items.Add(new() { Kind = Kind.Land, Points = [new(360, 1024)], Size = 340 });
        map.Layers[0].Items.Add(new() { Kind = Kind.Road, Points = [new(260, 900), new(460, 1148)], Size = 18 });
        var o = new Options(800, 1400, Transparent: true);
        var f = Target("test.png"); Exporter.Save(f, map, o);
        using var image = SKBitmap.Decode(f); using var whole = SKBitmap.Decode(Exporter.Preview(map, 1400, o));
        Assert.Equal(0, image.GetPixel(0, 0).Alpha);
        for (int y = 1020; y < 1029; y++)
            for (int x = 220; x < 470; x++)
            {
                var a = whole.GetPixel(x, y); var b = image.GetPixel(x, y);
                Assert.Equal(a.Alpha, b.Alpha);
                Assert.InRange(Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue), 0, 9);
            }
    }
    [Fact]
    public void ReopenProjectThenModifyAndExport()
    {
        var m = Generator.Descordia();
        string f = Target("sample.zhatlas"); AtlasFile.Save(f, m, Exporter.Preview(m));
        var copy = AtlasFile.Load(f);
        Assert.Equal(m.Layers.Sum(l => l.Items.Count), copy.Layers.Sum(l => l.Items.Count));
        copy.Layers[0].Items.Add(new() { Kind = Kind.Water, Points = [new(100, 200)] });
        Exporter.Save(Target("result.png"), copy, new(1920, 1280));
        Assert.True(File.Exists(Target("result.png")));
    }
}
