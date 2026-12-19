namespace ZHAtlas.App;

sealed partial class Studio
{
    async Task ValidateIslands(string folder, Func<string, Task> capture)
    {
        var map = new Map { Name = "Les îles de Verre", Width = 1200, Height = 750,
            Seed = 146, Coast = 1.34f, Vignette = .23f };
        void Island(params Pt[] pts) => map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Land, Size = 0, Roughness = .87f, Points = pts
        });
        Island(new(33, 271), new(108, 195), new(159, 96), new(275, 79), new(340, 119),
            new(329, 156), new(443, 229), new(395, 305), new(433, 366), new(384, 418),
            new(454, 487), new(436, 597), new(356, 630), new(285, 611), new(255, 674),
            new(136, 690), new(84, 629), new(121, 539), new(41, 502), new(62, 415), new(125, 354));
        Island(new(763, 119), new(882, 62), new(946, 135), new(1011, 94), new(1161, 201),
            new(1120, 301), new(1188, 389), new(1123, 434), new(1163, 534), new(1088, 633),
            new(994, 595), new(903, 654), new(832, 610), new(764, 630), new(733, 552),
            new(775, 456), new(906, 393), new(807, 334), new(753, 296), new(805, 196));
        Island(new(523, 523), new(562, 459), new(647, 480), new(691, 538), new(644, 600),
            new(568, 605), new(536, 562));
        Island(new(424, 121), new(471, 88), new(513, 132), new(488, 176), new(439, 168));
        map.Biomes.Add(new("bio-earth", "Sol des bourgs", "earth", Roughness: .46f, Transition: .9f));
        var zones = new Layer { Name = "Biomes et lisières" };
        map.Layers.Add(zones);
        void Patch(string id, float size, float alpha, params Pt[] points) => zones.Items.Add(new()
        {
            Kind = Kind.Biome, Clip = ZHAtlas.Core.Clip.Land, Asset = "bio-" + id, Points = points,
            Size = size, Opacity = alpha, Softness = .5f
        });
        Patch("taiga", 123, .8f, new(108, 238), new(153, 214), new(208, 175), new(262, 172), new(359, 221));
        Patch("rock", 99, .63f, new(164, 177), new(193, 146), new(257, 135), new(310, 189));
        Patch("snow", 72, .57f, new(190, 150), new(234, 144));
        Patch("forest", 101, .74f, new(155, 283), new(196, 256), new(248, 235));
        Patch("forest", 112, .76f, new(131, 434), new(159, 493), new(216, 506));
        Patch("taiga", 100, .65f, new(150, 632), new(196, 607), new(212, 572), new(187, 556));
        Patch("forest", 105, .77f, new(364, 366), new(320, 414), new(356, 456), new(392, 478));
        Patch("taiga", 123, .82f, new(847, 142), new(917, 206), new(1008, 190));
        Patch("rock", 85, .73f, new(935, 211), new(990, 218));
        Patch("forest", 107, .74f, new(1052, 189), new(1102, 241), new(1057, 314));
        Patch("marsh", 94, .65f, new(949, 383), new(937, 431), new(887, 457), new(821, 481));
        Patch("forest", 131, .75f, new(1088, 396), new(1061, 455), new(1089, 514), new(1066, 545));
        Patch("forest", 85, .63f, new(850, 577), new(907, 592));
        Patch("forest", 57, .58f, new(565, 505), new(595, 491), new(633, 507));
        Patch("earth", 92, .68f, new(252, 301), new(283, 285));
        Patch("earth", 87, .67f, new(220, 420), new(246, 436));
        Patch("earth", 80, .61f, new(973, 351), new(1012, 340));
        Patch("earth", 65, .58f, new(944, 514), new(970, 532));
        var paths = new Layer { Name = "Chemins" };
        map.Layers.Add(paths);
        void Pathway(params Pt[] points) => paths.Items.Add(new() { Kind = Kind.Road,
            Style = PathStyle.Dirt, Size = 4, Color = "#AB8053", Points = points, Clip = ZHAtlas.Core.Clip.Land, Opacity = .88f });
        Pathway(new(269,301), new(294,346), new(277,363), new(242,387), new(241,441), new(280,475), new(290,537));
        Pathway(new(991,258), new(1001,291), new(984,320), new(989,364), new(996,416), new(963,475), new(941,528));
        map.Layers.Add(new Layer { Name = "Voies ferrées" });
        Start(map); Fit(); await FrameReady();
        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidDataException(why + " · " + status.Text);
        }
        void Tap(float x, float y) => AddLandVertex(new(x, y));
        int Spans(Item route) => IslandRails.Count(route, renderer.CaptureLand());
        SetTool(Tool.Road); roadStyle = PathStyle.Dirt; Tap(271, 299); Tap(979, 250);
        Check(draft.Count == 1 && vm.UndoCount == 0, "Dirt road crossed the sea");
        roadStyle = PathStyle.Railway; SetTool(Tool.Road);
        islandBridges = false; Tap(271, 299); Tap(979, 250);
        Check(draft.Count == 1 && vm.UndoCount == 0, "Disabled viaduct");
        CancelGesture(); islandBridges = true; lineSize = 8; railBridge = new(1.36f, 2.5f, 6); ToolPanel();
        Tap(582, 305);
        Check(draft.Count == 0, "Sea anchor");
        Tap(271, 299);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Tap(979, 250);
        watch.Stop(); await FrameReady(); VerifyFrame();
        Check(draft.Count == 0 && vm.UndoCount == 1 && vm.Layer.Items.Count == 1 &&
            vm.Layer.Items[0].IslandRail && Spans(vm.Layer.Items[0]) == 1, "Two-click bridge");
        vm.Undo(); await FrameReady();
        Check(vm.Layer.Items.Count == 0, "Undo");
        vm.Redo(); await FrameReady();
        Check(Spans(vm.Layer.Items[0]) == 1, "Redo");
        SetTool(Tool.Select); vm.Select([vm.Layer.Items[0]]);
        vm.Transform(i => i with { Style = PathStyle.Dirt });
        Check(vm.Layer.Items[0].IslandRail && vm.UndoCount == 1, "Illegal conversion");
        Check(!vm.PrepareMove().Apply(new(290, 10)), "Moved landing into the sea");
        Check(vm.PrepareMove().Apply(new(10, 9)), "Valid displacement");
        await FrameReady(); VerifyFrame();
        SetTool(Tool.Road); lineSize = 6.5f; railBridge = new(1.48f, 2.25f, 4.25f);
        Tap(287, 546); Tap(935, 536);
        await FrameReady(); VerifyFrame();
        Check(vm.Layer.Items.Count == 2 && Spans(vm.Layer.Items[1]) == 2, "Two spans around an islet");
        vm.Edit(() =>
        {
            var layer = new Layer { Name = "Escales et relief" };
            void Stamp(string id, float x, float y, float w, bool ground = true, float rotation = 0) => layer.Items.Add(new Item
            {
                Kind = Kind.Stamp, Asset = "zh-" + id, Points = [new(x, y)], Size = w, Outline = false,
                Grounding = ground ? new(.52f, .26f, .31f) : null, Angle = rotation
            });
            Stamp("alpine-hook", 164, 162, 87); Stamp("alpine-twins", 219, 135, 124);
            Stamp("alpine-hook", 275, 169, 91); Stamp("woodlands-cedars", 113, 239, 53);
            Stamp("woodlands-larches", 350, 386, 53); Stamp("woodlands-ridge", 199, 579, 73);
            Stamp("alpine-village", 228, 414, 91);
            Stamp("woodlands-ridge", 848, 147, 70); Stamp("woodlands-aspens", 1045, 183, 62);
            Stamp("woodlands-cedars", 1073, 424, 76); Stamp("guild-hall", 986, 336, 77);
            Stamp("rail-stations-1", 268, 292, 76); Stamp("rail-stations-9", 989, 246, 73);
            Stamp("rail-engines-1", 353, 293, 36, false, -4);
            Stamp("rail-stations-2", 285, 535, 63); Stamp("rail-stations-15", 944, 526, 61);
            Stamp("village", 605, 520, 43);
            Stamp("lighthouse", 470, 123, 55); Stamp("fluvial-7", 695, 374, 56, false);
            Stamp("compass", 1091, 86, 88, false);
            void Label(string text, float x, float y, float size, bool sea = false) => layer.Items.Add(new Item
            {
                Kind = Kind.Text, Text = text, Points = [new(x, y)], Size = size, Bold = true, Tracking = .06f,
                Color = sea ? "#FFF1CA" : "#392518", Shadow = true, Outline = !sea
            });
            Label("Verdanne", 221, 339, 18); Label("Torrel", 936, 289, 18);
            Label("Les îles de Verre", 609, 681, 33, true);
            Label("Passe du Nord", 611, 239, 16, true);
            Map.Layers.Add(layer);
        });
        vm.Current = 3; LayerPanel(); ToolPanel(); await FrameReady();
        await capture("islands"); VerifyFrame();
        string project = Path.Combine(folder, "Verre.zhatlas");
        AtlasFile.Save(project, Map, Exporter.Preview(Map));
        Exporter.Save(Path.Combine(folder, "Verre.png"), Map, new(1536, 960));
        vm.Dirty = false; LoadProject(project); await FrameReady(); VerifyFrame();
        vm.Current = 3;
        Check(vm.Layer.Items.Count == 2 && vm.Layer.Items.Sum(Spans) == 3, "Reloaded island spans");
        // A context action must only remove the pointed stamp, not a
        // previously selected object. Work on the reopened copy without saving.
        vm.Current = 4; SetTool(Tool.Stamp);
        var target = vm.Layer.Items.First(i => i.Asset == "zh-rail-stations-1");
        vm.Select([vm.Layer.Items[0]]);
        var held = StampMenu(target.Points[0]) ?? throw new InvalidDataException("Stamp hit");
        var command = (MenuItem)held.Items[^1];
        Check(command.IsEnabled, "Disabled delete");
        int total = vm.Layer.Items.Count;
        command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await FrameReady();
        Check(vm.Layer.Items.Count == total - 1 && !vm.Layer.Items.Any(i => i.Id == target.Id), "Wrong stamp removed");
        vm.Undo(); await FrameReady(); VerifyFrame();
        Check(vm.Layer.Items.Count == total && vm.Layer.Items.Any(i => i.Id == target.Id), "Undo stamp");
        command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(vm.Layer.Items.Count == total, "Stale menu");
        SetTool(Tool.Select);
        async Task CheckGuard(Action change, string message, bool locked = false)
        {
            vm.Edit(change); await FrameReady();
            var menu = StampMenu(target.Points[0]);
            if (locked)
            {
                Check(menu?.Items[^1] is MenuItem { IsEnabled: false }, message);
                ((MenuItem)menu!.Items[^1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(vm.Layer.Items.Any(i => i.Id == target.Id), message + " bypassed");
            }
            else Check(menu == null, message);
            vm.Undo(); await FrameReady();
            Check(StampMenu(target.Points[0]) != null, message + " undo");
        }
        await CheckGuard(() => vm.Layer.Locked = true, "Locked layer", true);
        await CheckGuard(() =>
        {
            int index = vm.Layer.Items.FindIndex(i => i.Id == target.Id);
            vm.Layer.Items[index] = target with { Locked = true };
        }, "Locked stamp", true);
        await CheckGuard(() => vm.Layer.Clip = ZHAtlas.Core.Clip.Water, "Clipped stamp");
        foreach (var kind in new[] { Kind.MaskHide, Kind.Erase })
            await CheckGuard(() => vm.Layer.Items.Add(new Item
                { Kind = kind, Size = 60, Softness = 0, Points = [target.Points[0]] }), kind.ToString());
        var sample = StampMenu(target.Points[0]) ?? throw new InvalidDataException("Station menu");
        ((MenuItem)sample.Items[^2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(currentTool == Tool.Stamp && stamp == target.Asset && stampSize == target.Size &&
            stampGround == target.Grounding && !mass && vm.Layer.Items.Count == total, "Reuse existing placement");
        var slider = sizeControl;
        ResizeTool(1);
        Check(stampSize > target.Size && slider != null && ReferenceEquals(slider, sizeControl), "Resizing rebuilt palette");
        vm.Dirty = false;
        File.WriteAllText(Path.Combine(folder, "islands.txt"),
            $"Two-click island railway, islet, opt-out, landings, ordinary roads, shift, undo, redo, reopen single-stamp context deletion, masks, locks and placement reuse OK. Second click {watch.Elapsed.TotalMilliseconds:F1} ms.");
        vm.Dirty = false;
    }
}
