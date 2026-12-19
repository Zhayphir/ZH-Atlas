using SkiaSharp;
namespace ZHAtlas.App;

sealed partial class Studio
{
    void VerifyFrame()
    {
        if (!FrameCurrent || surface == null) throw new InvalidOperationException("Frame not ready");
        int w = surface.PixelWidth, h = surface.PixelHeight;
        using var bmp = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        using var reference = new MapRenderer();
        canvas.Clear(SKColors.Transparent);
        canvas.Scale((float)w / Map.Width, (float)h / Map.Height);
        reference.Draw(canvas, WorldAtlas.Project(Map, player), player: player);
        canvas.Flush();
        byte[] actual = new byte[bmp.ByteCount];
        surface.CopyPixels(actual, bmp.RowBytes, 0);
        if (!bmp.GetPixelSpan().SequenceEqual(actual))
            throw new InvalidDataException("WPF pixels diverge from full Skia frame");
    }
    async Task ValidateEdits(Func<string, Task> capture, Action<string, Action, bool> window, string folder)
    {
        var invalid = Path.Combine(folder, "invalid-input.bin");
        File.WriteAllText(invalid, "truncated");
        vm.Edit(() => Map.Name = "Val des brumes");
        var document = Map;
        await AutoSave();
        bool refused = false;
        try { LoadProject(invalid); }
        catch (InvalidDataException) { refused = true; }
        if (!refused || !vm.Dirty || !ReferenceEquals(document, Map) || AtlasFile.Load(recovery).Name != Map.Name)
            throw new InvalidDataException("Invalid archive damaged the active session or its recovery");
        File.WriteAllText(Path.Combine(folder, "recovery-check.txt"), "Invalid input rejected, open map and autosave preserved.");
        window("versions", VersionsDialog, true);
        if (Snapshots.List(vm.Path!).Length != 1) throw new InvalidDataException("Snapshot");
        window("pack", ExportPack, false);
        vm.Current = 0;
        window("objects", ObjectList, true);
        Fit();
        SetTool(Tool.Select); vm.Select(vm.Layer.Items.Where(i => i.Kind == Kind.Stamp).Take(3));
        int imports = Map.Assets.Count;
        var renderButton = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(75) };
        Exception? previewFailure = null;
        renderButton.Tick += (_, _) =>
        {
            var dialog = OwnedWindows.OfType<Window>().FirstOrDefault(w => w.IsVisible);
            if (dialog == null) return;
            renderButton.Stop();
            try
            {
                dialog.UpdateLayout();
                var panel = (FrameworkElement)dialog.Content;
                var png = new PngBitmapEncoder();
                var render = new RenderTargetBitmap((int)panel.ActualWidth, (int)panel.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                render.Render(panel); png.Frames.Add(BitmapFrame.Create(render));
                using var stream = File.Create(Path.Combine(folder, "composite.png")); png.Save(stream);
                var accept = ((System.Windows.Controls.Panel)((Border)panel).Child).Children.OfType<WrapPanel>().Single()
                    .Children.OfType<Button>().Single(b => b.IsDefault);
                accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            catch (Exception e) { previewFailure = e; dialog.Close(); }
        };
        renderButton.Start();
        CreateComposite();
        for (int k = 0; k < 400 && Map.Assets.Count == imports && previewFailure == null; k++) await Task.Delay(25);
        renderButton.Stop();
        if (previewFailure != null || Map.Assets.Count != imports + 1) throw new InvalidOperationException("Composite", previewFailure);
        var river = vm.Layer.Items.Single(i => i.Kind == Kind.River);
        await FrameReady(); SetTool(Tool.Select); vm.Select([river]); vm.Transform(Curves.Manual);
        await FrameReady();
        var path = vm.Selection.Single();
        var p = path.HandlesOut![0];
        gesture = "out"; node = 0; start = pointer = p;
        MoveAt(Screen(p + new Pt(65, -108))); ReleaseAt(Screen(pointer));
        ZoomAt(1.8);
        await capture("bezier"); Fit();
        var curve = vm.Selection.Single();
        if (curve.HandlesOut![0].Distance(p) < 100) throw new InvalidOperationException("Unchanged handle");
        window("node-width", () => EditWidths(curve), true);
        vm.Transform(x => x with { Pressure = [.12f, .5f, 1] });
        window("repeat-stamp", () => RepeatStamp(curve), true);
        if (vm.Selected.Count < 2) throw new InvalidDataException("Pattern");
        vm.Undo();
        var label = curve with { Id = Guid.NewGuid(), Kind = Kind.Text, Style = PathStyle.Classic, Pressure = null, Size = 32, Color = "#FFFAE4", Text = "La rivière des songes", Tracking = .08f, Glow = .26f };
        window("path-label", () => EditText(label, true), true);
        SetTool(Tool.Paint); texture = "sand";
        vm.Edit(() => Map.Brushes.Add(ActiveBrush("Sable doux")));
        window("pattern", PatternDialog, true);
        window("my-brush", SavedBrushes, true);
        await FrameReady(); window("materials", () => PickTexture(new(535, 742)), true);
        window("resize", ResizeDialog, false);
        SetTool(Tool.MaskHide); size = 80;
        gesture = "stroke"; stylusStroke = true; pressures.Clear(); draft.Clear();
        force = .1f; StrokePoint(new(1010, 650));
        force = .85f; MoveAt(Screen(new Pt(1070, 740))); ReleaseAt(Screen(new Pt(1080, 860)));
        if (vm.Layer.Items[^1].Pressure?.Length != 3) throw new InvalidDataException("Pressure");
        SetTool(Tool.MaskReveal); size = 18; Place(Make([new(1070, 725)]));
        vm.Edit(() => { vm.Layer.Folder = "Rivières"; vm.Layer.Saturation = .74f; vm.Layer.Sepia = .2f; });
        window("layer", () => LayerTone(vm.Layer), true);
        window("folder", () => AssignFolder(vm.Layer), true);
        await capture("masked"); VerifyFrame();
        // Submit multiple newer snapshots before dispatching the first completion.
        for (int i = 0; i < 12; i++) vm.Edit(() => vm.Layer.Brightness = .7f + i * .04f);
        vm.Undo(); vm.Redo();
        await FrameReady(); VerifyFrame();
        vm.Edit(() =>
        {
            Map.Campaign.Fog.Add(new([new(600, 450), new(1250, 450), new(1250, 820), new(600, 820)]));
            vm.Layer.Items.Add(new Item { Kind = Kind.Text, Points = [new(260, 220)], Text = "GM FILE", Secret = true });
            Map.World.Add(new Lore("Royaume", "Anselme", "", new(450, 216), false, 2));
            Map.World.Add(new Lore("Royaume", "Maragne", "", new(1560, 1070), false, 3));
            Map.Campaign.Relations.Add(new(0, 1, TreatyKind.Alliance, 5));
            Map.Campaign.Theme = AtlasTheme.Diplomacy;
        });
        SetTool(Tool.Lore);
        SwitchPlayer(true);
        if (!pump.IsCompleted && (picture.Source != null || mini.Source != null))
            throw new InvalidOperationException("Previous frame still visible in player mode");
        Editor(); await capture("players"); VerifyFrame();
        SwitchPlayer(false); Editor(); await capture("diplomacy"); VerifyFrame();
        string file = Path.Combine(folder, "advanced.zhatlas");
        AtlasFile.Save(file, Map, Exporter.Preview(Map));
        vm.Dirty = false; LoadProject(file); await FrameReady(); VerifyFrame();
        if (Map.Brushes.Count != 1) throw new InvalidDataException("Brush library");
        if (!WorldAtlas.HasFog(Map) || Map.Campaign.Relations.Count != 1) throw new InvalidDataException("World state");
        OpenAuriane();
        await FrameReady(); VerifyFrame();
        if (Map.Campaign.Territories.Count == 0) throw new InvalidDataException("Missing sample territory");
        var generated = Generator.Generate("Auriane", 1560, 1040, 72, kingdoms: 4);
        generated.Campaign.Theme = AtlasTheme.Politics;
        Start(generated); SetTool(Tool.Lore); await capture("politics"); VerifyFrame();
        AtlasFile.Save(Path.Combine(folder, "Auriane.zhatlas"), Map, Exporter.Preview(Map));
        vm.Dirty = false;
    }
}
