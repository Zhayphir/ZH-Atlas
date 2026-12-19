using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public sealed class StampExposureTests
{
    static readonly Pt Center = new(115, 110);
    static readonly Item Stamp = new() { Kind = Kind.Stamp, Points = [Center] };
    static Item Stroke(Kind kind, float y = 110) =>
        new() { Kind = kind, Size = 60, Softness = 0, Points = [new(115, y)] };

    [Theory]
    [InlineData(false, true, 118, true)]
    [InlineData(false, false, 102, false)]
    [InlineData(true, true, 118, false)]
    [InlineData(true, false, 102, true)]
    [InlineData(true, true, 110, true)]
    [InlineData(true, false, 110, false)]
    public void ErasingDependsOnPaintOrder(bool sort, bool before, float y, bool exposed)
    {
        var erase = Stroke(Kind.Erase, y);
        var layer = new Layer { SortY = sort, Items = before ? [erase, Stamp] : [Stamp, erase] };
        Assert.Equal(exposed, MapRenderer.StampExposed(layer, Stamp, Center, true));
    }

    [Fact]
    public void MaskOrderIsChronologicalEvenWhenSorted()
    {
        var layer = new Layer { SortY = true, Items = [Stamp, Stroke(Kind.MaskHide, 118)] };
        Assert.False(MapRenderer.StampExposed(layer, Stamp, Center, true));
        layer.Items.Add(Stroke(Kind.MaskReveal, 102));
        Assert.True(MapRenderer.StampExposed(layer, Stamp, Center, true));
        layer.MaskInverted = true;
        Assert.False(MapRenderer.StampExposed(layer, Stamp, Center, true));
        layer.MaskEnabled = false;
        Assert.True(MapRenderer.StampExposed(layer, Stamp, Center, true));
    }

    [Fact]
    public void PartialAndWaterOnlyErasureRespectGround()
    {
        var layer = new Layer { Items = [Stamp, Stroke(Kind.Erase) with { Opacity = .5f },
            Stroke(Kind.Erase) with { Clip = Clip.Water }] };
        Assert.True(MapRenderer.StampExposed(layer, Stamp, Center, true));
        Assert.False(MapRenderer.StampExposed(layer, Stamp, Center, false));
        layer.Opacity = 0;
        Assert.False(MapRenderer.StampExposed(layer, Stamp, Center, true));
    }

    [Fact]
    public void StaleTargetCannotActOnItsReplacement()
    {
        var layer = new Layer { Items = [Stamp with { Size = 77 }] };
        Assert.False(MapRenderer.StampExposed(layer, Stamp, Center, true));
    }
}
