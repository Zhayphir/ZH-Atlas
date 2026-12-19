using ZHAtlas.Core;

namespace ZHAtlas.Editor;

public sealed partial class Session
{
    public int BiomeUseCount(string id) =>
        Document.Layers.Sum(l => l.Ground.Concat(l.Items).Count(i => i.Kind == Kind.Biome && i.Asset == id));

    public bool CanEditBiome(string id) => !Document.Layers.Any(layer =>
        layer.Ground.Concat(layer.Items).Any(i => i.Kind == Kind.Biome && i.Asset == id && (i.Locked || layer.Locked)));

    public bool SaveBiome(BiomeDefinition definition, bool create)
    {
        int index = Document.Biomes.FindIndex(b => b.Id == definition.Id);
        if (create != (index == -1) || !create && !CanEditBiome(definition.Id) ||
            definition.Id.Length is < 5 or > 128 || !definition.Id.StartsWith("bio-", StringComparison.Ordinal) ||
            definition.Id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) ||
            string.IsNullOrWhiteSpace(definition.Name) || definition.Name.Length > 100 ||
            definition.Name.Any(char.IsControl) || !BiomeDefinition.Textures.Contains(definition.Texture) ||
            !Enum.IsDefined(definition.Decoration) || definition.Density is not (>= 0 and <= 1) ||
            definition.Roughness is not (>= 0 and <= 1) || definition.Scale is not (>= .1f and <= 5) ||
            definition.DetailScale is not (>= .4f and <= 3) || definition.Spacing is not (>= .5f and <= 2) ||
            definition.Transition is { } transition && transition is not (>= 0 and <= 1)) return false;
        if (index >= 0 && Document.Biomes[index] == definition) return true;
        Edit(() =>
        {
            if (create) Document.Biomes.Add(definition);
            else Document.Biomes[index] = definition;
        });
        return true;
    }

    public bool RemoveBiome(string id)
    {
        int slot = Document.Biomes.FindIndex(b => b.Id == id);
        if (slot < 0 || Document.Biomes.Count <= 1 || BiomeUseCount(id) != 0) return false;
        Edit(() => Document.Biomes.RemoveAt(slot));
        return true;
    }

    bool ValidBiomeStroke(Item stroke) =>
        stroke.Clip == Clip.Land && stroke.Points.Length is >= 1 and <= 65536 &&
        stroke.Size is >= 1 and <= 32768 && stroke.Pressure == null &&
        stroke.HandlesIn == null && stroke.HandlesOut == null &&
        Document.Biomes.Any(b => b.Id == stroke.Asset);

    public bool PaintBiome(Item stroke) => stroke.Kind == Kind.Biome && PaintGround(stroke);

    // Called only on unsorted, unclipped normal layers. In a ground journal
    // paint and erase end a run. Historical objects join through all but erase.
    // Also inspect the seam after private strokes have been removed.
    public bool WouldJoinBiomes(Layer lower, Layer upper)
    {
        bool BiomeAtEdge(List<Item> entries, bool start, bool ground, bool player)
        {
            for (int at = start ? 0 : entries.Count - 1; at >= 0 && at < entries.Count; at += start ? 1 : -1)
            {
                var i = entries[at];
                if (!ground && i.Kind is not (Kind.Biome or Kind.Erase)) continue;
                if (i.Opacity <= 0 || i.Points.Length == 0 ||
                    (!ground || i.Kind == Kind.Biome) && i.Opacity * 255 < .5f ||
                    player && WorldAtlas.Restricted(Document, i)) continue;
                return i.Kind == Kind.Biome;
            }
            return false;
        }

        bool Join(List<Item> below, List<Item> above, bool ground) =>
            below.Count > 0 && above.Count > 0 &&
            (BiomeAtEdge(below, false, ground, false) && BiomeAtEdge(above, true, ground, false) ||
             !lower.Secret && !upper.Secret && BiomeAtEdge(below, false, ground, true) && BiomeAtEdge(above, true, ground, true));

        return Join(lower.Ground, upper.Ground, true) || Join(lower.Items, upper.Items, false);
    }
}
