namespace ZHAtlas.App;

sealed partial class Studio
{
    bool paintSurface = true, paintBelow = true;
    StackPanel? paintDestination;

    void PaintOrderPanel(StackPanel panel)
    {
        var mode = Choice(L("Texture du sol|Objet sous le décor|Objet sur le calque",
            "Ground texture|Object below scenery|Object on layer").Split('|'),
            paintSurface ? 0 : paintBelow ? 1 : 2, i =>
            {
                paintSurface = i == 0;
                paintBelow = i != 2;
                if (edgePanel != null) edgePanel.Visibility = paintSurface ? Visibility.Visible : Visibility.Collapsed;
                UpdatePaintTarget();
            });
        mode.Name = "PaintDestination";
        mode.ToolTip = L("Le sol garde ses plages et ses contours. Les deux modes Objet conservent le fonctionnement des anciennes cartes.",
            "Ground retains beaches and coastlines. Both Object modes preserve legacy painting behavior.");
        paintDestination = Col();
        panel.Add(mode, paintDestination);
        UpdatePaintTarget();
    }

    static string DestinationName(PaintTarget target) =>
        target.Layer?.Name ?? L("Textures (nouveau)", "Textures (new)");

    void UpdatePaintTarget()
    {
        if (paintDestination == null || player) return;
        var panel = paintDestination;
        panel.Children.Clear();
        if (paintSurface)
        {
            GroundOptions(panel);
            return;
        }
        panel.Add(Txt(L("Mode objet · modifiable dans Objets du calque.", "Object mode · edit via Layer objects."), 12, Muted));
        var target = vm.TextureTarget(paintBelow);
        string name = DestinationName(target);
        string note = target.Writable ? "" : L(" · verrouillé ou masqué", " · locked or hidden");
        if (target.Layer?.SortY == true) note += L(" · tri vertical", " · Y order");
        panel.Add(Txt(L("Cible", "Target") + "   ·   " + name + note, 12, Accent, true));
        if (!paintBelow) return;
        var problem = vm.CheckTextureOrder();
        if (problem == TextureRepair.None) return;
        if (problem == TextureRepair.Ready)
        {
            panel.Add(Btn(L("Replacer les textures", "Move textures below"), RepairTextures,
                tip: L($"Place les peintures et gommes du calque « {vm.Layer.Name} » sous le décor dans « {name} ». Ctrl + Z annule.",
                    $"Move the paint and eraser strokes from “{vm.Layer.Name}” below scenery into “{name}”. Ctrl + Z undoes this.")));
            return;
        }
        panel.Add(Txt(problem switch
        {
            TextureRepair.Locked => L("Déverrouille les calques et les traits pour les reclasser.",
                "Unlock layers and strokes to reorder them."),
            TextureRepair.MixedGroup => L("Dissocie les textures groupées avec le décor avant de les déplacer.",
                "Ungroup textures from scenery before moving them."),
            _ => L("Le transfert du calque actif modifierait ses effets ou son masque.",
                "Moving paint from this layer would change its effects or mask.")
        }, 12, Muted));
    }

    void GroundOptions(StackPanel panel)
    {
        var layer = vm.Layer;
        string info = currentTool == Tool.Erase
            ? L("Retire la matière du calque actif. Les objets restent intacts.",
                "Erase ground material on this layer. Objects stay intact.")
            : L("La matière suit le littoral et reste sous le décor.",
                "Material follows the coast beneath all scenery.");
        panel.Add(Txt(info, 12, Muted));
        if (!vm.Writable) panel.Add(Txt(L("Calque verrouillé ou masqué.", "Layer locked or hidden."), 12, Accent));
        else if (layer.Ground.Count > 0 && currentTool == Tool.Erase)
            panel.Add(Btn(L("Effacer le sol peint…", "Clear painted ground…"), () => ClearLayerGround(layer)));

        GroundConversionOptions(panel);
    }

    void GroundConversionOptions(StackPanel panel)
    {
        var layer = vm.Layer;
        var state = vm.CheckGroundConversion();
        if (state == GroundConversion.Empty) return;
        if (state == GroundConversion.Ready)
        {
            string title = layer.Items.Any(m => m.Kind == Kind.Biome)
                ? L("Intégrer les biomes au sol", "Apply biomes to ground")
                : L("Intégrer les peintures au sol", "Apply paint to ground");
            var integrate = Btn(title, () =>
            {
                if (!CanDraw() || !ReferenceEquals(layer, vm.Layer) || !vm.IntegratePaint()) return;
                status.Text = L("Matières intégrées au sol · Ctrl+Z pour annuler", "Paint applied to ground · Ctrl+Z to undo");
            }, tip: L("Convertit ensemble les anciens biomes, peintures et gommes de ce calque. Ils passent sous tout le décor. Ctrl+Z annule.",
                "Convert this layer’s legacy biomes, paint and erasers together. They move beneath all scenery. Ctrl+Z undoes it."));
            integrate.Name = "IntegrateGround";
            panel.Add(integrate);
            return;
        }
        if (state == GroundConversion.Locked && !vm.Writable) return;
        panel.Add(Txt(state switch
        {
            GroundConversion.Effects => L("Peinture ancienne conservée avec les effets du calque.",
                "Legacy paint kept with its layer effects."),
            GroundConversion.Overlap => L("Gomme ancienne sur le décor. Conversion indisponible.",
                "A legacy eraser may cut into other content. Conversion unavailable."),
            GroundConversion.Grouped => L("Dissocie les anciens traits avant de les intégrer.", "Ungroup paint before applying it to the ground."),
            GroundConversion.Locked => L("Déverrouille les anciens traits pour les intégrer.", "Unlock legacy paint to convert it."),
            _ => L("Traits liés ou incompatibles conservés dans Objets.", "Linked or incompatible paint retained in Objects.")
        }, 12, Accent));
    }

    void RepairTextures()
    {
        if (!CanDraw() || !paintBelow || !vm.MoveTexturesBelowDecor()) return;
        status.Text = L("Textures replacées sous le décor. Ctrl + Z pour annuler.",
            "Textures moved below scenery. Press Ctrl + Z to undo.");
    }

    void FillTexture()
    {
        if (currentTool != Tool.Paint || !CanDraw()) return;
        Place(FilledArea([new(0, 0), new(Map.Width, 0), new(Map.Width, Map.Height), new(0, Map.Height)]));
    }

    Item FilledArea(Pt[] points) => Make(points) with { Size = 0, Roughness = 0, Softness = 0, Smooth = false, NaturalEdge = null };

    void FillConnected(Pt point)
    {
        if (!FrameCurrent || !CanDraw()) return;
        bool land = renderer.IsLand(point);
        if (currentTool is Tool.Land or Tool.Water)
        {
            if (land == (currentTool == Tool.Land)) return;
        }
        else if (clip != ZHAtlas.Core.Clip.None && land != (clip == ZHAtlas.Core.Clip.Land))
        {
            status.Text = land ? L("Clique sur l’eau.", "Click water.") : L("Clique sur la terre.", "Click land.");
            return;
        }
        var contour = renderer.FillContour(point);
        if (contour.Length >= 3) Place(FilledArea(contour));
    }
}
