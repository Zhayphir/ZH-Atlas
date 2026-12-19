using System.Text.Json;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class SurfaceOptionsTests
{
    static readonly Item Rail = new() { Kind = Kind.Road, Style = PathStyle.Railway, Size = 7,
        Points = [new(22,80), new(271,76)], Clip = Clip.Land, IslandRail = true };
    static readonly Item Tree = new() { Kind = Kind.Stamp, Asset = "zh-fir", Points = [new(22,100)] };

    [Fact]
    public void HistoricalItemsKeepTheOriginalRenderer()
    {
        var item = JsonSerializer.Deserialize<Item>(JsonSerializer.Serialize(Rail))!;
        Assert.Null(item.RailBridge);
        Assert.Null(item.Grounding);
        Assert.DoesNotContain("RailBridge", JsonSerializer.Serialize(item));
        Assert.DoesNotContain("Grounding", JsonSerializer.Serialize(Tree));
        var old = JsonSerializer.Deserialize<BiomeDefinition>("""{"Id":"bio-hill","Name":"A","Texture":"rock"}""")!;
        Assert.Null(old.Transition);
        Assert.Equal(1, old.Spacing);
    }

    [Fact]
    public void AllLimitsRoundTrip()
    {
        var map = new Map();
        map.Layers[0].Items.AddRange([Rail with { RailBridge = new(1,0,2) },
            Rail with { Id = Guid.NewGuid(), RailBridge = new(1.7f,4,12) }, Tree with { Grounding = new(0,.03f,0) },
            Tree with { Id = Guid.NewGuid(), Grounding = new(1,.55f,1) }]);
        map.Biomes[0] = map.Biomes[0] with { Transition = 0, Spacing = .5f };
        map.Biomes[1] = map.Biomes[1] with { Transition = 1, Spacing = 2 };
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".zhatlas");
        try
        {
            AtlasFile.Save(path, map, ZHAtlas.Export.Exporter.Preview(new Map(), 48));
            var copy = AtlasFile.Load(path, Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../assets/stamps")));
            Assert.Equal(map.Layers[0].Items.Select(i => i.RailBridge), copy.Layers[0].Items.Select(i => i.RailBridge));
            Assert.Equal(map.Layers[0].Items.Select(i => i.Grounding), copy.Layers[0].Items.Select(i => i.Grounding));
            Assert.Equal(map.Biomes, copy.Biomes);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void InvalidAttachmentsAndRangesRejected()
    {
        var map = new Map();
        foreach (var item in new[] { Rail with { Grounding = new() }, Tree with { RailBridge = new() },
            Rail with { Style = PathStyle.Dirt, IslandRail = false, RailBridge = new() },
            Rail with { RailBridge = new(float.NaN) }, Rail with { RailBridge = new(1.8f) },
            Rail with { RailBridge = new(Approach: -1) }, Rail with { RailBridge = new(PierSpacing: 100) },
            Tree with { Grounding = new(-1) }, Tree with { Grounding = new(Depth: .56f) },
            Tree with { Grounding = new(Tint: float.PositiveInfinity) } })
        {
            map.Layers[0].Items = [item];
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        }
        map.Layers[0].Items.Clear();
        var b = map.Biomes[0];
        foreach (var invalid in new[] { b with { Transition = -1 }, b with { Spacing = float.NaN }, b with { Spacing = 2.1f } })
        {
            map.Biomes[0] = invalid;
            Assert.Throws<InvalidDataException>(() => AtlasFile.Validate(map));
        }
    }
}
