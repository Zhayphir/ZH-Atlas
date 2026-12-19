namespace ZHAtlas.App;

sealed partial class Studio
{
    static Map BellandeTerrain()
    {
        var map = new Map { Name = "Les trois ponts de Bellande", Width = 1000, Height = 640,
            Seed = 76, Coast = 1.05f, Vignette = .23f };
        void Island(params Pt[] ring) => map.Layers[0].Items.Add(new Item
        {
            Kind = Kind.Land, Points = ring, Size = 0, Roughness = .42f
        });
        Island(new(32, 265), new(83, 209), new(73, 142), new(172, 90), new(262, 118), new(307, 63),
            new(373, 60), new(427, 81), new(525, 46), new(588, 73), new(644, 42), new(724, 75),
            new(745, 133), new(807, 176), new(773, 212), new(798, 276), new(752, 336),
            new(817, 419), new(762, 496), new(773, 538), new(674, 568), new(596, 554),
            new(528, 613), new(447, 563), new(373, 580), new(300, 580), new(222, 535),
            new(141, 564), new(54, 468), new(90, 433), new(59, 388), new(93, 304));
        Island(new(838, 220), new(868, 145), new(936, 147), new(972, 208), new(946, 235),
            new(970, 308), new(936, 371), new(853, 352), new(875, 266));
        map.Layers.Add(new Layer { Name = "Provinces" });
        return map;
    }

    async Task ValidateLinks(string folder, Func<string, Task> capture)
    {
        string Here(string name) => Path.Combine(folder, name);
        Start(BellandeTerrain()); Fit(); await FrameReady();
        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidDataException(why + " · " + status.Text);
        }
        void Tap(float x, float y) => AddLandVertex(new(x, y));
        Item Border() => Map.Layers[1].Items.Single(i => i.Kind == Kind.Border);
        Item[] Areas() => Map.Layers[1].Items.Where(i => i.BorderIds != null).ToArray();
        Item At(float x, float y) => Areas().Single(i => PathArt.Contains(i, new(x, y)));
        SetTool(Tool.Border); coastSide = CoastSide.Both; smooth = false; areaFill = .38f;
        lineSize = 6; ink = "#8A413A";
        Tap(340, 59); Tap(288, 178); Tap(352, 310); Tap(275, 475); Tap(323, 601);
        await pendingFrontier; await FrameReady();
        Check(Areas().Length == 2 && Areas().All(i => i.BorderIds!.Single() == Border().Id), "Missing links");
        Guid west = At(176, 313).Id, east = At(398, 313).Id;
        Check(west != east, "Initial split");
        SetTool(Tool.Select); vm.Select([At(176, 313)]);
        vm.Transform(i => i with { Text = "Belmont", Color = "#B27736" }); await FrameReady();
        vm.Select([Border()]); ToolPanel();
        int depth = vm.UndoCount;
        var time = System.Diagnostics.Stopwatch.StartNew();
        vm.Transform(i => Curves.Move(i, 2, new(433, 311)));
        time.Stop(); await FrameReady();
        Check(vm.UndoCount == depth + 1 && At(398, 313).Id == west && At(398, 313).Text == "Belmont" &&
            At(625, 307).Id == east, "Sides or names changed");
        vm.Undo(); await FrameReady();
        Check(At(398, 313).Id == east && Border().Points[2].X == 352, $"Undo lost a side: {At(398,313).Id == east}, {Border().Points[2]}");
        vm.Redo(); await FrameReady();
        Check(At(398, 313).Id == west && Border().Points[2].X == 433, "Redo lost a side");
        vm.Select([Border()]);
        Check(vm.PrepareMove().Apply(new(-42, 7)), "Coastal drag");
        await FrameReady();
        Check(At(398, 313).Id == east, "Stale coastal area");
        vm.Select([Border()]);
        Check(!vm.PrepareMove().Apply(new(-700, 40)), "Crossed water");
        vm.Edit(() =>
        {
            var items = vm.Layer.Items;
            int k = items.FindIndex(i => i.Id == east);
            items[k] = items[k] with { Locked = true };
        });
        await FrameReady();
        Check(!vm.PrepareMove().Apply(new(8, 0)), "Ignored locked side");
        vm.Undo(); await FrameReady();

        vm.Edit(() =>
        {
            var items = vm.Layer.Items;
            int k = items.FindIndex(i => i.Id == east);
            items[k] = items[k] with { Text = "Rivehaute", Color = "#3D7498", FillOpacity = .38f };
        });
        await FrameReady(); vm.Select([Border()]);
        vm.Transform(i => i with { Smooth = true }); await FrameReady();
        Check(Border().Smooth, "Smoothing linked border");
        SetTool(Tool.Region); ink = "#608437"; areaFill = .43f; outline = false;
        Tap(905, 142); Tap(973, 305); Tap(853, 351);
        Check(draft.Count == 3 && draft.All(renderer.CaptureLand().Contains) && draft[0].Y != 142, "Shore snap");
        Finish(); await FrameReady();
        var island = vm.Layer.Items.Single(i => i.Kind == Kind.Region && i.BorderIds == null);
        Check(PathArt.Contains(island, new(874, 205)) && PathArt.Contains(island, new(912, 333)) &&
            vm.Layer.Items.IndexOf(island) < vm.Layer.Items.IndexOf(Border()), "Whole island missing");
        outline = true;
        await capture("island"); VerifyFrame();
        vm.Edit(() => Map.Layers.Add(new Layer { Name = "Traversées" }));
        vm.Current = 2; LayerPanel(); await FrameReady();
        SetTool(Tool.River); lineSize = 53; taper = false;
        Tap(531, 111); Tap(577, 175); Tap(502, 310); Tap(565, 439); Tap(525, 633);
        await FrameReady();
        Item River() => Map.Layers[2].Items.Single(i => i.Kind == Kind.River);
        async Task Road(PathStyle style, float width, params Pt[] anchors)
        {
            roadStyle = style; SetTool(Tool.Road); lineSize = width;
            foreach (var a in anchors) AddLandVertex(a);
            Finish(); await FrameReady();
            var route = vm.Layer.Items[^1];
            Check(route.Style == style && route.HasBridges && Bridges.Count(route, [River()]) == 1, style.ToString());
        }
        await Road(PathStyle.Dirt, 17, new(174, 185), new(382, 210), new(536, 174), new(701, 202));
        await Road(PathStyle.Cobbles, 22, new(185, 340), new(310, 365), new(506, 301), new(674, 329));
        await Road(PathStyle.Railway, 24, new(182, 468), new(373, 421), new(570, 475), new(693, 438));
        ToolPanel(); await capture("crossings"); VerifyFrame();
        SetTool(Tool.Select); vm.Select([River()]);
        Check(vm.PrepareMove().Apply(new(18, 0)), "Moving river");
        await FrameReady(); VerifyFrame();
        vm.Undo(); await FrameReady(); VerifyFrame();
        vm.Edit(() =>
        {
            var village = new Layer { Name = "Paysages" };
            void Mark(string id, float x, float y, float w) => village.Items.Add(new Item
            { Kind = Kind.Stamp, Asset = "zh-" + id, Points = [new(x, y)], Size = w, Outline = false });
            Mark("alpine-twins", 495, 87, 132); Mark("alpine-hook", 557, 105, 113);
            Mark("woodlands-cedars", 262, 269, 111); Mark("woodlands-ridge", 654, 270, 121);
            Mark("woodlands-larches", 373, 517, 115); Mark("woodlands-aspens", 217, 140, 78);
            Mark("woodlands-ridge", 459, 379, 83); Mark("woodlands-rowans", 907, 299, 74);
            Mark("alpine-village", 168, 179, 95); Mark("highways-13", 694, 195, 92);
            Mark("royal-court", 167, 299, 128); Mark("guild-hall", 680, 302, 97);
            Mark("rail-stations-1", 163, 444, 132); Mark("rail-stations-9", 691, 420, 115);
            Mark("lighthouse", 904, 204, 73);
            Mark("compass", 900, 502, 134);
            void Name(string label, float x, float y, float size, bool sea = false) => village.Items.Add(new Item
            {
                Kind = Kind.Text, Text = label, Points = [new(x, y)], Size = size, Bold = true, Tracking = .05f,
                Color = sea ? "#FFF1CA" : "#392518", Shadow = true, Outline = !sea
            });
            Name("BELMONT", 164, 373, 18); Name("Rivehaute", 687, 364, 17);
            Name("Bellande", 900, 395, 21, true);
            Map.Layers.Add(village);
        });
        vm.Current = 1; vm.Select([Border()]); LayerPanel(); ToolPanel(); Overlay();
        await FrameReady(); await capture("linked"); VerifyFrame();
        AtlasFile.Save(Here("Ponts.zhatlas"), Map, Exporter.Preview(Map));
        Exporter.Save(Here("Ponts.png"), Map, new(1600, 1024));
        vm.Dirty = false; LoadProject(Here("Ponts.zhatlas")); await FrameReady(); VerifyFrame();
        vm.Current = 1; vm.Select([Border()]);
        Check(Areas().Length == 2 && vm.PrepareMove().Apply(new(32, 0)), "Links after reopen");
        await FrameReady(); Check(At(398, 313).Id == west, "Wrong territory after reopen");
        // Exact legacy contours should upgrade on first move, but an explicit detach must stick.
        vm.Edit(() =>
        {
            vm.Layer.Items = vm.Layer.Items.Select(i => i.BorderIds == null ? i : i with
                { Text = "Territoire 1", BorderIds = null }).ToList();
        });
        await FrameReady(); vm.Select([Border()]);
        Check(vm.PrepareMove().Apply(new(-12, 0)) && Areas().Length == 2, "Legacy detection");
        await FrameReady(); vm.Select([At(180, 300)]);
        vm.Transform(vm.Independent); await FrameReady();
        vm.Select([Border()]);
        Check(vm.PrepareMove().Apply(new(-9, 0)) && Areas().Length == 1, "Reattached a detached region");
        await FrameReady(); VerifyFrame();
        // Two strokes joined across layers. Moving either one must carry both
        // common endpoints, and a single undo restores all three geometries.
        vm.Edit(() =>
        {
            Map.Layers.RemoveRange(1, Map.Layers.Count - 1);
            Map.Layers.Add(new Layer { Name = "A" });
        });
        await FrameReady(); vm.Current = 1; SetTool(Tool.Border);
        smooth = false; coastSide = CoastSide.Smaller;
        Tap(225, 192); Tap(520, 180); Tap(608, 347); Finish();
        await pendingFrontier; await FrameReady();
        vm.Edit(() => Map.Layers.Add(new Layer { Name = "B" })); vm.Current = 2;
        await FrameReady();
        Tap(608, 347); Tap(467, 443); Tap(224, 390); Tap(225, 192);
        await pendingFrontier; await FrameReady();
        Item Linked() => Map.Layers[2].Items.Single(i => i.Kind == Kind.Region);
        Check(Linked().BorderIds?.Length == 2, "Two-stroke border not detected");
        var original = Linked().Points;
        vm.Current = 1; SetTool(Tool.Select); vm.Select([Border()]);
        Check(vm.PrepareMove().Apply(new(35, 23)), "Joined move");
        await FrameReady();
        var second = Map.Layers[2].Items.Single(i => i.Kind == Kind.Border);
        Check(second.Points[0] == Border().Points[^1] && second.Points[^1] == Border().Points[0] &&
            !RegionLinks.SameContour(original, Linked().Points), "Detached join");
        vm.Undo(); await FrameReady();
        Check(Linked().Points.SequenceEqual(original), "Cross-layer undo");
        File.WriteAllText(Here("links.txt"), $"Linked split, names, undo/redo, drag, lock, island, three bridges, river move, reopen, legacy, detach and shared endpoints across layers OK. First node release {time.Elapsed.TotalMilliseconds:F1} ms.");
        vm.Dirty = false;
    }
}
