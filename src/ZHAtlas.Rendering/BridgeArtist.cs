using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>Map-space engraving of abutments, deck, parapets, beams and water wakes.</summary>
internal sealed partial class BridgeArtist(SKCanvas canvas, BridgeDeck deck, Item road) : IDisposable
{
    private static readonly SKColor Ink = new(46, 31, 26);
    private static readonly SKColor Joint = new(63, 48, 36);
    private static readonly SKColor Oak = new(146, 84, 40);
    private static readonly SKColor Straw = new(252, 211, 141);
    private static readonly SKColor Stone = new(157, 145, 124);
    private static readonly SKColor Chalk = new(251, 235, 200);
    private static readonly SKColor Iron = new(55, 57, 59);
    private static readonly SKColor Steel = new(172, 181, 182);
    private static readonly SKColor Rust = new(127, 64, 36);
    private static readonly SKColor Foam = new(211, 249, 236, 194);

    private float End => deck.Length;
    private float W => deck.Width;
    private readonly SKPaint _paint = new() { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round };
    private readonly SKPathBuilder _path = new();
    private uint _seed = 894327;
    private float Random()
    {
        _seed = unchecked(_seed * 1664525 + 1013904223);
        return (_seed >> 8) * (1f / 16777216);
    }

    private static SKColor Mix(SKColor a, SKColor b, float t) => new(
        (byte)float.Lerp(a.Red, b.Red, t), (byte)float.Lerp(a.Green, b.Green, t),
        (byte)float.Lerp(a.Blue, b.Blue, t));

    // The engraved rail deck and the overview use solid pigments instead of
    // the ribbon shader. Shift those pigments relative to the original ink so
    // default maps keep their exact colours, including the steel highlights.
    private SKColor DeckTint(SKColor material)
    {
        var ink = MapRenderer.Ink(road.Color);
        var original = MapRenderer.Ink(PathStyles.DefaultInk(road.Style, Kind.Road));
        if (ink == original) return material;
        static byte Shift(byte channel, byte value, byte reference) =>
            (byte)Math.Clamp(MathF.Round(channel + .4f * (value - reference)), 0, 255);
        return new(Shift(material.Red, ink.Red, original.Red), Shift(material.Green, ink.Green, original.Green),
            Shift(material.Blue, ink.Blue, original.Blue), material.Alpha);
    }

    private void Fill(SKColor color)
    {
        using var shape = _path.Detach();
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = color;
        canvas.DrawPath(shape, _paint);
    }

    private void Band(float a, float b, float left, float right, SKColor color)
    {
        _path.MoveTo(deck.At(a, left));
        deck.Edge(_path, a, b, left);
        _path.LineTo(deck.At(b, right));
        deck.Edge(_path, b, a, right);
        _path.Close();
        Fill(color);
    }

    private void Stripe(float a, float b, float y, float width, SKColor color) =>
        Band(a, b, y - width / 2, y + width / 2, color);

    private void Line(float a, float y0, float b, float y1, float width, SKColor color)
    {
        _paint.Style = SKPaintStyle.Stroke;
        _paint.Color = color;
        _paint.StrokeWidth = W * width;
        canvas.DrawLine(deck.At(a, y0), deck.At(b, y1), _paint);
    }

    private void Rivet(float x, float y, float radius, SKColor shine)
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = Ink;
        var p = deck.At(x, y);
        float r = W * radius;
        canvas.DrawCircle(p, r, _paint);
        _paint.Color = shine;
        canvas.DrawCircle(p.X - r * .13f, p.Y - r * .19f, r * .59f, _paint);
    }

    public void Draw(float crossing, float water, float skew, bool openLeft, bool openRight)
    {
        bool rail = road.Style == PathStyle.Railway, stone = road.Style == PathStyle.Cobbles;
        bool trail = road.Style == PathStyle.Trail;
        float shoulder = rail ? .716f : trail ? .57f : .645f;
        float center = crossing - deck.Start;
        float footing = Math.Min(End * .24f, W * .38f);

        // Below six screen pixels the bolts and individual courses merge. Keep
        // the silhouette and track gauge without rasterizing subpixel engravings.
        var matrix = canvas.TotalMatrix;
        float projected = deck.Largest * Math.Max(Math.Abs(matrix.ScaleX) + Math.Abs(matrix.SkewX),
            Math.Abs(matrix.ScaleY) + Math.Abs(matrix.SkewY));
        if (projected < .5f)
        {
            // Thin filled polygons may quantize to zero. A coverage-weighted
            // hairline preserves the subpixel trace without widening it.
            _path.MoveTo(deck.At(0, 0));
            // Segments shorter than a pixel can round their own AA contribution
            // down to zero before the next segment is submitted.
            int segments = Math.Clamp((int)MathF.Ceiling(End * projected / deck.Largest * .5f), 1, 384);
            for (int i = 1; i <= segments; i++) _path.LineTo(deck.At(End * i / segments, 0));
            using var line = _path.Detach();
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 0;
            _paint.Color = DeckTint(Ink).WithAlpha(MapRenderer.Alpha(projected * 2 * shoulder));
            canvas.DrawPath(line, _paint);
            return;
        }
        if (projected < 6)
        {
            Band(0, End, -shoulder, shoulder, Ink);
            Stripe(0, End, 0, .88f, DeckTint(rail ? Iron : stone ? Stone : Mix(Oak, Straw, .45f)));
            if (rail)
            {
                Stripe(0, End, -.266f, .13f, Steel);
                Stripe(0, End, .266f, .13f, Steel);
            }
            return;
        }

        if (road.Shadow)
        {
            canvas.Save();
            canvas.Translate(W * .105f, W * .15f);
            Band(0, End, -shoulder - .055f, shoulder + .055f, new(31, 24, 26, 58));
            canvas.Translate(-W * .03f, -W * .048f);
            Band(0, End, -shoulder, shoulder, new(31, 24, 26, 104));
            canvas.Restore();
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float y = shoulder * side;
            // The visible waterline moves to the downstream bank on skew spans.
            float hit = center + W * y * skew;
            for (int n = 0; n < 6; ++n)
            {
                float x = hit + (Random() - .5f) * water * .82f;
                float span = Math.Min(water * .18f, W * (.055f + Random() * .23f));
                float offset = y + side * (.045f + Random() * .092f);
                if (x + span < 0 || x - span > End) continue;
                Line(x - span, offset, x + span, offset - side * .024f, .012f + Random() * .018f, Foam);
            }
        }

        // Long crossings get ashlar cutwaters projecting beyond the edge beams.
        int piers = Math.Clamp((int)(End / (W * 4.5f)), 0, 12);
        for (int i = 1; i <= piers; i++)
        {
            float x = End * i / (piers + 1);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    float dx = W * (.26f - .035f * k), tip = (shoulder + .33f - .052f * k) * side;
                    _path.MoveTo(deck.At(x - dx, .4f * side));
                    _path.LineTo(deck.At(x - dx, (shoulder + .13f) * side));
                    _path.LineTo(deck.At(x, tip));
                    _path.LineTo(deck.At(x + dx, (shoulder + .13f) * side));
                    _path.LineTo(deck.At(x + dx, .4f * side));
                    _path.Close();
                    Fill(k == 0 ? Foam : k == 1 ? Joint : Stone);
                }
                Line(x - W * .175f, (shoulder + .1f) * side, x, (shoulder + .23f) * side, .023f, Chalk);
            }
        }
        if (!openLeft) Abutment(0, footing, shoulder);
        if (!openRight) Abutment(End - footing, End, shoulder);
        Band(0, End, -shoulder, shoulder, Ink);
        if (rail) Railway();
        else if (stone) Masonry();
        else Timber(trail);
        for (int side = -1; side <= 1; side += 2)
        {
            if (rail) Girder(side);
            else if (stone) Parapet(side);
            else Fence(side, trail);
            if (!openLeft) EndPost(footing * .45f, side, shoulder, stone, rail);
            if (!openRight) EndPost(End - footing * .45f, side, shoulder, stone, rail);
        }
    }

    private void Abutment(float a, float b, float shoulder)
    {
        float edge = shoulder + .15f;
        Band(a, b, -edge, edge, Joint);
        float dx = (b - a) * .08f;
        for (int side = -1; side <= 1; side += 2)
        {
            float outer = (edge - .022f) * side;
            Band(a + dx, b - dx, outer, .48f * side, Stone);
            Line(a + dx, outer, a + dx, .50f * side, .026f, Chalk);
            Line(a + dx, outer, b - dx, outer, .024f, side < 0 ? Chalk : Ink);
            Line(b - dx * 1.5f, outer, b - dx * 1.5f, .50f * side, .027f, Mix(Stone, Ink, .39f));
        }
    }

    private void EndPost(float x, int side, float shoulder, bool stone, bool rail)
    {
        float y = (shoulder - .06f) * side;
        float r = Math.Min(W * .119f, End * .094f);
        var cap = stone ? Stone : rail ? Rust : Oak;
        var shine = stone ? Chalk : rail ? Steel : Straw;
        Band(x - r, x + r, y - .12f, y + .12f, Ink);
        Band(x - r * .78f, x + r * .78f, y - .095f, y + .095f, cap);
        Line(x - r * .72f, y - .078f, x + r * .72f, y - .078f, .026f, shine);
        Line(x - r * .72f, y - .078f, x - r * .72f, y + .069f, .019f, shine);
        if (stone) Band(x - r * .50f, x + r * .50f, y - .05f, y + .053f, Mix(Stone, Chalk, .45f));
        else Rivet(x, y, .055f, shine);
    }

    private int Count(float spacing, int max = 144) =>
        Math.Clamp((int)MathF.Round(End / (W * spacing)), 1, max);

    private void Timber(bool trail)
    {
        int count = Count(trail ? .255f : .205f);
        float dx = End / count;
        var ink = Mix(Oak, MapRenderer.Ink(road.Color), .24f);
        for (int i = 0; i < count; i++)
        {
            float x = i * dx;
            float a = x + dx * .045f, b = x + dx * .96f;
            float edge = (trail ? .475f : .56f) - Random() * .035f;
            var wood = Mix(ink, Straw, .12f + Random() * .41f);
            Band(a, b, -edge, edge, wood);
            Line(a + dx * .08f, -edge, a + dx * .08f, edge, .022f, Mix(wood, Chalk, .55f));
            Line(b - dx * .07f, -edge, b - dx * .07f, edge, .028f, Mix(wood, Ink, .47f));
            for (int k = 0; k < 6; k++)
            {
                float u = x + dx * (.20f + Random() * .60f), y = Random() * .66f - .43f;
                Line(u, y, u + dx * .026f, Math.Min(edge, y + Random() * .43f),
                    .009f, k % 2 == 0 ? Joint.WithAlpha(103) : Straw.WithAlpha(135));
            }
            Rivet(x + dx * .5f, -.355f, .022f, Straw);
            Rivet(x + dx * .5f, .355f, .022f, Straw);
        }
    }

    private void Fence(int side, bool trail)
    {
        float y = (trail ? .49f : .54f) * side;
        int n = Count(trail ? .91f : .69f, 54);
        float dx = End / n;
        for (int i = 0; i < n; i++)
        {
            float a = i * dx, b = (i + 1) * dx;
            float sag = y - (trail ? .055f * side : 0);
            for (int k = 0; k < 3; k++)
            {
                float wide = (trail ? .061f : .103f) * (1 - k * .35f);
                float shift = k == 2 ? -.018f : 0;
                var color = k == 0 ? Ink : k == 1 ? Oak : Straw;
                Line(a, y + shift, a + dx / 2, sag + shift, wide, color);
                Line(a + dx / 2, sag + shift, b, y + shift, wide, color);
            }
            if (i > 0) Rivet(a, y, .075f, Mix(Straw, Oak, .36f));
        }
    }

    private void Masonry()
    {
        int count = Count(.37f, 84);
        float dx = End / count;
        var baseColor = Mix(Stone, MapRenderer.Ink(road.Color), .32f);
        for (int row = 0; row < 4; row++)
        {
            float y = -.46f + row * .23f;
            for (int i = 0; i <= count; i++)
            {
                float x = dx * (i - (row % 2) * .5f);
                if (x >= End) break;
                float a = Math.Max(0, x + .025f * dx), b = Math.Min(End, x + .977f * dx);
                var stone = Mix(baseColor, Chalk, .06f + .42f * Random());
                Band(a, b, y, y + .217f, stone);
                Line(a, y + .019f, b, y + .019f, .025f, Mix(stone, Chalk, .69f));
                Line(a, y + .20f, b, y + .20f, .031f, Mix(stone, Joint, .44f));
                Line(a, y + .019f, a, y + .20f, .023f, Mix(Chalk, stone, .55f));
                for (int k = 0; k < 4; k++)
                {
                    float p = float.Lerp(a, b, Random() * .62f + .09f), v = y + .042f + Random() * .14f;
                    Line(p, v, p + .08f * (b - a), v + .012f, .012f, Joint.WithAlpha(99));
                }
            }
        }
    }

    private void Parapet(int side)
    {
        int count = Count(.46f, 72);
        float dx = End / count;
        float y = .55f * side;
        for (int i = 0; i < count; i++)
        {
            float a = i * dx + .027f * dx, b = a + .94f * dx;
            Stripe(a, b, y, .145f, Mix(Stone, Chalk, Random() * .35f));
            Stripe(a, b, y - .052f, .034f, Chalk);
            Stripe(a, b, y + .054f, .030f, Mix(Stone, Ink, .45f));
        }
        Stripe(0, End, side * .427f, .054f, Ink.WithAlpha(105));
    }

    private void Railway()
    {
        var bed = DeckTint(Iron);
        var tie = DeckTint(Oak);
        Band(0, End, -.48f, .48f, Mix(bed, Ink, .35f));
        Stripe(0, End, 0, .18f, bed);
        int n = Count(.355f * Math.Clamp(road.TextureScale, .5f, 2));
        float dx = End / n;
        for (int i = 0; i < n; i++)
        {
            float x = dx * (i + .5f);
            float a = x - .29f * dx, b = x + .29f * dx;
            Band(a, b, -.482f, .482f, Mix(tie, Straw, Random() * .23f));
            Line(a, -.48f, a, .48f, .026f, Mix(Straw, tie, .53f));
            Line(b, -.48f, b, .48f, .025f, Ink);
            Line(x, -.45f, x + dx * .031f, .38f, .012f, Ink.WithAlpha(120));
            for (int side = -1; side <= 1; side += 2)
            {
                Stripe(a, b, side * .266f, .254f, Iron);
                Rivet(x, .353f * side, .032f, Steel);
                Rivet(x, .182f * side, .032f, Steel);
            }
        }
        // Same gauge as the 128-texel ballast plate at both landings.
        for (int side = -1; side <= 1; side += 2)
        {
            float y = side * (34f / 128);
            Stripe(0, End, y, .136f, Ink);
            Stripe(0, End, y, .091f, Steel);
            Stripe(0, End, y + .028f, .028f, Mix(Steel, Iron, .62f));
            Stripe(0, End, y - .025f, .025f, SKColors.White);
        }
    }

    private void Girder(int side)
    {
        float a = side * .495f, b = side * .685f;
        Stripe(0, End, side * .59f, .203f, Iron);
        int count = Count(.58f, 92);
        float dx = End / count;
        for (int i = 0; i < count; i++)
        {
            float x = dx * i, end = x + dx;
            Line(x, a, end, b, .053f, Mix(Rust, Ink, .19f));
            Line(x, b, end, a, .077f, Ink);
            Line(x, b, end, a, .056f, Mix(Rust, Straw, .38f));
            Rivet(x + dx * .5f, .59f * side, .027f, Steel);
        }
        foreach (float y in new[] { a, b })
        {
            Stripe(0, End, y, .082f, Ink);
            Stripe(0, End, y, .062f, Rust);
            Stripe(0, End, y - .018f, .017f, Mix(Straw, Rust, .32f));
            for (int i = 1; i < count; i++) Rivet(i * dx, y, .036f, Steel);
        }
    }

    public void Dispose()
    {
        _path.Dispose();
        _paint.Dispose();
    }
}
