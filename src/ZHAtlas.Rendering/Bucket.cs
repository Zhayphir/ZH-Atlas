using System.Buffers;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Extract a four-connected region from the renderer's A8 mask without modifying it.
/// Border walks keep the filled cell on the right, so internal rings have negative winding.
/// </summary>
internal static class Bucket
{
    private const byte Component = 1;
    private const byte TopTraced = 2;

    public static Pt[] Trace(SKBitmap mask, Pt seed, int width, int height)
    {
        int w = mask.Width, h = mask.Height;
        int stride = w + 2;
        int count = stride * (h + 2);
        // A one-cell border makes all four adjacent cells and all diagonals safe to read.
        byte[] state = ArrayPool<byte>.Shared.Rent(count);
        try
        {
            Array.Clear(state, 0, count);
            int x0 = Math.Min((int)(seed.X * (w / (float)width)), w - 1);
            int y0 = Math.Min((int)(seed.Y * (h / (float)height)), h - 1);
            var pixels = mask.GetPixelSpan();
            bool land = pixels[y0 * mask.RowBytes + x0] >= 128;
            for (int y = 0; y < h; y++)
            {
                int src = y * mask.RowBytes;
                int dst = (y + 1) * stride + 1;
                for (int x = 0; x < w; x++)
                    if ((pixels[src + x] >= 128) == land) state[dst + x] = 4;
            }
            Flood(state, stride, (y0 + 1) * stride + x0 + 1);
            return Outlines(state, stride, w, h, width, height);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(state);
        }
    }

    private static void Flood(byte[] state, int stride, int seed)
    {
        // Runs avoid queueing a separate entry for every pixel of a large empty ocean.
        Stack<int> pending = new();
        pending.Push(seed);
        while (pending.TryPop(out int at))
        {
            if (state[at] != 4) continue;
            while (state[at - 1] == 4) at--;
            bool up = false, down = false;
            for (; state[at] == 4; at++)
            {
                state[at] = Component;
                if (state[at - stride] == 4)
                {
                    if (!up) pending.Push(at - stride);
                    up = true;
                }
                else up = false;
                if (state[at + stride] == 4)
                {
                    if (!down) pending.Push(at + stride);
                    down = true;
                }
                else down = false;
            }
        }
    }

    private static Pt[] Outlines(byte[] state, int stride, int w, int h, int width, int height)
    {
        ReadOnlySpan<int> delta = [1, stride, -1, -stride];
        List<Pt> points = [];
        bool Filled(int index) => (state[index] & Component) != 0;
        for (int y = 1; y <= h; y++)
            for (int x = 1; x <= w; x++)
            {
                int start = y * stride + x;
                if (state[start] != Component || Filled(start - stride)) continue;
                int current = start, side = 0;
                int first = points.Count;
                bool emit = true;
                do
                {
                    if (side == 0) state[current] |= TopTraced;
                    if (emit)
                    {
                        int u = current % stride - 1 + (side is 1 or 2 ? 1 : 0);
                        int v = current / stride - 1 + (side is 2 or 3 ? 1 : 0);
                        // Leave room in the 64 MiB layer entry for the point JSON and other objects.
                        if (points.Count >= 1_000_000)
                            throw new InvalidDataException("Contour trop complexe / Contour too complex");
                        points.Add(new((float)((double)u * width / w), (float)((double)v * height / h)));
                    }
                    int forward = current + delta[side];
                    int left = (side + 3) & 3;
                    emit = true;
                    if (!Filled(forward)) side = (side + 1) & 3;
                    else if (Filled(forward + delta[left]))
                    {
                        current = forward + delta[left];
                        side = left;
                    }
                    else
                    {
                        current = forward;
                        emit = false;
                    }
                }
                while (current != start || side != 0);
                points.Add(points[first]);
                if (first > 0) points.Add(points[0]);
            }
        // Geometry.Brush closes the last edge itself.
        if (points.Count > 0) points.RemoveAt(points.Count - 1);
        return [.. points];
    }
}
