using System.IO.Compression;
using System.Text;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Export;

public static partial class Exporter
{
    private static void Tiff(MapRenderer renderer, Stream output, Map map, Options o,
        IProgress<int>? progress, CancellationToken token)
    {
        // Classic TIFF has 32-bit offsets. Leave enough room for the directory,
        // deflate block headers and padding, even on incompressible input.
        if (4L * o.Width * o.Height > uint.MaxValue - 8L * 1024 * 1024)
            throw new InvalidDataException("Classic TIFF exceeds 4 GiB. Use PNG or export tiles.");

        int rows = BandRows(o);
        int strips = (o.Height + rows - 1) / rows;
        var offsets = new uint[strips];
        var lengths = new uint[strips];
        const ushort fields = 15;
        const uint bits = 8 + 2 + fields * 12 + 4;
        const uint resolution = bits + 8;
        const uint tables = resolution + 8;
        output.Position = tables + (strips > 1 ? strips * 8 : 0);

        int index = 0;
        byte[] line = new byte[o.Width * 4];
        bool compress = o.Compression != CompressionLevel.NoCompression;
        RenderBands(renderer, map, o, progress, token, (band, guard, count) =>
        {
            if ((output.Position & 1) != 0) output.WriteByte(0);
            offsets[index] = checked((uint)output.Position);
            using (var zip = compress ? new ZLibStream(output, o.Compression, leaveOpen: true) : null)
            {
                Stream target = zip ?? output;
                for (int y = 0; y < count; ++y)
                {
                    token.ThrowIfCancellationRequested();
                    CopyRgba(band, y + guard, line, 0, o.Transparent);
                    target.Write(line);
                }
            }
            lengths[index] = checked((uint)output.Position) - offsets[index];
            index++;
        });

        // Write the directory in tag order. A single LONG fits inside its IFD entry.
        output.Position = 0;
        using var writer = new BinaryWriter(output, Encoding.UTF8, true);
        void Field(ushort tag, ushort type, uint count, uint value)
        {
            writer.Write(tag);
            writer.Write(type);
            writer.Write(count);
            writer.Write(value);
        }
        const ushort Short = 3, Long = 4, Rational = 5;
        writer.Write("II"u8);
        writer.Write((ushort)42);
        writer.Write(8u);
        writer.Write(fields);
        Field(256, Long, 1, (uint)o.Width);
        Field(257, Long, 1, (uint)o.Height);
        Field(258, Short, 4, bits);
        Field(259, Short, 1, compress ? 8u : 1u);
        Field(262, Short, 1, 2); // RGB
        Field(273, Long, (uint)strips, strips == 1 ? offsets[0] : tables);
        Field(274, Short, 1, 1); // top left
        Field(277, Short, 1, 4);
        Field(278, Long, 1, (uint)rows);
        Field(279, Long, (uint)strips, strips == 1 ? lengths[0] : tables + (uint)strips * 4);
        Field(282, Rational, 1, resolution);
        Field(283, Rational, 1, resolution);
        Field(284, Short, 1, 1); // interleaved
        Field(296, Short, 1, 2); // inches
        Field(338, Short, 1, 2); // unassociated alpha
        writer.Write(0u);
        for (int i = 0; i < 4; i++) writer.Write((ushort)8);
        writer.Write(300u);
        writer.Write(1u);
        if (strips > 1)
        {
            foreach (uint offset in offsets) writer.Write(offset);
            foreach (uint length in lengths) writer.Write(length);
        }
        writer.Flush();
        output.Position = output.Length;
    }
}
