namespace ZHAtlas.App;

sealed partial class Studio
{
    void ActivateLayer(int index)
    {
        vm.Current = index;
        if (division != null) CancelDivision();
        vm.Selected.Clear();
        CancelGesture();
    }

    void SelectLayerAt(int index)
    {
        if (changingLayerPanel || player || home || index == vm.Current || index < 0 || index >= Map.Layers.Count) return;
        CancelLayerMix(true);
        ActivateLayer(index);
        LayerPanel();
        ToolPanel();
        Overlay();
        if (currentTool is Tool.Paint or Tool.Erase) UpdatePaintTarget();
    }

    void ReorderLayer(int from, int to)
    {
        if (player || from == to || from < 0 || to < 0 || from >= Map.Layers.Count || to >= Map.Layers.Count) return;
        vm.Edit(() =>
        {
            var layer = Map.Layers[from];
            Map.Layers.RemoveAt(from);
            Map.Layers.Insert(to, layer);
            ActivateLayer(to);
        });
    }

    void AddLayer()
    {
        if (player || Ask(this, L("Calque", "Layer"), L("Calque ", "Layer ") + (Map.Layers.Count + 1)) is not { } name) return;
        vm.Edit(() =>
        {
            var layer = new Layer { Name = name, Folder = vm.Layer.Folder };
            Map.Layers.Insert(vm.Current + 1, layer);
            ActivateLayer(vm.Current + 1);
        });
    }

    void DuplicateLayer()
    {
        if (player) return;
        vm.Edit(() =>
        {
            var source = vm.Layer;
            var copy = source with
            {
                Id = Guid.NewGuid(),
                Name = source.Name[..Math.Min(250, source.Name.Length)] + " (2)",
                Ground = source.Ground.Select(i => vm.Independent(i) with { Id = Guid.NewGuid(), Group = null }).ToList(),
                Items = source.Items.Select(i => vm.Independent(i) with { Id = Guid.NewGuid() }).ToList()
            };
            Map.Layers.Insert(vm.Current + 1, copy);
            ActivateLayer(vm.Current + 1);
        });
    }

    void DeleteLayer()
    {
        var current = vm.Layer;
        if (player || current.Locked || Map.Layers.Count < 2 ||
            MessageBox.Show(this, L("Supprimer ", "Delete ") + current.Name + " ?", "ZH Atlas",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        int index = vm.Current;
        vm.Edit(() =>
        {
            vm.DetachAffectedRegions(current.Items);
            Map.Layers.RemoveAt(index);
            ActivateLayer(Math.Max(0, index - 1));
        });
    }

    void RenameLayer(Layer layer)
    {
        if (!player && Ask(this, L("Nom du calque", "Layer name"), layer.Name) is { } value && value != layer.Name)
            vm.Edit(() => layer.Name = value);
    }

    void MergeLayer(int index)
    {
        if (player || index <= 0 || vm.Current != index) return;
        var current = vm.Layer;
        var lower = Map.Layers[index - 1];
        if (current.Locked || lower.Locked) return;
        if (Adjusted(current) || Adjusted(lower) || current.Folder != lower.Folder)
        {
            status.Text = L("Fusion dans un même dossier sans réglage de couleur.",
                "Merge layers in the same folder without tone adjustments.");
            return;
        }
        if (HasMask(current) || HasMask(lower) || current.Clip != ZHAtlas.Core.Clip.None || lower.Clip != ZHAtlas.Core.Clip.None)
        {
            status.Text = L("Fusion indisponible avec masque ou écrêtage.", "Cannot merge masked or clipped layers.");
            return;
        }
        if (current.Secret != lower.Secret || !current.Visible || !lower.Visible || current.Opacity != 1 || lower.Opacity != 1 ||
            current.Blend != Blend.Normal || lower.Blend != Blend.Normal || current.Items.Any(i => i.Kind == Kind.Erase) ||
            lower.SortY || current.SortY)
        {
            status.Text = L("Calques normaux, visibles, sans tri ni gomme et de même confidentialité requis.",
                "Use visible normal layers without sorting or erasing and with matching privacy.");
            return;
        }
        // Each journal erases only its own paint. Concatenating an upper
        // eraser after a lower wash would cut through the lower wash too.
        if (lower.Ground.Count != 0 && current.Ground.Any(i => i.Kind == Kind.Erase))
        {
            status.Text = L("Fusion impossible. La gomme du sol affecterait aussi les textures et biomes du calque inférieur.",
                "Cannot merge. The ground eraser could affect textures and biomes on the lower layer.");
            return;
        }
        if (vm.WouldJoinBiomes(lower, current))
        {
            status.Text = L("Fusion impossible. Les biomes des deux calques pourraient se rejoindre et modifier leurs lisières.",
                "Cannot merge. Biomes from both layers could join and change their edges.");
            return;
        }
        vm.Edit(() =>
        {
            lower.Ground.AddRange(current.Ground);
            lower.Items.AddRange(current.Items);
            Map.Layers.RemoveAt(index);
            ActivateLayer(index - 1);
        });
    }

    void ClearLayerGround(Layer layer)
    {
        if (home || player || !ReferenceEquals(layer, vm.Layer) || !vm.Writable || layer.Ground.Count == 0) return;
        if (layer.Ground.Any(i => i.Locked))
        {
            status.Text = L("La peinture du sol contient un trait verrouillé.", "Ground paint includes a locked stroke.");
            return;
        }
        string message = L($"Effacer les textures et les biomes peints au sol de « {layer.Name} » ? Les terres, les océans et les objets resteront en place. Ctrl+Z annule.",
            $"Clear ground textures and biomes from “{layer.Name}”? Land, water and objects will stay in place. Undo with Ctrl+Z.");
        if (MessageBox.Show(this, message, "ZH Atlas", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes)
            ClearConfirmedGround(layer);
    }

    void ClearConfirmedGround(Layer layer)
    {
        if (home || player || !ReferenceEquals(layer, vm.Layer) || !vm.Writable ||
            layer.Ground.Count == 0 || layer.Ground.Any(i => i.Locked)) return;
        vm.Edit(layer.Ground.Clear);
        ToolPanel();
        status.Text = L("Peinture du sol effacée. Ctrl+Z pour annuler.", "Ground paint cleared. Undo with Ctrl+Z.");
    }

    void ExtendedLayerSettings(Layer current, int index)
    {
        var name = LayerLabel(current.Name, 15, Accent, true);
        name.ToolTip = current.Name;
        var select = Btn(L("Tout sélectionner", "Select layer"), () =>
        {
            SetTool(Tool.Select);
            vm.SelectObjects(current.Items);
            ToolPanel();
            Overlay();
        });
        select.IsEnabled = current.Items.Any(Session.IsCanvasObject);
        layerOptions.Add(name,
            Check(L("Tri vertical", "Sort by Y"), current.SortY, v => vm.Edit(() => current.SortY = v)),
            Check(L("Secret MJ", "GM only"), current.Secret, v => vm.Edit(() => current.Secret = v)),
            select,
            Btn(L("Réglages de couleur…", "Color adjustments…"), () => LayerTone(current)));
        if (current.Ground.Count > 0)
        {
            var clear = LayerAction(L("Effacer la peinture du sol…", "Clear ground paint…"),
                () => ClearLayerGround(current), "LayerClearGround");
            clear.IsEnabled = vm.Writable;
            layerOptions.Add(Head(L("Sol peint", "Painted ground")), Txt(L(
                "Sous les objets, textures et biomes suivent l’opacité et l’écrêtage du calque. Masques et modes de fusion n’agissent pas sur le sol.",
                "Textures and biomes stay below objects and follow layer opacity and clipping. Masks and blend modes leave the ground unchanged."), 12, Muted), clear);
        }
        MaskPanel(layerOptions, current);
        if (index > 0 && !current.Locked && !Map.Layers[index - 1].Locked)
            layerOptions.Add(Btn(L("Fusionner vers le bas", "Merge down"), () => MergeLayer(index)));
    }
}
