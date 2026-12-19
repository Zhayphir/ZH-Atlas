using ZHAtlas.Core;

namespace ZHAtlas.Editor;

public enum TextureRepair { None, Ready, Locked, MixedGroup, LayerEffects }

/// <summary>Null layer means inserting a new layer just below LayerIndex, within the same edit.</summary>
public readonly record struct PaintTarget(Layer? Layer, int LayerIndex, int InsertAt, bool Writable);

public sealed partial class Session
{
    static bool TextureStroke(Item item) => item.Kind is Kind.Paint or Kind.Erase;
    static bool Decoration(Item item) => item.Kind is not
        (Kind.Land or Kind.Water or Kind.Paint or Kind.Erase or Kind.MaskHide or Kind.MaskReveal);

    // A material sampler needs the whole fill. Keep point selection on the
    // outline so a map-sized fill does not intercept a selection rectangle.
    public static bool CoversPaint(Item stroke, Pt point) => stroke.Kind == Kind.Paint &&
        (stroke.Size == 0 ? WorldAtlas.Inside(point, stroke.Points) : Hit(stroke, point, 0));

    // Do not silently inherit a different layer's mask, tone adjustments or blending.
    static bool Neutral(Layer layer) => layer.Blend == Blend.Normal && layer.Clip == Clip.None &&
        layer.Opacity == 1 && layer.Saturation == 1 && layer.Brightness == 1 && layer.Sepia == 0 &&
        !(layer.MaskEnabled && layer.Items.Any(i => i.Kind is Kind.MaskHide or Kind.MaskReveal));

    /// <summary>
    /// The renderer intentionally honors the stored item order, or Y order on sorted layers.
    /// Decide where to insert a *new* paint operation without moving any previous operation.
    /// </summary>
    public PaintTarget TextureTarget(bool underDecor = true)
    {
        var layers = Document.Layers;
        PaintTarget Existing(int index, int slot) =>
            new(layers[index], index, slot, Writable && layers[index].Visible && !layers[index].Locked);
        if (!underDecor) return Existing(Current, Layer.Items.Count);

        int first = 0;
        while (first < Current && !layers[first].Items.Exists(Decoration)) first++;
        var boundary = layers[first];
        int at = boundary.Items.FindIndex(Decoration);
        if (at < 0) at = boundary.Items.Count;

        // A hand-selected ground layer or the common single-layer project.
        // Land, water and layer masks are independent of the stroke position.
        bool active = first == Current && !boundary.SortY;
        if (active && (Current == 0 || at == boundary.Items.Count)) return Existing(first, at);

        // Existing ground strokes may share the bottommost decorated layer.
        // A generated map instead has a dedicated biome layer just underneath.
        bool Suitable(Layer candidate) => !candidate.SortY && candidate.Secret == Layer.Secret &&
            (Neutral(candidate) || candidate.Locked || !candidate.Visible);
        if ((active || Suitable(boundary)) && boundary.Items.Take(at).Any(TextureStroke)) return Existing(first, at);
        // An empty rivers or borders layer can sit between the last ground
        // stroke and the first symbol. Keep the eraser paired with that paint.
        int materialLayer = -1;
        for (int n = first - 1; n >= 0; --n)
        {
            if (!layers[n].Items.Exists(TextureStroke))
            {
                if (materialLayer < 0 && layers[n].Ground.Count > 0 && Suitable(layers[n])) materialLayer = n;
                continue;
            }
            if (Suitable(layers[n])) return Existing(n, layers[n].Items.Count);
            break;
        }
        if (materialLayer >= 0) return Existing(materialLayer, layers[materialLayer].Items.Count);
        if (active) return Existing(first, at);
        if (first > 0 && Suitable(layers[first - 1])) return Existing(first - 1, layers[first - 1].Items.Count);

        // Never turn off Y sorting or change the active layer to manufacture an order.
        return new(null, first, 0, Writable);
    }

    Layer EnsureGround(PaintTarget target, string name)
    {
        if (target.Layer != null) return target.Layer;
        var ground = new Layer { Name = name, Folder = Layer.Folder, Secret = Layer.Secret };
        Document.Layers.Insert(target.LayerIndex, ground);
        Current++; // The previously active layer remains active.
        return ground;
    }

    public bool Paint(Item stroke, bool underDecor = true, string layerName = "Textures")
    {
        if (!TextureStroke(stroke)) throw new ArgumentException("Expected a paint or eraser stroke.", nameof(stroke));
        var target = TextureTarget(underDecor);
        if (!target.Writable) return false;
        if (underDecor && stroke.Kind == Kind.Erase && (target.Layer == null ||
            !target.Layer.Items.Take(target.InsertAt).Any(i => i.Kind == Kind.Paint))) return false;
        Edit(() => EnsureGround(target, layerName).Items.Insert(target.InsertAt, stroke));
        return true;
    }

    public TextureRepair CheckTextureOrder()
    {
        var target = TextureTarget();
        bool local = ReferenceEquals(target.Layer, Layer);
        var moving = Layer.Items.Skip(local ? target.InsertAt : 0).Where(TextureStroke);
        if (!moving.Any()) return TextureRepair.None;
        if (!target.Writable || moving.Any(i => i.Locked)) return TextureRepair.Locked;
        if (!local)
        {
            if (!Neutral(Layer)) return TextureRepair.LayerEffects;
            var groups = Layer.Items.Where(i => TextureStroke(i) && i.Group.HasValue).Select(i => i.Group).ToHashSet();
            if (groups.Count != 0 && Layer.Items.Any(i => !TextureStroke(i) && groups.Contains(i.Group)))
                return TextureRepair.MixedGroup;
        }
        return TextureRepair.Ready;
    }

    /// <summary>Explicit, reversible repair. Never called during load, export or rendering.</summary>
    public bool MoveTexturesBelowDecor(string layerName = "Textures")
    {
        if (CheckTextureOrder() != TextureRepair.Ready) return false;
        var source = Layer;
        var target = TextureTarget();
        bool local = ReferenceEquals(target.Layer, source);
        int from = local ? target.InsertAt : 0;
        IEnumerable<Item> strokes = source.Items.Skip(from).Where(TextureStroke);
        if (source.SortY) strokes = strokes.OrderBy(i => i.Points[0].Y);
        var moving = strokes.ToList();
        Edit(() =>
        {
            var destination = EnsureGround(target, layerName);
            // Preserve the prefix, mask chronology, stable item IDs and the relative
            // order of both texture strokes and erasers, including a sorted source.
            source.Items = source.Items.Take(from).Concat(source.Items.Skip(from).Where(i => !TextureStroke(i))).ToList();
            destination.Items.InsertRange(target.InsertAt, moving);
            if (!local) foreach (var item in moving) Selected.Remove(item.Id);
        });
        return true;
    }
}
