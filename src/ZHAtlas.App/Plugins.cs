using System.Windows.Threading;

namespace ZHAtlas.App;

sealed partial class Studio
{
    void PluginsDialog()
    {
        if (!home && player) { status.Text = L("Vue joueur en lecture seule", "Read-only player view"); return; }
        EnsureNames();
        Plugins.Reload(En);
        var browser = new PackBrowser(this);
        try { browser.ShowDialog(); }
        finally
        {
            if (!home)
            {
                NormalizePalette();
                ToolPanel();
            }
        }
    }

    sealed class PackBrowser : Window
    {
        readonly Studio studio;
        readonly PluginCatalog catalog;
        readonly TextBox search = Field();
        readonly ComboBox category = Choice([], -1);
        readonly ComboBox origin = Choice([L("Toutes les sources", "All sources"), L("Inclus", "Bundled"), L("Personnels", "Personal"), L("Nouveautés", "New packs")], 0);
        readonly ComboBox state = Choice([L("Tous les états", "All states"), L("Actifs", "Enabled"), L("Inactifs", "Disabled")], 0);
        readonly TextBlock summary = Txt("", 13, Accent, true);
        readonly TextBlock count = Txt("", 12, Muted, true);
        readonly StackPanel rows = Col(), details = Col();
        readonly ScrollViewer list, preview;
        readonly Button enable, disable;
        readonly Button issues;
        readonly DockPanel layout;
        readonly Border progress;
        readonly TextBlock busy = Txt("", 14, Accent);
        string? selected;
        bool loading, filtering;
        ResourcePack[] results = [];
        readonly Dictionary<string, (Border Row, bool Active)> rowCache = [];
        readonly Dictionary<(string Id, bool Active), StackPanel> detailCache = [];
        Border? highlighted;
        ResourcePack? displayed;
        bool displayedActive;
        int pageSize = 40;

        // Keep the full keyboard-accessible item lists, but decode only images
        // actually intersecting a viewport. A search discards obsolete requests.
        readonly Dictionary<Image, (string Id, string Pack, ScrollViewer View)> waiting = [];
        int workers;
        bool queued;
        DispatcherFrame? captureBarrier;

        public PackBrowser(Studio host)
        {
            studio = host;
            catalog = studio.Plugins;
            Title = "ZH Atlas   /   Plugins";
            Owner = host; Icon = host.Icon;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = Math.Min(1080, SystemParameters.WorkArea.Width);
            Height = Math.Min(902, SystemParameters.WorkArea.Height);
            MinWidth = Math.Min(820, Width); MinHeight = Math.Min(550, Height);
            Background = Brush(Base); Foreground = Brush(Ink);
            FontFamily = host.FontFamily; FontSize = 13;

            list = Scroll(rows); preview = Scroll(details);
            list.ScrollChanged += (_, _) => ScheduleIcons();
            preview.ScrollChanged += (_, _) => ScheduleIcons();
            Loaded += (_, _) => ScheduleIcons();
            search.Name = "PackQuery"; category.Name = "CategoryFilter";
            state.Name = "StateFilter"; origin.Name = "OriginFilter";
            category.Width = 204; origin.Width = 164; state.Width = 144;
            var clear = IconBtn("E711", L("Effacer les filtres", "Clear filters"), () => Reset(null));
            clear.VerticalAlignment = VerticalAlignment.Bottom;
            var filters = Docked(clear.DockAt(Dock.Right), Col(Head(L("État", "Status")), state).DockAt(Dock.Right),
                Col(Head(L("Source", "Source")), origin).DockAt(Dock.Right),
                Col(Head(L("Catégorie", "Category")), category).DockAt(Dock.Right),
                Col(Head(L("Rechercher un pack ou une ressource", "Find a pack or asset")), search));
            var install = Row(Btn("＋  " + L("Créer avec des images", "Create from images"), () => ChooseFiles(false)),
                Btn(L("Installer des .zhpack", "Install .zhpack files"), () => ChooseFiles(true), true));
            install.VerticalAlignment = VerticalAlignment.Center;
            summary.Margin = new(14, 7, 0, 0);
            var heading = Docked(install.DockAt(Dock.Right),
                Row(Txt("Plugins", 25, Ink, true), summary));
            var header = Box(Col(heading, filters), Bar, 17);
            enable = Btn(L("Tout activer", "Enable all"), () => Toggle(results, true));
            disable = Btn(L("Tout désactiver", "Disable all"), () => Toggle(results, false));
            enable.Name = "EnableResults"; disable.Name = "DisableResults";
            enable.ToolTip = disable.ToolTip = L("Uniquement les packs filtrés", "Only filtered packs");
            var actions = Docked(Row(enable, disable).DockAt(Dock.Right), count);
            actions.Margin = new(0, 0, 0, 8);
            var left = Docked(actions.DockAt(Dock.Top), list);
            var area = new Grid { Margin = new(16, 14, 16, 10) };
            area.ColumnDefinitions.Add(new() { Width = new(46, GridUnitType.Star) });
            area.ColumnDefinitions.Add(new() { Width = new(54, GridUnitType.Star) });
            var right = Box(preview, Bar, 13, 10); right.Margin = new(12, 0, 0, 0);
            Grid.SetColumn(right, 1); area.Add(left, right);
            var done = Btn(L("Fermer", "Close"), Close); done.IsCancel = true;
            issues = Btn("", () => MessageBox.Show(this, string.Join("\n", catalog.Errors.Select(e => e.File + "  ·  " + e.Message)),
                "ZH Atlas", MessageBoxButton.OK, MessageBoxImage.Warning));
            var footer = Docked(done.DockAt(Dock.Right), issues.DockAt(Dock.Right), Txt(
                L("Les choix sont enregistrés sur ce PC. Désactiver un pack laisse les cartes existantes intactes.",
                "Settings are saved on this PC. Disabling a pack keeps existing maps intact."), 12, Muted));
            layout = Docked(header.DockAt(Dock.Top), Box(footer, Bar, 10).DockAt(Dock.Bottom), area);
            progress = Box(busy, PanelBg, 18, 8);
            progress.HorizontalAlignment = HorizontalAlignment.Center; progress.VerticalAlignment = VerticalAlignment.Center;
            progress.Visibility = Visibility.Collapsed;
            Content = new Grid { Background = Brush(Base) }.Add(layout, progress);
            Closing += (_, e) => e.Cancel = loading;
            search.TextChanged += (_, _) => UpdateFilters();
            foreach (var combo in new[] { category, state, origin }) combo.SelectionChanged += (_, _) => UpdateFilters();
            AllowDrop = true;
            Drop += (_, e) =>
            {
                if (!loading && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) _ = InstallAsync(files);
            };
            void UpdateFilters()
            {
                if (filtering) return;
                pageSize = 40;
                list.ScrollToTop(); RefreshResults();
            }
            Reset(null);
        }

        Image PackIcon(string id, double size, ResourcePack pack, ScrollViewer view)
        {
            if (studio.CachedIcon(id) is { } bitmap) return Pic(bitmap, size, size);
            var image = new Image { Width = size, Height = size };
            image.Loaded += (_, _) =>
            {
                if (image.Source != null) return;
                waiting[image] = (id, pack.Id, view);
                ScheduleIcons();
            };
            image.Unloaded += (_, _) => waiting.Remove(image);
            return image;
        }

        void ScheduleIcons()
        {
            if (queued || !IsVisible) return;
            queued = true;
            Dispatcher.InvokeAsync(FillViewports, DispatcherPriority.Background);
        }

        void FillViewports()
        {
            queued = false;
            if (IsVisible)
            {
                foreach (var (image, request) in waiting.ToArray())
                {
                    if (workers >= 2) break;
                    var view = request.View;
                    if (!image.IsVisible || !image.IsDescendantOf(view)) continue;
                    var point = image.TranslatePoint(default, view);
                    if (point.Y >= view.ViewportHeight || point.Y + image.Height <= 0) continue;
                    waiting.Remove(image);
                    _ = LoadVisible(image, request.Id, request.Pack);
                }
            }
            if (workers == 0 && captureBarrier != null) captureBarrier.Continue = false;
        }

        async Task LoadVisible(Image image, string id, string pack)
        {
            workers++;
            try { await studio.SupplyIcon(image, id, pack); }
            finally { workers--; ScheduleIcons(); }
        }

        // Automated captures run synchronously. Pump the same background queue
        // as normal navigation before taking the screenshot, never on user input.
        internal void WaitForVisibleIcons()
        {
            if (!IsVisible) return;
            UpdateLayout();
            captureBarrier = new DispatcherFrame();
            try
            {
                ScheduleIcons();
                Dispatcher.PushFrame(captureBarrier);
            }
            finally { captureBarrier = null; }
            UpdateLayout();
        }

        void Reset(string? focus)
        {
            rowCache.Clear();
            detailCache.Clear();
            displayed = null;
            pageSize = 40;
            filtering = true;
            selected = focus;
            category.ItemsSource = catalog.Packs.Select(p => p.Category).Distinct(StringComparer.CurrentCultureIgnoreCase)
                .Order(StringComparer.CurrentCultureIgnoreCase).Prepend(L("Toutes les catégories", "All categories")).ToList();
            search.Clear();
            state.SelectedIndex = category.SelectedIndex = origin.SelectedIndex = 0;
            filtering = false;
            list.ScrollToTop();
            RefreshResults();
            if (focus != null) Dispatcher.InvokeAsync(() => rows.Children.OfType<FrameworkElement>()
                .FirstOrDefault(c => c.Tag as string == focus)?.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        void Toggle(IEnumerable<ResourcePack> packs, bool on)
        {
            catalog.SetEnabled(packs, on);
            RefreshResults();
        }

        static TextBlock Line(string text, double size, string color, bool bold = false)
        {
            var label = Txt(text, size, color, bold);
            label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis;
            label.Margin = new(4, 1, 4, 2);
            return label;
        }

        void RefreshResults()
        {
            var total = catalog.Packs.Count;
            var active = catalog.Packs.Count(catalog.Enabled);
            summary.Text = $"{active} / {total} " + L("packs actifs", "packs enabled") + "   ·   " +
                catalog.Packs.Sum(p => p.Count).ToString("N0") + L(" ressources", " assets");
            issues.Visibility = catalog.Errors.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            issues.Content = L("Anomalies", "Issues") + $" ({catalog.Errors.Count})";
            results = catalog.Filter(search.Text, category.SelectedIndex > 0 ? (string)category.SelectedItem : null,
                (PackOrigin)origin.SelectedIndex, (PackState)state.SelectedIndex, studio.BundledName).ToArray();
            count.Text = results.Length + (results.Length == 1 ? L(" résultat", " result") : L(" résultats", " results"));
            enable.IsEnabled = results.Any(p => !catalog.Enabled(p));
            disable.IsEnabled = results.Any(catalog.Enabled);
            var chosen = results.FirstOrDefault(p => p.Id == selected) ?? results.FirstOrDefault();
            selected = chosen?.Id;
            if (chosen != null) pageSize = Math.Max(pageSize, Array.IndexOf(results, chosen) + 1);
            DisplayPage();
            Highlight(); Details(chosen);
        }

        void DisplayPage()
        {
            // Filtering retains catalog order. Leave matching rows attached so
            // WPF can reuse their templates, focus, layout and pending icons.
            int index = 0;
            foreach (var pack in results.Take(pageSize))
            {
                bool on = catalog.Enabled(pack);
                if (rowCache.TryGetValue(pack.Id, out var cached) && cached.Active == on)
                {
                    int current = rows.Children.IndexOf(cached.Row);
                    if (current < 0) rows.Children.Insert(index, cached.Row);
                    else if (current > index) rows.Children.RemoveRange(index, current - index);
                    index++;
                    continue;
                }
                var toggle = Btn(on ? L("●  Actif", "●  On") : L("○  Inactif", "○  Off"), () => Toggle([pack], !on), false,
                    (on ? L("Désactiver ", "Disable ") : L("Activer ", "Enable ")) + pack.Name);
                toggle.Tag = pack.Id; toggle.Name = "TogglePack";
                toggle.Foreground = Brush(on ? EnabledInk : Muted);
                toggle.Background = Brush(on ? EnabledFill : Bar);
                toggle.BorderBrush = Brush(on ? EnabledEdge : Edge);
                toggle.Width = 83; toggle.VerticalAlignment = VerticalAlignment.Center;
                var thumb = Box(PackIcon(pack.Stamps.FirstOrDefault() ?? pack.Textures[0], 46, pack, list), "#DAC9AD", 3, 5);
                thumb.Margin = new(0, 0, 7, 0); thumb.Opacity = on ? 1 : .55;
                var label = Col(Line(pack.Name, 14, on ? Ink : Muted, true),
                    Line(pack.Category + "   ·   " + pack.Count + (pack.IsNew ? L("   ·   Nouveau", "   ·   New") : ""), 12, on ? Accent : Muted));
                label.VerticalAlignment = VerticalAlignment.Center;
                var b = Btn(Docked(thumb.DockAt(Dock.Left), label), () =>
                {
                    selected = pack.Id; Highlight(); Details(pack);
                }, false, pack.Name);
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.BorderThickness = new(0); b.Margin = new(0); b.Padding = new(4);
                b.Background = Brushes.Transparent;
                var item = Box(Docked(toggle.DockAt(Dock.Right), b), PanelBg, 4, 8);
                item.Margin = new(0, 0, 3, 6); item.BorderThickness = new(1); item.Tag = pack.Id;
                if (rowCache.Count >= 120) rowCache.Remove(rowCache.Keys.First());
                rowCache[pack.Id] = (item, on);
                rows.Children.Insert(index++, item);
            }
            if (rows.Children.Count == index + 1 && rows.Children[index] is Button && pageSize < results.Length) return;
            if (rows.Children.Count > index) rows.Children.RemoveRange(index, rows.Children.Count - index);
            if (pageSize >= results.Length) return;
            rows.Add(Btn(L("Afficher la suite", "Show more"), () =>
            {
                pageSize += 40;
                DisplayPage();
                Highlight();
            }));
        }

        void Highlight()
        {
            var current = rows.Children.OfType<Border>().FirstOrDefault(b => (string)b.Tag == selected);
            if (highlighted == current) return;
            if (highlighted != null) highlighted.Background = highlighted.BorderBrush = Brush(PanelBg);
            highlighted = current;
            if (current != null)
            {
                current.BorderBrush = Brush(Trim);
                current.Background = Brush(SelectedFill);
            }
        }

        void Details(ResourcePack? pack)
        {
            if (pack != null && displayed == pack && displayedActive == catalog.Enabled(pack)) return;
            displayed = pack;
            displayedActive = pack != null && catalog.Enabled(pack);
            details.Children.Clear(); preview.ScrollToTop();
            if (pack == null)
            {
                details.Add(Txt(L("Aucun pack trouvé", "No packs found"), 20, Ink, true),
                    Txt(L("Essaie un autre mot ou élargis les filtres.", "Try another keyword or broaden the filters."), 13, Muted),
                    Btn(L("Réinitialiser les filtres", "Clear filters"), () => Reset(null)));
                return;
            }
            bool active = catalog.Enabled(pack);
            if (detailCache.TryGetValue((pack.Id, active), out var cached))
            {
                details.Add(cached);
                return;
            }
            var content = Col();
            details.Add(content);
            if (!pack.Personal)
            {
                if (detailCache.Count >= 6) detailCache.Remove(detailCache.Keys.First());
                detailCache[(pack.Id, active)] = content;
            }
            bool texture = pack.Textures.Length > 0;
            var source = pack.Personal ? L("Personnel", "Personal") : pack.Collection;
            content.Add(Txt(source.ToUpperInvariant(), 11, Accent, true), Txt(pack.Name, 21, Ink, true),
                Txt($"{pack.Category}   ·   {pack.Count} " + (texture ? "texture" : L("tampon", "stamp")) + (pack.Count > 1 ? "s" : ""), 13, Muted));
            var actions = Row(Btn(active ? L("Désactiver ce pack", "Disable pack") : L("Activer ce pack", "Enable pack"), () => Toggle([pack], !active), !active));
            if (pack.Personal)
            {
                actions.Add(Btn(L("Modifier", "Edit"), () => Edit(pack)),
                    Btn(L("Désinstaller", "Uninstall"), () => Remove(pack)));
            }
            content.Add(actions);
            bool paint = texture;
            if (!studio.home && active && pack.Personal)
                content.Add(Choice([L("Placer comme tampon", "Place as stamp"), L("Peindre comme texture", "Paint as texture")], 0, i => paint = i == 1));
            content.Add(Head(active && !studio.home ? L("Choisir une ressource", "Pick an asset") : L("Aperçu du contenu", "Pack preview")));
            var tiles = Row();
            var entries = pack.Local?.Assets.ToDictionary(a => a.Id);
            var ids = texture ? pack.Textures : pack.Stamps;
            int start = 0;
            Button more = null!;
            more = Btn(L("Afficher la suite", "Show more"), AddTiles);
            void AddTiles()
            {
                int stop = Math.Min(start + 40, ids.Length);
                for (; start < stop; start++)
                {
                    string id = ids[start];
                    var entry = entries?.GetValueOrDefault(id);
                    string title = entry?.Name ?? studio.BundledName(id);
                    var caption = Line(title, 12, Ink);
                    caption.TextAlignment = TextAlignment.Center;
                    var card = Col(Box(PackIcon(id, pack.Count > 12 ? 69 : 78, pack, preview), "#DAC9AD", 5, 5), caption);
                    card.Width = 106;
                    string tip = string.Join("\n", new[] { title, entry?.Info.Author, entry?.Info.License, entry?.Info.Tags }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                    if (!studio.home && active)
                    {
                        var tile = Btn(card, () => { studio.ChoosePackAsset(pack, id, paint); Close(); }, false, tip);
                        tile.Padding = new(3); tile.Tag = id; tile.Name = "ChooseAsset";
                        tiles.Add(tile);
                    }
                    else
                    {
                        card.Margin = new(6); card.ToolTip = tip; tiles.Add(card);
                    }
                }
                more.Visibility = start < ids.Length ? Visibility.Visible : Visibility.Collapsed;
            }
            content.Add(tiles, more); AddTiles();
            if (pack.Personal && active && !studio.home)
                content.Add(Txt(L("Sélectionner une image en ajoute une copie au projet.", "Selecting an image embeds a copy in your project."), 12, Muted));
        }

        bool Labels(string title, string currentName, string currentCategory, out string name, out string categoryName)
        {
            var n = Field(currentName, 512); var c = Field(currentCategory, 512);
            var existing = Choice(catalog.Packs.Select(a => a.Category).Distinct().Order(), -1);
            existing.SelectionChanged += (_, _) => { if (existing.SelectedItem is string s) c.Text = s; };
            var ok = Dialog(this, title, Col(Head(L("Nom du pack", "Pack name")), n, Head(L("Catégorie", "Category")), c,
                Txt(L("Ou choisir une catégorie existante", "Or choose an existing category"), 12, Muted), existing,
                Txt(L("Utilise uniquement des fichiers dont la licence autorise cet usage.", "Only use files licensed for this purpose."), 12, Muted)),
                () => Nonempty(n));
            name = n.Text.Trim(); categoryName = c.Text.Trim();
            return ok;
        }

        void Edit(ResourcePack pack)
        {
            if (!Labels(L("Modifier le pack", "Edit pack"), pack.Name, pack.Local!.Category, out var name, out var group)) return;
            catalog.Store.Update(pack.Id, name, group);
            catalog.Reload(En); Reset(pack.Id);
        }

        void Remove(ResourcePack pack)
        {
            if (MessageBox.Show(this, L($"Désinstaller « {pack.Name} » de cet ordinateur ? Les fichiers source et les copies intégrées aux projets seront conservés.",
                $"Uninstall “{pack.Name}” from this PC? Original files and copies embedded in projects will be kept."),
                "ZH Atlas", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try { catalog.Store.Remove(pack.Id); }
            finally
            {
                foreach (string id in pack.Stamps)
                {
                    studio.pendingIcons.Remove(id);
                    studio.previews.Remove(id);
                }
                catalog.Reload(En); Reset(null);
            }
        }

        void ChooseFiles(bool packs)
        {
            var dlg = new OpenFileDialog
            {
                Filter = packs ? "ZH Atlas|*.zhpack" : "Images|*.png;*.jpg;*.jpeg;*.webp;*.svg",
                Multiselect = true
            };
            if (dlg.ShowDialog(this) == true) _ = InstallAsync(dlg.FileNames);
        }

        internal async Task InstallAsync(string[] files)
        {
            if (loading || files.Length == 0) return;
            try
            {
                var packages = files.Where(f => f.EndsWith(".zhpack", StringComparison.OrdinalIgnoreCase)).ToArray();
                var images = files.Except(packages).ToArray();
                string name = "", group = "";
                if (images.Length > 0 && !Labels(L("Créer un pack", "Create a pack"), Path.GetFileNameWithoutExtension(images[0]),
                    category.SelectedIndex > 0 ? (string)category.SelectedItem : "", out name, out group)) return;
                loading = true;
                layout.IsEnabled = false;
                progress.Visibility = Visibility.Visible;
                busy.Text = L("Installation des ressources…", "Installing assets…");
                List<string> errors = [];
                string? latest = null;
                await Task.Run(() =>
                {
                    foreach (var file in packages)
                    {
                        try { latest = catalog.Store.InstallPack(file).Id; }
                        catch (Exception e) { errors.Add(Path.GetFileName(file) + " — " + e.Message); }
                    }
                    if (images.Length > 0)
                    {
                        try { latest = catalog.Store.InstallImages(images, name, group).Id; }
                        catch (Exception e) { errors.Add(name + " — " + e.Message); }
                    }
                });
                catalog.Reload(En);
                Reset(latest);
                if (errors.Count > 0 && studio.validation) throw new InvalidDataException(string.Join("\n", errors));
                if (errors.Count > 0) MessageBox.Show(this, string.Join("\n", errors), L("Échecs d’installation", "Installation errors"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception e) when (!studio.validation) { Error(e); }
            finally
            {
                progress.Visibility = Visibility.Collapsed;
                layout.IsEnabled = true; loading = false;
            }
        }
    }
}
