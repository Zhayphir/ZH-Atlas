namespace ZHAtlas.Core;

/// <summary>Builds transient, ordinary drawing layers for the editor and all image exporters.</summary>
public static class WorldAtlas
{
    public const string FogColor = "#1C1D29";
    public static bool HasFog(Map map) => map.Campaign.ProjectedFog || map.Campaign.Fog.Count > 0;

    public static void Validate(Map map)
    {
        static void Require(bool condition)
        {
            if (!condition) throw new InvalidDataException("Invalid world history or fog geometry");
        }
        static bool Polygon(Pt[]? points) => points is { Length: >= 3 } &&
            points.All(p => Math.Abs(p.X) <= 131072 && Math.Abs(p.Y) <= 131072) &&
            points.Distinct().Take(3).Count() == 3;
        var state = map.Campaign ?? throw new InvalidDataException("Missing world history");
        bool Entity(int index) => index >= 0 && index < map.World.Count;
        Require(Enum.IsDefined(state.Theme));
        if (state.Territories == null || state.Relations == null || state.Fog == null ||
            state.Subjects == null || state.InitialBorders == null)
            throw new InvalidDataException("Missing world data");
        // An item can be deleted without removing its link. Such orphaned IDs never draw.
        Require(state.Subjects.Values.All(Entity));
        foreach (var t in state.Territories)
            Require(t != null && Entity(t.Owner) && Enum.IsDefined(t.Theme) && t.Theme != AtlasTheme.Geography &&
                t.Color is { Length: 7 } && t.Color[0] == '#' && t.Color.Skip(1).All(char.IsAsciiHexDigit) && Polygon(t.Points));
        foreach (var r in state.Relations)
            Require(r != null && Entity(r.From) && Entity(r.To) && r.From != r.To &&
                Enum.IsDefined(r.Kind) && (r.Until == null || r.Until >= r.Year));
        foreach (var fog in state.Fog) Require(fog != null && Polygon(fog.Points));
    }

    public static void DeleteRecord(Map map, int index)
    {
        int Remap(int value) => value > index ? value - 1 : value;
        var state = map.Campaign;
        // Deleting a non-public record must not declassify the surviving artwork.
        if (!Visible(map, index, true))
        {
            void Protect(List<Item> entries)
            {
                for (int n = 0; n < entries.Count; ++n)
                {
                    var item = entries[n];
                    if (state.Subjects.GetValueOrDefault(item.Id, -1) == index || state.InitialBorders.Contains(item.Id))
                        entries[n] = item with { Secret = true };
                }
            }
            foreach (var layer in map.Layers) { Protect(layer.Items); Protect(layer.Ground); }
        }
        map.World.RemoveAt(index);
        state.Subjects = state.Subjects.Where(pair => pair.Value != index)
            .ToDictionary(pair => pair.Key, pair => Remap(pair.Value));
        state.Territories = state.Territories.Where(t => t.Owner != index)
            .Select(t => t with { Owner = Remap(t.Owner) }).ToList();
        state.Relations = state.Relations.Where(r => r.From != index && r.To != index)
            .Select(r => r with { From = Remap(r.From), To = Remap(r.To) }).ToList();
    }

    // Use non-zero winding, matching the renderer. Mark boundary points as hidden too.
    /// <summary>Nonzero winding, including the polygon edges. A retraced bridge can connect holes.</summary>
    public static bool Inside(Pt point, Pt[] polygon)
    {
        if (polygon.Length < 3) return false;
        int winding = 0;
        Pt a = polygon[^1];
        foreach (var b in polygon)
        {
            double cross = ((double)b.X - a.X) * (point.Y - a.Y) - ((double)b.Y - a.Y) * (point.X - a.X);
            if (Math.Abs(cross) < .0001 && point.X >= Math.Min(a.X, b.X) && point.X <= Math.Max(a.X, b.X)
                && point.Y >= Math.Min(a.Y, b.Y) && point.Y <= Math.Max(a.Y, b.Y)) return true;
            if (a.Y <= point.Y && b.Y > point.Y && cross > 0) winding++;
            if (a.Y > point.Y && b.Y <= point.Y && cross < 0) winding--;
            a = b;
        }
        return winding != 0;
    }

    public static bool Visible(Map map, int index, bool player)
    {
        // A transient selection may omit world records. Fail closed on a dangling link.
        if ((uint)index >= (uint)map.World.Count) return false;
        var e = map.World[index];
        if (map.Campaign.Year is int date && e.Year > date) return false;
        return !player || !e.Secret && !map.Campaign.Fog.Any(f => Inside(e.Position, f.Points));
    }

    // A copied drawing no longer has its parent's ID. Freeze the current disclosure
    // decision onto it before replacing that ID. The caller also checks its source layer.
    public static bool Restricted(Map map, Item item)
    {
        var state = map.Campaign;
        if (item.Kind == Kind.Region && item.BorderIds is { } links)
        {
            var needed = links.ToHashSet();
            foreach (var layer in map.Layers)
                if (!layer.Secret)
                    foreach (var border in layer.Items)
                        if (border.Kind == Kind.Border && needed.Contains(border.Id) && !Restricted(map, border))
                            needed.Remove(border.Id);
            if (needed.Count != 0) return true;
        }
        return item.Secret ||
            state.Subjects.TryGetValue(item.Id, out int subject) && !Visible(map, subject, true) ||
            state.InitialBorders.Contains(item.Id) &&
                (state.Subjects.Values.Distinct().Any(i => !Visible(map, i, true)) ||
                 state.Territories.Any(t => t.Secret && t.LandOnly));
    }

    public static IEnumerable<Lore> Records(Map map, bool player) =>
        map.World.Where((_, i) => Visible(map, i, player));

    public static bool Active(Treaty r, int? year) =>
        year is int date ? date >= r.Year && (r.Until == null || date <= r.Until) : r.Until == null;

    public static IEnumerable<Treaty> Relations(Map map, bool player) =>
        map.Campaign.Relations.Where(r => (!player || !r.Secret) && Active(r, map.Campaign.Year)
            && Visible(map, r.From, player) && Visible(map, r.To, player));

    public static IEnumerable<Territory> Territories(Map map, bool player)
    {
        var state = map.Campaign;
        // Remove classified entries before selecting the latest year. A secret change must
        // never be detectable by the disappearance of a previously public border.
        return state.Territories.Where(t => t.Theme == state.Theme && (!player || !t.Secret) &&
            (state.Year == null || t.Year <= state.Year) && Visible(map, t.Owner, player))
            .GroupBy(t => t.Owner).SelectMany(group =>
            {
                int latest = group.Max(t => t.Year);
                return group.Where(t => t.Year == latest);
            });
    }

    public static string TreatyColor(TreatyKind kind) => kind switch
    {
        TreatyKind.Alliance => "#48A478",
        TreatyKind.War => "#C4484D",
        TreatyKind.Trade => "#D09C34",
        TreatyKind.Neutrality => "#7398B2",
        TreatyKind.Rivalry => "#CA7849",
        TreatyKind.Vassalage => "#9453A9",
        TreatyKind.Jurisdiction => "#6D8193",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>
    /// The result is for immediate drawing only. Player output must still be flattened.
    /// Fog is a final opaque mask, never a replacement for classifying secret objects.
    /// </summary>
    public static Map Project(Map map, bool player)
    {
        var state = map.Campaign;
        if (state.ProjectedForPlayer is bool projection)
        {
            if (player && !projection) throw new InvalidOperationException("Player projection needs the original map");
            return map;
        }
        bool fog = HasFog(map);
        if (!player && !fog && state.Theme == AtlasTheme.Geography &&
            (state.Year == null || state.Subjects.Count == 0)) return map;
        var excluded = state.Subjects.Values.Distinct().Where(i => !Visible(map, i, player)).ToHashSet();
        bool hideBorders = state.Theme == AtlasTheme.Politics || excluded.Count != 0 ||
            player && state.Territories.Any(t => t.Secret && t.LandOnly);
        bool Include(Item item) => !(player && item.Secret) &&
            !(hideBorders && state.InitialBorders.Contains(item.Id)) &&
            !(state.Subjects.TryGetValue(item.Id, out int subject) && excluded.Contains(subject));
        // Never reveal the shape of a private or missing parent through its linked surface.
        HashSet<Guid>? publicBorders = null;
        bool IncludeGeometry(Item item)
        {
            if (!Include(item)) return false;
            if (!player || item.BorderIds == null) return true;
            publicBorders ??= map.Layers.Where(l => !l.Secret).SelectMany(l => l.Items)
                .Where(i => i.Kind == Kind.Border && Include(i)).Select(i => i.Id).ToHashSet();
            return item.BorderIds.All(publicBorders.Contains);
        }
        var result = map with
        {
            Campaign = new() { ProjectedForPlayer = player, ProjectedFog = fog },
            World = [],
            Layers = player || excluded.Count > 0 || hideBorders && state.InitialBorders.Count != 0
                ? map.Layers.Where(l => !player || l.Visible && !l.Secret && l.Opacity > 0)
                    .Select(l => l with
                    {
                        // Contradictory land/water clips cannot contribute any
                        // visible pigment, biome definition or imported image.
                        Ground = l.Ground.Where(i => Include(i) && (!player || i.Opacity > 0 &&
                            (l.Clip == Clip.None || i.Clip == Clip.None || i.Clip == l.Clip))).ToList(),
                        Items = l.Items.Where(IncludeGeometry)
                            .Select(i => player && i.SplitOutlines != null ? i with { SplitOutlines = null } : i).ToList()
                    }).ToList()
                : [.. map.Layers]
        };
        if (player)
        {
            var visible = result.Layers.SelectMany(l => l.Items.Concat(l.Ground));
            var biomes = visible.Where(i => i.Kind == Kind.Biome && i.Opacity > 0).Select(i => i.Asset).ToHashSet();
            result.Biomes = map.Biomes.Where(b => biomes.Contains(b.Id)).Select(b => b with { Name = "Biome" }).ToList();
            var used = visible.Where(i => i.Kind != Kind.Biome).Select(i => i.Asset)
                .Append(map.Land).Append(map.Ocean).Where(id => id.StartsWith("u-", StringComparison.Ordinal)).ToHashSet();
            result.Assets = map.Assets.Where(pair => used.Contains(pair.Key)).ToDictionary();
            result.AssetNames = [];
            result.Catalog = [];
            result.Brushes = [];
        }
        float unit = Math.Max(.3f, Math.Min(map.Width, map.Height) / 1500f);
        if (state.Theme != AtlasTheme.Geography)
        {
            var thematic = new Layer { Name = state.Theme.ToString(), Locked = true };
            foreach (var t in Territories(map, player))
            {
                thematic.Items.Add(new Item
                {
                    Kind = t.LandOnly ? Kind.Paint : Kind.Region,
                    Points = t.Points,
                    Color = t.Color,
                    Clip = t.LandOnly ? Clip.Land : Clip.None,
                    Roughness = 0,
                    Size = t.LandOnly ? 0 : 4 * unit,
                    Smooth = false,
                    Shadow = false,
                    Opacity = .39f
                });
            }
            if (state.Theme is AtlasTheme.Diplomacy or AtlasTheme.Economy or AtlasTheme.Military)
                foreach (var r in Relations(map, player))
                {
                    if (state.Theme == AtlasTheme.Economy && r.Kind != TreatyKind.Trade ||
                        state.Theme == AtlasTheme.Military && r.Kind is not (TreatyKind.War or TreatyKind.Alliance)) continue;
                    thematic.Items.Add(new Item
                    {
                        Kind = Kind.Line,
                        Points = [map.World[r.From].Position, map.World[r.To].Position],
                        Color = TreatyColor(r.Kind),
                        Size = 6 * unit,
                        Smooth = false,
                        Shadow = false,
                        Dashed = r.Kind is TreatyKind.War or TreatyKind.Trade or TreatyKind.Rivalry
                    });
                }
            if (thematic.Items.Count != 0) result.Layers.Add(thematic);
        }
        if (fog)
        {
            var mask = new Layer { Name = "Fog", Locked = true };
            foreach (var zone in state.Fog)
                mask.Items.Add(new Item
                {
                    Kind = Kind.Region,
                    Points = zone.Points,
                    Color = FogColor,
                    Opacity = player ? 1 : .42f,
                    Shadow = false,
                    Smooth = false,
                    Size = 4 * unit,
                    Outline = !player,
                    Dashed = !player
                });
            result.Layers.Add(mask);
        }
        return result;
    }
}
