using System.Windows.Controls.Primitives;

namespace ZHAtlas.App;

sealed partial class Studio
{
    static bool ValidColor(string text) => text.Length == 7 && text[0] == '#' && text.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;

    // Both the in-place map inspector and the compact chooser use the same
    // spectrum, keyboard controls, presets, hex validation and reset behavior.
    static StackPanel ColorEditor(TextBox color, string prefix, string caption, Action<string?> changed, Border? dot = null)
    {
        string initial = color.Text;
        color.Name = prefix + "Color";
        NameControl(color, caption + " · #RRGGBB");
        void Pick(string next) => color.Text = next;
        var spectrum = new ColorSpectrum(color.Text, Pick) { Name = prefix + "Spectrum", Margin = new(4, 5, 4, 0) };
        var chip = Box(new Border { Width = 35, Height = 25 }, color.Text, 0, 4);
        chip.Margin = new(4);
        if (dot != null) dot.Background = chip.Background;
        color.TextChanged += (_, _) =>
        {
            bool valid = ValidColor(color.Text);
            if (valid)
            {
                chip.Background = Brush(color.Text);
                if (dot != null) dot.Background = chip.Background;
                spectrum.SetColor(color.Text);
            }
            color.BorderBrush = Brush(valid ? Edge : "#FF986D");
            changed(valid ? color.Text : null);
        };
        var presets = new UniformGrid { Rows = 1 };
        foreach (string c in new[] { "#953B49", "#C8783B", "#DFA93A", "#477148", "#298D91", "#4169A1", "#7650A5", "#372B24", "#FFF3CA" })
            presets.Add(PersonalSwatches.Swatch(c, Pick));
        var reset = Btn(L("Origine", "Original"), () => Pick(initial),
            tip: L("Reprendre la couleur avant retouche", "Restore original color") + "  " + initial);
        reset.Name = prefix + "ResetColor";
        return Col(new Border { Height = 1, Background = Brush(Edge), Margin = new(4, 6, 4, 6) },
            Txt(caption, 14, Ink, true),
            Docked(chip.DockAt(Dock.Left), reset.DockAt(Dock.Right), color), spectrum, presets);
    }

    DockPanel SharedColorField(TextBox field, string prefix)
    {
        string last = field.Text;
        field.Name = prefix + "Color";
        NameControl(field, L("Couleur", "Color") + " · #RRGGBB");
        var chip = new Border { Width = 19, Height = 19, CornerRadius = new(4), Margin = new(0, 0, 6, 0),
            Background = Brush(last), BorderBrush = Brush("#90FFFFFF"), BorderThickness = new(1) };
        var pick = Btn(InlineBar(chip, Txt(L("Palette…", "Palette…"), 13, Ink, true)), () =>
        {
            var color = Field(last, 7);
            var palette = new PersonalSwatches(PaletteFile, c => color.Text = c);
            palette.SetActive(last, true);
            var warning = Txt(L("Couleur attendue au format #RRGGBB.", "Enter a color in #RRGGBB format."), 12, "#FFBC94");
            warning.Visibility = Visibility.Collapsed;
            Button? ok = null;
            var editor = ColorEditor(color, "Picker", L("Couleur", "Color"), value =>
            {
                if (ok != null) ok.IsEnabled = value != null;
                warning.Visibility = Shown(value == null);
                palette.SetActive(value, true);
            });
            Dialog(Window.GetWindow(field) ?? this, L("Spectre et palette", "Spectrum and palette"), Col(editor, warning, palette),
                () => field.Text = Hex(color), width: 400, configureApply: b => ok = b);
        }, tip: L("Choisir une couleur dans le spectre ou la palette commune", "Choose from the spectrum or shared palette"));
        pick.Name = prefix + "Palette";
        pick.Padding = new(8, 3, 8, 3);
        field.TextChanged += (_, _) =>
        {
            bool valid = ValidColor(field.Text);
            field.BorderBrush = Brush(valid ? Edge : "#FF986D");
            if (valid) chip.Background = Brush(last = field.Text);
        };
        return Docked(pick.DockAt(Dock.Right), field);
    }
}
