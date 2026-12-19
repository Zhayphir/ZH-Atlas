namespace ZHAtlas.App;

sealed partial class Studio
{
    // Exercises the actual inspector commands. Only writes into the isolated validation folder.
    async Task ValidateRoutes(string folder, Func<string, Task> capture)
    {
        string FileAt(string name) => Path.Combine(folder, name);
        var sample = new Map
        {
            Name = "Les Marches d’Orval",
            Width = 1800,
            Height = 1200,
            Vignette = .28f,
            Seed = 839,
            Coast = 1.28f,
            Saturation = 1.05f
        };
        Layer ground = sample.Layers[0];
        ground.Name = "Littoral";
        void Island(params Pt[] points) => ground.Items.Add(new Item { Kind = Kind.Land, Points = points, Size = 0, Roughness = .97f });
        Island(new(35, 712), new(125, 545), new(100, 439), new(326, 354), new(457, 242), new(621, 274),
            new(700, 102), new(897, 37), new(1045, 93), new(1135, 71), new(1267, 171), new(1480, 169),
            new(1610, 254), new(1590, 345), new(1745, 472), new(1670, 609), new(1682, 766), new(1524, 818),
            new(1449, 960), new(1228, 1022), new(1082, 1119), new(940, 1042), new(862, 1068), new(803, 974),
            new(700, 995), new(530, 944), new(467, 860), new(302, 915), new(239, 783), new(141, 800));
        Island(new(1552, 1066), new(1619, 954), new(1660, 979), new(1745, 943), new(1721, 1096), new(1620, 1130));
        Island(new(341, 1042), new(392, 990), new(452, 1047), new(387, 1091));
        var land = new Layer { Name = "Matières" };
        sample.Layers.Add(land);
        void BrushLine(string asset, float width, params Pt[] points) => land.Items.Add(new Item
        {
            Kind = Kind.Paint,
            Points = points,
            Size = width,
            Softness = .57f,
            Opacity = .68f,
            Asset = asset,
            Clip = ZHAtlas.Core.Clip.Land
        });
        BrushLine("rock", 235, new(586, 199), new(832, 157), new(1229, 163));
        BrushLine("forest", 185, new(144, 612), new(460, 443), new(666, 361));
        BrushLine("earth", 220, new(1484, 265), new(1376, 596), new(1147, 716));
        BrushLine("sand", 210, new(406, 788), new(711, 861), new(880, 957));
        BrushLine("forest", 180, new(1280, 905), new(1472, 748));
        string[] layers = ["Provinces", "Rivières", "Chemins", "Chemin de fer", "Paysages", "Bourgs et gares", "Noms"];
        foreach (string name in layers) sample.Layers.Add(new Layer { Name = name });
        Start(sample); Fit();
        void On(int index) { vm.Current = index; vm.Selected.Clear(); LayerPanel(); }
        void Pick(PathStyle style, Kind kind)
        {
            var choice = inspector.Children.OfType<ComboBox>().Single(c => c.Name == "PathStylePicker");
            choice.SelectedIndex = Array.IndexOf(Enum.GetValues<PathStyle>().Where(s => PathStyles.Supports(kind, s)).ToArray(), style);
        }
        async Task<Item> Pathway(Tool tool, PathStyle style, float w, params Pt[] pts)
        {
            await FrameReady();
            SetTool(tool);
            Pick(style, Enum.Parse<Kind>(tool.ToString()));
            lineSize = w;
            var mask = renderer.CaptureLand();
            if (tool == Tool.Border)
            {
                bool east = pts[1].X > 1000;
                areaStyle = east ? PathStyle.March : PathStyle.Province;
                ink = east ? "#8E3F36" : "#315B80";
                areaFill = east ? .2f : .26f;
                pts[0] = LandPaths.Shore(pts[1], pts[0], mask.Contains) ?? throw new InvalidDataException("Find coast");
                smooth = false;
                ToolPanel();
            }
            if (!mask.Contains(pts[^1]))
                pts[^1] = LandPaths.Shore(pts[^2], pts[^1], mask.Contains) ?? throw new InvalidDataException("Find end");
            int before = vm.Layer.Items.Count;
            draft.AddRange(pts);
            Finish();
            await pendingFrontier;
            File.AppendAllText(FileAt("paths.txt"), $"{tool} {style} {pts[0]} → {pts[^1]} · {status.Text} · {vm.Layer.Items.Count} items{Environment.NewLine}");
            if (vm.Layer.Items.Count == before) throw new InvalidDataException($"No {style} at {pts[0]} · {status.Text}");
            var result = vm.Layer.Items[^1];
            if (result.Style != style || !LandPaths.OnLand(result, mask.Contains)) throw new InvalidDataException("Wrong material or path at sea");
            return result;
        }
        On(2);
        await Pathway(Tool.Border, PathStyle.Frontier, 4, new(872, 3), new(806, 277), new(925, 435),
            new(876, 590), new(914, 676), new(770, 807), new(790, 1135));
        await Pathway(Tool.Border, PathStyle.Frontier, 5, new(1236, 9), new(1225, 330), new(1320, 481), new(1437, 502),
            new(1513, 604), new(1778, 632));
        await capture("territories");
        if (vm.Layer.Items.Count(x => x.Kind == Kind.Region) != 2)
            throw new InvalidDataException("Expected two coastal territories");
        On(3);
        await Pathway(Tool.River, PathStyle.Rapids, 15, new(654, 270), new(585, 365), new(697, 501), new(700, 630), new(827, 653));
        await Pathway(Tool.River, PathStyle.River, 25, new(948, 224), new(964, 314), new(757, 386), new(802, 473), new(768, 557),
            new(835, 643), new(714, 727), new(833, 826), new(780, 933), new(884, 1099));
        await Pathway(Tool.River, PathStyle.Canal, 10, new(823, 812), new(1064, 798), new(1340, 845), new(1432, 839), new(1542, 783));
        On(4);
        await Pathway(Tool.Road, PathStyle.Trail, 6, new(201, 545), new(295, 435), new(407, 386), new(492, 314));
        await Pathway(Tool.Road, PathStyle.Dirt, 13, new(203, 554), new(327, 607), new(464, 569), new(527, 676), new(510, 800));
        await Pathway(Tool.Road, PathStyle.Dirt, 10, new(455, 570), new(411, 465), new(513, 387), new(492, 314));
        await Pathway(Tool.Road, PathStyle.Cobbles, 16, new(457, 557), new(604, 512), new(758, 541), new(942, 520), new(1060, 437), new(1250, 475));
        await Pathway(Tool.Road, PathStyle.Cobbles, 11, new(1066, 431), new(1133, 553), new(1031, 630), new(1135, 756));
        On(5);
        var train = await Pathway(Tool.Road, PathStyle.Railway, 18, new(1285, 262), new(1478, 379), new(1515, 547), new(1434, 682), new(1230, 663), new(1107, 790), new(976, 990));
        SetTool(Tool.Select); vm.Select([train]); ToolPanel();
        Pick(PathStyle.Cobbles, Kind.Road);
        if (vm.Selection.Single().Style != PathStyle.Cobbles) throw new InvalidDataException("Switching styles");
        vm.Undo(); vm.Redo(); vm.Undo();
        if (vm.Layer.Items[^1].Style != PathStyle.Railway) throw new InvalidDataException("Undo style");
        void Mark(string id, float x, float y, float w) => vm.Layer.Items.Add(new Item
        { Kind = Kind.Stamp, Asset = "zh-" + id, Points = [new(x, y)], Size = w, Outline = false });
        On(6);
        vm.Edit(() =>
        {
            Mark("alpine-twins", 756, 162, 237); Mark("alpine-cirque", 914, 148, 231); Mark("alpine-needle", 1074, 169, 213);
            Mark("alpine-hook", 855, 210, 181); Mark("alpine-pond", 961, 226, 123); Mark("alpine-saddle", 641, 227, 201);
            Mark("woodlands-ridge", 312, 492, 163); Mark("woodlands-cedars", 634, 397, 116); Mark("woodlands-aspens", 248, 735, 158);
            Mark("woodlands-larches", 1160, 316, 154); Mark("woodlands-trail", 1561, 761, 178); Mark("woodlands-rowans", 1345, 916, 156);
            Mark("wetlands-cattails", 921, 968, 75); Mark("wetlands-reeds", 733, 958, 95); Mark("alpine-goats", 988, 835, 94);
            Mark("farming-6", 437, 732, 128); Mark("farming-5", 592, 819, 119); Mark("farming-1", 621, 740, 116);
            Mark("standards-6", 1494, 323, 80); Mark("farming-8", 1352, 367, 100); Mark("farming-15", 1142, 914, 117); Mark("mines-2", 1574, 491, 139);
        });
        On(7);
        vm.Edit(() =>
        {
            Mark("alpine-village", 480, 290, 146); Mark("highways-13", 202, 524, 134); Mark("highways-1", 325, 575, 55); Mark("highways-11", 1262, 459, 111);
            Mark("royal-court", 453, 516, 179); Mark("guild-hall", 498, 816, 130);
            Mark("fluvial-1", 775, 721, 99);
            Mark("royal-hall", 1081, 406, 161); Mark("highways-5", 946, 486, 80); Mark("standards-1", 1010, 361, 60);
            Mark("rail-stations-9", 1273, 238, 152); Mark("rail-stations-1", 1432, 647, 172);
            Mark("rail-engines-1", 1305, 640, 109); Mark("rail-stations-2", 1073, 813, 125);
            Mark("fluvial-3", 1313, 836, 111); Mark("fluvial-7", 958, 1090, 120);
            Mark("lighthouse", 378, 1029, 103); Mark("rail-stations-15", 976, 991, 123); Mark("rail-stations-5", 1610, 1036, 99); Mark("mines-8", 1686, 1037, 122);
            Mark("airports-6", 1672, 157, 176); Mark("compass", 131, 1024, 192);
        });
        On(8);
        void Name(string name, float x, float y, float size, bool sea = false, bool bold = false, float tracking = 0, float angle = 0) =>
            vm.Layer.Items.Add(new Item
            {
                Kind = Kind.Text,
                Text = name,
                Size = size,
                Angle = angle,
                Points = [new(x, y)],
                Color = sea ? "#FFF1CA" : "#392518",
                Shadow = true,
                Outline = !sea,
                Bold = bold,
                Tracking = tracking
            });
        vm.Edit(() =>
        {
            Name("LES MARCHES", 293, 88, 26, true, true, .32f);
            Name("ORVAL", 291, 163, 87, true, true, .14f);
            Name("Vallée des forges", 291, 236, 31, true);
            Name("Hautecombe", 468, 364, 23); Name("Les Rives", 204, 599, 23); Name("Brisecour", 443, 608, 34, false, true);
            Name("Milleblés", 496, 889, 25); Name("Val d’Ambre", 294, 648, 22, false, false, .06f, 0);
            Name("La Delve", 859, 457, 19, false, false, .04f, 64); Name("Couronne", 1101, 485, 29, false, true);
            Name("Les forges", 1570, 578, 22); Name("Gare de l’Est", 1426, 723, 25); Name("Escale", 1061, 882, 23);
            Name("Canal des saules", 1286, 791, 18, false, false, .04f, 6); Name("Île Noire", 1656, 1152, 24, true);
            Name("Mer de l’Opale", 623, 1106, 35, true, false, .09f);
        });
        On(5); SetTool(Tool.Road); Fit(); await capture("railway"); VerifyFrame();
        On(3); SetTool(Tool.River); await capture("river"); VerifyFrame();
        On(2); SetTool(Tool.Region); await capture("province"); VerifyFrame();
        AtlasFile.Save(FileAt("Orval.zhatlas"), Map, Exporter.Preview(Map));
        vm.Dirty = false;
        LoadProject(FileAt("Orval.zhatlas"));
        if (Map.Layers.Count != 9 || Map.Layers[5].Items[0].Style != PathStyle.Railway)
            throw new InvalidDataException("Style roundtrip failed");
        Exporter.Save(FileAt("Orval.png"), Map, new(2700, 1800));
        Exporter.Save(FileAt("preview.png"), Map, new(1200, 800));
        await FrameReady(); VerifyFrame();
        vm.Dirty = false;
        var legend = RouteLegend();
        AtlasFile.Save(FileAt("Voies.zhatlas"), legend, Exporter.Preview(legend));
        var reopened = AtlasFile.Load(FileAt("Voies.zhatlas"), Library);
        Exporter.Save(FileAt("Voies.png"), reopened, new(1440, 900));
    }

    static Map RouteLegend()
    {
        var map = new Map
        {
            Name = "Carnet des voies",
            Ocean = "parchment", Land = "parchment", Coast = 0,
            Width = 1440,
            Height = 900,
            Vignette = .29f,
            Layers = [new Layer { Name = "Filets" }, new Layer { Name = "Voies" },
                new Layer { Name = "Illustrations" }, new Layer { Name = "Légende" }]
        };
        map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Land, Roughness = 0, Size = 0, Smooth = false,
            Points = [new(0, 0), new(1440, 0), new(1440, 900), new(0, 900)]
        });
        void Text(string name, float x, float y, float size, float track = 0, bool bold = false) =>
            map.Layers[3].Items.Add(new Item
            {
                Kind = Kind.Text,
                Points = [new(x, y)],
                Text = name,
                Color = "#49311E",
                Bold = bold,
                Size = size,
                Tracking = track,
                Outline = false,
                Shadow = false
            });
        void Rule(float x, float y, float a, float b, float width = 2) => map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Line,
            Color = "#745634",
            Points = [new(x, y), new(a, b)],
            Outline = false,
            Shadow = false,
            Size = width
        });
        void Mark(string name, float x, float y, float size) => map.Layers[2].Items.Add(new Item
        {
            Kind = Kind.Stamp,
            Points = [new(x, y)],
            Asset = "zh-" + name,
            Size = size,
            Outline = false
        });
        for (int r = 28; r <= 35; r += 7)
        {
            float w = r == 28 ? 4 : 1;
            Rule(r, r, 1440 - r, r, w); Rule(r, r, r, 900 - r, w);
            Rule(1440 - r, r, 1440 - r, 900 - r, w); Rule(r, 900 - r, 1440 - r, 900 - r, w);
        }
        Rule(721, 175, 721, 831, 1);
        Rule(109, 149, 1331, 149);
        Text("CARNET DES VOIES", 720, 94, 47, .115f, true);
        Mark("regalia-15", 157, 94, 96); Mark("regalia-10", 1280, 94, 95);
        (PathStyle Style, Kind Kind, string Asset)[] examples =
        [
            (PathStyle.Dirt, Kind.Road, "highways-4"), (PathStyle.Cobbles, Kind.Road, "viaducts-2"),
            (PathStyle.Trail, Kind.Road, "highways-7"), (PathStyle.Railway, Kind.Road, "rail-engines-1"),
            (PathStyle.Frontier, Kind.Border, "standards-1"), (PathStyle.River, Kind.River, "fluvial-1"),
            (PathStyle.Rapids, Kind.River, "fluvial-16"), (PathStyle.Canal, Kind.River, "fluvial-3"),
            (PathStyle.Province, Kind.Region, "standards-3"), (PathStyle.March, Kind.Region, "standards-7")
        ];
        for (int k = 0; k < examples.Length; k++)
        {
            var (style, kind, asset) = examples[k];
            float x = k < 5 ? 135 : 804, y = 229 + k % 5 * 134;
            bool region = kind == Kind.Region;
            Text(StyleName(style), x + 249, y - 36, 25, .03f, true);
            Mark(asset, x + 4, y + 4, 110);
            Pt[] pts = region
                ? [new(x+91,y+3),new(x+213,y-5),new(x+381,y+13),new(x+490,y-6),new(x+546,y+35),
                    new(x+367,y+48),new(x+189,y+29),new(x+108,y+46)]
                : [new(x + 89, y + 31), new(x + 219, y + 8), new(x + 389, y + 39), new(x + 542, y + 5)];
            map.Layers[1].Items.Add(new Item
            {
                Kind = kind,
                Style = style, Clip = ZHAtlas.Core.Clip.Land,
                Points = pts,
                Color = region && k == 8 ? "#2D587E" : DefaultInk(style, kind),
                Pressure = style == PathStyle.River ? PathStyles.Taper(pts) : null,
                Smooth = !region,
                Size = region ? 4 : style == PathStyle.Trail ? 13 : style == PathStyle.Frontier ? 9 : 25
            });
        }
        return map;
    }
}
