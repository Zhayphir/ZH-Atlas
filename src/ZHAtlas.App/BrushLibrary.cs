namespace ZHAtlas.App;

sealed partial class Studio
{
    float textureScale = 1;
    Pt textureOffset;
    static StackPanel PatternOptions(float scale, Pt offset, Action<float, Pt> set)
    {
        var factor = Range(scale * 100, 5, 800);
        var x = Range(offset.X, -16384, 16384);
        var y = Range(offset.Y, -16384, 16384);
        void Change(double _) => set((float)factor.Value / 100, new((float)x.Value, (float)y.Value));
        var form = Col(ScaleField(L("Échelle du motif %", "Pattern scale %"), factor, Change),
            ScaleField(L("Décalage X", "Offset X"), x, Change), ScaleField(L("Décalage Y", "Offset Y"), y, Change),
            Btn(L("Réinitialiser", "Reset"), () => { factor.Value = 100; x.Value = 0; y.Value = 0; }));
        return form;
    }
    void PatternDialog()
    {
        float scale = textureScale; Pt offset = textureOffset;
        if (Dialog(this, L("Transformation du motif", "Pattern transform"),
            PatternOptions(scale, offset, (s, p) => { scale = s; offset = p; }), () => { }))
        {
            textureScale = scale; textureOffset = offset;
            status.Text = $"{scale * 100:0}%   ·   X {offset.X:0}   Y {offset.Y:0}";
        }
    }
    BrushPreset ActiveBrush(string name) => new(name, Enum.Parse<Kind>(currentTool.ToString()), currentTool == Tool.Paint ? texture : "",
        ink, size, opacity, soft, rough, angle, clip, usePressure, textureScale, textureOffset,
        currentTool is Tool.Paint or Tool.Erase && paintSurface ? naturalEdge : null);

    void ApplyBrush(BrushPreset preset)
    {
        if (!PaletteAllows(preset.Texture)) return;
        polygon = false;
        SetTool(Enum.Parse<Tool>(preset.Kind.ToString()));
        if (currentTool == Tool.Paint) texture = preset.Texture;
        if (currentTool is Tool.Paint or Tool.Erase) naturalEdge = preset.NaturalEdge ?? 0;
        size = preset.Size; ink = preset.Color; opacity = preset.Opacity; rough = preset.Roughness; soft = preset.Softness;
        textureScale = preset.TextureScale; textureOffset = preset.TextureOffset;
        angle = preset.Angle; clip = preset.Clip; usePressure = preset.Pen;
        ToolPanel(); Overlay();
    }
    void SavedBrushes()
    {
        var presets = Map.Brushes.ToList();
        var name = Field(ToolName(currentTool) + " " + (presets.Count + 1), 128);
        var active = ActiveBrush("");
        var rows = Col();
        BrushPreset? chosen = null;
        void RefreshList()
        {
            rows.Children.Clear();
            if (presets.Count == 0) rows.Add(Txt(L("Aucun pinceau enregistré.", "No saved brushes."), 12, Muted));
            foreach (var preset in presets)
            {
                string detail = ToolName(Enum.Parse<Tool>(preset.Kind.ToString())) + "   ·   " + preset.Size.ToString("0.#") + " px";
                rows.Add(Docked(IconBtn("E74D", L("Retirer", "Remove"), () =>
                {
                    presets.Remove(preset); if (chosen == preset) chosen = null; RefreshList();
                }).DockAt(Dock.Right), Btn(Col(Txt(preset.Name, 14, Ink, true), Txt(detail, 11, Accent)), () => { chosen = preset; RefreshList(); }, preset == chosen)));
            }
        }
        RefreshList();
        var sample = new Map { Width = 380, Height = 110, Land = Map.Land, Ocean = Map.Ocean, Assets = Map.Assets };
        var stroke = Make([new(48, 68), new(128, 47), new(242, 62), new(332, 34)]) with { Size = Math.Clamp(size, 6, 64) };
        if (currentTool != Tool.Land) sample.Layers[0].Items.Add(new() { Kind = Kind.Land, Size = 0, Roughness = 0, Points = [new(0, 0), new(190, 0), new(190, 110), new(0, 110)] });
        var strokes = paintSurface && currentTool is (Tool.Paint or Tool.Erase)
            ? sample.Layers[0].Ground : sample.Layers[0].Items;
        if (currentTool is Tool.Erase or Tool.MaskHide or Tool.MaskReveal)
        {
            strokes.Add(new() { Kind = Kind.Paint, Size = 140, Color = "#D7B483", Points = [new(0, 55), new(380, 55)] });
            if (currentTool == Tool.MaskReveal) sample.Layers[0].Items.Add(new() { Kind = Kind.MaskHide, Size = 140, Points = [new(0, 55), new(380, 55)] });
        }
        strokes.Add(stroke);
        var form = Col(Pic(Decode(Exporter.Preview(sample, 380)), 350, 100),
            Txt(L("Aperçu du pinceau actif à taille adaptée. Les pinceaux sont enregistrés dans ce projet.",
                "Active brush preview at sample scale. Brushes are stored in this project."), 12, Muted),
            name, Btn(L("Ajouter le pinceau actif", "Add current brush"), () =>
            {
                var preset = active with { Name = Nonempty(name) };
                if (presets.Any(b => b.Name == preset.Name)) throw new InvalidDataException(L("Nom déjà utilisé.", "Name already used."));
                presets.Insert(0, preset); chosen = preset; RefreshList();
            }), Head(L("Appliquer un pinceau", "Apply a brush")), rows);
        if (!Dialog(this, L("Mes pinceaux", "My brushes"), form, () => { })) return;
        if (!Map.Brushes.SequenceEqual(presets)) vm.Edit(() => Map.Brushes = presets);
        if (chosen != null) ApplyBrush(chosen);
    }

    List<(string name, Item source)> MaterialChoices(Pt point)
    {
        bool land = renderer.IsLand(point);
        var options = new List<(string name, Item source)>();
        bool Covers(Item mark) => mark.Kind == Kind.Biome ? Session.Hit(mark, point, 0) : Session.CoversPaint(mark, point);
        bool Inside(Clip mask) => mask == ZHAtlas.Core.Clip.None || land == (mask == ZHAtlas.Core.Clip.Land);
        foreach (var layer in Map.Layers.AsEnumerable().Reverse())
        {
            if (!layer.Visible || layer.Opacity <= 0 || !Inside(layer.Clip)) continue;
            IEnumerable<Item> items = layer.SortY ? layer.Items.OrderBy(i => i.Points[0].Y) : layer.Items;
            foreach (var stroke in items.Reverse())
            {
                if (stroke.Opacity <= 0 || !Inside(stroke.Clip) || !Covers(stroke)) continue;
                options.Add((layer.Name, stroke));
            }
        }
        // Ground is composited before every object, irrespective of the layer's Y sort.
        foreach (var layer in Map.Layers.AsEnumerable().Reverse())
        {
            if (!layer.Visible || layer.Opacity <= 0 || !Inside(layer.Clip)) continue;
            foreach (var mark in layer.Ground.AsEnumerable().Reverse())
                if (mark.Opacity > 0 && Inside(mark.Clip) && Covers(mark))
                    options.Add((L("Sol", "Ground") + " · " + layer.Name, mark));
        }
        options.Add((L("Fond", "Base"), new Item { Kind = Kind.Paint, Asset = land ? Map.Land : Map.Ocean }));
        return options;
    }

    void PickTexture(Pt point)
    {
        var options = MaterialChoices(point);
        string Name((string name, Item source) pair) => pair.name + "   ·   " + (pair.source.Kind == Kind.Biome
            ? BiomeName(pair.source.Asset) : pair.source.Asset == "" ? pair.source.Color :
            Map.AssetNames.GetValueOrDefault(pair.source.Asset) ?? TextureTitle(pair.source.Asset));
        var picker = Choice(options.Select(Name), 0);
        var help = Txt(L("Matières des traits au point choisi, avant gomme, masques peints et effets. Alt + clic prélève la couleur finale.",
            "Stroke materials at this point before erasers, painted masks and effects. Alt + click samples the final color."), 12, Muted);
        if (!Dialog(this, L("Prélever une matière", "Pick a material"), Col(picker, help), () => { })) return;
        ApplyMaterial(options[picker.SelectedIndex].source);
    }

    void ApplyMaterial(Item picked)
    {
        if (picked.Kind == Kind.Biome)
        {
            biomeId = picked.Asset;
            biomeSize = Math.Clamp(picked.Size, 1, 1200);
            SetTool(Tool.Biome);
            opacity = picked.Opacity;
            ToolPanel();
            return;
        }
        if (!PaletteAllows(picked.Asset)) return;
        if (currentTool == Tool.Biome)
        {
            paintSurface = paintBelow = true;
            SetTool(Tool.Paint);
        }
        if (picked.NaturalEdge.HasValue)
        {
            naturalEdge = picked.NaturalEdge.Value;
            soft = picked.Softness;
        }
        textureScale = picked.TextureScale; textureOffset = picked.TextureOffset;
        texture = picked.Asset; ink = picked.Color; angle = Math.Clamp(picked.Angle % 360, -180, 180); clip = picked.Clip; ToolPanel();
    }
}
