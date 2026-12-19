using System.Text.Json;
using Xunit;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public sealed class ColorPaletteTests : IDisposable
{
    readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ZHAtlasSwatches-");
    string FileName => Path.Combine(folder.FullName, "palette.json");
    ColorPalette Open() => new(FileName);
    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void PaletteStartsEmptyAndRoundTripsInCreationOrder()
    {
        var path = Path.Combine(folder.FullName, "Profil privé", "palette.json");
        var palette = new ColorPalette(path);
        Assert.Empty(palette.Colors);
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
        Assert.True(palette.Add("#FfbB22"));
        var snapshot = palette.Colors;
        Assert.True(palette.Add("#151025"));
        Assert.False(palette.Add("#ffBB22"));
        Assert.Equal("#FFBB22", Assert.Single(snapshot));
        Assert.Throws<NotSupportedException>(() => ((IList<string>)snapshot).Add("#000000"));
        Assert.Equal(new[] { "#FFBB22", "#151025" }, new ColorPalette(path).Colors);
        Assert.True(palette.Remove("#FFbb22"));
        Assert.False(palette.Remove("#ffbb22"));
        Assert.True(palette.Add("#ffbb22"));
        Assert.Equal(new[] { "#151025", "#FFBB22" }, JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(path)));
        Assert.Empty(Open().Colors);
    }

    [Fact]
    public void NoOpRefreshesWindowWithoutRewritingPalette()
    {
        var palette = Open();
        const string colors = """[ "#dDEEcc", "#000000", "#DDeecc" ]""";
        File.WriteAllText(FileName, colors);
        Assert.False(palette.Add("#DDEECC"));
        Assert.Equal(new[] { "#DDEECC", "#000000" }, palette.Colors);
        Assert.Equal(colors, File.ReadAllText(FileName));
        Assert.True(palette.Remove("#ddeeCc"));
        Assert.Equal("#000000", Assert.Single(Open().Colors));
    }

    [Fact]
    public void StaleWindowsMergeChangesWithoutResurrectingDeletedSwatches()
    {
        var first = Open();
        var second = Open();
        Assert.True(first.Add("#DD2222"));
        Assert.True(second.Add("#44EEDD"));
        Assert.True(first.Remove("#dd2222"));
        Assert.True(second.Add("#0022DD"));
        Assert.False(first.Remove("#dD2222"));
        Assert.Equal(new[] { "#44EEDD", "#0022DD" }, first.Colors);
        Assert.Equal(first.Colors, Open().Colors);
    }

    [Fact]
    public async Task ConcurrentWritersKeepBothSetsOfColors()
    {
        var palettes = new[] { Open(), Open() };
        await Task.WhenAll(palettes.Select((palette, index) => Task.Run(() =>
        {
            for (int i = 0; i < 8; i++) Assert.True(palette.Add($"#{2 * i + index:X6}"));
        })));
        Assert.Equal(Enumerable.Range(0, 16).Select(i => $"#{i:X6}"), Open().Colors.Order(StringComparer.Ordinal));
        Assert.Empty(folder.GetFiles("*.tmp"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("FF00FF")]
    [InlineData("#ABC")]
    [InlineData("#11223344")]
    [InlineData("#AAff0z")]
    [InlineData("#F3040１")]
    [InlineData("#FA0123\n")]
    public void InvalidColorIsRejectedBeforeSaving(string? hex)
    {
        var palette = Open();
        Assert.Throws<ArgumentException>(() => palette.Add(hex!));
        Assert.Throws<ArgumentException>(() => palette.Remove(hex!));
        Assert.Empty(palette.Colors);
        Assert.Empty(folder.GetFiles());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("{\"colors\": []}")]
    [InlineData("[\"#123456\",\"#123XYZ\"]")]
    [InlineData("[\"#AABBCC\"")]
    public void CorruptFileIsNeverReplacedByStaleOrPartialData(string contents)
    {
        var palette = Open();
        palette.Add("#aa44bb");
        File.WriteAllText(FileName, contents);
        Assert.Throws<InvalidDataException>(Open);
        Assert.Throws<InvalidDataException>(() => palette.Add("#FFFFFF"));
        Assert.Throws<InvalidDataException>(() => palette.Remove("#AA44BB"));
        Assert.Equal(contents, File.ReadAllText(FileName));
        Assert.Equal("#AA44BB", Assert.Single(palette.Colors));
    }

    [Fact]
    public void BlockedRenameLeavesBothCommittedSnapshotsIntact()
    {
        var palette = Open();
        palette.Add("#123456");
        // Windows denies renaming a file that an external reader opened without FileShare.Delete.
        using (var held = File.OpenRead(FileName))
        {
            var error = Record.Exception(() => palette.Add("#EEDD00"));
            Assert.True(error is UnauthorizedAccessException or IOException, error?.Message);
            Assert.Equal("#123456", Assert.Single(palette.Colors));
            Assert.Equal("#123456", Assert.Single(Open().Colors));
            Assert.Empty(folder.GetFiles("*.tmp"));
        }
        Assert.True(palette.Add("#EEDD00"));
        Assert.Equal(new[] { "#123456", "#EEDD00" }, Open().Colors);
    }
}
