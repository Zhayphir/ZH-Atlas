using Xunit;
using ZHAtlas.Core;

namespace ZHAtlas.Tests;

public sealed class SpectrumColorTests
{
    [Theory]
    [InlineData(0, "#FF0000")]
    [InlineData(60, "#FFFF00")]
    [InlineData(120, "#00FF00")]
    [InlineData(180, "#00FFFF")]
    [InlineData(240, "#0000FF")]
    [InlineData(300, "#FF00FF")]
    [InlineData(360, "#FF0000")]
    public void HueMatchesRainbowAndIncludesBothEndpoints(double degrees, string expected)
    {
        Assert.Equal(expected, new SpectrumColor(degrees, 1, 1).Hex);
        Assert.Equal(degrees % 360, SpectrumColor.FromHex(expected).Hue);
    }

    [Fact]
    public void GrayKeepsHueAndBlackKeepsSaturation()
    {
        var tint = new SpectrumColor(205, .7, .88);
        var dark = SpectrumColor.FromHex("#000000", tint);
        Assert.Equal(tint with { Value = 0 }, dark);
        Assert.Equal(tint.Hex, (dark with { Value = tint.Value }).Hex);
        var gray = SpectrumColor.FromHex("#888888", tint);
        Assert.Equal(tint.Hue, gray.Hue);
        Assert.Equal(0, gray.Saturation);
        Assert.Equal("#888888", gray.Hex);
    }

    [Fact]
    public void AllColorSectorsRoundTripThroughHsv()
    {
        for (int r = 0; r < 256; r += 15)
        for (int g = 0; g < 256; g += 15)
        for (int b = 0; b < 256; b += 15)
            Assert.Equal($"#{r:X2}{g:X2}{b:X2}", SpectrumColor.FromHex($"#{r:x2}{g:x2}{b:x2}").Hex);
    }

    [Theory]
    [InlineData("#FF0000FF")]
    [InlineData("#GG0102")]
    [InlineData("fff")]
    [InlineData("#FF01F ")]
    [InlineData("#12345\0")]
    public void RejectsMalformedOrAlphaBearingColor(string invalid) =>
        Assert.Throws<FormatException>(() => SpectrumColor.FromHex(invalid));
}
