using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class CompositeTests
{
    static byte[] Solid(SKColor color, int w = 20, int h = 20)
    {
        using var bmp = new SKBitmap(w, h);
        bmp.Erase(color);
        using var bytes = bmp.Encode(SKEncodedImageFormat.Png, 100);
        return bytes.ToArray();
    }

    static (Map map, Layer layer, Item left, Item right) Scene()
    {
        var map = new Map { Width = 128, Height = 100 };
        var layer = map.Layers[0];
        var left = new Item
        {
            Kind = Kind.Stamp,
            Size = 20,
            Points = [new(30, 50)],
            Shadow = false,
            Outline = false,
            Asset = AtlasFile.Add(map, Solid(SKColors.Red), "Red")
        };
        var right = left with
        {
            Id = Guid.NewGuid(),
            Points = [new(90, 50)],
            Asset = AtlasFile.Add(map, Solid(SKColors.Blue), "Blue")
        };
        layer.Items = [left, right];
        return (map, layer, left, right);
    }

    [Fact]
    public void OnlySelectedPixelsAreCopiedAndScalePreservesMapBounds()
    {
        var (map, layer, left, right) = Scene();
        layer.Items.Add(new() { Kind = Kind.Paint, Color = "#005500", Size = 200, Points = [new(60, 50)] });
        layer.Items.Add(left with { Id = Guid.NewGuid(), Secret = true, Points = [new(60, 50)] });
        layer.Items.Add(right with { Id = Guid.NewGuid(), Points = left.Points });
        map.Layers.Add(new() { Items = [right with { Id = Guid.NewGuid(), Points = [new(60, 50)] }] });
        map.Vignette = 1;
        map.Grid = GridKind.Square;
        using var engine = new MapRenderer();
        var image = engine.ComposeStamps(map, layer.Id, [left.Id, right.Id], 2);
        using var png = SKBitmap.Decode(image.Png);
        Assert.Equal((164, 44), (png.Width, png.Height));
        Assert.Equal(82, image.DefaultWidth);
        Assert.Equal(SKColors.Red, png.GetPixel(22, 22));
        Assert.Equal(SKColors.Blue, png.GetPixel(142, 22));
        Assert.Equal(0, png.GetPixel(82, 22).Alpha);
        Assert.Equal(0, png.GetPixel(0, 0).Alpha);
        Assert.Equal(5, layer.Items.Count);
        Assert.Equal(2, map.Assets.Count);
    }

    [Fact]
    public void OrderSortingOpacityAndLayerFilterAreRespected()
    {
        var (map, layer, left, right) = Scene();
        layer.Items[0] = left with { Points = [new(90, 54)] };
        layer.Opacity = .5f;
        using var engine = new MapRenderer();
        SKColor Middle()
        {
            using var png = SKBitmap.Decode(engine.ComposeStamps(map, layer.Id, [right.Id, left.Id], 1).Png);
            return png.GetPixel(png.Width / 2, png.Height / 2);
        }
        Assert.Equal(SKColors.Blue.WithAlpha(128), Middle());
        layer.SortY = true;
        Assert.Equal(SKColors.Red.WithAlpha(128), Middle());
        layer.Saturation = 0;
        var gray = Middle();
        Assert.Equal(gray.Red, gray.Blue);
        Assert.Equal(gray.Red, gray.Green);
    }

    [Fact]
    public void RefusePrivateMixedOrMissingInputsAndUnsafeDimensions()
    {
        var (map, layer, left, right) = Scene();
        using var engine = new MapRenderer();
        Guid[] ids = [left.Id, right.Id];
        void Reject(CompositeProblem reason, float scale = 1) =>
            Assert.Equal(reason, Assert.Throws<CompositeException>(() => engine.ComposeStamps(map, layer.Id, ids, scale)).Problem);
        Reject(CompositeProblem.Size, 10_000);
        Reject(CompositeProblem.Size, float.NaN);
        Reject(CompositeProblem.Size, -1);
        layer.Secret = true;
        Reject(CompositeProblem.Private);
        layer.Secret = false;
        map.World.Add(new("Ville", "Secret", "", right.Points[0], true, 0));
        map.Campaign.Subjects.Add(right.Id, 0);
        Reject(CompositeProblem.Private);
        map.Campaign.Subjects.Clear();
        layer.Items[1] = right with { Secret = true };
        Reject(CompositeProblem.Private);
        layer.Items[1] = right with { Kind = Kind.Text };
        Reject(CompositeProblem.Selection);
        layer.Items[1] = right with { Asset = "missing" };
        Reject(CompositeProblem.MissingImage);
        layer.Items.RemoveAt(1);
        Reject(CompositeProblem.Selection);
    }

    [Theory]
    [InlineData(Kind.Erase)]
    [InlineData(Kind.MaskHide)]
    public void ErasedMaskedOrFoggedStampsDoNotResurface(Kind kind)
    {
        var (map, layer, left, right) = Scene();
        using var engine = new MapRenderer();
        var ids = new[] { left.Id, right.Id };
        layer.Items.Add(new() { Kind = kind, Points = left.Points, Size = 40, Softness = 0 });
        using var bitmap = SKBitmap.Decode(engine.ComposeStamps(map, layer.Id, ids, 1).Png);
        Assert.Equal(0, bitmap.GetPixel(12, 12).Alpha);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(72, 12));
        map.Campaign.Fog.Add(new([new(70, 20), new(110, 20), new(110, 80), new(70, 80)]));
        Assert.Equal(CompositeProblem.Invisible,
            Assert.Throws<CompositeException>(() => engine.ComposeStamps(map, layer.Id, ids, 1)).Problem);
    }

    [Fact]
    public void PublicLandClipTransfersOnlyAlpha()
    {
        var (map, layer, left, right) = Scene();
        layer.Clip = Clip.Land;
        map.Layers.Add(new()
        {
            Items = [
            new() { Kind = Kind.Land, Points = left.Points, Size = 54, Roughness = 0 },
            new() { Kind = Kind.Land, Points = right.Points, Size = 54, Roughness = 0, Secret = true }
        ]
        });
        using var engine = new MapRenderer();
        using var bitmap = SKBitmap.Decode(engine.ComposeStamps(map, layer.Id, [left.Id, right.Id], 1).Png);
        Assert.Equal(SKColors.Red, bitmap.GetPixel(12, 12));
        Assert.Equal(0, bitmap.GetPixel(72, 12).Alpha);
        Assert.Equal(0, bitmap.GetPixel(42, 12).Alpha);
    }

    [Fact]
    public void RotatedTallArtworkWithEffectsFitsAndRoundTripsInAStandalonePack()
    {
        var (map, layer, left, right) = Scene();
        var id = AtlasFile.Add(map, Solid(SKColors.Green, 10, 30), "Tall");
        layer.Items[0] = left with { Asset = id, Angle = 45, Shadow = true, Outline = true, Points = [new(42, 50)] };
        using var engine = new MapRenderer();
        var image = engine.ComposeStamps(map, layer.Id, [left.Id, right.Id], 1);
        Assert.True(image.Bounds.Height > 70);
        var draft = map.Copy();
        var key = AtlasFile.Add(draft, image.Png, "Camp");
        draft.Catalog[key] = new("Author", "Private", "Towns", "composite", Width: image.DefaultWidth);
        Assert.Equal(key, AtlasFile.Add(draft, image.Png, "Duplicate"));
        Assert.Equal("Camp", draft.AssetNames[key]);
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".zhpack");
        try
        {
            AtlasFile.SavePack(path, draft, [key]);
            var next = new Map();
            Assert.Equal(1, AtlasFile.LoadPack(path, next));
            Assert.Equal(image.Png, Assert.Single(next.Assets).Value);
            Assert.DoesNotContain(id, next.Assets.Keys);
            Assert.Equal(draft.Catalog[key], next.Catalog[key]);
        }
        finally { File.Delete(path); }
    }
}
