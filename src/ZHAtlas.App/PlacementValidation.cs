namespace ZHAtlas.App;

sealed partial class Studio
{
    async Task ValidatePlacement(string folder, Func<string, Task> capture)
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
        }
        var map = new Map { Name = "Les hautes terres", Width = 960, Height = 640, Coast = 1.22f, Seed = 550 };
        var island = new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = .75f, Points =
            [
                new(72, 190), new(180, 72), new(330, 100), new(411, 66), new(532, 122),
                new(654, 88), new(781, 136), new(858, 266), new(755, 391), new(624, 384),
                new(552, 462), new(371, 360), new(239, 393), new(245, 290), new(134, 332)
            ]
        };
        var brush = new Item
        {
            Kind = Kind.Land, Size = 122, Roughness = .4f, Points =
                [new(120, 425), new(215, 464), new(276, 522), new(400, 516), new(483, 474)],
            Pressure = [.45f, .78f, 1f, .83f, .23f]
        };
        var water = new Item
        {
            Kind = Kind.Water, Size = 58, Roughness = .1f, Points = [new(271, 216), new(298, 232), new(325, 226)]
        };
        map.Layers[0].Name = "Archipel";
        map.Layers[0].Items = [island, brush, water];
        // Use an official image as a private import to exercise a noncentral pivot.
        var id = AtlasFile.Add(map, File.ReadAllBytes(Path.Combine(Library, "zh-rail-stations-1.png")), "Gare des montagnes");
        map.Catalog[id] = new AssetInfo(Width: 204, AnchorX: .32f, AnchorY: .86f);
        Start(map); Fit(); await FrameReady();
        stamp = id;
        SetTool(Tool.Stamp);
        stampSize = 204; opacity = .87f; angle = -20; flipX = true; landOnly = true;
        ToolPanel();
        placementProbe = true;
        var target = new Pt(542, 298);
        try
        {
            MoveAt(Screen(target));
            await loadingStamp;
            MoveAt(Screen(target));
            Check(loadedStamp?.Id == id && stampImage != null, stampFailure ?? "Missing ghost");
            Check(StampIssue(target) == null && StampIssue(new(16, 16)) != null, "Land-only placement");
            var ghost = overlay.Children.OfType<Canvas>().SelectMany(c => c.Children.OfType<Image>()).Single();
            var transformed = ghost.RenderTransform.Transform(new Point(stampImage!.Image.PixelWidth * .5, stampImage.Image.PixelHeight * .5));
            var expected = Anchor(Make([pointer]));
            Check((transformed - Screen(expected.Points[0])).Length < .01, "Wrong pivot");
            Check(expected.Points[0].Distance(target) > 15 && ghost.Opacity > .5 && ghost.Opacity < 1, "Expected transformed image");
            await WaitForLayerThumbnails();
            await capture("placement-stamp");
            var image = stampImage;
            MoveAt(Screen(new Pt(16, 16)));
            Check(ReferenceEquals(image, stampImage) && StampIssue(pointer) != null, "Stale placement feedback");
            Scatter([pointer]);
            Check(vm.UndoCount == 0, "Wet placement committed");
            // Simulate a single press, drag, release. The release anchor must match the cursor ghost.
            start = pointer = new(401, 220);
            draft.Clear(); draft.Add(start); gesture = "stroke";
            MoveAt(Screen(target));
            ReleaseAt(Screen(target));
            await FrameReady();
            var placed = vm.Layer.Items.Single(i => i.Kind == Kind.Stamp);
            Check(placed.Points[0].Distance(expected.Points[0]) < .01 && placed.FlipX && placed.Angle == -20 &&
                placed.Size == 204 && placed.Opacity == .87f, "Preview and placement differ");
            SwitchPlayer(true); await FrameReady(); Overlay();
            Check(overlay.Children.Count == 0, "Placement overlay leaked to player");
            SwitchPlayer(false); await FrameReady();
        }
        finally { placementProbe = false; }
        SetTool(Tool.Select);
        await WaitForLayerThumbnails();
        vm.Select([water]); Overlay();
        Check(terrainSource == water && overlay.Children.OfType<Image>().Any(), "Water selection missing");
        vm.Select([island]); Overlay();
        Check(terrainSource == island && overlay.Children.OfType<Image>().Any(), "Land shape missing");
        vm.Select([brush]); ToolPanel();
        start = pointer = new Pt(276, 522);
        BeginDrag();
        var source = overlay.Children.OfType<Image>().Single();
        var destination = start + new Pt(146, 30);
        MoveAt(Screen(destination));
        Check(ReferenceEquals(source, overlay.Children.OfType<Image>().Single()) &&
            Math.Abs(dragTransform.X - 146 * zoom) < .01 && Math.Abs(dragTransform.Y - 30 * zoom) < .01,
            "Preview moved incorrectly or was rerasterized");
        await capture("placement-terrain");
        ReleaseAt(Screen(destination)); await FrameReady();
        var moved = vm.Layer.Items.Single(i => i.Id == brush.Id);
        Check(moved.Points[2].Distance(destination) < .01 && moved.Pressure == brush.Pressure, "Incorrect moved operation");
        vm.Undo(); await FrameReady(); VerifyFrame();
        Check(vm.Layer.Items.Contains(brush), "Terrain undo failed");
        AtlasFile.Validate(Map);
        vm.Dirty = false;
        File.WriteAllText(Path.Combine(folder, "placement.txt"),
            "Stamp preview, private pivot, mirror, rotation, dry-only placement, release, player isolation, terrain brush geometry and undo OK.");
    }
}
