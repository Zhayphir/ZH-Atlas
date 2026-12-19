using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace ZHAtlas.App;

sealed partial class Studio
{
    ImageSource? aurianeImage;
    static readonly SemaphoreSlim HomeThumbnailReads = new(2);

    static TextBlock HomeText(string label, double size, string color = Ink, bool strong = false)
    {
        var text = Txt(label, size, color, strong);
        text.Margin = new(0);
        text.TextWrapping = TextWrapping.NoWrap;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        return text;
    }

    static StackPanel HomeRow(params UIElement[] children) =>
        (StackPanel)new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }.Add(children);

    static Button HomeAction(string icon, string label, Action run, string tip, bool quiet = false, bool primary = false)
    {
        var mark = IconText(icon, 16);
        mark.Margin = new(0, 0, 9, 0);
        mark.Foreground = Brush(primary ? "#FFFFFF" : Accent);
        var button = Btn(HomeRow(mark, HomeText(label, 13, primary ? "#FFFFFF" : Ink, primary)), run, primary, tip);
        AutomationProperties.SetName(button, label);
        button.Padding = quiet ? new(11, 8, 11, 8) : new(17, 11, 17, 11);
        button.Margin = new(quiet ? 3 : 10, 0, 0, 0);
        if (quiet) button.Background = button.BorderBrush = Brushes.Transparent;
        return button;
    }

    FrameworkElement HomeView()
    {
        const double maxWidth = 1340;
        var identity = Logo(64, horizontal: true);
        identity.Name = "HomeWordmark";
        identity.ToolTip = "ZH Atlas   ·   ZH Entertainment";
        var navigation = HomeRow(
            HomeAction("E91B", L("Ressources", "Assets"), NewLibrary,
                L("Ouvrir la bibliothèque dans un nouveau projet", "Open the asset library in a new project"), true),
            HomeAction("E74C", "Plugins", PluginsDialog,
                L("Activer et classer les packs graphiques", "Enable and organize art packs"), true),
            new Border { Width = 1, Height = 22, Margin = new(12, 0, 12, 0), Background = Brush(Edge) },
            HomeAction("E897", L("Guide rapide", "Quick guide"), Help, L("Guide rapide", "Quick guide") + "  ·  F1", true),
            HomeAction("E713", L("Paramètres", "Settings"), SettingsDialog,
                L("Langue, raccourcis et préférences", "Language, shortcuts and preferences"), true));
        var header = Docked(navigation.DockAt(Dock.Right), HomeRow(identity));
        header.MaxWidth = maxWidth;
        var bar = new Border
        {
            Background = Brush(Bar), Padding = new(32, 6, 32, 6), Child = header,
            BorderBrush = Brush(Trim), BorderThickness = new(0, 0, 0, 1)
        };
        var actions = HomeRow(
            HomeAction("E8E5", L("Ouvrir un projet", "Open project"), ChooseFile,
                L("Ouvrir une carte ou une sauvegarde", "Open a map or backup") + "  ·  Ctrl+O"),
            HomeAction("E710", L("Nouveau projet", "New project"), New,
                L("Créer une carte", "Create a map") + "  ·  Ctrl+N", primary: true));
        var title = HomeText(L("Mes cartes", "My maps"), 32, Ink, true);
        title.FontFamily = DisplayFace;
        title.FontWeight = FontWeights.Normal;
        var local = HomeText(L("Espace de travail local", "Local workspace"), 13, Muted);
        local.Margin = new(1, 2, 0, 0);
        var main = Col(Docked(actions.DockAt(Dock.Right), Col(title, local)));
        main.MaxWidth = maxWidth;
        main.Margin = new(32, 26, 32, 30);
        if (!validation) AddHomeRecovery(main);

        var featured = HomeText(L("Cartes d’exemple", "Sample maps"), 17, Ink, true);
        featured.FontFamily = DisplayFace;
        featured.Margin = new(0, 23, 0, 12);
        var examples = new UniformGrid { Columns = 2, Rows = 1, Margin = new(-8, 0, -8, 0) };
        var world = HomeExample("Descordia", L("Carte du monde", "World map"), () => Start(Generator.Descordia()), false);
        var politics = HomeExample("Auriane", L("Carte politique  ·  4 royaumes", "Political map  ·  4 kingdoms"), OpenAuriane, true);
        examples.Add(world, politics);
        main.Add(featured, examples, RecentMaps());
        var scroll = Scroll(main);
        void ResizeHome()
        {
            bool compact = scroll.ActualHeight < 710;
            main.Margin = new(32, compact ? 14 : 26, 32, 30);
            featured.Margin = new(0, compact ? 12 : 23, 0, 12);
            double height = Math.Clamp(Math.Min(main.ActualWidth * .22, scroll.ActualHeight * .32), 163, 305);
            ((Border)world.Content).Height = ((Border)politics.Content).Height = Math.Round(height);
        }
        scroll.SizeChanged += (_, _) => ResizeHome();
        main.SizeChanged += (_, e) => { if (e.WidthChanged) ResizeHome(); };
        scroll.Background = Brush(Base);
        return Docked(bar.DockAt(Dock.Top), scroll);
    }

    Button HomeExample(string title, string subtitle, Action open, bool political)
    {
        string file = Path.Combine(Root, "samples", title + ".zhatlas");
        var cached = political ? aurianeImage : demoImage;
        var photo = new ImageBrush { Stretch = Stretch.UniformToFill };
        if (cached != null) photo.ImageSource = cached;
        var name = HomeText(title, 35, "#FFF5E4");
        name.FontFamily = new("Georgia");
        var description = HomeText(subtitle, 13, "#F6EDDF");
        description.Margin = new(1, 5, 0, 0);
        var arrow = IconText("E72A", 18);
        arrow.Foreground = Brush("#FFF1D6");
        arrow.HorizontalAlignment = HorizontalAlignment.Center;
        var explore = new Border
        {
            Width = 38, Height = 38, CornerRadius = new(19), Child = arrow, Background = Brush("#B4332519"),
            BorderBrush = Brush("#B8F2D79A"), BorderThickness = new(1), VerticalAlignment = VerticalAlignment.Bottom
        };
        var caption = Docked(explore.DockAt(Dock.Right), Col(name, description));
        caption.VerticalAlignment = VerticalAlignment.Bottom;
        var shade = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
        shade.GradientStops.Add(new(Color.FromArgb(5, 13, 11, 23), 0));
        shade.GradientStops.Add(new(Color.FromArgb(20, 13, 11, 23), .42));
        shade.GradientStops.Add(new(Color.FromArgb(205, 28, 20, 14), .85));
        shade.GradientStops.Add(new(Color.FromArgb(246, 28, 20, 14), 1));
        var veil = new Border { Background = shade, CornerRadius = new(5), Padding = new(23, 0, 23, 20), Height = 230, Child = caption };
        string tip = L("Ouvrir une copie modifiable de ", "Open an editable copy of ") + title;
        var button = Btn(veil, open, tip: tip);
        AutomationProperties.SetName(button, tip);
        button.Background = photo;
        button.BorderBrush = Brush(Edge);
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Margin = new(8, 0, 8, 0);
        button.Padding = new(0);
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(button, BitmapScalingMode.HighQuality);
        if (cached == null)
        {
            // A bundled thumbnail gives an immediate first frame. Render the
            // detailed cover off the UI thread, independently of the editor.
            try { photo.ImageSource = Decode(AtlasFile.Thumbnail(file)); }
            catch (Exception error) { description.Text = error.Message; description.ToolTip = error.Message; }
            button.Loaded += async (_, _) =>
            {
                try
                {
                    var source = await Task.Run(() => Decode(Exporter.Preview(
                        political ? AtlasFile.Load(file, Library) : Generator.Descordia(), 1280)));
                    if (political) aurianeImage = source;
                    else demoImage = source;
                    photo.ImageSource = source;
                    description.Text = subtitle;
                    description.ToolTip = null;
                }
                catch (Exception error) { description.Text = error.Message; description.ToolTip = error.Message; }
            };
        }
        return button;
    }

    void AddHomeRecovery(StackPanel main)
    {
        var backups = Directory.EnumerateFiles(Data, "recovery-*.zhatlas").Where(p => p != recovery)
            .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
        if (backups.Length == 0) return;
        var list = Row();
        foreach (var file in backups)
            list.Add(HomeAction("E81C", File.GetLastWriteTime(file).ToString("g"), () => LoadProject(file, true),
                L("Ouvrir la sauvegarde automatique en copie", "Open the automatic backup as a copy")));
        var heading = HomeText(L("Projets à récupérer", "Recover projects"), 15, Accent, true);
        heading.Margin = new(0, 0, 12, 0);
        var banner = Box(Docked(heading.DockAt(Dock.Left), list), SelectedFill, 14, 7);
        banner.Margin = new(0, 17, 0, 0);
        main.Add(banner);
    }

    FrameworkElement RecentMaps()
    {
        var title = HomeText(L("Projets récents", "Recent projects"), 18, Ink, true);
        title.FontFamily = DisplayFace;
        var find = Field(); find.Name = "HomeSearch";
        string prompt = L("Rechercher une carte", "Search maps");
        find.ToolTip = prompt;
        AutomationProperties.SetName(find, prompt);
        find.Padding = new(33, 6, 9, 6);
        find.VerticalContentAlignment = VerticalAlignment.Center;
        var glass = IconText("E721", 14);
        glass.HorizontalAlignment = HorizontalAlignment.Left;
        glass.Margin = new(13, 0, 0, 0);
        glass.Foreground = Brush(Muted);
        glass.IsHitTestVisible = false;
        var hint = HomeText(prompt, 13, Muted);
        hint.Margin = new(36, 0, 8, 0);
        hint.IsHitTestVisible = false;
        var search = new Grid { Width = 222, Height = 40 };
        search.Add(find, glass, hint);
        var folders = settings.Folders.Values.Distinct().Order().Prepend(L("Tous les dossiers", "All folders")).ToArray();
        var folder = Choice(folders, 0); folder.Name = "HomeFolder";
        folder.Width = 167;
        folder.Height = 36;
        folder.Margin = new(8, 2, 0, 2);
        AutomationProperties.SetName(folder, L("Filtrer par dossier", "Filter by folder"));
        bool favorites = false;
        var star = IconText("E734", 15);
        star.Margin = new(0, 0, 8, 0);
        var fav = new Button { Name = "HomeFavorites", Content = HomeRow(star, HomeText(L("Favoris", "Favorites"), 13)), ToolTip = L("Afficher uniquement les favoris", "Only show favorites") };
        AutomationProperties.SetName(fav, L("Favoris", "Favorites"));
        fav.Height = 36;
        fav.Margin = new(10, 0, 0, 0);
        var controls = Docked(HomeRow(search, folder, fav).DockAt(Dock.Right), title);
        controls.Margin = new(0, 23, 0, 13);
        var cards = new UniformGrid { Columns = 3, Margin = new(-7, 0, -7, 0) };
        cards.SizeChanged += (_, _) => cards.Columns = Math.Clamp((int)(cards.ActualWidth / 264), 1, 5);
        var results = Col(controls, cards);
        var files = settings.Recent.Where(File.Exists).ToArray();
        var comparison = CultureInfo.GetCultureInfo(En ? "en-US" : "fr-FR").CompareInfo;
        var cache = new Dictionary<string, FrameworkElement>(StringComparer.OrdinalIgnoreCase);
        var emptyTitle = HomeText("", 16, Ink, true);
        var message = HomeText("", 13, Muted);
        message.Margin = new(0, 5, 0, 0);
        var icon = IconText("E707", 30);
        icon.Foreground = Brush(Accent);
        icon.Margin = new(0, 0, 18, 0);
        var summary = HomeRow(icon, Col(emptyTitle, message));
        summary.HorizontalAlignment = HorizontalAlignment.Center;
        var empty = Box(summary, Bar, 30, 8);
        empty.MinHeight = 136;
        empty.BorderBrush = Brush(Edge);
        empty.BorderThickness = new(1);
        results.Add(empty);
        void ShowRecent()
        {
            cards.Children.Clear();
            hint.Visibility = find.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            star.Text = favorites ? "\uE735" : "\uE734";
            star.Foreground = Brush(favorites ? Accent : Muted);
            fav.Background = Brush(favorites ? SelectedFill : PanelBg);
            fav.BorderBrush = Brush(favorites ? Trim : Edge);
            AutomationProperties.SetItemStatus(fav, favorites ? L("Activé", "On") : L("Désactivé", "Off"));
            string query = find.Text.Trim();
            bool filtered = favorites || folder.SelectedIndex > 0 || find.Text.Length != 0;
            foreach (var file in files)
            {
                if (favorites && !settings.Favorites.Contains(file) ||
                    folder.SelectedIndex > 0 && settings.Folders.GetValueOrDefault(file) != folders[folder.SelectedIndex] ||
                    comparison.IndexOf(Path.GetFileNameWithoutExtension(file), query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0) continue;
                if (!cache.TryGetValue(file, out var card))
                    cache[file] = card = RecentCard(file, () => { cache.Remove(file); ShowRecent(); });
                cards.Add(card);
            }
            empty.Visibility = cards.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            emptyTitle.Text = filtered ? L("Aucun résultat", "No matches") : L("Aucun projet récent", "No recent projects");
            message.Text = filtered ? L("Essaie un autre nom ou change les filtres.", "Try another name or change the filters.")
                : L("Glisse un fichier .zhatlas ici ou crée une nouvelle carte.", "Drop a .zhatlas file here or create a new map.");
        }
        fav.Click += (_, _) => Safe(() => { favorites = !favorites; ShowRecent(); });
        find.TextChanged += (_, _) => ShowRecent();
        find.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || find.Text.Length == 0) return;
            find.Clear();
            e.Handled = true;
        };
        folder.SelectionChanged += (_, _) => ShowRecent();
        ShowRecent();
        return results;
    }

    FrameworkElement RecentCard(string file, Action refresh)
    {
        string title = Path.GetFileNameWithoutExtension(file);
        var picture = new Border { Height = 122, CornerRadius = new(5, 5, 0, 0), Background = Brush(Base) };
        bool loading = false;
        picture.Loaded += async (_, _) =>
        {
            if (loading || picture.Background is ImageBrush) return;
            loading = true;
            await HomeThumbnailReads.WaitAsync();
            try
            {
                if (!picture.IsLoaded) return;
                var source = await Task.Run(() => Decode(AtlasFile.Thumbnail(file)));
                picture.Child = null;
                picture.Background = new ImageBrush(source) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception ex) { picture.Child = Txt(ex.Message, 11, Muted); }
            finally { HomeThumbnailReads.Release(); loading = false; }
        };
        var name = HomeText(title, 15, Ink, true);
        name.Margin = new(12, 9, 12, 2);
        string date = File.GetLastWriteTime(file).ToString("d MMM yyyy", CultureInfo.GetCultureInfo(En ? "en-US" : "fr-FR"));
        string subtitle = settings.Folders.TryGetValue(file, out var label) ? label + "  ·  " + date : date;
        var details = HomeText(subtitle, 12, Muted);
        details.Margin = new(12, 0, 12, 8);
        var open = Btn(Col(picture, name, details), () => LoadProject(file), tip: file); open.Name = "HomeProject";
        AutomationProperties.SetName(open, title);
        open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        open.Padding = open.Margin = new(0);
        open.Background = open.BorderBrush = Brushes.Transparent;
        Button ToolButton(string glyph, string tip, Action run)
        {
            var icon = IconText(glyph, 16);
            icon.Foreground = Brush(Accent);
            var button = Btn(icon, run, tip: tip);
            button.Width = button.Height = 32;
            button.Padding = new(3);
            button.Background = button.BorderBrush = Brushes.Transparent;
            AutomationProperties.SetName(button, tip + " · " + title);
            return button;
        }
        bool favorite = settings.Favorites.Contains(file);
        var favoriteButton = ToolButton(favorite ? "E735" : "E734",
            favorite ? L("Retirer des favoris", "Remove from favorites") : L("Ajouter aux favoris", "Add to favorites"),
            () => { if (!settings.Favorites.Add(file)) settings.Favorites.Remove(file); Preferences(); refresh(); });
        var tools = HomeRow(
            ToolButton("E8C8", L("Dupliquer", "Duplicate"), () =>
            {
                var copy = AtlasFile.Load(file, Library);
                copy.Name += " (2)";
                Start(copy);
                Save(true);
            }),
            ToolButton("E8AC", L("Renommer", "Rename"), () => RenameRecent(file, title)),
            ToolButton("E8B7", L("Classer dans un dossier", "Assign to folder"), () =>
            {
                if (Ask(this, L("Dossier virtuel", "Virtual folder"), settings.Folders.GetValueOrDefault(file, "")) is not { } folder) return;
                settings.Folders[file] = folder;
                Preferences();
                Dashboard();
            }));
        var footer = Docked(favoriteButton.DockAt(Dock.Left), tools);
        tools.HorizontalAlignment = HorizontalAlignment.Right;
        footer.Margin = new(5, 0, 5, 4);
        var card = Box(Col(open, footer), Bar, 0, 7);
        card.BorderBrush = Brush(Edge);
        card.BorderThickness = new(1);
        card.Margin = new(7, 0, 7, 14);
        return card;
    }

    void RenameRecent(string file, string title)
    {
        if (Ask(this, L("Renommer la carte", "Rename map"), title) is not { } name || name == title) return;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new InvalidDataException(name);
        var target = Path.Combine(Path.GetDirectoryName(file)!, name + ".zhatlas");
        var map = AtlasFile.Load(file, Library);
        map.Name = name;
        if (File.Exists(target)) throw new IOException(target);
        File.Move(file, target);
        try { AtlasFile.Save(target, map, Exporter.Preview(map)); }
        catch { File.Move(target, file); throw; }
        settings.Recent.Remove(file);
        if (settings.Favorites.Remove(file)) settings.Favorites.Add(target);
        if (settings.Folders.Remove(file, out var folder)) settings.Folders[target] = folder;
        Remember(target);
        Dashboard();
    }
}
