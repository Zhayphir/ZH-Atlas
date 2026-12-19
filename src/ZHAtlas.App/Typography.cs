using System.Windows.Threading;
using SkiaSharp;

namespace ZHAtlas.App;

sealed partial class Studio
{
    int labelAlign = 1;
    float labelTracking, labelArc, labelGlow, labelHeight = 1;

    static string[] LabelAlignment(bool path) => path
        ? L("Début|Centre|Fin", "Start|Center|End").Split('|')
        : L("Gauche|Centre|Droite", "Left|Center|Right").Split('|');

    // Presets change typography only. Keep the text, anchor, path, transform and secrecy.
    static ComboBox LabelStyles(Item original, Action<Item> apply, bool tool = false)
    {
        Item Style(string family, float px, string color, float tracking, float arc = 0,
            bool bold = false, bool italic = false, float glow = 0, bool shadow = false) =>
            original with
            {
                Font = family,
                Size = px,
                Color = color,
                Tracking = tracking,
                Arc = original.Points.Length > 1 ? 0 : arc,
                Glow = glow,
                Bold = bold,
                Italic = italic,
                Shadow = shadow,
                Outline = true,
                TextAlign = 1,
                LineHeight = 1
            };
        var options = new (string Caption, Item Value)[]
        {
            tool ? (L("Par défaut", "Default"), Style("Georgia", 45, "#372B24", 0, shadow: true)) :
                (L("Réglages initiaux", "Initial settings"), original),
            (L("Continent", "Continent"), Style("Palatino Linotype", 94, "#35271E", .26f, 38, true, glow: .7f)),
            (L("Royaume", "Kingdom"), Style("Georgia", 66, "#5B2935", .14f, 22, true, shadow: true)),
            (L("Région", "Region"), Style("Cambria", 46, "#514033", .11f, italic: true, glow: .45f)),
            (L("Capitale", "Capital"), Style("Georgia", 38, "#3C2028", .035f, bold: true, glow: .38f, shadow: true)),
            (L("Ville", "City"), Style("Segoe UI", 31, "#312522", .025f, bold: true)),
            (L("Village", "Village"), Style("Segoe UI", 24, "#3E342C", .01f)),
            (L("Océan", "Ocean"), Style("Palatino Linotype", 62, "#DBF0EF", .22f, -42, italic: true, glow: .45f)),
            (L("Montagnes", "Mountains"), Style("Cambria", 42, "#423837", .17f, 56, true, true)),
            (L("Rivière", "River"), Style("Georgia", 28, "#16495E", .055f, italic: true, glow: .45f))
        };
        int index = Array.FindIndex(options, s => s.Value == original);
        return Choice(options.Select(s => s.Caption), index, i => apply(options[i].Value));
    }

    Item NewLabel(Item item) => item with
    {
        TextAlign = labelAlign,
        Tracking = labelTracking,
        Arc = item.Points.Length > 1 ? 0 : labelArc,
        LineHeight = labelHeight,
        Glow = labelGlow
    };

    void TypographyPanel(StackPanel p)
    {
        var initial = NewLabel(Make([default]));
        p.Add(Head(L("Modèles d’étiquette", "Label presets")), LabelStyles(initial, preset =>
        {
            font = preset.Font; ink = preset.Color; textSize = preset.Size;
            bold = preset.Bold; italic = preset.Italic; outline = preset.Outline; shadow = preset.Shadow;
            labelAlign = preset.TextAlign; labelHeight = preset.LineHeight;
            labelTracking = preset.Tracking; labelArc = preset.Arc; labelGlow = preset.Glow;
            ToolPanel();
        }, tool: true), Head(L("Alignement", "Alignment")), Choice(LabelAlignment(false), labelAlign, i => labelAlign = i),
            ScaleField(L("Espacement %", "Tracking %"), Range(labelTracking * 100, -15, 200), x => labelTracking = (float)x / 100),
            ScaleField(L("Interligne %", "Line height %"), Range(labelHeight * 100, 50, 400), x => labelHeight = (float)x / 100),
            ScaleField(L("Arc en degrés", "Arc in degrees"), Range(labelArc, -330, 330), x => labelArc = (float)x),
            ScaleField(L("Lueur %", "Glow %"), Range(labelGlow * 100, 0, 100), x => labelGlow = (float)x / 100),
            Txt(L("Clique pour écrire. Pour suivre une courbe, sélectionne un tracé puis « Texte sur le tracé ».",
                "Click to write. To follow a curve, select a path and choose “Text on path”."), 12, Muted));
    }

    static Item ReverseLabel(Item item) => item with
    {
        Points = item.Points.Reverse().ToArray(),
        HandlesIn = item.HandlesOut?.Reverse().ToArray(),
        HandlesOut = item.HandlesIn?.Reverse().ToArray()
    };

    void AddPathLabelButton(StackPanel p, Item item)
    {
        if (item.Points.Length < 2) return;
        if (item.Kind is Kind.Line or Kind.Road or Kind.River or Kind.Border)
        {
            p.Add(Btn(L("Texte sur le tracé", "Text on path"), () =>
            {
                if (vm.Selection.FirstOrDefault(i => i.Id == item.Id) is not { } current) return;
                var label = new Item
                {
                    Kind = Kind.Text,
                    Points = [.. current.Points],
                    HandlesIn = current.HandlesIn?.ToArray(),
                    HandlesOut = current.HandlesOut?.ToArray(),
                    Smooth = current.Smooth,
                    Secret = vm.Layer.Secret || WorldAtlas.Restricted(Map, current),
                    Size = textSize,
                    Font = font,
                    Bold = bold,
                    Italic = italic,
                    Outline = outline,
                    Shadow = shadow,
                    Color = current.Kind == Kind.River ? "#16495E" : "#372B24"
                };
                EditTextDialog(label.Points[0].X > label.Points[^1].X ? ReverseLabel(label) : label, true);
            }, tip: L("Crée une copie indépendante et modifiable de la courbe.", "Create an independent, editable copy of the curve.")));
        }
        if (item.Kind == Kind.Text && !item.Locked)
        {
            p.Add(Btn(L("Détacher du tracé", "Detach from path"), () =>
            {
                if (!CanDraw()) return;
                if (vm.Selection.FirstOrDefault(i => i.Id == item.Id) is not { } current) return;
                var (min, max) = LabelTypesetter.Bounds(current);
                Pt center = new((min.X + max.X) / 2, (min.Y + max.Y) / 2);
                vm.Transform(i => i.Id == item.Id
                    ? i with { Points = [center], HandlesIn = null, HandlesOut = null, TextAlign = 1, Arc = 0 } : i);
            }));
        }
    }

    static BitmapSource LabelPreview(Item label)
    {
        using var bmp = new SKBitmap(1180, 236);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(new SKColor(190, 166, 126));
        var (min, max) = LabelTypesetter.Bounds(label);
        canvas.Translate(bmp.Width / 2f, bmp.Height / 2f);
        canvas.Scale(Math.Min(3, Math.Min((bmp.Width - 65) / Math.Max(1, max.X - min.X),
            (bmp.Height - 32) / Math.Max(1, max.Y - min.Y))));
        canvas.Translate(-(min.X + max.X) / 2, -(min.Y + max.Y) / 2);
        using var guide = new SKPaint { Color = new SKColor(86, 58, 112, 160), Style = SKPaintStyle.Stroke, IsAntialias = true };
        if (label.Points.Length > 1)
        {
            using var path = LabelTypesetter.Path(label);
            canvas.DrawPath(path, guide);
        }
        else
        {
            var p = label.Points[0];
            canvas.DrawLine(p.X, min.Y - 4, p.X, max.Y + 4, guide);
        }
        LabelTypesetter.Draw(canvas, label);
        using var png = bmp.Encode(SKEncodedImageFormat.Png, 100);
        return Decode(png.ToArray());
    }

    void EditTextDialog(Item item, bool create = false)
    {
        if (!CanDraw()) return;
        if (!create)
        {
            if (vm.Selection.FirstOrDefault(i => i.Id == item.Id) is not { } current) return;
            item = current;
        }
        if (item.Locked) { status.Text = L("Étiquette verrouillée", "Label locked"); return; }
        if (create) item = NewLabel(item);
        bool onPath = item.Points.Length > 1;
        var content = Field(item.Text, 4096);
        content.AcceptsReturn = true;
        content.Height = 70;
        content.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        content.TextWrapping = TextWrapping.Wrap;
        var preview = new Image { Height = 118, Stretch = Stretch.Uniform };
        var message = Txt("", 12, Accent);
        var families = Fonts.SystemFontFamilies.Select(f => f.Source).Order().ToArray();
        var family = Choice(families, Array.IndexOf(families, item.Font));
        var color = Field(item.Color, 7);
        var weight = Check(L("Gras", "Bold"), item.Bold);
        var slant = Check(L("Italique", "Italic"), item.Italic);
        var edge = Check(L("Contour", "Outline"), item.Outline);
        var shade = Check(L("Ombre", "Shadow"), item.Shadow);
        var backwards = Check(L("Inverser le sens", "Reverse path"), false);
        var curve = Check(L("Lissage", "Smooth"), item.Smooth);
        var align = Choice(LabelAlignment(onPath), item.TextAlign);
        var px = Range(item.Size, 1, Math.Max(300, item.Size));
        var tracking = Range(item.Tracking * 100, -15, 200);
        var height = Range(item.LineHeight * 100, 50, 400);
        var arc = Range(item.Arc, -330, 330);
        var glow = Range(item.Glow * 100, 0, 100);

        Item Read(string text)
        {
            var basis = onPath && backwards.IsChecked == true ? ReverseLabel(item) : item;
            return basis with
            {
                Text = text,
                Font = family.SelectedItem as string ?? item.Font,
                Color = Hex(color),
                Size = (float)px.Value,
                TextAlign = align.SelectedIndex,
                Tracking = (float)tracking.Value / 100,
                LineHeight = (float)height.Value / 100,
                Glow = (float)glow.Value / 100,
                Arc = onPath ? 0 : (float)arc.Value,
                Bold = weight.IsChecked == true,
                Italic = slant.IsChecked == true,
                Outline = edge.IsChecked == true,
                Shadow = shade.IsChecked == true,
                Smooth = curve.IsChecked == true
            };
        }

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
        void Schedule() { timer.Stop(); timer.Start(); }
        void Refresh()
        {
            timer.Stop();
            try
            {
                string value = string.IsNullOrWhiteSpace(content.Text) ? L("Val des brumes", "Mistvale") : content.Text;
                preview.Source = LabelPreview(Read(value));
                message.Text = family.SelectedIndex < 0
                    ? L("Police absente sous Windows. La police de secours est affichée.", "Missing Windows font. Showing a fallback.")
                    : onPath ? L("Courbe indépendante. Le texte trop long est réduit.", "Independent curve. Long labels shrink to fit.")
                    : L("Le trait vertical indique l’ancrage. Entrée ajoute une ligne.", "The vertical line marks the anchor. Enter adds a line.");
            }
            catch (Exception e) { message.Text = e.Message; preview.Source = null; }
        }
        timer.Tick += (_, _) => Refresh();
        var style = LabelStyles(item, preset =>
        {
            family.SelectedIndex = Array.IndexOf(families, preset.Font);
            color.Text = preset.Color; align.SelectedIndex = preset.TextAlign;
            weight.IsChecked = preset.Bold; slant.IsChecked = preset.Italic;
            edge.IsChecked = preset.Outline; shade.IsChecked = preset.Shadow;
            px.Value = preset.Size; tracking.Value = preset.Tracking * 100;
            height.Value = preset.LineHeight * 100; arc.Value = preset.Arc; glow.Value = preset.Glow * 100;
            Schedule();
        });
        content.Loaded += (_, _) => { content.Focus(); content.SelectAll(); Refresh(); };
        content.TextChanged += (_, _) => Schedule();
        color.TextChanged += (_, _) => Schedule();
        family.SelectionChanged += (_, _) => Schedule();
        align.SelectionChanged += (_, _) => Schedule();
        foreach (var value in new[] { weight, slant, edge, shade, backwards, curve }) value.Click += (_, _) => Schedule();
        foreach (var slider in new[] { px, tracking, height, arc, glow }) slider.ValueChanged += (_, _) => Schedule();

        var left = Col(Head(L("Modèle", "Preset")), style, Head(L("Police Windows", "Windows font")), family,
            Row(weight, slant), Head(L("Couleur", "Color")), SharedColorField(color, "Text"), Row(edge, shade), ScaleField(L("Lueur %", "Glow %"), glow));
        left.Width = 278;
        left.Margin = new(0, 0, 16, 0);
        var right = Col(Head(L("Alignement", "Alignment")), align,
            ScaleField(L("Corps en px", "Size in px"), px),
            ScaleField(L("Espacement %", "Tracking %"), tracking),
            ScaleField(L("Interligne %", "Line height %"), height),
            onPath ? Row(backwards, curve) : ScaleField(L("Arc en degrés", "Arc in degrees"), arc));
        right.Width = 278;
        var form = Col(content, Box(preview, PanelBg, 4, 4), message, Row(left, right));
        try
        {
            Dialog(this, onPath ? L("Texte sur le tracé", "Text on path") : L("Étiquette", "Label"), form, () =>
            {
                var updated = Read(Nonempty(content));
                if (!create) vm.Transform(i => i.Id == item.Id ? updated : i);
                else if (!onPath) Place(updated);
                else vm.Edit(() => { vm.Layer.Items.Add(updated); vm.Select([updated]); });
            }, width: Math.Min(672, SystemParameters.WorkArea.Width - 20));
        }
        finally { timer.Stop(); }
    }
}
