using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

public sealed partial class MapRenderer
{
    // Keep small dabs wide enough to cover their own central sample box.
    private static float BiomeRadius(Item stroke, float blend) =>
        Math.Min(32 + 56 * blend, stroke.Size * (.25f + .1f * blend));

    // A biome layer is a group of independent brush records. Render each ID
    // once, in its first stroke's slot. An eraser starts a fresh set of groups
    // so a user can repaint what was erased. Always group the complete layer:
    // spatial culling may otherwise drop an eraser outside a detail tile.
    internal sealed class BiomeGroup(BiomeDefinition definition)
    {
        public BiomeDefinition Definition { get; } = definition;
        public List<Item> Strokes { get; } = [];
        public BiomeGroup? Next;
        public SKRect Bounds;
        private float _reach;
        public void Add(Item stroke)
        {
            _reach = Math.Max(_reach, BiomeRadius(stroke, Definition.Transition.GetValueOrDefault()));
            float r = stroke.Size / 2 + 2;
            foreach (var p in stroke.Points)
            {
                var box = new SKRect(p.X - r, p.Y - r, p.X + r, p.Y + r);
                Bounds = Bounds.IsEmpty ? box : SKRect.Union(Bounds, box);
            }
            Strokes.Add(stroke);
        }

        public Item[] Neighbours(out float reach, bool journal)
        {
            reach = 0;
            if (Definition.Transition == null || Next == null) return [];
            var area = Bounds;
            area.Inflate(180, 180);
            var result = new List<Item>();
            // A ground journal can contain an unbounded number of alternating
            // runs of the same IDs. Limit look-ahead to avoid quadratic work
            // on such histories. The legacy object grouping stays unchanged.
            int budget = journal ? 8 : int.MaxValue;
            for (var above = Next; above != null && budget-- > 0; above = above.Next)
                if (above.Definition.Transition != null && above.Definition.Id != Definition.Id &&
                    area.IntersectsWith(above.Bounds))
                {
                    reach = Math.Max(reach, above._reach);
                    result.AddRange(above.Strokes);
                }
            return result.ToArray();
        }
    }

    private static Dictionary<Guid, BiomeGroup> BiomeGroups(Layer layer, Map map, bool player)
    {
        Dictionary<Guid, BiomeGroup> groups = [];
        Dictionary<string, BiomeGroup> active = [];
        var definitions = map.Biomes.ToDictionary(b => b.Id);
        BiomeGroup? last = null;
        IEnumerable<Item> marks = layer.Items.Where(i => i.Kind is Kind.Biome or Kind.Erase &&
            i.Points.Length != 0 && Alpha(i.Opacity) != 0 && !(player && i.Secret));
        if (layer.SortY) marks = marks.OrderBy(i => i.Points[0].Y);
        foreach (var mark in marks)
        {
            if (mark.Kind == Kind.Erase) { active.Clear(); last = null; continue; }
            if (!active.TryGetValue(mark.Asset, out var group))
            {
                if (!definitions.TryGetValue(mark.Asset, out var definition)) continue;
                groups[mark.Id] = active[mark.Asset] = group = new(definition);
                if (last != null) last.Next = group;
                last = group;
            }
            group.Add(mark);
        }
        return groups;
    }

    private readonly LinkedList<BiomeField> _fields = new();
    private long _fieldBytes;

    private void ClearBiomeFields()
    {
        foreach (var field in _fields) field.Mask.Dispose();
        _fields.Clear();
        _fieldBytes = 0;
    }

    internal void DrawBiome(SKCanvas canvas, Map map, BiomeGroup group, bool player, SKShader? terrain = null)
    {
        var definition = group.Definition;
        var strokes = group.Strokes;
        var neighbours = group.Neighbours(out float reach, terrain != null);
        // Reference equality is intentional. Point arrays are immutable between
        // revisions and a replaced stroke must invalidate its whole union.
        var node = _fields.First;
        while (node != null && node.Value.Strokes[0].Id != strokes[0].Id) node = node.Next;
        if (node != null)
        {
            _fields.Remove(node);
            if (!node.Value.Matches(map, definition, strokes, player, neighbours, reach))
            {
                _fieldBytes -= node.Value.Cost;
                node.Value.Mask.Dispose();
                node = null;
            }
        }
        BiomeField field;
        if (node == null)
        {
            field = new BiomeField(map, definition, strokes, player, neighbours, reach);
            _fieldBytes += field.Cost;
            while ((_fieldBytes > 24L * 1024 * 1024 || _fields.Count >= 32) && _fields.Last != null)
            {
                var expired = _fields.Last.Value;
                _fieldBytes -= expired.Cost;
                expired.Mask.Dispose();
                _fields.RemoveLast();
            }
            _fields.AddFirst(field);
        }
        else
        {
            field = node.Value;
            _fields.AddFirst(node);
        }
        PaintBiomeField(canvas, map, definition, field, terrain ?? _coast.ClipShader);
    }

    private void PaintBiomeField(SKCanvas canvas, Map map, BiomeDefinition definition, BiomeField field, SKShader? ground)
    {
        if (canvas.QuickReject(field.Bounds)) return;
        int saved = canvas.Save();
        try
        {
            canvas.ClipRect(field.Bounds);
            canvas.SaveLayer();
            BiomeMaterial(canvas, definition, map.Seed, map.Width, map.Height, field.DetailChance);
            using var mask = field.Mask.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Sampling, field.Matrix);
            using var land = ground == null ? null : SKShader.CreateBlend(SKBlendMode.DstIn, mask, ground);
            using var apply = new SKPaint { BlendMode = SKBlendMode.DstIn, Shader = land ?? mask };
            canvas.DrawPaint(apply);
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }

    private sealed class BiomeField
    {
        private readonly int _width, _height, _seed, _step;
        private readonly bool _player;
        private readonly BiomeDefinition _definition;
        private readonly Item[] _neighbours;
        private readonly int _reach;
        private readonly byte[]? _details;
        public Item[] Strokes { get; }
        public SKBitmap Mask { get; }
        public SKRect Bounds { get; }
        public SKMatrix Matrix { get; }
        public long Cost { get; }

        public bool Matches(Map map, BiomeDefinition definition, List<Item> strokes, bool player, Item[] neighbours, float reach) =>
            _player == player && _width == map.Width && _height == map.Height && _seed == map.Seed &&
            _definition == definition && _reach == (int)MathF.Round(reach / _step) &&
            Strokes.SequenceEqual(strokes, ReferenceEqualityComparer.Instance) &&
            _neighbours.SequenceEqual(neighbours, ReferenceEqualityComparer.Instance);

        public float DetailChance(float x, float y)
        {
            if (!Bounds.Contains(x, y)) return 0;
            int u = (int)((x - Bounds.Left) / _step), v = (int)((y - Bounds.Top) / _step);
            if (_details != null) return _details[u + v * Mask.Width] / 255f;
            return Mask.GetPixelSpan()[u + v * Mask.RowBytes] != 0 ? 1 : 0;
        }

        public BiomeField(Map map, BiomeDefinition definition, List<Item> strokes, bool player,
            Item[]? neighbours = null, float reach = 0)
        {
            _definition = definition;
            _neighbours = neighbours ?? [];
            Strokes = [.. strokes];
            _width = map.Width;
            _height = map.Height;
            _seed = map.Seed;
            _player = player;
            // Work in a single map-aligned lattice. Cropping to the occupied
            // extent avoids whole-map allocations for small islands of paint.
            // Spacing never depends on the viewport, tile, or group bounds.
            _step = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((double)_width * _height / 4194304)));
            _reach = (int)MathF.Round(reach / _step);
            int cols = (_width + _step - 1) / _step, rows = (_height + _step - 1) / _step;
            int left = cols - 1, top = rows - 1, right = 1, bottom = 1;
            foreach (var stroke in strokes)
            {
                float margin = stroke.Size / 2 + 2 * _step * (Math.Max((int)Radius(stroke), _reach) + 2);
                foreach (var p in stroke.Points)
                {
                    left = Math.Min(left, (int)Math.Floor((p.X - margin) / _step));
                    top = Math.Min(top, (int)Math.Floor((p.Y - margin) / _step));
                    right = Math.Max(right, (int)Math.Ceiling((p.X + margin) / _step));
                    bottom = Math.Max(bottom, (int)Math.Ceiling((p.Y + margin) / _step));
                }
            }
            left = Math.Max(0, left);
            top = Math.Max(0, top);
            int w = Math.Max(1, Math.Min(cols, right) - left), h = Math.Max(1, Math.Min(rows, bottom) - top);
            Bounds = SKRect.Create(left * _step, top * _step, w * _step, h * _step);
            var transform = SKMatrix.CreateScale(_step, _step);
            transform.TransX = Bounds.Left;
            transform.TransY = Bounds.Top;
            Matrix = transform;
            using var data = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            Rasterize(data, left, top);
            Mask = new SKBitmap(w, h, SKColorType.Alpha8, SKAlphaType.Premul);
            if (definition.Transition != null && definition.Decoration != BiomeDecor.None && definition.Density > 0)
                _details = new byte[w * h];
            Cost = (long)Mask.RowBytes * h + Strokes.Sum(s => 256L + s.Points.Length * 8L) +
                (_details?.LongLength ?? 0) + 8L * _neighbours.Length;
            try
            {
                Smooth(data, left, top, _neighbours.Length == 0 ? null : Adjacency(w, h, left, top));
                Mask.NotifyPixelsChanged();
                Mask.SetImmutable();
            }
            catch
            {
                Mask.Dispose();
                throw;
            }
        }

        private byte Radius(Item stroke)
        {
            float blend = _definition.Transition.GetValueOrDefault();
            float radius = BiomeRadius(stroke, blend);
            return (byte)Math.Clamp((int)MathF.Round(radius / _step), 1, 88);
        }

        private void Rasterize(SKBitmap data, int left, int top)
        {
            using var canvas = new SKCanvas(data);
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(-left, -top);
            canvas.Scale(1f / _step);
            using var paint = new SKPaint
            {
                BlendMode = SKBlendMode.Src,
                StrokeCap = SKStrokeCap.Round,
                StrokeJoin = SKStrokeJoin.Round
            };
            // Blue encodes the local sampling radius. Green holds maximum
            // opacity. Red is the binary union, independent of path overlap.
            // First extend attributes into neighbouring empty cells, then
            // overwrite interiors. Duplicate marks never darken a seam.
            var sorted = Strokes.OrderBy(s => s.Opacity).ThenBy(s => s.Size).ToArray();
            for (int pass = 0; pass < 2; pass++)
            foreach (var stroke in sorted)
            {
                byte radius = Radius(stroke);
                float diameter = Math.Max(_step * 1.5f, stroke.Size) + (pass == 0 ? Math.Max((int)radius, _reach) * 3 * _step : 0);
                paint.Color = new SKColor((byte)pass, Alpha(stroke.Opacity), radius);
                Geometry.Brush(canvas, stroke with { Size = diameter }, paint);
            }
        }

        // Additional cover from the other materials above this one, cropped to
        // the same lattice. Never include another layer, a hidden stroke or a
        // stroke on the far side of an eraser. Max alpha avoids double counting.
        private int[] Adjacency(int w, int h, int left, int top)
        {
            using var marks = new SKBitmap(w, h, SKColorType.Alpha8, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(marks))
            using (var ink = new SKPaint { BlendMode = SKBlendMode.Src, StrokeCap = SKStrokeCap.Round,
                StrokeJoin = SKStrokeJoin.Round })
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Translate(-left, -top);
                canvas.Scale(1f / _step);
                foreach (var stroke in _neighbours.OrderBy(s => s.Opacity))
                {
                    ink.Color = SKColors.White.WithAlpha(Alpha(stroke.Opacity));
                    Geometry.Brush(canvas, stroke with { Size = Math.Max(_step * 1.5f, stroke.Size) }, ink);
                }
            }
            int stride = marks.RowBytes, pitch = w + 1;
            var src = marks.GetPixelSpan();
            var integral = new int[pitch * (h + 1)];
            for (int y = 0; y < h; y++)
            {
                int sum = 0;
                for (int x = 0; x < w; x++)
                {
                    sum += src[y * stride + x];
                    integral[(y + 1) * pitch + x + 1] = integral[y * pitch + x + 1] + sum;
                }
            }
            return integral;
        }

        private static float Ramp(float value)
        {
            float a = Math.Clamp(value, 0, 1);
            return a * a * (3 - 2 * a);
        }

        // Integral image of the union: two nearby shores contribute to the
        // same sample and bridge a small gap, while remote islands stay apart.
        // O(cells) for varied brush radii, regardless of the number of strokes.
        private void Smooth(SKBitmap data, int left, int top, int[]? neighbours)
        {
            var src = data.GetPixelSpan();
            var dst = Mask.GetPixelSpan();
            int w = data.Width, h = data.Height, pitch = w + 1;
            // SKBitmap.RowBytes invokes a native call. Keep it out of the
            // per-cell kernel, including the common transparent padding.
            int sourceStride = data.RowBytes, maskStride = Mask.RowBytes;
            var integral = new int[pitch * (h + 1)];
            for (int y = 0; y < h; y++)
            {
                int sum = 0;
                for (int x = 0, p = y * sourceStride + 2; x < w; x++, p += 4)
                {
                    sum += src[p];
                    integral[(y + 1) * pitch + x + 1] = integral[y * pitch + x + 1] + sum;
                }
            }
            uint seed = BiomeSeed(_definition.Id, _seed);
            float width = .045f + .79f * _definition.Transition.GetValueOrDefault();
            for (int y = 0; y < h; y++)
            for (int x = 0, p = y * sourceStride; x < w; x++, p += 4)
            {
                int r = src[p], dstIndex = y * maskStride + x;
                if (r == 0) { dst[dstIndex] = 0; continue; }
                int l = Math.Max(0, x - r), t = Math.Max(0, y - r);
                int b = Math.Min(h, y + r + 1), end = Math.Min(w, x + r + 1);
                int count = integral[b * pitch + end] - integral[b * pitch + l]
                          - integral[t * pitch + end] + integral[t * pitch + l];
                int area = (b - t) * (end - l);
                if (count == 0 && _reach <= r) { dst[dstIndex] = 0; continue; }
                if (count == area && (neighbours == null || _details == null))
                {
                    dst[dstIndex] = src[p + 1];
                    if (_details != null) _details[y * w + x] = 255;
                    continue;
                }
                float coverage = count / (float)area;
                float opacity = src[p + 1] / 255f;
                if (_definition.Transition is float transition)
                {
                    // A sharp undercoat still needs to meet the *other*
                    // material's wider falloff. Use its extent only for the
                    // contact test, never for the shape of the original stroke.
                    float contact = coverage;
                    if (_reach > r)
                    {
                        l = Math.Max(0, x - _reach);
                        t = Math.Max(0, y - _reach);
                        b = Math.Min(h, y + _reach + 1);
                        end = Math.Min(w, x + _reach + 1);
                        area = (b - t) * (end - l);
                        int lower = integral[b * pitch + end] - integral[b * pitch + l]
                                  - integral[t * pitch + end] + integral[t * pitch + l];
                        if (lower == 0) { dst[dstIndex] = 0; continue; }
                        contact = lower / (float)area;
                    }
                    float upper = neighbours == null ? 0 :
                        (neighbours[b * pitch + end] - neighbours[b * pitch + l] -
                         neighbours[t * pitch + end] + neighbours[t * pitch + l]) / (area * 255f);
                    // The falloff is centered just outside the brush edge, so a
                    // pair of nearby marks still joins. Taper the noise itself
                    // to zero at both ends to avoid isolated hard flecks.
                    float local = coverage;
                    if (coverage is > 0 and < 1 && _definition.Roughness > 0)
                    {
                        int wx = (left + x) * _step, wy = (top + y) * _step;
                        float wobble = Noise(seed, wx, wy, 53) * .14f + Noise(seed + 1, wx, wy, 19) * .12f
                                     + Noise(seed + 2, wx, wy, 7) * .071f + Noise(seed + 3, wx, wy, 3) * .035f;
                        local += wobble * _definition.Roughness * 4 * coverage * (1 - coverage);
                    }
                    float amount = Ramp(.5f + (local - .405f) / width);
                    if (r == 1 && src[p + 2] != 0) amount = 1;
                    // Reduce the population separately from paint alpha. This
                    // keeps sparse trees at a forest border even if a meadow
                    // is painted over a fully covered portion of the forest.
                    if (_details != null)
                    {
                        float rim = Math.Min(amount, 1 - upper);
                        float thin = Ramp((rim - .08f) / .79f);
                        _details[y * w + x] = amount < .002f ? (byte)0 : Alpha(1 - (.48f + .52f * transition) * (1 - thin));
                    }
                    if (upper > 0 && coverage < 1)
                    {
                        // Two half-transparent edges composed source-over would
                        // leave 25% of the substrate visible. Extend the lower
                        // material under the transition, fading the extension
                        // away again across real gaps and translucent strokes.
                        float join = Ramp((contact + upper - .88f) / .115f) * Ramp(upper / .22f)
                                   * Ramp(contact / .10f);
                        amount += (1 - amount) * join;
                    }
                    dst[dstIndex] = Alpha(amount * opacity);
                    continue;
                }
                // No transition property in an older file. Keep its original
                // threshold, noise, spacing and occupancy semantics exactly.
                if (coverage is > 0 and < .8f && _definition.Roughness > 0)
                {
                    int wx = (left + x) * _step, wy = (top + y) * _step;
                    float wobble = Noise(seed, wx, wy, 31) * .132f + Noise(seed + 1, wx, wy, 12) * .09f
                                 + Noise(seed + 2, wx, wy, 5) * .058f;
                    coverage += wobble * _definition.Roughness;
                }
                float a = Math.Clamp((coverage - .205f) / .32f, 0, 1);
                if (r == 1 && src[p + 2] != 0) a = 1; // Keep even subcell strokes visible.
                dst[dstIndex] = Alpha(a * a * (3 - 2 * a) * opacity);
            }
        }

        private static float Noise(uint seed, int x, int y, int wavelength)
        {
            int a = x / wavelength, b = y / wavelength;
            float u = (float)(x % wavelength) / wavelength, v = (float)(y % wavelength) / wavelength;
            float Value(int i, int j) => (BiomeHash(seed, i, j) & 65535) / 32767.5f - 1;
            float top = Value(a, b) * (1 - u) + Value(a + 1, b) * u;
            float bottom = Value(a, b + 1) * (1 - u) + Value(a + 1, b + 1) * u;
            return top * (1 - v) + bottom * v;
        }
    }
}
