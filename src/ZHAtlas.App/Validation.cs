using System.Diagnostics;
using System.Windows.Threading;
using SkiaSharp;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // Test process only. Use a fresh child directory and never modify the user's preferences.
    async void ValidateWorkspace(string parent)
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetFullPath(parent), "check-" + Guid.NewGuid().ToString("N"))).FullName;
        string FileAt(string name) => Path.Combine(folder, name);
        recovery = FileAt("recovery-test.zhatlas");
        pluginFolder = FileAt("Plugins");
        try
        {
            void Snapshot(FrameworkElement panel, string name)
            {
                if (Window.GetWindow(panel) is PackBrowser browser) browser.WaitForVisibleIcons();
                var render = new RenderTargetBitmap((int)panel.ActualWidth, (int)panel.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                render.Render(panel);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(render));
                using var stream = File.Create(FileAt(name + ".png")); png.Save(stream);
            }
            async Task Capture(string name)
            {
                await FrameReady();
                await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
                Snapshot((FrameworkElement)Content, name);
            }
            static IEnumerable<T> Nodes<T>(DependencyObject root)
            {
                if (root is T item) yield return item;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                    foreach (var child in Nodes<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
            }
            void CheckWindow(string name, Action show, bool accept = false)
            {
                Exception? failure = null;
                var op = Dispatcher.InvokeAsync(() =>
                {
                    var w = OwnedWindows.OfType<Window>().Last();
                    try
                    {
                        w.UpdateLayout();
                        Snapshot((FrameworkElement)w.Content, name);
                        if (w is PackBrowser plugins) ExercisePlugins(plugins, name, Snapshot);
                        if (accept)
                        {
                            var button = Nodes<Button>(w).Single(b => b.IsDefault);
                            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        }
                    }
                    catch (Exception e) { failure = e; }
                    finally { if (w.IsVisible) w.Close(); }
                }, DispatcherPriority.ApplicationIdle);
                show();
                if (op.Status != DispatcherOperationStatus.Completed || failure != null) throw new InvalidOperationException(name, failure);
            }
            if (args.Contains("--workspace") || args.Contains("--transitions") || args.Contains("--appearance") || args.Contains("--path-colors"))
            {
                await ValidateWorkspaceDesign(folder, Capture, Snapshot, args.Contains("--transitions"));
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--ground"))
            {
                await ValidateTextureOrder(Capture, folder);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--layers"))
            {
                await ValidateLayers(folder, Capture);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--placement"))
            {
                await ValidatePlacement(folder, Capture);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--biomes"))
            {
                await ValidateBiomes(folder, Capture, CheckWindow);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--divide"))
            {
                await ValidateDivision(folder, Capture);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--islands"))
            {
                await ValidateIslands(folder, Capture);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--links"))
            {
                await ValidateLinks(folder, Capture);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--coasts"))
            {
                await ValidateCoasts(folder, Capture);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--routes"))
            {
                await ValidateRoutes(folder, Capture);
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--plugins"))
            {
                Dashboard(); await Capture("home");
                CheckWindow("plugins", PluginsDialog);
                File.WriteAllText(FileAt("ok.txt"), $"Plugins {Plugins.Packs.Count} / {Plugins.Packs.Sum(p => p.Count)}");
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--zoom"))
            {
                await ValidateZoom(folder);
                vm.Dirty = false;
                Application.Current.Shutdown(0);
                return;
            }
            if (args.Contains("--profile"))
            {
                await ProfileDrag(folder);
                vm.Dirty = false;
                Application.Current.Shutdown(0);
                return;
            }
            string? existing = args.Skip(2).FirstOrDefault(a => a.EndsWith(".zhatlas", StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                LoadProject(existing); await Capture("reopened");
                if (args.Contains("--compare-ground"))
                    Exporter.Save(FileAt("reopened.png"), Map, new(1320, 912));
                if (args.Contains("--compare-sylve"))
                    Exporter.Save(FileAt("reopened.png"), Map, new(1500, 1020));
                if (args.Contains("--compare-verre"))
                    Exporter.Save(FileAt("reopened.png"), Map, new(1536, 960));
                vm.Edit(() => Map.Name += " (2)");
                AtlasFile.Save(FileAt("edited.zhatlas"), Map, Exporter.Preview(Map));
                vm.Dirty = false;
            }
            else
            {
                Dashboard(); await Capture("home");
                CheckWindow("plugins", PluginsDialog);
                CheckWindow("new", New, true);
                if (home) throw new InvalidOperationException("Create project");
                await Capture("blank");
                CheckWindow("settings", SettingsDialog);
                CheckWindow("map", MapOptions, true);
                CheckWindow("help", Help);
                var anchor = new Point(135, 96); var original = World(anchor);
                ZoomAt(1.3, anchor);
                if (World(anchor).Distance(original) > .005) throw new InvalidOperationException("Zoom drift");
                UpdateNavigator();
                if (!viewFrame.IsVisible || viewFrame.Width >= mini.ActualWidth) throw new InvalidOperationException("Navigator viewport");
                Fit();
                SetTool(Tool.Land); size = 500; Place(Make([new(540, 770), new(1200, 800)]));
                SetTool(Tool.Water); size = 110; Place(Make([new(710, 720)]));
                SetTool(Tool.Paint); texture = "sand"; size = 120; Place(Make([new(500, 670), new(560, 790)]));
                SetTool(Tool.Stamp);
                foreach (string id in new[] { "zh-peak", "zh-forest", "zh-city", "zh-castle" })
                {
                    stamp = id; Scatter([new(450 + vm.Layer.Items.Count * 105, 790)]);
                }
                foreach (Tool tool in new[] { Tool.Road, Tool.River, Tool.Border })
                {
                    await FrameReady();
                    SetTool(tool);
                    draft.AddRange([new(595, 847), new(788, 840 + (int)tool * 4), new(1180, 820)]);
                    Finish(); await pendingFrontier;
                    if (vm.Layer.Items[^1].Kind != Enum.Parse<Kind>(tool.ToString())) throw new InvalidDataException(tool + " " + status.Text);
                }
                SetTool(Tool.Text); CheckWindow("label", () => EditText(Make([new(790, 600)]) with { Text = "Val des brumes" }, true), true);
                Import([Path.Combine(Root, "assets", "atlas.png")]); Scatter([new(1190, 860)]);
                SetTool(Tool.Select); vm.Select(vm.Layer.Items.TakeLast(1)); vm.Arrange(1.2f, 15); vm.Undo(); vm.Redo();
                vm.Edit(() => Map.Layers.Add(new Layer { Name = "Annotations" }));
                AtlasFile.Save(FileAt("journey.zhatlas"), Map, Exporter.Preview(Map));
                vm.Dirty = false; LoadProject(FileAt("journey.zhatlas")); await Capture("journey");
                if (Map.Assets.Count != 1 || Map.Layers[0].Items.Count != 11 || Map.Layers[0].Ground is not [{ Kind: Kind.Paint, Asset: "sand" }]) throw new InvalidOperationException("Roundtrip");
                foreach (Tool tool in Enum.GetValues<Tool>()) SetTool(tool);
                await ValidateEdits(Capture, CheckWindow, folder);
                await ValidatePlugins(Capture, CheckWindow, folder);
                await ValidateTextureOrder(Capture, folder);
                await ValidateDetailTransitions();
                Start(Generator.Descordia()); SetTool(Tool.Stamp); await Capture("editor");
                CheckWindow("world", () => WorldDialog()); CheckWindow("export", ExportDialog);
                ToggleFocus(); ToggleFocus(); await Capture("focus-restored");
                AtlasFile.Save(FileAt("Descordia.zhatlas"), Map, Exporter.Preview(Map));
                Exporter.Save(FileAt("Descordia.png"), Map, new(1800, 1200));
                En = true; names.Clear(); Width = 1050; Height = 680; Editor(); SetTool(Tool.Paint); await Capture("small");
                CheckWindow("plugins-en", PluginsDialog);
                vm.Dirty = false;
                if (args.Contains("--16k"))
                {
                    var file = FileAt("16k.png");
                    var sw = Stopwatch.StartNew();
                    var snapshot = Map.Copy();
                    await Task.Run(() => Exporter.Save(file, snapshot, new(16384, 10923, Player: true)));
                    using var codec = SKCodec.Create(file);
                    var process = Process.GetCurrentProcess();
                    File.WriteAllText(FileAt("export.txt"), $"{codec.Info.Width}x{codec.Info.Height} {new FileInfo(file).Length} bytes {sw.Elapsed.TotalSeconds:F2} s peak {process.PeakWorkingSet64 / 1048576} MiB");
                }
            }
            File.WriteAllText(FileAt("ok.txt"), "WPF " + typeof(Studio).Assembly.GetName().Version);
            Application.Current.Shutdown(0);
        }
        catch (Exception e)
        {
            File.WriteAllText(FileAt("error.txt"), e.ToString()); vm.Dirty = false; Application.Current.Shutdown(1);
        }
    }
}
