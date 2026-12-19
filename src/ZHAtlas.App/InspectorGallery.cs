using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace ZHAtlas.App;

sealed partial class Studio
{
    string materialQuery = "", materialFilter = "";
    int stampPage, materialPage;
    WeakReference<Map>? galleryDocument;

    void Gallery(StackPanel p, bool paint = false)
    {
        if (!paint) EnsureNames();
        if (galleryDocument == null || !galleryDocument.TryGetTarget(out var previous) || !ReferenceEquals(previous, Map))
        {
            galleryDocument = new(Map);
            materialQuery = materialFilter = "";
            stampPage = materialPage = 0;
        }
        new InspectorGallery(this, paint).Build(p);
    }

    // Only one page is realized at a time. The page stays stable when a splitter
    // moves; thumbnail requests are shared with the Plugins browser.
    sealed class InspectorGallery
    {
        const int PageSize = 12;
        const string Favorites = "#favorites", Category = "#category:";
        static string Imports => L("Imports privés", "Custom images");
        readonly Studio studio;
        readonly bool paint;
        readonly List<ResourcePack> packs;
        readonly List<(string Key, string Title)> scopes = [("", L("Toutes les catégories", "All categories"))];
        readonly List<KeyValuePair<string, string>> personal;
        readonly Dictionary<string, AssetInfo> localInfo;
        readonly List<(string Key, string Name, ResourcePack? Pack)> matches = [];
        readonly UniformGrid tiles = new() { Columns = 3, Name = "GalleryTiles" };
        readonly TextBlock results = Txt("", 11, Muted);
        readonly TextBlock position = Txt("", 12, Ink, true);
        readonly StackPanel current = Col();
        readonly ComboBox scope = new() { Name = "GalleryCategory" }, pack = new() { Name = "GalleryPack" };
        readonly TextBox search;
        readonly Button previous, next, reset;
        readonly TextBlock empty;
        List<ResourcePack> visiblePacks = [];
        bool changing;

        string Active => paint ? studio.texture : studio.stamp;
        int Page
        {
            get => paint ? studio.materialPage : studio.stampPage;
            set { if (paint) studio.materialPage = value; else studio.stampPage = value; }
        }
        string Filter
        {
            get => paint ? studio.materialFilter : studio.collection;
            set { if (paint) studio.materialFilter = value; else studio.collection = value; }
        }
        string ScopeKey => scope.SelectedIndex < 0 ? "" : scopes[scope.SelectedIndex].Key;
        ResourcePack? ChosenPack => pack.SelectedIndex > 0 ? visiblePacks[pack.SelectedIndex - 1] : null;
        string[] Ids(ResourcePack source) => paint && !source.Personal ? source.Textures : source.Stamps;

        public InspectorGallery(Studio studio, bool paint)
        {
            this.studio = studio;
            this.paint = paint;
            packs = studio.Plugins.Packs.Where(p => studio.Plugins.Enabled(p) && Ids(p).Length > 0).ToList();
            personal = studio.PrivateImages().ToList();
            localInfo = packs.Where(p => p.Local != null).SelectMany(p => p.Local!.Assets)
                .DistinctBy(a => a.Id).ToDictionary(a => a.Id, a => a.Info);
            if (studio.Map.Assets.Count > 0) scopes.Add((Imports, Imports));
            if (personal.Any(i => Info(i.Key)?.Favorite == true)) scopes.Add((Favorites, L("Favoris", "Favorites")));
            foreach (string name in packs.Select(p => p.Category).Distinct().Order())
                scopes.Add((Category + name, name));
            foreach (string group in packs.Select(p => p.Collection).Where(c => c.Length > 0).Distinct().Order())
                scopes.Add((group, group));

            search = Field(paint ? studio.materialQuery : studio.stampQuery);
            search.Name = "GallerySearch";
            search.ToolTip = L("Nom, pack, collection, étiquette ou auteur. Entrée choisit le premier résultat.",
                "Name, pack, collection, tag or author. Enter selects the first result.");
            previous = Icon("E76B", L("Page précédente", "Previous page"), "GalleryPrevious", () => { Page--; ShowPage(); });
            next = Icon("E76C", L("Page suivante", "Next page"), "GalleryNext", () => { Page++; ShowPage(); });
            reset = Icon("E711", L("Effacer la recherche et les filtres", "Clear search and filters"), "GalleryReset", () => Reset(false));
            empty = Txt(L("Aucun résultat. Efface les filtres ou active un pack dans Plugins.",
                "No results. Clear the filters or enable a pack in Plugins."), 12, Muted);
        }

        AssetInfo? Info(string id) => studio.Map.Catalog.GetValueOrDefault(id) ?? localInfo.GetValueOrDefault(id);
        string Title(string id) => studio.Map.AssetNames.GetValueOrDefault(id) ??
            studio.names.GetValueOrDefault(id) ?? TextureTitle(id);

        static Button Icon(string glyph, string tooltip, string name, Action click)
        {
            var button = Btn(IconText(glyph, 13), click, tip: tooltip);
            button.Name = name;
            button.Padding = new(5, 4, 5, 4);
            AutomationProperties.SetName(button, tooltip);
            return button;
        }

        static TextBlock Caption(string text, string color = Ink, bool bold = false)
        {
            var label = Txt(text, 12, color, bold);
            label.TextWrapping = TextWrapping.NoWrap;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            label.Margin = new(4, 1, 4, 1);
            return label;
        }

        public void Build(StackPanel host)
        {
            var plugins = Icon("E713", L("Gérer les packs", "Manage packs"), "GalleryPlugins", studio.PluginsDialog);
            var actions = Row(plugins);
            if (!paint)
            {
                actions.Children.Insert(0, Icon("E8B5", L("Importer des images ou un pack", "Import images or a pack"),
                    "GalleryImport", studio.ImportGalleryImages));
                actions.Add(Icon("E72D", L("Créer un pack .zhpack", "Create a .zhpack file"), "GalleryExport", studio.ExportGalleryImages));
            }
            var heading = Caption(paint ? L("Matières", "Materials") : L("Bibliothèque", "Library"), Accent, true);
            host.Add(Docked(actions.DockAt(Dock.Right), heading), current);
            ShowCurrent();
            if (paint)
            {
                var solid = Btn(L("Couleur unie", "Solid color"), () => { studio.texture = ""; studio.ToolPanel(); }, Active.Length == 0);
                solid.Padding = new(4, 5, 4, 5);
                if (Active.Length == 0) { host.Add(solid); studio.ColorField(host); }
                else
                {
                    var scale = Btn(L("Motif…", "Pattern…"), studio.PatternDialog, tip: L("Échelle et décalage", "Scale and offset"));
                    scale.Padding = solid.Padding;
                    host.Add(new UniformGrid { Columns = 2 }.Add(solid, scale));
                }
            }

            var hint = Caption(L("Rechercher…", "Search…"), Muted);
            hint.Margin = new(10, 0, 10, 0);
            hint.IsHitTestVisible = false;
            void Prompt() => hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Prompt();
            AutomationProperties.SetName(search, L("Rechercher une ressource", "Search assets"));
            AutomationProperties.SetName(scope, L("Catégorie ou collection", "Category or collection"));
            AutomationProperties.SetName(pack, L("Pack de ressources", "Asset pack"));
            var searchBox = new Grid();
            searchBox.Add(search, hint);
            scope.ItemsSource = scopes.Select(s => s.Title).ToArray();
            var selected = packs.Find(p => p.Id == Filter);
            scope.SelectedIndex = Math.Max(0, scopes.FindIndex(s => s.Key == (selected == null ? Filter : Category + selected.Category)));
            UpdatePacks(selected);
            scope.Visibility = scopes.Count > 2 ? Visibility.Visible : Visibility.Collapsed;
            scope.SelectionChanged += (_, _) => { if (!changing) { UpdatePacks(null); Find(); } };
            pack.SelectionChanged += (_, _) => { if (!changing) Find(); };
            search.TextChanged += (_, _) => { Prompt(); if (!changing) Find(); };
            search.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape && search.Text.Length > 0) { search.Clear(); e.Handled = true; }
                if (e.Key == Key.Enter && matches.Count > 0)
                {
                    e.Handled = true;
                    var first = matches[Page * PageSize];
                    Safe(() => Pick(first.Key, first.Pack));
                }
            };
            var paging = Row(previous, position, next);
            host.Add(Docked(reset.DockAt(Dock.Right), searchBox), scope, pack, Docked(paging.DockAt(Dock.Right), results), tiles, empty);
            tiles.SizeChanged += (_, e) =>
            {
                int columns = e.NewSize.Width switch { >= 309 => 4, >= 219 => 3, _ => 2 };
                if (tiles.Columns != columns) tiles.Columns = columns;
            };
            if (!paint) host.Add(Txt(L("Glisse pour ajuster et relâche pour poser. Maj + molette règle la taille, Ctrl + molette la rotation. Clic droit pour retirer.",
                "Drag to adjust and release to place. Shift + wheel scales, Ctrl + wheel rotates. Right-click to delete."), 12, Muted));
            Find(false);
        }

        void UpdatePacks(ResourcePack? selected)
        {
            changing = true;
            var key = ScopeKey;
            visiblePacks = packs.Where(p => key == "" || key == Category + p.Category || key == p.Collection).ToList();
            pack.ItemsSource = visiblePacks.Select(p => p.Name).Prepend(L("Tous les packs", "All packs")).ToList();
            pack.SelectedIndex = selected == null ? 0 : visiblePacks.IndexOf(selected) + 1;
            pack.Visibility = visiblePacks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            changing = false;
        }

        void Reset(bool reveal)
        {
            changing = true;
            scope.SelectedIndex = 0;
            search.Clear();
            UpdatePacks(null);
            Find(reveal: reveal);
            if (!reveal) search.Focus();
        }

        void Find(bool rewind = true, bool reveal = false)
        {
            if (studio.player || studio.home) return;
            if (rewind) Page = 0;
            var selected = ChosenPack;
            scope.ToolTip = scope.SelectedItem;
            pack.ToolTip = pack.SelectedItem;
            Filter = selected?.Id ?? ScopeKey;
            if (paint) studio.materialQuery = search.Text; else studio.stampQuery = search.Text;
            var words = search.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var culture = CultureInfo.CurrentCulture.CompareInfo;
            bool Accept(string id, string name, ResourcePack? owner, AssetInfo? info)
            {
                if (words.Length == 0) return true;
                var value = $"{name} {id} {studio.translatedNames.GetValueOrDefault(id)} {owner?.Name} {owner?.Category} {owner?.Collection} {info?.Tags} {info?.Author} {info?.Collection}";
                foreach (string word in words)
                    if (culture.IndexOf(value, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0) return false;
                return true;
            }

            matches.Clear();
            var seen = new HashSet<string>();
            if (selected == null && (ScopeKey == "" || ScopeKey == Imports || ScopeKey == Favorites))
            {
                foreach (var (id, name) in personal)
                {
                    var owner = studio.Plugins.FindActive(id);
                    var info = Info(id);
                    if (ScopeKey == Imports && !studio.Map.Assets.ContainsKey(id) ||
                        ScopeKey == Favorites && info?.Favorite != true) continue;
                    if (Accept(id, name, owner, info) && seen.Add(id)) matches.Add((id, name, owner));
                }
            }
            foreach (var source in visiblePacks)
            {
                if (selected != null && source != selected) continue;
                if (source.Local is { } local)
                {
                    foreach (var item in local.Assets)
                    {
                        string name = studio.Map.AssetNames.GetValueOrDefault(item.Id) ?? item.Name;
                        if (!seen.Contains(item.Id) && Accept(item.Id, name, source, Info(item.Id)) && seen.Add(item.Id))
                            matches.Add((item.Id, name, source));
                    }
                }
                else foreach (string id in Ids(source))
                {
                    string name = Title(id);
                    if (Accept(id, name, source, null) && seen.Add(id)) matches.Add((id, name, source));
                }
            }
            if (words.Length != 0 && matches.Count > 1)
            {
                // An exact name in either language wins over collection metadata.
                // Stable sorting keeps the curator's order within the same score.
                const CompareOptions compare = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
                var phrase = search.Text.Trim();
                int Rank(string name)
                {
                    if (culture.Compare(name, phrase, compare) == 0) return 4;
                    if (culture.IsPrefix(name, phrase, compare)) return 3;
                    return words.All(word => culture.IndexOf(name, word, compare) >= 0) ? 2 : 0;
                }
                var ranked = matches.OrderByDescending(m => Math.Max(Rank(m.Name),
                    Rank(studio.translatedNames.GetValueOrDefault(m.Key) ?? ""))).ToArray();
                matches.Clear();
                matches.AddRange(ranked);
            }
            if (reveal) Page = Math.Max(0, matches.FindIndex(m => m.Key == Active)) / PageSize;
            ShowPage();
            if (reveal && tiles.Children.OfType<Button>().FirstOrDefault(b => (string?)b.Tag == Active) is { } target)
                target.Dispatcher.BeginInvoke(() => { if (target.IsVisible && !studio.player) target.BringIntoView(); });
        }

        void ShowPage()
        {
            int count = matches.Count;
            int total = Math.Max(1, (count + PageSize - 1) / PageSize);
            Page = Math.Clamp(Page, 0, total - 1);
            results.Text = $"{count:N0} " + (count == 1 ? L("résultat", "result") : L("résultats", "results"));
            position.Text = $"{Page + 1} / {total}";
            previous.IsEnabled = Page > 0;
            next.IsEnabled = Page + 1 < total;
            reset.IsEnabled = search.Text.Length > 0 || Filter.Length > 0;
            empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            tiles.Children.Clear();
            foreach (var (id, name, source) in matches.Skip(Page * PageSize).Take(PageSize))
                tiles.Add(Tile(id, name, source));
        }

        void Pick(string id, ResourcePack? source)
        {
            if (studio.player || studio.home) return;
            bool embedded = studio.Map.Assets.ContainsKey(id);
            studio.IncludeImage(id, source);
            if (paint) studio.texture = id;
            else if (studio.mass && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                if (id != studio.stamp && !studio.variants.Add(id)) studio.variants.Remove(id);
            }
            else
            {
                studio.stamp = id;
                studio.variants.Clear();
                if (Info(id) is { } info) studio.stampSize = info.Width;
                else if (studio.adaptiveStamps) studio.stampSize = studio.SuggestedSize(id);
            }
            if (paint || embedded || studio.Map.Assets.ContainsKey(id)) studio.ToolPanel();
            else
            {
                if (studio.adaptiveStamps && studio.sizeControl != null)
                {
                    studio.sizeControl.Value = studio.stampSize;
                    studio.adaptiveStamps = true;
                    if (studio.adaptControl != null) studio.adaptControl.IsChecked = true;
                }
                ShowCurrent(); ShowPage();
            }
            studio.Overlay();
        }

        Image Artwork(string id, ResourcePack? source, double height)
        {
            var picture = new Image
            {
                Height = height, Stretch = paint ? Stretch.UniformToFill : Stretch.Uniform,
                ClipToBounds = true, Source = studio.CachedIcon(id)
            };
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            if (picture.Source == null)
                picture.Loaded += async (_, _) =>
                {
                    if (!studio.player && !studio.home && picture.Source == null)
                        await studio.SupplyIcon(picture, id, source?.Id);
                };
            return picture;
        }

        void ShowCurrent()
        {
            current.Children.Clear();
            if (Active.Length == 0) return;
            var source = studio.Plugins.FindActive(Active);
            string name = Title(Active);
            string subtitle = source?.Name ?? Imports;
            if (!paint && studio.mass && studio.variants.Count > 0)
                subtitle = $"{studio.variants.Count + 1} " + L("variantes", "variants");
            var icon = Box(Artwork(Active, source, 34), "#DACFB9", 2, 3);
            icon.Width = 41;
            var text = Col(Caption(name, Ink, true), Caption(subtitle, Accent));
            var select = Btn(Docked(icon.DockAt(Dock.Left), text), () => Reset(true),
                tip: name + Environment.NewLine + L("Retrouver cette ressource", "Show this asset in the gallery"));
            select.Name = "GalleryCurrent";
            select.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            select.Padding = new(4);
            select.Background = Brush(Bar);
            select.BorderBrush = Brush(ActionFill);
            AutomationProperties.SetName(select, L("Ressource active", "Active asset") + " · " + name);
            if (!paint && studio.Map.Assets.ContainsKey(Active))
            {
                var edit = Icon("E70F", L("Fiche de la ressource", "Asset details"), "GalleryDetails", studio.AssetProperties);
                current.Add(Docked(edit.DockAt(Dock.Right), select));
            }
            else current.Add(select);
        }

        Button Tile(string id, string name, ResourcePack? source)
        {
            bool active = Active == id;
            bool selected = active || !paint && studio.mass && studio.variants.Contains(id);
            var image = Artwork(id, source, 57);
            var plate = new Grid { ClipToBounds = true };
            plate.Add(Box(image, "#DACFB9", paint ? 0 : 3, 3));
            if (selected || Info(id)?.Favorite == true)
            {
                var mark = Box(IconText(selected ? "E73E" : "E735", 11), selected ? ActionFill : Bar, 2, 3);
                if (selected) ((TextBlock)mark.Child).Foreground = Brushes.White;
                mark.HorizontalAlignment = HorizontalAlignment.Right;
                mark.VerticalAlignment = VerticalAlignment.Top;
                plate.Add(mark);
            }
            var title = Txt(name, 11, Ink, selected);
            title.Height = 29;
            title.LineHeight = 14;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.TextAlignment = TextAlignment.Center;
            title.Margin = new(0, 3, 0, 0);
            var tile = Btn(Col(plate, title), () => Pick(id, source));
            tile.Name = "GalleryPick";
            tile.Tag = id;
            tile.Padding = new(2);
            tile.BorderThickness = new(2);
            tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            tile.Background = Brush(selected ? SelectedFill : Bar);
            tile.BorderBrush = Brush(selected ? Accent : Edge);
            AutomationProperties.SetName(tile, selected ? name + " · " + L("Sélection", "Selected") : name);
            AutomationProperties.SetHelpText(tile, source?.Name ?? Imports);

            // Bind to the same decoded pixels. No second file access on hover.
            var enlarged = new Image { Width = 138, Height = 105, Stretch = Stretch.Uniform };
            enlarged.SetBinding(Image.SourceProperty, new Binding(nameof(Image.Source)) { Source = image });
            var preview = Col(Box(enlarged, "#DACFB9", 6, 4), Txt(name, 13, Ink, true), Txt(source?.Name ?? Imports, 11, Accent));
            preview.Width = 178;
            var tooltip = new ToolTip { Content = preview, Background = Brush(Bar), BorderBrush = Brush(Edge) };
            tile.ToolTip = tooltip;
            tile.Unloaded += (_, _) => tooltip.IsOpen = false;
            ToolTipService.SetInitialShowDelay(tile, 350);
            return tile;
        }
    }
}
