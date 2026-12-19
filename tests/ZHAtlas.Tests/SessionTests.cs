using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;

namespace ZHAtlas.Tests;

public sealed class SessionTests
{
    private static Item Stamp(float x, float y) => new()
    {
        Asset = "pine",
        Kind = Kind.Stamp,
        Size = 10,
        Points = [new(x, y)]
    };

    private static Session Start(params Item[] items)
    {
        var session = new Session();
        session.Open(new() { Layers = [new() { Name = "Forêt", Items = [.. items] }] });
        return session;
    }

    [Fact]
    public void CompletedGestureIsOneUndoStepAndNewEditsDropRedo()
    {
        var session = Start(Stamp(10, 20));
        int notifications = 0;
        session.Changed += () => notifications++;
        session.Select(session.Layer.Items);
        session.Begin();
        for (int i = 0; i < 100; i++) session.Replace(item => Session.Shift(item, new(1, 0)));
        session.Commit();
        Assert.Equal(1, session.UndoCount);
        Assert.True(session.Dirty);
        Assert.Equal(new Pt(110, 20), session.Layer.Items[0].Points[0]);
        session.UndoCommand.Execute(null);
        Assert.Equal(new Pt(10, 20), session.Layer.Items[0].Points[0]);
        Assert.Empty(session.Selection);
        session.RedoCommand.Execute(null);
        Assert.Equal(new Pt(110, 20), session.Layer.Items[0].Points[0]);
        session.Undo();
        session.Edit(() => session.Layer.Name = "Verdure");
        Assert.Equal(0, session.RedoCount);
        Assert.Equal(5, notifications);
    }

    [Fact]
    public void FailedEditRestoresDocumentAndCurrentLayer()
    {
        var session = Start();
        var original = session.Layer.Id;
        Assert.Throws<InvalidOperationException>(() => session.Edit(() =>
        {
            session.Layer.Name = "À annuler";
            session.Document.Layers.Add(new());
            session.Current = 1;
            throw new InvalidOperationException("Interruption de l’opération de test");
        }));
        Assert.False(session.Dirty);
        Assert.Equal(0, session.Current);
        Assert.Equal(original, session.Layer.Id);
        Assert.Equal("Forêt", session.Layer.Name);
        Assert.Single(session.Document.Layers);
        Assert.Equal(0, session.UndoCount);
    }

    [Fact]
    public void OpeningAnotherDocumentClearsSelectionClipboardAndHistory()
    {
        var session = Start(Stamp(0, 0));
        session.Select(session.Layer.Items);
        session.Copy();
        session.Delete();
        session.Open(new() { Layers = [new(), new() { Name = "Route" }] }, "neuf.zhatlas");
        session.Paste();
        Assert.Empty(session.Layer.Items);
        Assert.Empty(session.Selected);
        Assert.Equal("neuf.zhatlas", session.Path);
        Assert.Equal(1, session.Current);
        Assert.False(session.Dirty);
        Assert.Equal(0, session.UndoCount);
        Assert.Equal(0, session.RedoCount);
    }

    [Fact]
    public void LayerChangesTravelWithTheActiveLayer()
    {
        var s = Start(Stamp(30, 45));
        s.Edit(() =>
        {
            s.Layer.Visible = false;
            s.Document.Layers.Add(new() { Name = "Bordures", Opacity = .4f, Blend = Blend.Multiply });
            s.Current++;
        });
        Assert.Equal("Bordures", s.Layer.Name);
        s.Undo();
        Assert.Equal(0, s.Current);
        Assert.True(s.Layer.Visible);
        Assert.Single(s.Layer.Items);
        s.Redo();
        Assert.Equal(1, s.Current);
        Assert.False(s.Document.Layers[0].Visible);
        Assert.Equal(.4f, s.Layer.Opacity);
        Assert.Equal(Blend.Multiply, s.Layer.Blend);
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    public void ProtectedItemsCannotBeTransformedOrRemoved(bool locked, bool visible, bool itemLocked)
    {
        var item = Stamp(20, 20) with { Locked = itemLocked };
        var s = Start(item);
        s.Layer.Locked = locked;
        s.Layer.Visible = visible;
        s.Select([item]);
        s.Arrange(2, 90);
        s.Delete();
        Assert.Equal(item, Assert.Single(s.Layer.Items));
        Assert.Equal(0, s.UndoCount);
    }

    [Fact]
    public void RotationScaleAndMirrorsUseSelectionCenter()
    {
        var s = Start(Stamp(10, 20), Stamp(30, 20));
        s.Select(s.Layer.Items);
        s.Arrange(2, 90, x: true);
        Item a = s.Layer.Items[0], b = s.Layer.Items[1];
        Assert.InRange(a.Points[0].Distance(new(20, 40)), 0f, .0001f);
        Assert.InRange(b.Points[0].Distance(new(20, 0)), 0f, .0001f);
        Assert.True(a.FlipX);
        Assert.False(a.FlipY);
        Assert.Equal(20f, b.Size);
        Assert.Equal(90f, b.Angle);
        s.Undo();
        Assert.Equal(new Pt(10, 20), s.Layer.Items[0].Points[0]);
        Assert.False(s.Layer.Items[0].FlipX);
    }

    [Fact]
    public void PastedGroupsRetainMembershipWithIndependentIds()
    {
        var s = Start(Stamp(1, 2), Stamp(5, 6));
        s.Select(s.Layer.Items);
        s.Group(true);
        var group = s.Layer.Items[0].Group;
        Assert.NotNull(group);
        s.Select([s.Layer.Items[0]]);
        Assert.Equal(2, s.Selected.Count);
        s.Copy();
        s.Paste();
        Assert.Equal(4, s.Layer.Items.Select(i => i.Id).Distinct().Count());
        Assert.Equal(2, s.Selected.Count);
        var copy = s.Layer.Items[2];
        Assert.Equal(new Pt(21, 22), copy.Points[0]);
        Assert.NotEqual(group, copy.Group);
        Assert.Equal(copy.Group, s.Layer.Items[3].Group);
        s.Group(false);
        Assert.All(s.Selection, item => Assert.Null(item.Group));
        s.Delete();
        Assert.Equal(2, s.Layer.Items.Count);
        Assert.All(s.Layer.Items, item => Assert.Equal(group, item.Group));
    }

    [Fact]
    public void AlignmentAndDistributionKeepTheOtherCoordinate()
    {
        var s = Start(Stamp(5, 10), Stamp(11, 34), Stamp(25, 14));
        s.Select(s.Layer.Items);
        s.Align(horizontal: true, distribute: true);
        Assert.Equal(new Pt(15, 34), s.Layer.Items[1].Points[0]);
        s.Align(horizontal: false, distribute: false);
        Assert.All(s.Layer.Items, item => Assert.Equal(22f, item.Points[0].Y));
        Assert.Equal(25f, s.Layer.Items[2].Points[0].X);
    }

    [Fact]
    public void HistoryBudgetDropsOldEntriesAndKeepsRecentEdits()
    {
        var s = Start(new Item { Points = new Pt[70_000] });
        s.BudgetMiB = 1;
        for (int i = 0; i < 6; i++) s.Edit(() => s.Document.Seed = i);
        Assert.Equal(1, s.UndoCount);
        s.Undo();
        Assert.Equal(4, s.Document.Seed);
        s.Undo();
        Assert.Equal(4, s.Document.Seed);
        s.Redo();
        Assert.Equal(5, s.Document.Seed);
    }

    [Fact]
    public void SegmentHitTestingUsesDistanceToFiniteSegments()
    {
        var line = new Item { Kind = Kind.River, Size = 4, Points = [new(0, 0), new(0, 0), new(100, 0)] };
        Assert.True(Session.Hit(line, new(40, 2.5f), 1));
        Assert.False(Session.Hit(line, new(40, 3.5f), 1));
        Assert.False(Session.Hit(line, new(120, 0), 1));
        Assert.True(Session.Hit(line, new(0, 0), 1));
        var label = new Item { Kind = Kind.Text, Text = "Orée du bois", Size = 12, Angle = 90, Points = [new(20, 20)] };
        Assert.True(Session.Hit(label, new(20, 45), 0));
        Assert.False(Session.Hit(label, new(45, 20), 0));
    }

    [Theory]
    [InlineData(GridKind.Square, 17, 23, 20, 20)]
    [InlineData(GridKind.HexPoint, 11, 17, 10, 17.320508f)]
    [InlineData(GridKind.HexFlat, 17, 11, 17.320508f, 10)]
    [InlineData(GridKind.Isometric, 9, 6, 10, 5)]
    public void SnapIsStableForEachGrid(GridKind kind, float x, float y, float expectedX, float expectedY)
    {
        var point = Session.Snap(new(x, y), kind, 20);
        Assert.InRange(point.Distance(new(expectedX, expectedY)), 0f, .001f);
        Assert.Equal(point, Session.Snap(point, kind, 20));
    }
}
