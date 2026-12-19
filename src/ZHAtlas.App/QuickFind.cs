using System.Globalization;
using System.Windows.Automation;

namespace ZHAtlas.App;

sealed partial class Studio
{
    string HintFor(Tool tool) => tool switch
    {
        Tool.Select => L("Déplacer, transformer ou supprimer un tampon avec Suppr", "Move, transform or delete a stamp with Del"),
        Tool.Hand => L("Déplacer la vue sans modifier la carte", "Pan without editing the map"),
        Tool.Land => L("Dessiner une île ou un continent", "Draw an island or a continent"),
        Tool.Water => L("Creuser un lac ou redessiner la côte", "Carve a lake or reshape the coast"),
        Tool.Biome => L("Peindre une forêt, une prairie ou un désert et régler la lisière", "Paint forest, meadow or desert and adjust edges"),
        Tool.Paint => L("Changer la texture du sol ou de l’eau", "Change the ground or water texture"),
        Tool.Erase => L("Retirer une matière du sol ou gommer sur un calque", "Erase material on the ground or on a layer"),
        Tool.Stamp => L("Placer un objet, un arbre, une ville ou une montagne", "Place an object, tree, city or mountain"),
        Tool.Road => L("Tracer un chemin de terre, des pavés ou des rails", "Draw dirt roads, cobblestones or rails"),
        Tool.River => L("Créer un cours d’eau, des rapides ou un canal", "Draw a stream, rapids or a canal"),
        Tool.Border => L("Fermer une frontière pour former une province", "Close a border to form a province"),
        Tool.Region => L("Suivre une île ou tracer un polygone", "Follow an island or draw a polygon"),
        Tool.Text => L("Écrire un nom ou une étiquette", "Write a name or label"),
        Tool.Light => L("Éclairer une partie de la carte", "Illuminate a map area"),
        Tool.Measure => L("Mesurer une distance ou une surface", "Measure distance or area"),
        Tool.Lore => L("Explorer les fiches du monde", "Explore world records"),
        Tool.MaskHide or Tool.MaskReveal => L("Peindre sur le masque du calque", "Paint on the layer mask"),
        _ => ""
    };

    IEnumerable<WorkspaceAction> ActionIndex()
    {
        // No map names, file paths or private metadata enter the search index.
        foreach (var tool in RailTools.Concat([Tool.Region, Tool.MaskHide, Tool.MaskReveal]))
        {
            if (player && tool is not (Tool.Hand or Tool.Measure or Tool.Lore)) continue;
            string name = tool == Tool.Region ? L("Île ou polygone", "Island or polygon") : ToolTitle(tool);
            yield return new(name, "", KeyFor(tool), HintFor(tool), () => ActivateTool(tool), tool);
        }
        if (!player)
        {
            if (draft.Count == 0) yield return new(L("Nouveau calque…", "New layer…"), "E81E", "",
                L("Ajouter un calque à la pile", "Add a layer to the stack"), AddLayer);
            foreach (var style in new[] { PathStyle.Railway, PathStyle.Dirt, PathStyle.Cobbles, PathStyle.Trail })
            {
                yield return new(StyleName(style), "", "", style == PathStyle.Railway
                    ? L("Chemin de fer et pont ferroviaire entre les îles", "Railroad and railway bridge between islands")
                    : L("Routes et ponts sur les rivières", "Roads and bridges over rivers"),
                    () => { roadStyle = style; SetTool(Tool.Road); }, Tool.Road);
            }
            if (draft.Count == 0)
            {
                yield return new(L("Raccords ferroviaires…", "Rail approaches…"), "", "",
                    L("Voie ferrée, transition, tablier et piles", "Railway transition, deck and piers"),
                    () => OpenSurfaceCommand(true), Tool.Road);
                yield return new(L("Fondu au sol…", "Ground blending…"), "", "",
                    L("Mélanger la base du décor et des villes avec le terrain", "Blend buildings and scenery into terrain"),
                    () => OpenSurfaceCommand(false), Tool.Stamp);
            }
        }
        foreach (var entry in MapActions().Concat(FileActions())) yield return entry;
        yield return new(L("Panneau des calques", "Layers panel"), "E81E", "Ctrl+Shift+L",
            L("Afficher ou masquer la pile et les modes de fusion", "Show or hide layers and blend modes"), ToggleLayers);
        yield return new(L("Propriétés de l’outil", "Tool properties"), "E790", "Ctrl+Shift+I",
            L("Afficher ou masquer les réglages", "Show or hide tool settings"), ToggleInspector);
        yield return new(L("Noms des outils", "Tool names"), "E700", "",
            L("Déplier ou réduire la barre d’outils", "Expand or collapse the toolbar"), ToggleNames);
        yield return new(L("Concentration", "Focus mode"), "E740", "Tab",
            L("Afficher ou masquer les panneaux", "Show or hide panels"), ToggleFocus);
    }

    void QuickFind()
    {
        if (gesture != null || home) return;
        var index = ActionIndex().ToList();
        var search = Field();
        search.Name = "CommandQuery"; search.FontSize = 17; search.Padding = new(10, 9, 10, 9);
        NameControl(search, L("Rechercher un outil ou une commande", "Search tools and commands"));
        var list = new ListBox { BorderThickness = new(0), Foreground = Brush(Ink), Background = Brush(Bar),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Name = "CommandList" };
        AutomationProperties.SetName(list, L("Commandes", "Commands"));
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        var empty = Txt(L("Aucun résultat. Essaie « carte » ou « zoom ».", "No matches. Try “map” or “zoom”."), 15, Muted);
        empty.HorizontalAlignment = HorizontalAlignment.Center;
        var result = new Grid(); result.Add(list, empty);
        var stats = Txt("", 12, Accent);
        var hint = SingleLine(L("↑ ↓   Parcourir      Entrée   Valider      Échap   Fermer", "↑ ↓   Navigate      Enter   Choose      Esc   Close"), 12, Muted);
        var footer = Docked(stats.DockAt(Dock.Right), hint); footer.Margin = new(0, 9, 0, 0);
        var window = new Window { Owner = this, Title = L("Outils et commandes", "Tools and commands"),
            ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(630, ActualWidth - 50), Height = Math.Min(556, ActualHeight - 48),
            ResizeMode = ResizeMode.NoResize, Background = Brush(Bar), Foreground = Brush(Ink) };
        var title = Docked(IconText("E721").DockAt(Dock.Left), Txt(window.Title, 18, Ink, true));
        var top = Col(title, search); top.Margin = new(0, 0, 0, 9);
        window.Content = Box(Docked(top.DockAt(Dock.Top), footer.DockAt(Dock.Bottom), result), Bar, 16);
        WorkspaceAction? chosen = null;
        void Choose()
        {
            if (list.SelectedItem is not ListBoxItem { Tag: WorkspaceAction command }) return;
            chosen = command; window.DialogResult = true;
        }
        void Filter()
        {
            list.Items.Clear();
            var words = search.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            bool Match(string text, string word) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, word,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
            int Score(WorkspaceAction entry) => words.Count(word => Match(entry.Label, word)) * 2 +
                (entry.Keys.Equals(search.Text.Trim(), StringComparison.OrdinalIgnoreCase) && words.Length > 0 ? 10 : 0);
            foreach (var entry in index.Where(a => words.All(w => Match($"{a.Label} {a.Hint} {a.Keys}", w))).OrderByDescending(Score))
            {
                FrameworkElement icon = entry.Tool is { } tool ? ToolMark(tool) : IconText(entry.Glyph);
                var badge = Box(icon, "#322D40", 8, 6);
                badge.VerticalAlignment = VerticalAlignment.Center; badge.Margin = new(0, 0, 6, 0);
                var name = SingleLine(entry.Label, 14, Ink, true);
                var note = SingleLine(entry.Hint, 12, "#C3BECD");
                name.Margin = note.Margin = new(4, 0, 4, 0);
                var row = new ListBoxItem { Tag = entry, Padding = new(9, 6, 9, 6), HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Content = Docked(badge.DockAt(Dock.Left), Txt(entry.Keys, 12, Accent, true).DockAt(Dock.Right), Col(name, note)),
                    Style = (Style)FindResource("CommandResult") };
                AutomationProperties.SetName(row, entry.Label + " " + entry.Hint);
                row.MouseLeftButtonUp += (_, e) => { if (row.IsSelected) { e.Handled = true; Choose(); } };
                list.Items.Add(row);
            }
            empty.Visibility = Shown(list.Items.Count == 0);
            stats.Text = list.Items.Count.ToString();
            if (list.Items.Count > 0) { list.SelectedIndex = 0; list.ScrollIntoView(list.SelectedItem); }
        }
        search.TextChanged += (_, _) => Filter();
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; Choose(); }
            else if (e.Key == Key.Escape) { e.Handled = true; window.DialogResult = false; }
            else if ((e.Key == Key.Down || e.Key == Key.Up) && list.Items.Count > 0)
            {
                e.Handled = true;
                list.SelectedIndex = Math.Clamp(list.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, list.Items.Count - 1);
                list.ScrollIntoView(list.SelectedItem);
            }
        };
        window.Loaded += (_, _) => search.Focus();
        Filter();
        if (window.ShowDialog() == true && chosen != null)
        {
            if (chosen.Tool.HasValue && draft.Count > 0 &&
                MessageBox.Show(this, L("Abandonner le tracé en cours ?", "Discard the unfinished path?"), "ZH Atlas",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (chosen.Tool.HasValue && (focus || !inspectorOpen)) ToggleInspector();
            Safe(chosen.Run);
        }
        if (!home) viewport.Focus();
    }
}
