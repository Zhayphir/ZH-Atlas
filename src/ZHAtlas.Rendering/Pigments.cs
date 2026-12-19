using System.Runtime.CompilerServices;
using SkiaSharp;

namespace ZHAtlas.Rendering;

/// <summary>All texture coordinates wrap at 512 texels, even the displaced wood grain.</summary>
internal static class Pigments
{
    public const int Side = 512;
    private const int Mask = Side - 1;
    private static readonly float[] Grain = MakeGrain();
    private static readonly float[] Field = MakeField();

    private static float[] MakeGrain()
    {
        var random = new Random(1911);
        return Enumerable.Range(0, Side * Side).Select(_ => random.NextSingle() * 2 - 1).ToArray();
    }

    private static float[] MakeField()
    {
        var result = new float[Side * Side];
        // Several related fields are obtained by reflection and offsets of this periodic one.
        for (int s = 128; s >= 2; s /= 2)
        {
            float weight = .51f * MathF.Pow(s / 128f, .34f);
            for (int y = 0; y < Side; y++)
            {
                int b = y / s * s, t = (b + s) & Mask;
                float v = Ease((float)(y - b) / s);
                for (int x = 0; x < Side; x++)
                {
                    int l = x / s * s, r = (l + s) & Mask;
                    float u = Ease((float)(x - l) / s);
                    float a = Mix(Grain[b * Side + l], Grain[b * Side + r], u);
                    float c = Mix(Grain[t * Side + l], Grain[t * Side + r], u);
                    result[y * Side + x] += Mix(a, c, v) * weight;
                }
            }
        }
        return result;
    }

    private static float Mix(float a, float b, float f) => a + f * (b - a);
    private static float Ease(float t) => t * t * (3 - 2 * t);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Index(int x, int y) => (y & Mask) * Side + (x & Mask);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Noise(int x, int y) => Field[Index(x, y)];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint MixColor(uint a, uint b, float f)
    {
        uint k = (uint)(Math.Clamp(f, 0, 1) * 256);
        const uint rb = 0x00FF00FF, g = 0x0000FF00;
        return 0xFF000000u | ((((a & rb) * (256 - k) + (b & rb) * k) >> 8) & rb)
            | ((((a & g) * (256 - k) + (b & g) * k) >> 8) & g);
    }

    public static SKBitmap Make(string name)
    {
        var (dark, light) = name switch
        {
            "forest" => (0x214537u, 0x879859u),
            "jungle" => (0x12473Du, 0x579956u),
            "desert" => (0xBE7042u, 0xF6D595u),
            "sand" => (0xCDAC79u, 0xFFE6A9u),
            "rock" => (0x605954u, 0xB7AC98u),
            "snow" => (0xBACBD0u, 0xFFFDF2u),
            "ice" => (0x4C98ABu, 0xEAF9F8u),
            "swamp" => (0x345356u, 0x90934Bu),
            "earth" => (0x76442Cu, 0xC39A68u),
            "volcano" => (0x201D20u, 0x85503Eu),
            "lava" => (0x7F1F0Eu, 0xFF7825u),
            "ocean" => (0x174460u, 0x568B8Eu),
            "river" => (0x308497u, 0x91D9CFu),
            "parchment" => (0xBC945Fu, 0xFFF1CCu),
            "wood" => (0x44261Cu, 0xBC8149u),
            "cobble" => (0x736B60u, 0xC6BA9Fu),
            "dungeon" => (0x242430u, 0x696668u),
            _ => (0x7F9454u, 0xECD18Cu)
        };
        var bitmap = new SKBitmap(Side, Side, SKColorType.Bgra8888, SKAlphaType.Opaque);
        var pixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(bitmap.GetPixelSpan());
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int i = Index(x, y);
                float pulp = Field[i], grain = Grain[i];
                float ridges = Noise(y * 2 + 36, x + 136);
                float slope = Field[i] - Noise(x - 1, y - 1);
                float tone = .53f + .4f * pulp + .26f * ridges + grain * .094f;
                uint color;
                switch (name)
                {
                    case "wood":
                        int plank = y / 32;
                        tone += .22f * MathF.Sin(y * MathF.PI * .75f + pulp * 12) + .12f * Noise(plank * 109, 19);
                        if (y % 32 <= 1) tone = y % 32 == 0 ? 0 : 1;
                        break;
                    case "cobble":
                    case "dungeon":
                        int h = name == "cobble" ? 16 : 64, w = name == "cobble" ? 32 : 64;
                        int row = y / h;
                        int off = x + (w > h ? (row & 1) * w / 2 : 0);
                        int dx = off % w, dy = y % h;
                        tone += Grain[Index(off / w % (Side / w), row)] * .14f;
                        int edge = Math.Min(Math.Min(dx, w - dx), Math.Min(dy, h - dy));
                        if (edge <= (int)(.95f + pulp * .8f) ||
                            (Math.Min(dx, w - dx) + Math.Min(dy, h - dy) <= 3))
                        {
                            pixels[i] = MixColor(0x151116, dark, .44f + grain * .22f);
                            continue;
                        }
                        if (edge < 3) tone += (dx < 3 || dy < 3) ? .26f : -.29f;
                        break;
                    case "ocean":
                    case "river":
                        tone = .5f + pulp * .38f + Noise(x, y * 4) * .2f + grain * .07f;
                        break;
                    case "desert":
                        tone += .09f * MathF.Sin(.19635f * y + ridges * 5);
                        break;
                    case "rock":
                    case "volcano":
                        tone += slope * 2.3f;
                        break;
                    case "forest":
                    case "jungle":
                        tone += slope * 2.2f + Noise(4 * x, 4 * y) * .24f;
                        break;
                    case "parchment":
                        tone = .67f + .2f * ridges + .19f * pulp + .06f * grain + .05f * Grain[Index(x / 4, y)];
                        break;
                    case "swamp":
                        tone += .28f * Noise(x, 6 * y);
                        break;
                }
                color = MixColor(dark, light, tone);
                if (name is "ice" or "lava" or "volcano")
                {
                    float vein = Math.Abs(pulp - ridges * .34f);
                    color = MixColor(color, name == "ice" ? 0xEAFFFDu : name == "lava" ? 0xFFDB5Fu : 0xD05A29u,
                        1 - vein * (name == "volcano" ? 105 : name == "ice" ? 48 : 11));
                }
                pixels[i] = color;
            }
        bitmap.NotifyPixelsChanged();
        if (name is "ocean" or "river" or "grass" or "sand" or "snow" or "swamp")
            Flecks(bitmap, name);
        bitmap.SetImmutable();
        return bitmap;
    }

    private static void Flecks(SKBitmap bitmap, string name)
    {
        using var canvas = new SKCanvas(bitmap);
        using var pen = new SKPaint
        {
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = .85f
        };
        var random = new Random(1097);
        bool waves = name is "ocean" or "river" or "swamp";
        for (int i = 0; i < (waves ? 390 : 2350); i++)
        {
            float x = random.NextSingle() * Side, y = random.NextSingle() * Side;
            float size = .8f + random.NextSingle() * 2;
            pen.Color = i % 3 == 0 ? new SKColor(35, 46, 48, 47) : new SKColor(255, 251, 206, 57);
            // Repeat the marks crossing the edge, not just their centres.
            for (int ox = -Side; ox <= Side; ox += Side)
                for (int oy = -Side; oy <= Side; oy += Side)
                {
                    float u = x + ox, v = y + oy;
                    if (u is < -12 or > Side + 12 || v is < -12 or > Side + 12) continue;
                    if (waves)
                    {
                        canvas.DrawLine(u - size * 2.6f, v, u + size * 2.6f, v - .55f, pen);
                        if (i % 4 == 0) canvas.DrawLine(u, v + 2, u + size * 3, v + 2, pen);
                    }
                    else if (name == "grass")
                    {
                        canvas.DrawLine(u, v, u + size, v - size, pen);
                        canvas.DrawLine(u, v, u - size * .45f, v - size, pen);
                    }
                    else canvas.DrawCircle(u, v, size * .36f, pen);
                }
        }
    }
}
