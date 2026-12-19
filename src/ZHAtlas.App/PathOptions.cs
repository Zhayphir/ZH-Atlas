namespace ZHAtlas.App;

sealed partial class Studio
{
    void EditWidths(Item item)
    {
        if (!CanDraw()) return;
        var values = (item.Pressure ?? Enumerable.Repeat(1f, item.Points.Length).ToArray()).ToArray();
        var width = Range(values[0] * 100, 1, 100);
        int current = 0;
        var index = Choice(item.Points.Select((p, i) => $"{i + 1}   ·   X {p.X:0}    Y {p.Y:0}"), 0, i =>
        {
            current = i;
            width.Value = values[i] * 100;
        });
        var summary = Txt("", 12, Accent);
        void Display()
        {
            summary.Text = $"{values[current] * item.Size:0.##} px   /   {item.Size:0.##} px";
        }
        var field = ScaleField(L("Largeur au nœud %", "Width at node %"), width, v => { values[current] = (float)v / 100; Display(); });
        void Ramp(float a, float b)
        {
            for (int i = 0; i < values.Length; i++) values[i] = a + (b - a) * i / (values.Length - 1);
            width.Value = values[current] * 100; Display();
        }
        Display();
        var controls = Col(Head(L("Nœud", "Node")), index, field, summary,
            Row(Btn(L("Source → mer", "Source → sea"), () => Ramp(.12f, 1)), Btn(L("Mer → source", "Sea → source"), () => Ramp(1, .12f))),
            Btn(L("Largeur constante", "Uniform width"), () => Ramp(1, 1)),
            Txt(L("Les pourcentages s’appliquent à la taille du trait. Le mode pointillé suspend le profil.",
                "Values are relative to line size. Dashed mode temporarily disables the profile."), 12, Muted));
        if (Dialog(this, L("Profil de largeur", "Width profile"), controls, () => { }))
            vm.Transform(i => i.Id == item.Id ? i with { Pressure = values.All(v => v == 1) ? null : values } : i);
    }

    void RepeatStamp(Item item)
    {
        if (!CanDraw()) return;
        if (!StampReady()) return;
        string title = Map.AssetNames.GetValueOrDefault(stamp) ?? names.GetValueOrDefault(stamp) ?? stamp;
        var sizeInput = Range(stampSize, 1, 1000);
        var spacingInput = Range(stampSize, 1, 2400);
        var rotation = Range(0, -180, 180);
        var orient = Check(L("Suivre la tangente", "Follow tangent"), true);
        var form = Col(Head(L("Tampon actif", "Active stamp")), Txt(title, 16, Accent),
            Txt(L("Pour le changer, choisis un tampon dans la bibliothèque puis sélectionne à nouveau le tracé.",
                "To change it, pick a stamp in the library and reselect this path."), 12, Muted),
            ScaleField(L("Largeur en px", "Width in px"), sizeInput), ScaleField(L("Espacement en px", "Spacing in px"), spacingInput),
            ScaleField(L("Rotation °", "Angle °"), rotation), orient);
        Item[] batch = [];
        if (!Dialog(this, L("Répéter sur le tracé", "Repeat along path"), form, () =>
        {
            var sample = new Item { Kind = Kind.Stamp, Asset = stamp, Grounding = GroundFor(stamp), Size = (float)sizeInput.Value, Angle = (float)rotation.Value };
            batch = PathStamps.Place(vm.Independent(item), sample, (float)spacingInput.Value, orient.IsChecked == true).Select(Anchor).ToArray();
            if (batch.Length == 0) throw new InvalidDataException(L("Tracé vide.", "Empty path."));
        })) return;
        vm.Edit(() => { vm.Layer.Items.AddRange(batch); vm.Select(batch); });
    }
}
