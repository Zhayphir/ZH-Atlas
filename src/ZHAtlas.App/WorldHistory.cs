namespace ZHAtlas.App;

sealed partial class Studio
{
    IEnumerable<string> EntityChoices() => Map.World.Select((entry, i) =>
        $"{i + 1}    {entry.Name}   ·   {LoreType(entry.Type)}" + (entry.Secret ? L("   ·   MJ", "   ·   GM") : ""));

    bool EditTerritory(Window owner, Item? region, int index = -1)
    {
        if (player || Map.World.Count == 0) return false;
        var original = index >= 0 ? Map.Campaign.Territories[index] : null;
        var account = Choice(EntityChoices(), original?.Owner ?? 0);
        var selected = original?.Theme ?? Map.Campaign.Theme;
        if (selected == AtlasTheme.Geography) selected = AtlasTheme.Politics;
        var theme = Choice(Enum.GetValues<AtlasTheme>().Skip(1).Select(ThemeName), (int)selected - 1);
        var date = Field((original?.Year ?? Map.Campaign.Year ?? Map.World[account.SelectedIndex].Year).ToString(), 11);
        var color = Field(original?.Color ?? region!.Color, 7);
        var secret = Check(L("Territoire secret du MJ", "GM-only territory"),
            original?.Secret ?? (WorldAtlas.Restricted(Map, region!) || vm.Layer.Secret));
        var form = Col(Head(L("Fiche associée", "Linked record")), account,
            Head(L("Carte thématique", "Thematic map")), theme,
            Head(L("À partir de l’année", "Starting year")), date,
            Head(L("Couleur", "Color")), SharedColorField(color, "History"), secret,
            Txt(L("Les zones de même année se cumulent. Une année plus récente remplace l’ensemble précédent de cette fiche pour ce thème.",
                  "Areas from the same year combine. A later year replaces the previous set for this record and theme."), 12, Muted),
            Txt(L("La fiche doit exister à la date choisie. Une fiche privée masque aussi ses zones.",
                  "The record must exist by this year. Private records also hide their areas."), 12, Muted));
        return Dialog(owner, L("Territoire daté", "Dated territory"), form, () =>
        {
            int start = Number(date, int.MinValue, int.MaxValue);
            if (start < Map.World[account.SelectedIndex].Year)
                throw new InvalidDataException(L("La fiche n’existe pas encore à cette date.", "This record starts later."));
            var shape = new Territory(account.SelectedIndex, (AtlasTheme)(theme.SelectedIndex + 1),
                start, Hex(color), original?.Points ?? [.. region!.Points], secret.IsChecked == true,
                original?.LandOnly ?? (region!.Clip == ZHAtlas.Core.Clip.Land));
            vm.Edit(() =>
            {
                if (original == null)
                {
                    Map.Campaign.Territories.Add(shape);
                    RemoveRegion(region!);
                }
                else Map.Campaign.Territories[index] = shape;
                Map.Campaign.Theme = shape.Theme;
                Map.Campaign.Year = shape.Year;
            });
        }, L("Appliquer", "Apply"), 490);
    }

    bool EditTreaty(Window owner, int index)
    {
        if (player || Map.World.Count < 2) return false;
        var original = index < 0 ? null : Map.Campaign.Relations[index];
        var a = Choice(EntityChoices(), original?.From ?? 0);
        var b = Choice(EntityChoices(), original?.To ?? 1);
        var kind = Choice(Enum.GetValues<TreatyKind>().Select(RelationName), (int)(original?.Kind ?? TreatyKind.Alliance));
        int earliest = Math.Max(Map.World[a.SelectedIndex].Year, Map.World[b.SelectedIndex].Year);
        var from = Field((original?.Year ?? Math.Max(Map.Campaign.Year ?? earliest, earliest)).ToString(), 11);
        var until = Field(original?.Until?.ToString() ?? "", 11);
        var secret = Check(L("Relation secrète du MJ", "GM-only relationship"), original?.Secret == true);
        var fields = Col(Head(L("Première fiche", "First record")), a,
            Head(L("Relation", "Relationship")), kind, Head(L("Seconde fiche", "Second record")), b,
            Txt(L("La première fiche désigne le vassal ou le lieu rattaché.", "The first record is the vassal or dependent place."), 12, Muted),
            Head(L("Début", "Start year")), from, Head(L("Fin incluse, facultative", "End year, inclusive and optional")), until,
            secret, Txt(L("Une fiche privée ou cachée dans le brouillard masque aussi ses relations.",
                "Private records and records hidden by fog also hide their relationships."), 12, Muted));
        return Dialog(owner, L("Relation diplomatique", "Diplomatic relationship"), fields, () =>
        {
            if (a.SelectedIndex == b.SelectedIndex)
                throw new InvalidDataException(L("Choisis deux fiches différentes.", "Choose two different records."));
            int min = Math.Max(Map.World[a.SelectedIndex].Year, Map.World[b.SelectedIndex].Year);
            int start = Number(from, min, int.MaxValue);
            int? end = string.IsNullOrWhiteSpace(until.Text) ? null : Number(until, start, int.MaxValue);
            Treaty treaty = new(a.SelectedIndex, b.SelectedIndex, (TreatyKind)kind.SelectedIndex, start, end, secret.IsChecked == true);
            vm.Edit(() =>
            {
                if (original == null) Map.Campaign.Relations.Add(treaty);
                else Map.Campaign.Relations[index] = treaty;
                Map.Campaign.Theme = AtlasTheme.Diplomacy;
                Map.Campaign.Year = start;
            });
        }, L("Enregistrer", "Save"), 490);
    }

    void CampaignDialog(Window owner)
    {
        if (player) return;
        var window = new Window
        {
            Owner = owner,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Title = L("Relations et territoires", "Relationships and territories"),
            Width = Math.Min(710, SystemParameters.WorkArea.Width - 28),
            Height = Math.Min(580, SystemParameters.WorkArea.Height - 28),
            MinWidth = 420,
            MinHeight = 340,
            Background = Brush(Bar)
        };
        var rows = Col();
        var close = Btn(L("Fermer", "Close"), window.Close);
        close.IsCancel = true;
        var page = Choice([L("Relations", "Relationships"), L("Territoires", "Territories"),
            L("Brouillard de guerre", "Fog of war")], 0);
        var hint = Txt("", 13, Muted);
        Button add = null!;
        add = Btn(L("+ Relation", "+ Relationship"), () =>
        {
            if (EditTreaty(window, -1)) Populate();
        }, true);
        void Remove(Action action)
        {
            if (MessageBox.Show(window, L("Supprimer cette entrée ?", "Remove this entry?"), window.Title,
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            vm.Edit(action);
            Populate();
        }
        void AddRow(string description, string color, Action edit, Action remove, string? caption = null)
        {
            var actions = Row(Btn(caption ?? L("Modifier", "Edit"), edit),
                Btn(L("Supprimer", "Delete"), () => Remove(remove)));
            var row = Box(Docked(actions.DockAt(Dock.Right), Txt("●", 17, color).DockAt(Dock.Left),
                Txt(description, 13)), PanelBg, 9, 6);
            row.Margin = new(0, 2, 0, 4);
            rows.Add(row);
        }
        void Populate()
        {
            rows.Children.Clear();
            add.Visibility = page.SelectedIndex == 0 && Map.World.Count >= 2 ? Visibility.Visible : Visibility.Collapsed;
            switch (page.SelectedIndex)
            {
                case 0:
                    hint.Text = Map.World.Count < 2
                        ? L("Crée d’abord deux fiches dans l’univers.", "Create two world records first.")
                        : L("La carte diplomatique relie les fiches aux dates choisies.", "The diplomatic map connects records at the chosen dates.");
                    foreach (var (r, i) in Map.Campaign.Relations.Select((r, i) => (r, i)).OrderBy(t => t.r.Year))
                        AddRow(TreatyTitle(r), WorldAtlas.TreatyColor(r.Kind),
                            () => { if (EditTreaty(window, i)) Populate(); }, () => Map.Campaign.Relations.RemoveAt(i));
                    break;
                case 1:
                    hint.Text = L("Sélectionne une région dessinée sur la carte pour créer un territoire daté.",
                        "Select a drawn region on the map to create a dated territory.");
                    foreach (var (t, i) in Map.Campaign.Territories.Select((t, i) => (t, i)).OrderBy(x => x.t.Year))
                    {
                        string title = $"{t.Year}   ·   {Map.World[t.Owner].Name}   ·   {ThemeName(t.Theme)}";
                        if (t.Secret || Map.World[t.Owner].Secret) title += L("   ·   MJ", "   ·   GM");
                        AddRow(title, t.Color, () => { if (EditTerritory(window, null, i)) Populate(); },
                            () => Map.Campaign.Territories.RemoveAt(i));
                    }
                    break;
                case 2:
                    hint.Text = L("Supprimer une zone révèle son contenu. Les objets et fiches secrets restent privés.",
                        "Removing a zone reveals its contents. GM-only items and records stay private.");
                    foreach (var (fog, i) in Map.Campaign.Fog.Select((fog, i) => (fog, i)))
                    {
                        var center = new Pt(fog.Points.Average(p => p.X), fog.Points.Average(p => p.Y));
                        AddRow($"#{i + 1}   ·   X {center.X:0}   ·   Y {center.Y:0}", Accent,
                            () =>
                            {
                                window.Close();
                                if (owner != this) owner.Close();
                                SetTool(Tool.Lore);
                                CenterOn(center);
                            }, () => Map.Campaign.Fog.RemoveAt(i), L("Centrer", "Locate"));
                    }
                    break;
            }
            if (rows.Children.Count == 0) rows.Add(Txt(L("Aucune entrée.", "No entries."), 15, Muted));
        }
        page.SelectionChanged += (_, _) => Populate();
        var heading = Docked(Row(add, close).DockAt(Dock.Right), Txt(window.Title, 20, Ink, true));
        window.Content = Box(Docked(Col(heading, page, hint).DockAt(Dock.Top), Scroll(rows)), Bar, 16);
        Populate();
        window.ShowDialog();
    }
}
