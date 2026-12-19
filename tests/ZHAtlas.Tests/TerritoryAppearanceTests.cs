using System.Text.Json;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Export;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class TerritoryAppearanceTests
{
    static Pt[] Box(int left, int right) => [new(left, 10), new(right, 10), new(right, 145), new(left, 145)];
    static Item Border(int x) => new()
    {
        Kind = Kind.Border, Style = PathStyle.Frontier, Clip = Clip.Land, Smooth = false,
        Points = [new(x, 10), new(x, 145)], Size = 4, Color = "#432311", Opacity = .87f
    };

    static Item Province(int left, int right, params Guid[] links) => new()
    {
        Kind = Kind.Region, Style = PathStyle.Province, Clip = Clip.Land, Smooth = false, Size = 3,
        Color = "#873115", FillOpacity = .35f, Points = Box(left, right), Text = "Rivage",
        BorderIds = links.Length == 0 ? null : links, Detached = links.Length == 0
    };

    static (Session vm, Item left, Item center, Item right, Item west, Item east) Drawing()
    {
        var l = Border(10);
        var c = Border(160) with { Pressure = [.6f, 1f], Group = Guid.NewGuid() };
        var r = Border(310);
        var west = Province(10, 160, c.Id, l.Id);
        var east = Province(160, 310, r.Id, c.Id) with { Secret = true, Color = "#282737", FillOpacity = .2f };
        var map = new Map
        {
            Width = 320, Height = 160,
            Layers =
            [
                new() { Items = [west, l] },
                new() { Items = [c, new() { Kind = Kind.Line, Points = [new(1, 1), new(82, 13)] }] },
                new() { Items = [east, r] }
            ],
            World = [new("Royaume", "Côte", "Registre", new(18, 125), false, 8)]
        };
        map.Campaign.Subjects[west.Id] = 0;
        map.Campaign.Subjects[c.Id] = 0;
        AtlasFile.Validate(map);
        var vm = new Session();
        vm.Open(map);
        vm.Select([east]);
        return (vm, l, c, r, west, east);
    }

    static Item Find(Session vm, Guid id) => vm.Document.Layers.SelectMany(l => l.Items).Single(i => i.Id == id);

    [Fact]
    public void QueriesKeepOnlyDirectReferencesAndPreserveLinkOrder()
    {
        var (vm, left, center, right, west, east) = Drawing();
        Assert.Equal(new[] { west, east }, vm.RelatedTerritories(center));
        Assert.Equal(new[] { west }, vm.RelatedTerritories(left));
        Assert.Equal(new[] { east }, vm.RelatedTerritories(east));
        Assert.Equal(new[] { center }, vm.RelatedBorders(center));
        Assert.Equal(new[] { center, left }, vm.RelatedBorders(west));
        Assert.Equal(new[] { right, center }, vm.RelatedBorders(east));
        var line = vm.Document.Layers[1].Items[1];
        Assert.Empty(vm.RelatedTerritories(line));
        Assert.Empty(vm.RelatedBorders(line));
        Assert.False(vm.CanRestyle(line));
        var detached = Province(60, 90);
        vm.Layer.Items.Add(detached);
        Assert.Empty(vm.RelatedBorders(detached));
        Assert.Same(detached, Assert.Single(vm.RelatedTerritories(detached)));
        Assert.True(vm.CanRestyle(detached));
        vm.Document.Layers[0].Visible = false;
        Assert.Equal(new[] { east }, vm.RelatedTerritories(center));
        Assert.Empty(vm.RelatedBorders(west));
        Assert.False(vm.CanRestyle(left));
        vm.Document.Layers[1].Locked = true;
        Assert.Equal(new[] { right, center }, vm.RelatedBorders(east));
        Assert.False(vm.CanRestyle(center));
        vm.Document.Layers[1].Visible = false;
        Assert.Equal(new[] { right }, vm.RelatedBorders(east));
        Assert.Empty(vm.RelatedTerritories(center));
    }

    [Fact]
    public void DuplicateLinksAreListedOnceAndAMissingReferenceDoesNotChangeTheOrder()
    {
        var (vm, left, center, _, west, _) = Drawing();
        var region = west with { BorderIds = [center.Id, Guid.NewGuid(), center.Id, left.Id] };
        vm.Document.Layers[0].Items[0] = region;
        Assert.Equal(new[] { center, left }, vm.RelatedBorders(region));
        Assert.Same(region, Assert.Single(vm.RelatedTerritories(left)));
        Assert.False(vm.CanRestyle(west));
        Assert.False(vm.CanRestyle(region with { }));
        Assert.Empty(vm.RelatedBorders(west));
        Assert.Empty(vm.RelatedTerritories(center with { }));
    }

    [Fact]
    public void MixedStylesAcrossLayersUseOneEditWithoutRebuildingGeometryOrChangingCampaign()
    {
        var (vm, left, center, right, west, east) = Drawing();
        var original = JsonSerializer.Serialize(vm.Document);
        var campaign = vm.Document.Campaign;
        vm.AdaptTopology = _ => throw new InvalidOperationException("A restyle must not recalculate rings");
        vm.PlacementAllowed = _ => throw new InvalidOperationException("A restyle must not check placement");
        int changed = 0;
        vm.Changed += () => changed++;
        var boundary = center with { Color = "#Cc77A4", Size = 11.5f, Opacity = .45f };
        var sea = west with { Text = "Grève", FillOpacity = .72f, Outline = false, Color = "#A87245", Opacity = .84f, Size = 1 };
        var inland = east with { Text = "Est", FillOpacity = null, Opacity = 0, Size = 0 };
        Assert.True(vm.RestyleTerritory(inland, boundary, sea, left with { }));
        Assert.Equal(1, changed);
        Assert.Equal(1, vm.UndoCount);
        Assert.Equal(2, vm.Current);
        Assert.Same(inland, Assert.Single(vm.Selection));
        Assert.Same(sea, Find(vm, west.Id));
        Assert.Same(boundary, Find(vm, center.Id));
        Assert.Same(left, Find(vm, left.Id));
        Assert.Same(right, Find(vm, right.Id));
        Assert.Same(campaign, vm.Document.Campaign);
        Assert.Equal(2, campaign.Subjects.Count);
        Assert.Same(center.Pressure, boundary.Pressure);
        Assert.Same(west.BorderIds, sea.BorderIds);
        Assert.Same(west.Points, sea.Points);
        Assert.True(inland.Secret);
        Assert.False(vm.CanRestyle(west));
        Assert.True(vm.CanRestyle(sea));
        AtlasFile.Validate(vm.Document);
        var applied = JsonSerializer.Serialize(vm.Document);
        vm.Undo();
        Assert.Equal(original, JsonSerializer.Serialize(vm.Document));
        Assert.True(vm.CanRestyle(west));
        Assert.False(vm.CanRestyle(sea));
        vm.Redo();
        Assert.Equal(applied, JsonSerializer.Serialize(vm.Document));
        Assert.Equal(3, changed);
        Assert.Equal(1, vm.UndoCount);
        Assert.Equal(0, vm.RedoCount);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("locked-layer")]
    [InlineData("locked-item")]
    [InlineData("absent")]
    [InlineData("duplicate")]
    [InlineData("stale-geometry")]
    public void InvalidBatchCannotPartiallyApplyOrDiscardRedo(string condition)
    {
        var (vm, _, center, _, west, _) = Drawing();
        Assert.True(vm.RestyleTerritory(west with { Text = "Rejouer" }));
        vm.Undo();
        var layer = vm.Document.Layers[1];
        var requested = center with { Size = 22 };
        switch (condition)
        {
            case "hidden": layer.Visible = false; break;
            case "locked-layer": layer.Locked = true; break;
            case "locked-item": layer.Items[0] = center with { Locked = true }; break;
            case "absent": layer.Items.RemoveAt(0); break;
            case "duplicate": requested = west with { Text = "Autre" }; break;
            case "stale-geometry": layer.Items[0] = Session.Shift(center, new(0, 2)); break;
        }
        if (condition != "duplicate") Assert.False(vm.CanRestyle(center));
        string before = JsonSerializer.Serialize(vm.Document);
        vm.Changed += () => throw new InvalidOperationException("No change notification was expected");
        Assert.False(vm.RestyleTerritory(west with { Color = "#459722" }, requested));
        Assert.Equal(before, JsonSerializer.Serialize(vm.Document));
        Assert.Equal(0, vm.UndoCount);
        Assert.Equal(1, vm.RedoCount);
    }

    [Fact]
    public void NoOpIsSuccessfulAndLeavesTheRedoStackAndOriginalReferencesUntouched()
    {
        var (vm, _, center, _, west, _) = Drawing();
        Assert.True(vm.RestyleTerritory());
        Assert.True(vm.RestyleTerritory(west, center with { }));
        Assert.False(vm.Dirty);
        Assert.Equal(0, vm.UndoCount);
        Assert.True(vm.RestyleTerritory(center with { Size = 12 }));
        vm.Undo();
        Assert.True(vm.RestyleTerritory(center with { }, west with { }));
        Assert.Equal(0, vm.UndoCount);
        Assert.Equal(1, vm.RedoCount);
        Assert.Same(center, Find(vm, center.Id));
        vm.Redo();
        Assert.Equal(12, Find(vm, center.Id).Size);
    }

    [Fact]
    public void BoundsAndStyleWhitelistRejectInvalidOrUnrelatedData()
    {
        var (vm, _, center, _, west, _) = Drawing();
        void Reject(Item bad) => Assert.False(vm.RestyleTerritory(bad));
        Reject(null!);
        Reject(center with { Secret = true });
        Reject(center with { Locked = true });
        Reject(center with { Group = null });
        Reject(center with { Text = "Une limite" });
        Reject(center with { Outline = !center.Outline });
        Reject(center with { FillOpacity = 0 });
        Reject(center with { Style = PathStyle.Classic });
        Reject(center with { Clip = Clip.None });
        Reject(center with { Dashed = true });
        Reject(center with { Pressure = [.6f, 1] });
        Reject(west with { Points = [.. west.Points] });
        Reject(west with { BorderIds = [.. west.BorderIds!] });
        Reject(west with { Detached = true, BorderIds = null });
        Reject(west with { Text = null! });
        Reject(west with { Text = new string('w', 4097) });
        Reject(west with { Kind = Kind.Border });
        Reject(west with { Smooth = true });
        Reject(west with { Opacity = -.001f });
        Reject(west with { Opacity = float.NaN });
        Reject(west with { FillOpacity = float.NaN });
        Reject(west with { FillOpacity = 1.01f });
        Reject(west with { Size = float.PositiveInfinity });
        Reject(west with { Size = -.5f });
        Reject(west with { Size = 32769 });
        foreach (var value in new[] { null, "FFFA00", "#fff", "#12ABCG", "#11223300", "#12345\n" })
            Reject(west with { Color = value! });
        Assert.Equal(0, vm.UndoCount);
        Assert.False(vm.Dirty);
        vm.Layer.Locked = true;
        Assert.True(vm.CanRestyle(west));
        Assert.True(vm.RestyleTerritory(west with { Size = 32768, Text = new string('x', 4096), FillOpacity = 0, Opacity = 1 }));
        Assert.Equal(1, vm.UndoCount);
        AtlasFile.Validate(vm.Document);
    }

    [Fact]
    public void NestedCutsKeepAncestryAndCanStillReuniteAfterSaving()
    {
        var (vm, left, center, _, west, _) = Drawing();
        vm.Current = 0;
        var outer = Border(120);
        var inner = Border(60);
        Assert.True(vm.Divide(west, outer, [Box(10, 120), Box(120, 160)], "Côte", "#973512"));
        Assert.True(vm.Divide(Find(vm, west.Id), inner, [Box(10, 60), Box(60, 120)], "Centre", "#112233"));
        var middle = Assert.Single(vm.Selection);
        var outerLine = Find(vm, outer.Id);
        var innerLine = Find(vm, inner.Id);
        Assert.Equal(3, vm.RelatedTerritories(outerLine).Count);
        Assert.Equal(2, vm.RelatedTerritories(innerLine).Count);
        Assert.Equal(new[] { inner.Id, outer.Id, center.Id, left.Id }, vm.RelatedBorders(middle).Select(i => i.Id));
        var updated = middle with { FillOpacity = .53f, Text = "Centre nord", Outline = false, Color = "#2200BB" };
        Assert.True(vm.RestyleTerritory(updated, innerLine with { Size = 15 }, center with { Color = "#123456" }));
        Assert.True(vm.CanReunite(updated));
        Assert.Same(middle.SplitOutlines, Find(vm, middle.Id).SplitOutlines);
        Assert.False(vm.RestyleTerritory(updated with { SplitOutlines = null }));
        Assert.Equal(3, vm.UndoCount);
        var dir = Directory.CreateTempSubdirectory("AtlasAppearance-");
        try
        {
            string file = Path.Combine(dir.FullName, "split.zhatlas");
            AtlasFile.Save(file, vm.Document, Exporter.Preview(vm.Document, 96));
            var loaded = new Session();
            loaded.Open(AtlasFile.Load(file));
            loaded.Current = 0;
            var saved = Find(loaded, middle.Id);
            Assert.False(saved.Outline);
            Assert.Equal("Centre nord", saved.Text);
            Assert.Equal(.53f, saved.FillOpacity);
            Assert.Equal(15, loaded.RelatedBorders(saved)[0].Size);
            Assert.Equal("#123456", loaded.RelatedBorders(saved)[2].Color);
            Assert.True(loaded.Reunite(saved));
            var joined = Assert.Single(loaded.Selection);
            Assert.Equal(Box(10, 120), joined.Points);
            Assert.Equal("#2200BB", joined.Color);
            Assert.True(loaded.Reunite(joined));
            Assert.Equal(west.Points, Assert.Single(loaded.Selection).Points);
            AtlasFile.Validate(loaded.Document);
        }
        finally { dir.Delete(true); }
    }
}
