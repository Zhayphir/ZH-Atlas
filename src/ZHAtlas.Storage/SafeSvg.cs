using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using SkiaSharp;

namespace ZHAtlas.Storage;

/// <summary>Strict, offline SVG geometry importer. The only persisted output is a raster PNG.</summary>
public static class SafeSvg
{
    public const int MaxBytes = 1024 * 1024;
    const string SvgNamespace = "http://www.w3.org/2000/svg";
    const int MaxDepth = 24;
    const int MaxNodes = 2048;
    const int MaxSide = 4096;
    const int MaxPixels = 8_388_608;
    const float MaxCoordinate = 65_536;
    static readonly Regex Tokens = new(
        @"[MmZzLlHhVvCcSsQqTtAa]|[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    static InvalidDataException Invalid(string problem = "unsupported or invalid geometry") =>
        new($"SVG — {problem}");

    public static byte[] Rasterize(byte[] svg)
    {
        if (svg.Length is 0 or > MaxBytes) throw Invalid("file size");
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxBytes,
            MaxCharactersFromEntities = 1024,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            CheckCharacters = true
        };
        try
        {
            using var stream = new MemoryStream(svg, false);
            // Bound tree depth and attribute count before constructing the DOM.
            int nodes = 0;
            using (var guard = XmlReader.Create(stream, settings))
                while (guard.Read())
                {
                    if (guard.Depth > MaxDepth || guard.AttributeCount > 24 ||
                        guard.NodeType == XmlNodeType.Element && ++nodes > MaxNodes)
                        throw Invalid("document complexity");
                    if (guard.NodeType is not (XmlNodeType.Element or XmlNodeType.EndElement or XmlNodeType.XmlDeclaration))
                        throw Invalid("only geometric elements are supported");
                }
            stream.Position = 0;
            using var reader = XmlReader.Create(stream, settings);
            var root = XDocument.Load(reader, LoadOptions.None).Root ?? throw Invalid();
            if (root.Name.LocalName != "svg" || root.Name.NamespaceName is not ("" or SvgNamespace)) throw Invalid();
            return Render(root);
        }
        catch (XmlException e) { throw new InvalidDataException("SVG — invalid or forbidden XML", e); }
        catch (RegexMatchTimeoutException e) { throw new InvalidDataException("SVG — path complexity", e); }
    }

    static byte[] Render(XElement root)
    {
        float[]? box = root.Attribute("viewBox") is { } v ? Numbers(v.Value, 4) : null;
        if (box != null && (box.Length != 4 || box[2] <= 0 || box[3] <= 0)) throw Invalid("viewBox");
        float w = Dimension(root, "width", box?[2] ?? 0);
        float h = Dimension(root, "height", box?[3] ?? 0);
        int width = (int)MathF.Ceiling(w), height = (int)MathF.Ceiling(h);
        if (width is < 1 or > MaxSide || height is < 1 or > MaxSide || width * height > MaxPixels)
            throw Invalid("canvas dimensions");
        box ??= [0, 0, w, h];
        float scale = Math.Min(w / box[2], h / box[3]);
        if (!float.IsFinite(scale) || scale is < .0001f or > 4096f) throw Invalid("viewBox scale");

        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate((w - box[2] * scale) * .5f, (h - box[3] * scale) * .5f);
        canvas.Scale(scale);
        canvas.Translate(-box[0], -box[1]);
        int pointsLeft = 24_000;
        double coverageLeft = 160_000_000;
        bool drew = false;

        void Draw(XElement element, Style parent)
        {
            string tag = element.Name.LocalName;
            if (element.Name.Namespace != root.Name.Namespace || tag == "svg" && element != root)
                throw Invalid("element namespace or nested svg");
            ValidateAttributes(element, tag);
            Style style = parent.Apply(element);
            if (tag is "svg" or "g")
            {
                foreach (var child in element.Elements()) Draw(child, style);
                return;
            }
            if (element.HasElements) throw Invalid("nested geometry");
            using var path = Shape(element, tag);
            if ((pointsLeft -= path.PointCount) < 0 || path.PointCount < 2 ||
                path.Points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y))) throw Invalid("path complexity");
            SKRect bounds = path.Bounds;
            if (!(bounds.Left >= -MaxCoordinate && bounds.Top >= -MaxCoordinate &&
                  bounds.Right <= MaxCoordinate && bounds.Bottom <= MaxCoordinate))
                throw Invalid("path bounds");
            if (Math.Max(bounds.Width, bounds.Height) * scale > 131072 ||
                style.Stroke != null && style.Width * scale > 8192)
                throw Invalid("scaled geometry");
            if ((coverageLeft -= Math.Min(width, (bounds.Width + style.Width) * scale + 2) *
                                 Math.Min(height, (bounds.Height + style.Width) * scale + 2)) < 0)
                throw Invalid("drawing budget");
            using var paint = new SKPaint
            {
                IsAntialias = true,
                StrokeWidth = style.Width,
                StrokeCap = style.Cap,
                StrokeJoin = style.Join
            };
            float opacity = Unit(element, "opacity", 1);
            if (tag != "line" && style.Fill is { } fill && style.FillAlpha * opacity > 0)
            {
                path.FillType = style.FillRule;
                paint.Color = fill.WithAlpha((byte)Math.Round(255 * opacity * style.FillAlpha));
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawPath(path, paint);
                drew = true;
            }
            if (style.Stroke is { } stroke && style.Width > 0 && style.StrokeAlpha * opacity > 0)
            {
                paint.Color = stroke.WithAlpha((byte)Math.Round(255 * opacity * style.StrokeAlpha));
                paint.Style = SKPaintStyle.Stroke;
                canvas.DrawPath(path, paint);
                drew = true;
            }
        }
        Draw(root, new Style(SKColors.Black, null, 1, 1, 1, SKPathFillType.Winding, SKStrokeCap.Butt, SKStrokeJoin.Miter));
        if (!drew) throw Invalid("no painted geometry");
        canvas.Flush();
        if (!bitmap.GetPixelSpan().ContainsAnyExcept((byte)0)) throw Invalid("empty drawing");
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100) ?? throw Invalid("PNG encode");
        return encoded.ToArray();
    }

    static void ValidateAttributes(XElement node, string tag)
    {
        foreach (var attribute in node.Attributes())
        {
            if (attribute.IsNamespaceDeclaration && node.Parent == null &&
                attribute.Value is SvgNamespace or "http://www.w3.org/1999/xlink") continue;
            if (attribute.Name.Namespace != XNamespace.None) throw Invalid("attribute namespace");
            string key = attribute.Name.LocalName;
            if (key == "id" && attribute.Value.Length <= 256) continue;
            if (key is "fill" or "stroke" or "fill-opacity" or "stroke-opacity" or "stroke-width"
                or "stroke-linecap" or "stroke-linejoin" or "fill-rule") continue;
            if (key == "opacity" && tag is not ("svg" or "g")) continue;
            bool allowed = tag switch
            {
                "svg" => key is "width" or "height" or "viewBox" or "version" ||
                    key == "preserveAspectRatio" && attribute.Value.Trim() == "xMidYMid meet",
                "rect" => key is "x" or "y" or "width" or "height" or "rx" or "ry",
                "circle" => key is "cx" or "cy" or "r",
                "ellipse" => key is "cx" or "cy" or "rx" or "ry",
                "line" => key is "x1" or "y1" or "x2" or "y2",
                "polygon" or "polyline" => key == "points",
                "path" => key == "d",
                _ => false
            };
            if (!allowed) throw Invalid("unsupported attribute");
        }
    }

    static SKPath Shape(XElement element, string tag)
    {
        float Get(string key, float fallback = 0) => Dimension(element, key, fallback);
        string Required(string key) => element.Attribute(key)?.Value ?? throw Invalid();
        using var path = new SKPathBuilder();
        switch (tag)
        {
            case "rect":
                float w = Get("width"), h = Get("height");
                float rx = Get("rx", Get("ry")), ry = Get("ry", rx);
                if (w <= 0 || h <= 0 || rx < 0 || ry < 0) throw Invalid();
                var rect = SKRect.Create(Get("x"), Get("y"), w, h);
                if (rx > 0 && ry > 0) path.AddRoundRect(rect, Math.Min(rx, w / 2), Math.Min(ry, h / 2));
                else path.AddRect(rect);
                break;
            case "circle":
            case "ellipse":
                float a = Get(tag == "circle" ? "r" : "rx"), b = tag == "circle" ? a : Get("ry");
                if (a <= 0 || b <= 0) throw Invalid();
                path.AddOval(SKRect.Create(Get("cx") - a, Get("cy") - b, a * 2, b * 2));
                break;
            case "line":
                path.MoveTo(Get("x1"), Get("y1"));
                path.LineTo(Get("x2"), Get("y2"));
                break;
            case "polygon":
            case "polyline":
                float[] coords = Numbers(Required("points"), 8192);
                if (coords.Length < (tag == "polygon" ? 6 : 4) || coords.Length % 2 != 0) throw Invalid();
                path.MoveTo(coords[0], coords[1]);
                for (int i = 2; i < coords.Length; i += 2) path.LineTo(coords[i], coords[i + 1]);
                if (tag == "polygon") path.Close();
                break;
            case "path":
                string d = Required("d").Trim();
                if (d.Length is 0 or > 65536 || d[0] is not ('M' or 'm')) throw Invalid("path");
                Numbers(d, 8192, true);
                return SKPath.ParseSvgPathData(d) ?? throw Invalid("path");
            default: throw Invalid("unsupported element");
        }
        return path.Detach();
    }

    static float[] Numbers(string input, int limit, bool path = false)
    {
        List<float> result = [];
        int offset = 0;
        foreach (var match in Tokens.EnumerateMatches(input))
        {
            if (--limit < 0 || input.AsSpan(offset, match.Index - offset).ContainsAnyExcept(" ,\n\r\t"))
                throw Invalid("numeric sequence");
            if (!path || !char.IsAsciiLetter(input[match.Index]))
                result.Add(Number(input.AsSpan(match.Index, match.Length)));
            offset = match.Index + match.Length;
        }
        if (!input.AsSpan(offset).Trim().IsEmpty) throw Invalid("numeric sequence");
        return result.ToArray();
    }

    static float Number(ReadOnlySpan<char> value)
    {
        if (value.Length > 40 || !float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float n)
            || !float.IsFinite(n) || Math.Abs(n) > MaxCoordinate) throw Invalid("number");
        return n;
    }

    static float Dimension(XElement node, string key, float fallback)
    {
        if (node.Attribute(key) is not { } a) return fallback;
        string s = a.Value.Trim();
        return Number(s.EndsWith("px", StringComparison.Ordinal) ? s.AsSpan(0, s.Length - 2) : s);
    }

    static float Unit(XElement node, string key, float fallback)
    {
        if (node.Attribute(key) is not { } a) return fallback;
        float n = Number(a.Value);
        return n is >= 0 and <= 1 ? n : throw Invalid("opacity");
    }

    static SKColor? Color(XElement node, string key, SKColor? fallback)
    {
        if (node.Attribute(key) is not { } a) return fallback;
        string s = a.Value.Trim().ToLowerInvariant();
        if (s.Length is 4 or 7 && s[0] == '#' && s.Skip(1).All(char.IsAsciiHexDigit))
        {
            if (s.Length == 4) s = $"#{s[1]}{s[1]}{s[2]}{s[2]}{s[3]}{s[3]}";
            return SKColor.Parse(s);
        }
        return s switch
        {
            "none" or "transparent" => null,
            "white" => SKColors.White,
            "black" => SKColors.Black,
            "red" => SKColors.Red,
            "blue" => SKColors.Blue,
            "green" => SKColors.Green,
            "yellow" => SKColors.Yellow,
            "gray" or "grey" => SKColors.Gray,
            _ => throw Invalid("color")
        };
    }

    readonly record struct Style(SKColor? Fill, SKColor? Stroke, float Width, float FillAlpha, float StrokeAlpha,
        SKPathFillType FillRule, SKStrokeCap Cap, SKStrokeJoin Join)
    {
        public Style Apply(XElement node)
        {
            float width = Dimension(node, "stroke-width", Width);
            if (width is < 0 or > 1024) throw Invalid("stroke width");
            return new(Color(node, "fill", Fill), Color(node, "stroke", Stroke), width,
                Unit(node, "fill-opacity", FillAlpha), Unit(node, "stroke-opacity", StrokeAlpha),
                node.Attribute("fill-rule")?.Value switch
                {
                    null => FillRule,
                    "evenodd" => SKPathFillType.EvenOdd,
                    "nonzero" => SKPathFillType.Winding,
                    _ => throw Invalid("fill rule")
                },
                node.Attribute("stroke-linecap")?.Value switch
                {
                    null => Cap,
                    "round" => SKStrokeCap.Round,
                    "square" => SKStrokeCap.Square,
                    "butt" => SKStrokeCap.Butt,
                    _ => throw Invalid("line cap")
                },
                node.Attribute("stroke-linejoin")?.Value switch
                {
                    null => Join,
                    "miter" => SKStrokeJoin.Miter,
                    "round" => SKStrokeJoin.Round,
                    "bevel" => SKStrokeJoin.Bevel,
                    _ => throw Invalid("line join")
                });
        }
    }
}
