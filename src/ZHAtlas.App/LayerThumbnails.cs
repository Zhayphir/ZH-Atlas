using System.Runtime.CompilerServices;
using System.Windows.Threading;
using SkiaSharp;

namespace ZHAtlas.App;

sealed partial class Studio
{
    sealed record LayerThumb(int Key, BitmapSource Image);
    sealed record ThumbPixels(int Width, int Height, int Stride, byte[] Bytes);

    readonly Dictionary<Guid, LayerThumb> layerThumbs = [];
    readonly DispatcherTimer thumbTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(180)
    };
    int thumbRequest;
    bool paintingThumbs;

    bool CanShowThumbnails => !home && !stopping && !player && !showLayerOptions && !focus &&
        layerHost is { IsLoaded: true, IsVisible: true };

    void QueueLayerThumbnails()
    {
        thumbRequest++;
        thumbTimer.Stop();
        if (!CanShowThumbnails) return;
        thumbTimer.Tick -= UpdateLayerThumbnails;
        thumbTimer.Tick += UpdateLayerThumbnails;
        thumbTimer.Start();
    }

    void StopLayerThumbnails()
    {
        thumbRequest++;
        thumbTimer.Stop();
        layerThumbs.Clear();
    }

    // Wait for interaction to settle. Never touch the foreground renderer, stage or
    // live asset collections on a worker. A ticket also covers audience changes.
    async void UpdateLayerThumbnails(object? sender, EventArgs e)
    {
        thumbTimer.Stop();
        if (!CanShowThumbnails || renderError != null) return;
        if (paintingThumbs || !FrameCurrent || gesture != null || tonePreview != null)
        {
            thumbTimer.Start();
            return;
        }
        int ticket = thumbRequest;
        var stack = layerStack;
        var document = Map;
        bool Ready() => ticket == thumbRequest && CanShowThumbnails && ReferenceEquals(document, Map) &&
            ReferenceEquals(layerStack, stack) && FrameCurrent;
        paintingThumbs = true;
        try
        {
            var visible = stack.Realized.ToHashSet();
            if (visible.Count == 0) return;
            var targets = document.Layers.Where(l => visible.Contains(l.Id)).OrderByDescending(l => l.Id == vm.Layer.Id).ToArray();
            foreach (var layer in targets)
            {
                if (!Ready()) return;
                if (layer.Items.Count == 0 && layer.Ground.Count == 0)
                {
                    layerThumbs.Remove(layer.Id);
                    stack.Present(layer.Id, null);
                    continue;
                }
                var (sample, key) = SampleLayer(document, layer);
                if (layerThumbs.TryGetValue(layer.Id, out var previous) && previous.Key == key)
                {
                    stack.Present(layer.Id, previous.Image);
                    continue;
                }
                var pixels = await Task.Run(() => DrawThumbnail(sample));
                if (!Ready()) return;
                var image = BitmapSource.Create(pixels.Width, pixels.Height, 96, 96, PixelFormats.Pbgra32,
                    null, pixels.Bytes, pixels.Stride);
                image.Freeze();
                stack.Present(layer.Id, image);
                layerThumbs[layer.Id] = new LayerThumb(key, image);
            }
            if (layerThumbs.Count > 96)
                foreach (var id in layerThumbs.Keys.Where(id => !visible.Contains(id)).Take(layerThumbs.Count - 96).ToArray())
                    layerThumbs.Remove(id);
        }
        catch (Exception error)
        {
            if (Ready()) status.Text = L("Échec de la miniature · ", "Thumbnail failed · ") + error.Message;
        }
        finally
        {
            paintingThumbs = false;
            if (CanShowThumbnails && !FrameCurrent && renderError == null) thumbTimer.Start();
        }
    }

    // Bound UI-thread work even for a hundred thousand objects. Copy references to
    // immutable items and their specific assets only, including first and last items.
    static (Map Map, int Key) SampleLayer(Map source, Layer layer)
    {
        // The journal shares the sample budget with the ordinary layer.
        // A layer with no journal retains the historical 1024-item sample.
        int count = Math.Min(layer.Items.Count, Math.Max(512, 1024 - layer.Ground.Count));
        int paints = Math.Min(layer.Ground.Count, 1024 - count);
        var copy = layer with
        {
            Visible = true, Opacity = 1, Blend = Blend.Normal,
            Items = new List<Item>(count), Ground = new List<Item>(paints)
        };
        var map = new Map
        {
            Width = source.Width, Height = source.Height, Land = source.Land, Ocean = source.Ocean,
            Seed = source.Seed, Coast = source.Coast, Layers = [copy], Biomes = [.. source.Biomes]
        };
        var hash = new HashCode();
        hash.Add(map.Width); hash.Add(map.Height); hash.Add(map.Seed);
        hash.Add(map.Land); hash.Add(map.Ocean); hash.Add(map.Coast);
        hash.Add(copy.MaskEnabled); hash.Add(copy.MaskInverted); hash.Add(copy.SortY);
        hash.Add(copy.Clip);
        hash.Add(copy.Saturation); hash.Add(copy.Brightness); hash.Add(copy.Sepia);
        hash.Add(layer.Items.Count);
        hash.Add(layer.Ground.Count);
        foreach (var biome in map.Biomes) hash.Add(biome);
        void Capture(List<Item> originals, List<Item> snapshot, int samples)
        {
            for (int j = 0; j < samples; j++)
            {
                int index = (int)((long)j * (originals.Count - 1) / Math.Max(1, samples - 1));
                var item = originals[index];
                snapshot.Add(item);
                hash.Add(RuntimeHelpers.GetHashCode(item));
                if (item.Asset.Length == 0 || !source.Assets.TryGetValue(item.Asset, out var data)) continue;
                map.Assets[item.Asset] = data;
                hash.Add(RuntimeHelpers.GetHashCode(data));
                if (source.Catalog.TryGetValue(item.Asset, out var info))
                {
                    map.Catalog[item.Asset] = info;
                    hash.Add(info);
                }
            }
        }
        Capture(layer.Ground, copy.Ground, paints);
        Capture(layer.Items, copy.Items, count);
        // Biomes and clipped paint depend on the common coast. Keep external
        // terrain in draw order as a mask only, never its paint or scenery.
        if (!copy.Items.Any(i => i.Kind is Kind.Land or Kind.Water) &&
            (copy.Clip != ZHAtlas.Core.Clip.None || copy.Ground.Any(i => i.Kind == Kind.Biome || i.Clip != ZHAtlas.Core.Clip.None) ||
             copy.Items.Any(i => i.Kind == Kind.Biome || i.Clip != ZHAtlas.Core.Clip.None)))
        {
            var ground = new Layer();
            int limit = Math.Max(2, 2048 / Math.Max(1, source.Layers.Count));
            foreach (var context in source.Layers)
            {
                if (!context.Visible || context.Opacity <= 0 || context.Id == layer.Id) continue;
                int samples = Math.Min(context.Items.Count, limit);
                for (int j = 0; j < samples; j++)
                {
                    int index = (int)((long)j * (context.Items.Count - 1) / Math.Max(1, samples - 1));
                    var stroke = context.Items[index];
                    if (stroke.Kind is not (Kind.Land or Kind.Water)) continue;
                    ground.Items.Add(context.Opacity == 1 ? stroke : stroke with { Opacity = context.Opacity * stroke.Opacity });
                    hash.Add(RuntimeHelpers.GetHashCode(stroke));
                    hash.Add(context.Opacity);
                }
            }
            map.Layers.Add(ground);
        }
        return (map, hash.ToHashCode());
    }

    static ThumbPixels DrawThumbnail(Map map)
    {
        // Reduce the map itself, not just the output surface. This bounds the coast
        // distance raster. The image describes this layer before blending.
        float factor = 208f / Math.Max(map.Width, map.Height);
        map.Width = Math.Max(1, (int)Math.Round(map.Width * factor));
        map.Height = Math.Max(1, (int)Math.Round(map.Height * factor));
        bool land = map.Layers[0].Items.Any(i => i.Kind == Kind.Land);
        bool water = map.Layers[0].Items.Any(i => i.Kind == Kind.Water);
        foreach (var layer in map.Layers)
        {
            for (int i = 0; i < layer.Ground.Count; i++)
                layer.Ground[i] = ScaleMark(layer.Ground[i], 1.5f);
            for (int i = 0; i < layer.Items.Count; i++)
            {
                var item = layer.Items[i];
                float floor = item.Kind switch
                {
                    Kind.Text => 5,
                    Kind.Stamp => layer.Items.Count > 80 ? 6 : 13,
                    Kind.River or Kind.Road or Kind.Border => 3,
                    _ => 1.5f
                };
                var scaled = ScaleMark(item, floor);
                // A synthetic ocean fill would cover the new paint surface.
                // Retain that historical fallback only for unpainted layers.
                if (item.Kind == Kind.Water && !land && water && map.Layers[0].Ground.Count == 0)
                    scaled = scaled with { Kind = Kind.Paint, Asset = "ocean" };
                layer.Items[i] = scaled;
            }
        }
        using var preview = new MapRenderer();
        using var image = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);
        var projected = WorldAtlas.Project(map, false);
        if (map.Layers.Count > 1 || !land && map.Layers[0].Ground.Count > 0)
            preview.DrawIsolated(canvas, projected);
        else preview.Draw(canvas, projected, grid: false, transparent: !land || !water);
        return new ThumbPixels(image.Width, image.Height, image.RowBytes, image.GetPixelSpan().ToArray());

        Pt[] Scale(Pt[] pts) => Array.ConvertAll(pts, p => new Pt(p.X * factor, p.Y * factor));
        Item ScaleMark(Item item, float floor) => item with
        {
            Points = Scale(item.Points), HandlesIn = item.HandlesIn == null ? null : Scale(item.HandlesIn),
            HandlesOut = item.HandlesOut == null ? null : Scale(item.HandlesOut),
            Size = item.Size == 0 ? 0 : Math.Max(floor, item.Size * factor),
            TextureScale = Math.Max(.05f, item.TextureScale * factor),
            TextureOffset = new(item.TextureOffset.X * factor, item.TextureOffset.Y * factor)
        };
    }
}
