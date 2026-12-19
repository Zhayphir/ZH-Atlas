namespace ZHAtlas.App;

sealed partial class Studio
{
    string? folderView;
    Layer? tonePreview;
    static bool Adjusted(Layer layer) => layer.Brightness != 1 || layer.Saturation != 1 || layer.Sepia != 0;

    void LayerTone(Layer layer)
    {
        CancelLayerMix(true);
        var sat = Range(100 * layer.Saturation, 0, 300);
        var lum = Range(100 * layer.Brightness, 0, 300);
        var sep = Range(100 * layer.Sepia, 0, 100);
        Layer Read() => layer with { Saturation = (float)sat.Value / 100, Brightness = (float)lum.Value / 100, Sepia = (float)sep.Value / 100 };
        void Preview(double v) { tonePreview = Read(); Render(); }
        var form = Col(Txt(layer.Name, 14, Accent, true), ScaleField("Saturation %", sat, Preview),
            ScaleField(L("Luminosité %", "Brightness %"), lum, Preview), ScaleField(L("Sépia %", "Sepia %"), sep, Preview),
            Btn(L("Réinitialiser", "Reset"), () => { sat.Value = lum.Value = 100; sep.Value = 0; }),
            Txt(L("Les réglages affectent les objets de ce calque. Le terrain reste commun à la carte.",
                "Adjustments apply to layer objects. The map shares one terrain."), 12, Muted));
        try
        {
            if (!Dialog(this, L("Réglages du calque", "Layer adjustments"), form, () => { })) return;
            var replacement = Read();
            if (layer == replacement) return;
            tonePreview = null;
            vm.Edit(() => Map.Layers[vm.Current] = replacement);
        }
        finally
        {
            if (tonePreview != null) { tonePreview = null; Render(); }
        }
    }
    string[] FolderNames() => Map.Layers.Select(l => l.Folder).Where(f => f.Length > 0).Distinct().Order().ToArray();
    void AssignFolder(Layer layer)
    {
        var names = FolderNames();
        var name = Field(layer.Folder, 128);
        var pick = Choice([L("Sans dossier", "Unfiled"), .. names], Array.IndexOf(names, layer.Folder) + 1,
            i => name.Text = i <= 0 ? "" : names[i - 1]);
        var form = Col(Head(L("Dossier existant", "Existing folder")), pick, Head(L("Dossier du calque", "Layer folder")), name,
            Txt(L("Saisis un nouveau nom ou vide le champ pour retirer ce calque du dossier. L’ordre de dessin est conservé.",
            "Enter a new name or clear the field to unfile this layer. Drawing order is preserved."), 12, Muted));
        if (Dialog(this, L("Classer le calque", "Organize layer"), form, () => { }) && layer.Folder != name.Text.Trim())
        {
            folderView = null;
            vm.Edit(() => layer.Folder = name.Text.Trim());
        }
    }
    void LayerFolders(Layer layer)
    {
        var names = FolderNames();
        if (names.Length == 0) { folderView = null; return; }
        if (folderView != null && folderView != layer.Folder) folderView = null;
        var values = Map.Layers.Any(l => l.Folder.Length == 0) ? new[] { "" }.Concat(names).ToArray() : names;
        var titles = values.Select(v => v.Length == 0 ? L("Sans dossier", "Unfiled") : v).Prepend(L("Tous les dossiers", "All folders")).ToArray();
        layers.Add(Choice(titles, Array.IndexOf(values, folderView) + 1, i =>
        {
            folderView = i <= 0 ? null : values[i - 1];
            if (folderView != null) vm.Current = Map.Layers.FindLastIndex(l => l.Folder == folderView);
            vm.Selected.Clear(); CancelGesture(); LayerPanel(); ToolPanel();
        }));
        if (string.IsNullOrEmpty(folderView)) return;
        var group = Map.Layers.Where(l => l.Folder == folderView).ToArray();
        bool visible = group.Any(l => l.Visible), locked = group.All(l => l.Locked);
        layers.Add(Row(IconBtn(visible ? "E7B3" : "ED1A", L("Visibilité du dossier", "Folder visibility"),
            () => vm.Edit(() => { foreach (var l in group) l.Visible = !visible; })),
            IconBtn(locked ? "E72E" : "E785", L("Verrouiller le dossier", "Folder lock"),
            () => vm.Edit(() => { foreach (var l in group) l.Locked = !locked; })),
            Btn(L("Renommer", "Rename"), () =>
            {
                var newName = Ask(this, L("Dossier", "Folder"), folderView!, 128);
                if (newName != null) vm.Edit(() => { foreach (var l in group) l.Folder = newName; folderView = newName; });
            })));
    }
}
