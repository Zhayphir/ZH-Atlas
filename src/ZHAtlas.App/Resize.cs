namespace ZHAtlas.App;

sealed partial class Studio
{
    void ResizeDialog()
    {
        if (player) return;
        var source = Map;
        var method = Choice([L("Échelle uniforme", "Uniform scaling"),
            L("Étendre ou recadrer la toile", "Extend or crop canvas")], 0);
        var width = Field(source.Width.ToString(), 5);
        var height = Field(source.Height.ToString(), 5);
        width.Width = height.Width = 160;
        var anchor = Choice(L("Haut gauche|Haut|Haut droite|Gauche|Centre|Droite|Bas gauche|Bas|Bas droite",
            "Top left|Top|Top right|Left|Center|Right|Bottom left|Bottom|Bottom right").Split('|'), 4);
        var anchorPanel = Col(Head(L("Point fixe", "Anchor")), anchor);
        var info = Txt("", 13, Muted);
        var report = Txt("", 14, Accent, true);
        var diagram = new Canvas { Width = 354, Height = 114, ClipToBounds = true };
        bool updating = false;
        bool uniform() => method.SelectedIndex == 0;
        CanvasAnchor selectedAnchor() => uniform() ? CanvasAnchor.Center : (CanvasAnchor)anchor.SelectedIndex;
        ResizeKind kind() => uniform() ? ResizeKind.Uniform : ResizeKind.Canvas;
        void Preview(bool editWidth)
        {
            if (updating) return;
            updating = true;
            try
            {
                diagram.Children.Clear();
                anchorPanel.Visibility = uniform() ? Visibility.Collapsed : Visibility.Visible;
                info.Text = uniform()
                    ? L("Une dimension ajuste l’autre. Les objets et les distances suivent la même échelle.",
                        "Changing one dimension sets the other. Drawings and distances scale together.")
                    : L("Les objets gardent leur taille. Le contenu hors cadre reste dans le projet.",
                        "Objects keep their size. Content outside the frame stays in the project.");
                if (uniform() && int.TryParse(editWidth ? width.Text : height.Text, out int value))
                {
                    double ratio = editWidth ? (double)source.Height / source.Width : (double)source.Width / source.Height;
                    (editWidth ? height : width).Text = Math.Round(value * ratio, MidpointRounding.AwayFromZero).ToString();
                }
                if (!int.TryParse(width.Text, out int w) || !int.TryParse(height.Text, out int h) ||
                    w is < 64 or > 16384 || h is < 64 or > 16384)
                {
                    report.Text = L("Chaque dimension doit être comprise entre 64 et 16 384 px.",
                        "Both dimensions must be between 64 and 16,384 px.");
                    return;
                }
                var plan = MapSize.Plan(source, w, h, kind(), selectedAnchor());
                double spanX = Math.Max(w, source.Width), spanY = Math.Max(h, source.Height);
                double scale = Math.Min(338 / spanX, 102 / spanY);
                double left = (diagram.Width - spanX * scale) / 2, top = (diagram.Height - spanY * scale) / 2;
                void Frame(double x, double y, int frameWidth, int frameHeight, bool next)
                {
                    var outline = new Border
                    {
                        BorderBrush = Brush(next ? Accent : Muted),
                        BorderThickness = new(next ? 2 : 1),
                        Background = next ? Brush("#447650A5") : null,
                        Width = Math.Max(2, frameWidth * scale),
                        Height = Math.Max(2, frameHeight * scale)
                    };
                    Canvas.SetLeft(outline, left + x * scale);
                    Canvas.SetTop(outline, top + y * scale);
                    diagram.Children.Add(outline);
                }
                double dx = uniform() ? (w - source.Width) / 2d : plan.X;
                double dy = uniform() ? (h - source.Height) / 2d : plan.Y;
                Frame(Math.Max(dx, 0), Math.Max(dy, 0), source.Width, source.Height, false);
                Frame(Math.Max(-dx, 0), Math.Max(-dy, 0), w, h, true);
                report.Text = $"{source.Width} × {source.Height}  →  {w} × {h} px     " +
                    (uniform() ? $"{plan.Scale:P1}" : $"ΔX {dx:0.#}    ΔY {dy:0.#}");
            }
            finally { updating = false; }
        }
        width.TextChanged += (_, _) => Preview(true);
        height.TextChanged += (_, _) => Preview(false);
        method.SelectionChanged += (_, _) => Preview(true);
        anchor.SelectionChanged += (_, _) => Preview(true);
        Preview(true);
        var form = Col(Head(L("Mode", "Mode")), method, info,
            Row(Col(Head(L("Largeur (px)", "Width (px)")), width), Col(Head(L("Hauteur (px)", "Height (px)")), height)),
            anchorPanel, Head(L("Gris · toile actuelle     Violet · nouvelle toile", "Grey · current canvas     Purple · new canvas")),
            Box(diagram, PanelBg, 4, 6), report,
            Txt(L("Tous les calques, même masqués ou verrouillés, et les données d’univers suivront la transformation.",
                "All layers, including hidden and locked layers, and world data will follow the transformation."), 12, Muted));
        Dialog(this, L("Dimensions de la carte", "Map dimensions"), form, () =>
        {
            int w = Number(width), h = Number(height);
            if (source.Width == w && source.Height == h) return;
            Map next;
            try
            {
                next = MapSize.Resize(source, w, h, kind(), selectedAnchor());
                AtlasFile.Validate(next);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException(L(
                    "Ces dimensions dépassent les limites du projet. La carte est intacte. ",
                    "These dimensions exceed the project limits. Your map is unchanged. ") + ex.Message, ex);
            }
            CancelGesture();
            ClearFrame();
            vm.Edit(() => vm.Document = next);
            Fit();
            ToolPanel();
        }, L("Redimensionner", "Resize"), 470);
    }
}
