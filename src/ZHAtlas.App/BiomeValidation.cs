namespace ZHAtlas.App;

sealed partial class Studio
{
    async Task ValidateBiomes(string folder, Func<string, Task> capture, Action<string, Action, bool> checkWindow)
    {
        void Check(bool condition, string reason)
        {
            if (!condition) throw new InvalidDataException(reason + " · " + status.Text);
        }
        var map = new Map { Name = "Le val de Sylve", Width = 1000, Height = 680, Seed = 314,
            Vignette = .20f, Coast = 1.1f, Land = "grass" };
        map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = .82f, Points =
            [new(106, 480), new(47, 421), new(91, 352), new(50, 228), new(150, 135), new(312, 65),
             new(374, 119), new(555, 64), new(652, 108), new(797, 79), new(936, 155), new(881, 273),
             new(960, 344), new(871, 375), new(903, 454), new(767, 565), new(594, 495), new(539, 576),
             new(425, 588), new(311, 550), new(240, 608), new(106, 564)]
        });
        map.Layers.Add(new Layer { Name = "Biomes de Sylve" });
        map.Layers.Add(new Layer { Name = "Cantons", Blend = Blend.Multiply, Opacity = .57f });
        map.Layers.Add(new Layer { Name = "Réseaux" });
        map.Layers.Add(new Layer { Name = "Bourgs et relief" });
        Start(map); Fit(); await FrameReady();
        vm.Current = 1;
        void Choose(string id)
        {
            int index = Map.Biomes.FindIndex(b => b.Id == id);
            Check(index >= 0, "Missing biome");
            inspector.Children.OfType<ComboBox>().Single(x => x.Name == "BiomePicker").SelectedIndex = index;
            Check(biomeId == id, "Picker did not apply");
        }
        void Mark(float diameter, params Pt[] points)
        {
            biomeSize = diameter;
            Place(Make(points));
        }
        SetTool(Tool.Biome);
        Choose("bio-taiga");
        Mark(145, new Pt(190, 185));
        Mark(145, new Pt(345, 192));
        Mark(142, new(325, 195), new(430, 170), new(463, 213));
        Choose("bio-marsh");
        Mark(121, new(129, 431), new(224, 498), new(293, 480));
        Choose("bio-rock");
        Mark(128, new(530, 135), new(652, 166), new(788, 137));
        Choose("bio-forest");
        Mark(143, new(667, 251), new(717, 307), new(812, 285));
        Mark(144, new(787, 408), new(719, 454), new(680, 430));
        Mark(130, new(265, 313), new(338, 326), new(388, 386));
        await FrameReady(); VerifyFrame();
        Check(vm.Layer.Items.Count == 0 && vm.Layer.Ground.Count == 8 &&
            vm.Layer.Ground.All(b => b.Kind == Kind.Biome), "Biome created an object");
        var original = Map.Biomes.Single(b => b.Id == biomeId);
        int before = Map.Biomes.Count;
        checkWindow("biome-editor", () => EditBiome(original, true), true);
        Check(Map.Biomes.Count == before + 1 && biomeId != original.Id, "Variant creation");
        var variant = Map.Biomes.Single(b => b.Id == biomeId);
        Mark(118, new(418, 490), new(477, 519));
        await FrameReady();
        var next = variant with { Name = "Bois des brumes", Density = .48f, Decoration = BiomeDecor.Conifers, Texture = "swamp" };
        Check(vm.SaveBiome(next, false), "Cannot edit variant");
        await FrameReady(); VerifyFrame();
        vm.Undo(); await FrameReady(); Check(Map.Biomes.Last() == variant, "Undo variant");
        vm.Redo(); await FrameReady(); Check(Map.Biomes.Last() == next && Map.Biomes.Contains(original), "Redo variant");
        Check(!vm.RemoveBiome(next.Id), "In-use biome removed");
        vm.Current = 2;
        ActivateTool(Tool.Border);
        ComboBox Mode() => inspector.Children.OfType<ComboBox>().Single(x => x.Name == "TerritoryMode");
        Check(buttons.ContainsKey(Tool.Border) && !buttons.ContainsKey(Tool.Region), "Separate territory buttons");
        Mode().SelectedIndex = 1;
        Check(currentTool == Tool.Region, "Outline mode");
        Mode().SelectedIndex = 2;
        Check(currentTool == Tool.Border && !makeProvince, "Border-only mode");
        Mode().SelectedIndex = 0;
        Check(currentTool == Tool.Border && makeProvince, "Linked territory mode");
        inspector.Children.OfType<TextBox>().Single(x => x.Name == "TerritoryName").Text = "Les hautes terres";
        smooth = false; areaFill = .32f;
        foreach (Pt point in new Pt[] { new(581, 202), new(716, 159), new(820, 233), new(725, 356), new(603, 314), new(581, 202) })
            AddLandVertex(point);
        await pendingFrontier; await FrameReady();
        Check(vm.Layer.Items.Any(i => i.Kind == Kind.Region && i.Text == "Les hautes terres" && i.BorderIds != null), "Named linked territory");
        await WaitForLayerThumbnails();
        await capture("territories");
        vm.Edit(() =>
        {
            var lines = Map.Layers[3].Items;
            lines.Add(new Item { Kind = Kind.River, Style = PathStyle.River, Size = 16, Color = "#348EB4",
                Points = [new(471, 160), new(510, 255), new(470, 365), new(539, 415), new(561, 557)], Clip = ZHAtlas.Core.Clip.Land });
            lines.Add(new Item { Kind = Kind.Road, Style = PathStyle.Cobbles, Size = 12, Color = "#A79179",
                Points = [new(193, 349), new(419, 276), new(658, 369), new(803, 352)], Clip = ZHAtlas.Core.Clip.Land });
            var decor = Map.Layers[4].Items;
            void Stamp(string id, int x, int y, int size) => decor.Add(new Item
            {
                Kind = Kind.Stamp, Asset = "zh-" + id, Points = [new(x, y)], Size = size, Outline = false
            });
            Stamp("alpine-twins", 580, 132, 156);
            Stamp("alpine-hook", 654, 141, 126);
            Stamp("alpine-village", 196, 325, 129);
            Stamp("guild-hall", 795, 322, 120);
            Stamp("compass", 86, 79, 100);
            void Label(string name, int x, int y, int size) => decor.Add(new Item
            {
                Kind = Kind.Text, Text = name, Color = "#FFF4D5", Tracking = .08f, Bold = true,
                Size = size, Points = [new(x, y)], Outline = true
            });
            Label("Rivesaule", 196, 391, 21);
            Label("Arven", 796, 384, 21);
            Label("Le val de Sylve", 500, 631, 34);
        });
        vm.Current = 1;
        SetTool(Tool.Biome); Choose("bio-forest"); LayerPanel(); await FrameReady(); VerifyFrame();
        await WaitForLayerThumbnails();
        Check(layerThumbs.ContainsKey(vm.Layer.Id), "Missing active biome thumbnail");
        await capture("biomes");
        string project = Path.Combine(folder, "Sylve.zhatlas");
        AtlasFile.Save(project, Map, Exporter.Preview(Map));
        Exporter.Save(Path.Combine(folder, "Sylve.png"), Map, new(1500, 1020));
        vm.Dirty = false; LoadProject(project); await FrameReady(); VerifyFrame();
        Check(Map.Biomes.Contains(next) && vm.BiomeUseCount(next.Id) == 1 && vm.BiomeUseCount(original.Id) == 3,
            "Lost biome relationships");
        string reopened = Path.Combine(folder, "Sylve-reopened.png");
        Exporter.Save(reopened, Map, new(1500, 1020));
        Check(File.ReadAllBytes(Path.Combine(folder, "Sylve.png")).AsSpan().SequenceEqual(File.ReadAllBytes(reopened)),
            "The biome export changed after reopening");
        SwitchPlayer(true); await FrameReady(); VerifyFrame(); await capture("player-biomes");
        SwitchPlayer(false); await FrameReady(); VerifyFrame();
        vm.Dirty = false;
        File.WriteAllText(Path.Combine(folder, "biomes.txt"),
            "Connected biome strokes, picker, variant dialog, global edit, undo/redo, protected removal, three territory modes, named linked territory, save, matching PNG before and after reload, thumbnails, player and reopen OK.");
    }
}
