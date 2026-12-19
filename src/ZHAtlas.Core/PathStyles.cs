namespace ZHAtlas.Core;

// Serialized values are append-only. Zero keeps the appearance of all existing maps.
public enum PathStyle { Classic, Dirt, Cobbles, Railway, Trail, River, Rapids, Canal, Province, March, Frontier }

public static class PathStyles
{
    public static string DefaultInk(PathStyle style, Kind kind) => style switch
    {
        PathStyle.Railway => "#776457",
        PathStyle.Dirt => "#C28C52",
        PathStyle.Cobbles => "#AB9F89",
        PathStyle.Trail => "#AF723F",
        PathStyle.Canal => "#449F9D",
        PathStyle.River or PathStyle.Rapids => "#358EB4",
        _ => kind switch { Kind.River => "#52AAC7", Kind.Road => "#D2965F", Kind.Region => "#A53B44", _ => "#962F37" }
    };

    public static bool Supports(Kind kind, PathStyle style) => style switch
    {
        PathStyle.Classic => true,
        PathStyle.Dirt or PathStyle.Cobbles or PathStyle.Railway or PathStyle.Trail => kind == Kind.Road,
        PathStyle.River or PathStyle.Rapids or PathStyle.Canal => kind == Kind.River,
        PathStyle.Province or PathStyle.March => kind == Kind.Region,
        PathStyle.Frontier => kind == Kind.Border,
        _ => false
    };

    public static float[] Taper(Pt[] points, bool reverse = false)
    {
        var widths = new float[points.Length];
        if (points.Length == 0) return widths;
        for (int n = 1; n < points.Length; ++n)
            widths[n] = widths[n - 1] + points[n - 1].Distance(points[n]);
        double total = widths[^1];
        for (int n = 0; n < widths.Length; ++n)
        {
            double f = total > .0001 ? widths[n] / total : (double)n / Math.Max(1, points.Length - 1);
            widths[n] = Math.Clamp(.14f + .86f * (float)(reverse ? 1 - f : f), .14f, 1);
        }
        return widths;
    }
}
