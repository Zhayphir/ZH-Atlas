using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class DivisionEditTests
{
    static Pt[] Box(int left, int right) => [new(left, 20), new(right, 20), new(right, 136), new(left, 136)];
    static Item Border(int x = 208) => new()
    {
        Kind = Kind.Border, Style = PathStyle.Frontier, Clip = Clip.Land,
        Smooth = false, Size = 4, Points = [new(x, 20), new(x, 136)]
    };

    static Pt[][] Parts() => [Box(16, 208), Box(208, 288)];

    static Session Start(bool linked = true)
    {
        var edge = Border(16);
        var province = new Item
        {
            Kind = Kind.Region, Style = PathStyle.Province, Clip = Clip.Land, Smooth = false,
            Text = "Orme", Color = "#28647A", FillOpacity = .31f, Points = Box(16, 288),
            BorderIds = linked ? [edge.Id] : null, Detached = !linked
        };
        var label = new Item { Kind = Kind.Text, Text = "Cap", Points = [new(35, 90)] };
        var map = new Map
        {
            Width = 320, Height = 160,
            World = [new("Royaume", "Orme", "", new(36, 60), false, 100)],
            Layers = [new() { Items = [province, label] }]
        };
        if (linked) map.Layers[0].Items.Insert(1, edge);
        map.Campaign.Subjects[province.Id] = 0;
        AtlasFile.Validate(map);
        var s = new Session();
        s.Open(map);
        s.Select([province]);
        return s;
    }

    static Item Get(Session s, Guid id) => s.Layer.Items.Single(i => i.Id == id);

    static Item Divide(Session s, Item source, Item cut, bool keepSmall = false, bool privateGround = false)
    {
        Assert.True(s.CanDivide(source));
        Assert.True(s.Divide(source, cut, Parts(), "  Est  ", "#8A4F38", keepSmall, privateGround));
        AtlasFile.Validate(s.Document);
        return Assert.Single(s.Selection);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DivideAndReunitePreserveOwnershipIdentityStyleAndUndoInOneStep(bool keepSmall)
    {
        var s = Start();
        var source = Assert.Single(s.Selection);
        var cut = Border();
        var created = Divide(s, source, cut, keepSmall);
        var retained = Get(s, source.Id);
        Assert.NotEqual(source.Id, created.Id);
        Assert.Equal(source.Text, retained.Text);
        Assert.Equal(source.Color, retained.Color);
        Assert.Equal("Est", created.Text);
        Assert.Equal("#8A4F38", created.Color);
        Assert.Equal(Parts()[keepSmall ? 1 : 0], retained.Points);
        Assert.Equal(Parts()[keepSmall ? 0 : 1], created.Points);
        Assert.Equal(Box(16, 288), source.Points);
        foreach (var i in new[] { retained, created })
        {
            Assert.Equal(source.FillOpacity, i.FillOpacity);
            Assert.Equal(source.Style, i.Style);
            Assert.False(i.Detached);
            Assert.Equal(new[] { cut.Id, source.BorderIds![0] }, i.BorderIds);
            Assert.Equal(source.Points, Assert.Single(i.SplitOutlines!));
            Assert.True(s.CanReunite(i));
        }
        Assert.Equal(3, s.Document.Campaign.Subjects.Count);
        foreach (var id in new[] { retained.Id, created.Id, cut.Id })
            Assert.Equal(0, s.Document.Campaign.Subjects[id]);
        Assert.Equal(Kind.Border, Get(s, cut.Id).Kind);
        Assert.Equal(cut.Id, s.Layer.Items[^2].Id);
        Assert.Equal(Kind.Text, s.Layer.Items[^1].Kind);
        Assert.Equal(1, s.UndoCount);
        s.Undo();
        AtlasFile.Validate(s.Document);
        Assert.Same(source, Get(s, source.Id));
        Assert.Single(s.Document.Campaign.Subjects);
        Assert.DoesNotContain(s.Layer.Items, i => i.Id == cut.Id || i.Id == created.Id);
        Assert.Equal(1, s.RedoCount);
        s.Redo();
        AtlasFile.Validate(s.Document);
        Assert.Equal(3, s.Document.Campaign.Subjects.Count);
        Assert.True(s.Reunite(Get(s, source.Id)));
        AtlasFile.Validate(s.Document);
        var restored = Assert.Single(s.Selection);
        Assert.Equal(source.Id, restored.Id);
        Assert.Equal(source.Color, restored.Color);
        Assert.Equal(source.Points, restored.Points);
        Assert.Equal(source.BorderIds, restored.BorderIds);
        Assert.False(restored.Detached);
        Assert.Null(restored.SplitOutlines);
        Assert.False(s.CanReunite(restored));
        Assert.Equal(source.Id, Assert.Single(s.Document.Campaign.Subjects).Key);
        Assert.Equal(2, s.UndoCount);
        s.Undo();
        AtlasFile.Validate(s.Document);
        Assert.True(s.CanReunite(Get(s, created.Id)));
        Assert.Equal(3, s.Document.Campaign.Subjects.Count);
        s.Redo();
        AtlasFile.Validate(s.Document);
        Assert.Equal(source.Points, Get(s, source.Id).Points);
        Assert.Single(s.Document.Campaign.Subjects);
    }

    [Fact]
    public void InnerSplitMustBeReunitedBeforeItsParentAndChosenSiblingKeepsItsOwnStyle()
    {
        var s = Start(linked: false);
        var origin = Assert.Single(s.Selection);
        var outer = Border();
        var east = Divide(s, origin, outer);
        var west = Get(s, origin.Id);
        var inner = Border(140);
        Assert.True(s.Divide(west, inner, [Box(16, 140), Box(140, 208)], "Centre", "#A15D48"));
        AtlasFile.Validate(s.Document);
        var middle = Assert.Single(s.Selection);
        Assert.Equal(new[] { inner.Id, outer.Id }, middle.BorderIds);
        Assert.Equal(west.Points, middle.SplitOutlines![0]);
        Assert.Equal(origin.Points, middle.SplitOutlines[1]);
        Assert.Equal(5, s.Document.Campaign.Subjects.Count);
        Assert.False(s.CanReunite(east));
        Assert.False(s.Reunite(east));
        Assert.False(s.Reunite(west));
        Assert.Equal(2, s.UndoCount);
        Assert.True(s.Reunite(middle));
        AtlasFile.Validate(s.Document);
        var joined = Assert.Single(s.Selection);
        Assert.Equal(middle.Id, joined.Id);
        Assert.Equal(middle.Color, joined.Color);
        Assert.Equal(west.Points, joined.Points);
        Assert.Equal(outer.Id, Assert.Single(joined.BorderIds!));
        Assert.Equal(origin.Points, Assert.Single(joined.SplitOutlines!));
        Assert.Equal(3, s.Document.Campaign.Subjects.Count);
        Assert.True(s.CanReunite(east));
        Assert.True(s.Reunite(east));
        AtlasFile.Validate(s.Document);
        var result = Assert.Single(s.Selection);
        Assert.Equal(east.Id, result.Id);
        Assert.Equal(east.Text, result.Text);
        Assert.Equal(origin.Points, result.Points);
        Assert.Null(result.BorderIds);
        Assert.Null(result.SplitOutlines);
        Assert.True(result.Detached);
        Assert.Equal(east.Id, Assert.Single(s.Document.Campaign.Subjects).Key);
    }

    [Theory]
    [InlineData("public")]
    [InlineData("parent")]
    [InlineData("layer")]
    [InlineData("province")]
    [InlineData("world")]
    [InlineData("ground")]
    [InlineData("divider")]
    public void OnlyTheGameMasterCanSeePrivateGeometryAndPlayersNeverGetAncestorArrays(string reason)
    {
        var s = Start();
        var items = s.Layer.Items;
        var cut = Border();
        switch (reason)
        {
            case "parent": items[1] = items[1] with { Secret = true }; break;
            case "layer": s.Layer.Secret = true; break;
            case "province": items[0] = items[0] with { Secret = true }; break;
            case "world": s.Document.World[0] = s.Document.World[0] with { Secret = true }; break;
            case "divider": cut = cut with { Secret = true }; break;
        }
        var source = items[0];
        var created = Divide(s, source, cut, privateGround: reason == "ground");
        bool hidden = reason != "public";
        var gm = WorldAtlas.Project(s.Document, false).Layers.SelectMany(l => l.Items).ToList();
        var players = WorldAtlas.Project(s.Document, true).Layers.SelectMany(l => l.Items).ToList();
        foreach (var id in new[] { source.Id, created.Id, cut.Id })
        {
            Assert.Equal(hidden, Get(s, id).Secret);
            Assert.Contains(gm, i => i.Id == id);
            Assert.Equal(!hidden, players.Any(i => i.Id == id));
        }
        Assert.All(players, i => Assert.Null(i.SplitOutlines));
        Assert.All(gm.Where(i => i.Kind == Kind.Region), i => Assert.NotNull(i.SplitOutlines));
        s.Copy();
        s.Paste();
        var copy = Assert.Single(s.Selection);
        Assert.NotEqual(created.Id, copy.Id);
        Assert.Equal(hidden, copy.Secret);
        Assert.True(copy.Detached);
        Assert.Null(copy.BorderIds);
        Assert.Null(copy.SplitOutlines);
        Assert.False(s.CanReunite(copy));
        Assert.True(s.Reunite(created));
        var restored = Assert.Single(s.Selection);
        Assert.Equal(hidden, restored.Secret);
        AtlasFile.Validate(s.Document);
    }

    [Fact]
    public void DeletingAPrivateDividerDetachesBothChildrenAndUndoRestoresTheirLinks()
    {
        var s = Start();
        var original = Assert.Single(s.Selection);
        var cut = Border();
        var created = Divide(s, original, cut);
        s.Select([Get(s, cut.Id)]);
        s.Transform(i => i with { Secret = true });
        Assert.True(WorldAtlas.Restricted(s.Document, created));
        s.Delete();
        AtlasFile.Validate(s.Document);
        foreach (var id in new[] { original.Id, created.Id })
        {
            var detached = Get(s, id);
            Assert.True(detached.Detached);
            Assert.True(detached.Secret);
            Assert.Null(detached.BorderIds);
            Assert.Null(detached.SplitOutlines);
            Assert.False(s.CanReunite(detached));
        }
        s.Undo();
        AtlasFile.Validate(s.Document);
        Assert.True(s.CanReunite(Get(s, original.Id)));
        Assert.True(Get(s, cut.Id).Secret);
        Assert.True(s.Reunite(Get(s, original.Id)));
        Assert.True(Assert.Single(s.Selection).Secret);
    }

    [Theory]
    [InlineData("outdated")]
    [InlineData("locked-source")]
    [InlineData("locked-layer")]
    [InlineData("hidden-layer")]
    [InlineData("water-layer")]
    [InlineData("smooth")]
    [InlineData("water")]
    [InlineData("degenerate")]
    public void IneligibleSourcesCannotCommitOrDiscardRedo(string reason)
    {
        var s = Start();
        s.Transform(i => i with { Text = "Other" });
        s.Undo();
        var source = s.Layer.Items[0];
        switch (reason)
        {
            case "outdated": s.Layer.Items[0] = source with { Text = "New" }; break;
            case "locked-source": source = s.Layer.Items[0] = source with { Locked = true }; break;
            case "locked-layer": s.Layer.Locked = true; break;
            case "hidden-layer": s.Layer.Visible = false; break;
            case "water-layer": s.Layer.Clip = Clip.Water; break;
            case "smooth": source = s.Layer.Items[0] = source with { Smooth = true }; break;
            case "water": source = s.Layer.Items[0] = source with { Clip = Clip.Water }; break;
            case "degenerate": source = s.Layer.Items[0] = source with { Points = [new(1, 1), new(1, 1), new(1, 1)] }; break;
        }
        Assert.False(s.CanDivide(source));
        Assert.False(s.Divide(source, Border(), Parts(), "Est", "#AAAAAA"));
        Assert.Equal(0, s.UndoCount);
        Assert.Equal(1, s.RedoCount);
        Assert.Single(s.Document.Campaign.Subjects);
        Assert.Equal(3, s.Layer.Items.Count);
    }

    [Fact]
    public void InvalidDividerIdentifiersAndMalformedPiecesNeverCommitAnUnsavableProject()
    {
        var s = Start();
        var source = Assert.Single(s.Selection);
        var cut = Border();
        void Reject(Item line, Pt[][] pieces)
        {
            Assert.False(s.Divide(source, line, pieces, "Est", "#AAAAAA"));
            Assert.Equal(0, s.UndoCount);
            Assert.False(s.Dirty);
            Assert.Same(source, Assert.Single(s.Selection));
            AtlasFile.Validate(s.Document);
        }
        Reject(cut with { Id = Guid.Empty }, Parts());
        Reject(cut with { Id = source.Id }, Parts());
        Reject(cut with { Id = s.Layer.Id }, Parts());
        Reject(cut with { Points = [new(208, 20), new(208, float.NaN)] }, Parts());
        Reject(cut with { Points = [new(208, 20), new(208, 20)] }, Parts());
        Reject(cut with { Clip = Clip.None }, Parts());
        Reject(cut, [Box(16, 208)]);
        Reject(cut, [Box(16, 208), [new(208, 20), new(288, 20), new(208, 20)]]);
        Reject(cut, [Box(16, 208), Box(208, 131073)]);
        Reject(cut, [[new(16, 20), new(float.NaN, 20), new(208, 136)], Box(208, 288)]);
    }

    [Theory]
    [InlineData("manual-region")]
    [InlineData("other-layer")]
    [InlineData("locked-divider")]
    [InlineData("locked-source")]
    [InlineData("locked-sibling")]
    [InlineData("newer")]
    [InlineData("group")]
    [InlineData("subject")]
    [InlineData("initial-border")]
    [InlineData("layer")]
    public void ReuniteRefusesOtherDependentsProtectedObjectsAndStaleReferences(string reason)
    {
        var s = Start();
        var original = Assert.Single(s.Selection);
        var cut = Border();
        var target = Divide(s, original, cut);
        var items = s.Layer.Items;
        int divider = items.FindIndex(i => i.Id == cut.Id);
        int child = items.IndexOf(target);
        switch (reason)
        {
            case "other-layer":
            case "manual-region":
                var manual = new Item
                {
                    Kind = Kind.Region, Clip = Clip.Land, Smooth = false,
                    BorderIds = [cut.Id], Points = Box(100, 208)
                };
                if (reason == "other-layer") s.Document.Layers.Add(new() { Items = [manual] });
                else items.Add(manual);
                break;
            case "locked-divider": items[divider] = items[divider] with { Locked = true }; break;
            case "locked-source": target = items[child] = target with { Locked = true }; break;
            case "locked-sibling": items[0] = items[0] with { Locked = true }; break;
            case "newer": items[child] = target with { Text = "New" }; break;
            case "group": items[divider] = items[divider] with { Group = Guid.NewGuid() }; break;
            case "subject": s.Document.Campaign.Subjects.Remove(cut.Id); break;
            case "initial-border": s.Document.Campaign.InitialBorders.Add(cut.Id); break;
            case "layer": s.Layer.Locked = true; break;
        }
        AtlasFile.Validate(s.Document);
        int count = items.Count;
        Assert.False(s.CanReunite(target));
        Assert.False(s.Reunite(target));
        Assert.Equal(count, items.Count);
        Assert.Equal(1, s.UndoCount);
        Assert.Contains(items, i => i.Id == cut.Id);
    }
}
