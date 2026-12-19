namespace ZHAtlas.Core;

/// <summary>Monotone Hermite interpolation of the normalized diameters of an open path.</summary>
public static class WidthProfile
{
    /// <summary>The segment starts at pressure[segment]. The parameter uses the same 0..1 range as the Bézier centerline.</summary>
    public static float WidthAt(float[] pressure, int segment, float t)
    {
        var (a, b) = Controls(pressure, segment);
        float start = pressure[segment], end = pressure[segment + 1];
        t = Math.Clamp(t, 0, 1);
        float s = 1 - t;
        float value = s * s * (s * start + 3 * t * a) + t * t * (3 * s * b + t * end);
        return Math.Clamp(value, Math.Min(start, end), Math.Max(start, end));
    }

    /// <summary>Bézier controls shared with the renderer's adaptive subdivision.</summary>
    public static (float A, float B) Controls(float[] pressure, int segment)
    {
        ArgumentNullException.ThrowIfNull(pressure);
        if (segment < 0 || segment >= pressure.Length - 1)
            throw new ArgumentOutOfRangeException(nameof(segment));

        // Harmonic mean of neighboring slopes. Flat at a local maximum,
        // minimum or plateau, so tapering never overshoots either endpoint.
        float Slope(int i)
        {
            if (i == 0) return pressure[1] - pressure[0];
            if (i == pressure.Length - 1) return pressure[^1] - pressure[^2];
            float left = pressure[i] - pressure[i - 1], right = pressure[i + 1] - pressure[i];
            return left * right <= 0 ? 0 : 2 * left * right / (left + right);
        }

        return (pressure[segment] + Slope(segment) / 3, pressure[segment + 1] - Slope(segment + 1) / 3);
    }
}
