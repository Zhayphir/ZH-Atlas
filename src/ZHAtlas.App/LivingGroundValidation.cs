namespace ZHAtlas.App;

sealed partial class Studio
{
    async Task ValidateLivingGround(string folder, Func<string, Task> capture, int sceneItems)
    {
        static void Ensure(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
        }
        string At(string name) => Path.Combine(folder, name);
        // A legacy biome was inserted over a city. Selection must pass through
        // it, both before and after the explicit, undoable conversion.
        SetTool(Tool.Biome);
        biomeId = "bio-forest";
        var old = Make([new(740,439)]) with { Size = 154 };
        vm.Edit(() => vm.Layer.Items.Add(old));
        await FrameReady(); VerifyFrame();
        Ensure(PickCanvasItem(new(740,439), false)?.Kind == Kind.Stamp, "Legacy biome blocked city");
        await capture("integration");
        var convert = inspector.Children.OfType<Button>().Single(x => x.Name == "IntegrateGround");
        convert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await FrameReady(); VerifyFrame();
        Ensure(vm.Layer.Ground.Last().Id == old.Id && vm.Layer.Items.Count == sceneItems, "Biome conversion");
        vm.Undo(); await FrameReady();
        Ensure(vm.Layer.Items.Last().Id == old.Id, "Undo biome conversion");
        vm.Redo(); await FrameReady(); VerifyFrame();
        Ensure(vm.Layer.Ground.Last().Id == old.Id, "Redo biome conversion");
        vm.Undo(); vm.Undo(); await FrameReady();
        Ensure(vm.Layer.Items.Count == sceneItems && vm.Layer.Ground.Count == 5, "Original scene");

        void Grove(string id, float diameter, params Pt[] points)
        {
            biomeId = id;
            size = diameter;
            Place(Make(points));
        }
        SetTool(Tool.Biome);
        Grove("bio-taiga", 116, new(288,262), new(366,216), new(456,289), new(512,257));
        Grove("bio-taiga", 98, new(573,274), new(658,278), new(716,234));
        Grove("bio-rock", 105, new(674,187), new(764,158), new(846,204), new(871,262));
        Grove("bio-forest", 132, new(222,375), new(343,342), new(448,302));
        Grove("bio-forest", 131, new(193,507), new(295,546), new(391,509), new(461,402));
        Grove("bio-desert", 154, new(844,333), new(690,367), new(637,447), new(740,439), new(851,475));
        await FrameReady(); VerifyFrame();
        Ensure(vm.Layer.Items.Count == sceneItems && vm.Layer.Ground.Count == 11 &&
            PickCanvasItem(new(740,439), false)?.Kind == Kind.Stamp &&
            PickCanvasItem(new(461,402), false)?.Kind == Kind.Road, "Ground biomes intercepted features");
        var picked = MaterialChoices(new(740,439))[0].source;
        Ensure(picked.Kind == Kind.Biome && picked.Asset == "bio-desert", "Picking biome material");
        var eraser = inspector.Children.OfType<Button>().Single(x => x.Name == "BiomeEraser");
        eraser.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Ensure(currentTool == Tool.Erase && paintSurface && clip == ZHAtlas.Core.Clip.Land, "Biome eraser");
        size = 81; soft = .84f;
        Place(Make([new(335,345), new(417,387)]));
        await FrameReady(); VerifyFrame();
        Ensure(vm.Layer.Ground.Last().Kind == Kind.Erase && vm.Layer.Items.Count == sceneItems, "Erase damaged scene");
        vm.Undo(); await FrameReady(); VerifyFrame(); vm.Redo(); await FrameReady(); VerifyFrame();
        SetTool(Tool.Paint);
        texture = "sand"; size = 98; opacity = .81f;
        Place(Make([new(543,365), new(609,424), new(704,451), new(760,449)]));
        await FrameReady(); VerifyFrame();
        ApplyMaterial(picked);
        Ensure(currentTool == Tool.Biome && biomeId == "bio-desert", "Resume biome");
        ApplyMaterial(MaterialChoices(new(704,451))[0].source);
        Ensure(currentTool == Tool.Paint && texture == "sand" && soft == .84f, "Resume ground");
        var preset = ActiveBrush("Sable du val");
        var mix = edgePanel!.Children.OfType<Slider>().Single(x => x.Name == "NaturalEdge");
        var blendAll = edgePanel.Children.OfType<Button>().Single(b => b.Name == "BlendGround");
        var previous = vm.Layer.Ground.ToArray();
        mix.Value = 22;
        blendAll.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await FrameReady(); VerifyFrame();
        Ensure(vm.Layer.Ground.Where(Session.CanBlendGround).All(x => x.NaturalEdge == .22f) &&
            vm.Layer.Ground.Where(x => !Session.CanBlendGround(x)).SequenceEqual(previous.Where(x => !Session.CanBlendGround(x))),
            "Reblend changed biome, eraser or fill");
        vm.Undo(); await FrameReady(); VerifyFrame();
        Ensure(vm.Layer.Ground.SequenceEqual(previous), "Undo ground blending");
        ApplyBrush(preset);
        vm.Edit(() => Map.Brushes.Add(preset));
        SetTool(Tool.Biome);
        await WaitForLayerThumbnails();
        await capture("sol-biomes");
        string file = At("Lisiere.zhatlas");
        AtlasFile.Save(file, Map, Exporter.Preview(Map));
        Exporter.Save(At("Lisiere.png"), Map, new(1320, 912));
        vm.Dirty = false;
        LoadProject(file);
        await FrameReady(); VerifyFrame();
        ApplyBrush(Map.Brushes.Single());
        Ensure(naturalEdge == preset.NaturalEdge && vm.Layer.Items.Count == sceneItems &&
            vm.Layer.Ground.Count == 13 && vm.Layer.Ground.Count(i => i.Kind == Kind.Biome) == 6,
            "Mixed paint and biome archive");
        Exporter.Save(At("Lisiere-reopened.png"), Map, new(1320, 912));
        Ensure(File.ReadAllBytes(At("Lisiere.png")).SequenceEqual(File.ReadAllBytes(At("Lisiere-reopened.png"))),
            "Ground biome changed after reopening");
        vm.SelectObjects(vm.Layer.Items);
        Ensure(vm.Selected.Count == sceneItems, "Biome selection");
        vm.Delete(); await FrameReady(); VerifyFrame();
        Ensure(vm.Layer.Ground.Count == 13, "Deleting objects deleted ground biomes");
        vm.Undo(); await FrameReady(); VerifyFrame();
        File.WriteAllText(At("biome-ground.txt"),
            "Legacy conversion, undo/redo, 6 biome strokes among 13 material changes, 10 separate objects, picking, erasing, repainting, preset, reopening and PNG equality OK.");
    }
}
