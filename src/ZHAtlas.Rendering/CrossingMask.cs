using System.Numerics;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Coverage inherited by a deck from its earlier stroke. The owner, drawn
/// later, already receives its own layer mask and any subsequent erasers.
/// </summary>
internal sealed class CrossingMask : IEquatable<CrossingMask>
{
    // Shared by all crossings of a layer. Freeze the visible mask sequence once,
    // preserving original order even if artwork is sorted on Y. Erasers follow
    // actual paint order and are filled during the index traversal.
    internal sealed class LayerStrokes(Layer layer, bool player)
    {
        public readonly List<Item> Erasers = [];
        public readonly bool Inverted = layer.MaskInverted;
        public readonly Item[] Mask = layer.MaskEnabled
            ? layer.Items.Where(i => i.Kind is Kind.MaskHide or Kind.MaskReveal &&
                i.Points.Length != 0 && i.Opacity > 0 && (!player || !i.Secret)).ToArray()
            : [];

        private SKRect? _area;
        // Conservative map-space bounds. Pressure never exceeds the diameter,
        // and Skia's blur contribution extends by roughly three standard deviations.
        public SKRect Area => _area ??= ComputeArea();
        private SKRect ComputeArea()
        {
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (var stroke in Erasers.Concat(Mask))
            {
                float pad = stroke.Size * .5f + 4 * Math.Min(48, stroke.Size * stroke.Softness * .18f) + 3;
                foreach (var p in stroke.Points)
                {
                    left = Math.Min(left, p.X - pad);
                    right = Math.Max(right, p.X + pad);
                    top = Math.Min(top, p.Y - pad);
                    bottom = Math.Max(bottom, p.Y + pad);
                }
            }
            return new SKRect(left, top, right, bottom);
        }
    }

    private readonly LayerStrokes _strokes;
    private readonly int _from, _until;
    private readonly bool _applyMask;

    private CrossingMask(LayerStrokes strokes, int from, int until, bool applyMask) =>
        (_strokes, _from, _until, _applyMask) = (strokes, from, until, applyMask);

    public static CrossingMask? Between(LayerStrokes strokes, int from, int? sameLayerUntil)
    {
        int until = sameLayerUntil ?? strokes.Erasers.Count;
        bool applyMask = sameLayerUntil == null && strokes.Mask.Length > 0;
        return until <= from && !applyMask ? null : new(strokes, from, until, applyMask);
    }

    // A neighboring edit rebuilds the network. Retain still-identical crossing
    // bounds without invalidating every masked deck of a large composited map.
    public bool Equals(CrossingMask? other)
    {
        if (other == null || _applyMask != other._applyMask || _until - _from != other._until - other._from)
            return false;
        if (_applyMask)
        {
            if (_strokes.Inverted != other._strokes.Inverted || _strokes.Mask.Length != other._strokes.Mask.Length)
                return false;
            for (int i = 0; i < _strokes.Mask.Length; ++i)
                if (!ReferenceEquals(_strokes.Mask[i], other._strokes.Mask[i])) return false;
        }
        for (int i = 0; i < _until - _from; ++i)
            if (!ReferenceEquals(_strokes.Erasers[_from + i], other._strokes.Erasers[other._from + i])) return false;
        return true;
    }

    public override bool Equals(object? other) => Equals(other as CrossingMask);
    public override int GetHashCode() => HashCode.Combine(_applyMask, _until - _from);

    public bool Affects(SKRect bounds) => _applyMask && _strokes.Inverted || _strokes.Area.IntersectsWith(bounds);

    public void Apply(SKCanvas canvas, SKShader ground)
    {
        for (int i = _from; i < _until; ++i)
            MapRenderer.DrawRemoval(canvas, _strokes.Erasers[i], ground);
        if (_applyMask) MapRenderer.ApplyArtMask(canvas, _strokes.Mask, _strokes.Inverted, ground);
    }

    // A cut through the actual junction must not leave disconnected piers on
    // either bank. Test only complete occlusion. Use a fixed map-space pixel,
    // independent of output bands, clipping rectangles and user zoom. Partial
    // coverage is still replayed at full resolution onto the isolated deck.
    public bool Visible(Vector2 center, SKShader ground)
    {
        if (!_strokes.Area.Contains(center.X, center.Y)) return !_applyMask || !_strokes.Inverted;
        using var pixel = new SKBitmap(1, 1, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(pixel);
        canvas.Clear(SKColors.White);
        canvas.Translate(.5f - center.X, .5f - center.Y);
        Apply(canvas, ground);
        return pixel.GetPixel(0, 0).Alpha != 0;
    }
}
