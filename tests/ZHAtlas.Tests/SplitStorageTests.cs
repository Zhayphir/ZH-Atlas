using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class SplitStorageTests : IDisposable
{
    readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ZHAtlas.Split-");
    string FileName => Path.Combine(folder.FullName, "test.zhatlas");
    public void Dispose() => folder.Delete(true);

    static Pt[] Box(int width = 240, int height = 120) =>
        [new(4, 8), new(width, 8), new(width, height), new(4, height)];

    static Item Border() => new() { Kind = Kind.Border, Points = [new(80, 8), new(80, 120)] };
    static Item Province(Pt[][] outlines, params Item[] borders) => new()
    {
        Kind = Kind.Region, Clip = Clip.Land, Smooth = false, Points = Box(80, 72),
        SplitOutlines = outlines, BorderIds = borders.Select(b => b.Id).ToArray()
    };

    static Map Project(params Item[] items) => new()
    {
        Width = 320, Height = 160, Layers = [new() { Items = [.. items] }]
    };

    static void Invalid(params Item[] items) =>
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(Project(items)));

    void Save(Map map)
    {
        using var bitmap = new SKBitmap(4, 4);
        bitmap.Erase(SKColors.Indigo);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        AtlasFile.Save(FileName, map, png.ToArray());
    }

    [Fact]
    public void NestedSplitsAndOldLinkedRegionsRoundTripAcrossLayers()
    {
        var edge = Border();
        var first = Border();
        var second = Border();
        var child = Province([Box(80), Box()], second, first, edge);
        var sibling = Province([Box()], first, edge) with { Points = [new(80, 8), new(240, 8), new(240, 120), new(80, 120)] };
        var old = Province([], edge) with { SplitOutlines = null };
        var map = Project(child, old);
        map.Layers.Add(new() { Items = [first, second, edge, sibling] });
        Save(map);
        var read = AtlasFile.Load(FileName);
        var saved = read.Layers[0].Items[0];
        Assert.Equal(child.BorderIds, saved.BorderIds);
        Assert.Equal(Box(80), saved.SplitOutlines![0]);
        Assert.Equal(Box(), saved.SplitOutlines[1]);
        Assert.Null(read.Layers[0].Items[1].SplitOutlines);
        Assert.DoesNotContain("SplitOutlines", JsonSerializer.Serialize(old));
        Assert.False(saved.IslandRail);
        Assert.DoesNotContain("IslandRail", JsonSerializer.Serialize(old));
    }

    [Fact]
    public void InvalidOutlineRejectedEvenWhenChecksumMatches()
    {
        static JsonNode Read(ZipArchive zip, string name)
        {
            using var stream = zip.GetEntry(name)!.Open();
            return JsonNode.Parse(stream)!;
        }
        static byte[] Replace(ZipArchive zip, string name, JsonNode node)
        {
            zip.GetEntry(name)!.Delete();
            var bytes = JsonSerializer.SerializeToUtf8Bytes(node);
            using var output = zip.CreateEntry(name).Open();
            output.Write(bytes);
            return bytes;
        }
        var cut = Border();
        var map = Project(Province([Box()], cut), cut);
        Save(map);
        using (var zip = ZipFile.Open(FileName, ZipArchiveMode.Update))
        {
            string name = $"layers/{map.Layers[0].Id:N}.json";
            var layer = Read(zip, name);
            layer["Items"]![0]!["SplitOutlines"]![0] = null;
            var bytes = Replace(zip, name, layer);
            var manifest = Read(zip, "manifest.json");
            manifest["Sha256"]![name] = Convert.ToHexStringLower(SHA256.HashData(bytes));
            Replace(zip, "manifest.json", manifest);
        }
        var error = Assert.Throws<InvalidDataException>(() => AtlasFile.Load(FileName));
        Assert.Contains("subdivision", error.Message);
    }

    [Fact]
    public void OnlyStraightLandRegionsWithValidLinkedContoursCanStoreAncestry()
    {
        var b = Border();
        var region = Province([Box()], b);
        Invalid(b, region with { Kind = Kind.Road });
        Invalid(b, region with { Clip = Clip.None });
        Invalid(b, region with { Smooth = true });
        Invalid(b, region with { Detached = true });
        Invalid(b, region with { BorderIds = null });
        Invalid(b, region with { SplitOutlines = [] });
        Invalid(b, region with { SplitOutlines = [Box(), Box()] });
        Invalid(b, region with { SplitOutlines = [null!] });
        Invalid(b, region with { SplitOutlines = [[new(0, 8), new(4, 0)]] });
        Invalid(b, region with { SplitOutlines = [[new(0, 8), new(4, 0), new(0, 8)]] });
        Invalid(b, region with { Points = [new(0, 8), new(4, 0), new(0, 8)] });
        Invalid(b, region with { SplitOutlines = [[new(0, 8), new(4, 0), new(float.NaN, 4)]] });
        Invalid(b, region with { SplitOutlines = [Box(131073)] });
        Invalid(b, region with { BorderIds = [b.Id, b.Id] });
        Invalid(region);
        Invalid(b with { Kind = Kind.Road }, region);
    }

    [Fact]
    public void DepthAndVertexBudgetsAreInclusiveAndCumulative()
    {
        static Pt[] Large(int n) => [.. Box(), .. new Pt[n - 4]];
        var cuts = Enumerable.Range(0, 17).Select(_ => Border()).ToArray();
        void Check(bool ok, params Pt[][] ancestors)
        {
            var map = Project([.. cuts, Province(ancestors, cuts)]);
            if (ok) AtlasFile.Validate(map);
            else Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        }
        Check(true, Enumerable.Repeat(Box(), 16).ToArray());
        Check(false, Enumerable.Repeat(Box(), 17).ToArray());
        Check(false, Large(65537));
        var full = Large(65536);
        Check(true, full, full, full, Large(53392));
        Check(false, full, full, full, Large(53393));
    }

    [Fact]
    public void DirectChildrenAreDistinctSubcutsOrLeavesNotAllDescendants()
    {
        var root = Border();
        var left = Border();
        var right = Border();
        var edge = Border();
        var ll = Province([Box(80), Box()], left, root, edge);
        var lr = Province([Box(80), Box()], left, root, edge);
        var rl = Province([Box(160), Box()], right, root, edge);
        var rr = Province([Box(160), Box()], right, root, edge);
        var map = Project(root, left, right, edge, ll, lr);
        map.Layers.Add(new() { Items = [rl, rr] });
        AtlasFile.Validate(map);
        map.Layers[1].Items.Add(Province([Box()], root, edge));
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        Invalid(root, left, edge, ll, lr, Province([Box(80), Box()], left, root, edge));
    }

    [Fact]
    public void SameDividerHasOneParentAndOneOrderedSetOfOriginalBoundaries()
    {
        var a = Border();
        var b = Border();
        var c = Border();
        var d = Border();
        var region = Province([Box(80), Box()], a, b, c, d);
        Invalid(a, b, c, d, region, Province([Box(81), Box()], a, b, c, d));
        Invalid(a, b, c, d, region, Province([Box(80), Box(245)], a, b, c, d));
        Invalid(a, b, c, d, region, Province([Box(80), Box()], a, c, b, d));
        Invalid(a, b, c, d, region, Province([Box(80), Box()], a, b, d, c));
        Invalid(a, b, c, d, region, Province([Box(80)], a, b, c, d));
    }

    [Fact]
    public void ReusingADividerAsAnOriginalBoundaryIsAllowedUnlessThereIsACycle()
    {
        var a = Border();
        var b = Border();
        var c = Border();
        var p = Province([Box(80)], a, b);
        var q = Province([Box(160)], b, c);
        var r = Province([Box()], c);
        AtlasFile.Validate(Project(a, b, c, p, q, r, Province([Box()], c)));
        Invalid(a, b, c, p, q, r with { BorderIds = [c.Id, a.Id] });
    }

    [Fact]
    public void ScalingAndCroppingTransformEveryAncestorWithoutMutatingTheSource()
    {
        var a = Border();
        var b = Border();
        var region = Province([Box(80), Box()], a, b);
        var source = Project(region, a, b);
        var scaled = MapSize.Resize(source, 640, 320, ResizeKind.Uniform);
        var cropped = MapSize.Resize(source, 240, 96, ResizeKind.Canvas, CanvasAnchor.BottomRight);
        var restored = MapSize.Resize(cropped, 320, 160, ResizeKind.Canvas, CanvasAnchor.BottomRight);
        var large = scaled.Layers[0].Items[0];
        var small = cropped.Layers[0].Items[0];
        Assert.Equal(region.BorderIds, large.BorderIds);
        Assert.NotSame(region.SplitOutlines, small.SplitOutlines);
        for (int i = 0; i < 2; i++)
        {
            var original = i == 0 ? Box(80) : Box();
            Assert.Equal(original, region.SplitOutlines![i]);
            Assert.NotSame(region.SplitOutlines[i], large.SplitOutlines![i]);
            Assert.Equal(original.Select(p => new Pt(p.X * 2, p.Y * 2)), large.SplitOutlines[i]);
            Assert.Equal(original.Select(p => p - new Pt(80, 64)), small.SplitOutlines![i]);
            Assert.Equal(original, restored.Layers[0].Items[0].SplitOutlines![i]);
        }
        AtlasFile.Validate(cropped);
        AtlasFile.Validate(scaled);
        var distant = Project(Province([Box(131072)], a), a);
        AtlasFile.Validate(distant);
        Assert.Throws<InvalidDataException>(() => MapSize.Resize(distant, 640, 320, ResizeKind.Uniform));
    }

    [Fact]
    public void IslandRailFlagRoundTripsExclusivelyOnSolidLandRailways()
    {
        var rail = new Item
        {
            Kind = Kind.Road, Style = PathStyle.Railway, Clip = Clip.Land, IslandRail = true,
            Points = [new(4, 4), new(24, 24)], AutoBridge = true
        };
        Save(Project(rail));
        Assert.True(AtlasFile.Load(FileName).Layers[0].Items[0].IslandRail);
        Invalid(rail with { Kind = Kind.Line, Style = PathStyle.Classic, AutoBridge = null });
        Invalid(rail with { Style = PathStyle.Classic });
        Invalid(rail with { Clip = Clip.None });
        Invalid(rail with { Clip = Clip.Water });
        Invalid(rail with { Dashed = true });
        AtlasFile.Validate(Project(rail with { IslandRail = false, Clip = Clip.None, Dashed = true }));
    }
}
