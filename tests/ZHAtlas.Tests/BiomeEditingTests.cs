using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class BiomeEditingTests
{
    static readonly BiomeDefinition Variant = new("bio-mire", "Brume", "swamp", BiomeDecor.Marsh);
    static Item Stroke() => new() { Kind = Kind.Biome, Asset = Variant.Id, Clip = Clip.Land, Points = [new(85, 72)] };

    [Fact]
    public void VariantIsIndependentAndUndoable()
    {
        var session = new Session();
        var initial = session.Document.Biomes.ToArray();
        Assert.True(session.SaveBiome(Variant, true));
        Assert.True(session.PaintBiome(Stroke()));
        var stroke = Assert.Single(session.Layer.Ground);
        Assert.Empty(session.Layer.Items);
        var next = Variant with { Density = .9f, Texture = "forest" };
        Assert.True(session.SaveBiome(next, false));
        Assert.Same(stroke, Assert.Single(session.Layer.Ground));
        Assert.Equal(initial.Append(next), session.Document.Biomes);
        session.Undo();
        Assert.Equal(Variant, session.Document.Biomes.Last());
        session.Redo();
        Assert.Equal(next, session.Document.Biomes.Last());
        Assert.False(session.RemoveBiome(next.Id));
        session.Edit(session.Layer.Ground.Clear);
        Assert.True(session.RemoveBiome(next.Id));
        Assert.Equal(initial, session.Document.Biomes);
        session.Undo(); session.Undo();
        Assert.Equal(1, session.BiomeUseCount(Variant.Id));
    }

    [Fact]
    public void LayerAndObjectLocksProtectSharedDefinitions()
    {
        var session = new Session();
        session.SaveBiome(Variant, true);
        session.PaintBiome(Stroke());
        var original = session.Layer;
        session.Document.Layers.Add(new Layer());
        session.Current = 1;
        original.Locked = true;
        Assert.False(session.SaveBiome(Variant with { Name = "Edited" }, false));
        original.Locked = false;
        Assert.True(session.CanEditBiome(Variant.Id));
        original.Items.Add(Stroke() with { Locked = true });
        Assert.Equal(2, session.BiomeUseCount(Variant.Id));
        Assert.False(session.CanEditBiome(Variant.Id));
        Assert.False(session.SaveBiome(Variant with { Density = 0 }, false));
        Assert.Equal(2, session.UndoCount);
    }

    [Fact]
    public void PasteAfterUndoOfDefinitionCannotCreateDanglingReference()
    {
        var session = new Session();
        session.SaveBiome(Variant, true);
        // Simulate a legacy, explicitly selectable object.
        session.Edit(() => session.Layer.Items.Add(Stroke()));
        session.Select(session.Layer.Items); session.Copy();
        session.Undo(); session.Undo(); session.Paste();
        Assert.Empty(session.Layer.Items);
        Assert.Equal(0, session.UndoCount);
    }

    [Fact]
    public void BiomesAndPaintUseStrokeOrderBeneathTheRoad()
    {
        var session = new Session();
        session.SaveBiome(Variant, true);
        session.Layer.Items.Add(new Item { Kind = Kind.Road, Points = [new(5, 4), new(13, 14)] });
        session.SelectObjects(session.Layer.Items);
        var paint = new Item { Kind = Kind.Paint, Asset = "sand", NaturalEdge = .6f, Points = [new(1, 2)] };
        Assert.True(session.PaintGround(paint));
        Assert.True(session.PaintBiome(Stroke()));
        Assert.True(session.PaintGround(paint with { Id = Guid.NewGuid(), Asset = "forest" }));
        Assert.Equal(new[] { Kind.Paint, Kind.Biome, Kind.Paint }, session.Layer.Ground.Select(i => i.Kind));
        Assert.Equal(.6f, session.Layer.Ground[0].NaturalEdge);
        Assert.Equal(Kind.Road, Assert.Single(session.Layer.Items).Kind);
        Assert.Same(session.Layer.Items[0], Assert.Single(session.Selection));
        AtlasFile.Validate(session.Document);
    }

    [Fact]
    public void GroundBiomeUsesDefinitionSettingsAndAcceptsLocalEraser()
    {
        var s = new Session();
        s.SaveBiome(Variant, true);
        var brush = Stroke() with { Secret = true, Opacity = .72f, Angle = 15, TextureOffset = new(33, 2),
            TextureScale = 3, NaturalEdge = .66f, Group = Guid.NewGuid(), Text = "Not an object" };
        Assert.True(s.PaintBiome(brush));
        var mark = Assert.Single(s.Layer.Ground);
        Assert.Equal(new Item { Kind = Kind.Biome, Id = brush.Id, Points = brush.Points, Asset = Variant.Id,
            Secret = true, Clip = Clip.Land, Opacity = .72f }, mark);
        var erase = new Item { Kind = Kind.Erase, NaturalEdge = .2f, Points = [new(85, 72)] };
        Assert.False(s.PaintGround(erase with { Clip = Clip.Water }));
        Assert.True(s.PaintGround(erase));
        Assert.Equal(.2f, s.Layer.Ground[1].NaturalEdge);
        Assert.Empty(s.Layer.Items);
        AtlasFile.Validate(s.Document);
        s.Undo();
        Assert.Same(mark, Assert.Single(s.Layer.Ground));
        s.Undo();
        Assert.Empty(s.Layer.Ground);
        s.Redo();
        s.Redo();
        Assert.Equal(new[] { Kind.Biome, Kind.Erase }, s.Layer.Ground.Select(i => i.Kind));
        s.Document.Layers.Add(new Layer());
        s.Current++;
        Assert.False(s.PaintGround(erase));
    }

    [Fact]
    public void MixedLegacyGroupOnlyIncludesBiomesWhenSelectedExplicitly()
    {
        var s = new Session();
        s.SaveBiome(Variant, true);
        Guid group = Guid.NewGuid();
        var legacy = Stroke() with { Group = group };
        var tree = new Item { Kind = Kind.Stamp, Asset = "zh-fir", Group = group, Points = [new(30, 50)] };
        s.Layer.Items.AddRange([legacy, tree]);
        Assert.False(Session.IsCanvasObject(legacy));
        s.SelectObjects([legacy]);
        Assert.Empty(s.Selected);
        s.SelectObjects([tree]);
        Assert.Same(tree, Assert.Single(s.Selection));
        s.Select([legacy]);
        Assert.Equal(new[] { legacy, tree }, s.Selection);
        Assert.Equal(GroundConversion.Grouped, s.CheckGroundConversion());
        s.SelectObjects(s.Layer.Items);
        s.Delete();
        Assert.Same(legacy, Assert.Single(s.Layer.Items));
        Assert.False(s.RemoveBiome(Variant.Id));
    }

    [Fact]
    public void IntegratingLegacyMarksReplaysMixedOrderAndKeepsSecrets()
    {
        var s = new Session();
        s.SaveBiome(Variant, true);
        var legacy = Stroke() with { Secret = true, Angle = 47, TextureOffset = new(4, 4), TextureScale = 2 };
        var paint = new Item { Kind = Kind.Paint, Points = [new(120, 85)], Asset = "forest" };
        var erase = new Item { Kind = Kind.Erase, Points = [new(85, 72)], Clip = Clip.Land };
        var road = new Item { Kind = Kind.Road, Points = [new(5, 4), new(13, 14)] };
        s.Layer.Items.AddRange([paint, legacy, erase, road]);
        s.Select([legacy, paint, road]);
        Assert.Equal(GroundConversion.Ready, s.CheckGroundConversion());
        Assert.True(s.IntegratePaint());
        Assert.Equal(new[] { paint.Id, legacy.Id, erase.Id }, s.Layer.Ground.Select(i => i.Id));
        Assert.Same(road, Assert.Single(s.Selection));
        Assert.Same(road, Assert.Single(s.Layer.Items));
        Assert.Equal(1, s.BiomeUseCount(Variant.Id));
        var projected = WorldAtlas.Project(s.Document, true);
        Assert.DoesNotContain(projected.Layers.SelectMany(l => l.Ground), i => i.Kind == Kind.Biome);
        Assert.DoesNotContain(projected.Biomes, b => b.Id == Variant.Id);
        AtlasFile.Validate(s.Document);
        s.Undo();
        Assert.Equal(new[] { paint, legacy, erase, road }, s.Layer.Items);
        Assert.Empty(s.Layer.Ground);
        s.Redo();
        Assert.Equal(GroundConversion.Empty, s.CheckGroundConversion());
    }

    [Fact]
    public void LegacyBiomeConversionHonoursOrderAndSafeguards()
    {
        var s = new Session();
        s.SaveBiome(Variant, true);
        var legacy = Stroke();
        s.Layer.Items.Add(legacy with { Locked = true });
        Assert.Equal(GroundConversion.Locked, s.CheckGroundConversion());
        s.Layer.Items[0] = legacy with { Asset = "bio-unknown" };
        Assert.Equal(GroundConversion.Invalid, s.CheckGroundConversion());
        s.Layer.Items[0] = legacy;
        s.Document.Campaign.Subjects[legacy.Id] = 0;
        Assert.Equal(GroundConversion.Linked, s.CheckGroundConversion());
        s.Document.Campaign.Subjects.Clear();
        s.Layer.Saturation = .7f;
        Assert.Equal(GroundConversion.Effects, s.CheckGroundConversion());
        s.Layer.Saturation = 1;
        s.Layer.Items.Add(new Item { Kind = Kind.Erase, Points = [new(85, 72)] });
        Assert.True(s.PaintBiome(Stroke()));
        Assert.Equal(GroundConversion.Overlap, s.CheckGroundConversion());
        Assert.False(s.IntegratePaint());
        Assert.Equal(2, s.UndoCount);
        s.Layer.SortY = true;
        s.Layer.Items[1] = new Item { Kind = Kind.Paint, Points = [new(1, 30)] };
        Assert.True(s.IntegratePaint());
        Assert.Equal(new[] { Kind.Biome, Kind.Paint, Kind.Biome }, s.Layer.Ground.Select(i => i.Kind));
        Assert.Empty(s.Layer.Items);
        AtlasFile.Validate(s.Document);
    }

    [Fact]
    public void MergeProtectsBiomeEdgesInBothViews()
    {
        var s = new Session();
        s.SaveBiome(Variant, true);
        var lower = s.Layer;
        var upper = new Layer();
        s.Document.Layers.Add(upper);
        lower.Ground.Add(Stroke());
        upper.Ground.Add(Stroke() with { Asset = "bio-forest" });
        Assert.True(s.WouldJoinBiomes(lower, upper));
        var paint = new Item { Kind = Kind.Paint, Points = [new(50, 30)] };
        lower.Ground.Add(paint);
        Assert.False(s.WouldJoinBiomes(lower, upper));
        lower.Ground[1] = paint with { Secret = true };
        Assert.True(s.WouldJoinBiomes(lower, upper));
        lower.Ground.Clear();
        upper.Ground.Clear();
        lower.Items.AddRange([Stroke(), paint]);
        upper.Items.Add(Stroke());
        Assert.True(s.WouldJoinBiomes(lower, upper));
        lower.Items.Add(new Item { Kind = Kind.Erase, Points = [new(2, 4)] });
        Assert.False(s.WouldJoinBiomes(lower, upper));
    }

    [Fact]
    public void InvalidBiomesAndNaturalEdgesDoNotEnterTheJournal()
    {
        var s = new Session();
        s.SaveBiome(Variant, true);
        Assert.False(s.PaintBiome(Stroke() with { Locked = true }));
        Assert.False(s.PaintBiome(Stroke() with { Size = 0 }));
        Assert.False(s.PaintBiome(Stroke() with { Clip = Clip.None }));
        Assert.False(s.PaintBiome(Stroke() with { Opacity = 0 }));
        Assert.False(s.PaintBiome(Stroke() with { Pressure = [.4f] }));
        Assert.False(s.PaintGround(Stroke() with { HandlesIn = [new(1, 2)] }));
        Assert.False(s.PaintGround(new Item { Kind = Kind.Paint, Points = [new(1, 2)], NaturalEdge = float.NaN }));
        s.Layer.Visible = false;
        Assert.False(s.PaintBiome(Stroke()));
        s.Layer.Visible = true;
        s.Layer.Locked = true;
        Assert.False(s.PaintBiome(Stroke()));
        s.Layer.Locked = false;
        s.Layer.Clip = Clip.Water;
        Assert.False(s.PaintBiome(Stroke()));
        Assert.Single(s.Document.Layers);
        Assert.Empty(s.Layer.Ground);
        Assert.Equal(1, s.UndoCount);
    }

    [Fact]
    public void RejectInvalidEditsBeforeHistory()
    {
        var session = new Session();
        Assert.False(session.PaintBiome(Stroke()));
        Assert.False(session.SaveBiome(Variant with { Name = "A\tB" }, true));
        Assert.False(session.SaveBiome(Variant with { Scale = float.NaN }, true));
        Assert.False(session.SaveBiome(Variant with { Id = "bio-../x" }, true));
        Assert.False(session.SaveBiome(Variant with { Density = 2 }, true));
        Assert.False(session.SaveBiome(Variant with { Decoration = (BiomeDecor)45 }, true));
        Assert.False(session.SaveBiome(Variant with { Texture = "xyz" }, true));
        Assert.False(session.SaveBiome(Variant, false));
        Assert.Equal(0, session.UndoCount);
    }
}
