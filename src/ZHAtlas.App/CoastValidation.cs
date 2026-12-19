namespace ZHAtlas.App;

sealed partial class Studio
{
    // Reuse mouse/keyboard entry points, including the asynchronous border transaction.
    async Task ValidateCoasts(string folder, Func<string, Task> capture)
    {
        var map = new Map { Name = "L’île des trois frontières", Width = 1000, Height = 640, Seed = 84, Coast = 0 };
        var layer = map.Layers[0];
        layer.Items.Add(new Item { Kind = Kind.Land, Size = 0, Roughness = 0, Points =
            [new(75, 55), new(924, 55), new(924, 583), new(75, 583)] });
        layer.Items.Add(new Item { Kind = Kind.Water, Size = 0, Roughness = 0, Points =
            [new(477, 216), new(555, 192), new(578, 375), new(491, 387)] });
        map.Layers.Add(new Layer { Name = "Réseaux" });
        Start(map); Fit(); await FrameReady();
        int Areas() => vm.Layer.Items.Count(x => x.Kind == Kind.Region);
        void Check(bool condition, string reason)
        {
            if (!condition) throw new InvalidDataException(reason + " · " + status.Text);
        }
        void Tap(float x, float y) => AddLandVertex(new(x, y));

        SetTool(Tool.Road); roadStyle = PathStyle.Railway; ToolPanel();
        Tap(15, 300); Check(draft.Count == 0, "Railway at sea");
        Tap(300, 300); Tap(780, 300);
        Check(draft.Count == 1 && vm.UndoCount == 0, "Railway crosses lake");
        Tap(395, 480); Finish(); await FrameReady();
        var rail = vm.Layer.Items.Single();
        Check(rail.Clip == ZHAtlas.Core.Clip.Land, "Rail mask");
        SetTool(Tool.Select); vm.Select([rail]);
        Check(!vm.PrepareMove().Apply(new(-490, 0)) && vm.UndoCount == 1, "Invalid move committed");
        SetTool(Tool.River);
        Tap(348, 259); Tap(514, 267);
        await FrameReady();
        var stream = vm.Layer.Items[^1];
        Check(stream.Kind == Kind.River && stream.Points[^1].X is > 460 and < 499 &&
              renderer.IsLand(stream.Points[^1]), "River mouth");
        SetTool(Tool.Region); Tap(524, 271);
        Check(draft.Count == 0, "Manual territory in lake");
        SetTool(Tool.Border); smooth = false; lineSize = 8; ink = "#2D628E";
        Tap(200, 52); Tap(305, 188); Tap(224, 442); Tap(170, 610);
        await pendingFrontier; await FrameReady();
        Check(Areas() == 1 && vm.Layer.Items[^1].Kind == Kind.Border, "Coast-to-coast territory");
        Check(PathArt.Contains(vm.Layer.Items.First(i => i.Kind == Kind.Region), new(129, 350)), "Wrong coastal side");
        int before = vm.UndoCount;
        vm.Undo(); await FrameReady();
        Check(Areas() == 0 && !vm.Layer.Items.Any(i => i.Kind == Kind.Border), "Undo was not atomic");
        vm.Redo(); await FrameReady();
        Check(Areas() == 1 && vm.UndoCount == before, "Redo territory");
        ink = "#954736"; areaStyle = PathStyle.March;
        Tap(657, 126); Tap(839, 191); Tap(785, 335); Tap(654, 295); Tap(658, 126);
        await pendingFrontier; await FrameReady();
        Check(Areas() == 2 && vm.Layer.Items.Any(i => i.Style == PathStyle.March), "Loop snap");
        ink = "#5B7133"; areaStyle = PathStyle.Province;
        Tap(550, 455); Tap(676, 400); Tap(736, 470); Finish();
        await pendingFrontier; await FrameReady();
        Check(Areas() == 2, "Open border");
        Tap(737, 472); Tap(662, 549); Tap(549, 456); Finish();
        await pendingFrontier; await FrameReady();
        Check(Areas() == 3, "Two joined borders");
        int baseline = vm.UndoCount;
        Tap(420, 74); Tap(600, 124); Tap(410, 180); CloseBorder();
        CancelGesture(); await pendingFrontier;
        Check(Areas() == 3 && vm.UndoCount == baseline, "Stale border committed");
        ToolPanel(); await capture("coastal-splits"); VerifyFrame();
        string file = Path.Combine(folder, "Provinces.zhatlas");
        AtlasFile.Save(file, Map, Exporter.Preview(Map));
        vm.Dirty = false; LoadProject(file); await FrameReady(); VerifyFrame();
        Check(Map.Layers[1].Items.Count(i => i.Kind == Kind.Region && !i.Smooth &&
            i.Clip == ZHAtlas.Core.Clip.Land && i.Text.Length > 0) == 3, "Reopened territory");
        Exporter.Save(Path.Combine(folder, "Provinces.png"), Map, new(1500, 960));
        // Work on a disposable version after saving the public fixture.
        vm.Current = 1;
        vm.Edit(() =>
        {
            vm.Layer.Items.Clear();
            Map.Layers[0].Items[1] = Map.Layers[0].Items[1] with { Secret = true };
        });
        await FrameReady();
        SetTool(Tool.Border); coastSide = CoastSide.Both; smooth = false;
        Tap(297, 57); Tap(327, 363); Tap(313, 609);
        await pendingFrontier; await FrameReady();
        Check(Areas() == 2 && vm.Layer.Items.Where(i => i.Kind == Kind.Region).All(i => i.Secret),
            "Boundary of a hidden lake was disclosed");
        var participant = WorldAtlas.Project(Map, true);
        Check(!participant.Layers.SelectMany(l => l.Items).Any(i => i.Kind == Kind.Region),
            "Player retained a private polygon");
        vm.Undo(); await FrameReady();
        makeProvince = false;
        Tap(651, 105); Tap(825, 105); Tap(825, 291); Tap(651, 291); CloseBorder();
        await pendingFrontier; await FrameReady();
        Check(Areas() == 0 && vm.Layer.Items.Count == 1, "Disabled automatic regions");
        File.WriteAllText(Path.Combine(folder, "coasts.txt"), "Land, water, snap, cut, loop, border network, undo, redo, cancel, reopen, both coasts, GM-only terrain and opt-out OK");
        vm.Dirty = false;
    }
}
