using System.Text.Json;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Export;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class MapSizeTests
{
    static Map Drawing()
    {
        Pt[] shape = [new(20, 10), new(80, 10), new(80, 70), new(20, 70)];
        var road = new Item
        {
            Kind = Kind.Road,
            Size = 5,
            Points = [new(15, 5), new(110, 70)],
            HandlesIn = [new(6, 5), new(40, 20)],
            HandlesOut = [new(65, 45), new(100, 80)],
            Pressure = [.4f, 1f],
            Group = Guid.NewGuid(),
            Secret = true
        };
        return new()
        {
            Width = 320,
            Height = 160,
            Cell = 20,
            UnitsPerCell = 10,
            Layers =
            [
                new() { Items = [new() { Kind = Kind.Land, Points = shape, Size = 0 }] },
                new() { Locked = true, Visible = false, Items = [road, new() { Kind = Kind.MaskHide, Points = shape, Size = 0 }] }
            ],
            World = [new("Royaume", "Tir", "", new(60, 20), false, 5)],
            Campaign = new()
            {
                Theme = AtlasTheme.Politics,
                Subjects = new() { [road.Id] = 0 },
                Territories = [new(0, AtlasTheme.Politics, 10, "#E0B572", shape)],
                Fog = [new(shape)]
            }
        };
    }

    [Fact]
    public void UniformResizeTransformsHandlesTerritoriesAndOpaqueFogInOneUndo()
    {
        var original = Drawing();
        string before = JsonSerializer.Serialize(original);
        var session = new Session();
        session.Open(original);
        var result = MapSize.Resize(original, 640, 320, ResizeKind.Uniform);
        AtlasFile.Validate(result);
        session.Edit(() => session.Document = result);
        Assert.Equal(1, session.UndoCount);
        var road = result.Layers[1].Items[0];
        Assert.Equal(10, road.Size);
        Assert.Equal(40, result.Cell);
        Assert.Equal(10, result.UnitsPerCell);
        Assert.Equal(new Pt(30, 10), road.Points[0]);
        Assert.Equal(new Pt(80, 40), road.HandlesIn![1]);
        Assert.Equal(new Pt(130, 90), road.HandlesOut![0]);
        Assert.Equal(original.Layers[1].Items[0].Pressure, road.Pressure);
        Assert.Equal(original.Layers[1].Items[0].Group, road.Group);
        Assert.Equal(0, result.Campaign.Subjects[road.Id]);
        Assert.Equal(0, result.Layers[0].Items[0].Size);
        Assert.Equal(new Pt(120, 40), result.World[0].Position);
        Assert.Equal(new Pt(160, 140), result.Campaign.Territories[0].Points[2]);
        Assert.Equal(result.Campaign.Fog[0].Points, result.Layers[1].Items[1].Points);
        using var png = SKBitmap.Decode(Exporter.Preview(result, 640, new(640, 320, Player: true)));
        Assert.Equal(SKColor.Parse(WorldAtlas.FogColor), png.GetPixel(130, 90));
        Assert.Equal(before, JsonSerializer.Serialize(original));
        session.Undo();
        Assert.Equal(before, JsonSerializer.Serialize(session.Document));
        session.Redo();
        Assert.Equal(640, session.Document.Width);
    }

    [Theory]
    [InlineData(CanvasAnchor.TopLeft, 0, 0)]
    [InlineData(CanvasAnchor.Top, 60, 0)]
    [InlineData(CanvasAnchor.TopRight, 120, 0)]
    [InlineData(CanvasAnchor.Left, 0, -40)]
    [InlineData(CanvasAnchor.Center, 60, -40)]
    [InlineData(CanvasAnchor.Right, 120, -40)]
    [InlineData(CanvasAnchor.BottomLeft, 0, -80)]
    [InlineData(CanvasAnchor.Bottom, 60, -80)]
    [InlineData(CanvasAnchor.BottomRight, 120, -80)]
    public void ExtendingAndCroppingAreReversibleWithoutDeletingOutsideData(CanvasAnchor anchor, int dx, int dy)
    {
        var source = Drawing();
        var resized = MapSize.Resize(source, 440, 80, ResizeKind.Canvas, anchor);
        AtlasFile.Validate(resized);
        var delta = new Pt(dx, dy);
        Assert.Equal(source.World[0].Position + delta, resized.World[0].Position);
        Assert.Equal(source.Campaign.Fog[0].Points[0] + delta, resized.Campaign.Fog[0].Points[0]);
        Assert.Equal(new Pt(65, 45) + delta, resized.Layers[1].Items[0].HandlesOut![0]);
        Assert.Equal(5, resized.Layers[1].Items[0].Size);
        var restored = MapSize.Resize(resized, 320, 160, ResizeKind.Canvas, anchor);
        Assert.Equal(JsonSerializer.Serialize(source), JsonSerializer.Serialize(restored));
    }

    [Fact]
    public void GridDistanceRemainsAccurateAtTheSmallestSupportedCellSize()
    {
        var map = Drawing();
        map.Cell = 8;
        var result = MapSize.Resize(map, 160, 80, ResizeKind.Uniform);
        Assert.Equal(8, result.Cell);
        Assert.Equal(20, result.UnitsPerCell);
        Assert.Equal(2.5f, result.Layers[1].Items[0].Size);
        AtlasFile.Validate(result);
    }

    [Fact]
    public void InvalidSizesAndOverflowsCannotModifyTheSource()
    {
        var map = Drawing();
        Assert.Throws<ArgumentException>(() => MapSize.Resize(map, 100, 100, ResizeKind.Uniform));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapSize.Resize(map, 63, 100, ResizeKind.Canvas));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapSize.Resize(map, 80, 20000, ResizeKind.Canvas));
        map.Layers[1].Items.Add(new() { Kind = Kind.Stamp, Size = 20000, Points = [new(1, 1)] });
        string original = JsonSerializer.Serialize(map);
        Assert.Throws<InvalidDataException>(() => MapSize.Resize(map, 640, 320, ResizeKind.Uniform));
        Assert.Equal(original, JsonSerializer.Serialize(map));
        map.World[0] = map.World[0] with { Position = new(131072, 0) };
        Assert.Throws<InvalidDataException>(() => MapSize.Resize(map, 321, 160, ResizeKind.Canvas, CanvasAnchor.Right));
        Assert.Equal(320, map.Width);
    }
}
