using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class TerritoryStyleDraftTests
{
    static (Session Session, Item Fill, Item Edge) Scene(bool locked = false, bool secret = false)
    {
        Pt[] ring = [new(30, 24), new(220, 24), new(220, 120), new(30, 120)];
        var edge = new Item
        {
            Kind = Kind.Border, Points = [.. ring, ring[0]], Size = 5, Style = PathStyle.Frontier,
            Smooth = false, Color = "#4A3C33", Locked = locked, Secret = secret
        };
        var fill = new Item
        {
            Kind = Kind.Region, Points = ring, Size = 3, Style = PathStyle.Province, Smooth = false,
            Outline = false, FillOpacity = .6f, BorderIds = [edge.Id], Color = "#346D95", Text = "Valange"
        };
        var land = new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = 0, Smooth = false,
            Points = [new(6, 6), new(250, 6), new(250, 139), new(6, 139)]
        };
        var session = new Session();
        session.Open(new Map
        {
            Width = 256, Height = 144,
            Layers = [new() { Items = [land, fill], Opacity = .84f }, new() { Items = [edge] }]
        });
        return (session, fill, edge);
    }

    [Fact]
    public void NewFramesDoNotMutatePriorFramesOrTheLiveDocument()
    {
        var (session, fill, edge) = Scene();
        session.Select([edge]);
        int commits = 0;
        session.Changed += () => commits++;
        var draft = new TerritoryStyleDraft(session, [edge, fill]);
        var clear = fill with { Color = "#E34512", FillOpacity = 0, Opacity = 0, Text = "Bois" };
        draft.Set(clear);
        draft.Set(edge with { Opacity = 0 });
        var prior = draft.Snapshot();
        draft.Set(draft[fill.Id] with { Opacity = .91f, FillOpacity = .78f });
        draft.Set(edge with { Size = 17, Opacity = .45f });
        var current = draft.Snapshot();

        Assert.True(draft.HasChanges);
        Assert.Same(clear, prior.Layers[0].Items[1]);
        Assert.Equal(0, prior.Layers[1].Items[0].Opacity);
        Assert.Equal(.78f, current.Layers[0].Items[1].FillOpacity);
        Assert.Equal("Bois", current.Layers[0].Items[1].Text);
        Assert.Equal(17, current.Layers[1].Items[0].Size);
        Assert.Same(fill.Points, current.Layers[0].Items[1].Points);
        Assert.Same(fill.BorderIds, current.Layers[0].Items[1].BorderIds);
        current.Layers[1].Items.Clear();
        current.Layers[0].Items.Clear();
        Assert.Same(fill, session.Document.Layers[0].Items[1]);
        Assert.Same(edge, session.Layer.Items[0]);
        Assert.Same(edge, Assert.Single(session.Selection));
        Assert.False(session.Dirty);
        Assert.Equal(0, commits);
        Assert.Equal(0, session.UndoCount);
    }

    [Fact]
    public void ReturningToOriginalPreservesRedoAndCreatesNoHistory()
    {
        var (session, fill, edge) = Scene();
        session.Edit(() => session.Document.Name = "Montbrun");
        session.Undo();
        session.Dirty = false;
        var draft = new TerritoryStyleDraft(session, [fill, edge]);
        draft.Set(fill with { Color = "#123456" });
        draft.Set(edge with { Opacity = .2f });
        draft.Set(fill with { });
        draft.Set(edge);
        Assert.False(draft.HasChanges);
        Assert.True(draft.Apply());
        Assert.Equal(0, session.UndoCount);
        Assert.Equal(1, session.RedoCount);
        Assert.False(session.Dirty);
        session.Redo();
        Assert.Equal("Montbrun", session.Document.Name);
    }

    [Fact]
    public void IncrementalPreviewMatchesAppliedPixelsAcrossLayersAndUndoRestoresOriginal()
    {
        var (session, fill, edge) = Scene();
        var draft = new TerritoryStyleDraft(session, [fill, edge]);
        using var renderer = new MapRenderer();
        using var frame = new SKBitmap(256, 144, SKColorType.Bgra8888, SKAlphaType.Premul);
        byte[] Pixels(Map map)
        {
            renderer.DrawIncremental(frame, WorldAtlas.Project(map, false));
            return frame.GetPixelSpan().ToArray();
        }
        var original = Pixels(session.Document.Copy());
        draft.Set(fill with { FillOpacity = 0 });
        var hollow = Pixels(draft.Snapshot());
        Assert.False(original.AsSpan().SequenceEqual(hollow));
        draft.Set(edge with { Opacity = 0 });
        var invisible = Pixels(draft.Snapshot());
        Assert.False(hollow.AsSpan().SequenceEqual(invisible));
        draft.Set(fill with { FillOpacity = .8f, Color = "#CD154F", Opacity = .79f, Outline = true });
        draft.Set(edge with { Size = 13, Color = "#865DC9", Opacity = .85f });
        var preview = Pixels(draft.Snapshot());
        Assert.False(original.AsSpan().SequenceEqual(preview));
        Assert.True(original.AsSpan().SequenceEqual(Pixels(session.Document.Copy())));
        Assert.True(draft.Apply());
        Assert.False(draft.HasChanges);
        Assert.True(draft.Apply());
        Assert.Equal(1, session.UndoCount);
        Assert.True(preview.AsSpan().SequenceEqual(Pixels(session.Document.Copy())));
        session.Undo();
        Assert.True(original.AsSpan().SequenceEqual(Pixels(session.Document.Copy())));
        session.Redo();
        Assert.True(preview.AsSpan().SequenceEqual(Pixels(session.Document.Copy())));
    }

    [Theory]
    [InlineData("document")]
    [InlineData("reorder")]
    [InlineData("replace")]
    [InlineData("lock")]
    [InlineData("hide")]
    [InlineData("delete")]
    public void OneObsoleteTargetInvalidatesTheEntirePreviewAndCommit(string change)
    {
        var (session, fill, edge) = Scene();
        var draft = new TerritoryStyleDraft(session, [fill, edge]);
        draft.Set(fill with { Color = "#BD9472" });
        draft.Set(edge with { Color = "#109373" });
        if (change == "document")
            session.Open(session.Document.Copy() with { Name = "Autre carte" });
        else
            session.Edit(() =>
            {
                switch (change)
                {
                    case "reorder": session.Document.Layers.Reverse(); break;
                    case "replace": session.Layer.Items[0] = edge with { Color = "#CCCCCC" }; break;
                    case "lock": session.Layer.Locked = true; break;
                    case "hide": session.Layer.Visible = false; break;
                    case "delete": session.Layer.Items.Clear(); break;
                }
            });
        int depth = session.UndoCount;
        var preview = draft.Snapshot();
        Assert.Equal(session.Document.Name, preview.Name);
        Assert.Equal(session.Document.Layers.SelectMany(l => l.Items), preview.Layers.SelectMany(l => l.Items));
        Assert.False(draft.Apply());
        Assert.Equal(depth, session.UndoCount);
        Assert.Contains(fill, session.Document.Layers.SelectMany(l => l.Items));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadOnlyBorderDoesNotBlockItsEditableFill(bool lockedItem)
    {
        var (session, fill, edge) = Scene(locked: lockedItem);
        session.Layer.Locked = !lockedItem;
        var draft = new TerritoryStyleDraft(session, [fill, edge]);
        draft.Set(edge with { Color = "#FF6600" });
        Assert.False(draft.HasChanges);
        var next = fill with { Opacity = 0 };
        draft.Set(next);
        Assert.Same(edge, draft[edge.Id]);
        Assert.Same(edge, draft.Snapshot().Layers[1].Items[0]);
        Assert.True(draft.Apply());
        Assert.Same(next, session.Document.Layers[0].Items[1]);
        Assert.Same(edge, session.Layer.Items[0]);
    }

    [Fact]
    public void PreviewRetainsRestrictedLinksAndRejectsNonStyleChanges()
    {
        var (session, fill, edge) = Scene(secret: true);
        var draft = new TerritoryStyleDraft(session, [fill, edge]);
        Assert.Throws<ArgumentException>(() => draft.Set(fill with { BorderIds = null }));
        Assert.Throws<ArgumentException>(() => draft.Set(edge with { Secret = false }));
        Assert.Throws<ArgumentException>(() => draft.Set(edge with { Points = [.. edge.Points] }));
        Assert.Throws<ArgumentException>(() => draft.Set(edge with { Text = "Test" }));
        Assert.Throws<ArgumentException>(() => draft.Set(fill with { Color = "#1" }));
        Assert.Throws<ArgumentException>(() => draft.Set(fill with { Opacity = float.NaN }));
        Assert.False(draft.HasChanges);
        draft.Set(fill with { Color = "#FD98AC" });
        draft.Set(edge with { Color = "#8834AC" });
        var snapshot = draft.Snapshot();
        Assert.True(WorldAtlas.Restricted(snapshot, draft[fill.Id]));
        var player = WorldAtlas.Project(snapshot, true);
        Assert.Equal(Kind.Land, Assert.Single(player.Layers.SelectMany(l => l.Items)).Kind);
    }
}
