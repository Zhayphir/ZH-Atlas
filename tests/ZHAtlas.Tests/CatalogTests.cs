using System.Security.Cryptography;
using System.Text.Json;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Rendering;

namespace ZHAtlas.Tests;

public class CatalogTests
{
    static string Art()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "ZHAtlas.sln"))) root = root.Parent;
        return Path.Combine(root!.FullName, "assets");
    }

    [Fact]
    public void EveryShippedStampHasAUniqueDecodedImageAndALicense()
    {
        var folder = Art();
        HashSet<string> ids = [];
        HashSet<string> pixels = [];
        foreach (string catalog in Directory.GetFiles(folder, "*.json"))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(catalog));
            foreach (var entry in document.RootElement.EnumerateArray())
            {
                if (!entry.TryGetProperty("path", out var path) || !path.GetString()!.StartsWith("stamps/")) continue;
                string id = entry.GetProperty("id").GetString()!;
                Assert.True(ids.Add(id), id);
                Assert.Equal($"stamps/{id}.png", path.GetString());
                Assert.True(entry.GetProperty("redistributionAllowed").GetBoolean());
                Assert.True(entry.GetProperty("commercialUseAllowed").GetBoolean());
                foreach (string key in new[] { "author", "license", "source", "collection", "name", "nameFr" })
                    Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty(key).GetString()));
                using var image = SKBitmap.Decode(Path.Combine(folder, path.GetString()!));
                Assert.NotNull(image);
                Assert.True(pixels.Add(Convert.ToHexString(SHA256.HashData(image.GetPixelSpan()))), id);
            }
        }
        Assert.Equal(Directory.GetFiles(Path.Combine(folder, "stamps"), "*.png").Length, ids.Count);
        Assert.True(ids.Count + MapRenderer.Textures.Length >= 250);
    }

    [Fact]
    public void StampColorAdjustmentsAreLocal()
    {
        using var renderer = new MapRenderer(Path.Combine(Art(), "stamps"));
        var map = new Map { Width = 380, Height = 200 };
        var layer = map.Layers[0];
        layer.Items.Add(new() { Kind = Kind.Stamp, Asset = "zh-fir", Size = 120, Points = [new(84, 90)] });
        layer.Items.Add(new() { Kind = Kind.Stamp, Asset = "zh-fir", Size = 120, Points = [new(284, 90)] });
        using var image = new SKBitmap(map.Width, map.Height);
        using var canvas = new SKCanvas(image);
        renderer.Draw(canvas, map);
        var old = image.Pixels;
        layer.Items[0] = layer.Items[0] with { Contrast = 1.3f, Hue = 120, Saturation = .9f, Brightness = .8f };
        renderer.Draw(canvas, map);
        var current = image.Pixels;
        int changed = 0;
        for (int i = 0; i < old.Length; i++) if (old[i] != current[i]) { changed++; Assert.True(i % map.Width < 190); }
        Assert.True(changed > 500);
    }
}
