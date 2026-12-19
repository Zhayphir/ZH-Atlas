using System.Text;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class SvgTests
{
    static byte[] Render(string xml) => SafeSvg.Rasterize(Encoding.UTF8.GetBytes(xml));

    [Fact]
    public void ImportedSvgIsPersistedOnlyAsPngAndDeduplicated()
    {
        var folder = Directory.CreateTempSubdirectory("zh-svg-");
        string svg = Path.Combine(folder.FullName, "mountain.SVG");
        string pack = Path.Combine(folder.FullName, "private.zhpack");
        try
        {
            File.WriteAllText(svg, "<svg viewBox='0 0 64 64'><path d='M0 64L32 0L64 64Z'/></svg>");
            Map draft = new();
            string id = AtlasFile.Import(draft, svg);
            Assert.Equal(id, AtlasFile.Import(draft, svg));
            Assert.Single(draft.Assets);
            Assert.Equal("mountain", draft.AssetNames[id]);
            AtlasFile.SavePack(pack, draft);
            Map copy = new();
            Assert.Equal(1, AtlasFile.LoadPack(pack, copy));
            Assert.Equal(draft.Assets[id], copy.Assets[id]);
            Assert.Equal(137, copy.Assets[id][0]);
            File.WriteAllText(svg, "<svg viewBox='0 0 64 64'><script/></svg>");
            Assert.Throws<InvalidDataException>(() => AtlasFile.Import(copy, svg));
            Assert.Single(copy.Assets);
        }
        finally
        {
            File.Delete(svg);
            File.Delete(pack);
            folder.Delete();
        }
    }

    [Fact]
    public void PassiveGeometryAndViewBoxProduceATransparentPng()
    {
        const string content = """
            <?xml version="1.0" encoding="utf-8"?>
            <svg xmlns="http://www.w3.org/2000/svg" width="120px" height="80" viewBox="10 20 40 40">
              <!-- Painted geometry, in document order -->
              <g fill="#f04">
                <rect x="10" y="20" width="40" height="40" rx="2"/>
                <circle cx="30" cy="40" r="8" fill="#1248ac"/>
              </g>
            </svg>
            """;
        byte[] png = Render(content);
        Assert.True(png.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
        using var image = SKBitmap.Decode(png);
        Assert.Equal(120, image.Width);
        Assert.Equal(80, image.Height);
        Assert.Equal(0, image.GetPixel(1, 40).Alpha);
        Assert.Equal(new SKColor(255, 0, 68), image.GetPixel(30, 40));
        Assert.Equal(new SKColor(18, 72, 172), image.GetPixel(60, 40));
        Assert.Equal(png, Render(content));
    }

    [Fact]
    public void PathsLinesAndPolygonsRenderWithInheritedStyles()
    {
        var data = Render("""
            <svg viewBox="0,0,100,100">
              <g stroke="red" stroke-linecap="round" stroke-linejoin="round" stroke-width="4">
                <line x1="1" x2="99" y1="5" y2="5" />
                <path d="M10 15H90V80H10z M40 40 L60 40 60 60 40 60Z" fill="blue" fill-rule="evenodd"/>
                <polygon points="2 90, 20 90, 11 99" />
                <polyline fill="none" points="80 90, 90 98, 99 90" />
                <path d="M30 92q5 -8 10 0c5 -3 10 -3 15 0" fill="none"/>
                <ellipse cx="65" cy="93" rx="8" ry="5" stroke="none" fill="green" opacity=".5"/>
              </g>
            </svg>
            """);
        using var image = SKBitmap.Decode(data);
        Assert.Equal(100, image.Width);
        Assert.Equal(SKColors.Red, image.GetPixel(50, 5));
        Assert.Equal(SKColors.Blue, image.GetPixel(25, 25));
        Assert.Equal(0, image.GetPixel(50, 50).Alpha);
        Assert.InRange((int)image.GetPixel(65, 93).Alpha, 127, 128);
    }

    [Theory]
    [InlineData("<script/>")]
    [InlineData("<rect width='5' height='5' onclick='test()'/>")]
    [InlineData("<image href='https://example.invalid/icon'/>")]
    [InlineData("<use href='#shape'/>")]
    [InlineData("<image href='data:image/png;base64,AA=='/>")]
    [InlineData("<foreignObject/>")]
    [InlineData("<style/>")]
    [InlineData("<path style='stroke:red' d='M0 0L2 2'/>")]
    [InlineData("<path fill='url(#grad)' d='M0 0L2 2'/>")]
    [InlineData("<path d='M -0.1 0 L 1e70 2'/>")]
    [InlineData("<path d='M0 0L0 0 invalid'/>")]
    [InlineData("<circle r='NaN'/>")]
    [InlineData("<circle r='2' opacity='2'/>")]
    [InlineData("<circle r='100000'/>")]
    [InlineData("<circle r='3' xmlns='urn:foreign'/>")]
    [InlineData("<g xmlns:p='urn:foreign'><p:circle r='3'/></g>")]
    [InlineData("<g><animate/></g>")]
    [InlineData("<svg width='1' height='1'/>")]
    [InlineData("<polygon points='1 2 3 4 5'/>")]
    [InlineData("<?xml-stylesheet type='text/css' href='test.css'?>")]
    public void RefusesTheEntireDocumentIfOneNodeIsForbidden(string node)
    {
        Assert.Throws<InvalidDataException>(() => Render($"<svg width='10' height='10'><circle r='3'/>{node}</svg>"));
    }

    [Theory]
    [InlineData("<!DOCTYPE svg><svg viewBox='0 0 50 50'><circle r='3'/></svg>")]
    [InlineData("<!DOCTYPE svg [<!ENTITY x '20'>]><svg viewBox='0 0 50 50'><circle r='&x;'/></svg>")]
    [InlineData("<svg width='-1' height='100'><circle r='2'/></svg>")]
    [InlineData("<svg width='4096' height='4096'><circle r='2'/></svg>")]
    [InlineData("<svg viewBox='0 0 0 50'><circle r='3'/></svg>")]
    [InlineData("<svg viewBox='0 0 100 100'></svg>")]
    [InlineData("<svg width='10' height='10'><circle r='1' cx='60'/></svg>")]
    [InlineData("<svg width='10' height='10'><rect></svg>")]
    public void InvalidDocumentsAreRejected(string xml)
    {
        Assert.Throws<InvalidDataException>(() => Render(xml));
    }

    [Fact]
    public void SizeDepthAndNodeBudgetsAreEnforced()
    {
        Assert.Throws<InvalidDataException>(() => SafeSvg.Rasterize(new byte[SafeSvg.MaxBytes + 1]));
        var groups = string.Concat(Enumerable.Repeat("<g>", 26)) + "<circle r='2'/>" +
            string.Concat(Enumerable.Repeat("</g>", 26));
        Assert.Throws<InvalidDataException>(() => Render($"<svg width='100' height='100'>{groups}</svg>"));
        var shapes = string.Concat(Enumerable.Repeat("<circle r='2'/>", 2050));
        Assert.Throws<InvalidDataException>(() => Render($"<svg width='100' height='100'>{shapes}</svg>"));
    }
}
