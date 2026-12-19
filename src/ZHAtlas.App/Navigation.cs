using System.Windows.Shapes;
namespace ZHAtlas.App;

sealed partial class Studio
{
    readonly Rectangle viewFrame = new() { Stroke = Brush("#FBE4FF"), StrokeThickness = 1.4, Fill = Brush("#187650A5") };
    void UpdateNavigator()
    {
        viewFrame.Visibility = Visibility.Collapsed;
        if (home || zoom <= 0 || mini.ActualHeight <= 0 || mini.ActualWidth <= 0) return;
        var a = World(default);
        var b = World(new(viewport.ActualWidth, viewport.ActualHeight));
        var area = new Rect(a.X, a.Y, b.X - a.X, b.Y - a.Y);
        area.Intersect(new Rect(0, 0, Map.Width, Map.Height));
        if (area.IsEmpty || area.Width >= Map.Width && area.Height >= Map.Height) return;
        double s = Math.Min(mini.ActualWidth / Map.Width, mini.ActualHeight / Map.Height);
        viewFrame.Width = Math.Max(1, area.Width * s);
        viewFrame.Height = Math.Max(1, area.Height * s);
        Canvas.SetLeft(viewFrame, (mini.ActualWidth - Map.Width * s) / 2 + area.X * s);
        Canvas.SetTop(viewFrame, (mini.ActualHeight - Map.Height * s) / 2 + area.Y * s);
        viewFrame.Visibility = Visibility.Visible;
    }

    sealed record ObjectRow(Item Item, string Title)
    {
        public override string ToString() => Title;
    }
    void ObjectList() => ObjectList(null);
    void ObjectList(Kind? initial)
    {
        var layer = vm.Layer;
        if (player || layer.Items.Count == 0) return;
        var search = Field();
        var kinds = layer.Items.Select(i => i.Kind).Distinct().Order().ToArray();
        string Label(Kind kind) => ToolName(Enum.Parse<Tool>(kind.ToString()));
        var filter = Choice(kinds.Select(Label).Prepend(L("Tous les types", "All types")), initial.HasValue ? Array.IndexOf(kinds, initial.Value) + 1 : 0);
        var list = new ListBox
        {
            Height = 340,
            Background = Brush(Base),
            Foreground = Brush(Ink),
            BorderBrush = Brush(Edge),
            SelectionMode = SelectionMode.Extended,
            FontSize = 14
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(list, true);
        VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
        var rows = layer.Items.Select((item, index) =>
        {
            string kind = Label(item.Kind);
            string title = item.Kind == Kind.Biome ? BiomeName(item.Asset) : item.Text.Length > 0 ? item.Text.ReplaceLineEndings(" ") : MapRenderer.Textures.Contains(item.Asset) ? TextureTitle(item.Asset) :
                Map.AssetNames.GetValueOrDefault(item.Asset) ?? names.GetValueOrDefault(item.Asset) ?? item.Asset;
            if (title.Length > 75) title = title[..72] + "…";
            string tags = (item.Locked ? "  ▣" : "") + (item.Secret ? "  ◆" : "");
            return new ObjectRow(item, $"{index + 1,3}   {kind}{tags}   {title}    ·    {item.Points[0].X:0}, {item.Points[0].Y:0}");
        }).Reverse().ToArray();
        var total = Txt("", 12, Accent);
        void Apply()
        {
            var result = rows.Where(r => (filter.SelectedIndex <= 0 || r.Item.Kind == kinds[filter.SelectedIndex - 1]) &&
                r.Title.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            list.ItemsSource = result;
            total.Text = $"{result.Length:N0} / {rows.Length:N0}";
            if (result.Length != 0) list.SelectedItem = result.FirstOrDefault(r => vm.Selected.Contains(r.Item.Id)) ?? result[0];
        }
        search.TextChanged += (_, _) => Apply();
        filter.SelectionChanged += (_, _) => Apply();
        Apply();
        var center = Check(L("Centrer la vue sur la sélection", "Center view on selection"), true);
        var content = Col(Txt(layer.Name, 15, Accent, true), filter, Head(L("Recherche", "Search")), search, total, list,
            Txt(L("Ctrl ajoute et Maj étend la sélection. ▣ verrouillé   ◆ secret MJ",
                "Ctrl adds, Shift extends. ▣ locked   ◆ GM-only"), 12, Muted), center);
        Item[] selection = [];
        if (!Dialog(this, L("Objets du calque", "Layer objects"), content, () =>
        {
            selection = list.SelectedItems.Cast<ObjectRow>().Select(r => r.Item).ToArray();
            if (selection.Length == 0) throw new InvalidDataException(L("Choisis un objet.", "Select an object."));
        }, L("Sélectionner", "Select"), 535)) return;
        SetTool(Tool.Select); vm.Select(selection); ToolPanel(); Overlay();
        if (center.IsChecked == true)
        {
            var (a, b) = Session.Bounds(vm.Selection);
            CenterOn(new((a.X + b.X) / 2, (a.Y + b.Y) / 2));
        }
    }
}
