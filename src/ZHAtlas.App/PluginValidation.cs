namespace ZHAtlas.App;

sealed partial class Studio
{
    static void CheckPlugin(bool condition, string label)
    {
        if (!condition) throw new InvalidDataException("Plugins / " + label);
    }

    void ExercisePlugins(PackBrowser window, string scenario, Action<FrameworkElement, string> snapshot)
    {
        static IEnumerable<T> All<T>(DependencyObject root)
        {
            if (root is T value) yield return value;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                foreach (var item in All<T>(VisualTreeHelper.GetChild(root, i))) yield return item;
        }

        T ByName<T>(string name) where T : FrameworkElement => All<T>(window).Single(x => x.Name == name);
        void Click(string name, string? id = null)
        {
            window.UpdateLayout();
            var button = All<Button>(window).Single(b => b.Name == name && (id == null || b.Tag as string == id));
            CheckPlugin(button.IsEnabled, name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        if (scenario == "plugins")
        {
            var source = ByName<ComboBox>("OriginFilter");
            source.SelectedIndex = (int)PackOrigin.New;
            window.UpdateLayout();
            CheckPlugin(All<Button>(window).Count(b => b.Name == "TogglePack") == 40, "new pack filter");
            foreach (var pack in Plugins.Packs.Where(p => p.IsNew))
            {
                var row = All<Border>(window).Single(b => b.Tag as string == pack.Id);
                var button = All<Button>(row).Single(b => b.Name != "TogglePack");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
                snapshot((FrameworkElement)window.Content, "pack-" + pack.Id);
            }
            source.SelectedIndex = 0;
            var category = ByName<ComboBox>("CategoryFilter");
            category.SelectedItem = "Itinéraires";
            window.UpdateLayout();
            CheckPlugin(All<Button>(window).Count(b => b.Name == "TogglePack") == 2, "additional CC0 packs");
            snapshot((FrameworkElement)window.Content, "plugins-routes");
            category.SelectedItem = "Paysages";
            window.UpdateLayout();
            CheckPlugin(All<Button>(window).Count(b => b.Name == "TogglePack") == 13, "category");
            Click("DisableResults");
            ByName<ComboBox>("StateFilter").SelectedIndex = 2;
            ByName<TextBox>("PackQuery").Text = "Reliefs et forêts";
            window.UpdateLayout();
            CheckPlugin(All<Button>(window).Count(b => b.Name == "TogglePack") == 1, "filtered count");
            CheckPlugin(!Plugins.Available("zh-peak") && Plugins.Available("zh-city"), "filtered toggle");
            snapshot((FrameworkElement)window.Content, "plugins-off");
            var fresh = new PluginCatalog(pluginFolder, BuiltInPacks.Read(Path.Combine(Root, "assets")), true);
            CheckPlugin(fresh.Packs.Count(p => !fresh.Enabled(p)) == 13, "persisted group");
            Click("TogglePack", "world-wilds");
            CheckPlugin(Plugins.Available("zh-peak"), "individual toggle");
            ByName<TextBox>("PackQuery").Clear();
            Click("EnableResults");
            CheckPlugin(Plugins.Packs.All(Plugins.Enabled), "restore group");
        }
        else if (scenario == "plugins-personal")
        {
            ByName<ComboBox>("OriginFilter").SelectedIndex = 2;
            window.UpdateLayout();
            CheckPlugin(All<Button>(window).Count(b => b.Name == "TogglePack") == 1, "personal filter");
            snapshot((FrameworkElement)window.Content, "plugins-private");
            Click("ChooseAsset", Plugins.Packs.Single(p => p.Personal).Stamps[0]);
        }
        else if (scenario == "plugins-en")
        {
            CheckPlugin(Plugins.Packs[0].Name == "Mountains and forests", "English");
            ByName<ComboBox>("CategoryFilter").SelectedItem = "Textures";
            window.UpdateLayout();
            snapshot((FrameworkElement)window.Content, "plugins-textures");
            Click("ChooseAsset", "grass");
            CheckPlugin(currentTool == Tool.Paint && texture == "grass", "paint tile");
        }
    }

    async Task ValidatePlugins(Func<string, Task> capture, Action<string, Action, bool> window, string folder)
    {
        var input = new Map();
        string key = AtlasFile.Import(input, Path.Combine(Root, "assets", "atlas.png"));
        input.Catalog[key] = new("ZH Entertainment", "Test", Width: 116);
        var packFile = Path.Combine(folder, "studio.zhpack");
        AtlasFile.SavePack(packFile, input);
        Start(new Map());
        EnsureNames();
        var browser = new PackBrowser(this);
        browser.Show();
        try
        {
            await browser.InstallAsync([packFile]);
            await browser.InstallAsync([packFile]);
            CheckPlugin(Plugins.Packs.Count(p => p.Personal) == 1, "WPF pack installation");
        }
        finally { browser.Close(); }
        var installed = Plugins.Packs.Single(p => p.Personal);
        Plugins.Store.Update(installed.Id, "Atelier ZH", "Emblèmes");
        Plugins.Reload(En);
        vm.Dirty = false;
        SetTool(Tool.Stamp);
        CheckPlugin(Map.Assets.Count == 0 && !vm.Dirty, "passive browsing");
        window("plugins-personal", PluginsDialog, false);
        CheckPlugin(stamp == key && stampSize == 116 && Map.Assets.Count == 1 && vm.Dirty, "pick and embed");
        Scatter([new(350, 300)]);
        vm.Undo(); vm.Undo();
        CheckPlugin(!Map.Assets.ContainsKey(key) && stamp != key, "undo embedding");
        vm.Redo(); vm.Redo();
        ChoosePackAsset(Plugins.Packs.Single(p => p.Id == installed.Id), key, true);
        CheckPlugin(texture == key && currentTool == Tool.Paint, "personal texture");
        clip = ZHAtlas.Core.Clip.None;
        Place(Make([new(600, 320), new(800, 330)]));
        var before = Exporter.Preview(Map);
        string project = Path.Combine(folder, "pack-portable.zhatlas");
        AtlasFile.Save(project, Map, before);
        vm.Dirty = false;
        Plugins.SetEnabled(Plugins.Packs, false);
        NormalizePalette(); SetTool(Tool.Stamp);
        var n = vm.Layer.Items.Count;
        Scatter([new(520, 320)]);
        CheckPlugin(n == 1 && n == vm.Layer.Items.Count && vm.Layer.Items[0].Kind == Kind.Stamp &&
            vm.Layer.Ground is [{ Kind: Kind.Paint } material] && material.Asset == key &&
            stamp == "" && texture == "" && !vm.Dirty, "no hidden fallback");
        await capture("plugins-empty");
        VerifyFrame();
        CheckPlugin(before.SequenceEqual(Exporter.Preview(Map)), "unchanged rendering");
        Plugins.Store.Remove(installed.Id);
        Plugins.Reload(En);
        Plugins.SetEnabled(Plugins.Packs, true);
        Start(AtlasFile.Load(project, Library), project);
        SetTool(Tool.Stamp);
        await capture("plugins-reopened");
        VerifyFrame();
        CheckPlugin(Map.Assets[key].SequenceEqual(input.Assets[key]) && Map.Catalog[key].Author == "ZH Entertainment" &&
            before.SequenceEqual(Exporter.Preview(Map)), "standalone project");
        clip = ZHAtlas.Core.Clip.Land;
        stampSize = 96;
        vm.Dirty = false;
    }
}
