namespace ZHAtlas.App;

sealed partial class Studio
{
    string territoryName = "";
    string ToolTitle(Tool tool) => tool is Tool.Region or Tool.Border
        ? L("Territoires", "Territories") : ToolName(tool);
    void ActivateTool(Tool tool)
    {
        if (tool == Tool.Border) makeProvince = true;
        SetTool(tool);
    }

    static TextBlock SingleLine(string text, int size, string color, bool bold = false)
    {
        var label = Txt(text, size, color, bold);
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.ToolTip = text;
        return label;
    }

    (Guid Id, string Name, bool Locked, bool Visible) inspectorLayer;
    bool SwitchedLayer => inspectorLayer != (vm.Layer.Id, vm.Layer.Name, vm.Layer.Locked, vm.Layer.Visible);

    void InspectorTitle(StackPanel panel)
    {
        var key = Box(Txt(KeyFor(currentTool), 12, Accent, true), ControlFill, 2, 4);
        key.VerticalAlignment = VerticalAlignment.Center;
        key.MinWidth = 28;
        ((FrameworkElement)key.Child).HorizontalAlignment = HorizontalAlignment.Center;
        var title = Txt(ToolTitle(currentTool), 20, Accent);
        title.FontFamily = DisplayFace;
        panel.Add(Docked(key.DockAt(Dock.Right), title));
        if (!player)
        {
            inspectorLayer = (vm.Layer.Id, vm.Layer.Name, vm.Layer.Locked, vm.Layer.Visible);
            var text = vm.Layer.Name;
            if (vm.Layer.Locked) text += L(" · verrouillé", " · locked");
            if (!vm.Layer.Visible) text += L(" · masqué", " · hidden");
            var current = SingleLine(text, 12, vm.Writable ? Accent : Caution);
            var button = MenuTrigger("ActiveLayer", text, () => LayerChoices());
            button.Height = 29; button.Padding = new(4, 0, 6, 0);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.BorderThickness = new(1);
            button.Content = Docked(IconText("E81E", 13).DockAt(Dock.Left), IconText("E70D", 10).DockAt(Dock.Right), current);
            NameControl(button, L("Changer de calque", "Switch layer") + " · " + text);
            panel.Add(button);
        }
        panel.Add(new Border { Height = 1, Margin = new(2, 9, 2, 9), Background = Brush(Edge) });
    }

    IEnumerable<WorkspaceAction> LayerChoices()
    {
        if (player || home) yield break;
        for (int i = Map.Layers.Count - 1; i >= 0; i--)
        {
            var l = Map.Layers[i];
            var index = i;
            var flag = !l.Visible ? L("Masqué", "Hidden") : l.Locked ? L("Verrouillé", "Locked") : "";
            string title = l.Name.Length <= 38 ? l.Name : l.Name[..37] + "…";
            yield return new(title, vm.Current == index ? "E73E" : "E81E", flag, l.Name, () =>
            {
                if (draft.Count == 0 && !player && index < Map.Layers.Count && Map.Layers[index].Id == l.Id)
                    SelectLayerAt(index);
                else status.Text = L("Termine le tracé ou annule avec Échap.", "Finish the path or press Escape to cancel.");
                viewport.Focus();
            });
        }
        yield return new(L("Nouveau calque…", "New layer…"), "E710", "", "", () =>
        {
            if (draft.Count == 0) AddLayer();
            else status.Text = L("Termine le tracé ou annule avec Échap.", "Finish the path or press Escape to cancel.");
        });
    }
    void SelectionIdentity(StackPanel panel, Item item)
    {
        string title = item.Kind switch
        {
            Kind.Land => L("Terre ajoutée", "Added land"),
            Kind.Water => L("Océan creusé", "Carved water"),
            Kind.Biome => BiomeName(item.Asset),
            Kind.Stamp => Map.AssetNames.GetValueOrDefault(item.Asset) ?? names.GetValueOrDefault(item.Asset) ?? item.Asset,
            Kind.Road or Kind.River or Kind.Border when item.Style != PathStyle.Classic => StyleName(item.Style),
            _ => item.Text.Length > 0 ? item.Text.ReplaceLineEndings(" ") : ToolName(Enum.Parse<Tool>(item.Kind.ToString()))
        };
        string info = $"{item.Points.Length:N0} " + L("pt", "pt") + $"   ·   X {item.Points[0].X:0}    Y {item.Points[0].Y:0}";
        if (item.Locked) info += L("    ·   verrouillé", "    ·   locked");
        var box = Box(Col(SingleLine(title, 14, Ink, true), SingleLine(info, 11, Muted)), Bar, 5, 6);
        box.BorderThickness = new(3, 0, 0, 0);
        box.BorderBrush = Brush(item.Kind switch { Kind.Land => "#9ABF92", Kind.Water => "#5AB4D8", _ => ActionFill });
        panel.Add(box);
    }

    // One tool, three drawing intents. Border and Region remain distinct in the
    // file format so legacy documents keep their topology and editable vertices.
    void TerritoryPanel(StackPanel panel)
    {
        ExistingTerritoryPanel(panel);
        int mode = currentTool == Tool.Region ? 1 : makeProvince ? 0 : 2;
        var picker = Choice(L("Frontière et territoire|Île ou polygone|Frontière seule",
            "Border and territory|Island or polygon|Border only").Split('|'), mode, index =>
        {
            if (mode == index) return;
            makeProvince = index != 2;
            SetTool(index == 1 ? Tool.Region : Tool.Border);
        });
        picker.Name = "TerritoryMode";
        picker.DropDownOpened += (_, _) =>
        {
            if (draft.Count == 0) return;
            picker.IsDropDownOpen = false;
            status.Text = L("Termine le tracé ou annule avec Échap.", "Finish or press Escape before switching.");
        };
        panel.Add(picker);
        if (mode != 2)
        {
            var name = Field(territoryName, 100);
            name.Name = "TerritoryName";
            name.TextChanged += (_, _) => territoryName = name.Text;
            panel.Add(Txt(L("Nom du territoire · facultatif", "Territory name · optional"), 12, Muted), name);
        }
    }

    string ProvinceName(int number, int part)
    {
        string name = territoryName.Trim();
        if (name.Length == 0) return L("Territoire ", "Territory ") + number;
        if (part == 0) return name;
        string suffix = $" ({part + 1})";
        return name[..Math.Min(name.Length, 100 - suffix.Length)] + suffix;
    }

    void FinishedTerritory(Guid id, bool keepName = false)
    {
        recentTerritory = id;
        if (!keepName) territoryName = "";
        inspectorView?.ScrollToTop();
        if (currentTool is Tool.Border or Tool.Region) ToolPanel();
    }
}
