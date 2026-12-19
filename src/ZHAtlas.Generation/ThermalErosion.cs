namespace ZHAtlas.Generation;

/// <summary>Deterministic slope relaxation on a row-major height field with closed edges.</summary>
public static class ThermalErosion
{
    public static void Apply(float[] heights, int width, int height, int erosion, float talusX, float talusY)
    {
        ArgumentNullException.ThrowIfNull(heights);
        if (width < 1 || height < 1 || (long)width * height != heights.Length)
            throw new ArgumentException("Invalid dimensions for this height field.");
        if (erosion is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(erosion));
        if (!(talusX >= 0 && float.IsFinite(talusX))) throw new ArgumentOutOfRangeException(nameof(talusX));
        if (!(talusY >= 0 && float.IsFinite(talusY))) throw new ArgumentOutOfRangeException(nameof(talusY));
        if (erosion == 0) return;

        var delta = new float[heights.Length];
        void Exchange(int a, int b, float limit, float rate)
        {
            float diff = heights[a] - heights[b];
            if (MathF.Abs(diff) <= limit) return;
            float amount = (diff - MathF.CopySign(limit, diff)) * rate;
            delta[a] -= amount;
            delta[b] += amount;
        }

        // Each edge is visited exactly once. Read only the previous pass, then apply
        // all transfers together. Four neighbors receive at most 4 × 1/8 of a peak.
        for (int remaining = erosion; remaining > 0; remaining -= 4)
        {
            float rate = Math.Min(remaining, 4) / 32f;
            Array.Clear(delta);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (x + 1 < width) Exchange(i, i + 1, talusX, rate);
                    if (y + 1 < height) Exchange(i, i + width, talusY, rate);
                }
            for (int i = 0; i < heights.Length; i++) heights[i] += delta[i];
        }
    }
}
