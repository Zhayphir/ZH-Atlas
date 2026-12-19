using System.Text.Json.Serialization;

namespace ZHAtlas.Core;

public enum AtlasTheme { Geography, Politics, Population, Religion, Economy, Military, Diplomacy, Peoples }
public enum TreatyKind { Alliance, War, Trade, Neutrality, Rivalry, Vassalage, Jurisdiction }

// Index references point into Map.World. WorldAtlas.DeleteRecord rewrites them atomically.
public sealed record Territory(int Owner, AtlasTheme Theme, int Year, string Color, Pt[] Points, bool Secret = false, bool LandOnly = false);
public sealed record Treaty(int From, int To, TreatyKind Kind, int Year, int? Until = null, bool Secret = false);
public sealed record FogZone(Pt[] Points);

public sealed record WorldState
{
    [JsonIgnore] internal bool? ProjectedForPlayer { get; init; }
    [JsonIgnore] internal bool ProjectedFog { get; init; }
    public AtlasTheme Theme { get; set; }
    public int? Year { get; set; }
    public List<Territory> Territories { get; set; } = [];
    public List<Treaty> Relations { get; set; } = [];
    public List<FogZone> Fog { get; set; } = [];
    // Links retain the original labels and stamps' normal editing behavior. A duplicated
    // drawing has its own ID and is independent, just like a hand-drawn label.
    public Dictionary<Guid, int> Subjects { get; set; } = [];
    public HashSet<Guid> InitialBorders { get; set; } = [];

    // Coordinate arrays, like Item.Points, are immutable after insertion.
    public WorldState Copy() => this with
    {
        Territories = [.. Territories],
        Relations = [.. Relations],
        Fog = [.. Fog],
        Subjects = new(Subjects),
        InitialBorders = [.. InitialBorders]
    };

    [JsonIgnore]
    public long Cost => 192L + Relations.Count * 64L + Subjects.Count * 56L + InitialBorders.Count * 48L +
        Territories.Sum(t => 96L + t.Points.Length * 8L) + Fog.Sum(z => 48L + z.Points.Length * 8L);
}
