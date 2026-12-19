using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

// Ground is a journal of pigment on the shared terrain, below every ordinary
// layer. Like Land and Water it has no artistic masks, blend modes or layer
// filters. Visibility, audience, opacity and both land/water clips are honored.
// Erasers affect only the earlier pigment in their own layer's journal.
internal sealed partial class Coast
{
    private readonly record struct Stroke(Guid Layer, float Opacity, Clip Clip, Item Item, byte[]? Import,
        BiomeDefinition? Biome);
    private List<Stroke> _journal = [], _nextJournal = [];
    // _materials is the complete unshaded result. Only a stack needs a
    // flattened lower surface, only an isolated journal needs its raw paint.
    // Memory is bounded independently of the number of ground layers.
    private SKBitmap? _materials, _lowerPaint, _lastPaint, _beforeBiomes;
    private int _biomeStart = -1;
    private SKShader? _materialMask, _materialTerrain;

    // Keep exact signed distances only for the short strips that meet a coast.
    // Each row belongs to one worker. Interior areas pay just one null reference
    // per 64 pixels, and a brush never triggers the distance transform.
    private const int Strip = 64;
    private int _strips;
    private float[]?[] _depth = [];

    private void ResetDepth(int width, int height)
    {
        _strips = (width + Strip - 1) / Strip;
        _depth = new float[]?[_strips * height];
    }

    private void StoreDepth(int x, int y, float distance)
    {
        if (_settings.Intensity <= 0) return;
        ref var values = ref _depth[y * _strips + x / Strip];
        if (values == null)
        {
            if (distance is <= -60 or >= 15) return;
            values = new float[Strip];
            Array.Fill(values, float.PositiveInfinity);
        }
        values[x % Strip] = distance;
    }

    private void DisposeMaterials()
    {
        _materialMask?.Dispose();
        _materials?.Dispose();
        _lowerPaint?.Dispose();
        _lastPaint?.Dispose();
        _beforeBiomes?.Dispose();
        _materials = _lowerPaint = _lastPaint = _beforeBiomes = null;
        _biomeStart = -1;
        _materialMask = _materialTerrain = null;
        _journal.Clear();
        _nextJournal.Clear();
    }

    // Raw pigment is assigned to one surface per terrain texel. The coast pass
    // owns fractional edge coverage. Multiplying it on every brush stroke would
    // progressively reveal stale color and introduce fringes near a beach.
    private SKShader MaterialMask()
    {
        if (_materialMask != null) return _materialMask;
        using var mask = new SKBitmap(_mask!.Info);
        var src = _mask.GetPixelSpan();
        var dst = mask.GetPixelSpan();
        for (int i = 0; i < src.Length; i++) dst[i] = src[i] >= 128 ? (byte)255 : (byte)0;
        mask.SetImmutable();
        return _materialMask = mask.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp,
            new SKSamplingOptions(SKFilterMode.Nearest), SKMatrix.CreateScale(1 / _sx, 1 / _sy));
    }

    private void Collect(Map map, bool player)
    {
        _nextJournal.Clear();
        Dictionary<string, BiomeDefinition>? definitions = null;
        foreach (var layer in map.Layers)
        {
            if (layer.Ground.Count == 0 || !layer.Visible || layer.Opacity <= 0 || player && layer.Secret) continue;
            foreach (var stroke in layer.Ground)
            {
                if (stroke.Kind is not (Kind.Paint or Kind.Erase or Kind.Biome) || stroke.Points.Length == 0 ||
                    stroke.Opacity <= 0 || player && stroke.Secret ||
                    layer.Clip != Clip.None && stroke.Clip != Clip.None && layer.Clip != stroke.Clip) continue;
                Clip clip = stroke.Clip == Clip.None ? layer.Clip : stroke.Clip;
                byte[]? bytes = stroke.Kind == Kind.Paint && stroke.Asset.StartsWith("u-", StringComparison.Ordinal)
                    ? map.Assets.GetValueOrDefault(stroke.Asset) : null;
                BiomeDefinition? biome = null;
                if (stroke.Kind == Kind.Biome)
                {
                    if (clip == Clip.Water || MapRenderer.Alpha(stroke.Opacity) == 0) continue;
                    definitions ??= map.Biomes.ToDictionary(b => b.Id);
                    if (!definitions.TryGetValue(stroke.Asset, out biome)) continue;
                    clip = Clip.Land;
                }
                _nextJournal.Add(new(layer.Id, layer.Opacity, clip, stroke, bytes, biome));
            }
        }
    }

    private SKRectI BrushBounds(Item item)
    {
        float left = _settings.Width, top = _settings.Height, right = 0, bottom = 0;
        float r = item.Size * .5f + Math.Min(48, item.Size * item.Softness * .18f) * 4;
        if (item.Kind == Kind.Biome)
        {
            // Include the union mask, the maximum 88 px contact radius of
            // a neighbour and lattice rounding on reduced-resolution fields.
            int step = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((double)_settings.Width * _settings.Height / 4194304)));
            r = item.Size * .5f + 176 + 6 * step;
        }
        foreach (var p in item.Points)
        {
            left = Math.Min(left, p.X - r); top = Math.Min(top, p.Y - r);
            right = Math.Max(right, p.X + r); bottom = Math.Max(bottom, p.Y + r);
        }
        return new(Math.Max(0, (int)MathF.Floor(left * _sx) - 4), Math.Max(0, (int)MathF.Floor(top * _sy) - 4),
            Math.Min(_composite!.Width, (int)MathF.Ceiling(right * _sx) + 4),
            Math.Min(_composite.Height, (int)MathF.Ceiling(bottom * _sy) + 4));
    }

    public SKRect PrepareMaterials(MapRenderer renderer, Map map, bool player, SKBitmap land, SKBitmap ocean)
    {
        Collect(map, player);
        if (_nextJournal.Count == 0 && _journal.Count == 0)
        {
            _materialTerrain = _clip;
            return SKRect.Empty;
        }
        bool terrainChanged = !ReferenceEquals(_materialTerrain, _clip);
        int first = 0;
        if (!terrainChanged)
        {
            while (first < _journal.Count && first < _nextJournal.Count && Same(first, first)) first++;
            if (first == _journal.Count && first == _nextJournal.Count) return SKRect.Empty;
        }
        var bitmap = _composite!;
        SKRectI affected = terrainChanged ? SKRectI.Create(bitmap.Width, bitmap.Height) : ChangesInPaint(first);
        try
        {
            if (terrainChanged)
            {
                _materialMask?.Dispose();
                _materialMask = null;
            }
            if (_nextJournal.Count == 0) DisposeMaterials();
            else UpdateMaterials(renderer, map, first, affected, player);
            if (!affected.IsEmpty) Recolor(land, ocean, affected);
            _materialTerrain = _clip;
            (_journal, _nextJournal) = (_nextJournal, _journal);
            _nextJournal.Clear();
        }
        catch
        {
            // A failed import must not turn a partial replay into the baseline.
            DisposeMaterials();
            _image?.Dispose();
            _image = null;
            throw;
        }
        if (affected.IsEmpty) return SKRect.Empty;
        return new((affected.Left - 1) / _sx, (affected.Top - 1) / _sy,
            (affected.Right + 1) / _sx, (affected.Bottom + 1) / _sy);

        bool Same(int a, int b) => ReferenceEquals(_journal[a].Item, _nextJournal[b].Item) &&
            _journal[a] == _nextJournal[b];

        SKRectI ChangesInPaint(int start)
        {
            int oldEnd = _journal.Count - 1, newEnd = _nextJournal.Count - 1;
            while (oldEnd >= start && newEnd >= start && Same(oldEnd, newEnd)) { oldEnd--; newEnd--; }
            SKRectI changed = SKRectI.Empty;
            void Extend(Item item)
            {
                var bounds = BrushBounds(item);
                if (!bounds.IsEmpty) changed = changed.IsEmpty ? bounds : SKRectI.Union(changed, bounds);
            }
            // A new neighbour can alter the previous mask and decorations.
            // Inserting/removing an eraser may also split/join an unchanged
            // pair of runs, even when that eraser is far from both strokes.
            void Expand(List<Stroke> entries, int end)
            {
                bool Joined(int i) => i > 0 && i < entries.Count && entries[i - 1].Biome != null &&
                    entries[i].Biome != null && entries[i - 1].Layer == entries[i].Layer;
                int left = start;
                while (Joined(left)) --left;
                while (Joined(end + 1)) ++end;
                for (int i = left; i <= end; ++i) Extend(entries[i].Item);
            }
            Expand(_journal, oldEnd);
            Expand(_nextJournal, newEnd);
            return changed;
        }
    }

    private void UpdateMaterials(MapRenderer renderer, Map map, int first, SKRectI dirty, bool player)
    {
        var info = _composite!.Info;
        var top = _nextJournal[^1];
        bool stacked = _nextJournal[0].Layer != top.Layer;
        int tail = _nextJournal.Count;
        while (tail > 0 && _nextJournal[tail - 1].Biome != null && _nextJournal[tail - 1].Layer == top.Layer)
            --tail;
        if (tail == _nextJournal.Count) tail = -1;
        // Extending a biome can alter its previous falloff. Restore the
        // journal just before its last run instead of stacking a second
        // semi-transparent mask or replaying all earlier paint and layers.
        bool repaintTail = tail > 0 && _biomeStart == tail && first >= tail && _journal[^1].Layer == top.Layer;
        // Only an exact prefix of the same visible, audience-filtered strokes
        // qualifies. A new terrain shader always resets first to zero.
        bool append = first > 0 && first == _journal.Count && first < _nextJournal.Count &&
            _nextJournal[first].Layer == top.Layer && (_nextJournal[first].Biome == null ||
                _journal[^1].Biome == null || _journal[^1].Layer != top.Layer);
        bool newLayer = append && _journal[^1].Layer != top.Layer;
        Allocate(ref _materials, true);
        Allocate(ref _lowerPaint, stacked);
        Allocate(ref _lastPaint, stacked || top.Opacity < 1);
        Allocate(ref _beforeBiomes, tail > 0 && _nextJournal[tail - 1].Layer == top.Layer);
        _biomeStart = tail;

        if (repaintTail)
        {
            first = tail;
            using var restore = new SKCanvas(_lastPaint ?? _materials!);
            if (_beforeBiomes != null) Transfer(restore, _beforeBiomes, 1, SKBlendMode.Src);
            else restore.Clear(SKColors.Transparent);
        }
        else if (newLayer)
        {
            // The previous composite already includes all underlying opacity.
            using var lower = new SKCanvas(_lowerPaint!);
            Transfer(lower, _materials!, 1, SKBlendMode.Src);
        }
        else if (!append)
        {
            // Fill the lower stack with the *same* grouping and rounding as
            // when each journal was last. Reuse one scratch surface for all.
            first = 0;
            while (_nextJournal[first].Layer != top.Layer)
            {
                var layer = _nextJournal[first];
                int end = first + 1;
                while (_nextJournal[end].Layer == layer.Layer) end++;
                if (first == 0 && layer.Opacity == 1)
                    Paint(_lowerPaint!, first, end, true);
                else
                {
                    Paint(_lastPaint!, first, end, true);
                    using var lower = new SKCanvas(_lowerPaint!);
                    if (first == 0) lower.Clear(SKColors.Transparent);
                    Transfer(lower, _lastPaint!, layer.Opacity);
                }
                first = end;
            }
            dirty = SKRectI.Create(info.Width, info.Height);
        }

        // Preserve the last journal before its opacity pass. DstOut now
        // reveals prior layers even when the only change is a new eraser.
        Paint(_lastPaint ?? _materials!, first, _nextJournal.Count, !repaintTail && (!append || newLayer));
        if (_lastPaint == null || dirty.IsEmpty) return;
        using var target = new SKCanvas(_materials!);
        target.ClipRect(new SKRect(dirty.Left, dirty.Top, dirty.Right, dirty.Bottom));
        if (_lowerPaint == null) target.DrawColor(SKColors.Transparent, SKBlendMode.Src);
        else Transfer(target, _lowerPaint, 1, SKBlendMode.Src);
        Transfer(target, _lastPaint, top.Opacity);

        void Allocate(ref SKBitmap? buffer, bool needed)
        {
            if (buffer != null && (!needed || buffer.Info != info))
            {
                buffer.Dispose();
                buffer = null;
            }
            if (needed) buffer ??= new SKBitmap(info);
        }

        void Paint(SKBitmap buffer, int start, int end, bool clear)
        {
            using var canvas = new SKCanvas(buffer);
            if (clear) canvas.Clear(SKColors.Transparent);
            canvas.Scale(_sx, _sy);
            for (int i = start; i < end; ++i)
            {
                if (_nextJournal[i].Biome != null)
                {
                    if (i == tail && _beforeBiomes != null && !repaintTail)
                    {
                        using var snapshot = new SKCanvas(_beforeBiomes);
                        Transfer(snapshot, buffer, 1, SKBlendMode.Src);
                    }
                    i = DrawGroundBiomes(renderer, canvas, map, player, i, end) - 1;
                    continue;
                }
                if (!DrawNaturalStroke(renderer, canvas, map, i)) DrawGroundStroke(renderer, canvas, map, i);
            }
        }
    }

    // Only consecutive strokes of the same biome form a union. Adjacent
    // materials can share a transition, while A / B / A still repaints B.
    private int DrawGroundBiomes(MapRenderer renderer, SKCanvas canvas, Map map, bool player, int i, int end)
    {
        MapRenderer.BiomeGroup? first = null, last = null;
        while (i < end && _nextJournal[i].Biome is { } definition)
        {
            if (last == null || last.Definition.Id != definition.Id)
            {
                var group = new MapRenderer.BiomeGroup(definition);
                if (last != null) last.Next = group;
                first ??= group;
                last = group;
            }
            last.Add(_nextJournal[i++].Item);
        }
        for (var group = first; group != null; group = group.Next)
            renderer.DrawBiome(canvas, map, group, player, MaterialMask());
        return i;
    }

    private void DrawGroundStroke(MapRenderer renderer, SKCanvas canvas, Map map, int i)
    {
        var s = _nextJournal[i];
        var item = s.Clip == s.Item.Clip ? s.Item : s.Item with { Clip = s.Clip };
        // A factory-pattern brush with its controls at rest must
        // share the exact phase of the procedural land and sea.
        // Explicit transforms and private assets keep their own
        // map origin, as on an ordinary object.
        if (item.Kind == Kind.Paint && !string.IsNullOrEmpty(item.Asset) &&
            !item.Asset.StartsWith("u-", StringComparison.Ordinal) &&
            item.Angle == 0 && item.TextureScale == 1 && item.TextureOffset == default)
        {
            using var shader = TerrainPattern(renderer.Texture(item.Asset), item);
            if (shader != null)
                MapRenderer.DrawBrush(canvas, item, shader, s.Clip == Clip.None ? ClipShader : MaterialMask());
            return;
        }
        renderer.DrawPaint(canvas, map, item, s.Clip == Clip.None ? null : MaterialMask());
    }

    // Draw synchronously into another CPU bitmap. The temporary image borrows
    // pixels so that a small update never snapshots an entire mutable surface.
    private static void Transfer(SKCanvas canvas, SKBitmap source, float opacity, SKBlendMode mode = SKBlendMode.SrcOver)
    {
        using var paint = new SKPaint { Color = SKColors.White.WithAlpha(MapRenderer.Alpha(opacity)), BlendMode = mode };
        using (var image = SKImage.FromPixels(source.Info, source.GetPixels(), source.RowBytes))
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
        GC.KeepAlive(source);
    }

    private unsafe SKShader? TerrainPattern(SKBitmap pattern, Item item)
    {
        var nearest = new SKSamplingOptions(SKFilterMode.Nearest);
        if (_sx == 1 && _sy == 1)
        {
            int shift = -(_settings.Seed & (Pigments.Side - 1));
            return pattern.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, nearest,
                SKMatrix.CreateTranslation(shift, shift));
        }

        // Above the backdrop pixel budget the original terrain pass samples
        // floor(x / sx), not the center of each rescaled cell. Reproduce it
        // over just this brush footprint to avoid subpixel phase shifts.
        var b = BrushBounds(item);
        if (b.IsEmpty) return null;
        using var tile = new SKBitmap(b.Width, b.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        uint* dst = (uint*)tile.GetPixels(), src = (uint*)pattern.GetPixels();
        for (int y = b.Top; y < b.Bottom; y++)
        {
            int v = (int)(y / _sy) + _settings.Seed;
            for (int x = b.Left; x < b.Right; x++)
                *dst++ = src[Pigments.Index((int)(x / _sx) + _settings.Seed, v)];
        }
        GC.KeepAlive(pattern);
        tile.SetImmutable();
        var transform = SKMatrix.CreateScale(1 / _sx, 1 / _sy);
        transform.TransX = b.Left / _sx;
        transform.TransY = b.Top / _sy;
        return tile.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, nearest, transform);
    }

    private unsafe void Recolor(SKBitmap land, SKBitmap ocean, SKRectI dirty)
    {
        var bitmap = _composite!;
        uint* pixels = (uint*)bitmap.GetPixels();
        uint* paint = _materials == null ? null : (uint*)_materials.GetPixels();
        uint* sand = (uint*)land.GetPixels(), water = (uint*)ocean.GetPixels();
        byte* coverage = (byte*)_mask!.GetPixels();
        int stride = _mask.RowBytes, width = bitmap.Width;
        Parallel.For(dirty.Top, dirty.Bottom, y =>
        {
            int v = (int)(y / _sy) + _settings.Seed;
            int row = y * width;
            for (int x = dirty.Left; x < dirty.Right; x++)
            {
                int u = (int)(x / _sx) + _settings.Seed;
                int j = Pigments.Index(u, v);
                byte a = coverage[y * stride + x];
                uint pigment = paint == null ? 0 : paint[row + x];
                uint color = a >= 128 ? sand[j] : water[j];
                if (pigment != 0)
                {
                    // Premultiplied SrcOver, before either beach or surf tint.
                    uint inverse = 256 - (pigment >> 24);
                    const uint rb = 0xff00ff, green = 0xff00;
                    color = pigment + ((((color & rb) * inverse) >> 8) & rb) +
                        ((((color & green) * inverse) >> 8) & green);
                    color |= 0xff000000;
                }
                float d = _depth[y * _strips + x / Strip]?[x % Strip] ?? float.PositiveInfinity;
                float relief = d is > -60 and < 15
                    ? Pigments.Noise(u * 3, v * 3) * .68f + Pigments.Noise(v * 8, u * 8) * .32f : 0;
                pixels[row + x] = Shade(color, sand[j], a, d, relief);
            }
        });
        GC.KeepAlive(land);
        GC.KeepAlive(ocean);
        _image?.Dispose();
        bitmap.NotifyPixelsChanged();
        _image = SKImage.FromBitmap(bitmap);
    }
}
