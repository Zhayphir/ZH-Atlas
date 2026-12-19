using System.Text.Json;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Generation;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class GenerationTests
{
    static IEnumerable<Item> Items(Map map) => map.Layers.SelectMany(l => l.Items.Concat(l.Ground));

    [Fact]
    public void SeedReproducesEveryEditableItemAndItsId()
    {
        string Recipe(int seed) =>
            JsonSerializer.Serialize(Generator.Generate("Rives", 1440, 960, seed));
        string first = Recipe(-214);
        Assert.Equal(first, Recipe(-214));
        Assert.NotEqual(first, Recipe(-213));
        var p = Items(Generator.Generate("A", 900, 600, 1)).First(i => i.Kind == Kind.Land).Points;
        var q = Items(Generator.Generate("A", 900, 600, 2)).First(i => i.Kind == Kind.Land).Points;
        Assert.False(p.SequenceEqual(q));
    }

    [Fact]
    public void DemoIsAnOrdinaryEditableProject()
    {
        Map map = Generator.Descordia();
        AtlasFile.Validate(map);
        var items = Items(map).ToArray();
        foreach (Kind kind in new[] { Kind.Land, Kind.Water, Kind.Paint, Kind.Road, Kind.River, Kind.Border, Kind.Text, Kind.Stamp })
            Assert.Contains(items, i => i.Kind == kind);
        Assert.All(items.Where(i => i.Kind == Kind.Paint), i => Assert.Equal(Clip.Land, i.Clip));
        Assert.All(map.Layers, l => Assert.False(l.Locked));
        Assert.Equal(4, map.World.Count(e => e.Type == "Royaume"));
        Assert.Equal(8, map.World.Count(e => e.Type == "Ville"));
        Assert.Empty(map.Campaign.Territories);
        Assert.Empty(map.Campaign.Subjects);
        Assert.Equal(4, items.Count(i => i.Asset == "zh-castle"));
        Assert.Contains(items, i => i.Text == "DESCORDIA");
    }

    [Fact]
    public void RealmCatchmentsIncludeTheirCapitalsAndAssignTheOtherTowns()
    {
        var map = Generator.Generate("Val", 1440, 960, 42, cities: 12, kingdoms: 4);
        AtlasFile.Validate(map);
        var state = map.Campaign;
        Assert.Equal(AtlasTheme.Geography, state.Theme);
        Assert.Equal(12, map.World.Count);
        Assert.Equal(4, map.World.Count(r => r.Type == "Royaume"));
        Assert.Equal(12, map.World.Select(r => r.Name).Distinct().Count());
        Assert.Equal(24, state.Subjects.Count);
        Assert.Equal(8, state.Relations.Count);
        Assert.All(state.Relations, r =>
        {
            Assert.Equal(TreatyKind.Jurisdiction, r.Kind);
            Assert.InRange(r.From, 4, 11);
            Assert.InRange(r.To, 0, 3);
        });
        Assert.All(state.Territories, t =>
        {
            Assert.True(t.LandOnly);
            Assert.Equal(AtlasTheme.Politics, t.Theme);
            Assert.Equal(0, t.Year);
        });
        for (int n = 0; n < 4; ++n)
        {
            Assert.Contains("km²", map.World[n].Notes);
            // Use the same point-in-polygon rule as fog to check the capital's location.
            state.Fog = state.Territories.Where(t => t.Owner == n).Select(t => new FogZone(t.Points)).ToList();
            Assert.False(WorldAtlas.Visible(map, n, true));
        }
        state.Fog.Clear();
        state.Theme = AtlasTheme.Politics;
        var political = WorldAtlas.Project(map, false);
        Assert.DoesNotContain(Items(political), i => state.InitialBorders.Contains(i.Id));
        Assert.All(political.Layers.Last().Items, i => Assert.Equal(Clip.Land, i.Clip));
    }

    [Fact]
    public void KingdomOptionDoesNotAffectLegacyOrKingdomFreeProjects()
    {
        var old = Generator.Generate("Val", 900, 650, worldbuilding: false);
        Assert.Empty(old.World);
        Assert.Empty(old.Campaign.Territories);
        Assert.Empty(old.Campaign.Subjects);
        string Recipe(bool populate) => JsonSerializer.Serialize(
            Generator.Generate("Val", 900, 650, kingdoms: 0, worldbuilding: populate));
        Assert.Equal(Recipe(false), Recipe(true));
    }

    [Fact]
    public void HiddenCapitalAlsoHidesLinkedDrawingAndDeletingItNeverRevealsTheName()
    {
        var map = Generator.Generate("Val", 900, 650);
        map.World[0] = map.World[0] with { Secret = true };
        var ids = map.Campaign.Subjects.Where(pair => pair.Value == 0).Select(pair => pair.Key).ToHashSet();
        Assert.Equal(2, ids.Count);
        Assert.Equal(2, Items(WorldAtlas.Project(map, false)).Count(i => ids.Contains(i.Id)));
        string privateLabel = map.World[0].Name;
        void CheckPrivacy()
        {
            var view = WorldAtlas.Project(map, true);
            Assert.DoesNotContain(Items(view), i => ids.Contains(i.Id) || map.Campaign.InitialBorders.Contains(i.Id));
            Assert.DoesNotContain(Items(view), i => i.Text == privateLabel);
        }
        CheckPrivacy();
        WorldAtlas.DeleteRecord(map, 0);
        AtlasFile.Validate(map);
        CheckPrivacy();
        Assert.All(map.Campaign.Subjects.Values, index => Assert.InRange(index, 0, map.World.Count - 1));
    }

    [Fact]
    public void ParameterExtremesAreRespected()
    {
        var empty = Generator.Generate("Pelagos", 1280, 720, landPercent: 0);
        Assert.Empty(Items(empty));
        var wilderness = Generator.Generate("Sable", 1280, 720, forests: 0, cities: 0,
            kingdoms: 0, temperature: 100, humidity: 0, relief: 0);
        Assert.DoesNotContain(Items(wilderness), i => i.Kind is Kind.Stamp or Kind.Text or Kind.Road or Kind.Border);
        Assert.Contains(wilderness.Layers.SelectMany(l => l.Ground), i => i.Kind == Kind.Paint && i.Asset == "desert");
        Assert.Throws<ArgumentOutOfRangeException>(() => Generator.Generate("A", 10, 200));
        Assert.Throws<ArgumentOutOfRangeException>(() => Generator.Generate("A", 200, 200, islands: -1));
    }

    [Theory]
    [InlineData(64, 64, int.MinValue)]
    [InlineData(64, 16384, 1)]
    [InlineData(16384, 64, 12)]
    [InlineData(16384, 16384, int.MaxValue)]
    public void AspectRatiosKeepControlPointsInsideTheCanvas(int width, int height, int seed)
    {
        var map = Generator.Generate("Test", width, height, seed);
        AtlasFile.Validate(map);
        Assert.All(Items(map).SelectMany(i => i.Points), p =>
        {
            Assert.InRange(p.X, 0f, width);
            Assert.InRange(p.Y, 0f, height);
        });
    }

    [Fact]
    public void SeaLevelMovesTheQuantileMonotonically()
    {
        static double Area(int level)
        {
            var project = Generator.Generate("Test", 1200, 800, islands: 0, seaLevel: level);
            return Items(project).Where(i => i.Kind is Kind.Land or Kind.Water)
                .Sum(i => i.Points.Select((p, n) => p.X *
                    (double)(i.Points[(n + 1) % i.Points.Length].Y - i.Points[(n + i.Points.Length - 1) % i.Points.Length].Y))
                    .Sum() / 2) / (1200 * 800);
        }
        Assert.InRange(Area(50), .42, .48);
        Assert.InRange(Area(70), .22, .28);
    }
}
