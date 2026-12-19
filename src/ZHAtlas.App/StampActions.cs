namespace ZHAtlas.App;

sealed partial class Studio
{
    bool ExposedStamp(Layer layer, Item stamp, Pt position) =>
        FrameCurrent && MapRenderer.StampExposed(layer, stamp, position, renderer.IsLand(position));

    ContextMenu? StampMenu(Pt position)
    {
        if (home || player || position.X < 0 || position.Y < 0 || position.X >= Map.Width || position.Y >= Map.Height ||
            !vm.Layer.Visible || vm.Layer.Opacity <= 0 ||
            currentTool is not (Tool.Select or Tool.Stamp)) return null;
        var layer = vm.Layer;
        bool Hit(Item i) => i.Kind == Kind.Stamp && i.Opacity > 0 && stampHits.Hit(Map, i, position);
        var stamp = layer.SortY
            ? layer.Items.AsEnumerable().Reverse().Where(Hit).MaxBy(i => i.Points[0].Y)
            : layer.Items.LastOrDefault(Hit);
        if (stamp == null || !ExposedStamp(layer, stamp, position)) return null;
        string label = Map.AssetNames.GetValueOrDefault(stamp.Asset) ?? names.GetValueOrDefault(stamp.Asset) ?? stamp.Asset;
        if (label.Length > 52) label = label[..49] + "…";
        bool Current() => !home && !player && ReferenceEquals(layer, vm.Layer) && ExposedStamp(layer, stamp, position);
        var menu = new ContextMenu { PlacementTarget = viewport, MinWidth = 200 };
        menu.Items.Add(new MenuItem { Header = label, IsEnabled = false });
        var pick = new MenuItem { Header = L("Sélectionner", "Select"), InputGestureText = "V" };
        pick.Click += (_, _) => Safe(() =>
        {
            if (!Current()) return;
            SetTool(Tool.Select); vm.SelectObjects([stamp]); ToolPanel(); Overlay();
        });
        menu.Items.Add(pick);
        var repeat = new MenuItem
        {
            Header = L("Reprendre la pose", "Reuse placement"),
            ToolTip = L("Réutilise le dessin, la taille, le sens, l’opacité et la rotation.", "Reuse the art, scale, flips, opacity and rotation."),
            IsEnabled = !layer.Secret && !WorldAtlas.Restricted(Map, stamp) && AvailableStamp(stamp.Asset)
        };
        repeat.Click += (_, _) => Safe(() =>
        {
            if (!Current() || layer.Secret || WorldAtlas.Restricted(Map, stamp) || !AvailableStamp(stamp.Asset)) return;
            mass = false; variants.Clear(); collection = stampQuery = "";
            this.stamp = stamp.Asset;
            SetTool(Tool.Stamp);
            stampSize = stamp.Size;
            adaptiveStamps = false; stampGround = stamp.Grounding; groundOverride = true;
            angle = (stamp.Angle % 360 + 540) % 360 - 180;
            opacity = stamp.Opacity;
            flipX = stamp.FlipX; flipY = stamp.FlipY;
            shadow = stamp.Shadow; outline = stamp.Outline;
            ToolPanel(); Overlay();
            status.Text = L("Pose reprise · clique pour placer le prochain tampon.", "Placement sampled · click to place the next stamp.");
        });
        menu.Items.Add(repeat);
        var remove = new MenuItem
        {
            Header = stamp.Locked || layer.Locked ? L("Tampon verrouillé", "Stamp locked") :
                L("Supprimer ce tampon", "Delete this stamp"),
            IsEnabled = !stamp.Locked && vm.Writable
        };
        remove.Click += (_, _) => Safe(() =>
        {
            if (!Current() || stamp.Locked || !vm.Writable) return;
            // A context action targets exactly one stamp. Do not delete the
            // previous selection or the other members of a scatter group.
            vm.Selected.Clear(); vm.Selected.Add(stamp.Id);
            vm.Delete(); ToolPanel(); Overlay();
            status.Text = L("Tampon supprimé · Ctrl+Z pour annuler", "Stamp deleted · Ctrl+Z to undo");
        });
        menu.Items.Add(remove);
        return menu;
    }
}
