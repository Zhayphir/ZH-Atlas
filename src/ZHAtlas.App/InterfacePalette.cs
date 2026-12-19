namespace ZHAtlas.App;

internal static partial class Ui
{
    // UI brushes use role names. Literal project colors always bypass the theme.
    public const string Base = "Atlas.Base";
    public const string Bar = "Atlas.Bar";
    public const string PanelBg = "Atlas.PanelBg";
    public const string Edge = "Atlas.Edge";
    public const string ActionFill = "Atlas.ActionFill";
    public const string Accent = "Atlas.Accent";
    public const string Ink = "Atlas.Ink";
    public const string Muted = "Atlas.Muted";
    public const string SelectedFill = "Atlas.SelectedFill";
    public const string Trim = "Atlas.Trim";
    public const string FieldFill = "Atlas.FieldFill";
    public const string FieldLine = "Atlas.FieldLine";
    public const string ControlFill = "Atlas.ControlFill";
    public const string TrackFill = "Atlas.TrackFill";
    public const string ScrollFill = "Atlas.ScrollFill";
    public const string HoverTint = "Atlas.HoverTint";
    public const string Caution = "Atlas.Caution";
    public const string EnabledInk = "Atlas.EnabledInk";
    public const string EnabledFill = "Atlas.EnabledFill";
    public const string EnabledEdge = "Atlas.EnabledEdge";
    public const string CheckerA = "Atlas.CheckerA";
    public const string CheckerB = "Atlas.CheckerB";

    static readonly (string Role, string Cabinet, string Paper)[] Roles =
    [
        (Base, "#171211", "#D9D1C2"),
        (Bar, "#221B18", "#EEE7D9"),
        (PanelBg, "#29211E", "#F5F0E6"),
        (Edge, "#544335", "#C7BBA6"),
        (ActionFill, "#85522A", "#594174"),
        (Accent, "#EBC289", "#714720"),
        (Ink, "#F4E8D8", "#352E29"),
        (Muted, "#C6B8A6", "#65594D"),
        (SelectedFill, "#493521", "#ECDCC3"),
        (Trim, "#BF935D", "#906035"),
        (FieldFill, "#1C1715", "#FFFCF4"),
        (FieldLine, "#927B62", "#8C7967"),
        (ControlFill, "#362C26", "#E7DECE"),
        (TrackFill, "#5B4C3F", "#CFC2AD"),
        (ScrollFill, "#81684D", "#A69179"),
        (HoverTint, "#16FDD093", "#14714720"),
        (Caution, "#FFB39C", "#932E1C"),
        (EnabledInk, "#B3E7BE", "#235735"),
        (EnabledFill, "#22392C", "#D9EBD8"),
        (EnabledEdge, "#638369", "#648464"),
        (CheckerA, "#39312B", "#E0D7C9"),
        (CheckerB, "#463D35", "#D3C7B6"),
    ];

    // Preview the same palette as the workspace, before the user applies it.
    public static RadioButton PaletteChoice(bool paper, bool selected)
    {
        SolidColorBrush Swatch(string key)
        {
            var role = Roles.Single(r => r.Role == key);
            return Parse(paper ? role.Paper : role.Cabinet);
        }
        var name = paper ? L("Papier", "Paper") : L("Cabinet doré", "Gilded cabinet");
        var mode = paper ? L("Clair", "Light") : L("Sombre", "Dark");
        var title = Txt(name, 16);
        title.FontFamily = DisplayFace;
        title.Foreground = Swatch(Ink);
        var label = Txt(mode, 12);
        label.Foreground = Swatch(Accent);
        var chips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var token in new[] { Trim, ActionFill })
            chips.Children.Add(new Border { Background = Swatch(token), Width = 12, Height = 12, CornerRadius = new(6), Margin = new(2) });
        var radio = new RadioButton
        {
            GroupName = "Appearance",
            Name = paper ? "ThemePaper" : "ThemeCabinet",
            Style = (Style)Application.Current.FindResource("ThemeChoice"),
            Content = Col(title, Docked(chips.DockAt(Dock.Right), label)),
            Background = Swatch(PanelBg),
            IsChecked = selected
        };
        System.Windows.Automation.AutomationProperties.SetName(radio, name + " · " + mode);
        return radio;
    }

    public static bool PaperMode { get; private set; }
    static readonly Dictionary<string, SolidColorBrush> paints = new();

    public static SolidColorBrush Brush(string value) =>
        value.StartsWith("Atlas.", StringComparison.Ordinal) ? paints[value] : Parse(value);

    static SolidColorBrush Parse(string value) => new((Color)ColorConverter.ConvertFromString(value));

    public static void ApplyPalette(bool paper)
    {
        PaperMode = paper;
        var resources = Application.Current.Resources;
        foreach (var (name, cabinet, light) in Roles)
        {
            var paint = Parse(paper ? light : cabinet);
            paint.Freeze();
            paints[name] = paint;
            resources[name] = paint;
        }
        resources[SystemColors.WindowBrushKey] = Brush(PanelBg);
        resources[SystemColors.ControlBrushKey] = Brush(PanelBg);
        resources[SystemColors.WindowTextBrushKey] = Brush(Ink);
        resources[SystemColors.HighlightBrushKey] = Brush(ActionFill);
        resources[SystemColors.HighlightTextBrushKey] = Brushes.White;
    }

    public static readonly FontFamily DisplayFace = new("Georgia, Cambria, serif");
}

sealed partial class Studio
{
    // Settings rebuilds the workspace. These controls survive the rebuild.
    void ApplyWindowPalette()
    {
        ApplyPalette(settings.Paper);
        Background = Brush(Base);
        Foreground = docTitle.Foreground = Brush(Ink);
        status.Foreground = Brush(Accent);
        count.Foreground = coords.Foreground = Brush(Muted);
        docTitle.FontFamily = DisplayFace;
    }
}
