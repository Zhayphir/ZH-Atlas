using System.Globalization;
using System.Text;
using System.Xml;
using SkiaSharp;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Export;

public static partial class Exporter
{
    // A player export is a single rendered image. Editing the XML cannot reveal
    // a hidden layer, an erased object, the uncut viewport or private metadata.
    private static void Svg(MapRenderer renderer, Stream output, Map map, Options o,
        IProgress<int>? progress, CancellationToken token)
    {
        using var xml = XmlWriter.Create(output, new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            CloseOutput = false,
            Indent = false
        });
        var svg = new SvgWriter(xml, token);
        var view = o.Region ?? SKRect.Create(map.Width, map.Height);
        if (view.Width <= 0 || view.Height <= 0) throw new ArgumentException("Empty SVG region.");
        svg.Begin("svg");
        svg.Attr("width", o.Width);
        svg.Attr("height", o.Height);
        svg.Attr("viewBox", FormattableString.Invariant($"{view.Left} {view.Top} {view.Width} {view.Height}"));
        svg.Attr("preserveAspectRatio", "none");

        void Raster(Map content, Options options, IProgress<int>? report)
        {
            svg.Begin("image");
            svg.Attr("x", view.Left);
            svg.Attr("y", view.Top);
            svg.Attr("width", view.Width);
            svg.Attr("height", view.Height);
            svg.Attr("preserveAspectRatio", "none");
            xml.WriteStartAttribute("xlink", "href", "http://www.w3.org/1999/xlink");
            xml.WriteString("data:image/png;base64,");
            using var data = new Base64Image(xml);
            Png(renderer, data, content, options, report, token);
            xml.WriteEndAttribute();
            svg.End();
        }

        if (o.Player || view != SKRect.Create(map.Width, map.Height))
        {
            // Flatten all player views, including fog of war. An SVG clip alone
            // would leave private text and off-canvas objects in the XML.
            Raster(map, o, progress);
        }
        else
        {
            var runs = SvgRuns(map, o.Labels);
            bool filter = svg.StartEffects(map);
            for (int index = 0; index < runs.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                var run = runs[index];
                if (run.Vector)
                {
                    foreach (var layer in run.Layers) svg.VectorLayer(layer);
                }
                else
                {
                    var content = map with
                    {
                        Layers = run.Layers,
                        Saturation = 1,
                        Brightness = 1,
                        Sepia = 0,
                        Vignette = 0
                    };
                    Raster(content, o with { Grid = false, Transparent = index > 0 || o.Transparent },
                        new SectionProgress(progress, index, runs.Count));
                }
                progress?.Report((index + 1) * 99 / runs.Count);
            }
            token.ThrowIfCancellationRequested();
            if (!o.Transparent && map.Vignette > 0) svg.Vignette(map);
            if (filter) svg.End();
            if (o.Grid && map.Grid != GridKind.None) svg.Grid(map);
        }
        svg.End();
        xml.WriteEndDocument();
    }

    private sealed record SectionProgress(IProgress<int>? Target, int Index, int Count) : IProgress<int>
    {
        public void Report(int value) => Target?.Report((Index * 99 + value) / Count);
    }

    private sealed record SvgRun(bool Vector, List<Layer> Layers);

    // Isolate a composited base up to the last operation requiring the actual
    // backdrop. Land and water participate in one global mask, in document order.
    private static List<SvgRun> SvgRuns(Map map, bool labels)
    {
        var layers = map.Layers.Where(l => l.Visible && l.Opacity > 0).ToList();
        int barrier = layers.FindLastIndex(l => l.Blend != Blend.Normal || l.Clip != Clip.None || l.MaskInverted ||
            l.Saturation != 1 || l.Brightness != 1 || l.Sepia != 0 ||
            l.Items.Any(i => i.Kind is Kind.Light or Kind.MaskHide or Kind.MaskReveal or Kind.Biome ||
                             i.Grounding is { Tint: > 0 } ||
                             (i.Kind is Kind.Paint or Kind.Erase or Kind.Region or Kind.Road or Kind.River or Kind.Border && i.Clip != Clip.None)));
        if (layers.Any(l => l.Items.Any(i => i.HasBridges)) && layers.Any(l => l.Items.Any(i => i.Kind == Kind.River)))
            barrier = Math.Max(barrier, layers.FindLastIndex(l => l.Items.Any(i => i.Kind == Kind.River || i.HasBridges)));
        var runs = new List<SvgRun> { new(false, []) };
        for (int i = 0; i < layers.Count; ++i)
        {
            var layer = layers[i];
            if (i <= barrier)
            {
                runs[0].Layers.Add(layer);
                continue;
            }
            var land = layer.Items.Where(it => it.Kind is Kind.Land or Kind.Water).ToList();
            // Ground material participates in the global backdrop even when its
            // owner has no Land/Water objects. Never replay it in a later run.
            if (land.Count > 0 || layer.Ground.Count > 0) runs[0].Layers.Add(layer with { Items = land });
            var visible = layer.Items.Where(it => it.Kind is not (Kind.Land or Kind.Water) &&
                it.Opacity > 0 && it.Points.Length != 0 && (labels || it.Kind != Kind.Text));
            if (layer.SortY) visible = visible.OrderBy(it => it.Points[0].Y);
            var objects = visible.ToList();
            if (objects.Count == 0) continue;
            static bool PathOrLabel(Item it) =>
                it.Style == PathStyle.Classic && it.FillOpacity == null &&
                it.Kind is Kind.Text or Kind.Line or Kind.Road or Kind.River or Kind.Border or Kind.Region;

            // Keep erasing local to its original layer. Splitting a translucent
            // mixed layer would change the color where its children overlap.
            bool flat = objects.Any(it => it.Kind == Kind.Erase) ||
                        layer.Opacity < 1 && objects.Any(it => !PathOrLabel(it));
            for (int start = 0; start < objects.Count;)
            {
                bool vector = !flat && PathOrLabel(objects[start]);
                int end = start + 1;
                while (end < objects.Count && (flat || PathOrLabel(objects[end]) == vector)) end++;
                if (runs[^1].Vector != vector) runs.Add(new(vector, []));
                runs[^1].Layers.Add(layer with { Ground = [], Items = objects.GetRange(start, end - start), SortY = false });
                start = end;
            }
        }
        return runs;
    }

    private sealed class Base64Image(XmlWriter writer) : Stream
    {
        public override void Write(byte[] buffer, int offset, int count) => writer.WriteBase64(buffer, offset, count);
        public override void Flush() => writer.Flush();
        public override bool CanWrite => true;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    private sealed class SvgWriter(XmlWriter xml, CancellationToken token)
    {
        public void Begin(string tag) => xml.WriteStartElement(tag, "http://www.w3.org/2000/svg");
        public void End() => xml.WriteEndElement();
        public void Attr(string name, string value) => xml.WriteAttributeString(name, value);
        public void Attr(string name, float value) => Attr(name, value.ToString("R", CultureInfo.InvariantCulture));
        private static string Hex(SKColor c) => $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}";

        public void VectorLayer(Layer layer)
        {
            Begin("g");
            Attr("opacity", layer.Opacity);
            foreach (var item in layer.Items)
            {
                token.ThrowIfCancellationRequested();
                if (item.Kind == Kind.Text) Label(item);
                else Line(item);
            }
            End();
        }

        private void Line(Item item)
        {
            bool area = item.Kind == Kind.Region;
            var profile = Geometry.Profile(item);
            using var shape = profile == null ? Geometry.Curve(item.Points, area, item.Smooth, item.HandlesIn, item.HandlesOut) : null;
            string? d = shape?.ToSvgPathData();
            string color = Hex(MapRenderer.Ink(item.Color));
            float width = Math.Max(item.Size, .5f);
            void Stroke(string ink, float size, float opacity, bool shadow = false)
            {
                Begin("path");
                if (profile != null)
                {
                    using var outline = profile.Outline(size);
                    Attr("d", outline.ToSvgPathData());
                    Attr("fill", ink);
                    Attr("fill-opacity", opacity);
                    Attr("fill-rule", "nonzero");
                }
                else
                {
                    Attr("d", d!);
                    Attr("fill", "none");
                    Attr("stroke", ink);
                    Attr("stroke-width", size);
                    Attr("stroke-opacity", opacity);
                    Attr("stroke-linecap", "round");
                    Attr("stroke-linejoin", "round");
                    if (item.Dashed) Attr("stroke-dasharray", FormattableString.Invariant($"{width * 2.3f} {width * 1.95f}"));
                }
                if (shadow) Attr("transform", FormattableString.Invariant($"translate({width * .21f} {width * .31f})"));
                End();
            }
            if (area)
            {
                Begin("path");
                Attr("d", d!);
                Attr("fill", color);
                Attr("fill-opacity", item.Opacity);
                End();
                if (!item.Outline) return;
            }
            if (!area && item.Shadow) Stroke("#1F1912", width * 1.48f, item.Opacity * .26f, true);
            if (!area && item.Outline)
                Stroke(item.Kind == Kind.River ? "#194B53" : "#3A2418", width * 1.42f, item.Opacity * .82f);
            Stroke(color, width, item.Opacity);
            if (item.Kind is Kind.River or Kind.Road && width > 1.7f)
                Stroke("#FFF8DC", width * .23f, item.Opacity * .42f);
        }

        private int nextGlow;

        private void Label(Item item)
        {
            if (item.Size <= 0 || item.Text.Length == 0) return;
            var ink = MapRenderer.Ink(item.Color);
            string counter = ink.Red * 2 + ink.Green * 3 + ink.Blue > 850 ? "#261F1B" : "#FFEEBC";
            string family = item.Font.Length > 0 && item.Font.All(c => char.IsLetterOrDigit(c) || c is '-' or ' ' or '_')
                ? item.Font : "Georgia";
            using var face = LabelTypesetter.Typeface(item with { Font = family });
            using var font = LabelTypesetter.Font(face, item.Size);
            Begin("g");
            Attr("font-family", family);
            Attr("font-size", item.Size);
            Attr("text-anchor", "middle");
            Attr("font-kerning", "none");
            xml.WriteAttributeString("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve");
            if (item.Bold) Attr("font-weight", "bold");
            if (item.Italic) Attr("font-style", "italic");
            string? glow = null;
            if (item.Glow > 0)
            {
                glow = "glow" + (nextGlow++).ToString(CultureInfo.InvariantCulture);
                Begin("defs");
                Begin("filter");
                Attr("id", glow);
                Attr("x", "-150%");
                Attr("y", "-150%");
                Attr("width", "400%");
                Attr("height", "400%");
                Begin("feGaussianBlur");
                Attr("stdDeviation", LabelTypesetter.Blur(item));
                End();
                End();
                End();
            }
            foreach (var run in LabelTypesetter.Layout(item, font))
            {
                token.ThrowIfCancellationRequested();
                if (run.Text.Length == 0) continue;
                void Text()
                {
                    Begin("text");
                    if (run.Width > 0)
                    {
                        Attr("textLength", run.Width);
                        Attr("lengthAdjust", "spacingAndGlyphs");
                    }
                }
                Begin("g");
                float sx = item.FlipX ? -run.Scale : run.Scale, sy = item.FlipY ? -run.Scale : run.Scale;
                Attr("transform", FormattableString.Invariant(
                    $"translate({run.Anchor.X} {run.Anchor.Y}) rotate({run.Angle}) scale({sx} {sy})"));
                if (item.Shadow)
                {
                    Text();
                    Attr("x", item.Size * .069f);
                    Attr("y", run.Baseline + item.Size * .1104f);
                    Attr("fill", "#211812");
                    Attr("opacity", item.Opacity * .52f);
                    xml.WriteString(run.Text);
                    End();
                }
                if (glow != null)
                {
                    Text();
                    Attr("y", run.Baseline);
                    Attr("filter", $"url(#{glow})");
                    Attr("fill", counter);
                    Attr("stroke", counter);
                    Attr("stroke-width", item.Size * item.Glow * .22f);
                    Attr("opacity", item.Glow * item.Opacity);
                    xml.WriteString(run.Text);
                    End();
                }
                Text();
                Attr("y", run.Baseline);
                Attr("fill", Hex(ink));
                Attr("fill-opacity", item.Opacity);
                if (item.Outline)
                {
                    Attr("paint-order", "stroke fill");
                    Attr("stroke", counter);
                    Attr("stroke-width", item.Size * .084f);
                    Attr("stroke-opacity", item.Opacity * .92f);
                    Attr("stroke-linejoin", "round");
                }
                xml.WriteString(run.Text);
                End();
                End();
            }
            End();
        }

        public bool StartEffects(Map map)
        {
            if (map.Saturation == 1 && map.Brightness == 1 && map.Sepia == 0) return false;
            Begin("defs");
            Begin("filter");
            Attr("id", "tone");
            Attr("color-interpolation-filters", "sRGB");
            Begin("feColorMatrix");
            Attr("type", "matrix");
            float[] values = new float[20], y = [.2126f, .7152f, .0722f];
            float[] sepia = [.393f, .769f, .189f, .349f, .686f, .168f, .272f, .534f, .131f];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    float tone = (1 - map.Saturation) * y[c] + (r == c ? map.Saturation : 0);
                    values[r * 5 + c] = map.Brightness * ((1 - map.Sepia) * tone + map.Sepia * sepia[r * 3 + c]);
                }
            values[18] = 1;
            Attr("values", string.Join(" ", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture))));
            End();
            End();
            End();
            Begin("g");
            Attr("filter", "url(#tone)");
            return true;
        }

        public void Vignette(Map map)
        {
            Begin("defs");
            Begin("radialGradient");
            Attr("id", "edge");
            Attr("r", ".715");
            foreach (float stop in new[] { .45f, 1f })
            {
                Begin("stop");
                Attr("offset", stop);
                Attr("stop-color", "#1E1112");
                Attr("stop-opacity", stop == 1 ? map.Vignette : 0);
                End();
            }
            End();
            End();
            Begin("rect");
            Attr("width", map.Width);
            Attr("height", map.Height);
            Attr("fill", "url(#edge)");
            End();
        }

        public void Grid(Map map)
        {
            // Only path commands from the renderer are copied. No source XML,
            // user-supplied markup, style sheet or external URL is accepted.
            using var data = new MemoryStream();
            using (var canvas = SKSvgCanvas.Create(SKRect.Create(map.Width, map.Height), data))
                Geometry.Grid(canvas, map);
            data.Position = 0;
            using var reader = XmlReader.Create(data, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            while (reader.Read())
            {
                token.ThrowIfCancellationRequested();
                if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "path" ||
                    reader.GetAttribute("d") is not { } d) continue;
                Begin("path");
                Attr("d", d);
                Attr("fill", "none");
                Attr("stroke", Hex(MapRenderer.Ink(map.GridColor)));
                Attr("stroke-opacity", map.GridOpacity);
                Attr("stroke-width", Math.Clamp(map.Cell / 70, .5f, 2));
                End();
            }
        }
    }
}
