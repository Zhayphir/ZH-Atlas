using System.Numerics;
using System.Runtime.CompilerServices;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Draw only automatic bridge overlays, in map coordinates. Callers supply rivers
/// visible to the current player, including off-screen portions of a crossing.
/// Geometry depends on the immutable item snapshots, never on the viewport.
/// </summary>
public static class Bridges
{
    // Reuse subdivision across roads, frames and bands. An edit replaces the
    // immutable Item. Neither flattened geometry nor the cache retains the key.
    private static readonly ConditionalWeakTable<Item, BridgePath> Paths = new();
    private static BridgePath PathOf(Item item) => Paths.GetValue(item, static key => new BridgePath(key));

    internal readonly record struct Span(float From, float To, float Crossing, float Width,
        float Water, float Skew, Clip Mask, float Opacity, bool OpenLeft, bool OpenRight, int LastRiver = 0,
        float LeftRamp = 0, float RightRamp = 0)
    {
        public float RailWeight(float x)
        {
            float t = x < LeftRamp && LeftRamp > 0 ? x / LeftRamp :
                x > To - From - RightRamp && RightRamp > 0 ? (To - From - x) / RightRamp : 1;
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }

    // Keep the structural span untouched. Its two ramps extend over dry track
    // only and share the available room on a narrow islet or between branches.
    // Extending the bounds here also invalidates the full footprint in Preview.
    internal static void AddRailApproaches(Item item, BridgePath path, List<Span> spans)
    {
        if (item.Style != PathStyle.Railway || item.RailBridge is not { Approach: > 0 } options) return;
        float factor = Math.Min(options.Approach, 4);
        float previousEnd = 0;
        for (int i = 0; i < spans.Count; i++)
        {
            var s = spans[i];
            float before = i == 0 ? s.From : (s.From - previousEnd) * .5f;
            float after = i + 1 == spans.Count ? path.Length - s.To : (spans[i + 1].From - s.To) * .5f;
            float a = s.OpenLeft ? 0 : Math.Max(0, Math.Min(before, path.At(s.From).Z * factor));
            float b = s.OpenRight ? 0 : Math.Max(0, Math.Min(after, path.At(s.To).Z * factor));
            previousEnd = s.To;
            spans[i] = s with { From = s.From - a, To = s.To + b, LeftRamp = a, RightRamp = b };
        }
    }

    /// <summary>Geometric spans, after deduplication and before any raster land mask.</summary>
    public static int Count(Item road, IReadOnlyList<Item> rivers) => Plan(road, rivers, out _)?.Count ?? 0;

    public static void Draw(SKCanvas canvas, Item road, IReadOnlyList<Item> rivers, SKShader? land)
    {
        var bridges = Plan(road, rivers, out var path);
        if (bridges == null) return;
        foreach (var span in bridges) Paint(canvas, road, path!, span, land);
    }

    internal static void Paint(SKCanvas canvas, Item road, BridgePath path, Span span, SKShader? land,
        CrossingMask? coverage = null)
    {
        var deck = new BridgeDeck(path!, span.From, span.To, span.Width);
        if (!canvas.LocalClipBounds.IntersectsWith(deck.Bounds)) return;
        if (coverage != null && !coverage.Affects(deck.Bounds)) coverage = null;
        bool masked = land != null && span.Mask != Clip.None;
        int saved = canvas.Save();
        try
        {
            if (masked || span.Opacity < 1 || coverage != null)
            {
                canvas.ClipRect(deck.Bounds);
                using var opacity = new SKPaint { Color = SKColors.White.WithAlpha(MapRenderer.Alpha(span.Opacity)) };
                canvas.SaveLayer(opacity);
            }
            using var artist = new BridgeArtist(canvas, deck, road);
            if (road.Style == PathStyle.Railway && road.RailBridge is { } railway)
                artist.DrawRail(path, span, railway);
            else artist.Draw(span.Crossing, span.Water, span.Skew, span.OpenLeft, span.OpenRight);
            if (coverage != null) coverage.Apply(canvas, land!);
            if (masked)
            {
                using var mask = new SKPaint
                {
                    Shader = land,
                    BlendMode = span.Mask == Clip.Land ? SKBlendMode.DstIn : SKBlendMode.DstOut
                };
                canvas.DrawPaint(mask);
            }
        }
        finally { canvas.RestoreToCount(saved); }
    }

    private static bool Eligible(Item item) => !item.Dashed && item.Opacity > 0 &&
        item.Size > 0 && item.Points.Length >= 2;

    internal static List<Span>? Plan(Item road, IReadOnlyList<Item> rivers, out BridgePath? path,
        Func<int, Vector2, bool>? visible = null)
    {
        path = null;
        if (!road.HasBridges || !Eligible(road) || rivers.Count == 0) return null;
        path = PathOf(road);
        if (path.Length < .001f) return null;
        List<Span>? hits = null;
        // Bound pathological imported polylines. The budget and traversal order
        // are the same for every render of an item, even over partial tiles.
        int budget = 1_000_000;
        for (int index = 0; index < rivers.Count; index++)
        {
            var river = rivers[index];
            if (river.Kind != Kind.River || !Eligible(river) ||
                road.Clip != Clip.None && river.Clip != Clip.None && road.Clip != river.Clip) continue;
            var water = PathOf(river);
            if (water.Length < .001f || !path.Overlaps(water)) continue;
            Clip mask = road.Clip != Clip.None ? road.Clip : river.Clip;
            float opacity = road.Opacity * river.Opacity;
            int start = hits?.Count ?? 0;
            Cross(path, water, 0, 0, mask, opacity, ref budget, ref hits);
            if (hits != null)
                for (int j = hits.Count - 1; j >= start; --j)
                {
                    // Remove invisible branches before merging a confluence.
                    if (visible != null && !visible(index, path.Position(hits[j].Crossing)))
                        hits.RemoveAt(j);
                    else if (index != 0) hits[j] = hits[j] with { LastRiver = index };
                }
            if (budget <= 0 || hits?.Count >= 4096) break;
        }
        if (hits == null || hits.Count == 0) return null;
        hits.Sort(static (a, b) => a.From.CompareTo(b.From));
        // Consecutive flattened edges can hit at the same vertex. Nearby branches
        // at a confluence share a single deck if their abutments would overlap.
        int last = 0;
        for (int i = 1; i < hits.Count; i++)
        {
            Span a = hits[last], b = hits[i];
            if (b.From > a.To || b.Mask != a.Mask)
            {
                hits[++last] = b;
                continue;
            }
            var main = a.Water >= b.Water ? a : b;
            hits[last] = main with
            {
                From = a.From, To = Math.Max(a.To, b.To),
                OpenLeft = a.OpenLeft || b.OpenLeft, OpenRight = a.OpenRight || b.OpenRight,
                Opacity = Math.Max(a.Opacity, b.Opacity), LastRiver = Math.Max(a.LastRiver, b.LastRiver)
            };
        }
        hits.RemoveRange(last + 1, hits.Count - last - 1);
        AddRailApproaches(road, path, hits);
        return hits;
    }

    private static void Cross(BridgePath road, BridgePath river, int r, int w, Clip mask, float opacity,
        ref int budget, ref List<Span>? hits)
    {
        if (--budget <= 0 || hits?.Count >= 4096) return;
        var x = road.Nodes[r];
        var y = river.Nodes[w];
        if (!x.Overlaps(y)) return;
        if (!x.Leaf && (y.Leaf || x.Count >= y.Count))
        {
            Cross(road, river, x.Child, w, mask, opacity, ref budget, ref hits);
            Cross(road, river, x.Child + 1, w, mask, opacity, ref budget, ref hits);
            return;
        }
        if (!y.Leaf)
        {
            Cross(road, river, r, y.Child, mask, opacity, ref budget, ref hits);
            Cross(road, river, r, y.Child + 1, mask, opacity, ref budget, ref hits);
            return;
        }
        for (int i = x.Start; i < x.End; i++)
        {
            var a = road.Point(i);
            var u = road.Point(i + 1) - a;
            for (int j = y.Start; j < y.End; j++)
            {
                if (--budget < 0) return;
                var b = river.Point(j);
                var v = river.Point(j + 1) - b;
                double det = Det(u, v);
                if (Math.Abs(det) < 1e-10) continue;
                var delta = b - a;
                double t = Det(delta, v) / det, k = Det(delta, u) / det;
                if (t is < -1e-6 or > 1.000001 || k is < -1e-6 or > 1.000001) continue;
                float s = road.Station(i, (float)t), f = river.Station(j, (float)k);
                var p = road.At(s);
                var q = river.At(f);
                float radius = Math.Max(.05f, Math.Min(p.Z, q.Z) * .33f);
                var along = road.Direction(s, radius);
                var flow = river.Direction(f, radius);
                float sine = Math.Abs((float)Det(along, flow));
                if (sine < .32f) continue;
                // A shared knot can be a tangency rather than a crossing.
                if (!Passes(road, s, radius, flow) || !Passes(river, f, radius, along)) continue;
                float skew = Vector2.Dot(along, flow) / (float)Det(along, flow);
                float water = q.Z / sine;
                float half = water * .55f + p.Z * (.52f + .66f * Math.Abs(skew));
                float from = Math.Max(0, s - half), to = Math.Min(road.Length, s + half);
                if (to - from < Math.Max(.1f, p.Z * .45f)) continue;
                bool openLeft = s < half - p.Z * .2f;
                bool openRight = road.Length - s < half - p.Z * .2f;
                (hits ??= []).Add(new Span(from, to, s, p.Z, water, skew, mask, opacity, openLeft, openRight));
            }
        }

        static double Det(Vector2 a, Vector2 b) => (double)a.X * b.Y - (double)a.Y * b.X;
        static bool Passes(BridgePath path, float s, float step, Vector2 axis)
        {
            if (s <= .0001f || path.Length - s <= .0001f) return true;
            var center = path.Position(s);
            return Det(path.Position(s - step) - center, axis) *
                   Det(path.Position(s + step) - center, axis) < 0;
        }
    }
}
