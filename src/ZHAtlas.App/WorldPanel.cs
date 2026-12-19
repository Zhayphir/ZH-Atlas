namespace ZHAtlas.App;

sealed partial class Studio
{
    static string ThemeName(AtlasTheme theme) => L(
        "Géographie|Politique|Démographie|Religions|Économie|Armées|Diplomatie|Répartition des races",
        "Geography|Politics|Population|Religions|Economy|Military|Diplomacy|Peoples").Split('|')[(int)theme];

    static string RelationName(TreatyKind kind) => L(
        "Alliance|Guerre|Commerce|Neutralité|Rivalité|Vassalité|Rattachement",
        "Alliance|War|Trade|Neutrality|Rivalry|Vassalage|Jurisdiction").Split('|')[(int)kind];

    string TreatyTitle(Treaty r)
    {
        string years = r.Until.HasValue ? $"{r.Year} – {r.Until}" : $"{r.Year} →";
        string tag = r.Secret ? L(" · MJ", " · GM") : "";
        string symbol = r.Kind is TreatyKind.Vassalage or TreatyKind.Jurisdiction ? " → " : " ↔ ";
        return $"{Map.World[r.From].Name}{symbol}{Map.World[r.To].Name}   ·   {RelationName(r.Kind)}   ·   {years}{tag}";
    }

    void WorldPanel(Panel panel)
    {
        var state = Map.Campaign;
        string latest = L("Époque actuelle", "Present day");
        string date = state.Year is int y ? L("An ", "Year ") + y : latest;
        panel.Add(Btn(L("Fiches de l’univers", "World records"), () => WorldDialog(), true),
            Head(L("Carte thématique", "Thematic map")));
        if (player)
        {
            panel.Add(Txt(ThemeName(state.Theme), 15, Accent, true), Txt(date));
        }
        else
        {
            var themes = Choice(Enum.GetValues<AtlasTheme>().Select(ThemeName), (int)state.Theme, index =>
            {
                if (Map.Campaign.Theme != (AtlasTheme)index) vm.Edit(() => Map.Campaign.Theme = (AtlasTheme)index);
            });
            panel.Add(themes, Head(L("Chronologie", "Timeline")));
            var years = new SortedSet<int>(Map.World.Select(e => e.Year));
            foreach (var territory in state.Territories) years.Add(territory.Year);
            foreach (var r in state.Relations)
            {
                years.Add(r.Year);
                if (r.Until is int until && until < int.MaxValue) years.Add(until + 1);
            }
            if (state.Year is int current) years.Add(current);
            var ticks = years.ToList();
            var caption = Txt(date, 15, Accent, true);
            void ChooseYear(int? value)
            {
                if (Map.Campaign.Year != value) vm.Edit(() => Map.Campaign.Year = value);
            }
            panel.Add(caption);
            if (ticks.Count > 0)
            {
                // One history entry per drag. The label previews the year before release.
                var slider = Range(state.Year is int value ? ticks.IndexOf(value) : ticks.Count, 0, ticks.Count);
                slider.ToolTip = L("Une étape par changement historique. Relâche pour appliquer.",
                    "One stop per historical change. Release to apply.");
                int? SelectedYear() => (int)slider.Value == ticks.Count ? null : ticks[(int)slider.Value];
                slider.ValueChanged += (_, _) => caption.Text = SelectedYear() is int n ? L("An ", "Year ") + n : latest;
                slider.AddHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler((_, _) =>
                {
                    int? requested = SelectedYear();
                    slider.Dispatcher.InvokeAsync(() =>
                    {
                        if (!player && ReferenceEquals(state, Map.Campaign)) ChooseYear(requested);
                    });
                }), true);
                slider.KeyUp += (_, _) => ChooseYear(SelectedYear());
                panel.Add(slider);
            }
            var manual = Field((state.Year ?? years.LastOrDefault()).ToString(), 11);
            manual.Width = 96;
            panel.Add(Row(manual, Btn(L("Aller", "Go"), () => ChooseYear(Number(manual, int.MinValue, int.MaxValue)))),
                Btn(latest, () => ChooseYear(null)),
                Head(L("Relations et territoires", "Relations and territories")),
                Btn(L("Gérer les zones et les liens", "Manage zones and links"), () => CampaignDialog(this)),
                Txt(L("Trace un territoire, sélectionne-le puis associe-le à une fiche ou au brouillard.",
                      "Draw a region, select it and assign it to a record or to fog of war."), 12, Muted),
                Btn(L("Tracer un territoire", "Draw a region"), () => SetTool(Tool.Region)));
        }
        var territories = WorldAtlas.Territories(Map, player).DistinctBy(t => (t.Owner, t.Color)).ToList();
        if (territories.Count > 0)
        {
            panel.Add(Head(L("Légende", "Legend")));
            foreach (var area in territories)
                panel.Add(Row(Txt("●", 18, area.Color), Txt(Map.World[area.Owner].Name, 13)));
        }
        if (state.Theme is AtlasTheme.Diplomacy or AtlasTheme.Military or AtlasTheme.Economy)
        {
            foreach (var type in WorldAtlas.Relations(Map, player).Select(r => r.Kind).Distinct())
            {
                if (state.Theme == AtlasTheme.Economy && type != TreatyKind.Trade ||
                    state.Theme == AtlasTheme.Military && type is not (TreatyKind.War or TreatyKind.Alliance)) continue;
                panel.Add(Row(Txt("━", 18, WorldAtlas.TreatyColor(type)), Txt(RelationName(type))));
            }
        }
        if (!player && WorldAtlas.HasFog(Map))
            panel.Add(Head(L("Brouillard de guerre", "Fog of war")),
                Txt(L("Les zones sombres sont opaques dans la vue et l’export joueur.",
                    "Dark areas are opaque in player view and player exports."), 12, Muted));
    }

    void WorldSelection(Panel panel)
    {
        if (player || !vm.Writable || vm.Selection.Count() != 1) return;
        var region = vm.Selection.Single();
        if (region.Kind != Kind.Region || region.Locked || region.Points.Distinct().Take(3).Count() < 3) return;
        panel.Add(Head(L("Associer à l’univers", "Assign to world")),
            Txt(L("Le polygone passe du calque actif à la carte thématique. Les côtés restent droits.",
                "Move this polygon from its layer to the thematic map. Sides stay straight."), 12, Muted),
            Btn(L("Territoire daté", "Dated territory"), () =>
            {
                if (Map.World.Count == 0 && !EditLore(this, region.Points[0], -1)) return;
                if (EditTerritory(this, region)) SetTool(Tool.Lore);
            }),
            Btn(L("Brouillard de guerre", "Fog of war"), () =>
            {
                vm.Edit(() =>
                {
                    Map.Campaign.Fog.Add(new([.. region.Points]));
                    RemoveRegion(region);
                });
                SetTool(Tool.Lore);
            }, false, L("Masque toujours opaque pour les joueurs.", "Always opaque to players.")));
    }

    void RemoveRegion(Item region)
    {
        if (!vm.Writable || !vm.Layer.Items.Remove(region)) throw new InvalidOperationException("Region unavailable");
        vm.Selected.Clear();
    }
}
