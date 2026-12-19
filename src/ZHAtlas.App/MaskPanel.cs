namespace ZHAtlas.App;

sealed partial class Studio
{
    static bool IsMask(Item item) => item.Kind is Kind.MaskHide or Kind.MaskReveal;
    static bool HasMask(Layer layer) => layer.Items.Any(IsMask);

    void MaskPanel(Panel panel, Layer layer)
    {
        panel.Add(Head(L("Écrêtage du calque", "Layer clipping")),
            Choice(L("Partout|Sur terre|Sur l’eau", "Everywhere|On land|On water").Split('|'),
                (int)layer.Clip, i => vm.Edit(() => layer.Clip = (Clip)i)),
            Head(L("Masque", "Mask")),
            Row(Btn(L("Masquer", "Hide"), () => SetTool(Tool.MaskHide)),
                Btn(L("Révéler", "Reveal"), () => SetTool(Tool.MaskReveal))));
        if (!HasMask(layer)) return;
        void Set(Action a)
        {
            vm.Edit(a);
            if (currentTool is Tool.MaskHide or Tool.MaskReveal) ToolPanel();
        }
        panel.Add(Row(Check(L("Actif", "On"), layer.MaskEnabled, v => Set(() => layer.MaskEnabled = v)),
            Check(L("Inverser", "Invert"), layer.MaskInverted, v => Set(() => layer.MaskInverted = v))),
            Btn(L("Sélectionner le masque", "Select mask"), () =>
            {
                SetTool(Tool.Select);
                vm.Select(layer.Items.Where(IsMask));
                Overlay(); ToolPanel();
            }),
            Btn(L("Retirer le masque", "Remove mask"), () =>
            {
                if (!CanDraw()) return;
                if (layer.Items.Any(i => IsMask(i) && i.Locked)) { status.Text = L("Masque verrouillé", "Mask locked"); return; }
                Set(() => { layer.Items.RemoveAll(IsMask); layer.MaskInverted = false; layer.MaskEnabled = true; vm.Selected.Clear(); });
            }));
    }
}
