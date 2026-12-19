using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

public enum CompositeProblem { Selection, Private, MissingImage, Size, Invisible }

public sealed class CompositeException(CompositeProblem problem) : InvalidOperationException(problem.ToString())
{
    public CompositeProblem Problem { get; } = problem;
}

/// <summary>A flattened transparent PNG, with its original bounds in map coordinates.</summary>
public sealed record CompositeImage(byte[] Png, SKRect Bounds, float Scale)
{
    public (int Width, int Height) Dimensions(float scale) => Dimensions(Bounds, scale);

    internal static (int Width, int Height) Dimensions(SKRect bounds, float scale)
    {
        // Two transparent pixels on each side protect sampling at the edges.
        double width = Math.Ceiling((double)bounds.Width * scale) + 4;
        double height = Math.Ceiling((double)bounds.Height * scale) + 4;
        if (!(scale > 0 && width <= 16384 && height <= 16384 && width * height <= 32_000_000))
            throw new CompositeException(CompositeProblem.Size);
        return ((int)width, (int)height);
    }

    public float DefaultWidth => Math.Clamp(Dimensions(Scale).Width / Scale, 1, 1000);
}

public sealed partial class MapRenderer
{
    /// <summary>
    /// Capture selected stamps on one public layer, in the original drawing order.
    /// A null scale produces a bounded thumbnail. The caller owns this renderer.
    /// </summary>
    public CompositeImage ComposeStamps(Map map, Guid layerId, IEnumerable<Guid> selection, float? scale = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var layer = map.Layers.SingleOrDefault(l => l.Id == layerId);
        var ids = selection.ToHashSet();
        if (layer == null || ids.Count < 2) throw new CompositeException(CompositeProblem.Selection);
        if (!layer.Visible || layer.Secret || layer.Opacity <= 0) throw new CompositeException(CompositeProblem.Private);
        var stamps = layer.Items.Where(i => ids.Contains(i.Id)).ToList();
        if (stamps.Count != ids.Count || stamps.Any(i => i.Kind != Kind.Stamp || i.Points.Length != 1))
            throw new CompositeException(CompositeProblem.Selection);
        if (stamps.Any(i => WorldAtlas.Restricted(map, i))) throw new CompositeException(CompositeProblem.Private);
        var bounds = new SKRect(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, float.NegativeInfinity);
        foreach (var item in stamps)
        {
            if (item.Size <= 0 || item.Opacity <= 0) throw new CompositeException(CompositeProblem.Invisible);
            if (!_sprites.TryExtent(map, item, out var rect)) throw new CompositeException(CompositeProblem.MissingImage);
            bounds = new(Math.Min(bounds.Left, rect.Left), Math.Min(bounds.Top, rect.Top),
                Math.Max(bounds.Right, rect.Right), Math.Max(bounds.Bottom, rect.Bottom));
        }
        bounds = SKRect.Intersect(bounds, SKRect.Create(map.Width, map.Height));
        if (bounds.Width <= 0 || bounds.Height <= 0) throw new CompositeException(CompositeProblem.Invisible);
        float factor = scale ?? Math.Min(2, 512f / Math.Max(bounds.Width, bounds.Height));
        var (width, height) = CompositeImage.Dimensions(bounds, factor);

        // Erasers and masks affect alpha only. They must keep their original order
        // relative to the selected stamps, without capturing other map content.
        var entries = layer.Items.Where(i => i.Opacity > 0 && i.Points.Length > 0 &&
            (ids.Contains(i.Id) || i.Kind is Kind.Erase or Kind.MaskHide or Kind.MaskReveal) &&
            !WorldAtlas.Restricted(map, i)).ToArray();
        bool masked = layer.MaskEnabled && entries.Any(i => i.Kind is Kind.MaskHide or Kind.MaskReveal);
        if (layer.Clip != Clip.None || entries.Any(i => i.Kind != Kind.Stamp && i.Clip != Clip.None))
        {
            // Only the public terrain mask is needed. No material or private
            // image should be decoded or drawn into a stamp composite.
            _coast.Prepare(WorldAtlas.Project(map, true), Texture(map.Land), Texture(map.Ocean), true, true);
        }

        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(width / 2f, height / 2f);
            canvas.Scale(factor);
            canvas.Translate(-bounds.MidX, -bounds.MidY);
            canvas.ClipRect(bounds);
            using var tone = Filter(layer.Saturation, layer.Brightness, layer.Sepia);
            using var opacity = new SKPaint { Color = SKColors.White.WithAlpha(Alpha(layer.Opacity)), ColorFilter = tone };
            bool isolate = tone != null || layer.Opacity != 1;
            if (isolate) canvas.SaveLayer(opacity);
            IEnumerable<Item> ordered = layer.SortY ? entries.OrderBy(i => i.Points[0].Y) : entries;
            foreach (var item in ordered)
            {
                if (item.Kind == Kind.Stamp) _sprites.Draw(canvas, map, item);
                else if (item.Kind == Kind.Erase) DrawPaint(canvas, map, item);
            }
            ApplyMasks(canvas, map, layer with { Items = [.. entries] }, true, masked);
            if (isolate) canvas.Restore();

            // Omit obscured pixels rather than copying the opaque fog color.
            using var clear = new SKPaint
            {
                Style = SKPaintStyle.StrokeAndFill,
                StrokeWidth = 2 / factor,
                BlendMode = SKBlendMode.Clear
            };
            foreach (var zone in map.Campaign.Fog)
            {
                using var boundary = Geometry.Curve(zone.Points, true, false);
                canvas.DrawPath(boundary, clear);
            }
        }
        var pixels = bitmap.GetPixelSpan();
        bool visible = false;
        for (int p = 3; p < pixels.Length; p += 4)
            if (pixels[p] != 0) { visible = true; break; }
        if (!visible) throw new CompositeException(CompositeProblem.Invisible);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return new(png.ToArray(), bounds, factor);
    }
}
