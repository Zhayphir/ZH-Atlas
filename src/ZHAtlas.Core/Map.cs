using System.Text.Json.Serialization;

namespace ZHAtlas.Core;

public readonly record struct Pt(float X, float Y)
{
    public float Distance(Pt b) => MathF.Sqrt((X - b.X) * (X - b.X) + (Y - b.Y) * (Y - b.Y));
    public static Pt operator +(Pt a, Pt b) => new(a.X + b.X, a.Y + b.Y);
    public static Pt operator -(Pt a, Pt b) => new(a.X - b.X, a.Y - b.Y);
}
public enum Kind { Land, Water, Paint, Erase, Stamp, Text, Road, River, Border, Line, Region, Light, MaskHide, MaskReveal, Biome }
public enum Blend { Normal, Multiply, Screen, Overlay, Darken, Lighten, SoftLight, HardLight, ColorDodge, ColorBurn, Difference, Exclusion, Hue, Saturation, Color, Luminosity }
public enum GridKind { None, Square, HexFlat, HexPoint, Isometric }
public enum Clip { None, Land, Water }

public enum BiomeDecor { None, Broadleaf, Conifers, Jungle, Rocks, Marsh, Desert, Snow }

/// <summary>Project-scoped biome. A stroke stores the stable ID in Item.Asset.</summary>
public sealed record BiomeDefinition(string Id, string Name, string Texture, BiomeDecor Decoration = BiomeDecor.None,
    float Density = .6f, float Scale = 1, float Roughness = .5f, float DetailScale = 1,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Transition = null, float Spacing = 1)
{
    public static IReadOnlyList<string> Textures { get; } = Array.AsReadOnly<string>(
        ["grass", "forest", "jungle", "desert", "sand", "rock", "snow", "ice",
         "swamp", "earth", "volcano", "lava", "ocean", "river", "parchment", "wood", "cobble", "dungeon"]);

    public static List<BiomeDefinition> Defaults() =>
    [
        new("bio-forest", "Forêt de feuillus", "forest", BiomeDecor.Broadleaf, .82f, .86f, .61f, Transition: .5f),
        new("bio-taiga", "Taïga", "forest", BiomeDecor.Conifers, .88f, .70f, .72f, .91f, Transition: .5f),
        new("bio-jungle", "Jungle", "jungle", BiomeDecor.Jungle, .85f, .93f, .68f, 1.05f, Transition: .5f),
        new("bio-rock", "Rocailles", "rock", BiomeDecor.Rocks, .46f, .75f, .75f, Transition: .5f),
        new("bio-marsh", "Marais", "swamp", BiomeDecor.Marsh, .57f, .85f, .84f, .86f, Transition: .5f),
        new("bio-desert", "Désert", "desert", BiomeDecor.Desert, .35f, 1.16f, .45f, Transition: .5f),
        new("bio-snow", "Toundra", "snow", BiomeDecor.Snow, .43f, .9f, .56f, Transition: .5f),
        new("bio-grass", "Prairie", "grass", BiomeDecor.None, .45f, .9f, .38f, Transition: .5f)
    ];
}

/// <summary>Deck and approach lengths in local rail widths. Does not change the gauge.</summary>
public sealed record RailBridgeSettings(float DeckWidth = 1.18f, float Approach = 1.65f, float PierSpacing = 5f);

/// <summary>Base fade strength, fractional height and local color integration of one stamp.</summary>
public sealed record GroundingSettings(float Fade = .32f, float Depth = .19f, float Tint = .18f);

public sealed record Item
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? Group { get; init; }
    public Kind Kind { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public PathStyle Style { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? FillOpacity { get; init; }
    // The closing border comes first, followed by the contributing strokes. Never mutate in place.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid[]? BorderIds { get; init; }
    // One source outline for each subdivision, newest first. The corresponding
    // divider IDs precede the original boundary IDs in BorderIds.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Pt[][]? SplitOutlines { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Detached { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AutoBridge { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IslandRail { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RailBridgeSettings? RailBridge { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GroundingSettings? Grounding { get; init; }
    [JsonIgnore] public bool HasBridges => Kind == Kind.Road && !Dashed &&
        (AutoBridge ?? (Style != PathStyle.Classic || Clip == Clip.Land));
    public Pt[] Points { get; init; } = [];
    public Pt[]? HandlesIn { get; init; }
    public Pt[]? HandlesOut { get; init; }
    public float[]? Pressure { get; init; }
    // Optional so archived strokes preserve their exact brush profile.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? NaturalEdge { get; init; }
    public float TextureScale { get; init; } = 1;
    public Pt TextureOffset { get; init; }
    public int TextAlign { get; init; } = 1;
    public float Tracking { get; init; }
    public float LineHeight { get; init; } = 1;
    public float Arc { get; init; }
    public float Glow { get; init; }
    public float Size { get; init; } = 80;
    public float Angle { get; init; }
    public float Opacity { get; init; } = 1;
    public float Roughness { get; init; } = .45f;
    public float Softness { get; init; } = .25f;
    public bool FlipX { get; init; }
    public bool FlipY { get; init; }
    public bool Locked { get; init; }
    public bool Secret { get; init; }
    public Clip Clip { get; init; }
    public string Asset { get; init; } = "";
    public string Text { get; init; } = "";
    public string Font { get; init; } = "Georgia";
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Shadow { get; init; } = true;
    public bool Outline { get; init; } = true;
    public bool Dashed { get; init; }
    public bool Smooth { get; init; } = true;
    public string Color { get; init; } = "#372B24";
    public float Saturation { get; init; } = 1;
    public float Brightness { get; init; } = 1;
    public float Hue { get; init; }
    public float Contrast { get; init; } = 1;
}

public sealed record Layer
{
    public float Saturation { get; set; } = 1;
    public float Brightness { get; set; } = 1;
    public float Sepia { get; set; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }
    public bool Secret { get; set; }
    public bool MaskEnabled { get; set; } = true;
    public string Folder { get; set; } = "";
    public bool MaskInverted { get; set; }
    public Clip Clip { get; set; }
    public bool SortY { get; set; }
    public float Opacity { get; set; } = 1;
    public Blend Blend { get; set; }
    // Replayable surface edits. They texture the terrain itself and never participate
    // in object picking, grouping, sorting, transformations or placement collisions.
    public List<Item> Ground { get; set; } = [];
    public List<Item> Items { get; set; } = [];
}
public sealed record Lore(string Type, string Name, string Notes, Pt Position, bool Secret, int Year);
public sealed record AssetInfo(string Author = "", string License = "", string Collection = "", string Tags = "", bool Favorite = false, float Width = 96, float AnchorX = .5f, float AnchorY = .5f);
public sealed record BrushPreset(string Name, Kind Kind, string Texture, string Color,
    float Size, float Opacity, float Softness, float Roughness, float Angle, Clip Clip, bool Pen,
    float TextureScale = 1, Pt TextureOffset = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? NaturalEdge = null);
public sealed record Map
{
    public string Name { get; set; } = "Terres inconnues";
    public int Width { get; set; } = 2400;
    public int Height { get; set; } = 1600;
    public int Seed { get; set; } = 42;
    public string Land { get; set; } = "grass";
    public string Ocean { get; set; } = "ocean";
    public float Coast { get; set; } = 1;
    public float Saturation { get; set; } = 1;
    public float Brightness { get; set; } = 1;
    public float Sepia { get; set; }
    public float Vignette { get; set; }
    public GridKind Grid { get; set; }
    public float Cell { get; set; } = 100;
    public string GridColor { get; set; } = "#261E29";
    public float GridOpacity { get; set; } = .35f;
    public float UnitsPerCell { get; set; } = 1;
    public string Unit { get; set; } = "km";
    public List<Layer> Layers { get; set; } = [new() { Name = "Terrain" }];
    public List<BrushPreset> Brushes { get; set; } = [];
    public List<BiomeDefinition> Biomes { get; set; } = BiomeDefinition.Defaults();
    public List<Lore> World { get; set; } = [];
    public WorldState Campaign { get; set; } = new();
    public Dictionary<string, string> AssetNames { get; set; } = [];
    public Dictionary<string, AssetInfo> Catalog { get; set; } = [];
    [JsonIgnore] public Dictionary<string, byte[]> Assets { get; set; } = [];
    public Map Copy() => this with
    {
        Layers = Layers.Select(l => l with { Items = [.. l.Items], Ground = [.. l.Ground] }).ToList(),
        AssetNames = new(AssetNames),
        Assets = new(Assets),
        Catalog = new(Catalog),
        Brushes = [.. Brushes],
        Biomes = [.. Biomes],
        World = [.. World],
        Campaign = Campaign.Copy()
    };
}
