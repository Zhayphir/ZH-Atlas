using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace ZHAtlas.App;

sealed partial class Studio
{
    Grid? layerHost;
    StackPanel layerFooter = new(), layerOptions = new();
    ScrollViewer layerDetails = new();
    LayerStack layerStack = null!;
    bool changingLayerPanel, showLayerOptions;
    Guid previousLayer;
    readonly DispatcherTimer layerPreviewTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(60)
    };
    Layer? mixPreview;

    Grid LayerHost()
    {
        StopLayerThumbnails();
        showLayerOptions = false;
        previousLayer = Guid.Empty;
        var host = layerHost = new Grid { ClipToBounds = true, UseLayoutRounding = true };
        host.RowDefinitions.Add(new() { Height = GridLength.Auto });
        host.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        host.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layerStack = new LayerStack(this);
        layerOptions = Col();
        layerDetails = Scroll(layerOptions);
        layerFooter = Col();
        Grid.SetRow(layerStack, 1);
        Grid.SetRow(layerDetails, 1);
        Grid.SetRow(layerFooter, 2);
        host.Add(layers, layerStack, layerDetails, layerFooter);
        layerPreviewTimer.Tick -= PreviewLayerMix;
        layerPreviewTimer.Tick += PreviewLayerMix;
        host.Loaded += (_, _) =>
        {
            if (!ReferenceEquals(host, layerHost)) return;
            vm.Changed -= QueueLayerThumbnails;
            vm.Changed += QueueLayerThumbnails;
            QueueLayerThumbnails();
        };
        host.Unloaded += (_, _) =>
        {
            if (!ReferenceEquals(host, layerHost)) return;
            vm.Changed -= QueueLayerThumbnails;
            StopLayerThumbnails();
            CancelLayerMix(false);
        };
        return host;
    }

    // Keep both the action strip and blending controls pinned. Only the stack or
    // the extended settings scroll, including with a compact window at high DPI.
    void RefreshLayerPanel()
    {
        if (layerHost == null || changingLayerPanel) return;
        changingLayerPanel = true;
        try
        {
            CancelLayerMix(false);
            layers.Children.Clear();
            layerFooter.Children.Clear();
            layerOptions.Children.Clear();
            if (player)
            {
                showLayerOptions = false;
                layerStack.ClearRows();
                StopLayerThumbnails();
                layerStack.Visibility = layerDetails.Visibility = Visibility.Collapsed;
                layers.Add(Head(L("Vue joueur", "Player preview")),
                    Txt(L("Les calques et miniatures du maître du jeu sont masqués. Partage uniquement une image exportée en vue joueur.",
                        "GM layers and thumbnails are hidden. Share only a player image export."), 12, Muted));
                return;
            }

            var current = vm.Layer;
            int index = vm.Current;
            bool changed = current.Id != previousLayer;
            previousLayer = current.Id;
            if (changed) showLayerOptions = false;
            if (folderView != null && current.Folder != folderView) folderView = null;
            var heading = LayerLabel(L("Calques", "Layers"), 16, Accent, false);
            heading.FontFamily = DisplayFace;
            var countBadge = LayerLabel(Map.Layers.Count.ToString(), 11, Accent, true);
            countBadge.Margin = new(7, 0, 2, 0);
            var actions = Row(
                LayerButton("E710", L("Nouveau calque au-dessus", "New layer above"), AddLayer, "LayerNew"),
                LayerButton("E8C8", L("Dupliquer le calque", "Duplicate layer"), DuplicateLayer, "LayerDuplicate"),
                LayerButton("E74D", L("Supprimer le calque", "Delete layer"), DeleteLayer, "LayerDelete",
                    Map.Layers.Count > 1 && !current.Locked));
            layers.Add(Docked(actions.DockAt(Dock.Right), Row(heading, countBadge)));
            var blend = LayerBlendPicker(current);
            var mode = LayerLabel(L("Fusion", "Blend"), 12, Muted);
            mode.Width = 57;
            layers.Add(Docked(mode.DockAt(Dock.Left), blend), LayerOpacity(current));
            if (FolderNames().Length > 0) LayerFolders(current);

            var raise = LayerButton("E74A", L("Monter vers le premier plan", "Move toward the front"),
                () => ReorderLayer(index, index + 1), "LayerRaise", index + 1 < Map.Layers.Count);
            var lower = LayerButton("E74B", L("Descendre vers l’arrière-plan", "Move toward the back"),
                () => ReorderLayer(index, index - 1), "LayerLower", index > 0);
            var order = LayerLabel(L("Premier plan en haut", "Front layers on top"), 11, Muted);
            order.ToolTip = L("Glisse un calque pour changer son ordre de dessin.", "Drag a layer to change its stacking order.");
            layers.Add(Docked(Row(raise, lower).DockAt(Dock.Right), order));
            var objects = LayerAction(L("Objets", "Objects"), ObjectList, "LayerObjects");
            objects.IsEnabled = current.Items.Count > 0;
            if (current.Ground.Count > 0)
            {
                objects.ToolTip = L("Le sol se modifie avec Peinture et Gomme. Il ne figure pas dans les objets.",
                    "Edit ground with Paint and Eraser. It has no selectable objects.");
                ToolTipService.SetShowOnDisabled(objects, true);
            }
            var details = LayerAction(showLayerOptions ? L("‹  Pile", "‹  Stack") : L("Options", "Options"),
                () =>
                {
                    showLayerOptions = !showLayerOptions;
                    RefreshLayerPanel();
                    if (showLayerOptions) layerDetails.ScrollToTop();
                }, "LayerOptions");
            var folder = LayerButton("E8B7", L("Classer dans un dossier", "Move to folder"),
                () => AssignFolder(current), "LayerFolder");
            var rename = LayerButton("E8AC", L("Renommer", "Rename"), () => RenameLayer(current), "LayerRename");
            layerFooter.Add(new Border { Height = 1, Background = Brush(Edge), Margin = new(0, 4, 0, 4) },
                Docked(Row(rename, folder).DockAt(Dock.Left), new UniformGrid { Columns = 2 }.Add(objects, details)));
            layerStack.Visibility = showLayerOptions ? Visibility.Collapsed : Visibility.Visible;
            layerDetails.Visibility = showLayerOptions ? Visibility.Visible : Visibility.Collapsed;
            if (showLayerOptions) ExtendedLayerSettings(current, index);
            else layerStack.UpdateRows(changed);
            QueueLayerThumbnails();
        }
        finally { changingLayerPanel = false; }
    }

    static TextBlock LayerLabel(string text, double size = 12, string color = Ink, bool bold = false)
    {
        var label = Txt(text, size, color, bold);
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        return label;
    }

    static Button LayerAction(string label, Action click, string id)
    {
        var b = Btn(label, click);
        b.Name = id;
        b.Padding = new Thickness(5, 6, 5, 6);
        b.FontSize = 12;
        return b;
    }

    static Button LayerButton(string code, string label, Action click, string id, bool enabled = true)
    {
        var button = Btn(IconText(code, 15), click, false, label);
        button.Name = id;
        button.Background = Brushes.Transparent;
        button.BorderBrush = Brushes.Transparent;
        button.Margin = new Thickness(0);
        button.Padding = new Thickness(3);
        button.IsEnabled = enabled;
        button.Width = 29;
        button.Height = 29;
        AutomationProperties.SetName(button, label);
        return button;
    }

    static string BlendLabel(Blend value) => L(
        "Normal|Produit|Superposition|Incrustation|Obscurcir|Éclaircir|Lumière tamisée|Lumière crue|Densité couleur –|Densité couleur +|Différence|Exclusion|Teinte|Saturation|Couleur|Luminosité",
        "Normal|Multiply|Screen|Overlay|Darken|Lighten|Soft light|Hard light|Color dodge|Color burn|Difference|Exclusion|Hue|Saturation|Color|Luminosity").Split('|')[(int)value];

    static string BlendHint(Blend value) => value switch
    {
        Blend.Multiply => L("Assombrit les couleurs. Le blanc reste neutre.", "Darkens colors. White is neutral."),
        Blend.Screen => L("Éclaircit les couleurs. Le noir reste neutre.", "Lightens colors. Black is neutral."),
        Blend.Overlay => L("Renforce le contraste selon la luminosité du fond.", "Boosts contrast based on the backdrop."),
        Blend.Darken => L("Garde la composante la plus sombre de chaque couleur.", "Keeps the darker value in each channel."),
        Blend.Lighten => L("Garde la composante la plus claire de chaque couleur.", "Keeps the lighter value in each channel."),
        Blend.SoftLight => L("Éclaire ou assombrit en douceur.", "Applies gentle lighting or shading."),
        Blend.HardLight => L("Applique une lumière ou une ombre intense.", "Applies strong lighting or shading."),
        Blend.ColorDodge => L("Éclaircit fortement le fond et diminue le contraste.", "Brightens the backdrop and reduces contrast."),
        Blend.ColorBurn => L("Assombrit le fond et accentue le contraste.", "Darkens the backdrop and increases contrast."),
        Blend.Difference => L("Montre les écarts entre les couleurs. Le blanc inverse le fond.", "Shows color differences. White inverts the backdrop."),
        Blend.Exclusion => L("Crée une différence moins contrastée. Le noir reste neutre.", "Creates a lower-contrast difference. Black is neutral."),
        Blend.Hue => L("Applique la teinte du calque en gardant la saturation et la luminosité du fond.", "Applies the layer hue while keeping backdrop saturation and luminosity."),
        Blend.Saturation => L("Applique la saturation du calque en gardant la teinte et la luminosité du fond.", "Applies the layer saturation while keeping backdrop hue and luminosity."),
        Blend.Color => L("Applique la teinte et la saturation du calque en gardant la luminosité du fond.", "Applies the layer hue and saturation while keeping backdrop luminosity."),
        Blend.Luminosity => L("Applique la luminosité du calque en gardant la teinte et la saturation du fond.", "Applies the layer luminosity while keeping backdrop hue and saturation."),
        _ => L("Affiche les couleurs du calque selon son opacité.", "Shows layer colors at the selected opacity.")
    };

    ComboBox LayerBlendPicker(Layer layer)
    {
        var picker = new ComboBox { Name = "LayerBlend", FontSize = 12, ToolTip = BlendHint(layer.Blend) };
        AutomationProperties.SetName(picker, L("Mode de fusion", "Blend mode"));
        foreach (var blend in Enum.GetValues<Blend>())
        {
            var option = new ComboBoxItem { Content = BlendLabel(blend), ToolTip = BlendHint(blend) };
            // ComboBoxItem consumes MouseEnter while moving its highlight.
            // Receive handled events as well, without changing the selection.
            option.AddHandler(Mouse.MouseEnterEvent, new MouseEventHandler((_, _) =>
            {
                if (!ReferenceEquals(layer, vm.Layer) || !picker.IsLoaded) return;
                if (blend != layer.Blend) QueueLayerMix(layer with { Blend = blend });
                else CancelLayerMix(true);
            }), handledEventsToo: true);
            picker.Items.Add(option);
        }
        picker.SelectedIndex = (int)layer.Blend;
        picker.SelectionChanged += (_, _) =>
        {
            if (changingLayerPanel || picker.SelectedIndex < 0 || player || !ReferenceEquals(layer, vm.Layer)) return;
            var value = (Blend)picker.SelectedIndex;
            if (value == layer.Blend) return;
            CancelLayerMix(false);
            Safe(() => vm.Edit(() => layer.Blend = value));
        };
        picker.DropDownClosed += (_, _) => CancelLayerMix(true);
        return picker;
    }

    FrameworkElement LayerOpacity(Layer layer)
    {
        var opacity = Range(Math.Round(layer.Opacity * 100), 0, 100);
        opacity.Margin = new Thickness(3, 4, 6, 4);
        opacity.Name = "LayerOpacity";
        AutomationProperties.SetName(opacity, L("Opacité du calque", "Layer opacity"));
        var number = Field(opacity.Value.ToString("0"), 3);
        number.Name = "LayerOpacityValue";
        number.Width = 37;
        number.FontSize = 12;
        number.Padding = new Thickness(3, 2, 3, 2);
        number.HorizontalContentAlignment = HorizontalAlignment.Right;
        AutomationProperties.SetName(number, L("Opacité en pourcentage", "Opacity percentage"));
        void Apply(int value)
        {
            if (changingLayerPanel || player || home || !ReferenceEquals(layer, vm.Layer)) return;
            value = Math.Clamp(value, 0, 100);
            if (Math.Abs(value / 100f - layer.Opacity) < .001) { CancelLayerMix(true); return; }
            CancelLayerMix(false);
            Safe(() => vm.Edit(() => layer.Opacity = value / 100f));
        }
        void CommitText()
        {
            if (int.TryParse(number.Text, out int value)) Apply(value);
            number.Text = (layer.Opacity * 100).ToString("0");
        }
        number.LostKeyboardFocus += (_, _) => CommitText();
        number.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;
            if (e.Key == Key.Enter) CommitText();
            else number.Text = (layer.Opacity * 100).ToString("0");
            viewport.Focus();
        };
        opacity.ValueChanged += (_, _) =>
        {
            number.Text = opacity.Value.ToString("0");
            QueueLayerMix(layer with { Opacity = (float)opacity.Value / 100 });
        };
        opacity.AddHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler((_, _) =>
            Dispatcher.BeginInvoke(() => Apply((int)opacity.Value))), true);
        opacity.KeyUp += (_, _) => Apply((int)opacity.Value);
        opacity.LostMouseCapture += (_, _) =>
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed) Apply((int)opacity.Value);
        };
        var label = LayerLabel(L("Opacité", "Opacity"), 12, Muted);
        label.Width = 57;
        return Docked(label.DockAt(Dock.Left), LayerLabel("%", 12, Muted).DockAt(Dock.Right),
            number.DockAt(Dock.Right), opacity);
    }

    void QueueLayerMix(Layer value)
    {
        if (changingLayerPanel || player || home || value.Id != vm.Layer.Id) return;
        mixPreview = value;
        if (!layerPreviewTimer.IsEnabled) layerPreviewTimer.Start();
    }

    void PreviewLayerMix(object? sender, EventArgs e)
    {
        layerPreviewTimer.Stop();
        if (mixPreview == null || player || home || stopping || vm.Layer.Id != mixPreview.Id) return;
        tonePreview = mixPreview;
        Render();
    }

    void CancelLayerMix(bool restore)
    {
        layerPreviewTimer.Stop();
        if (mixPreview == null) return;
        mixPreview = null;
        if (tonePreview == null) return;
        tonePreview = null;
        if (restore && !changingLayerPanel && !home && !stopping && !player) Render();
    }
}
