using System.Windows.Controls.Primitives;

namespace ZHAtlas.App;

sealed partial class Studio
{
    Guid? recentTerritory, recentPath;

    static bool IsColorPath(Item item) => item.Kind is Kind.Road or Kind.River or Kind.Line;
    static string PathLabel(Item item) => item.Kind switch
    {
        Kind.Road when item.Style == PathStyle.Railway => L("Voie ferrée", "Railway"),
        Kind.Road => L("Route", "Road"),
        Kind.River => L("Rivière", "River"),
        _ => L("Tracé", "Path")
    };

    void ExistingPathPanel(StackPanel panel)
    {
        if (!vm.Layer.Visible) return;
        var kind = currentTool switch { Tool.Road => Kind.Road, Tool.River => Kind.River, _ => Kind.Line };
        var items = vm.Layer.Items.Where(i => i.Kind == kind).Reverse().ToList();
        if (items.Count == 0) return;
        int index = Math.Max(0, items.FindIndex(i => i.Id == recentPath));
        var pick = Choice(TerritoryCaptions(items, compact: true), index, i => recentPath = items[i].Id);
        pick.ToolTip = TerritoryCaption(items[index]);
        pick.SelectionChanged += (_, _) =>
        {
            if (pick.SelectedIndex >= 0) pick.ToolTip = TerritoryCaption(items[pick.SelectedIndex]);
        };
        pick.Name = "ExistingPath";
        NameControl(pick, L("Tracés existants du calque", "Existing paths on this layer"));
        panel.Add(Head(L("Modifier un tracé", "Edit a path")), pick, PathButton(() => items[pick.SelectedIndex]),
            Head(L("Nouveau tracé", "New path")));
    }

    Button PathButton(Func<Item> source)
    {
        var button = Btn(L("Couleur et tracé…", "Path appearance…"), () => TerritoryAppearance(source()), true,
            L("Voir les changements de couleur, d’épaisseur et d’opacité sur la carte.",
                "Preview color, width and opacity changes on the map."));
        button.Name = "PathAppearance";
        return button;
    }

    static string TerritoryCaption(Item item, bool compact = false)
    {
        string name = item.Kind == Kind.Border ? L("Frontière", "Border")
            : string.IsNullOrWhiteSpace(item.Text) ? L("Territoire", "Territory") : item.Text.ReplaceLineEndings(" ");
        if (IsColorPath(item)) name = item.Style == PathStyle.Classic ? PathLabel(item) : StyleName(item.Style);
        var start = item.Points[0];
        if (compact) return $"{name} · {start.X:0}, {start.Y:0}";
        var end = item.Points[^1];
        var span = (item.Kind == Kind.Border || IsColorPath(item)) && start != end ? $" → {end.X:0}, {end.Y:0}" : "";
        return $"{name}   ·   {start.X:0}, {start.Y:0}{span}";
    }

    static IEnumerable<string> TerritoryCaptions(IEnumerable<Item> items, bool compact = false)
    {
        // Several strokes may start and end at exactly the same junctions.
        var counts = new Dictionary<string, int>();
        foreach (var item in items)
        {
            string label = TerritoryCaption(item, compact);
            int count = counts[label] = counts.GetValueOrDefault(label) + 1;
            yield return count == 1 ? label : $"({count})  {label}";
        }
    }

    void ExistingTerritoryPanel(StackPanel panel)
    {
        // Transparent objects are deliberately ignored by canvas hit-testing. Keep them here.
        if (!vm.Layer.Visible) return;
        var items = vm.Layer.Items.Where(i => i.Kind is Kind.Region or Kind.Border).Reverse().ToList();
        if (items.Count == 0) return;
        int index = items.FindIndex(i => i.Id == recentTerritory);
        if (index < 0) index = Math.Max(0, items.FindIndex(i => i.Kind == Kind.Region));
        var pick = Choice(TerritoryCaptions(items), index, i => recentTerritory = items[i].Id);
        pick.Name = "ExistingTerritory";
        NameControl(pick, L("Tracés existants du calque", "Existing shapes on this layer"));
        panel.Add(Head(L("Modifier un tracé", "Edit an existing shape")), pick,
            AppearanceButton(() => items[pick.SelectedIndex]));
        if (items.Exists(i => i.Kind == Kind.Region))
            panel.Add(Btn(L("Rechercher une province…", "Find a province…"), () => ObjectList(Kind.Region),
                tip: L("Choisis une surface pour la diviser ou retrouver sa frontière.", "Choose a region to split or locate its border.")));
        panel.Add(Head(L("Nouveau tracé", "New shape")));
    }

    Button AppearanceButton(Func<Item> source)
    {
        var button = Btn(L("Remplissage et frontière…", "Fill and border…"), () => TerritoryAppearance(source()), true,
            L("Ajuste les couleurs, l’épaisseur et les opacités du tracé choisi.",
              "Adjust colors, width and opacity on the chosen shape."));
        button.Name = "TerritoryAppearance";
        return button;
    }

    void TerritoryAppearance(Item source)
    {
        if (player || home || appearance != null || gesture != null) return;
        if (draft.Count != 0 || !pendingFrontier.IsCompleted)
        {
            status.Text = L("Termine le tracé ou annule avec Échap.", "Finish the path or press Escape to cancel.");
            return;
        }
        bool path = IsColorPath(source);
        IReadOnlyList<Item> surfaces = path ? [] : vm.RelatedTerritories(source);
        IReadOnlyList<Item> borders = path
            ? vm.Layer.Visible && vm.Layer.Items.Any(i => ReferenceEquals(i, source)) ? [source] : []
            : vm.RelatedBorders(source);
        if (surfaces.Count + borders.Count == 0)
        {
            ToolPanel();
            status.Text = L("Vérifie le calque actif et sa visibilité.", "Check the active layer and its visibility.");
            return;
        }

        var edit = new TerritoryStyleDraft(vm, surfaces.Concat(borders));
        var apply = Btn(L("Appliquer", "Apply"), () => FinishAppearance(true), true);
        apply.Name = "ApplyStyle";
        var warning = Txt(L("Couleur attendue au format #RRGGBB.", "Enter a color in #RRGGBB format."), 12, "#FFBC94");
        warning.Visibility = Visibility.Collapsed;
        var tabs = new UniformGrid { Rows = 1, Margin = new(0, 0, 0, 7) };
        var panes = new Grid();
        var options = new Dictionary<Kind, (Button Tab, FrameworkElement Body, Action Activate)>();
        TextBox? activeHex = null;
        var palette = new PersonalSwatches(PaletteFile, color =>
        {
            if (activeHex is { IsEnabled: true }) activeHex.Text = color;
        });
        var scroll = Scroll(Col(panes, palette));

        void Switch(Kind kind)
        {
            foreach (var (key, page) in options)
            {
                bool active = key == kind;
                page.Body.Visibility = Shown(active);
                page.Tab.Background = Brush(active ? Purple : Bar);
                page.Tab.BorderBrush = Brush(active ? "#A087C4" : Edge);
                page.Tab.Foreground = Brush(active ? "#FFFFFF" : Muted);
                if (active) page.Activate();
            }
            scroll.ScrollToTop();
        }

        void Section(IReadOnlyList<Item> items, bool area)
        {
            if (items.Count == 0) return;
            string prefix = path ? "Path" : area ? "Region" : "Border";
            var kind = items[0].Kind;
            var dot = new Border { Width = 14, Height = 14, CornerRadius = new(4), Margin = new(1, 0, 5, 0),
                BorderBrush = Brush("#90FFFFFF"), BorderThickness = new(1) };
            string title = path ? PathLabel(source) : area ? L("Territoire", "Territory") : L("Frontière", "Border");
            var tab = Btn(InlineBar(dot, Txt(title, 13, Ink, true)), () => Switch(kind), tip: title);
            tab.Name = prefix + "Tab";
            tab.Padding = new(4, 5, 4, 5);
            if (!path) tabs.Add(tab);
            var content = Col();
            var picker = Choice(TerritoryCaptions(items), 0);
            picker.Name = prefix + "Picker";
            NameControl(picker, area ? L("Territoire à modifier", "Territory to edit") : L("Frontière à modifier", "Border to edit"));
            var caption = SingleLine(TerritoryCaption(items[0]), 12, Accent);
            var body = Col(items.Count > 1 ? picker : caption, content);
            TextBox hex = null!;
            bool editable = false;
            void Activate()
            {
                activeHex = hex;
                palette.SetActive(hex.Text, editable);
            }
            options.Add(kind, (tab, body, Activate));
            panes.Add(body);

            void Load(int index)
            {
                var original = items[index];
                var id = original.Id;
                Item Value() => edit[id];
                void Set(Item next)
                {
                    if (next == Value() || appearance?.Draft != edit) return;
                    edit.Set(next);
                    PreviewStyle();
                }
                content.Children.Clear();
                var fields = Col();
                fields.IsEnabled = editable = path ? vm.CanRestylePath(original) : vm.CanRestyle(original);
                void Scale(string key, string label, float value, Action<float> change, bool width = false)
                {
                    var slider = Range(value, width ? Math.Min(.5, value) : 0, width ? Math.Max(90, value) : 100, width ? .5 : 1);
                    slider.Name = prefix + key;
                    fields.Add(ToolScale(label, slider, v => change((float)v)));
                }

                if (area)
                {
                    var name = Field(Value().Text, Math.Max(100, Value().Text.Length));
                    name.Name = "RegionName";
                    NameControl(name, L("Nom du territoire", "Territory name"));
                    name.TextChanged += (_, _) =>
                    {
                        // Names appear in the object list, not on the painted surface.
                        if (appearance?.Draft == edit) edit.Set(Value() with { Text = name.Text });
                    };
                    fields.Add(Docked(Txt(L("Nom", "Name"), 12, Muted).DockAt(Dock.Left), name));
                    float fill = Value().FillOpacity ?? (original.Style == PathStyle.Classic ? 1 : .26f);
                    Scale("Fill", L("Remplissage %", "Fill %"), fill * 100, v => Set(Value() with { FillOpacity = v / 100 }));
                }
                else
                {
                    string style = original.Dashed ? L("Pointillés", "Dashed") : StyleName(original.Style);
                    if (!path || original.Dashed) fields.Add(SingleLine(style, 12, Muted));
                    Scale("Size", L("Épaisseur du trait · px", "Stroke width · px"), Value().Size, v => Set(Value() with { Size = v }), true);
                }
                Scale("Opacity", area ? L("Opacité globale %", "Overall opacity %") : L("Opacité du trait %", "Stroke opacity %"),
                    Value().Opacity * 100, v => Set(Value() with { Opacity = v / 100 }));
                if (area)
                {
                    var outline = Check(L("Contour de la surface", "Area outline"), Value().Outline,
                        on => Set(Value() with { Outline = on }));
                    outline.Name = "RegionOutline";
                    fields.Add(outline);
                    Scale("Size", L("Taille du motif et du contour · px", "Pattern and outline size · px"),
                        Value().Size, v => Set(Value() with { Size = v }), true);
                }
                if (path && original.Style != PathStyle.Classic && !original.Dashed)
                {
                    float scale = Value().TextureScale * 100;
                    var pattern = Range(scale, Math.Min(50, scale), Math.Max(200, scale));
                    pattern.Name = "PathTextureScale";
                    fields.Add(ToolScale(L("Échelle du motif %", "Pattern scale %"), pattern,
                        v => Set(Value() with { TextureScale = (float)v / 100 })));
                }
                var color = hex = Field(Value().Color, 7);
                string colorTitle = area ? L("Couleur du territoire", "Area color") : L("Couleur du trait", "Stroke color");
                fields.Add(ColorEditor(color, prefix, colorTitle, value =>
                {
                    if (value != null) Set(Value() with { Color = value });
                    apply.IsEnabled = picker.IsEnabled = tabs.IsEnabled = value != null;
                    warning.Visibility = Shown(value == null);
                    if (color == activeHex) palette.SetActive(value, editable);
                }, dot));
                if (!editable) content.Add(Txt(L("Élément ou calque verrouillé.", "Locked object or layer."), 12, "#FFBC94"));
                if (!area && !path && vm.RelatedTerritories(original).Count > 1)
                    content.Add(Txt(L("Le trait est commun aux territoires voisins.", "This line is shared by adjacent territories."), 12, Accent));
                if (area && (original.BorderIds?.Length ?? 0) > vm.RelatedBorders(original).Count)
                    content.Add(Txt(L("Affiche les calques des frontières masquées pour modifier leur trait.",
                        "Show hidden border layers to edit their strokes."), 12, Accent));
                content.Add(fields);
            }
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedIndex < 0) return;
                Load(picker.SelectedIndex);
                Activate();
            };
            Load(0);
        }
        Section(surfaces, true);
        Section(borders, false);
        Switch(source.Kind);
        if (path) tabs.Visibility = Visibility.Collapsed;
        var help = Txt(L("Glisser pour déplacer\nMolette pour zoomer", "Drag to pan · Scroll to zoom"), 11, Muted);
        var fitMap = Btn(L("Ajuster la carte", "Fit map"), Fit, tip: "Ctrl+0");
        var navigation = Docked(fitMap.DockAt(Dock.Right), help);
        var panel = Docked(tabs.DockAt(Dock.Top), warning.DockAt(Dock.Top), navigation.DockAt(Dock.Bottom), scroll);
        ShowAppearance(edit, source, panel, apply);
    }
}
