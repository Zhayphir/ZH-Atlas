using System.Numerics;
using SkiaSharp;
using ZHAtlas.Core;

namespace ZHAtlas.Rendering;

/// <summary>
/// Seamless, pigment-independent plates. R is the amount of the user's ink, G a
/// highlight, B a secondary pigment. Mixing takes place at draw time so a color
/// drag, a different user swatch or an imported map never grows the texture cache.
/// </summary>
internal static class PathMaterials
{
    private const int H = 128;
    private const int W = 8 * H;
    private static readonly SKSamplingOptions Linear = new(SKFilterMode.Linear);
    private static readonly Lazy<SKBitmap[]>[] Plates = Enum.GetValues<PathStyle>()
        .Select(style => new Lazy<SKBitmap[]>(() => Bake(style))).ToArray();
    private static readonly Lazy<SKBitmap[]> RailDeck = new(() => Bake(PathStyle.Railway, true));

    public static SKBitmap Level(PathStyle style, SKCanvas canvas, float width, bool railDeck = false)
    {
        var matrix = canvas.TotalMatrix;
        float pixels = Math.Max(MathF.Abs(matrix.ScaleX), MathF.Abs(matrix.ScaleY)) * width;
        var levels = railDeck ? RailDeck.Value : Plates[(int)style].Value;
        int i = 0;
        while (i + 1 < levels.Length && levels[i].Height > pixels * 1.7f) i++;
        return levels[i];
    }

    public static SKColorFilter Tint(PathStyle style, SKColor ink)
    {
        var (light, accent) = style switch
        {
            PathStyle.River or PathStyle.Rapids => (new SKColor(236, 255, 251), new SKColor(64, 210, 191)),
            PathStyle.Canal => (new SKColor(244, 249, 223), new SKColor(171, 145, 107)),
            PathStyle.Railway => (new SKColor(228, 239, 248), new SKColor(167, 99, 48)),
            PathStyle.Cobbles => (new SKColor(255, 244, 217), new SKColor(107, 123, 91)),
            PathStyle.Dirt or PathStyle.Trail => (new SKColor(255, 233, 191), new SKColor(124, 138, 66)),
            _ => (new SKColor(255, 248, 221), new SKColor(238, 165, 69))
        };
        return SKColorFilter.CreateColorMatrix([
            ink.Red / 255f, light.Red / 255f, accent.Red / 255f, 0, 0,
            ink.Green / 255f, light.Green / 255f, accent.Green / 255f, 0, 0,
            ink.Blue / 255f, light.Blue / 255f, accent.Blue / 255f, 0, 0,
            0, 0, 0, 1, 0]);
    }

    // One immutable, process-wide pyramid per style. All eight strips and the paper
    // take less than 6 MiB including the reduced levels. A shader holds its own ref.
    private static SKBitmap[] Bake(PathStyle style, bool railDeck = false)
    {
        int width = style == PathStyle.Province ? H : W;
        var pixels = new SKColor[width * H];
        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < width; x++)
            {
                float u = x + .5f, v = y + .5f;
                var sample = style switch
                {
                    PathStyle.Cobbles => Cobblestone(u, v),
                    PathStyle.Railway => Railroad(u, v, railDeck),
                    PathStyle.Dirt => Earth(u, v, false),
                    PathStyle.Trail => Earth(u, v, true),
                    PathStyle.River or PathStyle.Rapids or PathStyle.Canal => Water(u, v, style),
                    PathStyle.Frontier => Boundary(u, v),
                    _ => Paper(u, v)
                };
                pixels[y * width + x] = new SKColor(B(sample.X), B(sample.Y), B(sample.Z));
            }
        });
        static byte B(float x) => (byte)Math.Clamp(x * 255f + .5f, 0, 255);
        var levels = new SKBitmap[6];
        for (int i = 0; i < levels.Length; ++i)
        {
            var bitmap = new SKBitmap(width >> i, H >> i, SKColorType.Bgra8888, SKAlphaType.Opaque);
            if (i == 0) bitmap.Pixels = pixels;
            else if (!levels[i - 1].ScalePixels(bitmap, Linear))
                throw new InvalidOperationException("Cannot downsample a path material.");
            bitmap.SetImmutable();
            levels[i] = bitmap;
        }
        return levels;
    }

    // All frequencies divide the length of the strip. A neighbor read across the
    // last texel always addresses the first cell, including jittered block corners.
    private static float Random(int x, int y)
    {
        uint h = unchecked((uint)x * 0xb5297a4du + (uint)y * 0x68e31da4u + 0x1b56c4e9u);
        h = unchecked((h ^ h >> 16) * 0x7feb352du);
        h = unchecked((h ^ h >> 15) * 0x846ca68bu);
        return (h ^ h >> 16) * (1f / uint.MaxValue);
    }

    private static float Sat(float x) => Math.Clamp(x, 0, 1);
    private static float Ease(float x) => x * x * (3 - 2 * x);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static float Noise(float x, float y, int sx, int sy, int period = W)
    {
        float a = x / sx, b = y / sy;
        int i = (int)MathF.Floor(a), j = (int)MathF.Floor(b);
        float fx = Ease(a - i), fy = Ease(b - j);
        int left = i & (period / sx - 1), right = (i + 1) & (period / sx - 1);
        int top = j & (H / sy - 1), bottom = (j + 1) & (H / sy - 1);
        return Lerp(Lerp(Random(left, top), Random(right, top), fx),
            Lerp(Random(left, bottom), Random(right, bottom), fx), fy) - .5f;
    }

    private static float Grain(float x, float y) => Random((int)x & (W - 1), (int)y) - .5f;
    private static float Patina(float x, float y) =>
        Noise(x, y, 16, 16) * .23f + Noise(x, y, 4, 4) * .24f + Grain(x, y) * .21f;
    private static float Stripe(float d, float radius) => Sat(radius + .5f - MathF.Abs(d));
    private static float Dist(float x, float y) => MathF.Sqrt(x * x + y * y);
    private static float Cycle(float x, float step) => x - MathF.Floor(x / step + .5f) * step;
    private static Vector3 Dye(float value, float glint = 0, float accent = 0) =>
        new(value, Math.Max(0, value - 1) * .67f + glint, accent);

    // Three running-bond courses. Both edges of a joint use the same perturbed
    // boundary. The nearest edge determines shade and direction of the bevel.
    private static Vector3 Cobblestone(float x, float y)
    {
        float grain = Patina(x, y);
        float u = x + Noise(x, y, 16, 16) * 6 + Noise(x, y, 4, 4) * 2.4f + grain * 2;
        float v = y + Noise(x + 256, y, 32, 16) * 9 + Noise(x, y, 4, 4) * 2 + grain;
        int row = Math.Clamp((int)(v * 3 / H), 0, 2);
        float z = (u + (row == 1 ? 21 : 0)) * (24f / W);
        int i = (int)MathF.Floor(z);
        float Joint(int n) => n + (Random((n + 24) % 24, row + 19) - .5f) * .51f;
        if (z < Joint(i)) --i;
        else if (z >= Joint(i + 1)) ++i;
        float left = (z - Joint(i)) * W / 24, right = (Joint(i + 1) - z) * W / 24;
        float top = v - row * H / 3f, bottom = H / 3f - top;
        float dx = Math.Min(left, right), dy = Math.Min(top, bottom);
        float stone = Random((i + 24) % 24, row + 4);
        float radius = 6 + stone * 6;
        float d = Math.Min(dx, dy);
        if (dx < radius && dy < radius) d = radius - Dist(radius - dx, radius - dy);
        float moss = Sat(Noise(x, y, 16, 16) * 5 - .7f);
        var mortar = Dye(.20f + grain * .5f, .045f, moss * .36f);
        float bevel = Sat((6.8f - d) * .25f);
        float light = Math.Min(top, left * 1.2f) < Math.Min(bottom, right) ? 1 : -1;
        float value = .74f + stone * .36f + grain * .8f - .38f * bevel + .17f * light * bevel;
        float sparkle = Sat(1 - Math.Abs(d - 4.3f) / 1.75f) * (light > 0 ? .49f : .075f);
        var rock = Dye(value, .052f + sparkle, .04f * moss);
        return Vector3.Lerp(mortar, rock, Sat(d - 1.3f));
    }

    // Rounded gravel and ballast. The two closest jittered seeds give individual
    // color, orientation and a narrow dark gap even on a high resolution export.
    private static Vector3 Gravel(float x, float y)
    {
        int col = (int)(x / 8), row = (int)(y / 8);
        float first = float.MaxValue, second = float.MaxValue, slope = 0, tint = 0;
        for (int j = row - 1; j <= row + 1; j++)
            for (int i = col - 1; i <= col + 1; i++)
            {
                int k = i & (W / 8 - 1);
                float dx = x - (i + .10f + .8f * Random(k, 17 + j)) * 8;
                float dy = y - (j + .10f + .8f * Random(k, 79 + j)) * 8;
                float dist = dx * dx + dy * dy;
                if (dist < first)
                {
                    second = first; first = dist; slope = dx * .4f + dy; tint = Random(k, j + 41);
                }
                else second = Math.Min(second, dist);
            }
        float light = Sat((second - first) / 14);
        return Dye(.27f + light * (.55f + tint * .35f - slope * .038f) + Grain(x, y) * .22f,
            light * Sat(-slope * .087f + tint * .18f));
    }

    private static Vector3 Railroad(float x, float y, bool deck)
    {
        float tie = Cycle(x, 51.2f);
        float rail = Math.Abs(y - 64) - 34;
        float sign = y < 64 ? -1 : 1;
        float fleck = Grain(x, y);
        // The track hardware and tie grain stay in exactly the same phase
        // across a landing. Only the substrate changes to longitudinal beams.
        var baseTone = deck ? Stringers(x, y, fleck) : Gravel(x, y);
        float shift = Noise(x, y, 64, 32) * 1.5f;
        float joint = Math.Abs(tie + shift);
        float edge = Math.Abs(y - 64) - (55 + 5 * Noise(x, y, 16, 64));
        if (joint < 15 && edge < 3)
        {
            float knots = Noise(x, y, 8, 32);
            float fibers = Noise(x + knots * 7, y, 2, 32) + .4f * Noise(x, y, 1, 8);
            float oak = .59f + .41f * fibers + .24f * knots + .17f * fleck;
            var wood = Dye(.12f + .16f * fibers, Stripe(tie + 10, 1.35f) * .31f, oak);
            if (tie > 10 || y > 116) wood *= .58f;
            baseTone = Vector3.Lerp(baseTone * .45f, wood, Sat(12.5f - joint) * Sat(.5f - edge));
        }
        float r = Math.Abs(rail);
        if (r < 15 && joint < 9)
        {
            baseTone = Dye(.22f, .09f, .07f);
            float bolt = Dist(Math.Abs(tie) - 3, r - 11);
            if (bolt < 2.5f) baseTone = Dye(.27f, bolt < 1.6f ? .58f : .06f);
        }
        if (r > 9) return baseTone * (rail * sign > 9 && r < 12 ? .54f : 1);
        if (r > 5.6f) return Dye(.14f, .034f, Noise(x, y, 8, 2) * .18f + .11f);
        float steel = .45f + Noise(x, y, 64, 2) * .14f + fleck * .055f;
        steel += Stripe(rail * sign + 3.7f, 1.2f) * .39f - Stripe(rail * sign - 4.6f, 1) * .27f;
        if (Math.Abs(Cycle(x + sign * 53, 256)) < 1.3f) steel *= .43f;
        return Dye(.18f, steel);
    }

    private static Vector3 Stringers(float x, float y, float fleck)
    {
        float rib = Math.Abs(Cycle(y, 16));
        float polish = .064f + .05f * Noise(x, y, 32, 2) + .035f * fleck;
        if (rib < 1.5f) polish += .115f;
        if (rib > 6.5f) polish *= .25f;
        return Dye(.082f, polish, .037f + .08f * Noise(x, y, 32, 8));
    }

    private static Vector3 Earth(float x, float y, bool trail)
    {
        float n = Patina(x, y);
        float sway = Noise(x, 37, 64, 16) * (trail ? 29 : 10);
        float side = y - H / 2 - sway - n * 4;
        float edge = Math.Abs(side);
        float grit = Noise(x, y, 16, 4);
        float rut = Math.Abs(side) - 29 + Noise(x, y, 32, 32) * 7;
        float wheel = trail ? 0 : Sat(1 - Math.Abs(rut) / 10);
        float wear = trail ? Sat(1 - edge / 41) : .34f + .27f * wheel;
        float shoulder = Sat((edge - (trail ? 27 : 44)) / 18 + n * 1.7f);
        float sun = trail ? wear * .23f : Sat(1 - Math.Abs(rut - 10) / 6) * .21f;
        float value = .89f + n + grit * .21f - wheel * .39f - shoulder * .45f + wear * .12f;
        var soil = Dye(value, sun + grit * .06f + .03f, shoulder * Sat(.37f + grit));
        // Sparse pebbles with a sunlit upper face, a cast shadow and small clumps at the verge.
        for (int layer = 0; layer < 2; layer++)
        {
            int span = layer == 0 ? 8 : 16;
            int i = (int)x / span, j = (int)y / span + layer * 47;
            float r = Random(i, j + 91);
            if (r > .14f + shoulder * .5f + (trail ? .08f : .02f)) continue;
            float dx = x % span - (.35f + .3f * Random(i, j + 54)) * span;
            float dy = y % span - (.35f + .3f * Random(i, j + 15)) * span;
            float radius = span * (.105f + .145f * Random(i, j + 107));
            float d = Dist(dx + dy * .23f, dy * 1.19f);
            soil *= 1 - .51f * Sat(radius + 1 - Dist(dx - 1, (dy - 1) * 1.09f));
            float highlight = Sat(-dy / radius - dx * .14f);
            soil = Vector3.Lerp(soil, Dye(.53f + r * .55f, .065f + .53f * highlight), Sat(radius + .5f - d));
        }
        return soil;
    }

    private static Vector3 Water(float x, float y, PathStyle style)
    {
        bool canal = style == PathStyle.Canal, fast = style == PathStyle.Rapids;
        float edge = Math.Min(y, H - y);
        float wobble = Noise(x, y, 32, 16) * 8 + Noise(x, y, 8, 4) * 2;
        float bed = Noise(x, y, 32, 32);
        if (canal && edge < 20)
        {
            // Chiseled copings with offset joints on opposite banks.
            float along = Cycle(x + (y < 64 ? 0 : 12) + Patina(x, y) * 3, 32);
            float joint = Math.Min(16 - Math.Abs(along), Math.Min(19 - edge, edge));
            if (joint < 1.1f) return Dye(.13f, .085f, .055f);
            float stone = .55f + Patina(x, y) * .75f + bed * .32f;
            float rim = Sat((4 - joint) * .5f);
            float light = y < 4 || along < -12 || y is > 109 and < 112 ? .33f : -.12f;
            return Dye(.22f, .13f + rim * light, stone - rim * .19f);
        }
        float bank = canal ? edge - 20 : edge + wobble;
        float shallow = Sat(1 - bank / (canal ? 13 : 26));
        float flow = y + wobble + Noise(x, y, 128, 64) * (fast ? 35 : 15);
        float lines = Noise(x, flow, 32, 4) + .4f * Noise(x, flow, 16, 2);
        var baseTone = Dye(.88f + bed * .22f + lines * .25f - shallow * .25f,
            .02f + lines * .095f, canal ? 0 : .50f * shallow);
        if (canal) baseTone *= 1 - .6f * shallow;
        else
        {
            baseTone += new Vector3(0, .49f, .08f) * Stripe(bank - 8, 1.8f);
            baseTone *= .64f + .36f * Sat(bank * .25f);
        }
        float glitter = Sat((Noise(x, flow, 16, 2) + .68f * Noise(x, flow, 32, 4) - .37f) * 3.6f);
        float foam = glitter * (fast ? .82f : .59f);
        if (fast)
        {
            // Broken crests curve around darker stones. Froth clusters downstream.
            float u = x + Noise(x, y, 32, 32) * 19 + wobble * .61f;
            float curl = Noise(u, flow, 16, 32) + .37f * Noise(x, y, 8, 8);
            float turbulence = Sat(1 - MathF.Abs(curl - .13f) * 10);
            float lace = Sat((Noise(x, y, 8, 4) + .18f) * 2.7f);
            foam = Math.Max(foam, turbulence * (.28f + .72f * lace));
            foam = Math.Max(foam, Sat((Noise(x, y, 2, 2) + .25f * lace - .44f) * 6));
            if (curl > .37f) baseTone = Vector3.Lerp(baseTone, Dye(.2f, .13f + Patina(x, y) * .29f), Sat((curl - .37f) * 11));
        }
        else
        {
            float crest = Stripe(Cycle(flow + Noise(x, y, 64, 32) * 6, 16), 1.3f);
            foam = Math.Max(foam, crest * Sat((Noise(x, y, 32, 8) - .13f) * 4));
        }
        return Vector3.Lerp(baseTone, new Vector3(.09f, .95f, 0), foam);
    }

    // A stamped brass lozenge set into a double hand-ruled border.
    private static Vector3 Boundary(float x, float y)
    {
        float u = Cycle(x, 256), v = y - 64;
        float side = Math.Abs(v), diamond = Math.Abs(u) + side;
        float d = Math.Max(diamond * .74f, Math.Max(Math.Abs(u), side));
        float n = Patina(x, y) * .26f;
        float light = .46f - (u + v) / 136 + n;
        if (d < 61)
        {
            if (d > 54) return Dye(.31f, .02f);
            if (d > 42) return Dye(.21f, light * .50f, .62f);
            if (d > 37) return Dye(.35f, .03f);
            if (diamond + .65f * Math.Min(side, Math.Abs(u)) < 31)
                return Dye(.18f, .21f + .65f * light, .47f);
            return Dye(.64f + .55f * light, n);
        }
        if (side > 55) return Dye(.45f + n);
        if (side is > 40 and < 48 || side is > 15 and < 28) return Dye(.35f, .56f + n, .22f);
        if (Dist(Math.Abs(u) - 92, v) < 6) return Dye(.15f, .43f, .44f);
        return Dye(.91f + n - side * .002f);
    }

    private static Vector3 Paper(float x, float y)
    {
        float grain = Noise(x, y, 2, 2, H) + Noise(x, y, 16, 16, H);
        float fiber = Noise(x, y, 16, 2, H) + Noise(x, y, 2, 16, H);
        float engraved = Stripe(Cycle(x - y, 16), .85f);
        return Dye(.90f + grain * .11f - engraved * .24f, .052f + .10f * fiber + .045f * grain);
    }
}
