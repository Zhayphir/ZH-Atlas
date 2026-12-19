using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using SkiaSharp;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Export;

public record Options(int Width, int Height, bool Grid = true, bool Labels = true, bool Player = false, bool Transparent = false,
    int Quality = 92, SKRect? Region = null, CompressionLevel Compression = CompressionLevel.Fastest);

public static partial class Exporter
{
    static void Draw(MapRenderer renderer, SKCanvas canvas, Map map, Options o, int offset)
    {
        SKRect rect = o.Region ?? SKRect.Create(map.Width, map.Height);
        canvas.Clear(o.Transparent ? SKColors.Transparent : SKColors.White);
        canvas.Translate(0, -offset);
        canvas.Scale(o.Width / rect.Width, o.Height / rect.Height);
        canvas.Translate(-rect.Left, -rect.Top);
        canvas.ClipRect(SKRect.Create(map.Width, map.Height));
        renderer.Draw(canvas, map, o.Grid, o.Labels, o.Player, o.Transparent);
    }
    public static byte[] Preview(Map map, int max = 440, Options? options = null)
    {
        var o = options ?? new(map.Width, map.Height);
        map = WorldAtlas.Project(map, o.Player);
        double scale = (double)max / Math.Max(o.Width, o.Height);
        o = o with { Width = Math.Max(1, (int)(o.Width * scale)), Height = Math.Max(1, (int)(o.Height * scale)) };
        using var renderer = new MapRenderer();
        // Match the component order and alpha contract of the streaming PNG raster.
        using var bitmap = new SKBitmap(o.Width, o.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        Draw(renderer, canvas, map, o, 0);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
    public static void Save(string path, Map map, Options o, IProgress<int>? progress = null, CancellationToken token = default)
    {
        if (o.Width is < 1 or > 65536 || o.Height is < 1 or > 65536) throw new ArgumentOutOfRangeException(nameof(o));
        token.ThrowIfCancellationRequested();
        map = WorldAtlas.Project(map, o.Player);
        var file = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var renderer = new MapRenderer();
            using (var output = File.Create(file))
            {
                var format = Path.GetExtension(path).ToLowerInvariant();
                if (format == ".png") Png(renderer, output, map, o, progress, token);
                else if (format is ".tiff" or ".tif") Tiff(renderer, output, map, o, progress, token);
                else if (format == ".svg") Svg(renderer, output, map, o, progress, token);
                else if (format == ".pdf")
                {
                    using var doc = SKDocument.CreatePdf(output);
                    using (var canvas = doc.BeginPage(o.Width * 72f / 300, o.Height * 72f / 300))
                    {
                        canvas.Scale(72f / 300);
                        if (o.Player)
                        {
                            // PDF clipping alone leaves the original vectors and text in
                            // the file. Submit only the final, cropped pixels to Skia.
                            int top = 0;
                            RenderBands(renderer, map, o, progress, token, (band, guard, count) =>
                            {
                                using var visible = new SKBitmap();
                                if (!band.ExtractSubset(visible, SKRectI.Create(0, guard, o.Width, count)))
                                    throw new InvalidDataException("Cannot isolate a PDF image strip.");
                                // The PDF backend may hold images until EndPage. Never
                                // hand it a pointer into the next strip's scratch bitmap.
                                using var image = SKImage.FromPixelCopy(visible.Info, visible.GetPixels(), visible.RowBytes)
                                    ?? throw new InvalidDataException("Cannot copy a PDF image strip.");
                                canvas.DrawImage(image, 0, top, new SKSamplingOptions(SKFilterMode.Nearest));
                                top += count;
                            });
                        }
                        else Draw(renderer, canvas, map, o, 0);
                        doc.EndPage();
                    }
                    doc.Close();
                }
                else
                {
                    var codec = format switch { ".jpg" or ".jpeg" => SKEncodedImageFormat.Jpeg, ".webp" => SKEncodedImageFormat.Webp, _ => throw new NotSupportedException(format) };
                    if ((long)o.Width * o.Height > 70_000_000 || Math.Max(o.Width, o.Height) > 16383) throw new InvalidDataException("Use PNG for large exports.");
                    using var bmp = new SKBitmap(o.Width, o.Height);
                    using var canvas = new SKCanvas(bmp);
                    Draw(renderer, canvas, map, o, 0);
                    token.ThrowIfCancellationRequested();
                    using var data = bmp.Encode(codec, o.Quality) ?? throw new InvalidDataException(format);
                    data.SaveTo(output);
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(file, path, true);
            progress?.Report(100);
        }
        finally { if (File.Exists(file)) File.Delete(file); }
    }

    // A single zlib stream spans all IDAT chunks. Keep only one guarded band in memory.
    static void Png(MapRenderer renderer, Stream output, Map map, Options o, IProgress<int>? progress, CancellationToken token)
    {
        output.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, o.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), o.Height);
        header[8] = 8; header[9] = 6;
        Chunk(output, "IHDR"u8, header);
        using (var deflate = new ZLibStream(new Blocks(output), o.Compression))
        {
            var line = new byte[o.Width * 4 + 1];
            RenderBands(renderer, map, o, progress, token, (band, guard, count) =>
            {
                for (int y = 0; y < count; y++)
                {
                    token.ThrowIfCancellationRequested();
                    CopyRgba(band, y + guard, line, 1, o.Transparent);
                    line[0] = 1;
                    for (int i = line.Length - 1; i > 4; i--) line[i] = unchecked((byte)(line[i] - line[i - 4]));
                    deflate.Write(line);
                }
            });
        }
        Chunk(output, "IEND"u8, []);
    }

    static int BandRows(Options o) => Math.Min(o.Height, Math.Clamp(32 * 1024 * 1024 / (4 * o.Width), 64, 1024));

    static void RenderBands(MapRenderer renderer, Map map, Options o, IProgress<int>? progress,
        CancellationToken token, Action<SKBitmap, int, int> write)
    {
        // Keep a halo for stroke antialiasing and soft edges (3 × 48 px at 1:1),
        // with an additional 16 MiB maximum across the two discarded margins.
        int guard = Math.Min(160, 16 * 1024 * 1024 / (8 * o.Width));
        int rows = BandRows(o);
        using var band = new SKBitmap(o.Width, rows + 2 * guard, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (int start = 0; start < o.Height; start += rows)
        {
            token.ThrowIfCancellationRequested();
            using (var canvas = new SKCanvas(band)) Draw(renderer, canvas, map, o, start - guard);
            int count = Math.Min(o.Height - start, rows);
            write(band, guard, count);
            progress?.Report((start + count) * 99 / o.Height);
        }
    }

    static void CopyRgba(SKBitmap band, int row, byte[] line, int offset, bool transparent)
    {
        Marshal.Copy(band.GetPixels() + row * band.RowBytes, line, offset, line.Length - offset);
        if (!transparent) return;
        for (int i = offset + 3; i < line.Length; i += 4)
        {
            int a = line[i];
            if (a is 0 or 255) continue;
            for (int j = i - 3; j < i; j++) line[j] = (byte)Math.Min(255, (line[j] * 255 + a / 2) / a);
        }
    }
    static readonly uint[] Crc = Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i;
        for (int j = 0; j < 8; j++) c = (c >> 1) ^ ((c & 1) == 1 ? 0xedb88320u : 0);
        return c;
    }).ToArray();
    static void Chunk(Stream stream, ReadOnlySpan<byte> name, ReadOnlySpan<byte> bytes)
    {
        Span<byte> n = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(n, bytes.Length);
        stream.Write(n); stream.Write(name); stream.Write(bytes);
        uint c = uint.MaxValue;
        foreach (byte b in name) c = Crc[(byte)(c ^ b)] ^ (c >> 8);
        foreach (byte b in bytes) c = Crc[(byte)(c ^ b)] ^ (c >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(n, ~c);
        stream.Write(n);
    }
    sealed class Blocks(Stream output) : Stream
    {
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> data) => Chunk(output, "IDAT"u8, data);
        public override void Flush() => output.Flush();
        public override bool CanWrite => true;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long n, SeekOrigin origin) => throw new NotSupportedException();
        public override int Read(byte[] b, int o, int n) => throw new NotSupportedException();
        public override void SetLength(long n) => throw new NotSupportedException();
    }
}
