using System.IO.Compression;
using System.Text.Json;
using SkiaSharp;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Export;

public static partial class Exporter
{
    public static void SaveArchive(string file, Map map, Options options, bool byLayer,
        IProgress<int>? progress = null, CancellationToken token = default)
    {
        if (options.Width is < 1 or > 65536 || options.Height is < 1 or > 65536) throw new ArgumentOutOfRangeException(nameof(options));
        if (options.Player && byLayer && WorldAtlas.HasFog(map))
            throw new InvalidOperationException("Player fog requires a flattened export.");
        map = WorldAtlas.Project(map, options.Player);
        var pending = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var renderer = new MapRenderer();
            using (var zip = ZipFile.Open(pending, ZipArchiveMode.Create))
            {
                if (byLayer)
                {
                    var layers = map.Layers.Where(l => l.Visible && (!options.Player || !l.Secret)).ToList();
                    if (layers.Count == 0) throw new InvalidOperationException("No visible layers.");
                    for (int i = 0; i < layers.Count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        using var output = zip.CreateEntry($"layer-{i + 1:D4}.png", CompressionLevel.NoCompression).Open();
                        // Keep global coastline geometry, but only the chosen
                        // layer's art and ground journal, exactly once.
                        var layer = layers[i];
                        var terrain = map.Layers.Select(l => ReferenceEquals(l, layer) ? l : l with
                        {
                            Ground = [],
                            Items = l.Items.Where(o => o.Kind is Kind.Land or Kind.Water).ToList()
                        }).ToList();
                        Png(renderer, output, map with { Layers = terrain }, options, null, token);
                        progress?.Report((i + 1) * 99 / layers.Count);
                    }
                }
                else
                {
                    int y = 0;
                    using (var index = zip.CreateEntry("tiles.json").Open())
                        JsonSerializer.Serialize(index, new { options.Width, options.Height, TileWidth = 1024, TileHeight = BandRows(options) });
                    RenderBands(renderer, map, options, progress, token, (band, guard, rows) =>
                    {
                        for (int x = 0; x < options.Width; x += 1024)
                        {
                            token.ThrowIfCancellationRequested();
                            var rect = SKRectI.Create(x, guard, Math.Min(options.Width - x, 1024), rows);
                            using var tile = new SKBitmap();
                            if (!band.ExtractSubset(tile, rect)) throw new InvalidOperationException("Tile extraction failed");
                            using var data = tile.Encode(SKEncodedImageFormat.Png, 100);
                            using var dest = zip.CreateEntry($"x{x:D5}-y{y:D5}.png", CompressionLevel.NoCompression).Open();
                            data.SaveTo(dest);
                        }
                        y += rows;
                    });
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(pending, file, true);
            progress?.Report(100);
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }
}
