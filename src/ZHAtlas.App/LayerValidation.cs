using System.Diagnostics;
using System.Windows.Threading;

namespace ZHAtlas.App;

sealed partial class Studio
{
    async Task WaitForLayerThumbnails()
    {
        await FrameReady();
        await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
        var timeout = Stopwatch.StartNew();
        while (paintingThumbs || thumbTimer.IsEnabled)
        {
            if (timeout.Elapsed.TotalSeconds > 15)
                throw new InvalidDataException($"Timeout waiting for layer previews. {status.Text}");
            await Task.Delay(55);
        }
        var ids = layerStack.Realized.ToHashSet();
        if (Map.Layers.Any(l => (l.Items.Count > 0 || l.Ground.Count > 0) && ids.Contains(l.Id) && !layerThumbs.ContainsKey(l.Id)))
            throw new InvalidDataException($"A realized layer preview is missing. {status.Text}");
    }

    // WPF validation-only route. Never open or write user files.
    async Task ValidateLayers(string folder, Func<string, Task> capture)
    {
        var chart = Generator.Descordia();
        var overlay = new Layer
        {
            Name = "Brume des hautes terres",
            Items = [new Item
            {
                Kind = Kind.Paint, Size = chart.Height * .29f, Color = "#E3CB94", Softness = .7f,
                Points = [new(chart.Width * .20f, chart.Height * .28f), new(chart.Width * .57f, chart.Height * .39f),
                    new(chart.Width * .83f, chart.Height * .31f)]
            }]
        };
        chart.Layers.Add(overlay);
        Start(chart);
        SetTool(Tool.Select);
        layerStack.SelectedIndex = 0;
        if (vm.Layer.Id != overlay.Id) throw new InvalidDataException("Overlay selection");
        Fit();
        static IEnumerable<DependencyObject> Tree(DependencyObject parent)
        {
            yield return parent;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                foreach (var child in Tree(VisualTreeHelper.GetChild(parent, i))) yield return child;
        }
        T Control<T>(string name, DependencyObject? root = null) where T : FrameworkElement
        {
            UpdateLayout();
            return Tree(root ?? layerHost!).OfType<T>().FirstOrDefault(c => c.Name == name)
                ?? throw new InvalidDataException("Missing layer control " + name);
        }
        void Click(string name, DependencyObject? root = null)
        {
            var b = Control<Button>(name, root);
            if (!b.IsEnabled) throw new InvalidDataException("Disabled layer command " + name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        ListBoxItem CurrentRow()
        {
            UpdateLayout();
            layerStack.ScrollIntoView(layerStack.SelectedItem);
            UpdateLayout();
            return (ListBoxItem)layerStack.ItemContainerGenerator.ContainerFromIndex(layerStack.SelectedIndex);
        }
        async Task WaitForImage()
        {
            await WaitForLayerThumbnails();
            if (!layerThumbs.ContainsKey(vm.Layer.Id) || !Tree(CurrentRow()).OfType<Image>().Any(i => i.Source != null))
                throw new InvalidDataException($"Layer content thumbnail missing. {status.Text}");
        }

        await WaitForImage();
        var mode = Control<ComboBox>("LayerBlend");
        if (mode.Items.Count != 16 || mode.Items.Cast<ComboBoxItem>().Select(i => i.Content).Distinct().Count() != 16 ||
            mode.Items.Cast<ComboBoxItem>().Select(i => i.ToolTip).Distinct().Count() != 16)
            throw new InvalidDataException("Blend choices");
        int undo = vm.UndoCount;
        // The validation window can be hidden and cannot own a native mouse
        // capture. Exercise the actual item handler without opening a popup.
        var product = (ComboBoxItem)mode.Items[(int)Blend.Multiply];
        product.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.MouseEnterEvent });
        PreviewLayerMix(null, EventArgs.Empty);
        if (tonePreview?.Blend != Blend.Multiply || vm.Layer.Blend != Blend.Normal || vm.UndoCount != undo)
            throw new InvalidDataException($"Non-destructive blend preview. Preview={tonePreview?.Blend}, layer={vm.Layer.Blend}, history={vm.UndoCount}/{undo}.");
        await FrameReady();
        mode.SelectedIndex = (int)Blend.Multiply;
        await FrameReady();
        VerifyFrame();
        if (vm.Layer.Blend != Blend.Multiply || tonePreview != null || vm.UndoCount != undo + 1)
            throw new InvalidDataException("Commit blend mode");
        var alpha = Control<Slider>("LayerOpacity");
        alpha.Value = 88;
        alpha.Value = 64;
        PreviewLayerMix(null, EventArgs.Empty);
        await FrameReady();
        if (tonePreview?.Opacity != .64f || vm.Layer.Opacity != 1)
            throw new InvalidDataException($"Preview opacity. Preview={tonePreview?.Opacity}, layer={vm.Layer.Opacity}, slider={alpha.Value}.");
        alpha.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = Mouse.PreviewMouseUpEvent });
        await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
        await FrameReady();
        VerifyFrame();
        if (vm.Layer.Opacity != .64f || vm.UndoCount != undo + 2)
            throw new InvalidDataException("Single history entry per opacity edit");

        int top = vm.Current;
        Click("LayerLower");
        if (vm.Current != top - 1 || vm.Layer.Id != overlay.Id) throw new InvalidDataException("Lower layer");
        vm.Undo();
        if (vm.Current != top || vm.Layer.Id != overlay.Id) throw new InvalidDataException("Undo layer ordering");
        Click("ToggleLayerLock", CurrentRow());
        if (!vm.Layer.Locked || vm.Writable) throw new InvalidDataException("Layer lock");
        Click("ToggleLayerVisibility", CurrentRow());
        if (vm.Layer.Visible) throw new InvalidDataException("Layer visibility");
        vm.Undo();
        if (!vm.Layer.Visible || !vm.Layer.Locked) throw new InvalidDataException("Undo visibility");
        await WaitForImage();
        VerifyFrame();
        await capture("layers");
        Click("LayerOptions");
        await capture("layer-settings");
        Click("LayerOptions");
        Click("ToggleLayerLock", CurrentRow());
        layerStack.SelectedIndex = 1;
        if (vm.Current != top - 1) throw new InvalidDataException("Layer stack selection");
        layerStack.SelectedIndex = 0;
        vm.Edit(() => vm.Layer.Secret = true);
        SwitchPlayer(true);
        await FrameReady();
        if (layerStack.Items.Count != 0 || layerThumbs.Count != 0 || layerStack.IsVisible)
            throw new InvalidDataException("Private layer data visible");
        VerifyFrame();
        await capture("layer-player");
        SwitchPlayer(false);
        await WaitForImage();

        // Exercise the same bounded capture path without drawing a 100k test
        // scene over the validation map or waiting on the WPF compositor.
        var dense = new Layer { Items = Enumerable.Repeat(overlay.Items[0], 100_000).ToList() };
        var watch = Stopwatch.StartNew();
        var (sample, _) = SampleLayer(Map, dense);
        watch.Stop();
        if (sample.Layers.Single().Items.Count != 1024) throw new InvalidDataException("Unbounded thumbnail capture");
        var biome = new Layer { Items = [new Item { Kind = Kind.Biome, Asset = "bio-forest", Size = 72,
            Clip = ZHAtlas.Core.Clip.Land, Points = [new(104, 64)] }] };
        var coast = new Map { Width = 208, Height = 128 };
        coast.Layers[0].Items.Add(new Item { Kind = Kind.Land, Size = 0, Roughness = 0,
            Points = [new(0, 0), new(104, 0), new(104, 128), new(0, 128)] });
        coast.Layers.Add(biome);
        var test = await Task.Run(() => DrawThumbnail(SampleLayer(coast, biome).Map));
        byte Alpha(int x) => test.Bytes[64 * test.Stride + x * 4 + 3];
        if (Alpha(20) > 0 || Alpha(87) < 40 || Alpha(121) > 0)
            throw new InvalidDataException($"Biome thumbnail clipping. Terrain={Alpha(20)}, biome={Alpha(87)}, sea={Alpha(121)}.");
        var forest = biome.Items.Single();
        biome.Items.Clear();
        biome.Ground.Add(forest);
        test = await Task.Run(() => DrawThumbnail(SampleLayer(coast, biome).Map));
        if (Alpha(20) > 0 || Alpha(87) < 40 || Alpha(121) > 0)
            throw new InvalidDataException($"Ground biome clipping. Terrain={Alpha(20)}, biome={Alpha(87)}, sea={Alpha(121)}.");
        En = true;
        Height = 680; Width = 1050; stackWidth = 245; layersOpen = true;
        Editor();
        await WaitForImage();
        await capture("layers-en");
        // A journal is independent of the object browser, including when it is
        // the sole content. Exercise the live WPF row and its isolated bitmap.
        var wash = new Item
        {
            Kind = Kind.Paint, Clip = ZHAtlas.Core.Clip.Land, Asset = "sand", Softness = 0, Size = 72,
            Points = [new(104, 64)]
        };
        var soil = new Layer { Name = "Sand bank", Ground = [wash], Secret = true };
        coast.Layers.Remove(biome);
        coast.Layers.Add(soil);
        var (soilSample, originalKey) = SampleLayer(coast, soil);
        if (ReferenceEquals(soilSample.Layers[0].Ground, soil.Ground) || soilSample.Layers[0].Items.Count != 0 ||
            soilSample.Layers[0].Ground.Count != 1 || soilSample.Layers.Count != 2)
            throw new InvalidDataException("Ground journal is not an independent preview snapshot");
        test = await Task.Run(() => DrawThumbnail(soilSample));
        if (Alpha(20) > 0 || Alpha(87) < 40 || Alpha(121) > 0 || !ReferenceEquals(wash, soil.Ground[0]))
            throw new InvalidDataException($"Ground thumbnail clipping. Outside={Alpha(20)}, land={Alpha(87)}, water={Alpha(121)}.");
        soil.Ground[0] = wash with { Asset = "forest" };
        if (SampleLayer(coast, soil).Key == originalKey) throw new InvalidDataException("Stale ground thumbnail");
        soil.Ground[0] = wash;
        dense.Ground = Enumerable.Repeat(wash, 100_000).ToList();
        var bounded = SampleLayer(coast, dense).Map.Layers[0];
        if (bounded.Items.Count == 0 || bounded.Ground.Count == 0 || bounded.Items.Count + bounded.Ground.Count != 1024)
            throw new InvalidDataException("Unbounded or missing mixed ground sample");

        coast.Name = "Amber Bay";
        Start(coast);
        SelectLayerAt(1);
        SetTool(Tool.Paint);
        Fit();
        await WaitForImage();
        if (layerStack.SelectedItem is not LayerLine { Count: 0, Painted: true } || Control<Button>("LayerObjects").IsEnabled)
            throw new InvalidDataException("Ground journal counted as selectable objects");
        Click("LayerOptions");
        if (!Control<Button>("LayerClearGround").IsEnabled) throw new InvalidDataException("Ground clear unavailable");
        Click("LayerOptions");
        await WaitForImage();
        await capture("layers-ground");
        Click("LayerDuplicate");
        if (vm.Layer.Ground.Count != 1 || ReferenceEquals(vm.Layer.Ground, soil.Ground) ||
            vm.Layer.Ground[0].Id == wash.Id || !vm.Layer.Ground[0].Secret || vm.Layer.Items.Count != 0)
            throw new InvalidDataException("Ground duplication, identity or secrecy");
        var eraser = wash with { Kind = Kind.Erase, Asset = "", Id = Guid.NewGuid(), Size = 16 };
        vm.Edit(() => vm.Layer.Ground.Add(eraser));
        int beforeMerge = vm.UndoCount;
        MergeLayer(vm.Current);
        if (vm.UndoCount != beforeMerge || Map.Layers.Count != 3 || Map.Layers[1].Ground.Count != 1)
            throw new InvalidDataException("Destructive ground merge allowed");
        vm.Undo();
        var upper = vm.Layer.Ground.Single();
        MergeLayer(vm.Current);
        if (Map.Layers.Count != 2 || !vm.Layer.Ground.SequenceEqual([wash, upper]))
            throw new InvalidDataException("Ground merge changed journal order");
        vm.Undo();
        if (Map.Layers.Count != 3 || vm.Layer.Ground.Single() != upper)
            throw new InvalidDataException("Ground merge undo");
        vm.Edit(() =>
        {
            Map.Layers[1].Ground.Add(forest);
            vm.Layer.Ground.Insert(0, forest with { Id = Guid.NewGuid(), Asset = "bio-grass" });
        });
        beforeMerge = vm.UndoCount;
        MergeLayer(vm.Current);
        if (vm.UndoCount != beforeMerge || Map.Layers.Count != 3)
            throw new InvalidDataException("Merge changed biome edges");
        vm.Undo();
        vm.Edit(() => vm.Layer.Locked = true);
        ClearConfirmedGround(vm.Layer);
        if (vm.Layer.Ground.Count != 1) throw new InvalidDataException("Locked ground cleared");
        vm.Undo();
        ClearConfirmedGround(vm.Layer);
        await WaitForLayerThumbnails();
        if (vm.Layer.Ground.Count != 0 || layerThumbs.ContainsKey(vm.Layer.Id) || Map.Layers[1].Ground.Count != 1)
            throw new InvalidDataException("Ground clear leaked into another layer or kept a stale thumbnail");
        vm.Undo();
        await WaitForImage();
        SwitchPlayer(true);
        await FrameReady();
        if (layerThumbs.Count != 0 || layerStack.Items.Count != 0 || WorldAtlas.Project(Map, true).Layers.Any(l => l.Ground.Count > 0))
            throw new InvalidDataException("Private ground visible to player");
        SwitchPlayer(false);
        await WaitForImage();
        vm.Dirty = false;
        File.WriteAllText(Path.Combine(folder, "layers.txt"),
            $"WPF stack, blend preview and commit, opacity, order, undo, visibility, lock, selection, player privacy, FR/EN. " +
            $"Bounded snapshot of 100000 entries: {watch.Elapsed.TotalMilliseconds:F3} ms. " +
            "Ground and biome clipping, independent copy, erase isolation, merge and biome edge protection, clear, undo, privacy and bounded mixed snapshot OK.");
    }
}
