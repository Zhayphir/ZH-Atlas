using ZHAtlas.Core;

namespace ZHAtlas.Editor;

public enum ResizeKind { Uniform, Canvas }
public enum CanvasAnchor
{
    TopLeft, Top, TopRight,
    Left, Center, Right,
    BottomLeft, Bottom, BottomRight
}

public readonly record struct CanvasChange(double Scale, double X, double Y);

/// <summary>Computes a resized copy before committing a single history operation.</summary>
public static class MapSize
{
    public static CanvasChange Plan(Map source, int width, int height, ResizeKind kind, CanvasAnchor anchor)
    {
        if (width is < 64 or > 16384) throw new ArgumentOutOfRangeException(nameof(width));
        if (height is < 64 or > 16384) throw new ArgumentOutOfRangeException(nameof(height));
        if (!Enum.IsDefined(anchor)) throw new ArgumentOutOfRangeException(nameof(anchor));
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        double scale = 1;
        if (kind == ResizeKind.Uniform)
        {
            double byWidth = (double)width / source.Width, byHeight = (double)height / source.Height;
            // Only the raster dimensions may be rounded. All geometry uses one factor.
            if (Math.Abs(byWidth * source.Height - height) <= .5000001) scale = byWidth;
            else if (Math.Abs(byHeight * source.Width - width) <= .5000001) scale = byHeight;
            else throw new ArgumentException("Uniform scaling requires matching aspect ratios.");
        }
        return new(scale, (width - source.Width * scale) * ((int)anchor % 3) / 2,
            (height - source.Height * scale) * ((int)anchor / 3) / 2);
    }

    public static Map Resize(Map source, int width, int height, ResizeKind kind, CanvasAnchor anchor = CanvasAnchor.Center)
    {
        var change = Plan(source, width, height, kind, anchor);
        Pt Point(Pt p)
        {
            double x = p.X * change.Scale + change.X, y = p.Y * change.Scale + change.Y;
            if (!(Math.Abs(x) <= 131072 && Math.Abs(y) <= 131072))
                throw new InvalidDataException("Coordinate exceeds the project format range.");
            return new((float)x, (float)y);
        }
        Pt[] Path(Pt[] path) => Array.ConvertAll(path, Point);
        Item Transform(Item item)
        {
            float size = (float)(item.Size * change.Scale);
            if (item.Kind == Kind.Biome) size = Math.Max(1, size);
            if (!(size >= 0 && size <= 32768) || size == 0 && item.Size != 0)
                throw new InvalidDataException("Object size exceeds the project format range.");
            return item with
            {
                Points = Path(item.Points),
                SplitOutlines = item.SplitOutlines == null ? null : Array.ConvertAll(item.SplitOutlines, Path),
                Size = size,
                HandlesIn = item.HandlesIn == null ? null : Path(item.HandlesIn),
                HandlesOut = item.HandlesOut == null ? null : Path(item.HandlesOut)
            };
        }
        var result = source.Copy();
        result.Width = width;
        result.Height = height;
        double targetCell = source.Cell * change.Scale;
        result.Cell = (float)Math.Clamp(targetCell, 8, 16384);
        // A cell cannot shrink below 8 px. Keep ground distance per pixel consistent
        // by adjusting its represented distance if the cell hits a format bound.
        if (targetCell is < 8 or > 16384)
            result.UnitsPerCell = (float)(source.UnitsPerCell * (result.Cell / targetCell));
        if (!(result.UnitsPerCell > 0 && result.UnitsPerCell <= 1e9f))
            throw new InvalidDataException("Map scale exceeds the project format range.");
        foreach (var layer in result.Layers)
        {
            for (int i = 0; i < layer.Items.Count; i++)
                layer.Items[i] = Transform(layer.Items[i]);
            for (int i = 0; i < layer.Ground.Count; i++)
                layer.Ground[i] = Transform(layer.Ground[i]);
        }
        result.World = source.World.Select(r => r with { Position = Point(r.Position) }).ToList();
        var state = result.Campaign;
        state.Territories = state.Territories.Select(t => t with { Points = Path(t.Points) }).ToList();
        state.Fog = state.Fog.Select(f => f with { Points = Path(f.Points) }).ToList();
        WorldAtlas.Validate(result);
        return result;
    }
}
