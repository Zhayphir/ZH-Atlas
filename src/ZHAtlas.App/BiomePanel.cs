using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using SkiaSharp;

namespace ZHAtlas.App;

sealed partial class Studio
{
    string biomeId = "bio-forest";
    float biomeSize = 150;
    readonly Dictionary<BiomeDefinition, BitmapSource> biomeIcons = [];
    static readonly List<BiomeDefinition> standardBiomes = BiomeDefinition.Defaults();

    static string BiomeName(BiomeDefinition biome)
    {
        int index = standardBiomes.FindIndex(b => b.Id == biome.Id && b.Name == biome.Name);
        return En && index >= 0
            ? "Deciduous forest|Taiga|Jungle|Rock outcrops|Marsh|Desert|Tundra|Meadow".Split('|')[index]
            : biome.Name;
    }
    string BiomeName(string id) => Map.Biomes.Find(b => b.Id == id) is { } b ? BiomeName(b) : id;

    void PlaceBiome(Item stroke)
    {
        if (!CanDraw()) return;
        if (!vm.PaintBiome(stroke))
        {
            status.Text = L("Vérifie le biome, le calque et son écrêtage terrestre.", "Check biome, layer and land clipping.");
            return;
        }
        status.Text = BiomeName(stroke.Asset) + L(" · sol modifié · Ctrl+Z pour annuler", " · ground updated · Ctrl+Z to undo");
    }

    static BitmapSource BiomeSample(MapRenderer engine, BiomeDefinition biome, int edge, bool shape = false,
        BiomeDefinition? neighbour = null)
    {
        using var bitmap = engine.BiomePreview(biome, edge, shape, neighbour);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return Decode(data.ToArray());
    }

    void BiomePanel(StackPanel panel)
    {
        if (vm.Layer.Items.Any(i => i.Kind == Kind.Biome)) GroundConversionOptions(panel);
        var definitions = Map.Biomes;
        if (definitions.Count == 0)
        {
            panel.Add(Btn(L("Nouveau biome…", "New biome…"), () => EditBiome(null, true), true));
            return;
        }
        int number = Math.Max(0, definitions.FindIndex(b => b.Id == biomeId));
        BiomeDefinition active = definitions[number];
        biomeId = active.Id;
        void Pick(BiomeDefinition next) { biomeId = next.Id; ToolPanel(); viewport.Focus(); }
        var picker = Choice(definitions.Select(BiomeName), number, i => Pick(definitions[i]));
        picker.Name = "BiomePicker";
        panel.Add(picker,
            ToolScale(L("Diamètre · px", "Diameter · px"), sizeControl = Range(biomeSize, 1, 1200), v => biomeSize = (float)v),
            ToolScale(L("Opacité %", "Opacity %"), Range(opacity * 100, 1, 100), v => opacity = (float)v / 100));
        var eraser = Btn(L("Gomme du sol", "Ground eraser"), () =>
        {
            paintSurface = paintBelow = true;
            clip = ZHAtlas.Core.Clip.Land;
            SetTool(Tool.Erase);
        }, tip: L("Retire les biomes et les textures du calque actif sous le pinceau. Le décor reste en place.",
            "Remove biomes and textures under the brush on this layer. Scenery stays in place."));
        eraser.Name = "BiomeEraser";
        panel.Add(eraser);
        var actions = new UniformGrid { Columns = 2 };
        var create = Btn(L("Nouveau", "New"), () => EditBiome(null, true));
        var update = Btn(L("Modifier", "Edit"), () => EditBiome(active, false), true);
        var copy = Btn(L("Variante", "Variant"), () => EditBiome(active, true), tip:
            L("Crée une copie indépendante de ce biome.", "Make an independent copy of this biome."));
        var remove = Btn(L("Supprimer", "Remove"), () =>
        {
            if (!vm.RemoveBiome(active.Id)) status.Text = L("Ce biome est encore utilisé.", "This biome is in use.");
        }, tip: L("Retirer un biome inutilisé de ce projet. Ctrl+Z annule.", "Remove an unused biome. Undo with Ctrl+Z."));
        remove.IsEnabled = definitions.Count > 1 && vm.BiomeUseCount(active.Id) == 0;
        update.IsEnabled = vm.CanEditBiome(active.Id);
        actions.Add(create, update, copy, remove);
        panel.Add(actions);
        var gallery = new UniformGrid { Columns = 2 };
        const int pageSize = 8;
        int page = number / pageSize;
        if (definitions.Count > pageSize)
        {
            var pages = new UniformGrid { Columns = 3 };
            var back = Btn("‹", () => Pick(definitions[(page - 1) * pageSize]), tip: L("Précédent", "Previous"));
            var more = Btn("›", () => Pick(definitions[(page + 1) * pageSize]), tip: L("Suivant", "Next"));
            back.IsEnabled = page > 0;
            more.IsEnabled = (page + 1) * pageSize < definitions.Count;
            pages.Add(back, Txt($"{page + 1} / {(definitions.Count + pageSize - 1) / pageSize}", 12, Accent), more);
            panel.Add(pages);
        }
        if (biomeIcons.Count > 72) biomeIcons.Clear();
        MapRenderer? samples = null;
        try
        {
            foreach (var node in definitions.Skip(page * pageSize).Take(pageSize))
            {
                if (!biomeIcons.TryGetValue(node, out var image))
                    biomeIcons[node] = image = BiomeSample(samples ??= new MapRenderer(Library), node, 144);
                var swatch = new Image { Source = image, Stretch = Stretch.UniformToFill };
                var crop = new Grid { ClipToBounds = true, Height = 48 };
                crop.Add(swatch);
                var label = SingleLine(BiomeName(node), 11, node == active ? Ink : Muted, node == active);
                var tile = Btn(Col(crop, label), () => Pick(node), tip: BiomeName(node));
                if (node == active)
                {
                    tile.Background = Brush(SelectedFill);
                    tile.BorderBrush = Brush(Accent);
                    label.Foreground = Brush(Accent);
                }
                tile.Padding = new(3); tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                gallery.Add(tile);
            }
        }
        finally { samples?.Dispose(); }
        panel.Add(gallery, Txt(L("Les zones voisines se rejoignent sur le sol. Maj + clic retrouve le biome ou la texture.",
            "Neighbouring areas merge on the ground. Shift + click picks a biome or texture."), 12, Muted));
        if (!update.IsEnabled) panel.Add(Txt(L("Une zone est verrouillée. Crée une variante pour garder l’original.",
            "A locked area uses this biome. Create a variant to keep the original."), 12, Accent));
        if (vm.Layer.Clip == ZHAtlas.Core.Clip.Water)
            panel.Add(Txt(L("Ce calque est limité à l’eau. Choisis un calque qui accepte la terre.",
                "This layer is clipped to water. Choose a layer that accepts land."), 12, Caution));
    }

    void SelectedBiomePanel(StackPanel panel, Item item)
    {
        int current = Map.Biomes.FindIndex(b => b.Id == item.Asset);
        if (current < 0) return;
        var biome = Map.Biomes[current];
        if (!item.Locked && vm.Writable)
            panel.Add(Head(L("Biome de ce trait", "Biome for this stroke")),
                Choice(Map.Biomes.Select(BiomeName), current, n => vm.Transform(i => i with { Asset = Map.Biomes[n].Id })));
        panel.Add(Btn(L("Continuer ce biome", "Continue this biome"), () =>
        {
            biomeId = item.Asset; biomeSize = Math.Min(1200, item.Size);
            SetTool(Tool.Biome); opacity = item.Opacity; ToolPanel();
        }));
        if (vm.CanEditBiome(item.Asset))
            panel.Add(Btn(L("Modifier le biome…", "Edit biome…"), () => EditBiome(biome, false)));
    }

    void EditBiome(BiomeDefinition? original, bool create)
    {
        if (player || home || !create && (original == null || !vm.CanEditBiome(original.Id))) return;
        var source = original ?? new BiomeDefinition("", L("Nouveau biome", "New biome"), "grass", Transition: .5f);
        string id = create ? "bio-" + Guid.NewGuid().ToString("N") : source.Id;
        var title = BiomeName(source);
        if (create)
        {
            var namesInUse = Map.Biomes.Select(BiomeName).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
            string basis = title;
            int index = 2;
            while (namesInUse.Contains(title))
            {
                string suffix = $" ({index++})";
                title = basis[..Math.Min(basis.Length, 100 - suffix.Length)] + suffix;
            }
        }
        var name = Field(title, 100);
        name.Name = "BiomeName";
        var textures = MapRenderer.Textures;
        var material = Choice(textures.Select(TextureTitle), Array.IndexOf(textures, source.Texture));
        var decor = Choice(L("Aucun|Feuillus|Conifères|Jungle|Rochers|Marais|Désert|Neige",
            "None|Broadleaf|Conifers|Jungle|Rocks|Marsh|Desert|Snow").Split('|'), (int)source.Decoration);
        var densitySlider = Range(Math.Round(source.Density * 100), 0, 100);
        var scale = Range(Math.Round(source.Scale * 100), 10, 500);
        var edges = Range(Math.Round(source.Roughness * 100), 0, 100);
        var detail = Range(Math.Round(source.DetailScale * 100), 40, 300);
        var transition = Range(Math.Round((source.Transition ?? .5f) * 100), 0, 100);
        transition.Name = "BiomeTransition";
        var legacy = Check(L("Conserver le rendu classique", "Use legacy edges"), source.Transition == null);
        legacy.ToolTip = L("Conserve le contour et la densité des anciens projets.",
            "Preserve edge shape and density from older projects.");
        var spacing = Range(Math.Round(source.Spacing * 100), 50, 200);
        spacing.Name = "BiomeSpacing";
        spacing.ToolTip = L("À 150 %, les arbres s’écartent sans changer de taille.",
            "At 150%, trees grow farther apart without changing size.");
        var neighbours = Map.Biomes.Where(b => b.Id != id).ToList();
        int indexOfGround = neighbours.FindIndex(b => b.Id == (source.Texture == "grass" ? "bio-forest" : "bio-grass"));
        var ground = Choice(neighbours.Select(BiomeName).Prepend(L("Fond neutre", "Neutral background")), indexOfGround + 1);
        ground.Name = "BiomeGroundPreview";
        var hint = Txt("", 12, Muted);
        var thumbnail = new Image { Width = 228, Height = 228, Stretch = Stretch.Uniform };
        using var samples = new MapRenderer(Library);
        BiomeDefinition Read() => new(id, !create && name.Text.Trim() == BiomeName(source) ? source.Name : Nonempty(name),
            textures[material.SelectedIndex], (BiomeDecor)decor.SelectedIndex, (float)densitySlider.Value / 100,
            (float)scale.Value / 100, (float)edges.Value / 100, (float)detail.Value / 100,
            legacy.IsChecked == true ? null : (float)transition.Value / 100, (float)spacing.Value / 100);
        void Preview()
        {
            detail.IsEnabled = densitySlider.IsEnabled = spacing.IsEnabled = decor.SelectedIndex != 0;
            transition.IsEnabled = legacy.IsChecked != true;
            hint.Text = !transition.IsEnabled
                ? L("Désactive le rendu classique pour adoucir les lisières.", "Turn off legacy edges to blend biome borders.")
                : L("Essaie 15 % pour un escarpement et 80 % pour une forêt qui s’éclaircit vers la prairie.",
                    "Try 15% for a rocky ledge or 80% for woodland thinning into meadow.");
            if (!string.IsNullOrWhiteSpace(name.Text))
                thumbnail.Source = BiomeSample(samples, Read(), 288, true,
                    ground.SelectedIndex > 0 ? neighbours[ground.SelectedIndex - 1] : null);
        }
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(95) };
        tick.Tick += (_, _) => { tick.Stop(); Safe(Preview); };
        void Schedule() { tick.Stop(); tick.Start(); }
        material.SelectionChanged += (_, _) => Schedule();
        decor.SelectionChanged += (_, _) => Schedule();
        ground.SelectionChanged += (_, _) => Schedule();
        legacy.Click += (_, _) => { transition.IsEnabled = legacy.IsChecked != true; Schedule(); };
        foreach (var slider in new[] { densitySlider, scale, edges, detail, transition, spacing }) slider.ValueChanged += (_, _) => Schedule();
        Preview();
        var form = Col(Head(L("Nom", "Name")), name, Head(L("Sol", "Ground")), material,
            ScaleField(L("Échelle de texture %", "Texture scale %"), scale),
            ScaleField(L("Irrégularité du bord %", "Edge roughness %"), edges),
            ScaleField(L("Largeur de transition %", "Transition width %"), transition),
            Head(L("Décor naturel", "Natural features")), decor,
            ScaleField(L("Densité %", "Density %"), densitySlider),
            ScaleField(L("Taille des détails %", "Feature size %"), detail),
            ScaleField(L("Espacement %", "Spacing %"), spacing));
        int uses = create ? 0 : vm.BiomeUseCount(id);
        var example = Col(Head(L("Aperçu", "Preview")), Box(thumbnail, Base, 5, 5),
            Head(L("Biome voisin · aperçu", "Neighbour · preview only")), ground, legacy, hint,
            Txt(create ? L("La nouvelle définition appartient à ce projet. Les zones existantes gardent leur aspect.",
                "Create a biome for this project. Existing areas keep their appearance.") :
                uses == 0 ? L("Tu pourras peindre avec ce biome après validation.", "Apply to use this biome for painting.") :
                uses == 1 ? L("Un trait sera mis à jour. Ctrl+Z annule.", "One stroke will update. Undo with Ctrl+Z.") :
                L($"Les {uses} traits utilisant ce biome seront mis à jour ensemble. Ctrl+Z annule.",
                    $"All {uses} strokes using this biome will update together. Undo with Ctrl+Z."), 12, Accent));
        example.Width = 242;
        example.Margin = new(0, 0, 18, 0);
        try
        {
            Dialog(this, create ? L("Créer un biome", "Create biome") : L("Modifier le biome", "Edit biome"),
                Docked(example.DockAt(Dock.Left), form), () =>
                {
                    var result = Read();
                    if (!vm.SaveBiome(result, create)) throw new InvalidDataException(L("Vérifie le nom et les verrous.", "Check the name and locks."));
                    biomeId = result.Id;
                    ToolPanel();
                }, create ? L("Créer", "Create") : L("Appliquer", "Apply"), 628);
        }
        finally { tick.Stop(); }
    }
}
