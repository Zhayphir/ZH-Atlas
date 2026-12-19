using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace ZHAtlas.App;

sealed partial class Studio
{
    static readonly Tool[] RailTools = [Tool.Select, Tool.Hand, Tool.Land, Tool.Water, Tool.Biome, Tool.Paint,
        Tool.Erase, Tool.Stamp, Tool.Road, Tool.River, Tool.Border, Tool.Line, Tool.Text, Tool.Light, Tool.Measure, Tool.Lore];

    Grid workArea = null!;
    readonly List<(Button Button, TextBlock Label)> railLabels = [];
    Button leftToggle = null!, rightToggle = null!, focusToggle = null!, railToggle = null!;
    Button undoButton = null!, redoButton = null!, saveButton = null!;
    Border unsaved = null!;
    bool? layersOpen;
    bool inspectorOpen = true;
    bool Narrow => workArea.ActualWidth is > 0 and < 1120;
    bool ShowToolNames => settings.ToolLabels ?? workArea.ActualWidth >= 1460;
    bool ShowStack => layersOpen ?? !Narrow;

    static Visibility Shown(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    static StackPanel InlineBar(params UIElement[] children) =>
        (StackPanel)new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }.Add(children);
    static Border Divider() => new() { Width = 1, Height = 20, Background = Brush(Edge), Margin = new(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
    static void NameControl(FrameworkElement control, string label)
    {
        AutomationProperties.SetName(control, label);
        control.ToolTip = label;
    }

    void ResizeViewport(object sender, SizeChangedEventArgs e)
    {
        if (home || !ReferenceEquals(sender, viewport) || e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
        var old = e.PreviousSize;
        double oldFit = Math.Min((old.Width - 52) / Map.Width, (old.Height - 52) / Map.Height);
        // Only follow the window when the map was actually fitted, never reset a panned view.
        if (old.Width <= 0 || old.Height <= 0 ||
            Math.Abs(zoom - oldFit) < .000001 &&
            Math.Abs(offsetX * 2 + Map.Width * zoom - old.Width) < .02 &&
            Math.Abs(offsetY * 2 + Map.Height * zoom - old.Height) < .02)
            Fit();
        else
        {
            offsetX += (e.NewSize.Width - old.Width) * .5;
            offsetY += (e.NewSize.Height - old.Height) * .5;
            Position();
        }
    }

    void FocusNextArea(bool backwards)
    {
        var choices = new List<(FrameworkElement Group, UIElement Target)>
        {
            (headerBar, saveButton), ((FrameworkElement)workArea.Children[0], railToggle),
            (inspector, inspector), (layerHost!, layerHost!), (viewport, viewport), (footerBar, leftToggle)
        };
        choices.RemoveAll(option => !option.Group.IsVisible);
        int i = choices.FindIndex(option => option.Group.IsKeyboardFocusWithin);
        for (int count = 0; count < choices.Count; count++)
        {
            i = (i + choices.Count + (backwards ? -1 : 1)) % choices.Count;
            var target = choices[i].Target;
            if (target.Focusable ? target.Focus() : target.MoveFocus(new TraversalRequest(FocusNavigationDirection.First))) break;
        }
    }

    FrameworkElement headerBar = null!, footerBar = null!;
    void ToggleInspector() { inspectorOpen = focus || !inspectorOpen; focus = false; ApplyWorkspace(); viewport.Focus(); }
    void ToggleLayers() { layersOpen = focus || !ShowStack; focus = false; ApplyWorkspace(); viewport.Focus(); }
    void ToggleNames()
    {
        settings.ToolLabels = !ShowToolNames;
        focus = false;
        ApplyWorkspace(); Safe(Preferences); viewport.Focus();
    }
    void ResetWorkspace()
    {
        inspectorWidth = settings.ToolPanelWidth = 264;
        stackWidth = settings.LayerPanelWidth = 286;
        inspectorOpen = true; focus = false; layersOpen = null;
        settings.ToolLabels = null;
        showNavigator = settings.Navigator = true;
        ApplyWorkspace(); Safe(Preferences); viewport.Focus();
    }

    static System.Windows.Shapes.Path ToolMark(Tool tool, double size = 18) => new()
    {
        Data = Geometry.Parse(Glyphs[(int)(tool == Tool.Border ? Tool.Region : tool)]),
        Width = size, Height = size, Stretch = Stretch.Uniform, Stroke = Brush(Ink),
        StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round, StrokeThickness = 1.55,
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
    };
    FrameworkElement ToolRail()
    {
        var rail = Col();
        buttons.Clear(); railLabels.Clear();
        void AddButton(Button b, FrameworkElement symbol, string title, string tip)
        {
            var label = SingleLine(title, 12, Ink, true);
            label.Margin = new(9, 0, 0, 0);
            railLabels.Add((b, label));
            symbol.Width = 18;
            b.Content = InlineBar(symbol, label);
            b.Padding = new(9, 0, 0, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.BorderThickness = new(0); b.Background = Brush(Bar); b.Margin = new(0, 1, 0, 1);
            b.Height = 34; NameControl(b, tip);
            rail.Add(b);
        }
        railToggle = Btn("", ToggleNames);
        railToggle.Name = "ToolNames";
        AddButton(railToggle, IconText("E700"), L("Outils", "Tools"), L("Noms des outils", "Tool labels"));
        foreach (var tool in RailTools)
        {
            if (tool is Tool.Select or Tool.Land or Tool.Stamp or Tool.Text)
                rail.Add(new Border { Height = 1, Background = Brush(Edge), Margin = new(5, 3, 5, 3) });
            var b = Btn("", () => ActivateTool(tool));
            b.Name = "Tool" + tool;
            var key = KeyFor(tool);
            AutomationProperties.SetAcceleratorKey(b, key);
            AddButton(b, ToolMark(tool), ToolTitle(tool), ToolTitle(tool) + "   ·   " + key);
            buttons.Add(tool, b);
            AutomationProperties.SetHelpText(b, HintFor(tool));
            b.ToolTip = Col(SingleLine(ToolTitle(tool) + "   ·   " + key, 13, Ink, true), Txt(HintFor(tool), 12, Accent));
        }
        var container = Scroll(rail);
        container.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        return Box(container, Bar, 5);
    }

    Grid? navigator;
    TextBlock navChevron = null!;
    void UpdateNav()
    {
        if (navigator == null) return;
        navigator.Visibility = Shown(showNavigator);
        navChevron.Text = showNavigator ? "\uE70D" : "\uE70E";
        if (showNavigator) UpdateNavigator();
    }
    void BuildWorkspace(Border left, Grid nav)
    {
        var edit = workArea = new Grid();
        for (int i = 0; i < 6; i++) edit.ColumnDefinitions.Add(new());
        edit.ColumnDefinitions[3].MinWidth = 210;
        void Put(UIElement e, int index) { Grid.SetColumn(e, index); edit.Add(e); }
        GridSplitter Split(int index)
        {
            var handle = new GridSplitter { Background = Brush(Edge), HorizontalAlignment = HorizontalAlignment.Stretch,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext, ResizeDirection = GridResizeDirection.Columns,
                ShowsPreview = true, Cursor = Cursors.SizeWE, KeyboardIncrement = 10 };
            handle.Name = index == 1 ? "ResizeTools" : "ResizeLayers";
            NameControl(handle, L("Tire pour ajuster · Double-clic pour réinitialiser", "Drag to resize · Double-click to reset"));
            void SaveWidth(int width)
            {
                if (index == 1) settings.ToolPanelWidth = inspectorWidth = Math.Clamp(width, 230, 390);
                else settings.LayerPanelWidth = stackWidth = Math.Clamp(width, 245, 440);
                Safe(Preferences);
            }
            handle.DragCompleted += (_, e) =>
            {
                if (focus || e.Canceled) return;
                SaveWidth((int)Math.Round(edit.ColumnDefinitions[index].Width.Value));
            };
            handle.MouseDoubleClick += (_, e) => { e.Handled = true; SaveWidth(index == 1 ? 264 : 286); ApplyWorkspace(); };
            handle.KeyUp += (_, e) =>
            {
                if (e.Key is Key.Left or Key.Right) SaveWidth((int)Math.Round(edit.ColumnDefinitions[index].Width.Value));
            };
            return handle;
        }
        navigator = nav;
        navChevron = IconText("E70D", 11);
        var navToggle = Btn(Docked(navChevron.DockAt(Dock.Right), Txt(L("NAVIGATION", "NAVIGATOR"), 11, Accent, true)), () =>
        {
            settings.Navigator = showNavigator = !showNavigator;
            UpdateNav(); Safe(Preferences);
        }, tip: L("Afficher ou masquer la miniature", "Toggle the navigator"));
        navToggle.Name = "NavigatorToggle";
        navToggle.Padding = new(2); navToggle.Background = Brush(Bar); navToggle.BorderThickness = new(0);
        navToggle.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var right = Box(Docked(Col(navToggle, nav).DockAt(Dock.Bottom), LayerHost()), Bar, 9);
        Put(ToolRail(), 0); Put(left, 1); Put(Split(1), 2); Put(viewport, 3); Put(Split(5), 4); Put(right, 5);
        var header = headerBar = WorkspaceHeader();
        var footer = footerBar = WorkspaceFooter();
        edit.SizeChanged += (_, _) => { if (!home && edit == workArea) ApplyWorkspace(); };
        Content = Docked(header.DockAt(Dock.Top), footer.DockAt(Dock.Bottom), edit);
        ApplyWorkspace();
    }
    void ApplyWorkspace()
    {
        var width = workArea.ActualWidth > 0 ? workArea.ActualWidth : ActualWidth;
        int side = ShowToolNames ? 138 : 48;
        bool left = !focus && inspectorOpen, right = !focus && ShowStack;
        int available = Math.Max(475, (int)width - side - 230);
        int lw = Math.Min(inspectorWidth, available - (right ? 245 : 0));
        int rw = Math.Min(stackWidth, available - (left ? lw : 0));
        void Set(int index, bool open, int w, int min = 0, int max = 440)
        {
            var c = workArea.ColumnDefinitions[index];
            c.MinWidth = open ? min : 0;
            c.MaxWidth = open ? max : 0;
            c.Width = new GridLength(open ? w : 0);
            workArea.Children[index].Visibility = Shown(open);
        }
        if (appearance != null)
        {
            foreach (int column in new[] { 0, 1, 2, 4, 5 }) Set(column, false, 0);
            return;
        }
        Set(0, !focus, side); Set(1, left, lw, 230, 390); Set(2, left, 4);
        Set(4, right, 4); Set(5, right, rw, 245);
        int row = Math.Clamp((int)((workArea.ActualHeight - 40) / railLabels.Count) - 2, 24, 35);
        foreach (var (button, label) in railLabels)
        {
            label.Visibility = Shown(ShowToolNames);
            button.Height = row;
        }
        NameControl(railToggle, ShowToolNames ? L("Masquer les noms", "Hide labels") : L("Afficher les noms des outils", "Show tool labels"));
        void ToggleState(Button b, bool enabled, string title)
        {
            b.Background = Brush(enabled ? "#383045" : Bar);
            b.BorderBrush = Brush(enabled ? "#57456E" : Edge);
            NameControl(b, title);
        }
        ToggleState(leftToggle, left, L("Propriétés de l’outil", "Tool properties") + "   Ctrl+Shift+I");
        ToggleState(rightToggle, right, L("Calques", "Layers") + "   Ctrl+Shift+L");
        ToggleState(focusToggle, focus, (focus ? L("Quitter la concentration", "Exit focus") : L("Concentration", "Focus")) + "   Tab");
        foreach (var (e, min) in fluidHeader) e.Visibility = Shown(width >= min);
        compactLogo.Visibility = Shown(width < 1200);
        count.Visibility = Shown(width >= 1200);
        navigationHelp.Text = width < 990 ? L("Molette · Zoom    Espace · Main", "Wheel · Zoom    Space · Pan")
            : L("Molette pour zoomer   ·   Espace + glisser pour naviguer", "Wheel to zoom   ·   Space + drag to pan");
        navigator!.Height = workArea.ActualHeight < 620 ? 74 : 108;
        mini.Height = navigator.Height;
        UpdateNav();
        QueueLayerThumbnails();
    }
}
