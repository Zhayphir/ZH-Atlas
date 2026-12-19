using ZHAtlas.Core;

namespace ZHAtlas.Editor;

public enum GroundConversion { Empty, Ready, Locked, Grouped, Effects, Overlap, Linked, Invalid }

public sealed partial class Session
{
    static bool Intersects(Clip a, Clip b) => a == Clip.None || b == Clip.None || a == b;
    static bool GroundSource(Item item) => item.Kind is Kind.Paint or Kind.Erase or Kind.Biome;

    // Store only the instructions needed to reproduce the material. No selection,
    // control handles, group or object transforms can travel into the surface.
    static Item Material(Item item) => new()
    {
        Id = item.Id, Kind = item.Kind, Secret = item.Secret,
        Points = item.Points, Pressure = item.Pressure, Size = item.Size, Opacity = item.Opacity,
        Softness = item.Softness, Clip = item.Clip, Color = item.Color,
        Asset = item.Kind == Kind.Erase ? "" : item.Asset,
        // Biomes take their scale and transition from the project definition.
        Angle = item.Kind == Kind.Biome ? 0 : item.Angle,
        TextureOffset = item.Kind == Kind.Biome ? default : item.TextureOffset,
        TextureScale = item.Kind == Kind.Biome ? 1 : item.TextureScale,
        NaturalEdge = item.Kind == Kind.Biome ? null : item.NaturalEdge,
        Smooth = item.Smooth, Roughness = item.Roughness
    };

    bool CanReplay(Item i)
    {
        if (i.Id == Guid.Empty || i.Points.Length == 0) return false;
        if (i.Kind == Kind.Biome) return ValidBiomeStroke(i);
        return (i.NaturalEdge is null or >= 0 and <= 1) &&
            (i.Kind == Kind.Erase || i.Asset.Length == 0 || BiomeDefinition.Textures.Contains(i.Asset) ||
                i.Asset.StartsWith("u-", StringComparison.Ordinal)) &&
            (i.Size != 0 || i.Pressure == null && i.Points.Length >= 3 && i.Points.Distinct().Take(3).Count() == 3);
    }

    public bool PaintGround(Item stroke)
    {
        if (!GroundSource(stroke)) throw new ArgumentException("Expected a ground material or eraser.", nameof(stroke));
        if (!Writable || stroke.Locked || stroke.Opacity is not (> 0 and <= 1) ||
            !CanReplay(stroke) || !Intersects(stroke.Clip, Layer.Clip)) return false;
        if (stroke.Kind == Kind.Erase && !Layer.Ground.Exists(i => i.Kind is (Kind.Paint or Kind.Biome) &&
            i.Opacity > 0 && Intersects(i.Clip, stroke.Clip) && Intersects(i.Clip, Layer.Clip))) return false;

        var mark = Material(stroke);
        bool Replaceable(Item previous)
        {
            if (previous.Secret || Document.Campaign.Subjects.ContainsKey(previous.Id) ||
                Document.Campaign.InitialBorders.Contains(previous.Id) || mark.Clip != Clip.None && previous.Clip != mark.Clip) return false;
            float pad = previous.Size * .5f + Math.Min(48, previous.Size * previous.Softness * .18f) * 4;
            // Preserve any material outside the canvas. Enlarging it can expose earlier strokes.
            return previous.Points.All(p => p.X >= pad && p.Y >= pad &&
                p.X <= Document.Width - pad && p.Y <= Document.Height - pad);
        }
        bool covers = mark.Kind == Kind.Paint && !mark.Secret && mark.Opacity == 1 && mark.Size == 0 &&
            (mark.Asset.Length == 0 || BiomeDefinition.Textures.Contains(mark.Asset)) &&
            mark.Points is [var a, var b, var c, var d] && a == default && b == new Pt(Document.Width, 0) &&
            c == new Pt(Document.Width, Document.Height) && d == new Pt(0, Document.Height);
        Edit(() =>
        {
            // A solid fill replaces the covered portion of this material history.
            // A translucent pattern or a private edit must retain its underpainting.
            if (covers) Layer.Ground.RemoveAll(Replaceable);
            Layer.Ground.Add(mark);
        });
        return true;
    }

    public static bool CanBlendGround(Item mark) => mark is { Kind: Kind.Paint, Locked: false, Size: > 0, Opacity: > 0 }
        && mark.Size * mark.Softness * .18f > .3f;

    // Only change the feathered texture rims, never the reach of an eraser,
    // the shore, a biome definition, or the ordering of existing marks.
    public int BlendGround(float intensity)
    {
        if (!Writable || intensity is not (>= 0 and <= 1)) return 0;
        var ground = Layer.Ground;
        bool Eligible(Item mark) => CanBlendGround(mark) && mark.NaturalEdge.GetValueOrDefault() != intensity;
        if (!ground.Exists(Eligible)) return 0;
        int count = 0;
        Edit(() =>
        {
            for (int i = 0; i < ground.Count; i++)
                if (Eligible(ground[i]))
                {
                    ground[i] = ground[i] with { NaturalEdge = intensity };
                    count++;
                }
        });
        return count;
    }

    // Explicit conversion only. An eraser after a stamp may be cutting out that
    // stamp, and an eraser moved to the soil could reveal hidden content.
    public GroundConversion CheckGroundConversion()
    {
        if (!Layer.Items.Exists(GroundSource)) return GroundConversion.Empty;
        if (!Writable) return GroundConversion.Locked;
        if (!Neutral(Layer)) return GroundConversion.Effects;
        bool objectBelow = false;
        foreach (var i in Layer.Items)
        {
            if (!GroundSource(i)) { objectBelow |= Decoration(i); continue; }
            if (i.Locked) return GroundConversion.Locked;
            if (i.Group != null) return GroundConversion.Grouped;
            if (Document.Campaign.Subjects.ContainsKey(i.Id) || Document.Campaign.InitialBorders.Contains(i.Id))
                return GroundConversion.Linked;
            if (i.Kind == Kind.Erase && (objectBelow || Layer.SortY || Layer.Ground.Count > 0))
                return GroundConversion.Overlap;
            if (!CanReplay(i)) return GroundConversion.Invalid;
        }
        return GroundConversion.Ready;
    }

    public bool IntegratePaint()
    {
        if (CheckGroundConversion() != GroundConversion.Ready) return false;
        var layer = Layer;
        IEnumerable<Item> marks = layer.Items.Where(GroundSource);
        if (layer.SortY) marks = marks.OrderBy(i => i.Points[0].Y);
        var converted = marks.Select(Material).ToArray();
        Edit(() =>
        {
            layer.Ground.AddRange(converted);
            layer.Items.RemoveAll(GroundSource);
            foreach (var mark in converted) Selected.Remove(mark.Id);
        });
        return true;
    }
}
