using System.Globalization;

namespace ZHAtlas.Core;

/// <summary>HSV in degrees and unit fractions, converted to and from the map's sRGB colors.</summary>
public readonly record struct SpectrumColor(double Hue, double Saturation, double Value)
{
    public static SpectrumColor FromHex(string hex, SpectrumColor previous = default)
    {
        if (hex is not { Length: 7 } || hex[0] != '#' || hex.AsSpan(1).ContainsAnyExcept("0123456789abcdefABCDEF"))
            throw new FormatException("#RRGGBB");
        int rgb = int.Parse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        int red = rgb >> 16, green = (rgb >> 8) & 255, blue = rgb & 255;
        int max = Math.Max(red, Math.Max(green, blue));
        int delta = max - Math.Min(red, Math.Min(green, blue));
        // Gray has no defined hue. Black has no defined saturation either.
        // Keep those coordinates so brightening a black selection restores its tint.
        if (delta == 0) return new(previous.Hue, max == 0 ? previous.Saturation : 0, max / 255d);
        double sector = max == red ? (green - blue) / (double)delta
            : max == green ? 2 + (blue - red) / (double)delta
            : 4 + (red - green) / (double)delta;
        return new((sector < 0 ? sector + 6 : sector) * 60, delta / (double)max, max / 255d);
    }

    public (byte R, byte G, byte B) ToRgb()
    {
        double value = Math.Clamp(Value, 0, 1);
        double chroma = value * Math.Clamp(Saturation, 0, 1);
        double h = Math.Clamp(Hue, 0, 360) / 60;
        double offset = value - chroma;
        static byte Byte(double channel) => (byte)Math.Round(255 * channel, MidpointRounding.AwayFromZero);
        byte high = Byte(value), low = Byte(offset), mid = Byte(offset + chroma * (1 - Math.Abs(h % 2 - 1)));
        return (int)h switch
        {
            0 or 6 => (high, mid, low),
            1 => (mid, high, low),
            2 => (low, high, mid),
            3 => (low, mid, high),
            4 => (mid, low, high),
            _ => (high, low, mid)
        };
    }

    public string Hex
    {
        get
        {
            var (r, g, b) = ToRgb();
            return $"#{r:X2}{g:X2}{b:X2}";
        }
    }
}
