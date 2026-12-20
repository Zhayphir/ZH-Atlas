using System.Windows.Threading;

namespace ZHAtlas.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            if (File.Exists(Path.Combine(Root, "update.lock")))
            {
                MessageBox.Show("Mise à jour en cours. Relancez ZH Atlas dans un instant.\nUpdate in progress. Please reopen ZH Atlas shortly.", "ZH Atlas");
                Shutdown(0);
                return;
            }
            ApplyPalette(false);
            var w = new Studio(e.Args);
            MainWindow = w; w.Show();
            if (!e.Args.Any(a => a.StartsWith("--", StringComparison.Ordinal)))
            {
                var updates = Updates.Start();
                if (updates != null) Exit += (_, exit) => { if (exit.ApplicationExitCode == 0) updates.Finish(); };
            }
        }
        catch (Exception ex) { Error(ex); Shutdown(1); }
    }
}

sealed class Settings
{
    public int ToolPanelWidth { get; set; } = 264;
    public int LayerPanelWidth { get; set; } = 286;
    public bool? ToolLabels { get; set; }
    public bool Navigator { get; set; } = true;
    public bool Paper { get; set; }
    public bool English { get; set; }
    public List<string> Recent { get; set; } = [];
    public HashSet<string> Favorites { get; set; } = [];
    public Dictionary<string, string> Folders { get; set; } = [];
    public Dictionary<string, string> Keys { get; set; } = [];
    public int Minutes { get; set; } = 3;
    public int History { get; set; } = 96;
    public bool Software { get; set; }
    public bool DetailedZoom { get; set; } = true;
}

sealed partial class Studio : Window
{
    readonly Session vm = new();
    Map Map => vm.Document;
    readonly Settings settings;
    readonly string config = Path.Combine(Data, "preferences.json");
    string recovery = Path.Combine(Data, "recovery-" + Guid.NewGuid().ToString("N") + ".zhatlas");
    readonly DispatcherTimer timer = new();
    bool home = true, autoSaving, exporting, pendingCleanup;
    int revision, lastAuto = -1;
    readonly string[] args;
    bool validation => args.Length >= 2 && args[0] == "--validate-workspace" && Directory.Exists(args[1]);
    public Studio(string[] arguments)
    {
        args = arguments;
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || System.Runtime.InteropServices.RuntimeInformation.OSArchitecture != System.Runtime.InteropServices.Architecture.X64)
            throw new PlatformNotSupportedException("Windows 11 x64");
        Directory.CreateDirectory(Data);
        try { settings = File.Exists(config) ? JsonSerializer.Deserialize<Settings>(File.ReadAllBytes(config)) ?? new() : new(); }
        catch (Exception e) { Error(e); settings = new(); }
        if (validation) settings = new();
        inspectorWidth = Math.Clamp(settings.ToolPanelWidth, 230, 390);
        stackWidth = Math.Clamp(settings.LayerPanelWidth, 245, 440);
        showNavigator = settings.Navigator;
        En = settings.English;
        if (settings.Software) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        Title = "ZH Atlas   ·   ZH Entertainment";
        ApplyWindowPalette();
        FontFamily = new("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = Math.Min(1520, SystemParameters.WorkArea.Width); Height = Math.Min(940, SystemParameters.WorkArea.Height);
        MinWidth = 920; MinHeight = 620;
        if (!validation) WindowState = WindowState.Maximized;
        Icon = BitmapFrame.Create(new Uri(Path.Combine(Root, "assets", "atlas.ico")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        vm.PlacementAllowed = CheckPlacement;
        vm.AdaptTopology = AdaptBorders;
        vm.BudgetMiB = settings.History;
        DataContext = vm;
        vm.Changed += () => { revision++; if (!home) Refresh(); };
        timer.Tick += async (_, _) => await AutoSave();
        UpdateTimer();
        Closing += (_, e) =>
        {
            if (appearance != null) { e.Cancel = true; CancelAppearance(); return; }
            if (exporting || autoSaving && !home) { e.Cancel = true; return; }
            if (!home && !Leave()) e.Cancel = true;
        };
        Closed += (_, _) => StopRendering();
        DpiChanged += (_, _) => { if (!home) RequestDetail(); };
        PreviewKeyDown += Shortcut;
        AllowDrop = true;
        Drop += (_, e) =>
        {
            if (appearance != null) { e.Handled = true; return; }
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
                Safe(() => { if (paths[0].EndsWith(".zhatlas", StringComparison.OrdinalIgnoreCase)) LoadProject(paths[0]); else if (!home && !player) Import(paths); });
        };
        Loaded += (_, _) =>
        {
            if (validation) { ValidateWorkspace(args[1]); return; }
            Dashboard();
            if (args.FirstOrDefault() == "--plugins") Safe(PluginsDialog);
            else if (args.Length > 0) Safe(() => LoadProject(args[0]));
        };
    }
    void Preferences()
    {
        if (validation) return;
        var temp = config + "." + Guid.NewGuid() + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(settings)); File.Move(temp, config, true);
    }
    void Remember(string file)
    {
        settings.Recent.RemoveAll(f => string.Equals(file, f, StringComparison.OrdinalIgnoreCase)); settings.Recent.Insert(0, file); Safe(Preferences);
    }
    void UpdateTimer()
    {
        timer.Stop(); if (settings.Minutes < 1 || validation) return;
        timer.Interval = TimeSpan.FromMinutes(settings.Minutes); timer.Start();
    }
    void CleanRecovery()
    {
        if (autoSaving) { pendingCleanup = true; return; }
        Safe(() => { File.Delete(recovery); File.Delete(recovery + ".bak"); });
    }
    async Task AutoSave()
    {
        if (autoSaving || home || !vm.Dirty || lastAuto == revision || gesture != null) return;
        autoSaving = true;
        try
        {
            var snapshot = Map.Copy(); var saved = revision;
            await Task.Run(() => AtlasFile.Save(recovery, snapshot, Exporter.Preview(snapshot)));
            lastAuto = saved; status.Text = L("Récupération à jour", "Recovery up to date");
        }
        catch (Exception e) { status.Text = e.Message; }
        finally { autoSaving = false; if (pendingCleanup) { pendingCleanup = false; CleanRecovery(); } }
    }
    bool Leave()
    {
        if (home) return true;
        if (vm.Dirty)
        {
            var answer = MessageBox.Show(this, L("Enregistrer les modifications de ", "Save changes to ") + Map.Name + " ?", "ZH Atlas", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel || answer == MessageBoxResult.Yes && !Save()) return false;
        }
        CleanRecovery(); return true;
    }
    bool Save(bool choose = false)
    {
        string? file = vm.Path;
        if (file == null || choose)
        {
            var dlg = new SaveFileDialog { Filter = "ZH Atlas|*.zhatlas", FileName = string.Concat(Map.Name.Split(Path.GetInvalidFileNameChars())), DefaultExt = ".zhatlas" };
            if (dlg.ShowDialog(this) != true) return false; file = dlg.FileName;
        }
        try
        {
            AtlasFile.Save(file, Map, Exporter.Preview(Map)); vm.Path = file; vm.Dirty = false; Remember(file);
            CleanRecovery(); UpdateTitle(); status.Text = L("Enregistré", "Saved"); return true;
        }
        catch (Exception e) { Error(e); return false; }
    }
    void ChooseFile()
    {
        var dlg = new OpenFileDialog { Filter = "ZH Atlas|*.zhatlas;*.zhatlas.bak" };
        if (dlg.ShowDialog(this) == true) LoadProject(dlg.FileName);
    }
    void LoadProject(string file, bool copy = false)
    {
        // A bad incoming archive must leave the active document and its recovery intact.
        var m = AtlasFile.Load(file, Library);
        bool unsaved = !home && vm.Dirty;
        if (!Leave()) return;
        // The user may have saved to the very path we just read in the confirmation dialog.
        if (unsaved && !vm.Dirty && vm.Path != null &&
            string.Equals(Path.GetFullPath(vm.Path), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase))
            m = Map.Copy();
        if (copy || file.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) Start(m);
        else { Remember(file); Start(m, file); }
    }
    void Start(Map map, string? file = null)
    {
        CancelAppearance();
        division = null; pathGeneration++;
        home = true; ClearFrame(); vm.Open(map, file); vm.Dirty = file == null;
        currentTool = Tool.Land; player = false; batchMove = null; focus = false; draft.Clear(); gesture = null; snap = false;
        railBridge = new(); railSize = null; groundOverride = false; stampGround = null;
        adaptiveStamps = true; stampSize = SuggestedSize("zh-peak");
        stamp = "zh-peak"; texture = "grass"; textureScale = 1; textureOffset = default; variants.Clear(); opacity = 1; angle = 0; polygon = false; bucket = false; mass = false; landOnly = false;
        collection = stampQuery = ""; folderView = null; paintBelow = paintSurface = true; naturalEdge = DefaultNaturalEdge; clip = ZHAtlas.Core.Clip.Land;
        biomeId = map.Biomes.FirstOrDefault()?.Id ?? "bio-forest"; biomeIcons.Clear();
        makeProvince = true; territoryName = ""; recentTerritory = null;
        foreach (string key in previews.Keys.Where(k => k.StartsWith("u-")).ToList()) previews.Remove(key);
        home = false; Editor(); Fit();
    }
    static string ObjectNoun(int n) => n == 1 ? L("objet", "object") : L("objets", "objects");
    void UpdateTitle()
    {
        Title = (vm.Dirty ? "•  " : "") + Map.Name + "    |    ZH Atlas";
        docTitle.Text = Map.Name;
        docTitle.ToolTip = Map.Name + "  ·  " + (vm.Dirty ? L("Modifications non enregistrées", "Unsaved changes") : L("Enregistré", "Saved"));
        SyncWorkspaceButtons();
        var total = Map.Layers.Sum(l => l.Items.Count);
        count.Text = player ? $"{Map.Width} × {Map.Height}" : $"{Map.Width} × {Map.Height}    ·    {total:N0} " + ObjectNoun(total);
    }
    void OpenAuriane()
    {
        Start(AtlasFile.Load(Path.Combine(Root, "samples", "Auriane.zhatlas"), Library));
        SetTool(Tool.Lore);
    }
    ImageSource? demoImage;
    void Dashboard()
    {
        home = true;
        ClearFrame();
        Title = "ZH Atlas    |    ZH Entertainment";
        Content = HomeView();
    }
    void NewLibrary()
    {
        Start(new Map { Name = L("Ma collection", "My collection") }); SetTool(Tool.Stamp);
    }
    void New()
    {
        var view = new NewProjectView(this);
        if (view.ShowDialog() == true && view.Project is { } map && Leave()) Start(map);
    }
}
