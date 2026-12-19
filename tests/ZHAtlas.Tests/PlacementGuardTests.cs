using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class PlacementGuardTests
{
    static Item Track(Kind kind = Kind.Road) => new()
    {
        Kind = kind, Clip = Clip.Land, Size = 4,
        Style = kind == Kind.Road ? PathStyle.Railway : PathStyle.Classic,
        Points = [new(8, 16), new(110, 16)]
    };

    static Item Marker(Guid? group = null) => new()
    {
        Kind = Kind.Stamp, Group = group, Asset = "zh-peak", Points = [new(12, 10)]
    };

    static Session Start(params Item[] items)
    {
        var session = new Session();
        session.Open(new Map { Layers = [new() { Items = [.. items] }] });
        session.Select(items);
        return session;
    }

    // Test rejection with both stacks populated. Also check the redo contents,
    // since an unchanged count alone does not guarantee a preserved future.
    static void RejectWithHistory(Session session, Action attempt)
    {
        session.Edit(() => session.Document.Name = "before");
        session.Edit(() => session.Document.Name = "after");
        session.Undo();
        session.Select(session.Layer.Items);
        session.Dirty = false;
        var map = session.Document;
        var items = session.Layer.Items.ToArray();
        int events = 0;
        session.Changed += () => events++;

        attempt();

        Assert.Same(map, session.Document);
        Assert.Equal("before", session.Document.Name);
        Assert.Equal(0, events);
        Assert.False(session.Dirty);
        Assert.Equal(1, session.UndoCount);
        Assert.Equal(1, session.RedoCount);
        Assert.Equal(items.Length, session.Layer.Items.Count);
        Assert.True(session.Selected.SetEquals(items.Select(i => i.Id)));
        for (int n = 0; n < items.Length; n++) Assert.Same(items[n], session.Layer.Items[n]);
        session.Redo();
        Assert.Equal("after", session.Document.Name);
        Assert.Equal(2, session.UndoCount);
        session.Undo();
        Assert.Equal("before", session.Document.Name);
    }

    static bool Canal(Pt p) => p.Y < 25 || p.X is < 63 or >= 64;

    [Fact]
    public void RejectedMovePreservesBothHistoryStacksAndDoesNotMoveTheOtherMembers()
    {
        Guid group = Guid.NewGuid();
        var marker = Marker(group);
        var rail = Track() with { Group = group };
        var s = Start(marker, rail);
        Item? checkedItem = null;
        s.PlacementAllowed = candidate => LandPaths.OnLand(checkedItem = candidate, Canal);
        RejectWithHistory(s, () =>
        {
            var move = s.PrepareMove();
            Assert.False(move.Apply(new(0, 20)));
            Assert.Same(marker, move.Items[0]);
            Assert.Same(rail, move.Items[1]);
        });
        Assert.NotNull(checkedItem);
        Assert.Equal(rail.Id, checkedItem.Id);
        Assert.Equal(new Pt(8, 36), checkedItem.Points[0]);
        Assert.All(checkedItem.Points, p => Assert.True(Canal(p)));
    }

    [Fact]
    public void FailedDragCanBeRetriedAndMovesOnlyUnlockedGroupMembersOnce()
    {
        Guid group = Guid.NewGuid();
        var marker = Marker(group);
        var locked = Track(Kind.Border) with { Group = group, Locked = true };
        var river = Curves.Manual(Track(Kind.River)) with { Group = group };
        var s = Start(marker, locked, river);
        s.Select([river]);
        int checks = 0;
        s.PlacementAllowed = item =>
        {
            Assert.Equal(river.Id, item.Id);
            checks++;
            return LandPaths.OnLand(item, Canal);
        };
        var drag = s.PrepareMove();
        Assert.False(drag.Apply(new(0, 20)));
        Assert.True(drag.Apply(new(2, 4)));
        Assert.Equal(2, checks);
        Assert.Equal(1, s.UndoCount);
        Assert.Equal(new Pt(14, 14), s.Layer.Items[0].Points[0]);
        Assert.Same(locked, s.Layer.Items[1]);
        var moved = s.Layer.Items[2];
        Assert.Equal(new Pt(10, 20), moved.Points[0]);
        Assert.Equal(river.HandlesOut![0] + new Pt(2, 4), moved.HandlesOut![0]);
        Assert.Equal(river.HandlesIn![1] + new Pt(2, 4), moved.HandlesIn![1]);
        s.Undo();
        Assert.Same(marker, s.Layer.Items[0]);
        Assert.Same(river, s.Layer.Items[2]);
        Assert.False(drag.Apply(new(1, 1)));
        s.Redo();
        Assert.Same(moved, s.Layer.Items[2]);
    }

    [Fact]
    public void MovingANodeRejectsTheWholeMixedTransformEvenWithTwoDryEndpoints()
    {
        var marker = Marker();
        var route = Track(Kind.Border);
        var s = Start(marker, route);
        s.PlacementAllowed = candidate => LandPaths.OnLand(candidate, Canal);
        RejectWithHistory(s, () => s.Transform(item => item.Kind == Kind.Stamp
            ? Session.Shift(item, new(10, 0))
            : Curves.Move(item, 1, new(110, 48))));
        Assert.Equal(new Pt(110, 16), route.Points[1]);
        Assert.Equal(new Pt(12, 10), marker.Points[0]);
    }

    [Fact]
    public void EnablingAutomaticSmoothingDoesNotAllowAnOffshoreExcursion()
    {
        var route = Track() with { Smooth = false, Points = [new(0, 0), new(50, 100), new(100, 100)] };
        var s = Start(route);
        s.PlacementAllowed = item => LandPaths.OnLand(item, p => p.Y <= 100);
        Assert.True(s.PlacementAllowed(route));
        Assert.False(s.PlacementAllowed(route with { Smooth = true }));
        RejectWithHistory(s, () => s.Transform(item => item with { Smooth = true }));
        Assert.False(s.Layer.Items[0].Smooth);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, -1)]
    public void ChangingOnlyAnAbsoluteBezierHandleStillChecksTheCurve(int knot, int handle)
    {
        var route = Curves.Manual(Track(Kind.River));
        var s = Start(route);
        s.PlacementAllowed = item => LandPaths.OnLand(item, p => p.Y <= 30);
        Assert.True(s.PlacementAllowed(route));
        var rejected = Curves.Move(route, knot, new(42, 90), handle);
        Assert.Same(route.Points, rejected.Points);
        Assert.False(s.PlacementAllowed(rejected));
        RejectWithHistory(s, () => s.Transform(_ => rejected));
        s.Select([route]);
        s.Transform(item => Curves.Move(item, knot, new(42, 28), handle));
        Assert.NotSame(route, s.Layer.Items[0]);
        Assert.Equal(0, s.RedoCount);
        s.Undo();
        Assert.Same(route, s.Layer.Items[0]);
    }

    [Fact]
    public void PasteChecksTheOffsetClonesAndKeepsTheClipboardAfterAnAtomicRejection()
    {
        Guid group = Guid.NewGuid();
        var marker = Marker(group);
        var route = Curves.Manual(Track()) with { Group = group };
        var s = Start(marker, route);
        s.Copy();
        bool flooded = true;
        s.PlacementAllowed = copy =>
        {
            Assert.NotEqual(route.Id, copy.Id);
            Assert.Equal(new Pt(28, 36), copy.Points[0]);
            Assert.Equal(route.HandlesIn![1] + new Pt(20, 20), copy.HandlesIn![1]);
            return LandPaths.OnLand(copy, p => !flooded || Canal(p));
        };
        RejectWithHistory(s, s.Paste);
        flooded = false;
        s.Paste();
        Assert.Equal(4, s.Layer.Items.Count);
        var copies = s.Selection.ToArray();
        Assert.Equal(2, copies.Length);
        Assert.NotEqual(marker.Id, copies[0].Id);
        Assert.NotNull(copies[0].Group);
        Assert.NotEqual(group, copies[0].Group);
        Assert.Equal(copies[0].Group, copies[1].Group);
        Assert.Equal(2, s.UndoCount);
        s.Undo();
        Assert.Equal(2, s.Layer.Items.Count);
    }

    [Fact]
    public void LegacyDuplicateBecomesLandBoundWithoutChangingTheOriginal()
    {
        var s = Start(Track() with { Clip = Clip.None });
        s.Copy();
        s.PlacementAllowed = p => LandPaths.OnLand(p, Canal);
        s.Paste();
        Assert.Single(s.Layer.Items);
        Assert.Equal(0, s.UndoCount);
        s.PlacementAllowed = _ => true;
        s.Paste();
        Assert.Equal(Clip.None, s.Layer.Items[0].Clip);
        Assert.Equal(Clip.Land, s.Layer.Items[1].Clip);
    }

    [Fact]
    public void ExistingUnclippedOrWaterPathsStayEditableButEnablingLandMustPass()
    {
        var original = Track() with { Clip = Clip.None };
        var s = Start(original, Track(Kind.River) with { Clip = Clip.Water }, Marker());
        int checks = 0;
        s.PlacementAllowed = item => { checks++; return LandPaths.OnLand(item, Canal); };
        Assert.True(s.PrepareMove().Apply(new(0, 20)));
        Assert.Equal(0, checks);
        s.Transform(i => i.Id == original.Id ? i with { Clip = Clip.Land } : i);
        Assert.Equal(1, checks);
        Assert.Equal(Clip.None, s.Layer.Items[0].Clip);
        Assert.Equal(1, s.UndoCount);
    }

    [Fact]
    public void StylingExistingGeometryDoesNotBlockOnTerrainAndRegionsUseTheSuppliedPolicy()
    {
        var region = Track(Kind.Region) with { Points = [new(2, 4), new(44, 9), new(26, 22)] };
        var s = Start(region);
        int checks = 0;
        s.PlacementAllowed = item => { checks++; return item.Points.Any(p => p.Y < 25); };
        s.Transform(item => item with { Opacity = .35f, Color = "#C6B5DD" });
        Assert.Equal(.35f, s.Layer.Items[0].Opacity);
        Assert.Equal(0, checks);
        Assert.False(s.PrepareMove().Apply(new(0, 30)));
        Assert.True(s.PrepareMove().Apply(new(0, 10)));
        Assert.Equal(2, checks);
    }

    [Fact]
    public void TerrainEditsAndUndoRefreshTheGuardWithoutMutatingCapturedMasks()
    {
        // Odd dimensions cover row padding. The canal intersects only the moved
        // centerline, leaving its endpoints and the original track dry.
        const int width = 129, height = 65;
        var ground = new Item { Kind = Kind.Land, Size = 0, Roughness = 0,
            Points = [new(0, 0), new(width, 0), new(width, height), new(0, height)] };
        var canal = new Item { Kind = Kind.Water, Size = 0, Roughness = 0,
            Points = [new(63, 25), new(64, 25), new(64, 53), new(63, 53)] };
        var rail = Track();
        var vm = new Session();
        vm.Open(new Map { Width = width, Height = height,
            Layers = [new() { Items = [ground] }, new() { Items = [rail] }] });
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new MapRenderer();
        vm.PlacementAllowed = item => LandPaths.OnLand(item, renderer.CaptureLand().Contains);
        LandSurface Redraw()
        {
            renderer.Draw(canvas, vm.Document);
            var mask = renderer.CaptureLand();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var q = new Pt(x + .5f, y + .5f);
                    Assert.Equal(renderer.IsLand(q), mask.Contains(q));
                }
            Assert.False(mask.Contains(new(width, 40)));
            Assert.False(mask.Contains(new(-.5f, 40)));
            Assert.False(mask.Contains(new(5, height)));
            return mask;
        }

        Pt probe = new(63.5f, 36);
        Pt delta = new(0, 20);
        var before = Redraw();
        Assert.True(before.Contains(probe));
        Assert.True(vm.PlacementAllowed(Session.Shift(rail, delta)));
        vm.Edit(() => vm.Document.Layers[0].Items.Add(canal));
        var flooded = Redraw();
        Assert.False(flooded.Contains(probe));
        Assert.True(before.Contains(probe));
        Assert.False(LandPaths.OnLand(Session.Shift(rail, delta), renderer.IsLand));
        vm.Select([rail]);
        Assert.False(vm.PrepareMove().Apply(delta));
        Assert.Equal(1, vm.UndoCount);
        Assert.Same(rail, vm.Layer.Items[0]);
        vm.Undo();
        var restored = Redraw();
        Assert.True(restored.Contains(probe));
        Assert.False(flooded.Contains(probe));
        Assert.Equal(1, vm.RedoCount);
        vm.Select([rail]);
        Assert.True(vm.PrepareMove().Apply(delta));
        Assert.Equal(0, vm.RedoCount);
        Assert.Equal(rail.Points[0] + delta, vm.Layer.Items[0].Points[0]);
    }
}
