using System.Globalization;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // Keep the saved type independent of the display language. Imported custom types stay editable.
    static readonly (string Fr, string En)[] LoreTypes =
    [
        ("Ville", "City"), ("Empire", "Empire"), ("Royaume", "Kingdom"), ("État", "State"),
        ("Province", "Province"), ("Race", "Race"), ("Sous-race", "Subrace"), ("Faction", "Faction"),
        ("Religion", "Religion"), ("Personnage", "Character"), ("Organisation", "Organization"),
        ("Ressource naturelle", "Natural resource"), ("Relation diplomatique", "Diplomatic relation"),
        ("Alliance", "Alliance"), ("Guerre", "War"), ("Route commerciale", "Trade route"),
        ("Événement historique", "Historical event"), ("Lieu", "Location")
    ];

    static string LoreType(string value)
    {
        foreach (var (fr, en) in LoreTypes)
            if (value == fr || value == en) return L(fr, en);
        return value;
    }

    bool EditLore(Window owner, Pt point, int index)
    {
        if (player) return false;
        var original = index < 0 ? null : Map.World[index];
        var name = Field(original?.Name ?? "", 512);
        name.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
        var types = LoreTypes.ToList();
        int chosen = original == null ? 0 : types.FindIndex(t => original.Type == t.Fr || original.Type == t.En);
        if (chosen < 0 && original != null)
        {
            chosen = types.Count;
            types.Add((original.Type, original.Type));
        }
        var kind = Choice(types.Select(t => L(t.Fr, t.En)), chosen);
        var year = Field((original?.Year ?? Map.Campaign.Year ?? 0).ToString(), 11);
        var x = Field(point.X.ToString(CultureInfo.CurrentCulture), 24);
        var y = Field(point.Y.ToString(CultureInfo.CurrentCulture), 24);
        year.Width = x.Width = y.Width = 139;
        var notes = Field(original?.Notes ?? "", 65536);
        notes.AcceptsReturn = true;
        notes.TextWrapping = TextWrapping.Wrap;
        notes.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        notes.Height = 150;
        var secret = Check(L("Réserver cette fiche au maître du jeu", "Keep this record GM-only"), original?.Secret ?? false);
        var fields = Col(
            Head(L("Nom", "Name")), name,
            Head(L("Catégorie", "Category")), kind,
            Row(Col(Head(L("Année", "Year")), year), Col(Head("X"), x), Col(Head("Y"), y)),
            Head(L("Notes et histoire", "Notes and history")), notes, secret,
            Txt(L("Les fiches privées restent dans le fichier du projet. Partage uniquement un export joueur.",
                "Private records remain in the project file. Share only a player export."), 12, Muted));

        static float Coordinate(TextBox input, int limit, float? previous)
        {
            if (float.TryParse(input.Text.Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var value) && (value >= 0 && value <= limit || value == previous))
                return value;
            throw new InvalidDataException(L($"Coordonnée attendue entre 0 et {limit}.",
                $"Expected a coordinate between 0 and {limit}."));
        }

        string title = original == null ? L("Nouvelle fiche", "New record") : L("Modifier la fiche", "Edit record");
        return Dialog(owner, title, fields, () =>
        {
            var position = new Pt(Coordinate(x, Map.Width, original?.Position.X),
                Coordinate(y, Map.Height, original?.Position.Y));
            var entry = new Lore(types[kind.SelectedIndex].Fr, Nonempty(name), notes.Text, position,
                secret.IsChecked == true, Number(year, int.MinValue, int.MaxValue));
            if (entry == original) return;
            vm.Edit(() =>
            {
                if (original == null) Map.World.Add(entry);
                else Map.World[index] = entry;
            });
        }, L("Enregistrer", "Save"), 510);
    }

    void WorldDialog(Pt? position = null)
    {
        // Resolve indices before filtering to avoid editing a namesake or a hidden GM record.
        var origin = position ?? new Pt(Map.Width / 2f, Map.Height / 2f);
        IEnumerable<int> VisibleRecords() => Enumerable.Range(0, Map.World.Count)
            .Where(i => !player || WorldAtlas.Visible(Map, i, true));
        int selected = position == null ? -1 : VisibleRecords()
            .Where(i => origin.Distance(Map.World[i].Position) * zoom <= 10)
            .OrderBy(i => origin.Distance(Map.World[i].Position)).FirstOrDefault(-1);
        if (position != null && selected == -1 && !player)
        {
            EditLore(this, origin, -1);
            return;
        }
        var window = new Window
        {
            Owner = this,
            Title = L("Univers", "World") + " · " + Map.Name,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(860, SystemParameters.WorkArea.Width - 24),
            Height = Math.Min(600, SystemParameters.WorkArea.Height - 24),
            MinWidth = 620,
            MinHeight = 390,
            Background = Brush(Bar)
        };
        var search = Field();
        var order = Choice([L("Chronologie", "Timeline"), L("Par nom", "By name"),
            L("Par catégorie", "By category")], 0);
        var list = new ListBox
        {
            Background = Brush(Base),
            Foreground = Brush(Ink),
            BorderBrush = Brush(Edge),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new(2)
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        var details = Col();
        var detailActions = Row();
        var close = Btn(L("Fermer", "Close"), window.Close);
        close.IsCancel = true;

        void ShowDetails()
        {
            details.Children.Clear();
            detailActions.Children.Clear();
            if (list.SelectedItem is not ListBoxItem { Tag: int index })
            {
                details.Add(Txt(L("Aucune fiche à afficher.", "No records to display."), 16, Muted));
                return;
            }
            var entry = Map.World[index];
            string place = $"X {entry.Position.X:0.##}   ·   Y {entry.Position.Y:0.##}";
            details.Add(Head(LoreType(entry.Type) + "   /   " + L("An ", "Year ") + entry.Year),
                Txt(entry.Name, 24, Ink, true), Txt(place, 12, Muted));
            if (entry.Secret) details.Add(Txt(L("Maître du jeu", "GM only"), 12, "#FFB39C", true));
            details.Add(Head(L("Notes et histoire", "Notes and history")),
                Txt(string.IsNullOrWhiteSpace(entry.Notes) ? "—" : entry.Notes, 14));
            var links = WorldAtlas.Relations(Map, player).Where(r => r.From == index || r.To == index).ToList();
            if (links.Count > 0)
            {
                details.Add(Head(L("Relations actives", "Active relationships")));
                foreach (var r in links)
                    details.Add(Txt(TreatyTitle(r), 13, Accent));
            }
            detailActions.Add(Btn(L("Centrer", "Locate"), () =>
            {
                window.Close();
                SetTool(Tool.Lore);
                CenterOn(entry.Position);
            }));
            if (player) return;
            detailActions.Add(
                Btn(L("Modifier", "Edit"), () =>
                {
                    if (!EditLore(window, entry.Position, index)) return;
                    search.Clear();
                    Populate(index);
                }, true),
                Btn(L("Supprimer", "Delete"), () =>
                {
                    var prompt = L($"Supprimer « {entry.Name} », ses territoires et ses relations ?",
                        $"Delete “{entry.Name}”, its territories and its relationships?");
                    if (MessageBox.Show(window, prompt, window.Title, MessageBoxButton.YesNo,
                        MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    vm.Edit(() => WorldAtlas.DeleteRecord(Map, index));
                    Populate(-1);
                }));
        }

        void Populate(int retain)
        {
            list.Items.Clear();
            var matches = VisibleRecords().Where(i =>
            {
                var entry = Map.World[i];
                return $"{entry.Name} {entry.Year} {LoreType(entry.Type)} {entry.Notes}"
                    .Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase);
            });
            var sorted = order.SelectedIndex switch
            {
                1 => matches.OrderBy(i => Map.World[i].Name),
                2 => matches.OrderBy(i => LoreType(Map.World[i].Type)).ThenBy(i => Map.World[i].Name),
                _ => matches.OrderBy(i => Map.World[i].Year).ThenBy(i => Map.World[i].Name)
            };
            int cursor = 0;
            foreach (int i in sorted)
            {
                var entry = Map.World[i];
                if (i == retain) cursor = list.Items.Count;
                var header = Txt(entry.Name, 14, Ink, true);
                header.TextWrapping = TextWrapping.NoWrap;
                header.TextTrimming = TextTrimming.CharacterEllipsis;
                string meta = $"{entry.Year}   ·   {LoreType(entry.Type)}";
                if (entry.Secret) meta += L("   ·   MJ", "   ·   GM");
                list.Items.Add(new ListBoxItem
                {
                    Tag = i,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new(6, 3, 6, 3),
                    Content = Col(header, Txt(meta, 12, entry.Secret ? "#FFB39C" : Accent))
                });
            }
            if (list.Items.Count > 0)
            {
                list.SelectedIndex = cursor;
                list.ScrollIntoView(list.SelectedItem);
            }
            else ShowDetails();
        }
        search.TextChanged += (_, _) => Populate(-1);
        order.SelectionChanged += (_, _) => Populate(list.SelectedItem is ListBoxItem { Tag: int i } ? i : -1);
        list.SelectionChanged += (_, _) => ShowDetails();
        var top = Row();
        if (player) top.Add(Txt(L("Vue joueur", "Player view"), 13, Accent));
        else top.Add(Btn(L("+ Nouvelle fiche", "+ New record"), () =>
        {
            if (!EditLore(window, origin, -1)) return;
            search.Clear();
            Populate(Map.World.Count - 1);
        }, true));
        if (!player)
            top.Add(Btn(L("Relations et zones", "Relations and areas"), () =>
            {
                CampaignDialog(window);
                ShowDetails();
            }));
        top.Add(Btn(L("Cartes thématiques", "Thematic maps"), () =>
        {
            window.Close();
            SetTool(Tool.Lore);
        }));
        top.Add(close);
        var left = Docked(Col(Head(L("Rechercher", "Search")), search, order).DockAt(Dock.Top), list);
        left.Width = 272;
        var right = Box(Docked(detailActions.DockAt(Dock.Bottom), Scroll(details)), PanelBg, 14, 7);
        right.Margin = new(12, 14, 0, 2);
        window.Content = Box(Docked(
            Docked(top.DockAt(Dock.Right), Txt(L("Univers", "World"), 22, Ink, true)).DockAt(Dock.Top),
            left.DockAt(Dock.Left), right), Bar, 18);
        Populate(selected);
        window.ShowDialog();
    }
}
