using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Independent of the render thread. Retains only image dimensions, a weak source
/// identity and at most 256 managed 128×128 alpha maps (4 MiB of pixel data).
/// Private image arrays are immutable, as in Map.Copy and Sprites.
/// </summary>
public sealed class StampHitCache(string? stampsFolder = null)
{
    const int MaxEntries = 256;
    const int Edge = 128;
    const byte MinAlpha = 8;
    readonly string folder = stampsFolder ?? Path.Combine(AppContext.BaseDirectory, "assets", "stamps");
    readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    readonly LinkedList<string> order = new();
    readonly object gate = new();

    public int Count { get { lock (gate) return entries.Count; } }
    public long Decodes { get; private set; }

    sealed class Entry(string id, byte[]? source)
    {
        readonly WeakReference<byte[]>? identity = source == null ? null : new(source);
        public readonly LinkedListNode<string> Node = new(id);
        public int Width, Height, Columns, Rows;
        public bool Opaque;
        public byte[]? Alpha;
        public StampFoot? Foot;
        public bool Missing => Width == 0;
        public float Ratio => Missing ? 1 : (float)Height / Width;
        public bool Matches(byte[]? bytes) => identity == null ? bytes == null :
            identity.TryGetTarget(out var target) && ReferenceEquals(target, bytes);
    }

    Stream? Open(string id, byte[]? data)
    {
        if (data != null) return new MemoryStream(data, false);
        if (id.Length is 0 or > 155 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_')) return null;
        var path = Path.Combine(folder, id + ".png");
        return File.Exists(path) ? File.OpenRead(path) : null;
    }

    static bool Valid(SKCodec? codec) => codec != null &&
        codec.Info.Width is > 0 and <= 16384 && codec.Info.Height is > 0 and <= 16384 &&
        (long)codec.Info.Width * codec.Info.Height <= 32L * 1024 * 1024 &&
        codec.EncodedFormat is SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp;

    Entry Lookup(Map map, string id, out byte[]? source)
    {
        map.Assets.TryGetValue(id, out source);
        if (entries.TryGetValue(id, out var old))
        {
            order.Remove(old.Node);
            if (old.Matches(source))
            {
                order.AddFirst(old.Node);
                return old;
            }
            entries.Remove(id);
        }
        if (entries.Count == MaxEntries)
        {
            entries.Remove(order.Last!.Value);
            order.RemoveLast();
        }
        var entry = new Entry(id, source);
        using var stream = Open(id, source);
        using var codec = stream == null ? null : SKCodec.Create(stream);
        if (Valid(codec))
        {
            entry.Width = codec!.Info.Width;
            entry.Height = codec.Info.Height;
            entry.Opaque = codec.Info.AlphaType == SKAlphaType.Opaque;
        }
        order.AddFirst(entry.Node);
        entries[id] = entry;
        return entry;
    }

    bool ReadAlpha(Entry entry, byte[]? source, bool measure)
    {
        using var stream = Open(entry.Node.Value, source);
        using var codec = stream == null ? null : SKCodec.Create(stream);
        if (!Valid(codec) || codec!.Info.Width != entry.Width || codec.Info.Height != entry.Height) return false;

        // Ask the codec to subsample when supported. PNG may require a full,
        // transient decode. The cached plane never stores RGB or a native handle.
        float scale = Math.Min(1, (float)Edge / Math.Max(entry.Width, entry.Height));
        var size = codec.GetScaledDimensions(scale);
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        Decodes++;
        using var bitmap = SKBitmap.Decode(codec, info);
        if (bitmap == null) return false;
        int cols = entry.Columns = Math.Min(Edge, bitmap.Width);
        int rows = entry.Rows = Math.Min(Edge, bitmap.Height);
        var alpha = new byte[rows * cols];
        var pixels = bitmap.GetPixelSpan();
        // Max pooling keeps fine branches and outlines selectable at low zoom.
        for (int row = 0; row < rows; row++)
        {
            int y0 = row * bitmap.Height / rows, y1 = (row + 1) * bitmap.Height / rows;
            for (int col = 0; col < cols; col++)
            {
                int x0 = col * bitmap.Width / cols, x1 = (col + 1) * bitmap.Width / cols;
                byte peak = 0;
                for (int y = y0; y < y1 && peak < 255; y++)
                {
                    int start = y * bitmap.RowBytes + 3;
                    for (int x = x0; x < x1; x++)
                    {
                        peak = Math.Max(peak, pixels[start + x * 4]);
                        if (peak == 255) break;
                    }
                }
                alpha[row * cols + col] = peak;
            }
        }
        entry.Alpha = alpha;
        if (measure) entry.Foot = StampFoot.Measure(bitmap);
        return true;
    }

    public float Aspect(Map map, Item item)
    {
        lock (gate) return Lookup(map, item.Asset, out _).Ratio;
    }

    public (Pt min, Pt max) Bounds(Map map, Item item)
    {
        if (item.Points.Length == 0) return default;
        var p = item.Points[0];
        lock (gate)
        {
            var image = Lookup(map, item.Asset, out _);
            if (image.Missing)
            {
                // Sprites draws an upright dashed square for unavailable artwork.
                float half = item.Size / 2 + 1;
                return (new(p.X - half, p.Y - half), new(p.X + half, p.Y + half));
            }
            // Match the effect margin baked by Sprites.Get. Neither margin nor
            // rotation belongs in the aspect ratio used for custom anchors.
            int margin = item.Shadow || item.Outline ? 4 * Math.Max(1, Math.Min(image.Width, image.Height) / 85) : 0;
            float unit = item.Size / image.Width;
            float w = (image.Width + 2 * margin) * unit, h = (image.Height + 2 * margin) * unit;
            var (sin, cos) = MathF.SinCos(item.Angle * MathF.PI / 180);
            float dx = (Math.Abs(cos) * w + Math.Abs(sin) * h) / 2;
            float dy = (Math.Abs(cos) * h + Math.Abs(sin) * w) / 2;
            return (new(p.X - dx, p.Y - dy), new(p.X + dx, p.Y + dy));
        }
    }

    public bool Hit(Map map, Item item, Pt point)
    {
        if (item.Kind != Kind.Stamp || item.Points.Length == 0 || !(item.Size > 0) || MapRenderer.Alpha(item.Opacity) == 0) return false;
        var p = item.Points[0];
        float x = point.X - p.X, y = point.Y - p.Y;
        if (item.Angle != 0)
        {
            var (sin, cos) = MathF.SinCos(item.Angle * MathF.PI / 180);
            (x, y) = (x * cos + y * sin, y * cos - x * sin);
        }
        // Reject distant items before any dictionary, I/O or image decoding.
        // Only width is known until we inspect the header of a tall stamp.
        if (Math.Abs(x) > item.Size / 2) return false;
        lock (gate)
        {
            var image = Lookup(map, item.Asset, out var source);
            float height = item.Size * image.Ratio;
            if (Math.Abs(y) > height / 2) return false;
            // Select the missing-image marker so it can still be removed.
            if (image.Missing || image.Opaque && item.Grounding is not { Fade: > 0 }) return true;
            if (!image.Opaque && image.Alpha == null && !ReadAlpha(image, source, item.Grounding is { Fade: > 0 }))
            {
                image.Width = image.Height = 0;
                return true;
            }
            // Ignore decorative shadows and halos. Transparent pixels pass the
            // click to the stamp below even when an outline has been applied.
            float u = .5f + (item.FlipX ? -x : x) / item.Size;
            float v = .5f + (item.FlipY ? -y : y) / height;
            float alpha = 255;
            if (!image.Opaque)
            {
                int col = Math.Clamp((int)(u * image.Columns), 0, image.Columns - 1);
                int row = Math.Clamp((int)(v * image.Rows), 0, image.Rows - 1);
                alpha = image.Alpha![row * image.Columns + col];
            }
            if (item.Grounding is { Fade: > 0 } ground)
            {
                // Enabling grounding after a click can reuse the cached plane.
                image.Foot ??= image.Opaque ? StampFoot.Opaque(image.Width, image.Height) :
                    StampFoot.Measure(image.Alpha!, image.Columns, image.Rows, image.Columns);
                alpha *= 1 - ground.Fade * image.Foot.Weight(ground, u, v);
            }
            return alpha >= MinAlpha;
        }
    }
}
