using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class WorkflowTests
{
    [Fact]
    public void PathSpacingIsCenteredAndOrientationIsTangent()
    {
        var path = new Item { Kind = Kind.Road, Points = [new(100, 10), new(100, 115)], Secret = true };
        var stamp = new Item { Kind = Kind.Stamp, Asset = "zh-village", Angle = 5, Size = 20 };
        var placed = PathStamps.Place(path, stamp, 20, true);
        Assert.Equal(6, placed.Length);
        Assert.Single(placed.Select(i => i.Group).Distinct());
        Assert.Equal(6, placed.Select(i => i.Id).Distinct().Count());
        for (int i = 0; i < placed.Length; i++)
        {
            Assert.True(placed[i].Secret);
            Assert.Equal(95f, placed[i].Angle, 2);
            Assert.Equal(12.5f + i * 20f, placed[i].Points[0].Y, 2);
        }
        Assert.Equal(5f, PathStamps.Place(path, stamp, 200, false).Single().Angle);
        Assert.Throws<ArgumentException>(() => PathStamps.Place(path, stamp, 0, true));
    }

    [Fact]
    public void CopiedItemsRemainSecretOutsideTheirLayer()
    {
        var item = new Item { Kind = Kind.Stamp, Asset = "zh-village", Points = [new(50, 50)] };
        var map = new Map();
        map.Layers[0].Items.Add(item); map.Layers.Add(new Layer());
        var vm = new Session(); vm.Open(map); vm.Current = 0; vm.Layer.Secret = true;
        vm.Select([item]); vm.Copy(); vm.Current = 1; vm.Paste();
        Assert.True(vm.Layer.Items.Single().Secret);
        vm.Current = 0; vm.Layer.Secret = false;
        map.World.Add(new("Empire", "A", "", new Pt(50, 50), true, 0));
        map.Campaign.Subjects.Add(item.Id, 0);
        vm.Select([item]); vm.Copy(); vm.Current = 1; vm.Paste();
        Assert.Equal(2, vm.Layer.Items.Count);
        Assert.Empty(WorldAtlas.Project(map, true).Layers.SelectMany(l => l.Items));
    }

    [Fact]
    public void PreparedDragSkipsLockedItemsPreservesUndoAndRejectsStalePositions()
    {
        var a = new Item { Kind = Kind.Land, Points = [new(10, 20)] };
        var b = a with { Id = Guid.NewGuid(), Locked = true };
        var vm = new Session(); vm.Layer.Items.AddRange([a, b]); vm.Select([a, b]);
        var batch = vm.PrepareMove();
        Assert.True(batch.Apply(new(5, 3)));
        Assert.Same(b, vm.Layer.Items[1]);
        Assert.Equal(new Pt(15, 23), vm.Layer.Items[0].Points[0]);
        vm.Undo();
        Assert.Same(a, vm.Layer.Items[0]);
        Assert.False(batch.Apply(new(5, 3)));
        vm.Select([a]);
        var other = vm.PrepareMove();
        vm.Transform(i => i with { Size = 40 });
        Assert.False(other.Apply(new(1, 1)));
    }
    [Fact]
    public void CustomBrushFollowsHistoryAndChecksImportedTextures()
    {
        var vm = new Session(); vm.Open(new Map());
        var brush = new BrushPreset("Fen", Kind.Paint, "swamp", "#7B6882", 100, .5f, .25f, 0, 30, Clip.Water, true);
        vm.Edit(() => vm.Document.Brushes.Add(brush)); AtlasFile.Validate(vm.Document);
        vm.Undo(); Assert.Empty(vm.Document.Brushes);
        vm.Redo(); Assert.Equal(brush, vm.Document.Brushes.Single());
        vm.Document.Brushes[0] = brush with { Texture = "u-missing" };
        Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(vm.Document));
    }
}
