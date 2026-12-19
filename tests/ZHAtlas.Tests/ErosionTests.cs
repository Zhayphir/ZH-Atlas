using System.Text.Json;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Generation;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class ErosionTests
{
    [Fact]
    public void OnePassTransfersOnlyExcessSlopeWithoutWrappingAcrossRows()
    {
        float[] field = [0, 0, 1, 0, 0, 0];
        ThermalErosion.Apply(field, 3, 2, 4, .25f, .5f);
        Assert.Equal(new float[] { 0, .09375f, .84375f, 0, 0, .0625f }, field);
        float[] stable = [0, .25f, .25f, .5f];
        ThermalErosion.Apply(stable, 2, 2, 100, .25f, .25f);
        Assert.Equal(new float[] { 0, .25f, .25f, .5f }, stable);
    }

    [Fact]
    public void RepeatedPassesLowerPeaksAndConserveMass()
    {
        float[] terrain = new float[17 * 17];
        terrain[8 * 17 + 8] = 1;
        ThermalErosion.Apply(terrain, 17, 17, 100, .002f, .002f);
        Assert.Equal(1f, terrain.Sum(), 5);
        Assert.InRange(terrain.Max(), .002f, .2f);
        Assert.All(terrain, h => Assert.InRange(h, 0f, 1f));
        Assert.Equal(terrain[7 * 17 + 8], terrain[9 * 17 + 8], 6);
    }

    [Fact]
    public void SameSeedAndStrengthGiveIdenticalEditableWorlds()
    {
        var original = Generator.Generate("Îlots", 900, 600, seed: 7);
        var zero = Generator.Generate("Îlots", 900, 600, seed: 7, erosion: 0);
        Assert.Equal(JsonSerializer.Serialize(original), JsonSerializer.Serialize(zero));
        Map Recipe() => Generator.Generate("Îlots", 900, 600, seed: 7, erosion: 63);
        var eroded = Recipe();
        AtlasFile.Validate(eroded);
        Assert.Equal(JsonSerializer.Serialize(eroded), JsonSerializer.Serialize(Recipe()));
        string Layer(Map map, string name)
        {
            var layer = map.Layers.Single(l => l.Name == name);
            var shapes = name == "Biomes" ? layer.Ground : layer.Items;
            Assert.NotEmpty(shapes);
            return JsonSerializer.Serialize(shapes.Select(i => i.Points));
        }
        Assert.NotEqual(Layer(original, "Terrain"), Layer(eroded, "Terrain"));
        Assert.NotEqual(Layer(original, "Biomes"), Layer(eroded, "Biomes"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Generator.Generate("X", 100, 100, erosion: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Generator.Generate("X", 100, 100, erosion: 101));
    }

    [Theory]
    [InlineData(64, 16384, 0)]
    [InlineData(16384, 64, 100)]
    [InlineData(16384, 16384, 47)]
    public void MaximumErosionKeepsGeometryOnTheMap(int width, int height, int coverage)
    {
        var map = Generator.Generate("Rives", width, height, landPercent: coverage, erosion: 100);
        AtlasFile.Validate(map);
        var points = map.Layers.SelectMany(l => l.Items).SelectMany(i => i.Points)
            .Concat(map.Campaign.Territories.SelectMany(t => t.Points));
        if (coverage == 0) Assert.Empty(points);
        else Assert.NotEmpty(points);
        Assert.All(points, p =>
        {
            Assert.InRange(p.X, 0, width);
            Assert.InRange(p.Y, 0, height);
        });
    }
}
