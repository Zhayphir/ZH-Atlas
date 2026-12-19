using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

public sealed partial class MapRenderer
{
    // Decoration is a small, closed set of bundled illustrators' assets. Neither
    // biome names nor IDs are file names. No user asset lookup is possible here.
    private readonly Map _biomeArt = new();
    private static readonly string[][] BiomeArt =
    [
        [],
        ["zh-oak", "zh-forest", "zh-woodlands-aspens", "zh-oak", "zh-woodlands-rowans"],
        ["zh-fir", "zh-woodlands-cedars", "zh-fir", "zh-woodlands-larches"],
        ["zh-palm", "zh-woodlands-banana", "zh-woodlands-vines", "zh-woodlands-ferns"],
        ["zh-stones", "zh-alpine-rockfall", "zh-basalt", "zh-geology-limestone"],
        ["zh-wetlands-cattails", "zh-wetlands-reeds", "zh-wetlands-cypress", "zh-wetlands-irises"],
        ["zh-dunes", "zh-drylands-dune", "zh-drylands-agave", "zh-drylands-cactus"],
        ["zh-polar-firs", "zh-winterwood", "zh-polar-drift", "zh-polar-tundra"]
    ];

    /// <summary>Texture and natural detail sample. The caller owns the returned bitmap.
    /// Does not change the renderer's terrain snapshot or invalidate the preview.</summary>
    public SKBitmap BiomePreview(BiomeDefinition definition, int size = 96, bool showEdges = false,
        BiomeDefinition? neighbour = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (size is < 1 or > 2048) throw new ArgumentOutOfRangeException(nameof(size));
        var result = new SKBitmap(size, size);
        try
        {
            using var canvas = new SKCanvas(result);
            if (showEdges)
            {
                // Two distinct dabs separated by a narrow gap demonstrate the
                // real join and contour noise without touching the map cache.
                var map = new Map { Width = 224, Height = 224, Biomes = [definition] };
                canvas.Scale(size / 224f);
                canvas.Clear(new SKColor(73, 73, 81));
                Item Dab(float x, float y) => new()
                {
                    Kind = Kind.Biome, Asset = definition.Id, Size = 94, Clip = Clip.Land, Points = [new(x, y)]
                };
                List<Item> dabs = [Dab(69, 139), Dab(155, 85)];
                if (neighbour != null)
                {
                    var baseStroke = Dab(112, 112) with { Size = 400, Asset = neighbour.Id };
                    var under = new BiomeField(map, neighbour, [baseStroke], false,
                        definition.Transition != null && neighbour.Transition != null ? [.. dabs] : null);
                    using var ground = under.Mask;
                    PaintBiomeField(canvas, map, neighbour, under, null);
                }
                var field = new BiomeField(map, definition, dabs, false);
                using var mask = field.Mask;
                PaintBiomeField(canvas, map, definition, field, null);
            }
            else
            {
                canvas.Scale(size / 128f);
                canvas.Clear(SKColors.Transparent);
                BiomeMaterial(canvas, definition, 42, 128, 128, null);
            }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    // Stable across processes and independent of block order, camera and revisions.
    private static uint BiomeHash(uint seed, int x, int y)
    {
        unchecked
        {
            uint bits = seed ^ ((uint)x * 0x9e3779b9) ^ ((uint)y * 0x85ebca6b);
            bits ^= bits >> 16;
            bits *= 0x7feb352d;
            bits ^= bits >> 15;
            bits *= 0x846ca68b;
            return bits ^ (bits >> 16);
        }
    }

    private static uint BiomeSeed(string id, int seed)
    {
        uint hash = (uint)seed;
        foreach (char ch in id) hash = unchecked((hash ^ ch) * 16777619);
        return hash;
    }

    private void BiomeMaterial(SKCanvas canvas, BiomeDefinition definition, int seed, int width, int height,
        Func<float, float, float>? detailChance)
    {
        using var pattern = Texture(definition.Texture).ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat,
            Sampling, SKMatrix.CreateScale(definition.Scale, definition.Scale));
        using var material = new SKPaint { Shader = pattern };
        canvas.DrawPaint(material);
        if (definition.Density <= 0 || definition.Decoration == BiomeDecor.None) return;

        string[] art = BiomeArt[(int)definition.Decoration];
        var salt = BiomeSeed(definition.Id, seed);
        // A jittered world lattice, traversed from north to south. Bound the total
        // number of candidates on huge maps, independently of the export scale.
        float limit = MathF.Sqrt((float)width * height / 120000);
        float scale = Math.Max(22 * definition.DetailScale, limit);
        float step = Math.Max(scale * definition.Spacing, limit);
        var clip = canvas.LocalClipBounds;
        clip.Inflate(scale * 2.5f, scale * 2.5f);
        int x0 = (int)MathF.Floor(Math.Max(0, clip.Left) / step);
        int x1 = (int)MathF.Ceiling(Math.Min(width, clip.Right) / step);
        int y0 = (int)MathF.Floor(Math.Max(0, clip.Top) / step);
        int y1 = (int)MathF.Ceiling(Math.Min(height, clip.Bottom) / step);
        var stamps = new Item?[art.Length];
        for (int i = 0; i < art.Length; i++)
        {
            var item = new Item { Kind = Kind.Stamp, Asset = art[i], Points = [default], Outline = false, Shadow = false };
            if (_sprites.TryExtent(_biomeArt, item, out _)) stamps[i] = item;
        }
        for (int y = y0; y < y1; y++)
        for (int x = x0; x < x1; x++)
        {
            uint h = BiomeHash(salt, x, y);
            if ((h & 65535) >= definition.Density * 65536) continue;
            float cx = (x + .12f + ((h >> 16) & 255) * (.76f / 255)) * step;
            float cy = (y + .16f + (h >> 24) * (.68f / 255)) * step;
            float chance = detailChance?.Invoke(cx, cy) ?? 1;
            if ((h & 65535) >= definition.Density * chance * 65536) continue;
            uint variant = BiomeHash(salt ^ 0x17be82f5, x, y);
            var source = stamps[variant % (uint)stamps.Length];
            if (source == null) continue;
            float size = (.86f + (variant >> 16) * (.61f / 65535)) * scale;
            if (definition.Transition != null) size *= .7f + .3f * chance;
            _sprites.Draw(canvas, _biomeArt, source with { Points = [new(cx, cy)], Size = size });
        }
    }
}
