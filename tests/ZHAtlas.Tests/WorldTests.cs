using System.IO.Compression;
using System.Text.Json;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Export;
using ZHAtlas.Generation;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class WorldTests
{
    static Pt[] Box(float x = 100, float y = 40, float side = 80) =>
        [new(x, y), new(x + side, y), new(x + side, y + side), new(x, y + side)];

    static Map Campaign() => new()
    {
        Width = 320,
        Height = 180,
        World =
        [
            new("Empire", "Tir", "Port", new(35, 35), false, -500),
            new("Ville", "Tir", "District", new(140, 80), false, -60),
            new("Province", "Dorne", "Mine", new(280, 70), false, -120),
            new("Personnage", "GMSPECIFIC", "UNPUBLISHED", new(40, 140), true, 0)
        ],
        Campaign = new()
        {
            Theme = AtlasTheme.Politics,
            Year = 5,
            Territories =
            [
                new(0, AtlasTheme.Politics, -30, "#87AA77", Box(5, 5)),
                new(0, AtlasTheme.Politics, 10, "#BC7355", Box(5, 5, 110)),
                new(0, AtlasTheme.Politics, 10, "#BC7355", Box(15, 135, 30)),
                new(0, AtlasTheme.Politics, 12, "#6111AA", Box(60, 40), true),
                new(3, AtlasTheme.Politics, 1, "#B91E8B", Box(90, 56)),
                new(2, AtlasTheme.Religion, -100, "#5044C2", Box(220, 15, 75))
            ],
            Relations =
            [
                new(0, 1, TreatyKind.Alliance, -50, 5),
                new(0, 2, TreatyKind.Trade, 4),
                new(2, 3, TreatyKind.Rivalry, 2),
                new(0, 2, TreatyKind.War, 3, null, true)
            ]
        }
    };

    [Fact]
    public void DisjointProvincesShareADateAndSecretsDoNotRevealAChange()
    {
        var m = Campaign();
        Assert.Equal("#87AA77", Assert.Single(WorldAtlas.Territories(m, true)).Color);
        m.Campaign.Year = 10;
        var publicAtTen = WorldAtlas.Territories(m, true).ToArray();
        Assert.Equal(2, publicAtTen.Length);
        m.Campaign.Year = 12;
        Assert.Equal(publicAtTen, WorldAtlas.Territories(m, true).ToArray());
        Assert.Contains(WorldAtlas.Territories(m, false), t => t.Color == "#6111AA");
        Assert.Equal(2, WorldAtlas.Project(m, true).Layers.Last().Items.Count);
        m.Campaign.Theme = AtlasTheme.Religion;
        Assert.Equal(2, Assert.Single(WorldAtlas.Territories(m, true)).Owner);
        m.Campaign.Year = -200;
        Assert.Empty(WorldAtlas.Territories(m, true));
        Assert.Single(WorldAtlas.Records(m, true));
    }

    [Theory]
    [InlineData(AtlasTheme.Diplomacy, 5, 2)]
    [InlineData(AtlasTheme.Diplomacy, 6, 1)]
    [InlineData(AtlasTheme.Economy, 5, 1)]
    [InlineData(AtlasTheme.Military, 5, 1)]
    [InlineData(AtlasTheme.Military, 6, 0)]
    [InlineData(AtlasTheme.Geography, 5, 0)]
    [InlineData(AtlasTheme.Peoples, 5, 0)]
    [InlineData(AtlasTheme.Population, 5, 0)]
    public void OnlyActivePublicTreatiesForTheCurrentThemeAppear(AtlasTheme theme, int date, int expected)
    {
        var m = Campaign();
        m.Campaign.Theme = theme;
        m.Campaign.Year = date;
        var view = WorldAtlas.Project(m, true);
        Assert.Equal(expected, view.Layers.SelectMany(l => l.Items).Count(i => i.Kind == Kind.Line));
        Assert.Empty(view.World);
        Assert.Empty(view.Campaign.Relations);
    }

    [Fact]
    public void FogHidesRecordsAtBoundaryAndAllTheirRelations()
    {
        var m = Campaign();
        m.Campaign.Fog.Add(new(Box()));
        m.Campaign.Theme = AtlasTheme.Diplomacy;
        Assert.Equal(2, WorldAtlas.Records(m, true).Count());
        Assert.Equal(4, WorldAtlas.Records(m, false).Count());
        Assert.Equal(TreatyKind.Trade, Assert.Single(WorldAtlas.Relations(m, true)).Kind);
        m.World[1] = m.World[1] with { Position = new(100, 95) };
        Assert.False(WorldAtlas.Visible(m, 1, true));
        var view = WorldAtlas.Project(m, true);
        Assert.True(WorldAtlas.HasFog(view));
        Assert.Same(view, WorldAtlas.Project(view, true));
        Assert.Equal(1f, Assert.Single(view.Layers.Last().Items).Opacity);
        Assert.Throws<InvalidOperationException>(() => WorldAtlas.Project(WorldAtlas.Project(m, false), true));
    }

    [Fact]
    public void PlayerProjectionRemovesPrivateContentBeforeDrawing()
    {
        var m = Campaign();
        m.Layers.Add(new() { Name = "GMSPECIFIC", Secret = true });
        m.Layers[0].Items.Add(new() { Kind = Kind.Text, Secret = true, Text = "GMSPECIFIC", Points = [new(3, 4)] });
        m.AssetNames["u-private"] = "GMSPECIFIC";
        m.Assets["u-private"] = [0, 1, 2];
        m.Catalog["u-private"] = new(Tags: "GMSPECIFIC");
        var view = WorldAtlas.Project(m, true);
        Assert.DoesNotContain("GMSPECIFIC", JsonSerializer.Serialize(view));
        Assert.Empty(view.Assets);
        Assert.Equal(2, m.Layers.Count);
        Assert.Single(m.Catalog);
        Assert.Equal(4, m.World.Count);
    }

    [Fact]
    public void DeleteReindexesEvenNamesakesAndUndoRestoresTheWholeCampaign()
    {
        var session = new Session();
        session.Open(Campaign());
        string start = JsonSerializer.Serialize(session.Document);
        session.Edit(() =>
        {
            WorldAtlas.DeleteRecord(session.Document, 1);
            session.Document.Campaign.Fog.Add(new(Box()));
        });
        AtlasFile.Validate(session.Document);
        Assert.Equal(3, session.Document.World.Count);
        Assert.Equal("Dorne", session.Document.World[1].Name);
        Assert.DoesNotContain(session.Document.Campaign.Relations, r => r.Kind == TreatyKind.Alliance);
        Assert.Equal(1, session.Document.Campaign.Relations.Single(r => r.Kind == TreatyKind.Trade).To);
        Assert.Equal(1, session.Document.Campaign.Territories.Single(t => t.Theme == AtlasTheme.Religion).Owner);
        session.Undo();
        Assert.Equal(start, JsonSerializer.Serialize(session.Document));
        session.Redo();
        Assert.True(WorldAtlas.HasFog(session.Document));
    }

    [Fact]
    public void LegacyMapsDefaultToGeographicalWithoutHistory()
    {
        var m = JsonSerializer.Deserialize<Map>("""{"Name":"Old","World":[]}""")!;
        Assert.Equal(AtlasTheme.Geography, m.Campaign.Theme);
        Assert.False(WorldAtlas.HasFog(m));
        Assert.Same(m, WorldAtlas.Project(m, false));
        AtlasFile.Validate(m);
    }

    [Fact]
    public void CampaignRoundTripsAsEditableProject()
    {
        var m = Campaign();
        m.Campaign.Fog.Add(new(Box()));
        string file = Path.Combine(Path.GetTempPath(), $"world-{Guid.NewGuid():N}.zhatlas");
        try
        {
            AtlasFile.Save(file, m, Exporter.Preview(m));
            Map copy = AtlasFile.Load(file);
            Assert.Equal(JsonSerializer.Serialize(m.Campaign), JsonSerializer.Serialize(copy.Campaign));
            Assert.Equal(m.World, copy.World);
            copy.Campaign.Territories.RemoveAt(0);
            Assert.Equal(6, m.Campaign.Territories.Count);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void InvalidCampaignDataNeverEntersTheEditor()
    {
        void Reject(Action<WorldState> corrupt)
        {
            var map = Campaign();
            corrupt(map.Campaign);
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        }
        Reject(s => s.Fog.Add(new([new(0, 0), new(1, 1)])));
        Reject(s => s.Fog.Add(new([new(0, 0), new(2, 2), new(float.NaN, 1)])));
        Reject(s => s.Territories.Add(new(800, AtlasTheme.Politics, 1, "#AABBCC", Box())));
        Reject(s => s.Territories.Add(new(1, AtlasTheme.Politics, 1, "url()", Box())));
        Reject(s => s.Relations.Add(new(1, 1, TreatyKind.Trade, 0)));
        Reject(s => s.Relations.Add(new(0, 1, TreatyKind.Trade, 1, -1)));
        Reject(s => s.Relations.Add(new(0, 1, (TreatyKind)45, 1)));
        Reject(s => s.Theme = (AtlasTheme)800);
        Reject(s => s.Subjects.Add(Guid.NewGuid(), 400));
        Reject(s => s.Fog = null!);
    }

    [Fact]
    public void GeneratedLinksSurviveDeletionLayerDuplicationAndFilteredSelectionExport()
    {
        var map = Generator.Generate("Campagne", 900, 600, 85, cities: 8, kingdoms: 3);
        map.Campaign.Theme = AtlasTheme.Politics;
        map.World[0] = map.World[0] with { Secret = true };
        string secret = map.World[0].Name;
        var labels = map.Layers.Single(l => l.Name == "Toponymie");
        var towns = map.Layers.Single(l => l.Name == "Cités");
        Assert.True(WorldAtlas.Restricted(map, labels.Items[0]));
        Assert.False(WorldAtlas.Restricted(map, labels.Items[1]));
        var clone = labels with
        {
            Id = Guid.NewGuid(),
            Items = labels.Items.Select(i => i with
            {
                Id = Guid.NewGuid(),
                Secret = labels.Secret || WorldAtlas.Restricted(map, i)
            }).ToList()
        };
        map.Layers.Add(clone);
        labels.Items.RemoveAt(0);
        map.Layers.Remove(towns);
        AtlasFile.Validate(map);
        string file = Path.Combine(Path.GetTempPath(), $"edited-world-{Guid.NewGuid():N}.zhatlas");
        try
        {
            AtlasFile.Save(file, map, Exporter.Preview(map, 240));
            Map restored = AtlasFile.Load(file);
            Assert.Equal(map.Campaign.Subjects.Count, restored.Campaign.Subjects.Count);
            Assert.DoesNotContain(WorldAtlas.Project(restored, true).Layers.SelectMany(l => l.Items), i => i.Text == secret);
            Assert.Contains(WorldAtlas.Project(restored, false).Layers.SelectMany(l => l.Items), i => i.Text == secret);
            var selected = restored with { Layers = [clone with { Items = [clone.Items[0], clone.Items[1]] }] };
            var view = WorldAtlas.Project(selected, true);
            Assert.Equal(clone.Items[1].Text, Assert.Single(view.Layers[0].Items).Text);
            Assert.NotEmpty(Exporter.Preview(selected, 180, new(180, 120, Player: true, Transparent: true)));
            // A render-only copy with missing records must not expose the linked art.
            var stripped = restored with { Layers = [labels], World = [] };
            Assert.Empty(WorldAtlas.Project(stripped, true).Layers[0].Items);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void PlayerPngAndPreviewApplyOpaqueFogAndNeverRevealSecrets()
    {
        var m = Campaign();
        m.Campaign.Theme = AtlasTheme.Diplomacy;
        m.Campaign.Fog.Add(new(Box()));
        Options options = new(m.Width, m.Height, Player: true);
        byte[] before = Exporter.Preview(m, m.Width, options);
        m.Layers[0].Items.Add(new() { Kind = Kind.Region, Points = Box(110, 50, 45), Color = "#FF0088", Smooth = false, Outline = false });
        m.Layers[0].Items.Add(new() { Kind = Kind.Text, Points = [new(240, 24)], Text = "CLASSIFIED", Secret = true });
        m.Campaign.Relations.Add(new(0, 2, TreatyKind.Vassalage, 2, null, true));
        Assert.Equal(before, Exporter.Preview(m, m.Width, options));
        string file = Path.Combine(Path.GetTempPath(), $"world-{Guid.NewGuid():N}.png");
        try
        {
            Exporter.Save(file, m, options);
            using var png = SKBitmap.Decode(file);
            using var preview = SKBitmap.Decode(before);
            using var gm = SKBitmap.Decode(Exporter.Preview(m, m.Width));
            Assert.Equal(SKColor.Parse(WorldAtlas.FogColor), png.GetPixel(128, 68));
            Assert.Equal(png.GetPixel(128, 68), preview.GetPixel(128, 68));
            Assert.NotEqual(png.GetPixel(128, 68), gm.GetPixel(128, 68));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void FogCannotBeRemovedThroughPlayerLayerArchives()
    {
        var m = Campaign();
        m.Campaign.Fog.Add(new(Box()));
        string file = Path.Combine(Path.GetTempPath(), $"world-{Guid.NewGuid():N}.zip");
        Options options = new(m.Width, m.Height, Player: true);
        try
        {
            Assert.Throws<InvalidOperationException>(() => Exporter.SaveArchive(file, m, options, true));
            Assert.False(File.Exists(file));
            Exporter.SaveArchive(file, m, options, false);
            using var archive = ZipFile.OpenRead(file);
            var png = Assert.Single(archive.Entries, e => e.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
            using var stream = png.Open();
            using var bitmap = SKBitmap.Decode(stream);
            Assert.Equal(SKColor.Parse(WorldAtlas.FogColor), bitmap.GetPixel(140, 80));
        }
        finally { File.Delete(file); }
    }
}
