using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // The editor owns only the current tool value. A project mutation still takes place when drawing.
    StackPanel ToolScale(string label, Slider slider, Action<double> change)
    {
        string Display() => slider.Value.ToString("0.##");
        var value = Field(Display(), 12);
        value.Name = "ToolValue";
        value.Padding = new(3, 1, 3, 1); value.Width = 54;
        value.TextAlignment = TextAlignment.Center;
        value.FontSize = 12; value.Foreground = Brush("#DAC5FF");
        NameControl(value, $"{label}   ·   {slider.Minimum:0.##} – {slider.Maximum:0.##}");
        AutomationProperties.SetName(slider, label);
        slider.Margin = new(4, 2, 4, 7);
        slider.ValueChanged += (_, _) => { value.Text = Display(); change(slider.Value); };
        void Commit()
        {
            if (value.Text == Display()) return;
            if (double.TryParse(value.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                && double.IsFinite(v) && v >= slider.Minimum && v <= slider.Maximum)
                slider.Value = v;
            else
                status.Text = $"{label}   ·   {slider.Minimum:0.##} – {slider.Maximum:0.##}";
            value.Text = Display();
        }
        value.LostKeyboardFocus += (_, _) => { if (value.IsLoaded && !player) Commit(); };
        value.GotKeyboardFocus += (_, _) => value.SelectAll();
        value.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (value.IsKeyboardFocusWithin) return;
            e.Handled = true; value.Focus();
        };
        value.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Escape or Key.Enter)) return;
            e.Handled = true;
            if (e.Key == Key.Escape) value.Text = Display();
            else Commit();
            if (appearance == null && Window.GetWindow(value) == this) { viewport.Focus(); Overlay(); }
            else slider.Focus();
        };
        return Col(Docked(value.DockAt(Dock.Right), Txt(label, 12)), slider);
    }

    void TerrainInspector(StackPanel p)
    {
        bool land = currentTool == Tool.Land;
        var surface = new UniformGrid { Columns = 2 };
        foreach (var tool in new[] { Tool.Land, Tool.Water })
        {
            string title = tool == Tool.Land ? L("Terre", "Land") : L("Mer", "Sea");
            var b = Btn(InlineBar(ToolMark(tool, 15), Txt(title, 13, Ink, true)), () => SetTool(tool),
                currentTool == tool, HintFor(tool));
            b.Padding = new(4, 5, 4, 5);
            surface.Add(b);
        }
        int mode = polygon ? 1 : bucket ? 2 : 0;
        var choices = new UniformGrid { Columns = 3 };
        string[] captions = L("Pinceau|Contour|Seau", "Brush|Outline|Bucket").Split('|');
        string[] hints = [land ? L("Glisse sur l’eau pour dessiner une île ou prolonger la côte.", "Drag on water to create land.")
            : L("Glisse sur la terre pour creuser un lac ou une baie.", "Drag on land to carve a lake or bay."),
            L("Place au moins trois points, puis appuie sur Entrée pour fermer.", "Place at least three points. Press Enter to close."),
            land ? L("Clique dans une zone d’eau pour la remplir de terre.", "Click a water area to fill it with land.")
                : L("Clique sur une terre pour la recouvrir d’eau.", "Click a land area to cover it with water.")];
        for (int i = 0; i < captions.Length; i++)
        {
            var index = i;
            var b = Btn(captions[i], () =>
            {
                if (mode == index) return;
                if (draft.Count > 0)
                {
                    status.Text = L("Termine le tracé ou annule avec Échap.", "Finish the path or press Escape to cancel.");
                    viewport.Focus(); return;
                }
                polygon = index == 1; bucket = index == 2;
                ToolPanel(); Overlay(); viewport.Focus();
            }, mode == i, hints[i]);
            b.FontSize = 12; b.Name = "TerrainMode" + index; b.Padding = new(1, 6, 1, 6);
            AutomationProperties.SetItemStatus(b, mode == i ? L("Actif", "Active") : "");
            choices.Add(b);
        }
        p.Add(surface, Head(L("Mode de dessin", "Drawing mode")), choices, Txt(hints[mode], 12, Muted));
        if (polygon)
        {
            var back = Btn(L("Retirer un point", "Remove point"), BackPoint);
            back.Padding = new(1, 6, 1, 6);
            p.Add(new UniformGrid { Columns = 2 }.Add(back, Btn(L("Fermer", "Close path"), Finish, true)));
        }
        if (!polygon && !bucket)
            p.Add(Head(L("Pinceau", "Brush")),
                ToolScale(L("Taille · px", "Size · px"), sizeControl = Range(size, 1, Math.Max(size, 1000)), v => size = (float)v));
        if (!bucket) p.Add(ToolScale(L("Irrégularité · %", "Roughness · %"), Range(rough * 100, 0, 100), v => rough = (float)v / 100));
        if (!polygon && !bucket) p.Add(Check(L("Pression du stylet", "Pen pressure"), usePressure, v => usePressure = v),
            Btn(L("Mes pinceaux…", "My brushes…"), SavedBrushes));
        p.Add(Head(L("Carte", "Map")), Btn(L("Textures et littoral", "Textures and coast"), MapOptions),
            Btn(land ? L("Remplir de terre", "Fill with land") : L("Recouvrir d’eau", "Fill with water"), () =>
            {
                if (CanDraw()) Place(Make([new(0, 0), new(Map.Width, 0), new(Map.Width, Map.Height), new(0, Map.Height)]) with { Size = 0, Roughness = 0 });
            }, tip: L("Appliquer à toute la carte", "Apply to the entire map")), Head(L("Étape suivante", "Next step")));
        foreach (var tool in new[] { Tool.Biome, Tool.Paint, Tool.Stamp })
        {
            var next = Btn(Docked(ToolMark(tool, 15).DockAt(Dock.Left), Txt(KeyFor(tool), 12, Accent).DockAt(Dock.Right),
                Txt(tool switch { Tool.Biome => L("Peindre un biome", "Paint a biome"), Tool.Paint => L("Appliquer une texture", "Paint textures"),
                    _ => L("Placer des objets", "Place stamps") })), () => SetTool(tool), tip: HintFor(tool));
            next.Padding = new(10, 4, 8, 4); next.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            p.Add(next);
        }
    }
}
