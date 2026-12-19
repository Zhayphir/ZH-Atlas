using SkiaSharp;
namespace ZHAtlas.App;

sealed partial class Studio
{
    void SettingsDialog()
    {
        var paper = PaletteChoice(true, settings.Paper);
        var appearanceChoice = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = 2 };
        appearanceChoice.Add(PaletteChoice(false, !settings.Paper), paper);
        var language = Choice(["Français", "English"], En ? 1 : 0);
        var auto = Range(settings.Minutes, 0, 30); var memory = Range(settings.History, 16, 512, 16);
        var details = Check(L("Affiner les détails au zoom", "Sharpen details when zooming"), settings.DetailedZoom);
        var software = Check(L("Composition logicielle au redémarrage", "Software compositing after restart"), settings.Software);
        var body = Col(Head(L("Apparence", "Appearance")), appearanceChoice,
            Head(L("Langue", "Language")), language,
            ScaleField(L("Récupération en minutes (0 désactive)", "Recovery in minutes (0 disables)"), auto),
            ScaleField(L("Budget historique en Mio", "Undo budget in MiB"), memory), details, software, Head(L("Touches des outils", "Tool shortcuts")));
        var boxes = new Dictionary<Tool, TextBox>();
        foreach (Tool t in Enum.GetValues<Tool>())
        {
            var key = Field(KeyFor(t), 1); key.Width = 55; key.CharacterCasing = CharacterCasing.Upper;
            body.Add(Docked(key.DockAt(Dock.Right), Txt(ToolName(t)))); boxes[t] = key;
        }
        if (!Dialog(this, L("Paramètres", "Settings"), body, () =>
        {
            var keys = boxes.ToDictionary(p => p.Key.ToString(), p => p.Value.Text.ToUpperInvariant());
            if (keys.Values.Any(k => k.Length != 1 || k[0] < 'A' || k[0] > 'Z' || "WSHJ".Contains(k)) || keys.Values.Distinct().Count() != keys.Count)
                throw new InvalidDataException(L("Lettres uniques de A à Z, sauf W, S, H et J.", "Unique A to Z letters except W, S, H and J."));
            settings.Paper = paper.IsChecked == true;
            settings.Keys = keys; settings.English = En = language.SelectedIndex == 1;
            settings.Minutes = (int)auto.Value; settings.History = vm.BudgetMiB = (int)memory.Value;
            settings.DetailedZoom = details.IsChecked == true;
            settings.Software = software.IsChecked == true; Preferences();
        })) return;
        ApplyWindowPalette();
        names.Clear(); pluginCatalog?.Reload(En); UpdateTimer();
        if (home) Dashboard();
        else
        {
            var camera = (zoom, offsetX, offsetY);
            Editor();
            UpdateLayout();
            (zoom, offsetX, offsetY) = camera;
            Position();
        }
    }
    void Help()
    {
        var body = Col(Head(L("Outils et commandes", "Tools and commands")), Txt(L(
            "Dans l’éditeur, Ctrl + K retrouve les commandes par nom ou par usage. Essaie « forêt » ou « voie ferrée ». Le premier bouton à gauche affiche les noms des outils.",
            "In the editor, press Ctrl + K to search actions by name or purpose. Try “forest” or “railway”. The first button on the left toggles tool labels.")),
            Txt(L("Outil et Calques, en bas à gauche, libèrent de l’espace. Carte → Réinitialiser la disposition restaure les panneaux.",
            "Use Tool and Layers at bottom left to free space. Map → Reset workspace restores the panels.")),
            Head(L("Premiers pas", "First steps")), Txt(L(
            "Crée une carte, puis glisse avec Terres. Océan découpe les lacs. Utilise Peinture pour poser des textures. Tampons accepte tes images. La sélection agit sur le calque actif à droite.",
            "Create a map and drag with Land. Ocean cuts lakes. Paint textures with Brush. Stamps accepts your images. Selection affects the active layer on the right.")),
            Txt(L("Trace les routes par clics successifs et valide avec Entrée. En sélection, double-clique un segment pour ajouter un point et utilise Alt + clic pour le retirer.",
            "Click along a road and press Enter. In Select, double-click a segment to add a node. Alt + click removes it.")),
            Head(L("Textures", "Textures")), Txt(L(
            "Sous le décor protège les objets pendant la peinture. Pour corriger une ancienne carte, choisis le calque contenant la peinture, puis Peinture → Sous le décor → Replacer les textures.",
            "Below scenery protects objects as you paint. On older maps, select the painted layer, then Brush → Below scenery → Move textures below.")),
            Head(L("Atelier","Workshop")), Txt(L(
            "Biomes réunit les touches voisines sur le calque actif. Variante crée un style indépendant. Dans Territoires, choisis Frontière et territoire pour créer une surface liée, ou Île ou polygone pour suivre la rive.",
            "Biomes joins nearby marks on the active layer. Variant creates an independent style. In Territories, choose Border and territory to create a linked area, or Island or polygon to follow the shore.")),
            Txt(L("Survole un mode de fusion pour l’essayer. Glisse une ligne de la pile pour la réordonner. Avec Tampons ou Sélection, fais un clic droit sur un tampon pour le retirer ou reprendre sa pose.",
            "Hover over a blend mode to preview it. Drag layer rows to reorder them. In Stamps or Select, right-click a stamp to delete it or reuse its placement.")),
            Head("Plugins"), Txt(L("Choisis Nouveautés dans Source pour voir les derniers packs.", "Choose New packs under Source to see recent additions.")),
            Head("Navigation"), Txt(L("Molette pour zoomer, clic milieu ou espace + glisser pour naviguer. Ctrl + 0 ajuste. Ctrl + 1 affiche à 100 %. Tab masque les panneaux, F11 passe en plein écran.",
            "Scroll to zoom, middle button or Space + drag to pan. Ctrl + 0 fits, Ctrl + 1 restores 100%. Tab hides panels, F11 toggles fullscreen.")),
            Head(L("Outils", "Tools")), Txt(string.Join("    ·    ", Enum.GetValues<Tool>().Select(t => KeyFor(t) + "  " + ToolName(t)))),
            Txt(L("Maj + molette ou W/S règle la taille. Ctrl + molette tourne. H/J inverse. Ctrl + Z/Y annule ou rétablit. Ctrl + S enregistre. Ctrl + P exporte.",
            "Shift + scroll or W/S changes size. Ctrl + scroll rotates. H/J flips. Ctrl + Z/Y undoes or redoes. Ctrl + S saves. Ctrl + P exports.")),
            Head(L("Partage", "Sharing")), Txt(L("Le projet contient toutes les données privées. Pour tes joueurs, envoie seulement une image exportée en mode joueur. Vérifie son aperçu.",
            "The project includes all private content. Only share player-mode image exports with players. Check the preview.")));
        var w = new Window { Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, Title = "ZH Atlas    /    F1", Width = 495, Height = Math.Min(690, SystemParameters.WorkArea.Height), Content = Box(Scroll(body), Bar, 22) };
        w.ShowDialog();
    }
    void MapOptions()
    {
        if (player) { status.Text = L("Vue joueur en lecture seule", "Read-only player view"); return; }
        string[] textures = MapRenderer.Textures.Where(id => id == Map.Land || id == Map.Ocean || Plugins.Available(id)).ToArray();
        var name = Field(Map.Name);
        var land = Choice(textures.Select(TextureTitle), Math.Max(0, Array.IndexOf(textures, Map.Land)));
        var sea = Choice(textures.Select(TextureTitle), Math.Max(0, Array.IndexOf(textures, Map.Ocean)));
        var coast = Range(Map.Coast * 100, 0, 250);
        var grid = Choice(L("Aucune|Carrée|Hexagones plats|Hexagones pointus|Isométrique", "None|Square|Flat hex|Pointy hex|Isometric").Split('|'), (int)Map.Grid);
        var cell = Range(Map.Cell, 8, Math.Max(600, Map.Cell)); var gridColor = Field(Map.GridColor, 7); var alpha = Range(Map.GridOpacity * 100, 0, 100);
        var units = Field(Map.UnitsPerCell.ToString()); var unit = Field(Map.Unit, 64);
        var sat = Range(Map.Saturation * 100, 0, 200); var bright = Range(Map.Brightness * 100, 0, 200); var sepia = Range(Map.Sepia * 100, 0, 100); var vig = Range(Map.Vignette * 100, 0, 100);
        var presets = Choice(L("Personnalisé|Fantasy|Parchemin|Noir et blanc|Crépuscule", "Custom|Fantasy|Parchment|Black and white|Dusk").Split('|'), 0, i =>
        {
            if (i == 0) return;
            (sat.Value, bright.Value, sepia.Value, vig.Value) = i switch { 1 => (110, 104, 8, 25), 2 => (85, 110, 77, 40), 3 => (0, 100, 0, 10), _ => (80, 66, 20, 68) };
        });
        var form = Col(Head(L("Nom", "Name")), name, Head(L("Terre", "Land")), land, Head(L("Océan et fond", "Ocean and background")), sea,
            ScaleField(L("Littoral", "Coast"), coast), Head(L("Grille", "Grid")), grid, ScaleField(L("Maille", "Cell size"), cell),
            SharedColorField(gridColor, "Grid"), ScaleField(L("Opacité %", "Opacity %"), alpha), Head(L("Distance par maille et unité", "Distance per cell and unit")), units, unit,
            Head(L("Rendu", "Appearance")), presets, ScaleField("Saturation", sat), ScaleField(L("Luminosité", "Brightness"), bright), ScaleField("Sepia", sepia), ScaleField(L("Vignettage", "Vignette"), vig));
        Dialog(this, L("Carte et grille", "Map and grid"), form, () =>
        {
            string title = Nonempty(name), hex = Hex(gridColor), u = Nonempty(unit);
            if (!float.TryParse(units.Text, out var amount) || amount is not (> 0 and <= 1e9f)) throw new InvalidDataException(units.Text);
            vm.Edit(() =>
            {
                Map.Name = title; Map.Land = textures[land.SelectedIndex]; Map.Ocean = textures[sea.SelectedIndex]; Map.Coast = (float)coast.Value / 100;
                Map.Grid = (GridKind)grid.SelectedIndex; Map.GridColor = hex; Map.GridOpacity = (float)alpha.Value / 100; Map.Cell = (float)cell.Value; Map.UnitsPerCell = amount; Map.Unit = u;
                Map.Saturation = (float)sat.Value / 100; Map.Brightness = (float)bright.Value / 100; Map.Sepia = (float)sepia.Value / 100; Map.Vignette = (float)vig.Value / 100;
            });
        });
    }
    void ExportDialog()
    {
        var image = Pic(Decode(Exporter.Preview(Map, 500, new(Map.Width, Map.Height, Player: player))), 345, 150);
        string[] exts = ["png", "jpg", "webp", "pdf", "tiff", "svg", "zip", "zip"];
        var width = Field(Map.Width.ToString()); var height = Field(Map.Height.ToString());
        var dims = Choice(["Original", "1080p", "2K", "4K", "8K", "16K"], 0, i =>
        {
            int w = new[] { Map.Width, 1920, 2048, 4096, 8192, 16384 }[i];
            width.Text = w.ToString(); height.Text = Math.Max(1, (int)Math.Round((double)w * Map.Height / Map.Width)).ToString();
        });
        var quality = Range(92, 1, 100); var qa = ScaleField(L("Qualité", "Quality"), quality); qa.Visibility = Visibility.Collapsed;
        var compression = Choice(L("PNG rapide|PNG compressé", "Fast PNG|Compressed PNG").Split('|'), 0);
        var trans = Check(L("Océan transparent", "Transparent ocean"), false);
        var format = Choice(["PNG","JPEG","WebP","PDF   ·   300 dpi","TIFF   ·   300 dpi","SVG   ·   "+L("mixte","hybrid"),
            L("ZIP   ·   tuiles PNG","ZIP   ·   PNG tiles"),L("ZIP   ·   calques sur fond commun","ZIP   ·   layers on shared terrain")], 0, i =>
            {
                qa.Visibility = i is 1 or 2 ? Visibility.Visible : Visibility.Collapsed; trans.IsEnabled = i != 1; compression.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            });
        var grid = Check(L("Grille", "Grid"), true); var labels = Check(L("Étiquettes", "Labels"), true);
        var safe = Check(L("Vue joueur · exclure les secrets", "Player view · exclude secrets"), player);
        if (player) safe.IsEnabled = false;
        var mode = Choice(L("Carte entière|Calque actif|Sélection|Zone visible", "Full map|Current layer|Selection|Visible region").Split('|'), 0);
        Map result = Map; Options o = new(1, 1);
        void Prepare()
        {
            result = Map.Copy(); var rect = SKRect.Create(Map.Width, Map.Height);
            if (format.SelectedIndex == 7 && safe.IsChecked == true && WorldAtlas.HasFog(Map))
                throw new InvalidOperationException(L("Le brouillard exige une image aplatie ou des tuiles.", "Fog requires a flattened image or tiles."));
            if (mode.SelectedIndex is 1 or 2)
            {
                if (safe.IsChecked == true && (vm.Layer.Secret || !vm.Layer.Visible))
                    throw new InvalidOperationException(L("Calque masqué ou secret", "Hidden or private layer"));
                result.Campaign.Theme = AtlasTheme.Geography;
                // The source border may be outside the selection or in another
                // layer. Freeze disclosure before removing it from this export copy.
                var selectedLayer = result.Layers[vm.Current];
                for (int j = 0; j < selectedLayer.Items.Count; j++)
                    if (selectedLayer.Items[j].BorderIds != null)
                        selectedLayer.Items[j] = vm.Independent(selectedLayer.Items[j]);
                // Preserve terrain on every layer. Selection export also keeps the layer mask.
                foreach (var l in result.Layers)
                {
                    if (mode.SelectedIndex == 2 || l.Id != vm.Layer.Id) l.Ground.Clear();
                    l.Items.RemoveAll(i => i.Kind is not (Kind.Land or Kind.Water) &&
                        (l.Id != vm.Layer.Id || mode.SelectedIndex == 2 && !IsMask(i) && !vm.Selected.Contains(i.Id)));
                }
            }
            if (mode.SelectedIndex == 2)
            {
                if (!vm.Selection.Any()) throw new InvalidOperationException(L("Sélection vide", "Empty selection"));
                var items = vm.Selection.Where(i => !IsMask(i) && (safe.IsChecked != true || !WorldAtlas.Restricted(Map, i))).ToArray();
                if (items.Length == 0) throw new InvalidOperationException(L("Sélection vide", "Empty selection"));
                var (min, max) = SelectionBounds(items);
                rect = new(min.X - 10, min.Y - 10, max.X + 10, max.Y + 10);
            }
            if (mode.SelectedIndex == 3)
            {
                Pt a = World(new Point()), b = World(new(viewport.ActualWidth, viewport.ActualHeight));
                rect = new(Math.Max(0, a.X), Math.Max(0, a.Y), Math.Min(Map.Width, b.X), Math.Min(Map.Height, b.Y));
                if (rect.IsEmpty) throw new InvalidDataException(L("Zone hors carte", "Area outside map"));
            }
            o = new(Number(width, 1, 65536), Number(height, 1, 65536), grid.IsChecked == true, labels.IsChecked == true, safe.IsChecked == true,
                trans.IsEnabled && trans.IsChecked == true, (int)quality.Value, rect,
                compression.SelectedIndex == 0 ? System.IO.Compression.CompressionLevel.Fastest : System.IO.Compression.CompressionLevel.Optimal);
        }
        var preview = Btn(L("Actualiser l’aperçu", "Refresh preview"), () => { Prepare(); image.Source = Decode(Exporter.Preview(result, 500, o)); });
        void Reframe()
        {
            Prepare();
            if (o.Region is SKRect r && r.Width > 0 && r.Height > 0)
                height.Text = Math.Clamp((int)Math.Round(o.Width * (double)r.Height / r.Width), 1, 65536).ToString();
        }
        mode.SelectionChanged += (_, _) => Safe(Reframe);
        dims.SelectionChanged += (_, _) => Safe(Reframe);
        safe.Click += (_, _) => preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var form = Col(image, preview, mode, format, compression, qa, Head(L("Dimensions en pixels", "Pixel dimensions")), dims, width, height,
            Row(grid, labels), trans, safe, Txt(L("Les fiches et les repères d’édition sont exclus. Le fichier .zhatlas reste privé.", "Records and editing markers are excluded. Keep .zhatlas files private."), 12, Muted));
        if (!Dialog(this, L("Exporter", "Export"), form, Prepare, L("Destination…", "Location…"))) return;
        string ext = exts[format.SelectedIndex]; var dlg = new SaveFileDialog { FileName = string.Concat(Map.Name.Split(Path.GetInvalidFileNameChars())), Filter = $"{ext.ToUpperInvariant()}|*.{ext}", DefaultExt = "." + ext };
        if (dlg.ShowDialog(this) != true) return;
        ExportJob(dlg.FileName, result, o, format.SelectedIndex);
    }
    async void ExportJob(string file, Map data, Options o, int format)
    {
        using var cancel = new CancellationTokenSource();
        var bar = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Foreground = Brush(Accent) };
        var w = new Window
        {
            Owner = this,
            Title = "ZH Atlas",
            Width = 365,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = Box(Col(Txt(L("Export en cours…", "Exporting…")), bar, Btn(L("Annuler", "Cancel"), cancel.Cancel)), Bar, 18)
        };
        var progress = new Progress<int>(n => bar.Value = n); exporting = true;
        w.Closing += (_, e) => { if (exporting) { cancel.Cancel(); e.Cancel = true; } };
        w.Show();
        try
        {
            await Task.Run(() =>
            {
                if (format >= 6) Exporter.SaveArchive(file, data, o, format == 7, progress, cancel.Token);
                else Exporter.Save(file, data, o, progress, cancel.Token);
            });
            status.Text = L("Export terminé", "Export complete") + "   ·   " + Path.GetFileName(file);
        }
        catch (OperationCanceledException) { status.Text = L("Export annulé", "Export cancelled"); }
        catch (Exception ex) { Error(ex); }
        finally { exporting = false; w.Close(); }
    }
}
