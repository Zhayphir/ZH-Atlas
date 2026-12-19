namespace ZHAtlas.App;

// One local palette shared by all color fields. Saving a swatch is
// explicit and independent of Apply/Cancel on the project.
sealed class PersonalSwatches : StackPanel
{
    readonly ColorPalette? palette;
    readonly Button add, remove;
    readonly WrapPanel saved = Row();
    readonly TextBlock message = Txt("", 12, Muted);
    readonly Action<string> pick;
    readonly Dictionary<string, Button> tiles = new(StringComparer.OrdinalIgnoreCase);
    string? current;
    bool editable;

    public PersonalSwatches(string file, Action<string> pickColor)
    {
        pick = pickColor;
        add = Btn(L("+ Enregistrer", "+ Save color"), () => Change(true),
            tip: L("Garder la couleur active pour toutes tes cartes", "Save this color across all maps"));
        add.Name = "SaveColor";
        remove = Btn(StudioPaletteIcon(), () => Change(false),
            tip: L("Retirer la couleur active de la palette", "Remove current color from palette"));
        remove.Name = "RemoveColor";
        foreach (var b in new[] { add, remove }) { b.Padding = new(8, 3, 8, 3); b.Height = 29; }
        Children.Add(new Border { Height = 1, Margin = new(4, 9, 4, 7), Background = Brush(Edge) });
        Children.Add(Docked(remove.DockAt(Dock.Right), add.DockAt(Dock.Right), Txt(L("Ma palette", "My palette"), 14, Ink, true)));
        saved.Margin = new(0, 4, 0, 0);
        Children.Add(saved);
        Children.Add(message);
        try { palette = new ColorPalette(file); RefreshTiles(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { Report(e); }
        SetActive(null, false);
    }

    static TextBlock StudioPaletteIcon() => new()
    {
        FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"),
        Text = "\uE74D", FontSize = 14, VerticalAlignment = VerticalAlignment.Center
    };

    void Report(Exception e)
    {
        message.Foreground = Brush("#FFBC94");
        message.Text = L("Palette locale indisponible. ", "Local palette unavailable. ") + e.Message;
        message.Visibility = Visibility.Visible;
    }

    public void SetActive(string? hex, bool enabled)
    {
        if (current != null && tiles.TryGetValue(current, out var old))
        {
            old.BorderBrush = Brush(Edge);
            old.BorderThickness = new(1);
        }
        current = hex;
        editable = enabled;
        saved.IsEnabled = editable;
        bool present = current != null && tiles.ContainsKey(current);
        if (present)
        {
            var selected = tiles[current!];
            selected.BorderBrush = Brushes.White;
            selected.BorderThickness = new(2);
        }
        add.IsEnabled = editable && current != null && !present && palette != null;
        remove.IsEnabled = editable && present;
    }

    void Change(bool adding)
    {
        if (!editable || current == null || palette == null) return;
        try
        {
            if (adding) palette.Add(current); else palette.Remove(current);
            RefreshTiles();
            SetActive(current, editable);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { Report(e); }
    }

    void RefreshTiles()
    {
        saved.Children.Clear();
        tiles.Clear();
        foreach (string color in palette!.Colors)
        {
            var button = Swatch(color, pick);
            button.Name = "SavedColor";
            button.Tag = color;
            saved.Children.Add(button);
            tiles.Add(color, button);
        }
        message.Foreground = Brush(Muted);
        message.Text = tiles.Count == 0
            ? L("Enregistre une couleur pour la réutiliser sur tes autres cartes.", "Save a color here to reuse it on other maps.")
            : L("Couleurs enregistrées sur ce PC", "Colors saved on this PC");
    }

    public static Button Swatch(string color, Action<string> use)
    {
        var b = Btn("", () => use(color), tip: color);
        b.Width = b.Height = 27;
        b.Padding = new(0);
        b.Margin = new(3);
        b.Background = Brush(color);
        b.BorderThickness = new(1);
        b.BorderBrush = Brush(Edge);
        return b;
    }
}
