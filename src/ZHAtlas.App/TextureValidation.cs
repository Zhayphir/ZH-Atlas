namespace ZHAtlas.App;

sealed partial class Studio
{
    // Isolated --validate-workspace journey. Never opens a user's project.
    async Task ValidateTextureOrder(Func<string, Task> capture, string folder)
    {
        static Item Stamp(string asset, float x, float y, float size) => new()
        {
            Kind = Kind.Stamp,
            Asset = asset,
            Size = size,
            Points = [new(x, y)],
            Grounding = new(.53f, .24f, .24f), Outline = false
        };
        var scene = new Map { Name = "Le val d’Ambre", Width = 1100, Height = 760 };
        scene.Layers[0].Items =
        [
            new() { Kind = Kind.Land, Roughness = .55f, Size = 0, Points = [
                new(74, 327), new(152, 176), new(398, 96), new(510, 162), new(787, 92),
                new(1004, 227), new(969, 385), new(844, 431), new(937, 542),
                new(789, 659), new(493, 606), new(295, 683), new(112, 532), new(185, 424)] },
            new() { Kind = Kind.River, Size = 10, Color = "#358EB4", Style = PathStyle.River, Clip = ZHAtlas.Core.Clip.Land,
                Points = [new(511, 244), new(532, 317), new(572, 386), new(510, 499), new(535, 568), new(528, 636)],
                Pressure = [.25f, .39f, .48f, .71f, .85f, 1] },
            new() { Kind = Kind.Road, Size = 7, Color = "#BC8652", Style = PathStyle.Dirt, Clip = ZHAtlas.Core.Clip.Land,
                Points = [new(335, 361), new(461, 402), new(624, 459), new(778, 444)] },
            Stamp("zh-peak", 415, 225, 164), Stamp("zh-peak", 539, 233, 142),
            Stamp("zh-forest", 733, 242, 162), Stamp("zh-forest", 275, 506, 159),
            Stamp("zh-castle", 343, 342, 143), Stamp("zh-city", 740, 439, 173),
            new() { Kind = Kind.Text, Text = "Val d’Ambre", Size = 30, Tracking = .07f, Points = [new(687, 549)] }
        ];
        Start(scene);
        SetTool(Tool.Paint);
        clip = ZHAtlas.Core.Clip.Land;
        texture = "sand";
        if (!paintSurface) throw new InvalidDataException("Ground painting must be the default");
        var mode = inspector.Children.OfType<ComboBox>().Single(c => c.Name == "PaintDestination");
        mode.SelectedIndex = 2;
        // A legacy round brush on top of the city must not consume object clicks.
        size = 145;
        Place(Make([new(740,439)]));
        await FrameReady();
        if (PickCanvasItem(new(740,439), false)?.Kind != Kind.Stamp)
            throw new InvalidDataException("Legacy paint intercepted the city.");
        vm.Undo(); await FrameReady();
        mode = inspector.Children.OfType<ComboBox>().Single(c => c.Name == "PaintDestination");
        FillTexture(); // Reproduce an overlay made in the historical editing order.
        mode.SelectedIndex = 1;
        await capture("texture-before");
        VerifyFrame();
        if (vm.CheckTextureOrder() != TextureRepair.Ready) throw new InvalidDataException("Texture order repair unavailable.");
        RepairTextures();
        if (vm.Layer.Items[1].Kind != Kind.Paint) throw new InvalidDataException("Texture order repair failed.");
        vm.Undo();
        if (vm.Layer.Items[^1].Kind != Kind.Paint) throw new InvalidDataException("Texture order undo failed.");
        vm.Redo();
        await capture("texture-after");
        VerifyFrame();
        ToolPanel();
        mode = inspector.Children.OfType<ComboBox>().Single(c => c.Name == "PaintDestination");
        mode.SelectedIndex = 0;
        var integrate = paintDestination!.Children.OfType<Button>().Single(b => b.Name == "IntegrateGround");
        integrate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        int objects = vm.Layer.Items.Count;
        if (objects != 10 || vm.Layer.Ground is not [{ Asset: "sand" }])
            throw new InvalidDataException("Legacy conversion failed.");
        vm.Undo(); await FrameReady(); VerifyFrame();
        if (vm.Layer.Items.Count != 11 || vm.Layer.Ground.Count != 0) throw new InvalidDataException("Undo integration");
        vm.Redo(); await FrameReady(); VerifyFrame();
        texture = "grass"; FillConnected(new(389, 326));
        if (vm.Layer.Ground[^1] is not { Kind: Kind.Paint, Asset: "grass", Size: 0 })
            throw new InvalidDataException("Connected texture fill failed.");
        await FrameReady(); VerifyFrame();
        // A solid fill replaces the material on this side of the coast only.
        texture = "snow"; FillTexture(); await FrameReady(); VerifyFrame();
        texture = "grass"; FillTexture(); await FrameReady(); VerifyFrame();
        if (vm.Layer.Ground.Count != 1) throw new InvalidDataException("Stacked full fills");
        string ImageAt(string name) => Path.Combine(folder, name + ".png");
        void Export(string name) => Exporter.Save(ImageAt(name), Map, new(1320, 912));
        Export("initial");
        Slider EdgeControl() => edgePanel!.Children.OfType<Slider>().Single(x => x.Name == "NaturalEdge");
        EdgeControl().Value = 0;
        if (Make([new(310,220)]).NaturalEdge != 0) throw new InvalidDataException("Zero edge value");
        EdgeControl().Value = 88;
        size = 270; soft = .62f; texture = "forest";
        Place(Make([new(218,488), new(305,445), new(439,354), new(518,284)]));
        texture = "desert"; size = 235;
        Place(Make([new(514,350), new(703,406), new(876,425)]));
        await FrameReady(); VerifyFrame();
        SetTool(Tool.Erase); size = 91;
        Place(Make([new(343,342), new(399,371)]));
        if (vm.Layer.Ground[^1].Kind != Kind.Erase || vm.Layer.Items.Count != objects)
            throw new InvalidDataException("Eraser became an object.");
        await FrameReady(); VerifyFrame();
        vm.Undo(); await FrameReady(); VerifyFrame();
        vm.Redo(); await FrameReady(); VerifyFrame();
        SetTool(Tool.Paint); texture = "snow"; size = 169;
        Place(Make([new(391,205), new(574,209)]));
        ToolPanel(); await FrameReady(); VerifyFrame();
        await WaitForLayerThumbnails();
        await capture("sol");
        Export("Ambre");
        var uniform = Map.Copy();
        uniform.Layers[0].Ground = uniform.Layers[0].Ground.Select(x => x with { NaturalEdge = null }).ToList();
        Exporter.Save(ImageAt("uniform"), uniform, new(1320, 912));
        if (Map.Layers[0].Ground[1].NaturalEdge != .88f ||
            File.ReadAllBytes(ImageAt("uniform")).SequenceEqual(File.ReadAllBytes(ImageAt("Ambre"))))
            throw new InvalidDataException("Natural edge was not applied.");
        if (File.ReadAllBytes(ImageAt("initial")).SequenceEqual(File.ReadAllBytes(ImageAt("Ambre"))))
            throw new InvalidDataException("Ground not rendered");
        string file = Path.Combine(folder, "Ambre.zhatlas");
        AtlasFile.Save(file, Map, Exporter.Preview(Map));
        vm.Dirty = false; LoadProject(file); await FrameReady(); VerifyFrame();
        if (vm.Layer.Ground.Count != 5 || vm.Layer.Items.Count != objects) throw new InvalidDataException("Ground reload");
        Export("after-reload");
        if (!File.ReadAllBytes(ImageAt("Ambre")).SequenceEqual(File.ReadAllBytes(ImageAt("after-reload"))))
            throw new InvalidDataException("Ground reload PNG mismatch");
        SetTool(Tool.Select);
        if (PickCanvasItem(new(740,439), false)?.Kind != Kind.Stamp ||
            PickCanvasItem(new(461,402), false)?.Kind != Kind.Road ||
            PickCanvasItem(new(365,490), true)?.Kind is Kind.Paint or Kind.Erase)
            throw new InvalidDataException("Ground intercepted a feature after reopen.");
        vm.SelectObjects(vm.Layer.Items);
        if (vm.Selected.Count != objects || vm.Layer.Ground.Any(i => vm.Selected.Contains(i.Id)))
            throw new InvalidDataException("Ground selected as scenery");
        vm.Delete(); await FrameReady(); VerifyFrame();
        if (vm.Layer.Ground.Count != 5) throw new InvalidDataException("Delete changed material");
        vm.Undo(); await FrameReady(); VerifyFrame();
        await ValidateLivingGround(folder, capture, objects);
        vm.Dirty = false;
        File.WriteAllText(Path.Combine(folder,"ground.txt"),
            "Legacy overlay, repair and conversion, undo/redo, land fill, brush, erase, city and road hit tests, protected objects, select all, deletion and PNG round trip OK.");
    }
}
