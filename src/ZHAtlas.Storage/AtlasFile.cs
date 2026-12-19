using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Storage;

public static class AtlasFile
{
    const int MiB = 1024 * 1024;
    const int MaxEntry = 64 * MiB;
    const long MaxTotal = 512L * MiB;
    const long MaxPixels = 96_000_000;
    const int ProjectVersion = 2;
    const int PackVersion = 1;
    static readonly JsonSerializerOptions Json = new()
    {
        MaxDepth = 24,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(info =>
        {
            if (info.Type == typeof(Layer))
                info.Properties.Single(p => p.Name == nameof(Layer.Ground)).CustomConverter = new GroundLog();
        })
    };

    // Item normally creates an ID when absent. A missing ID here could silently
    // break a secret subject link. Require explicit IDs only in the new journal,
    // preserving the existing reader for legacy objects and layers without it.
    sealed class GroundLog : JsonConverter<List<Item>>
    {
        static readonly JsonSerializerOptions Strict = new()
        {
            MaxDepth = 23,
            AllowDuplicateProperties = false,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(info =>
            {
                if (info.Type == typeof(Item))
                    info.Properties.Single(p => p.Name == nameof(Item.Id)).IsRequired = true;
            })
        };
        public override List<Item>? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            try { return JsonSerializer.Deserialize<List<Item>>(ref reader, Strict); }
            catch (JsonException ex) { throw new InvalidDataException("Invalid ground journal", ex); }
        }
        public override void Write(Utf8JsonWriter writer, List<Item> value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value, options);
    }
    sealed record Index(string Type, int Version, Dictionary<string, string> Sha256);
    sealed record Header(Map Document, Guid[] Order);
    static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    static void Require(bool condition, string message = "Invalid ZH Atlas data")
    {
        if (!condition) throw new InvalidDataException(message);
    }
    public static long CheckImage(byte[] bytes)
    {
        Require(bytes.Length is > 0 and <= MaxEntry, "Image exceeds the file budget");
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        Require(codec != null && codec.EncodedFormat is SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp, "PNG, JPEG or WebP expected");
        var size = codec!.Info;
        long pixels = (long)size.Width * size.Height;
        Require(size.Width is > 0 and <= 16384 && size.Height is > 0 and <= 16384 && pixels <= 32_000_000, "Image exceeds the pixel budget");
        using var test = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        Require(codec.GetPixels(test.Info, test.GetPixels()) == SKCodecResult.Success, "Image decode failed");
        return pixels;
    }
    public static string Import(Map map, string file)
    {
        Require(new FileInfo(file).Length <= (file.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? SafeSvg.MaxBytes : MaxEntry));
        var bytes = File.ReadAllBytes(file);
        if (file.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) bytes = SafeSvg.Rasterize(bytes);
        return Add(map, bytes, Path.GetFileNameWithoutExtension(file));
    }
    public static string Add(Map map, byte[] data, string name)
    {
        Require(name is { Length: > 0 and <= 512 });
        var id = "u-" + Digest(data);
        if (map.Assets.ContainsKey(id)) return id;
        Require(CheckImage(data) + map.Assets.Values.Sum(Pixels) <= MaxPixels && map.Assets.Values.Sum(v => (long)v.Length) + data.Length <= MaxTotal - MaxEntry, "Image budget exceeded");
        map.Assets[id] = data;
        map.AssetNames[id] = name;
        return id;
    }
    static long Pixels(byte[] data)
    {
        using var codec = SKCodec.Create(new MemoryStream(data, false));
        return (long)codec.Info.Width * codec.Info.Height;
    }
    public static void Save(string file, Map map, byte[] thumbnail)
    {
        Validate(map);
        var header = new Header(map with { Layers = [], World = [], Campaign = new() }, map.Layers.Select(l => l.Id).ToArray());
        var parts = AssetParts(map);
        parts.Add("project.json", JsonSerializer.SerializeToUtf8Bytes(header, Json));
        parts.Add("worldbuilding/entities.json", JsonSerializer.SerializeToUtf8Bytes(map.World, Json));
        parts.Add("worldbuilding/campaign.json", JsonSerializer.SerializeToUtf8Bytes(map.Campaign, Json));
        parts.Add("thumbnail.png", thumbnail);
        foreach (var l in map.Layers) parts.Add($"layers/{l.Id:N}.json", JsonSerializer.SerializeToUtf8Bytes(l, Json));
        Write(file, "zhatlas", parts);
    }
    static Dictionary<string, byte[]> AssetParts(Map map) => map.Assets.ToDictionary(a => "assets/" + a.Key + ".img", a => a.Value);
    public static void SavePack(string file, Map map)
    {
        var parts = AssetParts(map);
        parts.Add("catalog.json", JsonSerializer.SerializeToUtf8Bytes(map.AssetNames, Json));
        parts.Add("metadata.json", JsonSerializer.SerializeToUtf8Bytes(map.Catalog, Json));
        Write(file, "zhpack", parts);
    }
    public static void SavePack(string file, Map map, IEnumerable<string> selected)
    {
        var pack = new Map();
        foreach (var id in selected.Distinct())
        {
            Require(map.Assets.ContainsKey(id) && map.AssetNames.ContainsKey(id));
            pack.Assets[id] = map.Assets[id];
            pack.AssetNames[id] = map.AssetNames[id];
            if (map.Catalog.TryGetValue(id, out var info)) pack.Catalog.Add(id, info);
        }
        Require(pack.Assets.Count > 0, "Empty pack");
        Validate(pack);
        SavePack(file, pack);
    }
    public static int LoadPack(string file, Map target)
    {
        var parts = Read(file, "zhpack", out _);
        var names = Take<Dictionary<string, string>>(parts, "catalog.json");
        var metadata = parts.ContainsKey("metadata.json") ? Take<Dictionary<string, AssetInfo>>(parts, "metadata.json") : [];
        var draft = target.Copy();
        foreach (var (id, name) in names)
        {
            Require(!string.IsNullOrEmpty(name) && name.Length <= 512);
            Require(Add(draft, Take(parts, "assets/" + id + ".img"), name) == id);
            if (metadata.TryGetValue(id, out var info) && !draft.Catalog.ContainsKey(id)) draft.Catalog.Add(id, info);
        }
        Require(parts.Count == 0 && metadata.Keys.All(names.ContainsKey));
        Validate(draft);
        int count = draft.Assets.Count - target.Assets.Count;
        target.AssetNames = draft.AssetNames;
        target.Catalog = draft.Catalog;
        target.Assets = draft.Assets;
        return count;
    }
    static void Write(string file, string type, Dictionary<string, byte[]> parts)
    {
        var manifest = new Index(type, type == "zhatlas" ? ProjectVersion : PackVersion, parts.ToDictionary(a => a.Key, a => Digest(a.Value)));
        parts.Add("manifest.json", JsonSerializer.SerializeToUtf8Bytes(manifest, Json));
        Require(parts.Count <= 32768 && parts.Values.All(b => b.Length <= MaxEntry) && parts.Values.Sum(b => (long)b.Length) <= MaxTotal, "Archive budget exceeded");
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
                {
                    foreach (string dir in new[] { "assets/", "textures/", "masks/", "layers/", "worldbuilding/" }) zip.CreateEntry(dir);
                    foreach (var (name, bytes) in parts)
                    {
                        using var stream = zip.CreateEntry(name, name.EndsWith(".json") ? CompressionLevel.Fastest : CompressionLevel.NoCompression).Open();
                        stream.Write(bytes);
                    }
                }
                output.Flush(true);
            }
            if (File.Exists(file)) File.Replace(temp, file, file + ".bak");
            else File.Move(temp, file);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    static byte[] Take(Dictionary<string, byte[]> parts, string key)
    {
        if (!parts.Remove(key, out var bytes)) throw new InvalidDataException("Missing " + key);
        return bytes;
    }
    static T Take<T>(Dictionary<string, byte[]> parts, string key) =>
        JsonSerializer.Deserialize<T>(Take(parts, key), Json) ?? throw new InvalidDataException(key);
    static Dictionary<string, byte[]> Read(string file, string type, out int version)
    {
        using var input = File.OpenRead(file);
        Require(input.Length <= MaxTotal + 16 * MiB);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        Require(zip.Entries.Count <= 32773);
        var parts = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long total = 0;
        foreach (var e in zip.Entries)
        {
            string path = e.FullName;
            if (path is "assets/" or "textures/" or "layers/" or "worldbuilding/" or "masks/") { Require(e.Length == 0); continue; }
            Require(path.Length <= 160 && Regex.IsMatch(path, @"\A(?:[a-z]+/)?[a-z0-9-]+\.(json|img|png)\z") && !parts.ContainsKey(path), "Invalid archive path");
            Require(e.Length <= MaxEntry && (total += e.Length) <= MaxTotal, "Archive budget exceeded");
            using var stream = e.Open();
            var bytes = new byte[(int)e.Length];
            stream.ReadExactly(bytes);
            Require(stream.ReadByte() == -1);
            parts.Add(path, bytes);
        }
        var index = Take<Index>(parts, "manifest.json");
        version = index.Version;
        Require(index.Type == type && version >= 1 && version <= (type == "zhatlas" ? ProjectVersion : PackVersion), "Unsupported format/version");
        Require(index.Sha256?.Count == parts.Count);
        foreach (var (key, bytes) in parts)
            Require(index.Sha256!.TryGetValue(key, out var hash) && Digest(bytes) == hash, "Integrity failure: " + key);
        return parts;
    }
    public static Map Load(string file, string? library = null)
    {
        var parts = Read(file, "zhatlas", out int version);
        var header = Take<Header>(parts, "project.json");
        var map = header.Document ?? throw new InvalidDataException();
        Require(header.Order is { Length: > 0 } && map.AssetNames != null);
        map.Layers = header.Order!.Select(id =>
        {
            var l = Take<Layer>(parts, $"layers/{id:N}.json");
            Require(l.Id == id);
            return l;
        }).ToList();
        map.World = Take<List<Lore>>(parts, "worldbuilding/entities.json");
        // v1 had no dated territories or fog. Missing campaign in v2 is a hard error.
        map.Campaign = version == 1 ? new WorldState() : Take<WorldState>(parts, "worldbuilding/campaign.json");
        long pixels = 0;
        foreach (var id in map.AssetNames!.Keys)
        {
            var bytes = Take(parts, "assets/" + id + ".img");
            Require(id == "u-" + Digest(bytes) && (pixels += CheckImage(bytes)) <= MaxPixels);
            map.Assets.Add(id, bytes);
        }
        _ = Take(parts, "thumbnail.png");
        Require(parts.Count == 0);
        Validate(map);
        if (library != null)
            foreach (var id in map.Layers.SelectMany(l => l.Items).Where(i => i.Kind == Kind.Stamp).Select(i => i.Asset).Distinct())
                Require(map.Assets.ContainsKey(id) || File.Exists(Path.Combine(library, id + ".png")), "Missing stamp: " + id);
        return map;
    }
    public static byte[] Thumbnail(string file)
    {
        using var input = File.OpenRead(file);
        Require(input.Length <= MaxTotal + 16 * MiB);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        var entry = zip.GetEntry("thumbnail.png") ?? throw new InvalidDataException();
        Require(entry.Length <= 4 * MiB);
        using var stream = entry.Open();
        var bytes = new byte[(int)entry.Length];
        stream.ReadExactly(bytes);
        Require(CheckImage(bytes) <= 1024 * 1024);
        return bytes;
    }

    // Every surviving descendant carries its subdivision history. A shared cut
    // must describe the same parent in all branches, even across different layers.
    sealed class Division(Item region, int level)
    {
        public readonly HashSet<Guid> Children = [];
        public int Incoming;
        public ReadOnlySpan<Guid> Dependencies => Sources(region, level);

        // Above a nested cut there is exactly one parent divider. At the root,
        // the remaining IDs are the original, ordered boundary strokes.
        static ReadOnlySpan<Guid> Sources(Item item, int index) =>
            index + 1 < item.SplitOutlines!.Length
                ? item.BorderIds.AsSpan(index + 1, 1)
                : item.BorderIds.AsSpan(index + 1);

        public bool Matches(Item item, int index) =>
            region.SplitOutlines!.Length - level == item.SplitOutlines!.Length - index &&
            Dependencies.SequenceEqual(Sources(item, index)) &&
            region.SplitOutlines[level].AsSpan().SequenceEqual(item.SplitOutlines[index]);
    }

    static void CheckDivisions(Dictionary<Guid, Division> cuts)
    {
        if (cuts.Count == 0) return;
        // An older divider can later serve as a simple boundary for another
        // province. Follow those dependencies for cycles, not for child counts.
        foreach (var cut in cuts.Values)
            foreach (var id in cut.Dependencies)
                if (cuts.TryGetValue(id, out var next)) next.Incoming++;
        Queue<Division> ready = new(cuts.Values.Where(c => c.Incoming == 0));
        int visited = 0;
        while (ready.TryDequeue(out var cut))
        {
            visited++;
            foreach (var id in cut.Dependencies)
                if (cuts.TryGetValue(id, out var next) && --next.Incoming == 0) ready.Enqueue(next);
        }
        Require(visited == cuts.Count, "Cyclic subdivision links");
    }

    static readonly Item GroundBiome = new() { Kind = Kind.Biome, Clip = Clip.Land };

    public static void Validate(Map m)
    {
        static bool Id(string? id) => id is { Length: <= 128 } && Regex.IsMatch(id, @"\A[a-zA-Z0-9_-]*\z");
        static bool Color(string? c) => c != null && Regex.IsMatch(c, @"\A#[a-fA-F0-9]{6}\z");
        static bool Position(Pt p) => Math.Abs(p.X) <= 131072 && Math.Abs(p.Y) <= 131072;
        static bool Outline(Pt[]? p) => p is { Length: >= 3 and <= 65536 } &&
            p.All(Position) && p.Distinct().Take(3).Count() == 3;
        static bool TextureTransform(float scale, Pt offset) => scale is >= .05f and <= 8 && Math.Abs(offset.X) <= 16384 && Math.Abs(offset.Y) <= 16384;
        static bool Unit(float x) => x is >= 0 and <= 1;
        Require(m.Width is >= 64 and <= 16384 && m.Height is >= 64 and <= 16384 && m.Name is { Length: > 0 and <= 256 });
        Require(Id(m.Land) && Id(m.Ocean) && m.Coast is >= 0 and <= 5 && Unit(m.Sepia) && Unit(m.Vignette)
            && m.Saturation is >= 0 and <= 3 && m.Brightness is >= 0 and <= 3 && m.Cell is >= 8 and <= 16384 && Color(m.GridColor)
            && Enum.IsDefined(m.Grid) && Unit(m.GridOpacity) && m.Unit is { Length: <= 64 } && m.UnitsPerCell is > 0 and <= 1e9f);
        Require(m.Layers is { Count: > 0 } && m.World != null && m.Assets != null && m.AssetNames != null && m.Catalog != null);
        foreach (var (key, info) in m.Catalog!) Require(m.Assets!.ContainsKey(key) && info != null &&
            info.Author is { Length: <= 512 } && info.License is { Length: <= 1024 } && info.Collection is { Length: <= 512 } &&
            info.Tags is { Length: <= 1024 } && info.Width is >= 1 and <= 1000 && Unit(info.AnchorX) && Unit(info.AnchorY));
        Require(m.Assets!.Count == m.AssetNames!.Count && m.AssetNames.All(kv => m.Assets.ContainsKey(kv.Key) && kv.Value is { Length: <= 512 }));
        foreach (var e in m.World!) Require(e != null && e.Name is { Length: <= 512 } && e.Type is { Length: <= 256 } && e.Notes is { Length: <= 65536 } && Position(e.Position));
        WorldAtlas.Validate(m);
        Require(m.Biomes is { Count: > 0 }, "Missing biome library");
        var biomeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in m.Biomes!)
            Require(b != null && Id(b.Id) && b.Id.Length > 4 && b.Id.StartsWith("bio-", StringComparison.Ordinal)
                && biomeIds.Add(b.Id) && !string.IsNullOrWhiteSpace(b.Name) && b.Name.Length <= 100
                && !b.Name.Any(char.IsControl) && BiomeDefinition.Textures.Contains(b.Texture)
                && Enum.IsDefined(b.Decoration) && Unit(b.Density) && Unit(b.Roughness)
                && (b.Transition is null || Unit(b.Transition.Value)) && b.Spacing is >= .5f and <= 2
                && b.Scale is >= .1f and <= 5 && b.DetailScale is >= .4f and <= 3, "Invalid biome definition");
        Require(m.Brushes != null);
        foreach (var preset in m.Brushes!)
            Require(preset != null && preset.Name is { Length: > 0 and <= 128 } && Id(preset.Texture)
                && (preset.Texture.Length == 0 || m.Assets!.ContainsKey(preset.Texture) || !preset.Texture.StartsWith("u-", StringComparison.Ordinal))
                && Color(preset.Color) && preset.Size is >= 1 and <= 1000 && Unit(preset.Opacity)
                && Unit(preset.Softness) && Unit(preset.Roughness) && Math.Abs(preset.Angle) <= 360
                && TextureTransform(preset.TextureScale, preset.TextureOffset)
                && (preset.NaturalEdge == null || preset.Kind is Kind.Paint or Kind.Erase && Unit(preset.NaturalEdge.Value))
                && Enum.IsDefined(preset.Clip) && preset.Kind is Kind.Land or Kind.Water or Kind.MaskHide or Kind.MaskReveal or Kind.Paint or Kind.Erase);
        HashSet<Guid> ids = [], borders = [], referenced = [];
        Dictionary<Guid, Division> cuts = [];
        foreach (var l in m.Layers!)
        {
            Require(l != null && ids.Add(l.Id) && Unit(l.Opacity) && Unit(l.Sepia) && l.Brightness is >= 0 and <= 3 && l.Saturation is >= 0 and <= 3
                && Enum.IsDefined(l.Clip) && Enum.IsDefined(l.Blend) && l.Name is { Length: <= 256 } && l.Folder is { Length: <= 128 }
                && l.Items != null && l.Ground != null);
            // The replay log lives in the same checksummed layer as its objects.
            // Keep the old brush budgets, including fills with long retraced holes.
            foreach (var edit in l!.Ground!)
            {
                Require(edit != null && edit.Id != Guid.Empty && !edit.Locked && edit.Group == null &&
                    edit.Text == "" && edit.HandlesIn == null && edit.HandlesOut == null, "Invalid ground operation");
                if (edit!.Kind == Kind.Biome)
                {
                    // Ground biomes use the transition and surface transform of
                    // their definition. Do not accept unrelated object settings.
                    var clean = GroundBiome with
                    {
                        Id = edit.Id, Asset = edit.Asset ?? "", Points = edit.Points, Size = edit.Size, Secret = edit.Secret,
                        Opacity = edit.Opacity, Roughness = edit.Roughness, Softness = edit.Softness,
                        Color = edit.Color, Smooth = edit.Smooth
                    };
                    Require(edit == clean, "Invalid ground biome settings");
                    continue;
                }
                Require(edit.Kind is Kind.Paint or Kind.Erase &&
                    (edit.NaturalEdge == null || Unit(edit.NaturalEdge.Value)) &&
                    (edit.Asset == "" || edit.Kind == Kind.Paint && edit.Asset != null &&
                        (BiomeDefinition.Textures.Contains(edit.Asset) || edit.Asset.StartsWith("u-", StringComparison.Ordinal))) &&
                    (edit.Size != 0 || edit.Pressure == null && edit.Points is { Length: >= 3 } &&
                        edit.Points.Distinct().Take(3).Count() == 3), "Invalid ground operation");
            }
            Require(l.Items!.TrueForAll(i => i?.NaturalEdge == null), "Natural edges require a ground material");
            // Common path validates all numeric fields, pressure, asset references
            // and a single identity namespace across layers, objects and edits.
            foreach (var i in l.Items!.Concat(l.Ground))
            {
                Require(i != null && ids.Add(i.Id) && Enum.IsDefined(i.Kind) && Enum.IsDefined(i.Clip) && i.Points is { Length: > 0 }
                    && i.Points.All(Position) && Id(i.Asset) && Color(i.Color) && i.Font is { Length: <= 256 } && i.Text is { Length: <= 4096 }
                    && i.Size is >= 0 and <= 32768 && Math.Abs(i.Angle) <= 360000 && Unit(i.Opacity) && Unit(i.Softness) && Unit(i.Roughness)
                    && i.Saturation is >= 0 and <= 3 && i.Brightness is >= 0 and <= 3 && i.Hue is >= -360 and <= 360 && i.Contrast is >= 0 and <= 3);
                Require(PathStyles.Supports(i!.Kind, i.Style) &&
                    (i.FillOpacity == null || i.Kind == Kind.Region && Unit(i.FillOpacity.Value)), "Invalid path style");
                Require(!i.Detached || i.Kind == Kind.Region && i.BorderIds == null, "Invalid detached region");
                Require(i.AutoBridge == null || i.Kind == Kind.Road, "Invalid bridge setting");
                Require(i.RailBridge is not { } rail || i.Kind == Kind.Road && i.Style == PathStyle.Railway &&
                    rail.DeckWidth is >= 1 and <= 1.7f && rail.Approach is >= 0 and <= 4 &&
                    rail.PierSpacing is >= 2 and <= 12, "Invalid railway transition");
                Require(i.Grounding is not { } ground || i.Kind == Kind.Stamp && Unit(ground.Fade) &&
                    ground.Depth is >= .03f and <= .55f && Unit(ground.Tint), "Invalid stamp grounding");
                Require(!i.IslandRail || i.Kind == Kind.Road && i.Style == PathStyle.Railway &&
                    i.Clip == Clip.Land && !i.Dashed, "Invalid island railway");
                Require(i.BorderIds == null || i.Kind == Kind.Region && i.BorderIds.Length is >= 1 and <= 2048 &&
                    i.BorderIds.All(id => id != Guid.Empty && id != i.Id) &&
                    i.BorderIds.Distinct().Count() == i.BorderIds.Length, "Invalid region border links");
                if (i.Kind == Kind.Border) borders.Add(i.Id);
                if (i.BorderIds != null) referenced.UnionWith(i.BorderIds);
                if (i.SplitOutlines is { } ancestors)
                {
                    Require(i.Kind == Kind.Region && i.Clip == Clip.Land && !i.Smooth &&
                        ancestors.Length is >= 1 and <= 16 && i.BorderIds?.Length >= ancestors.Length &&
                        Outline(i.Points), "Invalid subdivided region");
                    int total = 0;
                    Guid child = i.Id;
                    for (int level = 0; level < ancestors.Length; level++)
                    {
                        var outline = ancestors[level];
                        Require(Outline(outline) && (total += outline.Length) <= 250000, "Invalid subdivision outline");
                        Guid divider = i.BorderIds![level];
                        if (!cuts.TryGetValue(divider, out var cut)) cuts.Add(divider, cut = new Division(i, level));
                        else Require(cut.Matches(i, level), "Inconsistent subdivision ancestry");
                        cut.Children.Add(child);
                        Require(cut.Children.Count <= 2, "Too many direct subdivision children");
                        child = divider;
                    }
                }
                Require(TextureTransform(i.TextureScale, i.TextureOffset));
                Require(i.TextAlign is >= 0 and <= 2 && i.Tracking is >= -.15f and <= 2 &&
                    i.LineHeight is >= .5f and <= 4 && i.Arc is >= -330 and <= 330 && Unit(i.Glow));
                Require(i.HandlesIn == null && i.HandlesOut == null ||
                    i.HandlesIn?.Length == i.Points.Length && i.HandlesOut?.Length == i.Points.Length &&
                    i.HandlesIn.All(Position) && i.HandlesOut.All(Position), "Invalid curve handles");
                Require(i.Pressure == null || i.Pressure.Length == i.Points.Length && i.Pressure.All(v => v is >= .01f and <= 1), "Invalid width profile");
                if (i.Kind == Kind.Biome)
                    Require(biomeIds.Contains(i.Asset) && i.Clip == Clip.Land && i.Size >= 1 && i.Points.Length <= 65536 && i.Pressure == null
                        && i.HandlesIn == null && i.HandlesOut == null, "Invalid biome stroke");
                else if (i.Asset.StartsWith("u-", StringComparison.Ordinal)) Require(m.Assets.ContainsKey(i.Asset), "Missing custom image");
                if (i.Kind is Kind.Text or Kind.Stamp) Require(i.Size > 0);
                if (i.Kind is Kind.Line or Kind.River or Kind.Road or Kind.Border or Kind.Region) Require(i.Points.Length >= 2);
            }
        }
        Require(referenced.IsSubsetOf(borders), "Missing border for linked region");
        CheckDivisions(cuts);
    }
}
