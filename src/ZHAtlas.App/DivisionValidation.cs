namespace ZHAtlas.App;

sealed partial class Studio
{
    async Task ValidateDivision(string folder, Func<string, Task> capture)
    {
        string Here(string n) => Path.Combine(folder, n);
        var scene = new Map { Name = "Les cantons de Valbrune", Width = 1000, Height = 640,
            Seed = 92, Coast = 1.1f };
        scene.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = 0,
            Points = [new(70, 150), new(172, 60), new(640, 60), new(782, 115), new(913, 89),
                new(951, 246), new(893, 350), new(947, 421), new(859, 579), new(732, 542),
                new(570, 580), new(160, 580), new(70, 465)]
        });
        scene.Layers.Add(new Layer { Name = "Cantons" });
        Start(scene); Fit(); await FrameReady();
        void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidDataException(label + " · " + status.Text);
        }
        void Tap(float x, float y) => AddLandVertex(new(x, y));
        Item[] Areas() => vm.Layer.Items.Where(i => i.Kind == Kind.Region).ToArray();
        Item At(float x, float y) => Areas().Single(i => RegionSplit.Contains(i, new(x, y)));
        Item ById(Guid id) => vm.Layer.Items.Single(i => i.Id == id);
        void SelectOne(Item source)
        {
            SetTool(Tool.Select); vm.Select([source]); ToolPanel(); Overlay();
        }
        void StartCut(Item area)
        {
            SelectOne(area);
            var button = inspector.Children.OfType<Button>().Single(b => b.Name == "DivideRegion");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(division == area && currentTool == Tool.Border, "Start cut");
        }

        SetTool(Tool.Border); coastSide = CoastSide.Both; smooth = false; areaFill = .42f;
        Tap(500, 58); Tap(500, 335); Tap(500, 605);
        await pendingFrontier; await FrameReady();
        Check(Areas().Length == 2, "Initial provinces");
        Guid root = vm.Layer.Items.Single(i => i.Kind == Kind.Border).Id;
        var west = At(204, 265);
        StartCut(west); Tap(180, 200);
        Check(draft.Count == 0, "Started inside");
        Tap(68, 300); Tap(298, 334);
        await capture("cutting");
        int depth = vm.UndoCount;
        Tap(500, 321); CancelDivision(); await pendingFrontier;
        Check(depth == vm.UndoCount && Areas().Length == 2, "Stale cut committed");
        StartCut(west); divisionColor = "#51834E"; divisionName = "Les Marches";
        Tap(68, 300); Tap(298, 334); Tap(500, 321);
        await pendingFrontier; await FrameReady();
        Check(Areas().Length == 3 && depth + 1 == vm.UndoCount && division == null, "First cut");
        Item upper = At(230, 170), lower = At(230, 501);
        Check(upper.Id != lower.Id && (upper.Id == west.Id || lower.Id == west.Id) &&
            upper.BorderIds![0] == lower.BorderIds![0] && upper.Color != lower.Color, "Split identities");
        Guid horizontal = upper.BorderIds![0];
        vm.Undo(); await FrameReady();
        Check(Areas().Length == 2 && At(240, 340).Id == west.Id, "Split undo");
        vm.Redo(); await FrameReady();
        Check(Areas().Length == 3 && At(226, 509).Id == lower.Id, "Split redo");
        StartCut(At(210, 512)); divisionName = "Colline d’Or"; divisionColor = "#BC8A34";
        Tap(239, 579); Tap(275, 462); Tap(241, 325);
        await pendingFrontier; await FrameReady();
        Check(Areas().Length == 4 && Areas().Count(i => i.SplitOutlines?.Length == 2) == 2, "Nested split");
        var child = At(142, 438);
        Guid vertical = child.BorderIds![0];
        Check(vm.CanReunite(child) && !vm.CanReunite(ById(upper.Id)), "Sibling eligibility");
        SelectOne(ById(vertical));
        Check(vm.PrepareMove().Apply(new(36, 0)), "Inner divider drag");
        await FrameReady();
        SelectOne(ById(horizontal));
        vm.Transform(i => Curves.Move(i, 1, new(306, 267)));
        await FrameReady();
        Check(ById(horizontal).Points[1].Y == 267 && At(310, 301).Id != upper.Id, "Middle divider did not update descendants");
        var oldEdge = At(768, 320).Id;
        SelectOne(ById(root));
        Check(vm.PrepareMove().Apply(new(72, 0)), "Outer border drag");
        await FrameReady(); VerifyFrame();
        Check(At(547, 320).Id != oldEdge && At(581, 320).Id == oldEdge, "Root coverage");
        Check(Math.Abs(ById(horizontal).Points[^1].X - 572) <= 2, "Orphan junction");
        AtlasFile.Validate(Map);
        SelectOne(At(133, 410)); await capture("four-cantons");
        AtlasFile.Save(Here("Valbrune.zhatlas"), Map, Exporter.Preview(Map));
        Exporter.Save(Here("Valbrune.png"), Map, new(1300, 832));
        vm.Dirty = false; LoadProject(Here("Valbrune.zhatlas")); await FrameReady(); vm.Current = 1;
        SelectOne(ById(vertical));
        Check(vm.PrepareMove().Apply(new(-16, 0)), "After reload");
        await FrameReady(); VerifyFrame();
        var keep = At(140, 469); SelectOne(keep);
        Check(vm.Reunite(keep) && Areas().Length == 3 && !vm.Layer.Items.Any(i => i.Id == vertical), "Reunite pair");
        await FrameReady();
        Check(vm.Reunite(ById(keep.Id)) && Areas().Length == 2 && ById(keep.Id).SplitOutlines == null, "Reunite original");
        await FrameReady(); VerifyFrame(); AtlasFile.Validate(Map);
        vm.Undo(); vm.Undo(); await FrameReady();
        Check(Areas().Length == 4, "Reunite undo");
        vm.Dirty = false;
        File.WriteAllText(Here("divide.txt"), "Split button, edge snap, cancelled calculation, two levels, two moved dividers, outer border, linked areas, save, reopen, reunite, undo/redo OK.");
    }
}
