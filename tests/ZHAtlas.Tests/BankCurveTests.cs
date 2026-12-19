using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using Xunit;

namespace ZHAtlas.Tests;

public sealed class BankCurveTests
{
    [Fact]
    public void OneWetSpanDoesNotStraightenTheWholeRiver()
    {
        var path = new Item
        {
            Kind = Kind.River, Style = PathStyle.River, Smooth = true, Clip = Clip.Land,
            Points = [new(0, 11), new(12, 26), new(24, 15), new(32, 1), new(43, 1), new(56, 12)],
            Pressure = [.1f, .23f, .36f, .59f, .7f, 1]
        };
        bool Valid(Item p) => LandPaths.OnLand(p, point => point.Y >= 0);
        Assert.False(Valid(path));
        var result = Curves.FitToLand(path, Valid);
        Assert.NotNull(result);
        Assert.True(Valid(result));
        Assert.True(result.Smooth);
        Assert.Equal(Curves.Manual(path).HandlesOut![0], result.HandlesOut![0]);
        Assert.NotEqual(Curves.Manual(path).HandlesOut![3], result.HandlesOut[3]);
        Assert.Equal(path.Pressure, result.Pressure);
        Assert.Equal(path.Points, result.Points);
        Assert.Null(path.HandlesOut);
        Assert.Null(Curves.FitToLand(path, p => LandPaths.OnLand(p, x => x.X < 7 || x.X >= 9)));
    }
}
