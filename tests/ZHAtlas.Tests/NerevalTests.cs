using SkiaSharp;
using Xunit;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

namespace ZHAtlas.Tests;

// Offline illustration and regression fixture. Never added to the Windows payload.
public sealed class NerevalTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
    static readonly string Library = Path.Combine(Root, "assets", "stamps");

    [Fact]
    public void FourCollectionsRemainEditableAboveTheGround()
    {
        var map = Nereval();
        var session = new Session();
        session.Open(map);
        Assert.True(session.Paint(new Item
        {
            Kind = Kind.Paint,
            Asset = "lava",
            Size = 120,
            Clip = Clip.Land,
            Points = [new(465, 775), new(920, 614), new(1280, 430)]
        }));
        Assert.All(session.Document.Layers.Skip(2), l => Assert.DoesNotContain(l.Items, i => i.Kind == Kind.Paint));
        session.Undo();
        map = session.Document;
        var stamps = map.Layers.SelectMany(l => l.Items).Where(i => i.Kind == Kind.Stamp).Select(i => i.Asset).ToHashSet();
        var packs = BuiltInPacks.Read(Path.Combine(Root, "assets"));
        foreach (var id in new[] { "maritime-fleet", "regional-bastions", "dark-sites", "regional-biomes" })
            Assert.True(packs.Single(p => p.Id == id).Stamps.Count(stamps.Contains) >= 4);
        var folder = Directory.CreateTempSubdirectory("Nereval-");
        try
        {
            var file = Path.Combine(folder.FullName, "Nereval.zhatlas");
            var thumbnail = Render(map, 450);
            AtlasFile.Save(file, map, thumbnail);
            var copy = AtlasFile.Load(file, Library);
            Assert.Equal(thumbnail, Render(copy, 450));
            if (Environment.GetEnvironmentVariable("ZHATLAS_DEMO") == "1")
            {
                string output = Directory.CreateDirectory(Path.Combine(Root, "artifacts", "Nereval-" + Guid.NewGuid().ToString("N")[..8])).FullName;
                File.Copy(file, Path.Combine(output, "Nereval.zhatlas"));
                File.WriteAllBytes(Path.Combine(output, "Nereval.png"), Render(copy, 2700));
                File.WriteAllBytes(Path.Combine(output, "preview.png"), Render(copy, 1200));
            }
        }
        finally { folder.Delete(true); }
    }

    static byte[] Render(Map map, int width)
    {
        using var renderer = new MapRenderer(Library);
        using var bitmap = new SKBitmap(width, width * 2 / 3);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.Scale(width / 1800f);
        renderer.Draw(canvas, WorldAtlas.Project(map, false));
        canvas.Flush();
        using var bytes = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return bytes.ToArray();
    }

    static Map Nereval()
    {
        Layer layer = new() { Name = "Archipel" };
        Map map = new()
        {
            Width = 1800,
            Height = 1200,
            Name = "Les passes de Néréval",
            Seed = 6819,
            Land = "grass",
            Ocean = "ocean",
            Coast = 1.35f,
            Vignette = .27f,
            Saturation = 1.07f,
            Grid = GridKind.None,
            Unit = "km",
            Cell = 125,
            UnitsPerCell = 20,
            Layers = [layer]
        };
        void Next(string name, bool sort = false) => map.Layers.Add(layer = new() { Name = name, SortY = sort });
        void Island(params Pt[] points) => layer.Items.Add(new Item { Kind = Kind.Land, Size = 0, Points = points, Roughness = .96f });
        void Ground(string id, float size, float opacity, params Pt[] points) => layer.Items.Add(new Item
        {
            Kind = Kind.Paint,
            Asset = id,
            Size = size,
            Opacity = opacity,
            Points = points,
            Clip = Clip.Land,
            Softness = .71f
        });
        void Pathway(Kind kind, string color, float size, params Pt[] points) =>
            layer.Items.Add(new Item
            {
                Kind = kind,
                Color = color,
                Size = size,
                Points = points,
                Dashed = kind == Kind.Line,
                Outline = kind != Kind.Line,
                Shadow = false,
                Opacity = kind == Kind.Line ? .7f : 1
            });
        void Mark(string id, int x, int y, float size) => layer.Items.Add(new Item
        {
            Kind = Kind.Stamp,
            Asset = "zh-" + id,
            Points = [new(x, y)],
            Size = size,
            Outline = false
        });
        void Label(string text, int x, int y, int size, bool water = false, float spacing = .055f, bool italic = false) =>
            layer.Items.Add(new Item
            {
                Kind = Kind.Text,
                Text = text,
                Points = [new(x, y)],
                Size = size,
                Font = "Georgia",
                Color = water ? "#FFF0BE" : "#34241B",
                Shadow = water,
                Outline = !water,
                Tracking = spacing,
                Italic = italic,
                Bold = size >= 32
            });

        Island(new(337, 593), new(297, 514), new(390, 438), new(506, 482), new(504, 370), new(604, 367),
            new(668, 245), new(839, 226), new(938, 107), new(1025, 146), new(1130, 99), new(1209, 165),
            new(1288, 135), new(1265, 278), new(1340, 319), new(1447, 279), new(1480, 362),
            new(1430, 440), new(1545, 507), new(1480, 560), new(1574, 633), new(1477, 744),
            new(1335, 744), new(1241, 810), new(1228, 730), new(1158, 727), new(1191, 635),
            new(1090, 616), new(973, 680), new(985, 756), new(866, 764), new(823, 832),
            new(716, 824), new(675, 938), new(590, 879), new(508, 971), new(401, 904), new(426, 814),
            new(284, 829), new(226, 738), new(277, 668), new(390, 691), new(438, 595));
        Island(new(125, 885), new(188, 864), new(242, 940), new(206, 1002), new(75, 981));
        Island(new(1265, 974), new(1407, 920), new(1462, 957), new(1481, 910), new(1604, 923), new(1689, 870),
            new(1722, 1017), new(1597, 1097), new(1448, 1053), new(1379, 1108), new(1315, 1060));
        Island(new(1540, 180), new(1642, 108), new(1714, 153), new(1699, 241), new(1619, 270));
        Island(new(1108, 816), new(1148, 796), new(1175, 842), new(1125, 873));
        Next("Matières");
        Ground("forest", 280, .82f, new(324, 722), new(663, 468), new(922, 384));
        Ground("earth", 270, .74f, new(1040, 188), new(1280, 480), new(1465, 619));
        Ground("rock", 193, .9f, new(738, 296), new(1049, 357), new(1200, 266));
        Ground("snow", 113, .92f, new(773, 243), new(1011, 224), new(1129, 312));
        Ground("sand", 134, .76f, new(374, 894), new(801, 751), new(1042, 611));
        Ground("volcano", 290, .91f, new(1314, 1053), new(1642, 947));
        Ground("lava", 100, .80f, new(1390, 994), new(1530, 988));
        Next("Passes et chemins");
        Pathway(Kind.River, "#55A0AF", 12, new(844, 340), new(770, 402), new(788, 505), new(858, 572), new(823, 637), new(943, 684), new(976, 713));
        Pathway(Kind.Road, "#D3AA6C", 7, new(468, 780), new(597, 701), new(643, 614), new(783, 589), new(902, 537), new(1105, 530), new(1318, 600));
        Pathway(Kind.Road, "#D3AA6C", 5, new(666, 610), new(602, 531), new(650, 443), new(584, 402));
        Pathway(Kind.Road, "#D3AA6C", 5, new(791, 595), new(795, 661), new(725, 696), new(763, 769));
        Pathway(Kind.Line, "#FFF0BE", 4, new(830, 772), new(934, 920), new(1190, 995), new(1314, 998));
        Pathway(Kind.Line, "#FFF0BE", 4, new(937, 920), new(877, 1036), new(661, 1078), new(403, 1043), new(216, 965));
        Next("Vallées et futaies", true);
        foreach (var (x, y, w) in new (int, int, int)[] { (686, 301, 163), (773, 245, 189), (920, 205, 175), (1026, 217, 195), (1131, 269, 185), (979, 299, 182), (1236, 369, 155) })
            Mark("peak", x, y, w);
        Mark("alpine-valley", 855, 322, 176); Mark("waterfall", 779, 418, 126); Mark("ravine", 995, 470, 156);
        Mark("hot-springs", 1060, 355, 92); Mark("coastal-bluff", 363, 522, 126); Mark("redwoods", 492, 550, 131);
        Mark("birches", 593, 483, 115); Mark("cherry-grove", 606, 748, 107); Mark("mangroves", 326, 754, 123);
        Mark("heather-moor", 1343, 406, 138); Mark("karst", 1404, 507, 131); Mark("birches", 922, 616, 98);
        Mark("forest", 556, 613, 110); Mark("forest", 727, 495, 74); Mark("forest", 508, 672, 76); Mark("forest", 1204, 501, 96);
        Mark("coastal-bluff", 1474, 684, 99); Mark("cherry-grove", 1631, 182, 143);
        Next("Bastions", true);
        Mark("ring-citadel", 655, 578, 184); Mark("skybridge", 847, 573, 95); Mark("palace-fort", 1111, 506, 146);
        Mark("signal-tower", 474, 769, 95); Mark("mountain-gate", 606, 380, 123); Mark("peak-trail", 1193, 190, 99); Mark("star-fort", 1324, 582, 159);
        Mark("timber-watch", 1258, 723, 71); Mark("fallen-keep", 157, 928, 127);
        Next("Les îles de cendre", true);
        Mark("crimson-rift", 1449, 975, 163); Mark("chained-spire", 1653, 937, 97);
        Mark("necropolis", 1551, 999, 180); Mark("giant-ribs", 1342, 1020, 96); Mark("void-stones", 1653, 1050, 72);
        Next("Havres et armada", true);
        Mark("port", 763, 764, 147); Mark("quay-crane", 687, 814, 77); Mark("harbor-chain", 1006, 710, 88);
        Mark("beacon-brazier", 1143, 818, 68); Mark("cog", 934, 877, 126); Mark("dhow", 1093, 980, 98);
        Mark("junk", 733, 1040, 134); Mark("skiff", 1016, 778, 71); Mark("shipwreck", 255, 998, 94); Mark("galley", 1578, 383, 124);
        Next("Toponymie");
        Label("LES PASSES DE", 302, 108, 23, true, .28f);
        Label("NÉRÉVAL", 302, 184, 86, true, .075f);
        Label("Archipel du Ponant", 302, 264, 30, true, .06f, true);
        Label("Fort-Sureau", 661, 683, 29); Label("La Vigie", 475, 840, 26); Label("Valtraverse", 1100, 594, 29);
        Label("Pointe d’Or", 1324, 666, 24); Label("Havre d’Été", 776, 891, 26, true);
        Label("LES CENDRIÈRES", 1495, 1139, 30, true, .16f); Label("Îlot de la Soie", 1626, 298, 24, true, .04f, true);
        Label("Détroit des lanternes", 1032, 1101, 32, true, .1f, true); Label("La Frange", 163, 1054, 23, true, .04f, true);
        Mark("compass", 142, 473, 190);
        return map;
    }
}
