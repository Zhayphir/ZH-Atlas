using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace ZHAtlas.App;

sealed partial class Studio
{
    TextBlock navigationHelp = null!;
    Image compactLogo = null!;
    readonly List<(FrameworkElement Element, int Threshold)> fluidHeader = [];
    sealed record WorkspaceAction(string Label, string Glyph, string Keys, string Hint, Action Run, Tool? Tool = null);

    IEnumerable<WorkspaceAction> FileActions()
    {
        yield return new(L("Nouveau projet", "New project"), "E710", "Ctrl+N", L("Créer une carte", "Create a map"), New);
        yield return new(L("Ouvrir un projet…", "Open project…"), "E8E5", "Ctrl+O", ".zhatlas", ChooseFile);
        yield return new(L("Enregistrer", "Save"), "E74E", "Ctrl+S", L("Sauvegarder la carte", "Save this map"), () => Save());
        yield return new(L("Enregistrer sous…", "Save as…"), "E792", "Ctrl+Shift+S", L("Créer une copie", "Save a copy"), () => Save(true));
        if (!player)
            yield return new(L("Versions locales", "Local versions"), "E81C", "", L("Historique des sauvegardes", "Snapshot history"), VersionsDialog);
        yield return new(L("Exporter…", "Export…"), "E72D", "Ctrl+P", "PNG, JPG, WebP, TIFF, PDF, SVG", ExportDialog);
        yield return new(L("Paramètres", "Settings"), "E713", "", L("Langue, préférences et raccourcis", "Language, preferences and shortcuts"), SettingsDialog);
        yield return new(L("Guide rapide", "Quick guide"), "E897", "F1", L("Aide et raccourcis", "Help and shortcuts"), Help);
        yield return new(L("Retour à l’accueil", "Back to home"), "E80F", "", L("Mes cartes", "My maps"), GoHome);
    }
    IEnumerable<WorkspaceAction> MapActions()
    {
        if (!player)
        {
            yield return new(L("Réglages de la carte", "Map settings"), "E8B9", "", L("Grille, échelle, textures et littoral", "Grid, scale, textures and coast"), MapOptions);
            yield return new(L("Dimensions", "Dimensions"), "E740", "", L("Redimensionner ou recadrer", "Resize or reframe"), ResizeDialog);
            yield return new("Plugins", "E74C", "", L("Packs et ressources graphiques", "Packs and artwork"), PluginsDialog);
            yield return new(L("Univers", "World"), "E774", "", L("Fiches, chronologie et diplomatie", "Records, timeline and diplomacy"), () => WorldDialog());
            if (vm.Layer.Items.Count > 0)
                yield return new(L("Objets du calque", "Layer objects"), "E8FD", "", L("Retrouver et sélectionner un objet", "Find and select an object"), ObjectList);
        }
        yield return new(L("Ajuster la carte", "Fit map"), "E9A6", "Ctrl+0", L("Vue complète", "Show the whole map"), Fit);
        yield return new(L("Zoom à 100 %", "Zoom to 100%"), "E71E", "Ctrl+1", L("Taille réelle", "Actual size"), () => ZoomAt(1 / zoom));
        yield return new(L("Réinitialiser la disposition", "Reset workspace"), "E777", "", L("Panneaux, mini-carte et noms", "Panels, navigator and labels"), ResetWorkspace);
    }
    void GoHome() { if (Leave()) Dashboard(); }
    ContextMenu? activeActions;
    Button MenuTrigger(string name, string label, Func<IEnumerable<WorkspaceAction>> actions)
    {
        var arrow = IconText("E70D", 10);
        Button b = null!;
        b = Btn(InlineBar(Txt(label, 13, Ink, true), arrow), () =>
        {
            var menu = new ContextMenu { Style = (Style)FindResource("WorkspacePopup"), PlacementTarget = b, Placement = PlacementMode.Bottom,
                Background = Brush(PanelBg), BorderBrush = Brush(Edge), Foreground = Brush(Ink),
                Padding = new(3), MinWidth = 262, VerticalOffset = 5 };
            foreach (var entry in actions())
            {
                var icon = IconText(entry.Glyph, 15);
                icon.Width = 26; icon.Foreground = Brush(Accent);
                var row = new MenuItem { Header = entry.Label, Icon = icon, InputGestureText = entry.Keys,
                    Style = (Style)FindResource("WorkspaceEntry") };
                if (entry.Hint != "") row.ToolTip = entry.Hint;
                row.Click += (_, _) => Safe(entry.Run);
                menu.Items.Add(row);
            }
            activeActions = menu;
            menu.Closed += (_, _) => { if (activeActions == menu) activeActions = null; };
            menu.IsOpen = true;
        }, tip: label);
        b.Background = Brush(Bar); b.BorderThickness = new(0);
        b.Name = name; b.Padding = new(5, 3, 5, 3); b.Height = 34;
        return b;
    }

    FrameworkElement WorkspaceHeader()
    {
        fluidHeader.Clear();
        T Adaptive<T>(T element, int min) where T : FrameworkElement
        {
            fluidHeader.Add((element, min)); return element;
        }
        compactLogo = Logo(34);
        var wordmark = Adaptive(Logo(37, horizontal: true), 1200);
        wordmark.Name = "EditorWordmark";
        var logo = Btn(InlineBar(compactLogo, wordmark), GoHome, tip: L("Accueil", "Home"));
        logo.Background = Brush(Bar); logo.Padding = new(2, 0, 2, 0); logo.BorderThickness = new(0);
        saveButton = IconBtn("E74E", L("Enregistrer", "Save") + "   Ctrl+S", () => Save());
        undoButton = IconBtn("E7A7", L("Annuler", "Undo") + "   Ctrl+Z", UndoGesture);
        redoButton = IconBtn("E7A6", L("Rétablir", "Redo") + "   Ctrl+Y", () => { if (!player) { vm.Redo(); ToolPanel(); } });
        var start = InlineBar(logo, Divider(), MenuTrigger("FileMenu", L("Fichier", "File"), FileActions),
            MenuTrigger("MapMenu", L("Carte", "Map"), MapActions), saveButton, Divider(), undoButton, redoButton);
        docTitle.TextWrapping = TextWrapping.NoWrap; docTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        docTitle.FontSize = 14; docTitle.Margin = new(2, 0, 8, 0);
        unsaved = new Border { Width = 7, Height = 7, CornerRadius = new(4), Background = Brush(Accent),
            Margin = new(8, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            ToolTip = L("Modifications non enregistrées", "Unsaved changes") };
        var document = Docked(unsaved.DockAt(Dock.Left), docTitle);
        document.HorizontalAlignment = HorizontalAlignment.Center;
        var shortcut = Box(Txt("Ctrl K", 11, Accent, true), ControlFill, 0, 4);
        shortcut.Margin = new(18, 0, 0, 0);
        var find = Btn(InlineBar(IconText("E721", 15),
            Adaptive(Txt(L("Rechercher", "Search"), 12, Muted), 1100), Adaptive(shortcut, 1100)), QuickFind,
            tip: L("Trouver un outil ou une commande", "Find a tool or command") + "   Ctrl+K");
        find.Name = "OpenQuickFind"; find.Height = 33; find.Padding = new(9, 0, 6, 0);
        find.Background = Brush(PanelBg);
        focusToggle = IconBtn("E740", L("Concentration", "Focus"), ToggleFocus);
        focusToggle.Name = "FocusView";
        var plugins = Btn(InlineBar(IconText("E74C", 15), Txt("Plugins")), PluginsDialog);
        var world = Btn(InlineBar(IconText("E774", 15), Txt(L("Univers", "World"))), () => WorldDialog());
        foreach (var b in new[] { plugins, world }) { b.Padding = new(5, 2, 5, 2); b.Background = Brush(Bar); b.BorderThickness = new(0); }
        NameControl(plugins, L("Plugins et ressources", "Plugins and assets"));
        NameControl(world, L("Univers", "World"));
        var exportIcon = IconText("E72D", 15);
        exportIcon.Foreground = Brushes.White;
        var export = Btn(InlineBar(exportIcon, Txt(L("Exporter", "Export"), 13, "#FFFFFF", true)), ExportDialog, true,
            L("Exporter une image", "Export an image") + "   Ctrl+P");
        export.Height = 34; export.Padding = new(11, 0, 6, 0);
        var actions = InlineBar(find, Adaptive(plugins, 1280), Adaptive(world, 1280), Divider(), focusToggle,
            Adaptive(IconBtn("E713", L("Paramètres", "Settings"), SettingsDialog), 1030),
            Adaptive(IconBtn("E897", L("Aide", "Help") + "   F1", Help), 1370), export);
        var header = Box(Docked(start.DockAt(Dock.Left), actions.DockAt(Dock.Right), document), Bar, 7);
        header.BorderBrush = Brush(Trim); header.BorderThickness = new(0, 0, 0, 1);
        return header;
    }

    void UndoGesture()
    {
        if (player) return;
        if (draft.Count > 0) BackPoint();
        else { vm.Undo(); ToolPanel(); }
    }
    void SyncWorkspaceButtons()
    {
        if (unsaved == null) return;
        unsaved.Visibility = Shown(vm.Dirty);
        UpdateHistoryButtons();
    }
    void UpdateHistoryButtons()
    {
        if (undoButton == null) return;
        undoButton.IsEnabled = !player && (draft.Count > 0 || vm.UndoCount > 0);
        redoButton.IsEnabled = !player && vm.RedoCount > 0 && draft.Count == 0;
    }
    FrameworkElement WorkspaceFooter()
    {
        Button Switch(string code, string title, string name, Action command)
        {
            var button = Btn(InlineBar(IconText(code, 15), Txt(title, 12)), command, tip: title);
            button.Height = 29; button.Padding = new(7, 0, 3, 0); button.Name = name;
            return button;
        }
        leftToggle = Switch("E790", L("Outil", "Tool"), "ToolPanelToggle", ToggleInspector);
        rightToggle = Switch("E81E", L("Calques", "Layers"), "LayerPanelToggle", ToggleLayers);
        zoomLabel.Click -= ZoomOne; zoomLabel.Click += ZoomOne;
        zoomLabel.MinWidth = 65;
        NameControl(zoomLabel, L("Zoom à 100 %", "Zoom to 100%") + "   Ctrl+1");
        var smaller = Btn("−", () => ZoomAt(.8), tip: L("Réduire", "Zoom out"));
        var bigger = Btn("+", () => ZoomAt(1.25), tip: L("Agrandir", "Zoom in"));
        var reset = Btn(L("Ajuster", "Fit"), Fit, tip: "Ctrl+0");
        foreach (var b in new[] { smaller, zoomLabel, bigger, reset })
        {
            b.Height = 29; b.Padding = new(8, 0, 8, 0); b.Background = Brush(PanelBg);
        }
        coords.Text = "X  —    Y  —"; coords.MinWidth = 96;
        status.Text = ""; status.TextTrimming = TextTrimming.CharacterEllipsis; status.TextWrapping = TextWrapping.NoWrap;
        status.SetBinding(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = status });
        var help = navigationHelp = SingleLine(L("Molette pour zoomer   ·   Espace + glisser pour naviguer", "Wheel to zoom   ·   Space + drag to pan"), 12, Muted);
        var trigger = new DataTrigger { Binding = new System.Windows.Data.Binding("Text") { Source = status }, Value = "" };
        trigger.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible));
        var style = new Style(typeof(TextBlock)); style.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
        style.Triggers.Add(trigger); help.Style = style;
        var message = new Grid(); message.Add(status, help);
        var start = InlineBar(leftToggle, rightToggle, Divider(), coords, count, Divider());
        var end = InlineBar(Check(L("Aimant", "Snap"), snap, v => snap = v),
            Check(L("Joueur", "Player"), player, SwitchPlayer), Divider(), smaller, zoomLabel, bigger, reset);
        var footer = Box(Docked(start.DockAt(Dock.Left), end.DockAt(Dock.Right), message), Bar, 4);
        footer.BorderBrush = Brush(Edge); footer.BorderThickness = new(0, 1, 0, 0);
        return footer;
    }
}
