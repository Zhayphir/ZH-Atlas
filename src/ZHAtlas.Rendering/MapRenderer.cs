using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Reuse a renderer for one view, or for all strips of one export.
/// The canvas stays owned by the caller. Instances must not be shared between threads.
/// </summary>
public sealed partial class MapRenderer : IDisposable
{
    public static string[] Textures { get; } = BiomeDefinition.Textures.ToArray();

    private readonly Coast _coast = new();
    private readonly StampLayerCache _dense = new();
    private readonly Sprites _sprites;
    private readonly Dictionary<string, SKBitmap> _textures = [];
    private readonly Dictionary<(string Font, bool Bold, bool Italic), SKTypeface> _faces = [];
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear);
    private bool _disposed;

    public MapRenderer(string? stampsFolder = null)
    {
        _sprites = new Sprites(stampsFolder ?? Path.Combine(AppContext.BaseDirectory, "assets", "stamps"));
    }

    public static SKBitmap TexturePreview(string name)
    {
        using var bitmap = Pigments.Make(name);
        var result = new SKBitmap(128, 128);
        using var canvas = new SKCanvas(result);
        canvas.DrawBitmap(bitmap, SKRect.Create(0, 0, 256, 256), SKRect.Create(128, 128), Sampling);
        return result;
    }

    internal SKBitmap Texture(string name)
    {
        if (!Textures.Contains(name)) name = "grass";
        return _textures.TryGetValue(name, out var t) ? t : _textures[name] = Pigments.Make(name);
    }

    public bool IsLand(Pt point) => !_disposed && _coast.Contains(point);

    // The stamp's own artwork has already passed its alpha hit test. Replay
    // only erasers painted after it, and the layer mask, at the picked point.
    public static bool StampExposed(Layer layer, Item stamp, Pt point, bool land)
    {
        if (!layer.Visible || Alpha(layer.Opacity) == 0 || Alpha(stamp.Opacity) == 0 ||
            layer.Clip != Clip.None && (layer.Clip == Clip.Land) != land) return false;
        var strokes = new CrossingMask.LayerStrokes(layer, false);
        bool after = false;
        foreach (var item in layer.Items)
        {
            if (ReferenceEquals(item, stamp)) { after = true; continue; }
            if (item.Kind != Kind.Erase || item.Opacity <= 0 || item.Points.Length == 0) continue;
            // OrderBy(Y) is stable, so only equal Y coordinates use insertion order.
            if (layer.SortY && item.Points[0].Y != stamp.Points[0].Y
                ? item.Points[0].Y > stamp.Points[0].Y : after) strokes.Erasers.Add(item);
        }
        if (!after) return false;
        var coverage = CrossingMask.Between(strokes, 0, null);
        if (coverage == null) return true;
        using var ground = SKShader.CreateColor(land ? SKColors.White : SKColors.Transparent);
        return coverage.Visible(new(point.X, point.Y), ground);
    }

    /// <summary>
    /// Trace the four-connected land or sea component in the most recently drawn map.
    /// Use as a closed Size=0 Land/Water/Paint with Roughness=0. Reverse-wound interior
    /// loops are joined by retraced, zero-area bridges to preserve islands and holes.
    /// Returns no points before the first Draw or outside the map.
    /// </summary>
    public Pt[] FillContour(Pt seed) => _disposed ? [] : _coast.Contour(seed);
    internal static byte Alpha(float value) => (byte)(Math.Clamp(value, 0, 1) * 255 + .5f);
    internal static SKColor Ink(string text) => SKColor.TryParse(text, out var c) ? c : new SKColor(55, 43, 36);

    public void Draw(SKCanvas canvas, Map map, bool grid = true, bool labels = true,
        bool player = false, bool transparent = false)
    {
        InvalidatePreview();
        DrawCore(canvas, map, grid, labels, player, transparent);
    }

    /// <summary>Draw an isolated layer preview on transparency. Terrain strokes
    /// still define the clipping mask for biomes, paths and paint.</summary>
    public void DrawIsolated(SKCanvas canvas, Map map)
    {
        InvalidatePreview();
        DrawCore(canvas, map, grid: false, labels: true, player: false, transparent: true, hideGround: true);
    }

    private void DrawCore(SKCanvas canvas, Map map, bool grid, bool labels, bool player, bool transparent,
        PreviewFrame? region = null, SKRectI? detailWindow = null, bool hideGround = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(map.Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(map.Height);
        if (_labelAudience != player) { ResetLabels(); ClearBiomeFields(); _labelAudience = player; }
        int saved = canvas.Save();
        try
        {
            canvas.ClipRect(SKRect.Create(map.Width, map.Height));
            using var adjustment = Filter(map.Saturation, map.Brightness, map.Sepia);
            if (adjustment != null)
            {
                using var tone = new SKPaint { ColorFilter = adjustment };
                canvas.SaveLayer(tone);
            }
            // The cached 1:1 background is safe to blit directly in the damaged rectangle.
            // Do not clip vectors, text or filtered strokes, or resample a partial image.
            if (detailWindow == null && region is { NativeScale: true })
            {
                canvas.Save();
                canvas.ClipRect(region.Dirty);
            }
            // A terrain edit always invalidates the entire preview. Partial replays and detail
            // blocks therefore share the exact coast last rendered for this immutable scene.
            if (_preview != null) _coast.DrawCached(canvas);
            else _coast.Draw(canvas, map, Texture(map.Land), Texture(map.Ocean), player, transparent, this, hideGround);
            if (detailWindow == null && region is { NativeScale: true }) canvas.Restore();
            var crossings = _preview == null ? CrossingIndex.Create(map, player, _coast.ClipShader) : _preview.Crossings;
            var dense = StampLayerCache.Candidate(canvas, map, player, region?.DenseCandidate);
            if (dense == null) _dense.ReleaseIfUnused(map);
            for (int layerIndex = 0; layerIndex < map.Layers.Count; layerIndex++)
            {
                var layer = map.Layers[layerIndex];
                if (!layer.Visible || layer.Opacity <= 0 || player && layer.Secret || layer.Items.Count == 0) continue;
                bool masked = layer.MaskEnabled && (region?.HasMask(layerIndex) ?? layer.Items.Any(item =>
                    (item.Kind is Kind.MaskHide or Kind.MaskReveal) && item.Opacity > 0 &&
                    item.Points.Length != 0 && (!player || !item.Secret)));
                using var layerTone = Filter(layer.Saturation, layer.Brightness, layer.Sepia);
                bool isolate = layerTone != null || masked || layer.Clip != Clip.None || layer.Opacity < 1 ||
                    layer.Blend != Blend.Normal || (region?.HasEraser(layerIndex) ?? layer.Items.Any(i => i.Kind == Kind.Erase &&
                        i.Points.Length != 0 && i.Opacity > 0 && (!player || !i.Secret)));
                if (isolate)
                {
                    using var blend = new SKPaint
                    {
                        Color = SKColors.White.WithAlpha(Alpha(layer.Opacity)),
                        ColorFilter = layerTone,
                        BlendMode = Mode(layer.Blend)
                    };
                    canvas.SaveLayer(blend);
                }
                if (ReferenceEquals(dense, layer))
                {
                    _dense.Draw(canvas, map, layer, player, _sprites);
                    ApplyMasks(canvas, map, layer, player, masked);
                    if (isolate) canvas.Restore();
                    continue;
                }
                IEnumerable<Item> items = region == null ? layer.Items : region.Overlapping(layerIndex, detailWindow);
                if (layer.SortY) items = items.OrderBy(i => i.Points.Length > 0 ? i.Points[0].Y : 0);
                Dictionary<Guid, BiomeGroup>? groups = null;
                foreach (var item in items)
                {
                    if (item.Kind is Kind.Land or Kind.Water or Kind.MaskHide or Kind.MaskReveal ||
                        item.Opacity <= 0 || item.Points.Length == 0 ||
                        player && item.Secret || !labels && item.Kind == Kind.Text) continue;
                    switch (item.Kind)
                    {
                        case Kind.Biome:
                            groups ??= BiomeGroups(layer, map, player);
                            if (groups.TryGetValue(item.Id, out var group))
                                DrawBiome(canvas, map, group, player);
                            break;
                        case Kind.Stamp: _sprites.Draw(canvas, map, item); break;
                        case Kind.Text: DrawText(canvas, item); break;
                        case Kind.Paint:
                        case Kind.Erase: DrawPaint(canvas, map, item); break;
                        case Kind.Light: DrawLight(canvas, item); break;
                        default:
                            DrawLine(canvas, item);
                            if (item.IslandRail) IslandRails.Draw(canvas, item, _coast.Snapshot());
                            if (item.Kind is Kind.Road or Kind.River) crossings?.Draw(canvas, item, _coast.ClipShader);
                            break;
                    }
                }
                ApplyMasks(canvas, map, layer, player, masked);
                if (isolate) canvas.Restore();
            }
            if (map.Vignette > 0) Vignette(canvas, map);
            if (adjustment != null) canvas.Restore();
            if (grid && map.Grid != GridKind.None && !canvas.LocalClipBounds.IsEmpty) Geometry.Grid(canvas, map);
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }

    private static SKBlendMode Mode(Blend value) => value switch
    {
        Blend.Multiply => SKBlendMode.Multiply,
        Blend.Screen => SKBlendMode.Screen,
        Blend.Overlay => SKBlendMode.Overlay,
        Blend.Darken => SKBlendMode.Darken,
        Blend.Lighten => SKBlendMode.Lighten,
        Blend.SoftLight => SKBlendMode.SoftLight,
        Blend.HardLight => SKBlendMode.HardLight,
        Blend.ColorDodge => SKBlendMode.ColorDodge,
        Blend.ColorBurn => SKBlendMode.ColorBurn,
        Blend.Difference => SKBlendMode.Difference,
        Blend.Exclusion => SKBlendMode.Exclusion,
        Blend.Hue => SKBlendMode.Hue,
        Blend.Saturation => SKBlendMode.Saturation,
        Blend.Color => SKBlendMode.Color,
        Blend.Luminosity => SKBlendMode.Luminosity,
        _ => SKBlendMode.SrcOver
    };

    internal static SKColorFilter? Filter(float saturation, float brightness, float sepia)
    {
        if (saturation == 1 && brightness == 1 && sepia == 0) return null;
        ReadOnlySpan<float> luminance = [.2126f, .7152f, .0722f];
        ReadOnlySpan<float> brown = [.393f, .769f, .189f, .349f, .686f, .168f, .272f, .534f, .131f];
        Span<float> matrix = stackalloc float[20];
        matrix.Clear();
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
            {
                float tone = (1 - saturation) * luminance[c] + (r == c ? saturation : 0);
                matrix[5 * r + c] = brightness * ((1 - sepia) * tone + sepia * brown[r * 3 + c]);
            }
        matrix[18] = 1;
        return SKColorFilter.CreateColorMatrix(matrix);
    }

    internal static void Transform(SKCanvas canvas, Item item)
    {
        var p = item.Points[0];
        canvas.Translate(p.X, p.Y);
        if (item.Angle != 0) canvas.RotateDegrees(item.Angle);
        if (item.FlipX || item.FlipY) canvas.Scale(item.FlipX ? -1 : 1, item.FlipY ? -1 : 1);
    }

    internal static void ApplyArtMask(SKCanvas canvas, IReadOnlyList<Item> strokes, bool inverted,
        SKShader ground, bool player = false)
    {
        // White keeps the object layer. Mask paint is chronological even when objects are Y-sorted.
        // Restore multiplies alpha once, without erasing the background or earlier layers.
        using var composite = new SKPaint { BlendMode = inverted ? SKBlendMode.DstOut : SKBlendMode.DstIn };
        int saved = canvas.SaveLayer(composite);
        try
        {
            canvas.Clear(SKColors.White);
            foreach (var stroke in strokes)
                if (stroke.Kind is Kind.MaskHide or Kind.MaskReveal && stroke.Opacity > 0 &&
                    stroke.Points.Length != 0 && (!player || !stroke.Secret))
                    DrawRemoval(canvas, stroke, ground);
        }
        finally { canvas.RestoreToCount(saved); }
    }

    private void ApplyMasks(SKCanvas canvas, Map _, Layer layer, bool player, bool masked)
    {
        if (masked) ApplyArtMask(canvas, layer.Items, layer.MaskInverted, _coast.ClipShader, player);
        if (layer.Clip != Clip.None)
        {
            using var clip = new SKPaint
            {
                Shader = _coast.ClipShader,
                Color = SKColors.White,
                BlendMode = layer.Clip == Clip.Land ? SKBlendMode.DstIn : SKBlendMode.DstOut
            };
            canvas.DrawPaint(clip);
        }
    }

    // Pattern pixels -> map coordinates. Keep the origin shared across strokes
    // and export strips. Offsets are map pixels, independent of size and angle.
    internal static SKMatrix TextureMatrix(Item item)
    {
        var matrix = SKMatrix.CreateRotationDegrees(item.Angle);
        if (item.TextureScale == 1 && item.TextureOffset == default) return matrix;
        matrix.ScaleX *= item.TextureScale;
        matrix.ScaleY *= item.TextureScale;
        matrix.SkewX *= item.TextureScale;
        matrix.SkewY *= item.TextureScale;
        matrix.TransX = item.TextureOffset.X;
        matrix.TransY = item.TextureOffset.Y;
        return matrix;
    }

    internal SKShader BrushInk(Map map, Item item) => string.IsNullOrEmpty(item.Asset)
            ? SKShader.CreateColor(Ink(item.Color))
            : item.Asset.StartsWith("u-", StringComparison.Ordinal) ? _sprites.Pattern(map, item)
            : Texture(item.Asset).ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, Sampling,
                TextureMatrix(item));

    internal void DrawPaint(SKCanvas c, Map map, Item item, SKShader? clip = null)
    {
        if (item.Kind == Kind.Erase)
        {
            DrawRemoval(c, item, clip ?? _coast.ClipShader);
            return;
        }
        using var source = BrushInk(map, item);
        DrawBrush(c, item, source, clip ?? _coast.ClipShader);
    }

    internal static void DrawRemoval(SKCanvas c, Item item, SKShader ground)
    {
        using var source = SKShader.CreateColor(SKColors.White);
        DrawBrush(c, item, source, ground);
    }

    internal static void DrawBrush(SKCanvas c, Item item, SKShader source, SKShader ground)
    {
        using var clipped = item.Clip == Clip.None ? null : SKShader.CreateBlend(
            item.Clip == Clip.Land ? SKBlendMode.DstIn : SKBlendMode.DstOut, source, ground);
        float blur = Math.Min(48f, item.Size * item.Softness * .18f);
        using var softness = blur > .3f ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur) : null;
        using var paint = new SKPaint
        {
            MaskFilter = softness,
            Shader = clipped ?? source,
            Color = SKColors.White.WithAlpha(Alpha(item.Opacity)),
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            BlendMode = item.Kind is Kind.Erase or Kind.MaskHide ? SKBlendMode.DstOut : SKBlendMode.SrcOver
        };
        Geometry.Brush(c, item, paint);
    }

    private void DrawLine(SKCanvas c, Item item)
    {
        if (item.Kind == Kind.Region && (item.Style != PathStyle.Classic || item.Clip != Clip.None || item.FillOpacity != null))
        {
            PathArt.Territory(c, item, _coast.ClipShader);
            return;
        }
        if (item.Clip != Clip.None && item.Kind is Kind.Road or Kind.River or Kind.Border)
        {
            using var whole = Geometry.Curve(item.Points, false, item.Smooth, item.HandlesIn, item.HandlesOut);
            var r = whole.Bounds;
            float pad = Math.Max(2, item.Size * 1.3f);
            r.Inflate(pad, pad);
            int saved = c.Save();
            try
            {
                c.ClipRect(r);
                c.SaveLayer();
                DrawStroke(c, item);
                using var mask = new SKPaint { Shader = _coast.ClipShader,
                    BlendMode = item.Clip == Clip.Land ? SKBlendMode.DstIn : SKBlendMode.DstOut };
                c.DrawPaint(mask);
            }
            finally { c.RestoreToCount(saved); }
            return;
        }
        DrawStroke(c, item);
    }

    /// <summary>Draw a line sample or map stroke, without terrain clipping or layer effects.</summary>
    public static void DrawStroke(SKCanvas c, Item item)
    {
        if (item.Style != PathStyle.Classic && !item.Dashed && item.Points.Length > 1)
        {
            PathArt.Draw(c, item);
            return;
        }
        bool area = item.Kind == Kind.Region;
        var profile = Geometry.Profile(item);
        using var path = profile == null ? Geometry.Curve(item.Points, area, item.Smooth, item.HandlesIn, item.HandlesOut) : null;
        var color = Ink(item.Color);
        float width = Math.Max(item.Size, .5f);
        using var pen = new SKPaint
        {
            Color = color.WithAlpha(Alpha(item.Opacity)),
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            Style = SKPaintStyle.Stroke
        };
        if (area)
        {
            pen.Style = SKPaintStyle.Fill;
            c.DrawPath(path!, pen);
            if (!item.Outline) return;
            pen.Style = SKPaintStyle.Stroke;
        }
        using var dash = item.Dashed ? SKPathEffect.CreateDash([width * 2.3f, width * 1.95f], 0) : null;
        pen.PathEffect = dash;
        void Stroke(float size, SKColor ink)
        {
            pen.Color = ink;
            if (profile == null)
            {
                pen.StrokeWidth = size;
                c.DrawPath(path!, pen);
                return;
            }
            pen.Style = SKPaintStyle.Fill;
            using var outline = profile.Outline(size);
            c.DrawPath(outline, pen);
        }
        if (item.Shadow && !area)
        {
            c.Save();
            c.Translate(width * .21f, width * .31f);
            Stroke(width * 1.48f, new SKColor(31, 25, 18, Alpha(.26f * item.Opacity)));
            c.Restore();
        }
        if (item.Outline && !area)
        {
            Stroke(width * 1.42f, (item.Kind == Kind.River ? new SKColor(25, 75, 83) : new SKColor(58, 36, 24))
                .WithAlpha(Alpha(item.Opacity * .82f)));
        }
        Stroke(width, color.WithAlpha(Alpha(item.Opacity)));
        if (item.Kind is Kind.River or Kind.Road && width > 1.7f)
            Stroke(width * .23f, SKColors.Cornsilk.WithAlpha(Alpha(item.Opacity * .42f)));
    }

    private SKTypeface Face(Item item)
    {
        var key = (item.Font, item.Bold, item.Italic);
        if (_faces.TryGetValue(key, out var face)) return face;
        if (_faces.Count >= 64)
        {
            var oldest = _faces.First();
            oldest.Value.Dispose();
            _faces.Remove(oldest.Key);
        }
        return _faces[key] = SKTypeface.FromFamilyName(item.Font, item.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal, item.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
    }

    // Skia fonts are read-only after creation and retained by one renderer on one worker.
    private readonly Dictionary<(string, bool, bool, float), SKFont> _fontSizes = [];
    private SKFont CachedFont(Item item)
    {
        var key = (item.Font, item.Bold, item.Italic, item.Size);
        if (_fontSizes.TryGetValue(key, out var font)) return font;
        if (_fontSizes.Count >= 96)
        {
            ResetLabels();
            var oldest = _fontSizes.First();
            oldest.Value.Dispose();
            _fontSizes.Remove(oldest.Key);
        }
        return _fontSizes[key] = LabelTypesetter.Font(Face(item), item.Size);
    }

    private readonly Dictionary<(SKFont Font, string Text), SKTextBlob> _labels = [];
    private bool? _labelAudience;
    private void ResetLabels()
    {
        foreach (var blob in _labels.Values) blob.Dispose();
        _labels.Clear();
    }

    private void DrawText(SKCanvas c, Item item)
    {
        var font = CachedFont(item);
        SKTextBlob? blob = null;
        if (item.Points.Length == 1 && item.Tracking == 0 && item.Arc == 0 && item.Text.Length is > 0 and <= 96 &&
            !item.Text.AsSpan().ContainsAny('\r', '\n') && !_labels.TryGetValue((font, item.Text), out blob))
        {
            if (_labels.Count >= 512) ResetLabels();
            blob = SKTextBlob.Create(item.Text, font);
            if (blob != null) _labels.Add((font, item.Text), blob);
        }
        LabelTypesetter.Draw(c, item, font, blob);
    }

    private static void DrawLight(SKCanvas c, Item item)
    {
        var p = item.Points[0];
        float radius = item.Size / 2;
        if (radius <= 0) return;
        var color = Ink(item.Color);
        using var shader = SKShader.CreateRadialGradient(new SKPoint(p.X, p.Y), radius,
            [color, color.WithAlpha(90), color.WithAlpha(0)], [0, .42f, 1], SKShaderTileMode.Clamp);
        using var glow = new SKPaint
        {
            Shader = shader,
            BlendMode = SKBlendMode.Screen,
            Color = SKColors.White.WithAlpha(Alpha(item.Opacity))
        };
        c.DrawCircle(p.X, p.Y, radius, glow);
    }

    private static void Vignette(SKCanvas c, Map map)
    {
        c.Save();
        c.Scale(map.Width, map.Height);
        using var shader = SKShader.CreateRadialGradient(new SKPoint(.5f, .5f), .715f,
            [SKColors.Transparent, new SKColor(30, 17, 18, Alpha(map.Vignette))], [.45f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.SrcATop };
        c.DrawRect(0, 0, 1, 1, paint);
        c.Restore();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        InvalidatePreview();
        ClearBiomeFields();
        _sprites.Dispose();
        _dense.Dispose();
        _coast.Dispose();
        foreach (var texture in _textures.Values) texture.Dispose();
        ResetLabels();
        foreach (var font in _fontSizes.Values) font.Dispose();
        _fontSizes.Clear();
        foreach (var face in _faces.Values) face.Dispose();
        _faces.Clear();
        _textures.Clear();
    }
}
