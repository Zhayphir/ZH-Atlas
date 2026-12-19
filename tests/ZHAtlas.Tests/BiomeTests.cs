using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Export;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class BiomeTests(ITestOutputHelper output) : IDisposable
{
    static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
    static readonly string Art = Path.Combine(Root, "assets/stamps");
    readonly string _dir = Directory.CreateTempSubdirectory("AtlasBiomes").FullName;
    string FileAt(string file) => Path.Combine(_dir, file);
    public void Dispose() => Directory.Delete(_dir, true);

    static readonly BiomeDefinition Dust = new("bio-sulphur", "Dunes secrètes", "desert", Roughness: 0);
    static Item Mark(float x) => new()
    {
        Kind = Kind.Biome, Asset = Dust.Id, Size = 80, Clip = Clip.Land, Points = [new(x, 110)]
    };

    static Map Scene(params Item[] marks)
    {
        var m = new Map { Width = 352, Height = 220, Coast = 0 };
        m.Biomes.Add(Dust);
        m.Layers[0].Items = [new() { Kind = Kind.Land, Size = 650, Roughness = 0, Points = [new(176, 110)] }];
        m.Layers.Add(new() { Items = [.. marks] });
        return m;
    }

    static SKBitmap Render(Map m, int scale = 1, bool player = false)
    {
        using var renderer = new MapRenderer(Art);
        var image = new SKBitmap(m.Width * scale, m.Height * scale);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        renderer.Draw(canvas, m, player: player);
        return image;
    }

    [Fact]
    public void NearbyDabsJoinRemoteOnesStayApartAndDuplicatesDontDarken()
    {
        Item first = Mark(80) with { Opacity = .55f };
        Item second = Mark(170) with { Opacity = .55f };
        using var empty = Render(Scene());
        using var separate = Render(Scene(first, second, Mark(300)));
        using var stroke = Render(Scene(first with { Points = [first.Points[0], second.Points[0]] }));
        using var twice = Render(Scene(first, second, Mark(300), first with { Id = Guid.NewGuid() }));
        Assert.True(twice.GetPixelSpan().SequenceEqual(separate.GetPixelSpan()));
        for (int x = 80; x <= 170; x++)
        {
            Assert.Equal(stroke.GetPixel(x, 110), separate.GetPixel(x, 110));
            Assert.NotEqual(empty.GetPixel(x, 110), separate.GetPixel(x, 110));
        }
        Assert.Equal(empty.GetPixel(235, 110), separate.GetPixel(235, 110));
        using var one = Render(Scene(first));
        Assert.NotEqual(one.GetPixel(125, 110), separate.GetPixel(125, 110));
    }

    [Fact]
    public void LayerBoundariesAndDifferentBiomesDoNotJoin()
    {
        var m = Scene(Mark(80));
        m.Layers.Add(new() { Items = [Mark(170)] });
        using var layers = Render(m);
        m.Biomes.Add(Dust with { Id = "bio-other" });
        m.Layers[1].Items.Add(Mark(170) with { Asset = "bio-other" });
        m.Layers.RemoveAt(2);
        using var separate = Render(m);
        using var joined = Render(Scene(Mark(80), Mark(170)));
        Assert.True(layers.GetPixelSpan().SequenceEqual(separate.GetPixelSpan()));
        Assert.NotEqual(separate.GetPixel(125, 110), joined.GetPixel(125, 110));
    }

    [Fact]
    public void EraserAllowsRepaintingAndWaterAndLayerMaskRemainUnpainted()
    {
        var m = Scene(Mark(80), Mark(170), Mark(300));
        m.Layers[0].Items.Add(new() { Kind = Kind.Water, Points = [new(170, 110)], Size = 45, Roughness = 0 });
        m.Layers[1].Items.Add(new() { Kind = Kind.MaskHide, Size = 38, Points = [new(300, 110)], Softness = 0 });
        var baseline = m.Copy();
        baseline.Layers.RemoveAt(1);
        using var clean = Render(baseline);
        using var source = Render(m);
        m.Layers[1].Items.Add(new() { Kind = Kind.Erase, Size = 45, Points = [new(80, 110)], Softness = 0 });
        using var erased = Render(m);
        m.Layers[1].Items.Add(Mark(80));
        using var repainted = Render(m);
        Assert.NotEqual(clean.GetPixel(80, 110), source.GetPixel(80, 110));
        Assert.Equal(clean.GetPixel(80, 110), erased.GetPixel(80, 110));
        Assert.Equal(source.GetPixel(80, 110), repainted.GetPixel(80, 110));
        Assert.Equal(clean.GetPixel(170, 110), repainted.GetPixel(170, 110));
        Assert.Equal(clean.GetPixel(300, 110), repainted.GetPixel(300, 110));
    }

    [Fact]
    public void DefinitionChangesRefreshBothPreviewAndDetailCacheWithoutEditingStrokes()
    {
        var m = Scene(Mark(80), Mark(170));
        var old = m.Copy();
        using var renderer = new MapRenderer(Art);
        using var overview = new SKBitmap(m.Width, m.Height);
        var grid = new DetailGrid(4);
        var window = SKRectI.Create(100, 200, 400, 300);
        renderer.DrawIncremental(overview, m);
        renderer.DrawDetails(grid, window);
        using var previous = overview.Copy();
        using var thumbnail = renderer.BiomePreview(m.Biomes[0], 72);
        Assert.Equal(72, thumbnail.Width);
        Assert.True(renderer.IsLand(new(80, 110)));
        Assert.True(renderer.DrawIncremental(overview, m.Copy()).IsEmpty);
        Assert.True(renderer.DetailsCached(grid, window));
        m.Biomes[^1] = Dust with { Texture = "snow", Roughness = .9f, Decoration = BiomeDecor.Snow };
        Assert.Same(old.Layers[1].Items[0], m.Layers[1].Items[0]);
        Assert.Equal(Dust, old.Biomes[^1]);
        Assert.False(renderer.DrawIncremental(overview, m).IsEmpty);
        Assert.False(renderer.DetailsCached(grid, window));
        using var fresh = Render(m);
        Assert.True(fresh.GetPixelSpan().SequenceEqual(overview.GetPixelSpan()));
        Assert.False(previous.GetPixelSpan().SequenceEqual(overview.GetPixelSpan()));
        m.Layers[1].Items.Add(new Item { Kind = Kind.Paint, Color = "#FFFFFF", Points = [new(72, 80)], Size = 15 });
        Assert.InRange(renderer.DrawIncremental(overview, m).Width, 1, m.Width - 1);
        using var after = Render(m);
        Assert.True(after.GetPixelSpan().SequenceEqual(overview.GetPixelSpan()));
    }

    [Fact]
    public void DecorationIsStableAndChangesWithDensityAndSeed()
    {
        var m = Scene(Mark(145) with { Asset = "bio-forest", Size = 185 });
        using var one = Render(m);
        using var same = Render(m.Copy());
        Assert.True(one.GetPixelSpan().SequenceEqual(same.GetPixelSpan()));
        m.Biomes[0] = m.Biomes[0] with { Density = 0 };
        using var bare = Render(m);
        Assert.NotEqual((byte)0, one.GetPixel(145, 110).Alpha);
        Assert.True(Enumerable.Range(75, 135).Count(x => one.GetPixel(x, 110) != bare.GetPixel(x, 110)) > 12);
        m.Biomes[0] = BiomeDefinition.Defaults()[0];
        m.Seed++;
        using var other = Render(m);
        Assert.False(one.GetPixelSpan().SequenceEqual(other.GetPixelSpan()));
    }

    [Fact]
    public void PreviewSamplesRealEdgesWithoutChangingAGalleryOrTerrain()
    {
        using var renderer = new MapRenderer(Art);
        using var image = new SKBitmap(352, 220);
        var m = Scene(Mark(80));
        renderer.DrawIncremental(image, m);
        using var plain = renderer.BiomePreview(Dust, 224);
        using var smooth = renderer.BiomePreview(Dust, 224, showEdges: true);
        using var rough = renderer.BiomePreview(Dust with { Roughness = 1 }, 224, showEdges: true);
        Assert.NotEqual(plain.GetPixel(0, 0), smooth.GetPixel(0, 0));
        Assert.Equal(smooth.GetPixel(0, 0), rough.GetPixel(0, 0));
        // The gallery uses a tighter crop than the edge sample. Compare the
        // middle of the join to the same world coordinate at full coverage.
        using var solid = Render(Scene(Mark(112) with { Size = 300 }));
        Assert.Equal(solid.GetPixel(112, 112), smooth.GetPixel(112, 112));
        Assert.False(smooth.GetPixelSpan().SequenceEqual(rough.GetPixelSpan()));
        Assert.True(renderer.DrawIncremental(image, m).IsEmpty);
        using var warmup = renderer.BiomePreview(m.Biomes[0], 192, showEdges: true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
        {
            using var preview = renderer.BiomePreview(m.Biomes[0] with { Roughness = i / 20f }, 192, showEdges: true);
        }
        output.WriteLine("Mean 192px live edge preview (20 samples): {0:F2}ms", clock.Elapsed.TotalMilliseconds / 20);
    }

    [Fact]
    public void ZoomTilesMatchTheWholeSceneAtFractionalScale()
    {
        var m = Scene(Mark(120) with { Asset = "bio-forest", Size = 165 }, Mark(240) with { Asset = "bio-forest" });
        using var overview = new SKBitmap(176, 110);
        using var engine = new MapRenderer(Art);
        engine.DrawIncremental(overview, m);
        var grid = new DetailGrid(3.25f, .5f, .25f);
        var frame = engine.DrawDetails(grid, SKRectI.Create(768, 715));
        using var rendering = new MapRenderer(Art);
        using var full = new SKBitmap(1146, 718);
        using var canvas = new SKCanvas(full);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(grid.PhaseX, grid.PhaseY);
        canvas.Scale(grid.Scale);
        rendering.Draw(canvas, m);
        canvas.Flush();
        Assert.True(frame.Tiles.Count >= 4);
        foreach (var block in frame.Tiles)
        {
            var bytes = block.Pixels.Span;
            var pixels = full.GetPixelSpan();
            long error = 0;
            for (int row = 0; row < block.Bounds.Height; row++)
            {
                int src = (row + block.Bounds.Top) * full.RowBytes + block.Bounds.Left * 4;
                int dst = row * block.Bounds.Width * 4;
                for (int col = 0; col < block.Bounds.Width * 4; col++)
                    error += Math.Abs(pixels[src + col] - bytes[dst + col]);
            }
            Assert.InRange(error / (double)bytes.Length, 0, .1);
        }
    }

    [Fact]
    public void DifferentBandsKeepWorldAnchoredTextureAndDetails()
    {
        var m = Scene(Mark(90) with { Asset = "bio-jungle", Size = 140, Points = [new(42, 62), new(157, 185), new(245, 101)] },
            Mark(267) with { Asset = "bio-jungle" });
        const int scale = 4;
        using var full = Render(m, scale);
        using var renderer = new MapRenderer(Art);
        for (int y = 0; y < full.Height; y += 113)
        {
            int h = Math.Min(113, full.Height - y);
            using var strip = new SKBitmap(full.Width, h);
            using var canvas = new SKCanvas(strip);
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(0, -y);
            canvas.Scale(scale);
            renderer.Draw(canvas, m);
            canvas.Flush();
            var expected = full.GetPixelSpan().Slice(y * full.RowBytes, strip.ByteCount);
            var actual = strip.GetPixelSpan();
            long error = 0;
            for (int p = 0; p < actual.Length; p++) error += Math.Abs(actual[p] - expected[p]);
            Assert.InRange(error / (double)actual.Length, 0, .05);
        }
    }

    [Fact]
    public void SecretStrokesCannotChangePublicBridgesOrRevealPrivateDefinitions()
    {
        var m = Scene(Mark(80), Mark(170) with { Secret = true });
        m.Layers.Add(new() { Secret = true, Items = [Mark(300) with { Asset = "bio-forest" }] });
        var publicMap = WorldAtlas.Project(m, true);
        Assert.Equal(Dust.Id, Assert.Single(publicMap.Biomes).Id);
        Assert.NotEqual(Dust.Name, publicMap.Biomes[0].Name);
        var clean = Scene(Mark(80));
        using var expected = Render(clean);
        using var direct = Render(m, player: true);
        using var projected = Render(publicMap, player: true);
        Assert.True(expected.GetPixelSpan().SequenceEqual(direct.GetPixelSpan()));
        Assert.True(expected.GetPixelSpan().SequenceEqual(projected.GetPixelSpan()));
        var o = new Options(1056, 660, Player: true);
        Exporter.Save(FileAt("player.svg"), m, o);
        var svg = XDocument.Load(FileAt("player.svg"));
        Assert.DoesNotContain(Dust.Name, svg.ToString());
        Assert.DoesNotContain(Dust.Id, svg.ToString());
        var image = Assert.Single(svg.Root!.Elements());
        var png = Convert.FromBase64String(image.Attributes().Single(a => a.Name.LocalName == "href").Value.Split(',')[1]);
        using var actual = SKBitmap.Decode(png);
        using var reference = SKBitmap.Decode(Exporter.Preview(clean, 1056, o));
        Assert.True(reference.GetPixelSpan().SequenceEqual(actual.GetPixelSpan()));
    }

    [Fact]
    public void SvgKeepsBiomeInTheCompositedBaseWhileLaterVectorsRemainEditable()
    {
        var m = Scene(Mark(80), Mark(170));
        m.Layers.Add(new Layer { Items = [new() { Kind = Kind.Line, Points = [new(16, 16), new(42, 34)], Size = 3 }] });
        var o = new Options(352, 220);
        Exporter.Save(FileAt("ground.svg"), m, o);
        var svg = XDocument.Load(FileAt("ground.svg"));
        Assert.Contains(svg.Descendants(), e => e.Name.LocalName == "path");
        var encoded = svg.Descendants().Single(e => e.Name.LocalName == "image").Attributes().Single(a => a.Name.LocalName == "href");
        using var embedded = SKBitmap.Decode(Convert.FromBase64String(encoded.Value.Split(',')[1]));
        m.Layers.RemoveAt(2);
        using var expected = SKBitmap.Decode(Exporter.Preview(m, 352, o));
        Assert.True(expected.GetPixelSpan().SequenceEqual(embedded.GetPixelSpan()));
    }

    [Fact]
    public void CustomLibraryAndStrokesRoundTripAndOlderArchivesStillHaveDefaults()
    {
        var m = Scene(Mark(80), Mark(170), Mark(300) with { Asset = "bio-forest" });
        string file = FileAt("shelf.zhatlas");
        AtlasFile.Save(file, m, Exporter.Preview(m, 64));
        var loaded = AtlasFile.Load(file, Art);
        Assert.Equal(m.Biomes, loaded.Biomes);
        Assert.Equal(m.Layers[1].Items.Select(i => i.Asset), loaded.Layers[1].Items.Select(i => i.Asset));
        using var source = Render(m);
        using var result = Render(loaded);
        Assert.True(source.GetPixelSpan().SequenceEqual(result.GetPixelSpan()));
        foreach (string sample in new[] { "Descordia", "Auriane" })
            Assert.Equal(BiomeDefinition.Defaults(), AtlasFile.Load(Path.Combine(Root, "samples", sample + ".zhatlas")).Biomes);
    }

    [Fact]
    public void InvalidReferencesAndMalformedDefinitionsAreRejected()
    {
        var m = Scene(Mark(80));
        foreach (var invalid in new BiomeDefinition[]
        {
            null!, Dust with { Id = "bio-../" }, Dust with { Id = "u-private" }, Dust with { Texture = "u-private" },
            Dust with { Decoration = (BiomeDecor)99 }, Dust with { Scale = float.NaN }, Dust with { DetailScale = 0 },
            Dust with { Density = -1 }, Dust with { Roughness = 1.1f }, Dust with { Name = "foo\nbar" }, m.Biomes[0]
        })
        {
            m.Biomes[^1] = invalid;
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(m));
        }
        m.Biomes[^1] = Dust;
        Item mark = Mark(80);
        foreach (Item invalid in new[]
        {
            mark with { Asset = "bio-unknown" }, mark with { Asset = "u-private" }, mark with { Clip = Clip.Water },
            mark with { Size = 0 }, mark with { Pressure = [1] }, mark with { HandlesIn = [default], HandlesOut = [default] }
        })
        {
            m.Layers[1].Items[0] = invalid;
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(m));
        }
    }

    [Fact]
    public void HashValidButInvalidLibraryFailsAtLoad()
    {
        var m = Scene(Mark(80));
        string file = FileAt("corrupt.zhatlas");
        AtlasFile.Save(file, m, Exporter.Preview(m, 48));
        using (var archive = ZipFile.Open(file, ZipArchiveMode.Update))
        {
            byte[] Update(string key, Action<JsonNode> action)
            {
                var entry = archive.GetEntry(key)!;
                JsonNode node;
                using (var stream = entry.Open()) node = JsonNode.Parse(stream)!;
                action(node);
                byte[] data = JsonSerializer.SerializeToUtf8Bytes(node);
                entry.Delete();
                using var output = archive.CreateEntry(key).Open();
                output.Write(data);
                return data;
            }
            var bad = Update("project.json", doc => doc["Document"]!["Biomes"]![0]!["Texture"] = "../../private");
            Update("manifest.json", doc => doc["Sha256"]!["project.json"] = Convert.ToHexStringLower(SHA256.HashData(bad)));
        }
        Assert.Contains("Invalid biome definition", Assert.Throws<InvalidDataException>(() => AtlasFile.Load(file)).Message);
    }
}
