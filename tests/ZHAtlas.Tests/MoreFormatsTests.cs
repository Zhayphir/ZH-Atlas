using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Export;

namespace ZHAtlas.Tests;

public sealed class MoreFormatsTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("AtlasFormats-");
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly XNamespace Link = "http://www.w3.org/1999/xlink";

    public void Dispose() => directory.Delete(recursive: true);

    private string Save(string file, Map map, Options options)
    {
        string path = Path.Combine(directory.FullName, file);
        Exporter.Save(path, map, options);
        return path;
    }

    private static byte[] Embedded(XElement image)
    {
        string href = image.Attribute(Link + "href")!.Value;
        const string prefix = "data:image/png;base64,";
        Assert.StartsWith(prefix, href);
        return Convert.FromBase64String(href[prefix.Length..]);
    }

    private static Item Label(string value) => new()
    {
        Kind = Kind.Text,
        Text = value,
        Size = 16,
        Angle = 12.5f,
        Points = [new(80, 64)],
        Shadow = false
    };

    [Fact]
    public void SvgPreservesBackToFrontOrderingAndEscapesXml()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Map map = new() { Width = 160, Height = 128, Sepia = .1f, Vignette = .3f };
            const string label = "Île d’Or & <script onload=\"x\">A</script>";
            map.Layers[0].Items.AddRange([
                new() { Kind = Kind.Land, Points = [new(75, 70)] },
                new() { Kind = Kind.River, Points = [new(15, 24), new(25, 75), new(90, 65)],
                    Dashed = true, Size = 3.5f },
                new() { Kind = Kind.Paint, Points = [new(51, 50)], Color = "#ffaaff", Size = 12 },
                Label(label) with { Font = "x\" onload=\"oops", FlipX = true }
            ]);
            var options = new Options(320, 256, Region: SKRect.Create(160, 128));
            var doc = XDocument.Load(Save("a.svg", map, options));
            Assert.Equal("0 0 160 128", doc.Root!.Attribute("viewBox")!.Value);
            Assert.Equal("320", doc.Root.Attribute("width")!.Value);
            Assert.Equal(label, Assert.Single(doc.Descendants(Svg + "text")).Value);
            Assert.Empty(doc.Descendants(Svg + "script"));
            Assert.Empty(doc.Descendants().Attributes("onload"));
            Assert.Contains(doc.Descendants(Svg + "path"), path =>
                path.Attribute("stroke-width")?.Value == "3.5" &&
                path.Attribute("d")!.Value.Contains('C') && path.Attribute("stroke-dasharray") != null);
            Assert.Contains(doc.Descendants(Svg + "g"), group =>
                group.Attribute("transform")?.Value.Contains("rotate(12.5)") == true);
            var images = doc.Descendants(Svg + "image").ToList();
            Assert.Equal(2, images.Count);
            Assert.True(XNode.DocumentOrderComparer.Compare(doc.Descendants(Svg + "path").First(), images[1]) < 0);
            using var overlay = SKBitmap.Decode(Embedded(images[1]));
            Assert.Equal(0, overlay.GetPixel(0, 0).Alpha);
            Assert.True(overlay.GetPixel(102, 100).Alpha > 0);
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [Theory]
    [InlineData(GridKind.Square)]
    [InlineData(GridKind.Isometric)]
    [InlineData(GridKind.HexFlat)]
    [InlineData(GridKind.HexPoint)]
    public void SvgHonorsGridAndLabelOptions(GridKind grid)
    {
        Map map = new() { Width = 160, Height = 128, Grid = grid, Cell = 16 };
        map.Layers[0].Items.Add(Label("TÉMOIN"));
        var options = new Options(160, 128, Labels: false);
        var withGrid = XDocument.Load(Save("grid.svg", map, options));
        Assert.NotEmpty(withGrid.Descendants(Svg + "path"));
        Assert.Empty(withGrid.Descendants(Svg + "text"));
        var clean = XDocument.Load(Save("plain.svg", map, options with { Grid = false }));
        Assert.Empty(clean.Descendants(Svg + "path"));
    }

    [Fact]
    public void PlayerSvgContainsOnlyThePublicRasterEvenAfterErasing()
    {
        Map map = new() { Width = 160, Height = 128 };
        map.Layers[0].Items.Add(Label("Visible"));
        var expected = File.ReadAllBytes(Save("expected.png", map, new(160, 128)));
        map.Name = "SECRET_CAMPAIGN";
        map.World.Add(new("Royaume", "SECRET_FACTION", "SECRET_NOTE", new(12, 12), true, 717));
        map.Layers[0].Items.Add(Label("SECRET_LABEL") with { Secret = true });
        map.Layers.Add(new() { Secret = true, Items = [new() { Kind = Kind.Land, Points = [new(50, 40)] }] });
        map.Layers.Add(new() { Visible = false, Items = [Label("INVISIBLE")] });
        map.Layers.Add(new()
        {
            Items = [Label("ERASED"), new() { Kind = Kind.Erase, Points = [new(80, 64)], Size = 400, Softness = 0 }]
        });
        string path = Save("player.svg", map, new(160, 128, Player: true));
        var doc = XDocument.Load(path);
        var image = Assert.Single(doc.Root!.Elements());
        Assert.Equal(Svg + "image", image.Name);
        Assert.Equal(expected, Embedded(image));
        string text = File.ReadAllText(path);
        Assert.DoesNotContain("ERASED", text);
        Assert.DoesNotContain("SECRET_", text);
        Assert.DoesNotContain("INVISIBLE", text);
    }

    [Fact]
    public void SvgCropContainsNoUncroppedLabelsOrSourceRaster()
    {
        Map map = new() { Width = 240, Height = 120 };
        map.Layers[0].Items.Add(Label("HORS_CADRE") with { Points = [new(200, 64)] });
        var options = new Options(96, 60, Region: SKRect.Create(16, 8, 48, 30));
        var doc = XDocument.Load(Save("region.svg", map, options));
        var data = Embedded(Assert.Single(doc.Root!.Elements()));
        Assert.Equal(File.ReadAllBytes(Save("region.png", map, options)), data);
        Assert.DoesNotContain("HORS_CADRE", doc.ToString());
    }

    [Theory]
    [InlineData(".tiff", 128, CompressionLevel.NoCompression)]
    [InlineData(".tif", 2092, CompressionLevel.Fastest)]
    [InlineData(".TIFF", 1108, CompressionLevel.Optimal)]
    public void TiffStripsPreserveRgbaAtSeamsAndPrintResolution(string extension, int height, CompressionLevel compression)
    {
        Map map = new() { Width = 160, Height = height };
        map.Layers[0].Items.Add(new()
        {
            Kind = Kind.Line,
            Color = "#af6032",
            Size = 30,
            Opacity = .64f,
            Points = [new(82, 0), new(60, height)],
            Outline = false,
            Shadow = false
        });
        map.Layers[0].Items.Add(Label("SECRET") with { Secret = true });
        var options = new Options(160, height, Transparent: true, Player: true, Compression: compression);
        using var expected = SKBitmap.Decode(Save("check.png", map, options));
        using var input = File.OpenRead(Save("check" + extension, map, options));
        using var reader = new BinaryReader(input);
        Assert.Equal("II"u8.ToArray(), reader.ReadBytes(2));
        Assert.Equal(42, reader.ReadUInt16());
        input.Position = reader.ReadUInt32();
        int fields = reader.ReadUInt16();
        var tags = new Dictionary<int, (ushort Type, uint Count, uint Value)>();
        for (int f = 0; f < fields; f++)
            tags.Add(reader.ReadUInt16(), (reader.ReadUInt16(), reader.ReadUInt32(), reader.ReadUInt32()));
        Assert.Equal(0u, reader.ReadUInt32());
        Assert.Equal(160u, tags[256].Value);
        Assert.Equal((uint)height, tags[257].Value);
        Assert.Equal(compression == CompressionLevel.NoCompression ? 1u : 8u, tags[259].Value);
        Assert.Equal(2u, tags[338].Value);
        Assert.Equal(4u, tags[277].Value);
        input.Position = tags[282].Value;
        Assert.Equal(300u, reader.ReadUInt32());
        Assert.Equal(1u, reader.ReadUInt32());
        uint[] GetTable(int tag)
        {
            var field = tags[tag];
            if (field.Count == 1) return [field.Value];
            input.Position = field.Value;
            return Enumerable.Range(0, (int)field.Count).Select(_ => reader.ReadUInt32()).ToArray();
        }
        var offsets = GetTable(273);
        var lengths = GetTable(279);
        Assert.Equal((height + 1023) / 1024, offsets.Length);
        int row = 0;
        for (int i = 0; i < offsets.Length; i++)
        {
            input.Position = offsets[i];
            using var raw = new MemoryStream(reader.ReadBytes((int)lengths[i]));
            using var zlib = tags[259].Value == 8 ? new ZLibStream(raw, CompressionMode.Decompress) : null;
            Stream pixels = zlib ?? (Stream)raw;
            int n = Math.Min((int)tags[278].Value, height - row);
            byte[] line = new byte[160 * 4];
            for (int y = 0; y < n; y++, row++)
            {
                pixels.ReadExactly(line);
                for (int x = 0; x < 160; x += 4)
                {
                    SKColor c = expected.GetPixel(x, row);
                    int p = 4 * x;
                    Assert.Equal(c.Alpha, line[p + 3]);
                    if (c.Alpha < 128) continue;
                    Assert.InRange(Math.Abs(c.Red - line[p]) + Math.Abs(c.Green - line[p + 1]) +
                                   Math.Abs(c.Blue - line[p + 2]), 0, 4);
                }
            }
            Assert.Equal(-1, pixels.ReadByte());
        }
        Assert.Equal(height, row);
    }

    [Fact]
    public void ClassicTiffRejectsOversizedOutputWithoutAllocatingItsPixels()
    {
        Assert.Throws<InvalidDataException>(() => Save("too-big.tif", new(), new(65536, 65536)));
        Assert.Empty(directory.GetFiles());
    }

    [Fact]
    public void PlayerPdfEmbedsOnlyCroppedPublicPixelsWithoutVectorLabelsOrMargins()
    {
        Map map = new() { Width = 400, Height = 1400 };
        map.Layers[0].Items.Add(Label("Visible"));
        var options = new Options(160, 1100, Player: true, Region: SKRect.Create(0, 0, 160, 1100));
        var control = Save("public.pdf", map, options);
        map.Layers[0].Items.Add(Label("SECRET") with { Secret = true });
        map.Layers[0].Items.Add(Label("OUTSIDE") with { Points = [new(75, 1140)] });
        map.Layers.Add(new() { Secret = true, Items = [Label("PRIVATE")] });
        map.Layers.Add(new()
        {
            Items = [Label("ERASED"), new() { Kind = Kind.Erase, Points = [new(80, 64)], Size = 400, Softness = 0 }]
        });
        var player = Save("player.pdf", map, options);

        static List<string> Images(string file)
        {
            // Only inspect the known, locally generated Skia PDF object layout.
            // Skip per-document information such as generation time.
            string bytes = Encoding.Latin1.GetString(File.ReadAllBytes(file));
            Assert.DoesNotContain("/Font", bytes);
            Assert.DoesNotContain("SECRET", bytes);
            var images = Regex.Matches(bytes, @"/Subtype\s*/Image\b[^>]*>>\s*stream\r?\n(.*?)\r?\n?endstream",
                RegexOptions.Singleline, TimeSpan.FromSeconds(2));
            Assert.Equal(2, images.Count);
            Assert.Matches(@"/Height\s+1024\b", images[0].Value);
            Assert.Matches(@"/Height\s+76\b", images[1].Value);
            return images.Select(m => m.Groups[1].Value).ToList();
        }
        Assert.Equal(Images(control), Images(player));
    }

    [Fact]
    public void PlayerPdfRetainsDistinctPixelsWhenTheScratchBandIsReused()
    {
        Map map = new() { Width = 160, Height = 2048 };
        foreach (var (color, y) in new[] { ("#FF0000", 512), ("#00FF00", 1536) })
            map.Layers[0].Items.Add(new()
            {
                Kind = Kind.Line,
                Color = color,
                Outline = false,
                Shadow = false,
                Size = 45,
                Points = [new(0, y), new(160, y)]
            });
        string file = Save("bands.pdf", map, new(160, 2048, Player: true));
        byte[] pdf = File.ReadAllBytes(file);
        var objects = Regex.Matches(Encoding.Latin1.GetString(pdf),
            @"/Subtype\s*/Image\b[^>]*?/Filter\s*/FlateDecode\s*/Length\s+(\d+)>>\s*stream\r?\n",
            RegexOptions.Singleline, TimeSpan.FromSeconds(2));
        Assert.Equal(2, objects.Count);
        foreach (var (index, expected) in new[] { (0, SKColors.Red), (1, SKColors.Lime) })
        {
            var obj = objects[index];
            int length = int.Parse(obj.Groups[1].Value, CultureInfo.InvariantCulture);
            using var source = new MemoryStream(pdf, obj.Index + obj.Length, length);
            using var stream = new ZLibStream(source, CompressionMode.Decompress);
            byte[] pixels = new byte[160 * 1024 * 3];
            stream.ReadExactly(pixels);
            int p = (512 * 160 + 80) * 3;
            Assert.Equal(expected, new SKColor(pixels[p], pixels[p + 1], pixels[p + 2]));
        }
    }

    [Theory]
    [InlineData(".tiff")]
    [InlineData(".svg")]
    [InlineData(".pdf")]
    public void CancellationKeepsExistingFile(string ext)
    {
        using var stop = new CancellationTokenSource();
        var path = Path.Combine(directory.FullName, "original" + ext);
        File.WriteAllText(path, "original");
        Assert.Throws<OperationCanceledException>(() => Exporter.Save(path, new() { Width = 160, Height = 1300 },
            new(160, 1300, Player: true), new StopOnProgress(stop), stop.Token));
        Assert.Equal("original", File.ReadAllText(path));
        Assert.Single(directory.GetFiles());
    }

    private sealed class StopOnProgress(CancellationTokenSource stop) : IProgress<int>
    {
        public void Report(int value) => stop.Cancel();
    }
}
