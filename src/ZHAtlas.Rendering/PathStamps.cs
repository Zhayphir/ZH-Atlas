using SkiaSharp;
using ZHAtlas.Core;
namespace ZHAtlas.Rendering;

public static class PathStamps
{
    public static Item[] Place(Item path, Item stamp, float interval, bool orient)
    {
        if (path.Points.Length < 2 || stamp.Kind != Kind.Stamp || !float.IsFinite(interval) || interval < 1 || stamp.Size <= 0)
            throw new ArgumentException("Invalid stamp or spacing");
        using var line = LabelTypesetter.Path(path);
        using var measure = new SKPathMeasure(line, false, 3);
        float length = measure.Length;
        if (!float.IsFinite(length) || length / interval > 50000)
            throw new InvalidOperationException("Reduce path density (50 000 per operation).");
        List<Item> results = [];
        var group = Guid.NewGuid();
        int count = (int)MathF.Floor(length / interval);
        float origin = (length - interval * count) / 2;
        for (int i = 0; i <= count; i++)
        {
            if (!measure.GetPositionAndTangent(Math.Min(length, origin + i * interval), out var p, out var t)) continue;
            results.Add(stamp with
            {
                Id = Guid.NewGuid(),
                Group = group,
                Points = [new(p.X, p.Y)],
                Angle = (stamp.Angle + (orient ? MathF.Atan2(t.Y, t.X) * 180 / MathF.PI : 0)) % 360,
                Secret = path.Secret || stamp.Secret
            });
        }
        return [.. results];
    }
}
