namespace ZHAtlas.App;

sealed partial class Studio
{
    string stamp = "zh-peak", texture = "grass", font = "Georgia", ink = "#372B24";
    string stampQuery = "";
    Slider? sizeControl, angleControl;
    const float DefaultNaturalEdge = .78f;
    float naturalEdge = DefaultNaturalEdge;
    StackPanel? edgePanel;
    float landSize = 170, brushSize = 120, stampSize = 96, lineSize = 7, textSize = 45, rough = .5f, soft = .32f, angle, opacity = 1;
    float size
    {
        get => currentTool switch { Tool.Land or Tool.Water => landSize, Tool.Stamp => stampSize, Tool.Biome => biomeSize, Tool.Text => textSize, Tool.Erase or Tool.Paint or Tool.Light or Tool.MaskHide or Tool.MaskReveal => brushSize, _ => lineSize };
        set { switch (currentTool) { case Tool.Land: case Tool.Water: landSize = value; break; case Tool.Stamp: stampSize = value; adaptiveStamps = false; if (adaptControl != null) adaptControl.IsChecked = false; break; case Tool.Biome: biomeSize = value; break; case Tool.Text: textSize = value; break; case Tool.Paint: case Tool.Erase: case Tool.Light: case Tool.MaskHide: case Tool.MaskReveal: brushSize = value; break; default: lineSize = value; if (CurrentStyle == PathStyle.Railway) railSize = value; break; } }
    }
    bool mass, landOnly, avoid = true, shadow = true, outline = true, bold, italic, flipX, flipY, polygon, smooth = true, dashed, bucket, lasso;
    float spread = 90, variation = .22f, spacing = .55f;
    int density = 3;
    Clip clip = ZHAtlas.Core.Clip.Land;
    bool vector => currentTool is Tool.Line or Tool.Border or Tool.Road or Tool.River or Tool.Region or Tool.Measure || polygon && currentTool is (Tool.Land or Tool.Water);
    bool brush => currentTool is Tool.Biome or Tool.Paint or Tool.Erase or Tool.Land or Tool.Water or Tool.MaskHide or Tool.MaskReveal;
    readonly Dictionary<string, BitmapSource> previews = [];
    readonly HashSet<string> variants = [];
    static string TextureTitle(string s) => !MapRenderer.Textures.Contains(s) ? s : En ? char.ToUpper(s[0]) + s[1..] : "Herbe|Forêt|Jungle|Désert|Sable|Roche|Neige|Glace|Marais|Terre|Volcan|Lave|Océan|Rivière|Parchemin|Bois|Pavés|Donjon".Split('|')[Array.IndexOf(MapRenderer.Textures, s)];
    void SetTool(Tool tool)
    {
        CancelGesture(); inspectorView?.ScrollToTop(); currentTool = tool; vm.Selected.Clear(); bucket = false;
        ink = tool switch { Tool.River => "#52AAC7", Tool.Road => "#D2965F", Tool.Border => "#962F37", Tool.Region => "#A53B44", Tool.Light => "#FFD079", _ => "#372B24" };
        dashed = tool == Tool.Border; opacity = tool == Tool.Region ? .35f : 1;
        InitStyle();
        angle = 0; flipX = flipY = false;
        ToolPanel(); Overlay(); viewport.Focus();
    }
    void ToolPanel()
    {
        var active = currentTool == Tool.Region ? Tool.Border : currentTool;
        foreach (var (tool, b) in buttons)
        {
            bool chosen = active == tool;
            b.Background = Brush(chosen ? SelectedFill : Bar);
            b.BorderBrush = chosen ? Brush(Accent) : Brushes.Transparent;
            b.BorderThickness = new(3, 0, 0, 0);
            b.Padding = new(6, 0, 0, 0);
        }
        var p = inspector; p.Children.Clear(); updateStyleSample = null; adaptControl = null; paintDestination = edgePanel = null; sizeControl = angleControl = null;
        if (currentTool is Tool.Stamp or Tool.Paint) NormalizePalette();
        if (player && currentTool != Tool.Lore && currentTool != Tool.Measure && currentTool != Tool.Hand)
        {
            p.Add(Head(L("Vue joueur", "Player view")), Txt(L("Désactive la vue joueur pour éditer la carte.", "Turn off player view to edit the map.")));
            return;
        }
        InspectorTitle(p);
        if (currentTool is Tool.Road or Tool.River or Tool.Line) ExistingPathPanel(p);
        if (currentTool is Tool.Border or Tool.Region && division == null) TerritoryPanel(p);
        if (currentTool is Tool.Paint or Tool.Erase) PaintOrderPanel(p);
        viewport.Cursor = currentTool switch { Tool.Select => Cursors.Arrow, Tool.Hand => Cursors.Hand, _ => Cursors.Cross };
        if (currentTool == Tool.Hand) { p.Add(Txt(L("Glisse la carte. Molette pour zoomer.", "Drag to pan. Scroll to zoom.")), Btn(L("Ajuster", "Fit"), Fit)); return; }
        if (currentTool == Tool.Lore)
        {
            WorldPanel(p);
            p.Add(Check(L("Repères des fiches", "Record markers"), showMarkers, value => { showMarkers = value; Overlay(); }));
            return;
        }
        if (currentTool == Tool.Select) { SelectionPanel(p); return; }
        if (currentTool == Tool.Biome) { BiomePanel(p); return; }
        if (currentTool == Tool.Measure) p.Add(Txt(L("Place des points. L’aire referme le polygone.", "Place points. Area closes the polygon.")), Btn(L("Échelle", "Scale"), MapOptions));
        if (currentTool is Tool.Land or Tool.Water) { TerrainInspector(p); return; }
        if (division != null) DivisionPanel(p);
        else if (vector) p.Add(Txt(L("Clic par sommet. Entrée ou double-clic pour finir. Échap annule.", "Click vertices. Enter or double-click to finish. Esc cancels."), 12, Muted),
            Row(Btn(L("Terminer", "Finish"), Finish, true), Btn(L("Retirer", "Back"), BackPoint)));
        if (currentTool == Tool.Measure) return;
        StylePanel(p);
        if (brush && !vector && !bucket)
            p.Add(Btn(L("Mes pinceaux…", "My brushes…"), SavedBrushes), Check(L("Pression du stylet", "Pen pressure"), usePressure, v => usePressure = v));
        if (!bucket)
            p.Add(ToolScale(L("Taille", "Size") + "  ·  px", sizeControl = Range(size, 1, vector ? 90 : Math.Max(size, 1000)), v => { size = (float)v; if (draft.Count != 0) Overlay(); }));
        p.Add(ToolScale(L("Opacité %", "Opacity %"), Range(opacity * 100, 1, 100), v => { opacity = (float)v / 100; if (draft.Count != 0) Overlay(); }));
        if (currentTool is Tool.MaskHide or Tool.MaskReveal)
        {
            p.Add(ToolScale(L("Bord doux %", "Soft edge %"), Range(soft * 100, 0, 100), v => soft = (float)v / 100),
                Txt(L("Peins sur le masque du calque actif. Les objets restent modifiables. Le littoral est commun à la carte.",
                    "Paint the active layer mask. Objects stay editable. The coastline is shared by the map."), 12, Muted),
                Btn(currentTool == Tool.MaskHide ? L("Révéler", "Reveal") : L("Masquer", "Hide"),
                    () => SetTool(currentTool == Tool.MaskHide ? Tool.MaskReveal : Tool.MaskHide)));
            if (!vm.Layer.MaskEnabled) p.Add(Txt(L("Masque désactivé dans Calques.", "Mask disabled in Layers."), 12, Accent));
            return;
        }
        if (currentTool is Tool.Text or Tool.Stamp or Tool.Paint) p.Add(ToolScale(L("Rotation °", "Angle °"), angleControl = Range(angle, -180, 180), v => angle = (float)v));
        if (currentTool is Tool.Paint or Tool.Erase)
        {
            if (!bucket)
            {
                var mix = Range(naturalEdge * 100, 0, 100);
                mix.Name = "NaturalEdge";
                edgePanel = ToolScale(L("Fondu naturel %", "Natural blend %"), mix, v => naturalEdge = (float)v / 100);
                edgePanel.ToolTip = L("Bord doux règle la largeur. Le fondu naturel entremêle les textures sur la lisière. À zéro, le dégradé reste uniforme.",
                    "Soft edge sets the width. Natural blend interweaves textures along the rim. Set to zero for a uniform gradient.");
                if (currentTool == Tool.Paint)
                {
                    var apply = Btn(L("Appliquer au sol peint", "Apply to painted ground"), () =>
                    {
                        if (!paintSurface || !CanDraw()) return;
                        int changed = vm.BlendGround(naturalEdge);
                        status.Text = changed == 0
                            ? L("Aucun autre bord doux à modifier.", "No other soft edges to change.")
                            : L($"Fondu des textures du calque · {changed} traits · Ctrl+Z pour annuler",
                                $"Blended textures on this layer · {changed} strokes · Ctrl+Z to undo");
                    }, tip: L("Applique ce pourcentage aux traits de peinture à bord doux du calque actif. Les biomes, gommes et aplats restent tels quels. Ctrl+Z annule.",
                        "Set this percentage on existing soft paint strokes on the active layer. Biomes, erasers and fills stay intact. Ctrl+Z undoes it."));
                    apply.Name = "BlendGround";
                    edgePanel.Add(apply);
                }
                edgePanel.IsEnabled = soft > 0;
                edgePanel.Visibility = paintSurface ? Visibility.Visible : Visibility.Collapsed;
                var edge = edgePanel;
                p.Add(ToolScale(L("Bord doux %", "Soft edge %"), Range(soft * 100, 0, 100), v =>
                    { soft = (float)v / 100; edge.IsEnabled = v > 0; }), edge);
            }
            p.Add(Choice(L("Partout|Sur terre|Sur l’eau", "Everywhere|On land|On water").Split('|'), (int)clip, i => clip = (Clip)i),
                Check(L("Seau · zone connexe", "Bucket · connected area"), bucket, v => { bucket = v; ToolPanel(); Overlay(); }));
            if (currentTool == Tool.Paint)
            {
                p.Add(Btn(L("Remplir la carte", "Fill map"), FillTexture,
                    tip: L("Applique la matière sur la zone choisie, terre, eau ou partout.",
                        "Apply this material to the selected surface, land, water or everywhere.")));
                Gallery(p, paint: true);
                p.Add(Txt(L("Alt + clic prélève la couleur. Maj + clic recherche les matières.", "Alt + click samples color. Shift + click lists materials."), 12, Muted));
            }
            return;
        }
        if (currentTool == Tool.Stamp)
        {
            p.Add(SurfaceButton(false, false),
                adaptControl = Check(L("Taille selon le décor", "Size by subject"), adaptiveStamps, enabled =>
                {
                    adaptiveStamps = enabled;
                    if (enabled) { stampSize = SuggestedSize(stamp); ToolPanel(); Overlay(); }
                }));
            ScatterSettings(p);
            Gallery(p);
            return;
        }
        if (currentTool is not (Tool.Road or Tool.River)) ColorField(p);
        if (currentTool == Tool.Text)
        {
            string[] families = Fonts.SystemFontFamilies.Select(f => f.Source).Order().ToArray();
            p.Add(Head(L("Police", "Font")), Choice(families, Array.IndexOf(families, font), i => font = families[i]),
                Row(Check(L("Gras", "Bold"), bold, v => bold = v), Check(L("Italique", "Italic"), italic, v => italic = v)));
        }
        if (currentTool == Tool.Text) TypographyPanel(p);
        if (vector && currentTool != Tool.Region) p.Add(Check(L("Pointillés · trait simple", "Dashed · plain stroke"), dashed, v => dashed = v));
        if (vector && !CoastalMode) p.Add(Check(L("Lissage", "Smooth"), smooth, v => smooth = v));
        if (currentTool != Tool.Light) p.Add(Check(L("Contour", "Outline"), outline, v => outline = v));
        if (currentTool is not (Tool.Light or Tool.Region)) p.Add(Check(L("Ombre", "Shadow"), shadow, v => shadow = v));
    }
    void ColorField(StackPanel p)
    {
        var color = Field(ink, 7);
        color.TextChanged += (_, _) =>
        {
            if (!ValidColor(color.Text)) return;
            ink = color.Text;
            updateStyleSample?.Invoke();
            if (draft.Count != 0) Overlay();
        };
        var row = Row();
        foreach (var c in new[] { "#372B24", "#FFF3CA", "#9C3949", "#477148", "#52AAC7", "#7650A5", "#DFA239" })
        {
            var b = Btn("", () => color.Text = c, false, c); b.Background = Brush(c); b.Width = 23; b.Height = 23; row.Add(b);
        }
        p.Add(Head(L("Couleur", "Color")), SharedColorField(color, "Tool"), row);
    }
    void SelectionPanel(StackPanel p)
    {
        var items = vm.Selection.ToList();
        if (items.Count == 1)
        {
            SelectionIdentity(p, items[0]);
            if (items[0].Kind is Kind.Region or Kind.Border)
                p.Add(AppearanceButton(() => items[0]));
            else if (IsColorPath(items[0])) p.Add(PathButton(() => items[0]));
        }
        if (items.Count != 1) p.Add(Head(items.Count + " " + ObjectNoun(items.Count)));
        if (items.Count == 0) p.Add(Txt(L("Clique sur le calque actif. Ctrl ajoute à la sélection. Maj permet de tracer un rectangle par-dessus la terre.",
            "Click on the active layer. Ctrl adds to selection. Hold Shift to drag a box over land."), 12, Muted));
        p.Add(Check(L("Sélection au lasso", "Lasso selection"), lasso, v => lasso = v));
        if (items.Count == 0) return;
        if (vm.Writable)
        {
            if (items.Any(i => !i.Locked && IsRail(i))) p.Add(SurfaceButton(true, true));
            if (items.Any(i => !i.Locked && i.Kind == Kind.Stamp)) p.Add(SurfaceButton(false, true));
        }
        void T(float s, float a = 0, bool x = false, bool y = false) => vm.Arrange(s, a, x, y);
        if (items.Count != 1 || items[0].BorderIds == null)
            p.Add(Row(Btn("− 10 %", () => T(.9f)), Btn("+ 10 %", () => T(1.1f))),
            Row(Btn("↶ 15°", () => T(1, -15)), Btn("↷ 15°", () => T(1, 15))),
            Row(Btn("↔  H", () => T(1, 0, true)), Btn("↕  V", () => T(1, 0, false, true))));
        if (items.Count > 1)
            p.Add(Row(Btn(L("Grouper", "Group"), () => vm.Group(true)), Btn(L("Dissocier", "Ungroup"), () => vm.Group(false))),
                Head(L("Aligner", "Align")), Row(Btn("X", () => vm.Align(true, false)), Btn("Y", () => vm.Align(false, false))),
                Head(L("Distribuer", "Distribute")), Row(Btn("X", () => vm.Align(true, true)), Btn("Y", () => vm.Align(false, true))));
        if (items.Count == 1)
        {
            var item = items[0];
            bool hasAppearance = item.Kind is Kind.Region or Kind.Border || IsColorPath(item);
            p.Add(Btn(hasAppearance ? L("Autres propriétés…", "More properties…") : L("Propriétés…", "Properties…"),
                () => Properties(item), !hasAppearance));
            if (item.Kind == Kind.Biome) SelectedBiomePanel(p, item);
            if (vm.CanDivide(item))
            {
                var split = Btn(L("Diviser le territoire", "Split territory"), () => StartDivision(item));
                split.Name = "DivideRegion"; p.Add(split);
            }
            if (vm.CanReunite(item))
                p.Add(Btn(L("Réunir les territoires", "Reunite territories"), () =>
                {
                    if (vm.Reunite(item)) status.Text = L("Territoires réunis · Ctrl+Z pour annuler", "Reunited · Ctrl+Z to undo");
                }, false, L("Conserve le nom et le style de la zone sélectionnée.", "Keep this region’s name and style.")));
            if (HasStyles(item.Kind) && !item.Locked) SelectionStyle(p, item);
            if (item.Kind == Kind.Text) p.Add(Btn(L("Modifier le texte", "Edit text"), () => EditText(item)));
            if (EditableNodes(item) && !item.Locked)
            {
                p.Add(Check(L("Poignées de Bézier", "Bézier handles"), item.HandlesIn != null && item.Smooth,
                    v => vm.Transform(i => v ? Curves.Manual(i) : i with { HandlesIn = null, HandlesOut = null })),
                    Txt(L("Glisse les poignées mauves. Double-clic sur la courbe pour insérer un nœud. Alt + clic le retire.",
                        "Drag purple handles. Double-click a curve to add a node. Alt + click removes one."), 12, Muted));
            }
            if (item.Kind is Kind.Road or Kind.River or Kind.Border or Kind.Line && !item.Locked)
            {
                if (!item.Dashed)
                    p.Add(Btn(L("Largeur par nœud…", "Node widths…"), () => EditWidths(item)));
                p.Add(Btn(L("Répéter un tampon…", "Repeat stamp…"), () => RepeatStamp(item)));
            }
            AddPathLabelButton(p, item);
        }
        AddCompositeButton(p, items);
        WorldSelection(p);
        void Depth(bool front)
        {
            items = vm.Selection.ToList();
            if (!vm.Writable || items.Any(i => i.Locked)) return;
            vm.Edit(() => { var all = vm.Layer.Items; all.RemoveAll(i => vm.Selected.Contains(i.Id)); all.InsertRange(front ? all.Count : 0, items); });
        }
        p.Add(Row(Btn(L("Devant", "Front"), () => Depth(true)), Btn(L("Derrière", "Back"), () => Depth(false))),
            Check(L("Secret MJ", "GM only"), items.All(i => i.Secret), v => vm.Transform(i => i with { Secret = v })),
            Check(L("Verrou", "Lock"), items.All(i => i.Locked), v => { if (vm.Writable) vm.Edit(() => vm.Layer.Items = vm.Layer.Items.Select(i => vm.Selected.Contains(i.Id) ? i with { Locked = v } : i).ToList()); }),
            Row(Btn(L("Dupliquer", "Duplicate"), () => { vm.Copy(); vm.Paste(); }), Btn(L("Supprimer", "Delete"), vm.Delete)));
    }
    void Properties(Item item)
    {
        var s = Range(item.Size, 0, Math.Max(1500, item.Size)); var o = Range(item.Opacity * 100, 0, 100);
        var a = Range(item.Angle, -360, 360); var sat = Range(item.Saturation * 100, 0, 250); var bright = Range(item.Brightness * 100, 0, 250);
        var hue = Range(item.Hue, -180, 180); var contrast = Range(item.Contrast * 100, 0, 250);
        var c = Field(item.Color, 7); var sh = Check(L("Ombre", "Shadow"), item.Shadow); var edge = Check(L("Contour", "Outline"), item.Outline);
        var smoothLine = Check(L("Lissage", "Smooth"), item.Smooth); var dash = Check(L("Pointillés", "Dashed"), item.Dashed);
        var form = Col();
        if (item.Size > 0) form.Add(ScaleField(L("Taille", "Size"), s));
        if (item.Kind is not (Kind.Land or Kind.Water)) form.Add(ScaleField(L("Opacité", "Opacity"), o));
        if (item.Kind is Kind.Stamp or Kind.Text or Kind.Paint) form.Add(ScaleField("Rotation", a));
        if (item.Kind == Kind.Stamp) form.Add(ScaleField(L("Teinte", "Hue"), hue), ScaleField("Saturation", sat), ScaleField(L("Luminosité", "Brightness"), bright), ScaleField(L("Contraste", "Contrast"), contrast));
        else if (!IsMask(item) && item.Kind is not (Kind.Land or Kind.Water or Kind.Erase) && item.Asset == "") form.Add(Head(L("Couleur", "Color")), SharedColorField(c, "Property"));
        var areaName = Field(item.Kind == Kind.Region ? item.Text : "", 100);
        var fill = Range((item.FillOpacity ?? (item.Style == PathStyle.Classic ? 1 : .26f)) * 100, 0, 100);
        if (item.Kind == Kind.Region)
            form.Add(Head(L("Nom du territoire", "Territory name")), areaName, ScaleField(L("Remplissage %", "Fill %"), fill));
        if (item.Kind == Kind.Region && item.BorderIds == null) form.Add(smoothLine);
        else if (item.Kind is Kind.Line or Kind.River or Kind.Border or Kind.Road) form.Add(smoothLine, dash);
        if (item.Kind == Kind.Region) form.Add(edge);
        else if (!IsMask(item) && item.Kind is not (Kind.Land or Kind.Water or Kind.Paint or Kind.Erase or Kind.Light or Kind.Biome)) form.Add(sh, edge);
        float motifScale = item.TextureScale;
        Pt motifOffset = item.TextureOffset;
        if (HasStyles(item.Kind) && item.Style != PathStyle.Classic)
            form.Add(ScaleField(L("Échelle du motif %", "Pattern scale %"), Range(motifScale * 100, 50, 200),
                v => motifScale = (float)v / 100));
        if (item.Kind == Kind.Paint && item.Asset.Length > 0)
            form.Add(PatternOptions(motifScale, motifOffset, (v, t) => { motifScale = v; motifOffset = t; }));
        var roughness = Range(item.Roughness * 100, 0, 100);
        if (item.Kind is Kind.Land or Kind.Water) form.Add(ScaleField(L("Irrégularité", "Roughness"), roughness));
        Dialog(this, L("Propriétés", "Properties"), form, () =>
        {
            var col = Hex(c); vm.Transform(i => i with
            {
                Color = col,
                Angle = (float)a.Value,
                Size = i.Size == 0 ? 0 : Math.Max(1, (float)s.Value),
                Opacity = (float)o.Value / 100,
                Saturation = (float)sat.Value / 100,
                Brightness = (float)bright.Value / 100,
                Hue = (float)hue.Value,
                Contrast = (float)contrast.Value / 100,
                Roughness = (float)roughness.Value / 100,
                TextureScale = motifScale,
                TextureOffset = motifOffset,
                Shadow = sh.IsChecked == true,
                Outline = edge.IsChecked == true,
                Smooth = smoothLine.IsChecked == true,
                FillOpacity = i.Kind == Kind.Region ? (float)fill.Value / 100 : i.FillOpacity,
                Text = i.Kind == Kind.Region ? areaName.Text.Trim() : i.Text,
                Dashed = dash.IsChecked == true
            });
        });
    }
    void EditText(Item item, bool create = false) => EditTextDialog(item, create);
    readonly Dictionary<string, string> names = [];
    readonly Dictionary<string, string> translatedNames = [];
    string collection = "";
    void EnsureNames()
    {
        if (names.Count == 0)
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "assets"), "*.json").Order())
            {
                using var data = JsonDocument.Parse(File.ReadAllBytes(file));
                foreach (var a in data.RootElement.EnumerateArray())
                {
                    if (!a.TryGetProperty("path", out var path) || !path.GetString()!.StartsWith("stamps/", StringComparison.Ordinal)) continue;
                    var key = a.GetProperty("id").GetString()!;
                    if (path.GetString() != "stamps/" + key + ".png" || key.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch != '-' && ch != '_')) throw new InvalidDataException(key);
                    names[key] = a.GetProperty(En ? "name" : "nameFr").GetString()!;
                    if (a.TryGetProperty(En ? "nameFr" : "name", out var other))
                        translatedNames[key] = other.GetString() ?? "";
                }
            }
    }
    void ScatterSettings(StackPanel p)
    {
        var scatter = Check(L("Placement massif", "Scatter brush"), mass, v => { mass = v; ToolPanel(); });
        var terrain = Check(L("Sur terre", "Land only"), landOnly, v => landOnly = v);
        terrain.ToolTip = L("Placer uniquement sur la terre.", "Restrict placement to land.");
        p.Add(Row(scatter, terrain));
        if (mass) p.Add(ToolScale(L("Rayon", "Radius"), Range(spread, 5, 500), v => spread = (float)v),
            ToolScale(L("Densité", "Density"), Range(density, 1, 24), v => density = (int)v),
            ToolScale(L("Espacement %", "Spacing %"), Range(spacing * 100, 5, 160), v => spacing = (float)v / 100),
            ToolScale(L("Variation %", "Variation %"), Range(variation * 100, 0, 80), v => variation = (float)v / 100),
            Check(L("Éviter les collisions", "Avoid overlap"), avoid, v => avoid = v),
            Txt(L("Ctrl + clic pour combiner les variantes.", "Ctrl + click to mix stamps."), 11, Muted));
    }
    void ImportGalleryImages()
    {
        var dlg = new OpenFileDialog { Filter = "Images & ZH Pack|*.png;*.jpg;*.jpeg;*.webp;*.svg;*.zhpack", Multiselect = true };
        if (dlg.ShowDialog(this) == true) Import(dlg.FileNames);
    }
    void ExportGalleryImages()
    {
        if (Map.Assets.Count == 0) { status.Text = L("Importe des images à empaqueter.", "Import images to pack first."); return; }
        ExportPack();
    }
    void AssetProperties()
    {
        var info = Map.Catalog.GetValueOrDefault(stamp) ?? new AssetInfo();
        var name = Field(Map.AssetNames[stamp], 512); var author = Field(info.Author, 512); var license = Field(info.License, 1024);
        var group = Field(info.Collection, 512); var tags = Field(info.Tags, 1024); var fav = Check(L("Favori", "Favorite"), info.Favorite);
        var width = Range(info.Width, 1, 1000);
        var anchorX = Range(info.AnchorX * 100, 0, 100); var anchorY = Range(info.AnchorY * 100, 0, 100);
        var form = Col(Head(L("Nom", "Name")), name, Head(L("Auteur", "Author")), author, Head(L("Licence", "License")), license,
            Head("Collection"), group, Head(L("Mots-clés", "Tags")), tags, fav, ScaleField(L("Largeur par défaut", "Default width"), width),
            ScaleField(L("Ancrage X à la pose (%)", "Placement anchor X (%)"), anchorX),
            ScaleField(L("Ancrage Y à la pose (%)", "Placement anchor Y (%)"), anchorY),
            Txt(L("Un pack partage les images originales. Vérifie les droits avant de le diffuser.", "A pack shares original images. Verify rights before distributing."), 12, Muted));
        if (Dialog(this, L("Ressource privée", "Private asset"), form, () =>
        {
            var title = Nonempty(name);
            vm.Edit(() =>
            {
                Map.AssetNames[stamp] = title;
                Map.Catalog[stamp] = new(author.Text, license.Text, group.Text, tags.Text, fav.IsChecked == true, (float)width.Value, (float)anchorX.Value / 100, (float)anchorY.Value / 100);
            });
        })) { stampSize = (float)width.Value; ToolPanel(); }
    }
    void Import(string[] files)
    {
        var copy = Map.Copy(); string? id = null;
        foreach (var file in files)
        {
            if (file.EndsWith(".zhpack", StringComparison.OrdinalIgnoreCase)) AtlasFile.LoadPack(file, copy);
            else id = AtlasFile.Import(copy, file);
        }
        int n = copy.Assets.Count - Map.Assets.Count;
        vm.Edit(() => { Map.Assets = copy.Assets; Map.AssetNames = copy.AssetNames; Map.Catalog = copy.Catalog; });
        stamp = id ?? Map.AssetNames.Keys.LastOrDefault() ?? stamp;
        stampQuery = ""; collection = L("Imports privés", "Custom images");
        SetTool(Tool.Stamp); status.Text = n + " " + L("imports ajoutés", "new assets");
    }
}
