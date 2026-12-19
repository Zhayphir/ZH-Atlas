using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Generation;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class GroundEditingTests
{
    static Item Brush(Clip clip = Clip.Land) => new()
    {
        Kind = Kind.Paint, Size = 40, Asset = "sand", Points = [new(128,128)], Clip = clip
    };
    static Item Fill(string name, Clip clip = Clip.Land) => Brush(clip) with
    {
        Asset = name, Size = 0, Points = [new(0,0), new(512,0), new(512,512), new(0,512)]
    };
    static Session Start(params Item[] objects)
    {
        var s = new Session();
        s.Open(new() { Width = 512, Height = 512, Layers = [new() { Items = [..objects] }] });
        return s;
    }

    [Fact]
    public void PaintingDoesNotAddASelectableObject()
    {
        var house = new Item { Kind = Kind.Stamp, Asset = "zh-city", Points = [new(128,128)] };
        var s = Start(house);
        s.SelectObjects([house]);
        Assert.True(s.PaintGround(Brush()));
        Assert.Same(house, Assert.Single(s.Selection));
        Assert.Same(house, Assert.Single(s.Layer.Items));
        Assert.Single(s.Layer.Ground);
        s.SelectObjects(s.Layer.Items);
        s.Copy(); s.Paste();
        Assert.Equal(2, s.Layer.Items.Count);
        Assert.Single(s.Layer.Ground);
        s.Undo(); s.Undo();
        Assert.Empty(s.Layer.Ground);
        s.Redo();
        Assert.Single(s.Layer.Ground);
        Assert.Single(s.Layer.Items);
    }

    [Fact]
    public void MixedLegacyGroupsDoNotPullInPaintOnTheCanvas()
    {
        Guid group = Guid.NewGuid();
        var mark = Brush() with { Group = group };
        var stamp = new Item { Kind = Kind.Stamp, Asset = "zh-fir", Points = [new(128,128)], Group = group };
        var s = Start(mark, stamp, Brush() with { Kind = Kind.Erase });
        s.SelectObjects(s.Layer.Items);
        Assert.Equal(stamp, Assert.Single(s.Selection));
        s.Delete();
        Assert.DoesNotContain(stamp, s.Layer.Items);
        Assert.Contains(mark, s.Layer.Items);
    }

    [Fact]
    public void FullFillReplacesOnlyTheCoveredSurface()
    {
        var s = Start();
        var water = Fill("ocean", Clip.Water);
        Assert.True(s.PaintGround(water));
        Assert.True(s.PaintGround(Brush()));
        Assert.True(s.PaintGround(Fill("grass")));
        for (int i = 0; i < 12; i++)
            Assert.True(s.PaintGround(Fill(i % 2 == 0 ? "rock" : "snow")));
        Assert.Empty(s.Layer.Items);
        Assert.Equal(2, s.Layer.Ground.Count);
        Assert.Same(s.Layer.Ground[0], s.Document.Copy().Layers[0].Ground[0]);
        Assert.Equal(water.Id, s.Layer.Ground[0].Id);
        Assert.Equal("snow", s.Layer.Ground[1].Asset);
        s.Undo(); Assert.Equal("rock", s.Layer.Ground[1].Asset);
        s.Redo(); Assert.Equal("snow", s.Layer.Ground[1].Asset);
        Assert.True(s.PaintGround(Fill("earth", Clip.None)));
        Assert.Equal("earth", Assert.Single(s.Layer.Ground).Asset);
    }

    [Fact]
    public void TransparentPrivateAndPartialFillsRetainThePublicBase()
    {
        var s = Start();
        Assert.True(s.PaintGround(Fill("desert")));
        Assert.True(s.PaintGround(Fill("grass") with { Opacity = .8f }));
        Assert.True(s.PaintGround(Fill("earth") with { Secret = true }));
        Assert.True(s.PaintGround(Fill("rock") with { Points = [new(0,0),new(180,0),new(120,120)] }));
        Assert.True(s.PaintGround(Fill("u-import")));
        Assert.Equal(5, s.Layer.Ground.Count);
        Assert.Equal("desert", s.Layer.Ground[0].Asset);
    }

    [Fact]
    public void EraserAndReadOnlyChecksAreLocalToTheLayer()
    {
        var s = Start();
        var erase = Brush() with { Kind = Kind.Erase, Asset = "" };
        Assert.False(s.PaintGround(erase));
        s.Layer.Visible = false; Assert.False(s.PaintGround(Brush()));
        s.Layer.Visible = true; s.Layer.Locked = true; Assert.False(s.PaintGround(Brush()));
        s.Layer.Locked = false; s.Layer.Clip = Clip.Water; Assert.False(s.PaintGround(Brush()));
        Assert.Equal(0, s.UndoCount);
        s.Layer.Clip = Clip.None;
        Assert.True(s.PaintGround(Brush()));
        Assert.False(s.PaintGround(erase with { Clip = Clip.Water }));
        Assert.True(s.PaintGround(erase));
        s.Document.Layers.Add(new());
        s.Current++;
        Assert.False(s.PaintGround(erase));
        Assert.Empty(s.Layer.Ground);
        Assert.Equal(2, s.UndoCount);
    }

    [Fact]
    public void OldStrokesRequireExplicitConversionAndUndoRestoresTheirOrder()
    {
        var paint = Brush() with { Pressure = [.7f], Angle = 14, TextureScale = .8f, TextureOffset = new(3,6) };
        var city = new Item { Kind = Kind.Stamp, Asset = "zh-city", Points = [new(128,128)] };
        var s = Start(city, paint);
        Assert.Empty(s.Layer.Ground);
        s.Select([paint]);
        Assert.True(s.IntegratePaint());
        Assert.Empty(s.Selected);
        var converted = Assert.Single(s.Layer.Ground);
        Assert.Equal(paint.Id, converted.Id);
        Assert.Same(paint.Points, converted.Points);
        Assert.Same(paint.Pressure, converted.Pressure);
        Assert.Equal(paint.TextureOffset, converted.TextureOffset);
        Assert.Equal(.8f, converted.TextureScale);
        Assert.Equal(14, converted.Angle);
        Assert.Same(city, Assert.Single(s.Layer.Items));
        Assert.Equal(1, s.UndoCount);
        s.Undo();
        Assert.Same(paint, s.Layer.Items[1]);
        Assert.Empty(s.Layer.Ground);
        s.Redo();
        Assert.False(s.IntegratePaint());
        AtlasFile.Validate(s.Document);
    }

    [Fact]
    public void LegacyConversionRefusesChangesToProtectedOrMaskedObjects()
    {
        var mark = Brush();
        var city = new Item { Kind = Kind.Stamp, Asset = "zh-city", Points = [new(128,128)] };
        var s = Start(city, mark, mark with { Id = Guid.NewGuid(), Kind = Kind.Erase });
        Assert.False(s.IntegratePaint());
        Assert.Equal(GroundConversion.Overlap, s.CheckGroundConversion());
        Assert.False(Start(mark with { Locked = true }).IntegratePaint());
        Assert.False(Start(mark with { Asset = "retired" }).IntegratePaint());
        Assert.False(Start(mark with { Size = 0, Points = [new(2,2),new(2,2),new(2,2)] }).IntegratePaint());
        Assert.False(Start(mark with { Group = Guid.NewGuid() }).IntegratePaint());
        s = Start(mark); s.Layer.Blend = Blend.Multiply; Assert.False(s.IntegratePaint());
        Assert.Equal(0, s.UndoCount);
    }

    [Fact]
    public void PaintedGroundFollowsTheCanvasAndResizingKeepsTheSource()
    {
        var s = Start(); s.PaintGround(Brush());
        var scaled = MapSize.Resize(s.Document, 1024, 1024, ResizeKind.Uniform);
        var offset = MapSize.Resize(s.Document, 712, 512, ResizeKind.Canvas);
        Assert.Equal(new Pt(256,256), scaled.Layers[0].Ground.Single().Points[0]);
        Assert.Equal(80, scaled.Layers[0].Ground.Single().Size);
        Assert.Equal(new Pt(228,128), offset.Layers[0].Ground.Single().Points[0]);
        Assert.Equal(new Pt(128,128), s.Layer.Ground.Single().Points[0]);
    }

    [Fact]
    public void ProceduralClimateUsesGroundInsteadOfMovablePaint()
    {
        var m = Generator.Generate("Test", 960, 640, 42);
        Assert.NotEmpty(m.Layers.SelectMany(l => l.Ground));
        Assert.DoesNotContain(m.Layers.SelectMany(l => l.Items), i => i.Kind == Kind.Paint);
        AtlasFile.Validate(m);
    }
}
