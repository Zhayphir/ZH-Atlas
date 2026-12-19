namespace ZHAtlas.App;

sealed partial class Studio
{
    void VersionsDialog()
    {
        if (player) { status.Text = L("Aperçu joueur en lecture seule", "Player preview is read-only"); return; }
        if (vm.Path == null && !Save()) return;
        string project = vm.Path!;
        var versions = Snapshots.List(project);
        var title = Field(L("Étape ", "Step ") + (versions.Length + 1), 80);
        var preview = new Image { Height = 170, Stretch = Stretch.Uniform };
        var action = Choice(versions.Select(f => Path.GetFileNameWithoutExtension(f)[..Math.Max(1, Path.GetFileNameWithoutExtension(f).Length - 7)])
            .Prepend(L("Créer une version nommée", "Save a named snapshot")), 0, i =>
        {
            title.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            preview.Source = null;
            if (i != 0) preview.Source = Decode(AtlasFile.Thumbnail(versions[i - 1]));
        });
        var content = Col(Head(L("Action ou version à restaurer", "Action or snapshot to restore")), action, title, preview,
            Txt(L("Une version conserve le projet entier, y compris les secrets. Ouvrir une version crée une copie indépendante.",
                "Each snapshot includes the entire project, including secrets. Opening it creates an independent copy."), 12, Muted),
            Txt(Snapshots.Folder(project), 11, Accent));
        if (!Dialog(this, L("Versions locales", "Local snapshots"), content, () =>
        {
            if (action.SelectedIndex != 0) return;
            var name = Nonempty(title);
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "." or "..")
                throw new InvalidDataException(L("Nom de fichier invalide.", "Invalid file name."));
            Snapshots.Save(project, name, Map, Exporter.Preview(Map));
            status.Text = L("Version enregistrée · ", "Snapshot saved · ") + name;
        })) return;
        if (action.SelectedIndex > 0) LoadProject(versions[action.SelectedIndex - 1], true);
    }
}
