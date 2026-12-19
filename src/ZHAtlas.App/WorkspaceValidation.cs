using System.Diagnostics;
using System.Windows.Automation;
using System.Windows.Threading;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // Validation workspace only. Use bundled maps and the isolated in-memory settings.
    async Task ValidateWorkspaceDesign(string folder, Func<string, Task> capture, Action<FrameworkElement, string> snapshot, bool transitions)
    {
        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException("Workspace UX · " + detail);
        }
        static IEnumerable<T> Find<T>(DependencyObject node, string name = "") where T : FrameworkElement
        {
            if (node is T child && (name.Length == 0 || name == child.Name)) yield return child;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                foreach (var item in Find<T>(VisualTreeHelper.GetChild(node, i), name)) yield return item;
        }
        T Control<T>(string name, FrameworkElement? root = null) where T : FrameworkElement
        {
            var frame = root ?? (FrameworkElement)Content;
            frame.UpdateLayout();
            return Find<T>(frame, name).FirstOrDefault() ?? throw new InvalidDataException("Missing control " + name);
        }
        static void Click(Button b)
        {
            Require(b.IsEnabled, "Disabled command " + b.Name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void Press(UIElement node, Key key)
        {
            var source = PresentationSource.FromVisual(node);
            node.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source!, Environment.TickCount, key)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }
        static async Task WaitUntil(Func<bool> ready, string reason)
        {
            var sw = Stopwatch.StartNew();
            while (!ready())
            {
                if (sw.Elapsed.TotalSeconds > 25) throw new TimeoutException(reason);
                await Task.Delay(35);
            }
        }
        async Task GalleryReady()
        {
            await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
            await WaitUntil(() => pendingIcons.Count == 0, "Loading gallery");
        }
        async Task Modal(Action show, Func<Window, Task> inspect, Window? owner = null)
        {
            Exception? error = null;
            var op = Dispatcher.InvokeAsync<Task>(async () =>
            {
                var w = (owner ?? this).OwnedWindows.OfType<Window>().Last();
                try { w.UpdateLayout(); await inspect(w); }
                catch (Exception ex) { error = ex; }
                finally { if (w.IsVisible) w.Close(); }
            }, DispatcherPriority.ApplicationIdle);
            show();
            await op.Task.Unwrap().WaitAsync(TimeSpan.FromSeconds(30));
            if (error != null) throw new InvalidOperationException("Dialog exercise", error);
        }

        static string Digest(System.Windows.Media.Imaging.BitmapSource bitmap)
        {
            int stride = bitmap.PixelWidth * 4;
            byte[] data = new byte[stride * bitmap.PixelHeight];
            bitmap.CopyPixels(data, stride, 0);
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
        }

        string Pixels() => Digest(surface!);

        if (args.Contains("--path-colors"))
        {
            var atlas = BellandeTerrain();
            atlas.Layers[1].Name = "Voies";
            var scenery = new Layer { Name = "Paysages" };
            atlas.Layers.Add(scenery);
            scenery.Items.AddRange([
                new() { Kind = Kind.Stamp, Asset = "zh-woodlands-ridge", Size = 137, Points = [new(247, 182)] },
                new() { Kind = Kind.Stamp, Asset = "zh-alpine-village", Size = 124, Points = [new(628, 177)] },
                new() { Kind = Kind.Stamp, Asset = "zh-forest", Size = 128, Points = [new(555, 455)] },
                new() { Kind = Kind.Stamp, Asset = "zh-alpine-village", Size = 109, Points = [new(201, 421)] }
            ]);
            Start(atlas); vm.Current = 1; Refresh(); Fit(); await FrameReady();
            SetTool(Tool.River); lineSize = 32;
            AddLandVertex(new(403, 117)); AddLandVertex(new(358, 185)); AddLandVertex(new(406, 287));
            AddLandVertex(new(378, 346)); AddLandVertex(new(446, 451)); AddLandVertex(new(397, 615));
            if (draft.Count > 0) Finish();
            await FrameReady();
            roadStyle = PathStyle.Dirt; SetTool(Tool.Road); lineSize = 17;
            AddLandVertex(new(197, 443)); AddLandVertex(new(301, 379)); AddLandVertex(new(458, 344));
            Control<TextBox>("ToolColor").Text = "#73452B";
            Require(overlay.Children.OfType<System.Windows.Shapes.Polyline>().Any(line =>
                line.Stroke is SolidColorBrush brush && brush.Color == Brush("#73452B").Color), "Live guide");
            Control<TextBox>("ToolColor").Text = DefaultInk(PathStyle.Dirt, Kind.Road);
            AddLandVertex(new(574, 271)); AddLandVertex(new(628, 198)); Finish();
            await FrameReady();
            roadStyle = PathStyle.Railway; SetTool(Tool.Road);
            lineSize = 10; railBridge = new(1.4f, 2.5f, 6); islandBridges = true;
            AddLandVertex(new(184, 289)); AddLandVertex(new(906, 260));
            await FrameReady();
            Item Stroke(PathStyle style) => vm.Layer.Items.Single(i => i.Style == style);
            Require(Stroke(PathStyle.Railway).IslandRail && Stroke(PathStyle.River).Pressure != null &&
                Control<ComboBox>("ExistingPath").Items.Count == 2, "Path list / bridge / downstream profile");
            await capture("paths");
            var log = new List<string>();
            const string savedInk = "#A55435";
            async Task Retouch(PathStyle style, string paint, float width, int alpha, int scale, string shot)
            {
                Item original = Stroke(style);
                int depth = vm.UndoCount, stampRevision = revision;
                bool dirty = vm.Dirty;
                string initial = Pixels();
                Click(Control<Button>("PathAppearance"));
                Require(appearance?.Source == original.Id, "Opening the chosen path");
                var color = Control<TextBox>("PathColor");
                var spectrum = Control<ColorSpectrum>("PathSpectrum");
                color.Text = "#0";
                Require(!Control<Button>("ApplyStyle").IsEnabled && !Control<Button>("SaveColor").IsEnabled, "Invalid path hex");
                color.Text = "#FF0000";
                Press(Control<FrameworkElement>("SpectrumHue", spectrum), Key.Right);
                Require(color.Text == "#FF0400", "Keyboard spectrum on " + style);
                if (style == PathStyle.Railway)
                {
                    color.Text = savedInk;
                    Click(Control<Button>("SaveColor"));
                }
                else
                {
                    Click(Control<Button>("SavedColor"));
                    Require(color.Text == savedInk, "Swatch from railway");
                }
                color.Text = paint;
                await FrameReady();
                string painted = Pixels();
                Require(painted != initial, "Tint preview on " + style);
                Control<Slider>("PathSize").Value = width; await FrameReady();
                string wide = Pixels();
                Require(wide != painted, "Width preview on " + style);
                Control<Slider>("PathOpacity").Value = alpha; await FrameReady();
                string dim = Pixels();
                Require(dim != wide, "Opacity preview on " + style);
                Control<Slider>("PathTextureScale").Value = scale; await FrameReady();
                string updated = Pixels();
                Require(updated != dim, "Pattern preview on " + style);
                var live = Control<CheckBox>("LiveStyle");
                var peer = new System.Windows.Automation.Peers.CheckBoxAutomationPeer(live);
                var toggle = (System.Windows.Automation.Provider.IToggleProvider)peer;
                toggle.Toggle(); await FrameReady();
                Require(Pixels() == initial, "Original view");
                toggle.Toggle(); await FrameReady();
                Require(Pixels() == updated && vm.Dirty == dirty && stampRevision == revision &&
                    vm.UndoCount == depth && ReferenceEquals(Stroke(style), original), "Only independent previews");
                await capture(shot);
                Click(Control<Button>("ApplyStyle")); await FrameReady();
                Require(appearance == null && Pixels() == updated && vm.UndoCount == depth + 1 &&
                    Stroke(style) == (original with { Color = paint, Size = width, Opacity = alpha / 100f, TextureScale = scale / 100f }),
                    "Exact apply for " + style);
                vm.Undo(); await FrameReady();
                Require(Pixels() == initial && Stroke(style) == original, "Undo for " + style);
                vm.Redo(); await FrameReady();
                Require(Pixels() == updated, "Redo for " + style);
                log.Add($"{style}: hue, width, opacity, pattern, original, apply, undo and redo OK");
            }
            await Retouch(PathStyle.Railway, savedInk, 13, 94, 127, "rail");
            SetTool(Tool.Select); vm.Select([Stroke(PathStyle.Dirt)]); ToolPanel();
            await Retouch(PathStyle.Dirt, "#87552E", 20, 92, 145, "road");
            SetTool(Tool.River);
            await Retouch(PathStyle.River, "#278B94", 36, 96, 80, "river");
            string reference = Pixels();
            int prior = vm.UndoCount;
            Click(Control<Button>("PathAppearance"));
            for (int j = 1; j <= 75; j++) Control<Slider>("PathOpacity").Value = j;
            Press(viewport, Key.Escape); await DetailReady();
            Require(appearance == null && Pixels() == reference && prior == vm.UndoCount, "Cancel while rendering");
            Click(Control<Button>("PathAppearance"));
            Control<Slider>("PathOpacity").Value = 0;
            Click(Control<Button>("ApplyStyle")); await FrameReady();
            Click(Control<Button>("PathAppearance"));
            Require(Control<Slider>("PathOpacity").Value == 0, "Find invisible path");
            Click(Control<Button>("CancelStyle"));
            vm.Undo(); await FrameReady();
            Require(Pixels() == reference, "Restore hidden path");
            AtlasFile.Save(Path.Combine(folder, "Traces.zhatlas"), Map, Exporter.Preview(Map));
            Exporter.Save(Path.Combine(folder, "Traces.png"), Map, new(1320, 912));
            vm.Dirty = false;

            async Task UsePalette(string prefix, Window? owner = null, bool accept = true, bool snapPalette = false)
            {
                var field = Control<TextBox>(prefix + "Color", owner);
                string original = field.Text;
                await Modal(() => Click(Control<Button>(prefix + "Palette", owner)), w =>
                {
                    var hex = Control<TextBox>("PickerColor", w);
                    var ok = Find<Button>(w).Single(b => b.IsDefault);
                    hex.Text = "#12";
                    Require(!ok.IsEnabled, "Invalid color blocked");
                    Click(Control<Button>("SavedColor", w));
                    Require(hex.Text == savedInk && field.Text == original, "Shared color without early change");
                    if (snapPalette) { w.UpdateLayout(); snapshot((FrameworkElement)w.Content, "picker"); }
                    if (accept) Click(ok);
                    return Task.CompletedTask;
                }, owner);
                Require(field.Text == (accept ? savedInk : original), "Accepted/cancelled " + prefix);
            }
            foreach (var tool in new[] { Tool.Road, Tool.River, Tool.Line, Tool.Border, Tool.Region, Tool.Light, Tool.Text, Tool.Paint })
            {
                if (tool == Tool.Paint) texture = "";
                SetTool(tool);
                if (tool == Tool.Road)
                {
                    await UsePalette("Tool", accept: false, snapPalette: true);
                    roadStyle = PathStyle.Cobbles; SetTool(tool);
                }
                await UsePalette("Tool");
                Require(ink == savedInk, "Tool palette " + tool);
            }
            SetTool(Tool.Line);
            await UsePalette("Tool");
            Place(Make([new(173, 408), new(331, 336)]) with { Dashed = true });
            Click(Control<Button>("PathAppearance"));
            Require(Control<TextBox>("PathColor").Text == savedInk &&
                !Find<Slider>(appearance!.Left, "PathTextureScale").Any(), "Plain stroke without pattern");
            Control<TextBox>("PathColor").Text = "#008855";
            Click(Control<Button>("CancelStyle"));
            vm.Undo(); await FrameReady();
            Require(Pixels() == reference, "Undo extra line");
            await Modal(MapOptions, w => UsePalette("Grid", w));
            await Modal(() => Properties(Stroke(PathStyle.River)), w => UsePalette("Property", w));
            Width = MinWidth; Height = MinHeight;
            En = true;
            await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
            SetTool(Tool.Road);
            Click(Control<Button>("PathAppearance"));
            Require(viewport.ActualWidth > 460 && Control<Button>("ApplyStyle").IsVisible, "Compact path inspector");
            await capture("path-compact");
            Click(Control<Button>("CancelStyle"));
            SetTool(Tool.Text);
            await Modal(() => EditTextDialog(Make([new(352, 361)]) with { Text = "Bellande" }, true), w => UsePalette("Text", w));
            var testMap = BellandeTerrain();
            testMap.World.Add(new("Royaume", "Bellande", "", new(300, 200), false, 1000));
            Start(testMap); Fit(); await FrameReady();
            var region = new Item { Kind = Kind.Region, Points = [new(255, 200), new(255, 350), new(405, 350)] };
            await Modal(() => EditTerritory(this, region), w => UsePalette("History", w));
            SetTool(Tool.Region); Place(region);
            SetTool(Tool.Select); vm.Select([region]); ToolPanel();
            Click(Control<Button>("TerritoryAppearance"));
            Click(Control<Button>("SavedColor"));
            Require(Control<TextBox>("RegionColor").Text == savedInk, "Railway swatch on a second map");
            Click(Control<Button>("CancelStyle"));
            log.Add("Zero opacity, render cancellation, line, eight drawing tools, grid, properties, type, dated territory, second project and personal swatch OK");
            File.WriteAllLines(Path.Combine(folder, "path-colors.txt"), log);
            vm.Dirty = false;
            return;
        }

        if (args.Contains("--appearance"))
        {
            var atlas = BellandeTerrain();
            atlas.Name = "Les marches de Bellande";
            Start(atlas); Fit(); await FrameReady();
            Require(Icon is System.Windows.Media.Imaging.BitmapFrame { Decoder.Frames.Count: 12 }, "Window icon frames");
            SetTool(Tool.Border);
            coastSide = CoastSide.Both;
            smooth = false;
            Control<TextBox>("TerritoryName").Text = "Belmont";
            await DetailReady();
            await WaitUntil(() => !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt), "Coastal snap disabled by Alt");
            foreach (var point in new Pt[] { new(340, 59), new(288, 178), new(352, 310), new(275, 475), new(323, 601) })
                AddLandVertex(point);
            await pendingFrontier;
            await FrameReady();
            Item[] Regions() => vm.Layer.Items.Where(i => i.Kind == Kind.Region).ToArray();
            Item Stroke() => vm.Layer.Items.Single(i => i.Kind == Kind.Border);
            Require(Regions().Length == 2, $"Initial coastal split · {status.Text} · {draft.Count} vertices at zoom {zoom}");
            var first = Regions()[0];
            var second = Regions()[1];
            var stroke = Stroke();
            Require(first.Text == "Belmont" && second.Text == "Belmont (2)" && recentTerritory == first.Id, "Initial sides");
            int depth = vm.UndoCount;
            await capture("created");
            string? pendingPixels = null;
            async Task EditStyle(Action<Window> action, bool commit = true, string? screenshot = null)
            {
                Click(Control<Button>("TerritoryAppearance"));
                Require(appearance != null, "Opening in-place editor");
                action(this);
                await FrameReady();
                if (screenshot != null)
                {
                    await capture(screenshot);
                    if (screenshot == "style") pendingPixels = Pixels();
                }
                Click(Control<Button>(commit ? "ApplyStyle" : "CancelStyle"));
                await FrameReady();
                Require(appearance == null, "Returning to workspace");
            }

            bool dirty = vm.Dirty;
            int originalRevision = revision;
            string originalPixels = Pixels();
            Click(Control<Button>("TerritoryAppearance"));
            Require(appearance != null && viewport.IsVisible && viewport.ActualWidth > 460, "Map visible");
            var plane = Control<ColorSpectrum>("RegionSpectrum");
            var hex = Control<TextBox>("RegionColor");
            hex.Text = "#FF0000";
            Press(Control<FrameworkElement>("SpectrumSV", plane), Key.Left);
            Require(hex.Text == "#FF0303", "HSV saturation");
            hex.Text = "#FF0000";
            Press(Control<FrameworkElement>("SpectrumHue", plane), Key.Right);
            Require(hex.Text == "#FF0400", "HSV hue");
            hex.Text = "#338D85";
            Click(Control<Button>("SaveColor"));
            Require(!Control<Button>("SaveColor").IsEnabled && new ColorPalette(PaletteFile).Colors.SequenceEqual(["#338D85"]),
                "Personal palette saved independently");
            await FrameReady();
            string recolored = Pixels();
            Require(recolored != originalPixels && Regions()[0] == first, "Real map preview");
            var fillSlider = Control<Slider>("RegionFill");
            // Spread a continuous edit across dispatcher turns. At least one
            // intermediate ticket must reach the real map before the final value.
            var sweep = Stopwatch.StartNew();
            long previousTicket = displayed;
            int presented = 0;
            for (int j = 1; j <= 80; j++)
            {
                fillSlider.Value = j;
                await Task.Delay(7);
                if (displayed != previousTicket)
                {
                    presented++;
                    previousTicket = displayed;
                }
            }
            await FrameReady();
            sweep.Stop();
            Require(presented > 1 && appearance!.Draft[first.Id].FillOpacity == .8f, "Continuous map updates");
            File.WriteAllText(Path.Combine(folder, "sweep.txt"),
                $"80 slider updates, {presented} distinct WPF bitmap updates observed during {sweep.Elapsed.TotalMilliseconds:F1} ms, 1000x640.");
            string filled = Pixels();
            Require(filled != recolored, "Fill preview");
            Control<Slider>("RegionOpacity").Value = 67;
            await FrameReady();
            string faded = Pixels();
            Require(faded != filled, "Opacity preview");
            var live = Control<CheckBox>("LiveStyle");
            void ToggleOriginal()
            {
                var peer = new System.Windows.Automation.Peers.CheckBoxAutomationPeer(live);
                ((System.Windows.Automation.Provider.IToggleProvider)peer).Toggle();
            }
            ToggleOriginal();
            await FrameReady();
            await capture("compare");
            Require(!appearance!.Live && Pixels() == originalPixels, $"Compare original {live.IsChecked}/{appearance.Live} {Pixels()} {originalPixels}");
            ToggleOriginal();
            await FrameReady();
            Require(appearance.Live && Pixels() == faded, "Restore preview");
            Click(Control<Button>("BorderTab"));
            Click(Control<Button>("SavedColor"));
            Require(Control<TextBox>("BorderColor").Text == "#338D85", "Swatch reused on a border");
            Control<Slider>("BorderSize").Value = 11.5;
            await FrameReady();
            var wider = Pixels();
            Require(wider != faded && Stroke() == stroke, "Live border");
            Control<Slider>("BorderOpacity").Value = 33;
            await FrameReady();
            Require(Pixels() != wider, "Stroke opacity");
            Control<TextBox>("BorderColor").Text = "#512044";
            Click(Control<Button>("SaveColor"));
            Control<Slider>("BorderOpacity").Value = 91;
            await FrameReady();
            await capture("live-border");
            Click(Control<Button>("RegionTab"));
            hex.Text = "#C8783B";
            Click(Control<Button>("SaveColor"));
            Click(Control<Button>("RemoveColor"));
            Require(new ColorPalette(PaletteFile).Colors.SequenceEqual(["#338D85", "#512044"]), "Remove saved swatch");
            hex.Text = "#338D85";
            await FrameReady();
            await capture("live-region");
            ZoomAt(2.4, Screen(new(448, 332))); await DetailReady();
            Require(detailImage.Source != null, "Detailed preview at zoom");
            var atZoom = Digest(detailSurface!);
            hex.Text = "#B25386";
            await DetailReady();
            Require(detailImage.Source != null && Digest(detailSurface!) != atZoom, "Detailed preview changed");
            await capture("live-zoom");
            Fit();
            Require(vm.Dirty == dirty && revision == originalRevision && vm.UndoCount == depth && Stroke() == stroke &&
                Regions()[0] == first, "Draft never entered the source project");
            for (int j = 1; j <= 80; j++) fillSlider.Value = j;
            Press(viewport, Key.Escape);
            await DetailReady();
            Require(appearance == null && Pixels() == originalPixels && vm.UndoCount == depth &&
                Stroke() == stroke && Regions()[0] == first && vm.Dirty == dirty && revision == originalRevision, "Cancel during render");
            await EditStyle(w =>
            {
                var stored = Find<Button>(w, "SavedColor").ToList();
                Require(stored.Count == 2 && (string?)stored[0].Tag == "#338D85", "Palette survived cancel");
                Click(stored[0]);
            }, false);
            Require(Pixels() == originalPixels, "Explicit cancel");
            await EditStyle(w =>
            {
                Control<Slider>("RegionFill", w).Value = 0;
                Click(Control<Button>("BorderTab", w));
                Control<Slider>("BorderSize", w).Value = 11.5;
                Control<Slider>("BorderOpacity", w).Value = 87;
                Control<TextBox>("BorderColor", w).Text = "#512044";
            });
            await FrameReady();
            Require(vm.UndoCount == depth + 1 && Stroke() == (stroke with { Size = 11.5f, Opacity = .87f, Color = "#512044" })
                && Regions()[0] == (first with { FillOpacity = 0 }) && Regions()[1] == second, "Atomic edit");
            UndoGesture(); await FrameReady();
            Require(Stroke() == stroke && Regions()[0] == first, "Atomic undo");
            await EditStyle(w => Require(Control<Slider>("BorderSize", w).Value == stroke.Size, "Undo refreshed the editor"), false);
            Click(redoButton); await FrameReady();
            Require(Stroke().Size == 11.5 && Regions()[0].FillOpacity == 0, "Atomic redo");

            SetTool(Tool.Select); vm.Select([Stroke()]); ToolPanel();
            await capture("selected");
            await EditStyle(w =>
            {
                Click(Control<Button>("RegionTab", w));
                var choose = Control<ComboBox>("RegionPicker", w);
                Require(choose.Items.Count == 2 && Control<Slider>("RegionFill", w).Value == 0, "Transparent side reachable");
                var color = Control<TextBox>("RegionColor", w);
                color.Text = "#7";
                Require(!choose.IsEnabled && !Control<Button>("ApplyStyle", w).IsEnabled, "Invalid color blocks applying and switching");
                color.Text = "#338D85";
                Control<Slider>("RegionFill", w).Value = 64;
                Control<Slider>("RegionSize", w).Value = 6;
                Control<Slider>("RegionOpacity", w).Value = 81;
                choose.SelectedIndex = 1;
                Require(Control<TextBox>("RegionColor", w).Text == second.Color, "Independent side");
                Control<TextBox>("RegionColor", w).Text = "#C8783B";
                Control<TextBox>("RegionName", w).Text = "Les Éperons";
                Control<Slider>("RegionFill", w).Value = 42;
                choose.SelectedIndex = 0;
                Require(Control<TextBox>("RegionColor", w).Text == "#338D85", "Retained draft");
            }, screenshot: "style");
            await FrameReady();
            Require(pendingPixels == Pixels(), "Preview and committed surface differ");
            Require(Regions()[0] == (first with { Color = "#338D85", FillOpacity = .64f, Size = 6, Opacity = .81f }) &&
                Regions()[1] == (second with { Color = "#C8783B", FillOpacity = .42f, Text = "Les Éperons" }) &&
                vm.UndoCount == depth + 2, "Both sides applied");
            SetTool(Tool.Border);
            await capture("result");
            string file = Path.Combine(folder, "Palette.zhatlas");
            AtlasFile.Save(file, Map, Exporter.Preview(Map));
            Exporter.Save(Path.Combine(folder, "Palette.png"), Map, new(1320, 912));
            Start(AtlasFile.Load(file, Library), file); Fit(); await FrameReady();
            SetTool(Tool.Border);
            var oldRegion = Control<ComboBox>("ExistingTerritory");
            Require(oldRegion.Items.Count == 3, "Objects on reopen");
            oldRegion.SelectedIndex = 2;
            await EditStyle(w =>
            {
                Require(Control<Slider>("RegionFill", w).Value == 64 && Control<Slider>("BorderSize", w).Value == 11.5,
                    "Reopened parameters");
                Control<Slider>("BorderOpacity", w).Value = 0;
                Control<Slider>("RegionOpacity", w).Value = 0;
            });
            await FrameReady();
            Require(Stroke().Opacity == 0 && Regions()[0].Opacity == 0, "Transparent pair");
            await EditStyle(w =>
            {
                Control<Slider>("RegionOpacity", w).Value = 81;
                Control<Slider>("BorderOpacity", w).Value = 87;
            });
            await FrameReady();
            Require(Regions()[0].Opacity == .81f && Stroke().Opacity == .87f && Regions()[0].BorderIds!.Single() == Stroke().Id, "Recovery");
            vm.Edit(() =>
            {
                var slot = vm.Layer.Items.IndexOf(Stroke());
                vm.Layer.Items[slot] = Stroke() with { Locked = true };
            });
            await FrameReady();
            SetTool(Tool.Select); vm.Select([Regions()[0]]); ToolPanel();
            await EditStyle(w =>
            {
                Require(!Control<Slider>("BorderSize", w).IsEnabled && Control<Slider>("RegionFill", w).IsEnabled, "Lock");
                Control<Slider>("RegionFill", w).Value = 55;
            });
            Require(Regions()[0].FillOpacity == .55f && Stroke().Locked, "Locked line preserved");
            SwitchPlayer(true);
            Require(!Find<Button>(inspector, "TerritoryAppearance").Any(), "No player controls");
            // Two different layers contribute strokes to the same loop.
            Start(BellandeTerrain()); Fit(); await FrameReady();
            SetTool(Tool.Border);
            smooth = false;
            coastSide = CoastSide.Smaller;
            AddLandVertex(new(225, 192)); AddLandVertex(new(520, 180)); AddLandVertex(new(608, 347)); Finish();
            await pendingFrontier; await FrameReady();
            await EditStyle(w =>
            {
                Require(!Find<Slider>(w, "RegionFill").Any(), "Standalone border");
                Control<Slider>("BorderSize", w).Value = 3;
            });
            await FrameReady();
            vm.Edit(() => Map.Layers.Add(new Layer { Name = "Traverses" }));
            vm.Current = 2; SetTool(Tool.Border); smooth = false; await FrameReady();
            AddLandVertex(new(608, 347)); AddLandVertex(new(467, 443)); AddLandVertex(new(224, 390)); AddLandVertex(new(225, 192));
            await pendingFrontier; await FrameReady();
            var ring = Regions().Single();
            Require(ring.BorderIds?.Length == 2, "Joined loop");
            await EditStyle(w =>
            {
                Click(Control<Button>("BorderTab", w));
                var pick = Control<ComboBox>("BorderPicker", w);
                Control<Slider>("BorderSize", w).Value = 12;
                pick.SelectedIndex = 1;
                Require(Control<Slider>("BorderSize", w).Value == 3, "Second boundary");
                Control<Slider>("BorderSize", w).Value = 8;
                Control<Slider>("RegionFill", w).Value = 45;
            });
            await FrameReady();
            Require(Stroke().Size == 12 && Map.Layers[1].Items.Single().Size == 8 && Regions()[0].FillOpacity == .45f, "Multi-stroke apply");
            vm.Undo(); await FrameReady();
            Require(Map.Layers[1].Items.Single().Size == 3 && Regions()[0] == ring, "Cross-layer undo");
            SetTool(Tool.Region);
            AddLandVertex(new(135, 235)); AddLandVertex(new(180, 266)); AddLandVertex(new(129, 314)); Finish();
            await FrameReady();
            await EditStyle(w =>
            {
                Require(!Find<Slider>(w, "BorderSize").Any(), "Free polygon");
                Control<Slider>("RegionFill", w).Value = 76;
                Control<Slider>("RegionSize", w).Value = 5.5;
            });
            Require(Regions().Single(i => i.Id == recentTerritory) is { FillOpacity: .76f, Size: 5.5f }, "Updated free polygon");
            Width = MinWidth; Height = MinHeight;
            En = true;
            await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
            await EditStyle(w =>
            {
                Require(viewport.ActualWidth > 460 && Control<Button>("ApplyStyle").IsVisible, "Compact preview");
                Require(Find<Button>(w, "SavedColor").Count() == 2, "Palette on a second map");
            }, false, "live-compact");
            File.WriteAllText(Path.Combine(folder, "appearance.txt"),
                "Live viewport pixels, opacity, fill, zoom, original comparison, keyboard spectrum, personal palette add/remove and reload, compact layout, cancel during rendering, 12 icon frames, traced and selected, undo/redo, shared border, two fills, color validation, reload, zero opacity, locked stroke, player, open line, cross-layer loop and free polygon OK.");
            vm.Dirty = false;
            return;
        }

        if (transitions)
        {
            var map = new Map { Width = 1200, Height = 750 };
            map.Layers[0].Items.Add(new() { Kind = Kind.Land, Size = 860, Points = [new(600,375)] });
            var track = new Item { Kind = Kind.Road, Style = PathStyle.Railway, Clip = ZHAtlas.Core.Clip.Land,
                Size = 23, Points = [new(315, 340), new(810, 325)] };
            var city = new Item { Kind = Kind.Stamp, Asset = "zh-alpine-village", Size = 145, Points = [new(430,210)] };
            var tree = city with { Asset = "zh-woodlands-ridge", Id = Guid.NewGuid(), Size = 112, Points = [new(570,475)] };
            var locked = city with { Locked = true, Id = Guid.NewGuid(), Points = [new(740,220)] };
            map.Layers.Add(new() { Name = "Raccords", Items = [track, city, tree, locked] });
            Start(map); Fit(); await FrameReady();
            SetTool(Tool.Select);
            async Task Adjust(bool rail, bool apply, string? picture = null)
            {
                ToolPanel();
                var open = Control<Button>(rail ? "RailTransition" : "GroundBlend", inspector);
                await Modal(() => Click(open), async w =>
                {
                    var sample = Control<Image>("SurfaceSample", w);
                    await WaitUntil(() => sample.Source != null, "Surface preview");
                    var before = sample.Source;
                    var active = Control<CheckBox>("SurfaceEnabled", w);
                    if (active.IsChecked == false)
                    {
                        active.IsChecked = true;
                        active.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    }
                    if (rail)
                    {
                        Control<Slider>("TrackWidth", w).Value = 8;
                        Control<Slider>("DeckWidth", w).Value = 137;
                        Control<Slider>("Approach", w).Value = 2.5;
                        Control<Slider>("PierSpacing", w).Value = 4;
                    }
                    else
                    {
                        if (!apply) Control<ComboBox>("SoilSample", w).SelectedIndex = 2;
                        Control<Slider>("Fade", w).Value = 82;
                        Control<Slider>("Depth", w).Value = 37;
                        Control<Slider>("Tint", w).Value = 45;
                    }
                    await WaitUntil(() => sample.Source != before, "Refreshed preview");
                    w.UpdateLayout();
                    if (picture != null) snapshot((FrameworkElement)w.Content, picture);
                    Click(Find<Button>(w).Single(b => apply ? b.IsDefault : b.IsCancel));
                });
            }
            vm.Select([track]);
            await Adjust(true, false);
            Require(vm.UndoCount == 0 && vm.Layer.Items[0] == track, "Cancel modified a legacy track");
            await Adjust(true, true, "rail");
            await FrameReady(); VerifyFrame();
            Require(vm.Layer.Items[0].RailBridge == new RailBridgeSettings(1.37f, 2.5f, 4) && vm.Layer.Items[0].Size == 8, "Rail apply");
            vm.Undo(); await FrameReady(); Require(vm.Layer.Items[0] == track, "Rail undo");
            vm.Redo(); await FrameReady();
            vm.Select([city, tree, locked, vm.Layer.Items[0]]);
            await Adjust(false, false);
            Require(vm.Layer.Items[1] == city && Map.Land == "grass", "Preview ground leaked");
            await Adjust(false, true, "ground");
            await FrameReady(); VerifyFrame();
            Require(vm.Layer.Items[1].Grounding == new GroundingSettings(.82f,.37f,.45f)
                && vm.Layer.Items[2].Grounding == vm.Layer.Items[1].Grounding && vm.Layer.Items[2].Size == tree.Size
                && vm.Layer.Items[3] == locked && vm.Layer.Items[0].Grounding == null, "Ground batch");
            vm.Undo(); await FrameReady(); Require(vm.Layer.Items[1] == city && vm.Layer.Items[2] == tree, "Ground undo");
            vm.Redo(); await FrameReady(); VerifyFrame();
            string file = Path.Combine(folder, "Surface.zhatlas");
            AtlasFile.Save(file, Map, Exporter.Preview(Map)); vm.Dirty = false;
            LoadProject(file); await FrameReady(); VerifyFrame();
            Require(vm.Layer.Items[0].RailBridge?.Approach == 2.5f && vm.Layer.Items[1].Grounding?.Depth == .37f, "Persistence");
            roadStyle = PathStyle.Railway; SetTool(Tool.Road);
            Require(lineSize == 8, "Map scale");
            await Adjust(true, true); Require(Make([new(300,350),new(500,340)]).RailBridge?.DeckWidth == 1.37f, "New tracks");
            stamp = "zh-alpine-village"; SetTool(Tool.Stamp);
            await Adjust(false, true);
            Require(Make([new(250,250)]).Grounding?.Fade == .82f, "New stamps");
            SetTool(Tool.Biome);
            var forestType = Map.Biomes.First(b => b.Id == "bio-forest");
            await Modal(() => EditBiome(forestType, false), async w =>
            {
                Control<Slider>("BiomeTransition", w).Value = 80;
                Control<Slider>("BiomeSpacing", w).Value = 135;
                var neighbour = Control<ComboBox>("BiomeGroundPreview", w);
                neighbour.SelectedIndex = 2;
                neighbour.SelectedIndex = Map.Biomes.Where(b => b.Id != forestType.Id).ToList().FindIndex(b => b.Id == "bio-grass") + 1;
                await Task.Delay(210);
                w.UpdateLayout(); snapshot((FrameworkElement)w.Content, "forest");
                Click(Find<Button>(w).Single(b => b.IsDefault));
            });
            Require(Map.Biomes.Contains(forestType with { Transition = .8f, Spacing = 1.35f }), "Forest edit");
            vm.Undo(); await FrameReady(); Require(Map.Biomes.Contains(forestType), "Forest undo");
            vm.Dirty = false;
            File.WriteAllText(Path.Combine(folder, "transitions.txt"),
                "Rail/ground dialogs, defaults, live preview, cancel, new tools, biome spacing, neighbouring preview and transition, legacy selection, locked and mixed batch, undo, redo and reload OK.");
            return;
        }

        string descordia = Path.Combine(Root, "samples", "Descordia.zhatlas");
        string auriane = Path.Combine(Root, "samples", "Auriane.zhatlas");
        settings.Recent.AddRange([descordia, auriane]);
        settings.Folders[auriane] = "Royaumes";
        settings.Favorites.Add(descordia);
        Dashboard();
        await WaitUntil(() => demoImage != null && aurianeImage != null, "Map covers");
        Require(Control<Image>("HomeWordmark").Source.Width > 0, "Home branding");
        var query = Control<TextBox>("HomeSearch");
        int Recent() { UpdateLayout(); return Find<Button>((FrameworkElement)Content, "HomeProject").Count(); }
        Require(Recent() == 2, "Recent examples");
        async Task ChoosePaper(bool paper, bool confirm, string? shot = null)
        {
            bool before = settings.Paper;
            await Modal(SettingsDialog, w =>
            {
                var light = Control<RadioButton>("ThemePaper", w);
                var dark = Control<RadioButton>("ThemeCabinet", w);
                Require(light.IsChecked == before && dark.IsChecked == !before, "Initial appearance choice");
                if (shot != null) snapshot((FrameworkElement)w.Content, shot);
                (paper ? light : dark).IsChecked = true;
                Require(light.IsChecked == paper && dark.IsChecked == !paper, "Exclusive theme choices");
                if (confirm) Click(Find<Button>(w).Single(b => b.IsDefault));
                return Task.CompletedTask;
            });
            await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
            bool expected = confirm ? paper : before;
            Require(PaperMode == expected && settings.Paper == expected, "Theme selection or cancel");
            Require(JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!.Paper == expected, "Theme round trip");
            Require(Brush(Base).Color == Brush(expected ? "#D9D1C2" : "#171211").Color, "Surface tone");
            Require(Brush("#7650A5").Color == Color.FromRgb(118, 80, 165), "Project colors are literal");
        }
        Require(!JsonSerializer.Deserialize<Settings>("{}")!.Paper && !PaperMode, "Default dark theme");
        await capture("01-home");
        await ChoosePaper(true, false);
        await ChoosePaper(true, true, "settings-dark");
        await capture("home-paper");
        await ChoosePaper(false, true, "settings-paper");
        query = Control<TextBox>("HomeSearch");
        query.Text = "AURI";
        Require(Recent() == 1, "Home search");
        Click(Control<Button>("HomeFavorites"));
        Require(Recent() == 0, "Favorites intersection");
        query.Clear();
        Require(Recent() == 1, "Clear query");
        Click(Control<Button>("HomeFavorites"));
        Control<ComboBox>("HomeFolder").SelectedIndex = 1;
        Require(Recent() == 1, "Folder filter");

        await Modal(New, async w =>
        {
            var create = Find<Button>(w).Single(b => b.IsDefault);
            var state = Control<TextBlock>("PreviewState", w);
            var width = Control<TextBox>("NewWidth", w);
            var height = Control<TextBox>("NewHeight", w);
            var name = Control<TextBox>("NewMapName", w);
            void Snap(string file) { w.UpdateLayout(); snapshot((FrameworkElement)w.Content, file); }
            await WaitUntil(() => state.Text.Length == 0, "Initial format");
            Snap("02-new");
            name.Text = "";
            Require(!create.IsEnabled, "Empty name");
            name.Text = "Les rives de Vermeil";
            width.Text = "63";
            Require(!create.IsEnabled, "Invalid width");
            width.Text = "1600";
            Click(Find<Button>(w).Single(b => b.Content is "16:9"));
            Require(height.Text == "900", "Format ratio");
            Click(Control<Button>("SwapDimensions", w));
            Require(width.Text == "900" && height.Text == "1600", "Format swap");
            Click(Control<Button>("GenerateMode", w));
            var seed = Control<TextBox>("WorldSeed", w);
            seed.Text = "abc";
            Require(!create.IsEnabled, "Invalid seed");
            seed.Text = "127";
            seed.Text = "128";
            await WaitUntil(() => state.Text.Length == 0, "Generated preview");
            Snap("03-generated");
            Click(create);
        });
        Require(!home && Map.Width == 900 && Map.Height == 1600 && Map.Seed == 128 && Map.Name == "Les rives de Vermeil" &&
            Map.Layers.Any(l => l.Items.Count > 0), "Generated map");
        await WaitForLayerThumbnails();
        await capture("04-terrain");
        Click(Control<Button>("TerrainMode1")); Require(polygon && !bucket, "Closed outline");
        Click(Control<Button>("TerrainMode2")); Require(!polygon && bucket && sizeControl == null, "Flood");
        Click(Control<Button>("TerrainMode0")); Require(!polygon && !bucket && sizeControl != null, "Paint");
        var value = Control<TextBox>("ToolValue");
        value.Focus(); value.Text = "134"; Press(value, Key.Enter);
        Require(size == 134, "Numeric entry");
        value.Focus(); value.Text = "NaN"; Press(value, Key.Enter);
        Require(size == 134 && value.Text == "134", "Numeric safety");
        value.Focus(); value.Text = "231"; Press(value, Key.Escape);
        Require(size == 134 && value.Text == "134", "Cancel numeric entry");
        status.Text = "";
        vm.Dirty = false;
        Start(Generator.Descordia());
        SetTool(Tool.Stamp);
        await WaitForLayerThumbnails();
        await GalleryReady();
        await capture("05-stamps");
        var originalMap = Map;
        var beforeStyle = (vm.Dirty, vm.UndoCount, currentTool);
        var themePixels = Pixels();
        ZoomAt(1.35);
        var camera = (zoom, offsetX, offsetY);
        await ChoosePaper(true, true);
        await FrameReady();
        Require(camera == (zoom, offsetX, offsetY), "Changing theme preserves the camera");
        Require(ReferenceEquals(originalMap, Map) && beforeStyle == (vm.Dirty, vm.UndoCount, currentTool)
            && themePixels == Pixels(), "Changing theme preserves map, tool, pixels and history");
        Fit();
        await WaitForLayerThumbnails();
        await GalleryReady();
        await capture("stamps-paper");
        await ChoosePaper(false, true);
        await GalleryReady();
        await FrameReady();
        Require(themePixels == Pixels(), "Map intact on return to dark mode");
        var gallery = Control<TextBox>("GallerySearch");
        Click(Control<Button>("GalleryNext"));
        Require(stampPage == 1, "Next page");
        Click(Control<Button>("GalleryPrevious"));
        Require(stampPage == 0, "Previous page");
        Control<ComboBox>("GalleryCategory").SelectedIndex = 1;
        Require(Control<ComboBox>("GalleryPack").Items.Count > 1, "Filtered packs");
        Control<ComboBox>("GalleryPack").SelectedIndex = 1;
        Require(collection != "", "Selected pack");
        Click(Control<Button>("GalleryReset"));
        gallery.Text = "zzzz000unknown";
        Require(!Find<Button>(inspector, "GalleryPick").Any(), "No match");
        gallery.Text = "FORET";
        await GalleryReady();
        var forest = Find<Button>(inspector, "GalleryPick").FirstOrDefault(b => (string?)b.Tag == "zh-forest");
        Require(forest != null && forest == Control<Button>("GalleryPick"), "Exact name before pack");
        Click(forest!);
        Require(stamp == "zh-forest", "Choose stamp");
        Click(Control<Button>("GalleryCurrent"));
        await GalleryReady();
        Require(stampQuery == "" && collection == "", "Reveal current");
        SetTool(Tool.Paint);
        Control<TextBox>("GallerySearch").Text = "neige";
        await GalleryReady();
        var material = Control<Button>("GalleryPick");
        string picked = (string)material.Tag;
        Click(material);
        Require(texture == picked, "Choose material");
        await GalleryReady();
        SetTool(Tool.Biome);
        await capture("06-biomes");

        await Modal(QuickFind, w =>
        {
            var find = Control<TextBox>("CommandQuery", w);
            var list = Control<ListBox>("CommandList", w);
            find.Text = "zzzz000unknown";
            Require(list.Items.Count == 0, "Unknown action");
            find.Text = "foret";
            Require(list.Items.Count == 1, "Forest action");
            find.Text = "pont";
            w.UpdateLayout();
            snapshot((FrameworkElement)w.Content, "07-commands");
            Require(list.Items.Count >= 2, "Bridges");
            Press(find, Key.Down); Require(list.SelectedIndex == 1, "Keyboard navigation");
            find.Text = "ferree";
            Press(find, Key.Enter);
            return Task.CompletedTask;
        });
        Require(currentTool == Tool.Road && roadStyle == PathStyle.Railway, "Start railway");
        await capture("08-railway");
        Click(Control<Button>("FileMenu"));
        await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
        Require(activeActions is { IsOpen: true } && activeActions.Items.Count >= 8, "File menu");
        activeActions!.UpdateLayout();
        snapshot(activeActions, "09-file");
        activeActions.IsOpen = false;
        SetTool(Tool.Biome);
        await FrameReady();
        viewport.Focus();
        FocusNextArea(false);
        Require(leftToggle.IsKeyboardFocused, "Move from canvas to footer");
        FocusNextArea(true);
        Require(viewport.IsKeyboardFocused, "Return to canvas");
        var history = vm.UndoCount;
        var before = zoom;
        ZoomAt(2.5, new Point(126, 230));
        Pt Center() => World(new Point(viewport.ActualWidth * .5, viewport.ActualHeight * .5));
        var center = Center();
        foreach (var toggle in new[] { "ToolPanelToggle", "LayerPanelToggle", "FocusView", "FocusView",
                    "LayerPanelToggle", "ToolPanelToggle", "ToolNames", "ToolNames" })
        {
            Click(Control<Button>(toggle));
            await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
            Require(Math.Abs(zoom - before * 2.5) < .0001 && center.Distance(Center()) < .02, "Lost zoom · " + toggle);
        }
        ResetWorkspace(); Fit();
        Width = 1050; Height = 680;
        await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
        Require(!ShowStack && !layerHost!.IsVisible && inspector.IsVisible && Math.Abs(zoom - fit) < .001, "Compact layout");
        var compact = viewport.ActualWidth;
        Require(compactLogo.IsVisible && !Control<Image>("EditorWordmark").IsVisible, "Compact emblem");
        await capture("10-compact");
        var was = vm.Current;
        Click(Control<Button>("ActiveLayer"));
        await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
        var chooser = activeActions!;
        Require(chooser.Items.Count == Map.Layers.Count + 1, "Layer menu");
        snapshot(chooser, "10-layer-menu");
        chooser.IsOpen = false;
        ((MenuItem)chooser.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Require(vm.Current == Map.Layers.Count - 2 && vm.Current != was && !ShowStack, "Quick switch layer");
        Click(Control<Button>("LayerPanelToggle"));
        await WaitForLayerThumbnails();
        Require(layerHost!.IsVisible, "Restore stack");
        Width = MinWidth; Height = MinHeight;
        await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
        var last = buttons[Tool.Lore];
        Require(last.TranslatePoint(new Point(0, last.ActualHeight), workArea).Y <= workArea.ActualHeight + .5, "Last tool clipped");
        await capture("11-minimum");
        // Compare with the width of the actual name instead of assuming a minimum text length.
        var titleProbe = SingleLine(docTitle.Text, 14, Ink, true);
        titleProbe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Require(viewport.ActualWidth > 210 && docTitle.ActualWidth + 11 >= titleProbe.DesiredSize.Width,
            $"Minimum width, map {viewport.ActualWidth}, title {docTitle.ActualWidth}, need {titleProbe.DesiredSize.Width}");
        Require(vm.UndoCount == history, "Layout should not modify history");
        SwitchPlayer(true);
        Require(!ActionIndex().Any(a => a.Tool is Tool.Stamp or Tool.Select || a.Label.Contains("Objets")), "Player commands");
        await capture("12-player");
        SwitchPlayer(false);
        En = true; names.Clear(); pluginCatalog?.Reload(En); Width = 1280; Height = 800; Editor();
        ResetWorkspace();
        SetTool(Tool.Stamp); await GalleryReady();
        Control<TextBox>("GallerySearch").Text = "foret";
        await GalleryReady();
        Require((string?)Control<Button>("GalleryPick").Tag == "zh-forest", "French search in English UI");
        await WaitForLayerThumbnails();
        Require(!compactLogo.IsVisible && Control<Image>("EditorWordmark").IsVisible, "Full branding");
        await capture("13-english");
        await Modal(QuickFind, w =>
        {
            var find = Control<TextBox>("CommandQuery", w);
            find.Text = "forest"; Press(find, Key.Enter);
            return Task.CompletedTask;
        });
        Require(currentTool == Tool.Biome, "English command");
        vm.Dirty = false;
        File.WriteAllText(Path.Combine(folder, "workspace.txt"),
            $"Home filters, format, invalid fields, preview, terrain modes, numeric values, gallery paging, filters and pick, " +
            $"quick find, commands, menu, center and zoom, layout and player checked FR/EN. Compact workspace {compact} DIP.");
    }
}
