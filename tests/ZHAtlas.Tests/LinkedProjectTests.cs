using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

public class LinkedProjectTests
{
    static Map Project()
    {
        Item start = new()
        {
            Kind = Kind.Border, Clip = Clip.Land, Smooth = false, Style = PathStyle.Frontier,
            Points = [new(30, 20), new(150, 20), new(150, 120)]
        };
        var closing = start with { Id = Guid.NewGuid(), Points = [new(150, 120), new(30, 120), new(30, 20)] };
        Item region = new()
        {
            Kind = Kind.Region, Style = PathStyle.Province, Clip = Clip.Land, Smooth = false,
            Points = [new(30, 20), new(150, 20), new(150, 120), new(30, 120)],
            BorderIds = [closing.Id, start.Id], FillOpacity = .35f, Outline = false
        };
        return new Map
        {
            Width = 240, Height = 160,
            // Parent borders may be on a later layer and in a different order to BorderIds.
            Layers = [new() { Name = "Provinces", Items = [region] }, new() { Name = "Frontières", Items = [start, closing] }]
        };
    }

    static Item Province(Map m) => m.Layers[0].Items[0];
    static bool Public(Map m, Guid id) => WorldAtlas.Project(m, true).Layers.SelectMany(l => l.Items).Any(i => i.Id == id);

    sealed class Archive : IDisposable
    {
        readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ZHAtlas-Linked-");
        public string FileName => Path.Combine(folder.FullName, "territoires.zhatlas");
        public void Dispose() => folder.Delete(true);
        public void Save(Map map)
        {
            using var image = new SKBitmap(4, 4);
            image.Erase(SKColors.Olive);
            using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            AtlasFile.Save(FileName, map, encoded.ToArray());
        }

        // Simulate a structurally invalid archive that passes the outer integrity check.
        public void Substitute(Layer layer, int index, Item altered)
        {
            using var zip = ZipFile.Open(FileName, ZipArchiveMode.Update);
            JsonNode Read(string path)
            {
                using var source = zip.GetEntry(path)!.Open();
                return JsonNode.Parse(source)!;
            }
            byte[] Replace(string path, JsonNode body)
            {
                zip.GetEntry(path)!.Delete();
                using var output = zip.CreateEntry(path).Open();
                byte[] data = JsonSerializer.SerializeToUtf8Bytes(body);
                output.Write(data);
                return data;
            }
            string key = $"layers/{layer.Id:N}.json";
            var obj = Read(key);
            obj["Items"]![index] = JsonSerializer.SerializeToNode(altered);
            var bytes = Replace(key, obj);
            var manifest = Read("manifest.json");
            manifest["Sha256"]![key] = Convert.ToHexStringLower(SHA256.HashData(bytes));
            Replace("manifest.json", manifest);
        }
    }

    [Fact]
    public void RoundtripPreservesTheClosingBorderOrderFrozenRegionAndThreeBridgeStates()
    {
        var map = Project();
        var region = Province(map);
        map.Layers[0].Items.Add(region with { Id = Guid.NewGuid(), Detached = true, BorderIds = null });
        Item road = new() { Kind = Kind.Road, Points = [new(10, 75), new(185, 75)] };
        map.Layers.Add(new Layer
        {
            Items = [road,
                road with { Id = Guid.NewGuid(), AutoBridge = true },
                road with { Id = Guid.NewGuid(), AutoBridge = false, Style = PathStyle.Railway },
                road with { Id = Guid.NewGuid(), Clip = Clip.Land },
                road with { Id = Guid.NewGuid(), Style = PathStyle.Cobbles },
                road with { Id = Guid.NewGuid(), Dashed = true, AutoBridge = true }]
        });
        using var archive = new Archive();
        archive.Save(map);
        var copy = AtlasFile.Load(archive.FileName);
        Assert.Equal(new[] { copy.Layers[1].Items[1].Id, copy.Layers[1].Items[0].Id }, Province(copy).BorderIds);
        Assert.False(Province(copy).Detached);
        Assert.Equal(region.Points, Province(copy).Points);
        Assert.True(copy.Layers[0].Items[1].Detached);
        Assert.Null(copy.Layers[0].Items[1].BorderIds);
        var roads = copy.Layers[2].Items;
        Assert.Equal(new bool?[] { null, true, false, null, null, true }, roads.Select(i => i.AutoBridge));
        Assert.Equal([false, true, false, true, true, false], roads.Select(i => i.HasBridges));
        using var zip = ZipFile.OpenRead(archive.FileName);
        using var stream = zip.GetEntry($"layers/{map.Layers[2].Id:N}.json")!.Open();
        var items = JsonNode.Parse(stream)!["Items"]!.AsArray();
        Assert.False(items[0]!.AsObject().ContainsKey("AutoBridge"));
        Assert.False(items[0]!.AsObject().ContainsKey("Detached"));
        Assert.False(items[0]!.AsObject().ContainsKey("BorderIds"));
        Assert.All(items, i => Assert.False(i!.AsObject().ContainsKey("HasBridges")));
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("zero-id")]
    [InlineData("self")]
    [InlineData("duplicate")]
    [InlineData("linked-frozen")]
    [InlineData("invalid-bridge")]
    [InlineData("linked-road")]
    [InlineData("detached-road")]
    [InlineData("missing")]
    [InlineData("wrong-kind")]
    public void InvalidArchiveIsRejectedEvenAfterRecomputingItsDigest(string scenario)
    {
        var map = Project();
        var layer = map.Layers[0];
        var region = Province(map);
        var road = new Item { Kind = Kind.Road, Points = [new(11, 41), new(50, 85)] };
        layer.Items.Add(road);
        var broken = scenario switch
        {
            "empty" => region with { BorderIds = [] },
            "zero-id" => region with { BorderIds = [Guid.Empty] },
            "self" => region with { BorderIds = [region.Id] },
            "duplicate" => region with { BorderIds = [region.BorderIds![0], region.BorderIds[0]] },
            "linked-frozen" => region with { Detached = true },
            "invalid-bridge" => region with { AutoBridge = false },
            "linked-road" => road with { BorderIds = region.BorderIds },
            "detached-road" => road with { Detached = true },
            "missing" => region with { BorderIds = [region.BorderIds![0], Guid.NewGuid()] },
            "wrong-kind" => region with { BorderIds = [region.BorderIds![0], road.Id] },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        using var archive = new Archive();
        archive.Save(map);
        archive.Substitute(layer, broken.Id == region.Id ? 0 : 1, broken);
        var error = Assert.Throws<InvalidDataException>(() => AtlasFile.Load(archive.FileName));
        Assert.DoesNotContain("Integrity failure", error.Message);
    }

    [Fact]
    public void MaximumLinkCountIsAcceptedButOneMoreExistingBorderIsRejected()
    {
        var map = Project();
        var borders = map.Layers[1].Items;
        while (borders.Count < 2049) borders.Add(borders[0] with { Id = Guid.NewGuid() });
        var ids = borders.Select(b => b.Id).Reverse().ToArray();
        var region = Province(map) with { BorderIds = ids[..2048] };
        map.Layers[0].Items[0] = region;
        using var archive = new Archive();
        archive.Save(map);
        Assert.Equal(region.BorderIds, Province(AtlasFile.Load(archive.FileName)).BorderIds);
        archive.Substitute(map.Layers[0], 0, region with { BorderIds = ids });
        var error = Assert.Throws<InvalidDataException>(() => AtlasFile.Load(archive.FileName));
        Assert.DoesNotContain("Integrity failure", error.Message);
    }

    [Fact]
    public void RejectedSaveKeepsThePreviousValidProject()
    {
        using var archive = new Archive();
        var map = Project();
        archive.Save(map);
        var bytes = File.ReadAllBytes(archive.FileName);
        map.Layers[0].Items[0] = Province(map) with { Detached = true };
        Assert.Throws<InvalidDataException>(() => archive.Save(map));
        Assert.Equal(bytes, File.ReadAllBytes(archive.FileName));
        Assert.NotNull(Province(AtlasFile.Load(archive.FileName)).BorderIds);
    }

    [Theory]
    [InlineData("public")]
    [InlineData("secret-border")]
    [InlineData("secret-layer")]
    [InlineData("secret-subject")]
    [InlineData("future-subject")]
    [InlineData("fog")]
    [InlineData("missing")]
    [InlineData("wrong-kind")]
    public void EveryParentMustBePublicBeforeRevealingOrCopyingTheTerritory(string scenario)
    {
        var map = Project();
        var layer = map.Layers[1];
        var contributor = layer.Items[0];
        var region = Province(map);
        bool restricted = scenario != "public";
        switch (scenario)
        {
            case "secret-border": layer.Items[0] = contributor with { Secret = true }; break;
            case "secret-layer": layer.Secret = true; break;
            case "missing": layer.Items.RemoveAt(0); break;
            case "wrong-kind": layer.Items[0] = contributor with { Kind = Kind.Line, Style = PathStyle.Classic }; break;
            case "secret-subject" or "future-subject" or "fog":
                map.World.Add(new("Empire", "Province", "", new(55, 55), scenario == "secret-subject", 12));
                map.Campaign.Subjects[contributor.Id] = 0;
                if (scenario == "future-subject") map.Campaign.Year = 11;
                if (scenario == "fog") map.Campaign.Fog.Add(new([new(40, 40), new(70, 40), new(70, 70), new(40, 70)]));
                break;
        }
        Assert.Equal(restricted, WorldAtlas.Restricted(map, region));
        Assert.Equal(!restricted, Public(map, region.Id));
        var session = new Session();
        session.Open(map);
        session.Current = 0;
        var independent = session.Independent(region);
        Assert.Null(independent.BorderIds);
        Assert.True(independent.Detached);
        Assert.Equal(restricted, independent.Secret);
        session.Select([region]);
        session.Copy();
        session.Paste();
        var pasted = Assert.Single(session.Selection);
        Assert.NotEqual(region.Id, pasted.Id);
        Assert.True(pasted.Detached);
        Assert.Null(pasted.BorderIds);
        Assert.Equal(restricted, pasted.Secret);
        Assert.Equal(!restricted, Public(session.Document, pasted.Id));
        Assert.Equal(2, region.BorderIds!.Length);
        Assert.False(region.Secret);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void DeleteFreezesCurrentGeometryAndDisclosureAcrossLayersAndUndoRestoresLinks(bool hiddenClosing, bool hiddenOther)
    {
        var map = Project();
        var borders = map.Layers[1].Items;
        borders[0] = borders[0] with { Secret = hiddenOther };
        borders[1] = borders[1] with { Secret = hiddenClosing };
        var original = Province(map);
        var unrelated = original with { Id = Guid.NewGuid(), BorderIds = [borders[0].Id] };
        map.Layers[0].Items.Add(unrelated);
        var session = new Session();
        session.Open(map);
        session.Select([borders[1]]);
        session.Delete();
        var frozen = Province(session.Document);
        Assert.True(frozen.Detached);
        Assert.Null(frozen.BorderIds);
        Assert.Equal(original.Id, frozen.Id);
        Assert.Equal(original.Points, frozen.Points);
        Assert.Equal(hiddenClosing || hiddenOther, frozen.Secret);
        Assert.Equal(!frozen.Secret, Public(session.Document, frozen.Id));
        Assert.Same(unrelated, session.Document.Layers[0].Items[1]);
        Assert.Single(session.Layer.Items);
        Assert.Equal(1, session.UndoCount);
        using var archive = new Archive();
        archive.Save(session.Document);
        var reloaded = AtlasFile.Load(archive.FileName);
        Assert.True(Province(reloaded).Detached);
        Assert.Equal(!frozen.Secret, Public(reloaded, frozen.Id));
        session.Undo();
        Assert.Same(original, Province(session.Document));
        Assert.Equal(2, session.Layer.Items.Count);
        Assert.False(Province(session.Document).Detached);
        Assert.Equal(session.Layer.Items[1].Id, original.BorderIds![0]);
        Assert.Equal(!frozen.Secret, Public(session.Document, original.Id));
        session.Redo();
        Assert.Same(frozen, Province(session.Document));
        Assert.Single(session.Layer.Items);
    }

    [Fact]
    public void ABorderProtectedByLoreCannotLeakThroughAnIndependentCopyOrAFrozenProvince()
    {
        var map = Project();
        var contributor = map.Layers[1].Items[0];
        map.World.Add(new("Poste", "Nom privé", "", new(43, 43), false, 1));
        map.Campaign.Subjects[contributor.Id] = 0;
        map.Campaign.Fog.Add(new([new(20, 20), new(90, 20), new(90, 90), new(20, 90)]));
        var session = new Session();
        session.Open(map);
        session.Current = 0;
        var copy = session.Independent(Province(map)) with { Id = Guid.NewGuid() };
        session.Current = 1;
        session.Select([contributor]);
        session.Delete();
        var frozen = Province(session.Document);
        Assert.True(frozen.Secret);
        Assert.True(copy.Secret);
        Assert.Null(frozen.BorderIds);
        Assert.Null(copy.BorderIds);
        var publishedView = session.Document.Copy();
        publishedView.Layers[0].Items.Add(copy);
        publishedView.Campaign.Fog.Clear();
        publishedView.Campaign.Subjects.Clear();
        publishedView.World.Clear();
        Assert.False(Public(publishedView, frozen.Id));
        Assert.False(Public(publishedView, copy.Id));
        Assert.True(Public(publishedView, publishedView.Layers[1].Items[0].Id));
    }

    [Fact]
    public void AdaptTopologyCommitsAllAffectedLayersTogetherOrPreservesUndoAndRedo()
    {
        var map = new Map { Width = 200, Height = 120 };
        Item cut = new() { Kind = Kind.Border, Clip = Clip.Land, Smooth = false, Points = [new(37, 0), new(37, 119)] };
        var initial = Assert.Single(BorderRegions.Find(map.Width, map.Height, _ => true, [], cut));
        var province = new Item { Kind = Kind.Region, Clip = Clip.Land, BorderIds = [cut.Id], Smooth = false, Points = initial };
        map.Layers[0].Items.Add(province);
        map.Layers.Add(new Layer { Items = [cut] });
        var session = new Session();
        session.Open(map);
        session.PlacementAllowed = item => item.Kind == Kind.Border;
        int changes = 0;
        session.Changed += () => changes++;
        session.AdaptTopology = edits =>
        {
            var edit = Assert.Single(edits);
            var layer = session.Document.Layers[0];
            var area = layer.Items[0];
            var rings = RegionLinks.Rebuild(map.Width, map.Height, _ => true, [], edit.Value, [area], edit.Original);
            if (rings == null) return false;
            edits.Add(new(layer, 0, area with { Points = rings[0] }));
            return true;
        };
        session.Select([cut]);
        Assert.True(session.PrepareMove().Apply(new(114, 0)));
        var expanded = Province(session.Document);
        Assert.True(WorldAtlas.Inside(new(148, 60), expanded.Points));
        Assert.Equal(new Pt(151, 0), session.Layer.Items[0].Points[0]);
        Assert.Equal(1, session.UndoCount);
        Assert.Equal(1, changes);
        session.Undo();
        Assert.Same(province, Province(session.Document));
        Assert.Same(cut, session.Layer.Items[0]);
        session.Select([cut]);
        Assert.False(session.PrepareMove().Apply(new(16, 25)));
        session.Document.Layers[0].Locked = true;
        Assert.False(session.PrepareMove().Apply(new(8, 0)));
        session.Document.Layers[0].Locked = false;
        Assert.Equal(0, session.UndoCount);
        Assert.Equal(1, session.RedoCount);
        Assert.Equal(2, changes);
        Assert.Same(province, Province(session.Document));
        Assert.Same(cut, session.Layer.Items[0]);
        session.Redo();
        Assert.Same(expanded, Province(session.Document));
        Assert.Equal(new Pt(151, 0), session.Layer.Items[0].Points[0]);
        Assert.Equal(3, changes);
    }
}
