using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

// Modern railway bridges. The deck can widen, but the centre track is always a
// section of the original ballast mesh. No end post or beam can cross the gauge.
internal sealed partial class BridgeArtist
{
    public void DrawRail(BridgePath path, Bridges.Span span, RailBridgeSettings settings)
    {
        float half = Math.Clamp(settings.DeckWidth, 1, 1.7f) * .5f;
        float start = span.LeftRamp;
        float stop = End - span.RightRamp;
        float length = stop - start;
        if (length <= .00001f) return;
        var transform = canvas.TotalMatrix;
        float pixels = deck.Largest * Math.Max(Math.Abs(transform.ScaleX) + Math.Abs(transform.SkewX),
            Math.Abs(transform.ScaleY) + Math.Abs(transform.SkewY));
        if (pixels < .5f)
        {
            _path.MoveTo(deck.At(start, 0));
            deck.Edge(_path, start, stop, 0);
            using var route = _path.Detach();
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 0;
            _paint.Color = DeckTint(Ink).WithAlpha(MapRenderer.Alpha(pixels * 2 * half));
            canvas.DrawPath(route, _paint);
            return;
        }

        if (road.Shadow)
        {
            canvas.Save();
            canvas.Translate(.066f * W, .106f * W);
            Band(start, stop, -half - .035f, half + .035f, new(32, 23, 20, 93));
            canvas.Restore();
        }
        float spacing = W * Math.Clamp(settings.PierSpacing, 2, 12);
        int bays = Math.Clamp((int)MathF.Ceiling(length / spacing), 1, 128);
        if (pixels >= 3)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 1; i < bays; i++)
                {
                    float station = start + length * i / bays;
                    RailSupport(station, side, half, pixels);
                }
            }
        }

        // The crossing is opaque up to the bank. The two tapered margins are
        // composited over the existing ballast by the ribbon's vertex alpha.
        Band(start, stop, -half, half, Iron);
        int saved = canvas.Save();
        try
        {
            _path.MoveTo(deck.At(0, -.5f));
            deck.Edge(_path, 0, End, -.5f);
            _path.LineTo(deck.At(End, .5f));
            deck.Edge(_path, End, 0, .5f);
            _path.Close();
            using var track = _path.Detach();
            canvas.ClipPath(track, SKClipOperation.Intersect, true);
            PathRibbon.RailDeck(canvas, road, path, span);
        }
        finally { canvas.RestoreToCount(saved); }

        float beam = Math.Min(.152f, half - .44f);
        for (int side = -1; side <= 1; side += 2)
        {
            // Weathering and narrow service walks stay outboard of the sleepers.
            float inner = half - beam;
            RailFlange(span, side, Math.Min(inner, .485f), half, Ink);
            RailFlange(span, side, inner + beam * .09f, half - beam * .12f, Mix(Iron, Rust, .43f));
            RailFlange(span, side, inner + beam * .1f, inner + beam * .29f, Mix(Steel, Straw, .42f));
            RailFlange(span, side, half - beam * .26f, half - beam * .13f, Rust);
            if (pixels < 9) continue;

            float a = side * (inner + .27f * beam), b = side * (half - .21f * beam);
            int pieces = Math.Clamp((int)MathF.Round(length / (.67f * W)), 1, 256);
            for (int i = 0; i < pieces; i++)
            {
                float x = start + length * i / pieces;
                float end = start + length * (i + 1) / pieces;
                float mid = (x + end) * .5f;
                Line(x, a, mid, b, .029f, Ink);
                Line(mid, b, end, a, .029f, Mix(Rust, Straw, .41f));
                if (pixels >= 18 && i > 0) Rivet(x, a, .023f, Steel);
            }
            // Bearing plates sit on the outer beams, never across the rails.
            float pad = Math.Min(length * .19f, W * .17f);
            if (!span.OpenLeft) Seat(start, start + pad);
            if (!span.OpenRight) Seat(stop - pad, stop);
            void Seat(float x0, float x1)
            {
                Stripe(x0, x1, side * (half - beam * .5f), beam, Iron);
                Stripe(x0, x1, side * (half - beam * .6f), beam * .3f, Steel);
                if (pixels >= 18) Rivet((x0 + x1) * .5f, b, .021f, Straw);
            }
        }
    }

    private void RailSupport(float x, int side, float half, float pixels)
    {
        // Low stone cutwaters, with a lit upstream bevel and a short foam edge.
        float radius = .174f * W;
        for (int k = 0; k < 3; k++)
        {
            float d = radius * (1 - k * .135f);
            float tip = side * (half + .187f - k * .029f);
            float shoulder = side * (half + .094f - k * .02f);
            float root = (half - .035f) * side;
            _path.MoveTo(deck.At(x - d, root));
            _path.LineTo(deck.At(x - d, shoulder));
            _path.LineTo(deck.At(x - d * .22f, tip));
            _path.LineTo(deck.At(x + d * .22f, tip));
            _path.LineTo(deck.At(x + d, shoulder));
            _path.LineTo(deck.At(x + d, root));
            _path.Close();
            Fill(k == 0 ? Foam : k == 1 ? Joint : Stone);
        }
        if (pixels >= 12)
        {
            Line(x - radius * .75f, side * (half + .04f), x, side * (half + .13f), .018f, Chalk);
            Line(x, side * (half + .13f), x + radius * .75f, side * (half + .04f), .022f, Joint);
        }
    }

    private void RailFlange(Bridges.Span span, int side, float inner, float outer, SKColor color)
    {
        // Smoothstep between the ballast shoulder and the chosen girder width.
        // The offset vanishes at the same station as the substrate transition.
        float left = span.LeftRamp, right = End - span.RightRamp;
        SKPoint At(float x, float y) => deck.At(x, side * float.Lerp(.493f, y, span.RailWeight(x)));
        _path.MoveTo(At(0, inner));
        Edge(0, left, inner);
        deck.Edge(_path, left, right, side * inner);
        Edge(right, End, inner);
        _path.LineTo(At(End, outer));
        Edge(End, right, outer);
        deck.Edge(_path, right, left, side * outer);
        Edge(left, 0, outer);
        _path.Close();
        Fill(color);

        void Edge(float x0, float x1, float y)
        {
            if (x0 == x1) return;
            for (int i = 1; i <= 12; i++) _path.LineTo(At(float.Lerp(x0, x1, i / 12f), y));
        }
    }
}
