namespace ZHAtlas.App;

sealed partial class Studio
{
    void ExportPack()
    {
        // Default is the active image only. All other images require an explicit choice.
        HashSet<string> chosen = [];
        if (Map.Assets.ContainsKey(stamp)) chosen.Add(stamp);
        string[] groups = Map.Catalog.Values.Select(v => v.Collection).Where(v => v.Length > 0).Distinct().Order().ToArray();
        var query = Field();
        var group = Choice([L("Toutes les collections", "All collections"), .. groups], 0);
        var rows = Col();
        var count = Txt("", 13, Accent);
        void Count() => count.Text = $"{chosen.Count} / {Map.Assets.Count}   ·   {chosen.Sum(id => (long)Map.Assets[id].Length) / 1048576d:F2} MiB";
        IEnumerable<string> Filtered() => Map.AssetNames.Keys.Where(k =>
            (group.SelectedIndex <= 0 || Map.Catalog.GetValueOrDefault(k)?.Collection == groups[group.SelectedIndex - 1]) &&
            Map.AssetNames[k].Contains(query.Text, StringComparison.CurrentCultureIgnoreCase));
        int take = 60;
        void RefreshList()
        {
            rows.Children.Clear(); Count();
            var keys = Filtered().OrderBy(k => Map.AssetNames[k]).Take(take + 1).ToArray();
            foreach (var id in keys.Take(take))
            {
                var meta = Map.Catalog.GetValueOrDefault(id);
                var check = Check(Map.AssetNames[id], chosen.Contains(id), v => { if (v) chosen.Add(id); else chosen.Remove(id); Count(); });
                check.ToolTip = id;
                rows.Add(check, Txt(string.Join("  ·  ", new[] { meta?.Collection, meta?.Author, string.IsNullOrEmpty(meta?.License) ? L("Licence non précisée", "License not set") : meta.License }.Where(t => !string.IsNullOrWhiteSpace(t))), 11, Muted));
            }
            if (keys.Length > take) rows.Add(Btn(L("Afficher la suite", "Load more"), () => { take += 60; RefreshList(); }));
        }
        group.SelectionChanged += (_, _) => { take = 60; RefreshList(); };
        query.TextChanged += (_, _) => { take = 60; RefreshList(); };
        RefreshList();
        var form = Col(Txt(L("Le pack contient les fichiers source et leurs métadonnées. Vérifie les droits de redistribution avant de le partager.",
            "Packs contain originals and metadata. Verify redistribution rights before sharing."), 12, Accent),
            count, group, Head(L("Recherche", "Search")), query, Row(
            Btn(L("Ajouter les résultats", "Add results"), () => { chosen.UnionWith(Filtered()); RefreshList(); }),
            Btn(L("Vider", "Clear"), () => { chosen.Clear(); RefreshList(); })), rows);
        if (!Dialog(this, L("Composer un pack", "Build a pack"), form, () =>
        {
            if (chosen.Count == 0) throw new InvalidDataException(L("Choisis une image.", "Choose an image."));
        }, L("Destination…", "Location…"))) return;
        var file = new SaveFileDialog { Filter = "ZH Pack|*.zhpack", DefaultExt = ".zhpack" };
        if (file.ShowDialog(this) == true)
        {
            AtlasFile.SavePack(file.FileName, Map, chosen);
            status.Text = $"{chosen.Count}  ·  {Path.GetFileName(file.FileName)}";
        }
    }
}
