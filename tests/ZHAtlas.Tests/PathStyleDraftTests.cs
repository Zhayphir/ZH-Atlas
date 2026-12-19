using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class PathStyleDraftTests
{
    static Item PathItem(Kind kind, PathStyle style) => new()
    {
        Kind = kind, Style = style, Color = "#374A58", Size = 13, Opacity = .77f,
        Points = [new(20, 20), new(65, 50), new(150, 65)], Pressure = [.32f, .61f, 1],
        Clip = kind == Kind.Line ? Clip.None : Clip.Land, Shadow = false, Group = Guid.NewGuid(),
        IslandRail = style == PathStyle.Railway, RailBridge = style == PathStyle.Railway ? new(1.5f, 2.2f, 4) : null,
        AutoBridge = kind == Kind.Road ? true : null
    };

    static Session Open(params Item[] items)
    {
        var session = new Session();
        session.Open(new Map { Layers = [new() { Items = [.. items] }] });
        return session;
    }

    [Theory]
    [InlineData(Kind.Road, PathStyle.Dirt)]
    [InlineData(Kind.Road, PathStyle.Railway)]
    [InlineData(Kind.River, PathStyle.River)]
    [InlineData(Kind.Line, PathStyle.Classic)]
    public void PreviewDoesNotEditGeometryOrLiveSelectionAndCommitsOnlyOnce(Kind kind, PathStyle style)
    {
        var original = PathItem(kind, style);
        var session = Open(original);
        session.Select([original]);
        Assert.True(session.CanRestylePath(original));
        Assert.False(session.CanRestylePath(original with { }));
        Assert.False(session.CanRestyle(original));
        Assert.False(session.RestyleTerritory(original with { Size = 24 }));
        var draft = new TerritoryStyleDraft(session, [original]);
        var tint = original with { Color = "#C45A1C" };
        draft.Set(tint);
        var first = draft.Snapshot();
        var updated = draft[original.Id] with { Opacity = .32f, Size = 24, TextureScale = 2.4f };
        draft.Set(updated);
        var preview = draft.Snapshot();
        Assert.Same(tint, first.Layers[0].Items[0]);
        Assert.Same(updated, preview.Layers[0].Items[0]);
        Assert.Same(original, session.Layer.Items[0]);
        Assert.Same(original, Assert.Single(session.Selection));
        Assert.Equal(0, session.UndoCount);
        Assert.False(session.Dirty);
        Assert.True(draft.Apply());
        Assert.False(draft.HasChanges);
        Assert.True(draft.Apply());
        Assert.Equal(1, session.UndoCount);
        var applied = Assert.Single(session.Selection);
        Assert.Same(updated, applied);
        Assert.Same(original.Points, applied.Points);
        Assert.Same(original.Pressure, applied.Pressure);
        Assert.Same(original.RailBridge, applied.RailBridge);
        Assert.False(applied.Shadow);
        AtlasFile.Validate(session.Document);
        session.Undo();
        Assert.Same(original, session.Layer.Items[0]);
        session.Redo();
        Assert.Same(updated, session.Layer.Items[0]);
    }

    [Fact]
    public void InvalidChangesLeavePreviousPreviewIntact()
    {
        var rail = PathItem(Kind.Road, PathStyle.Railway);
        var session = Open(rail);
        var draft = new TerritoryStyleDraft(session, [rail]);
        var valid = rail with { TextureScale = .05f, Opacity = 0 };
        draft.Set(valid);
        void Reject(Item bad) => Assert.Throws<ArgumentException>(() => draft.Set(bad));
        Reject(rail with { Color = "#ABCDEG" });
        Reject(rail with { Opacity = float.NaN });
        Reject(rail with { Size = -1 });
        Reject(rail with { TextureScale = .049f });
        Reject(rail with { TextureScale = 8.01f });
        Reject(rail with { TextureScale = float.NaN });
        Reject(rail with { TextureOffset = new(1, 2) });
        Reject(rail with { Points = [.. rail.Points] });
        Reject(rail with { Pressure = null });
        Reject(rail with { Style = PathStyle.Dirt });
        Reject(rail with { IslandRail = false });
        Reject(rail with { RailBridge = new() });
        Reject(rail with { AutoBridge = false });
        Reject(rail with { Clip = Clip.None });
        Reject(rail with { Shadow = true });
        Reject(rail with { Outline = false });
        Reject(rail with { FillOpacity = .8f });
        Reject(rail with { Text = "Pont" });
        Reject(rail with { Group = null });
        Reject(rail with { Locked = true });
        Assert.Same(valid, draft.Snapshot().Layers[0].Items[0]);
        Assert.Same(rail, session.Layer.Items[0]);
        Assert.False(session.Dirty);
    }

    [Fact]
    public void CancelAndResetPreserveRedoAndHideSecretPathsFromPlayers()
    {
        var river = PathItem(Kind.River, PathStyle.Rapids) with { Secret = true };
        var session = Open(river);
        session.Edit(() => session.Document.Name = "Estuaire");
        session.Undo();
        session.Dirty = false;
        var draft = new TerritoryStyleDraft(session, [river]);
        Assert.Throws<ArgumentException>(() => draft.Set(river with { Secret = false }));
        draft.Set(river with { Color = "#2E80CD" });
        Assert.Empty(WorldAtlas.Project(draft.Snapshot(), true).Layers.SelectMany(l => l.Items));
        var reopened = new TerritoryStyleDraft(session, [river]);
        Assert.Same(river, reopened[river.Id]);
        reopened.Set(river with { TextureScale = 8 });
        reopened.Set(river);
        Assert.False(reopened.HasChanges);
        Assert.True(reopened.Apply());
        Assert.False(session.Dirty);
        Assert.Equal(0, session.UndoCount);
        Assert.Equal(1, session.RedoCount);
    }

    [Theory]
    [InlineData("lock")]
    [InlineData("hide")]
    [InlineData("replace")]
    public void OneStalePathCancelsTheEntireBatch(string cause)
    {
        var road = PathItem(Kind.Road, PathStyle.Cobbles);
        var river = PathItem(Kind.River, PathStyle.Canal);
        var session = new Session();
        session.Open(new Map { Layers = [new() { Items = [road] }, new() { Items = [river] }] });
        var draft = new TerritoryStyleDraft(session, [road, river]);
        draft.Set(road with { Color = "#A26428" });
        draft.Set(river with { Opacity = .22f });
        session.Edit(() =>
        {
            if (cause == "lock") session.Layer.Locked = true;
            else if (cause == "hide") session.Layer.Visible = false;
            else session.Layer.Items[0] = river with { Locked = true };
        });
        Assert.False(session.CanRestylePath(session.Layer.Items[0]));
        Assert.Same(road, draft.Snapshot().Layers[0].Items[0]);
        Assert.False(draft.Apply());
        Assert.Same(road, session.Document.Layers[0].Items[0]);
        Assert.Equal(1, session.UndoCount);
        var readOnly = new TerritoryStyleDraft(session, [session.Layer.Items[0]]);
        readOnly.Set(session.Layer.Items[0] with { Size = 35 });
        Assert.False(readOnly.HasChanges);
    }
}
