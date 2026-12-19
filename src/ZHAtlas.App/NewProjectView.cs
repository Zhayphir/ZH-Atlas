using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using SkiaSharp;

namespace ZHAtlas.App;

sealed class NewProjectView : Window
{
    sealed record Preset(string Label, string Art, int Width, int Height, string Surface = "ocean", bool Grid = false);

    readonly Preset[] presets =
    [
        new(L("Monde", "World"), "compass", 2400, 1600),
        new("Continent", "peak", 3072, 2048),
        new(L("Région", "Region"), "forest", 2048, 1536),
        new(L("Politique", "Political"), "guild-hall", 2560, 1440, "parchment"),
        new(L("Royaume", "Kingdom"), "castle", 2400, 1800),
        new(L("Ville", "City"), "city", 2048, 2048, "cobble"),
        new("Village", "alpine-village", 1500, 1200),
        new(L("Bataille", "Battle"), "fort", 2000, 1500, "grass", true),
        new(L("Donjon", "Dungeon"), "bone-portal", 1800, 1800, "dungeon", true),
        new(L("Intérieur", "Interior"), "tavern", 1200, 900, "wood", true),
        new("Maritime", "ship", 2800, 1600),
        new(L("Personnalisée", "Custom"), "library", 0, 0)
    ];
    readonly (int w, int h)[] ratios = [(1, 1), (3, 2), (4, 3), (16, 9), (2, 3)];
    readonly TextBox mapName = Field(L("Terres inconnues", "Uncharted lands"));
    readonly TextBox width = Field("2400"), height = Field("1600"), seed = Field("42");
    readonly TextBlock orientation = Txt("", 12, Accent, true), description = Txt("", 12, Muted);
    readonly TextBlock validation = Txt("", 12, Muted), previewState = Txt("", 13, Ink, true);
    readonly CheckBox records = Check(L("Créer les fiches et territoires des royaumes", "Create kingdom records and territories"), true);
    readonly UniformGrid cards = new() { Columns = 3 };
    readonly StackPanel generation = Col();
    readonly List<Slider> parameters = [];
    readonly UniformGrid aspect = new() { Rows = 1 };
    readonly FormatPreview preview = new() { Height = 222 };
    readonly Button blank, generate, create;
    readonly ComboBox formats;
    readonly Grid body;
    readonly SemaphoreSlim jobs = new(1, 1);
    int preset, revision;
    bool procedural, updating, closed, busy;
    Map? prepared;
    public Map? Project { get; private set; }

    public NewProjectView(Window owner)
    {
        Owner = owner;
        Title = L("Nouvelle carte", "New map");
        Icon = owner.Icon;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = Math.Min(910, SystemParameters.WorkArea.Width - 12);
        Height = Math.Min(652, SystemParameters.WorkArea.Height - 12);
        MinWidth = Math.Min(740, Width);
        MinHeight = Math.Min(470, Height);
        Background = Brush(Bar);
        Foreground = Brush(Ink);
        UseLayoutRounding = true;

        blank = Btn(L("Carte vierge", "Blank map"), () => Mode(false));
        generate = Btn(L("Générer un monde", "Generate a world"), () => Mode(true));
        mapName.Name = "NewMapName";
        width.Name = "NewWidth";
        height.Name = "NewHeight";
        generate.Name = "GenerateMode";
        previewState.Name = "PreviewState";
        seed.Name = "WorldSeed";
        blank.Name = "BlankMode";
        var modes = Box(Row(blank, generate), Base, 3, 9);
        modes.VerticalAlignment = VerticalAlignment.Center;
        var header = Docked(modes.DockAt(Dock.Right), Row(Logo(35), Txt(Title, 23, Ink, true)));
        header.Margin = new(2, 0, 2, 17);

        formats = Choice(presets.Select(p => p.Width == 0 ? p.Label : $"{p.Label}   ·   {p.Width} × {p.Height}"), 0,
            i => { if (!updating) Choose(i); });
        AutomationProperties.SetName(formats, L("Format de départ", "Starting format"));
        for (int i = 0; i < presets.Length; i++)
        {
            var p = presets[i];
            int index = i;
            string path = Path.Combine(Library, "zh-" + p.Art + ".png");
            var art = File.Exists(path) ? Pic(Decode(File.ReadAllBytes(path), 96), 58, 42) : Logo(40);
            var title = Txt(p.Label, 12, Ink, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new(0, 3, 0, 0);
            var card = Btn(Col(art, title), () => Choose(index), false,
                p.Width == 0 ? L("Conserver les dimensions", "Keep current dimensions") : $"{p.Width} × {p.Height} px");
            card.Padding = new(2, 6, 2, 6);
            card.Margin = new(3);
            AutomationProperties.SetName(card, p.Label);
            cards.Add(card);
        }
        GenerationControls();
        var presetTitle = Head(L("Modèle", "Template"));
        var templates = Col(presetTitle, cards);
        var left = Col(Txt(L("Nom de la carte", "Map name"), 13, Ink, true), mapName, templates, generation);
        mapName.Loaded += (_, _) => { mapName.Focus(); mapName.SelectAll(); };
        AutomationProperties.SetName(mapName, L("Nom de la carte", "Map name"));
        generation.IsVisibleChanged += (_, _) => presetTitle.Visibility = procedural ? Visibility.Collapsed : Visibility.Visible;

        var stage = new Grid { Background = Brush("#121218"), ClipToBounds = true };
        previewState.HorizontalAlignment = HorizontalAlignment.Center;
        stage.Add(preview, previewState);
        var info = Docked(orientation.DockAt(Dock.Right), Txt(L("Aperçu", "Preview"), 13, Ink, true));
        info.Margin = new(0, 0, 0, 7);
        var artboard = Box(Col(info, stage, description), PanelBg, 11, 9);
        artboard.BorderBrush = Brush(Edge);
        artboard.BorderThickness = new(1);
        description.Margin = new(4, 10, 4, 1);
        var swap = Btn("⇄", () => SetSize(height.Text, width.Text), false,
            L("Inverser largeur et hauteur", "Swap width and height"));
        swap.Name = "SwapDimensions";
        swap.Width = 43;
        swap.Margin = new(7, 0, 7, 2);
        swap.VerticalAlignment = VerticalAlignment.Bottom;
        swap.Height = 32;
        swap.FontSize = 18;
        swap.Padding = new(1);
        AutomationProperties.SetName(swap, swap.ToolTip.ToString()!);
        StackPanel Axis(string label, TextBox value)
        {
            AutomationProperties.SetName(value, label);
            return Col(Txt(label, 12, Ink, true), value);
        }
        var axes = Columns(Axis(L("Largeur (px)", "Width (px)"), width), swap,
            Axis(L("Hauteur (px)", "Height (px)"), height));
        axes.Margin = new(0, 9, 0, 4);
        foreach (var ratio in ratios)
        {
            var b = Btn($"{ratio.w}:{ratio.h}", () => ApplyRatio(ratio));
            b.Padding = new(3, 6, 3, 6);
            aspect.Add(b);
        }
        var right = Col(artboard, axes, Txt(L("Proportions", "Aspect ratio"), 12, Ink, true), aspect);
        body = Columns(Scroll(left), new Border { Width = 22 }, Scroll(right));

        create = Btn("", () => _ = CreateMap(), true);
        create.MinWidth = 142; create.IsDefault = true;
        var cancel = Btn(L("Annuler", "Cancel"), () => DialogResult = false);
        cancel.IsCancel = true;
        var footer = Docked(Row(cancel, create).DockAt(Dock.Right), validation);
        var bottom = new Border
        {
            BorderBrush = Brush(Edge), BorderThickness = new(0, 1, 0, 0),
            Padding = new(0, 12, 0, 0), Margin = new(0, 13, 0, 0), Child = footer
        };
        Content = Box(Docked(header.DockAt(Dock.Top), bottom.DockAt(Dock.Bottom), body), Bar, 22);
        Closed += (_, _) => { closed = true; revision++; };
        foreach (var box in new[] { width, height, seed }) box.TextChanged += (_, _) => Refresh();
        mapName.TextChanged += (_, _) => ValidateInputs();
        Mode(false);
    }

    static Grid Columns(UIElement a, FrameworkElement middle, UIElement b)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        Grid.SetColumn(middle, 1);
        Grid.SetColumn(b, 2);
        row.Add(a, middle, b);
        return row;
    }

    void GenerationControls()
    {
        AutomationProperties.SetName(seed, L("Graine", "Seed"));
        var random = Btn(L("Au hasard", "Randomize"), () => seed.Text = Random.Shared.Next().ToString());
        generation.Add(Head(L("Format de départ", "Starting format")), formats, Head(L("Graine", "Seed")),
            Docked(random.DockAt(Dock.Right), seed));
        var main = new UniformGrid { Columns = 2, Margin = new(0, 6, 0, 0) };
        var extra = new UniformGrid { Columns = 2, Visibility = Visibility.Collapsed };
        Slider Parameter(Panel group, string title, int value, int min = 0, int max = 100)
        {
            var slider = Range(value, min, max);
            AutomationProperties.SetName(slider, title);
            parameters.Add(slider);
            group.Add(ScaleField(title, slider, _ => Refresh()));
            return slider;
        }
        Parameter(main, "Continents", 3, 1, 10);
        Parameter(main, L("Terres (%)", "Land (%)"), 45, 10, 85);
        Parameter(main, L("Îles", "Islands"), 9, 0, 60);
        Parameter(main, L("Forêts", "Forests"), 60);
        Parameter(main, L("Villes", "Cities"), 8, 0, 40);
        var kingdoms = Parameter(main, L("Royaumes", "Kingdoms"), 3, 0, 10);
        Parameter(extra, L("Température", "Temperature"), 50);
        Parameter(extra, L("Humidité", "Humidity"), 50);
        Parameter(extra, L("Niveau marin", "Sea level"), 50);
        Parameter(extra, L("Relief", "Elevation"), 50);
        Parameter(extra, L("Érosion thermique", "Thermal erosion"), 0);
        kingdoms.ValueChanged += (_, _) => records.IsEnabled = kingdoms.Value > 0;
        records.Click += (_, _) => Refresh();
        var more = new Button();
        string caption = L("Climat et relief", "Climate and terrain");
        more.Content = "＋  " + caption;
        more.Click += (_, _) =>
        {
            bool open = extra.Visibility != Visibility.Visible;
            extra.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            more.Content = (open ? "−  " : "＋  ") + caption;
            if (open) _ = Dispatcher.InvokeAsync(() => extra.BringIntoView());
        };
        generation.Add(main, records, more, extra);
    }

    static void Highlight(Button b, bool selected)
    {
        b.Background = Brush(selected ? "#49375E" : "#25252E");
        b.BorderBrush = Brush(selected ? "#BA98E6" : Edge);
        b.Foreground = Brush(selected ? "#F5EDFF" : Ink);
    }

    void Mode(bool world)
    {
        procedural = world;
        Highlight(blank, !world);
        Highlight(generate, world);
        cards.Visibility = world ? Visibility.Collapsed : Visibility.Visible;
        generation.Visibility = world ? Visibility.Visible : Visibility.Collapsed;
        create.Content = world ? L("Générer la carte", "Generate map") : L("Créer la carte", "Create map");
        Refresh();
    }

    void Choose(int index)
    {
        preset = index;
        updating = true;
        formats.SelectedIndex = index;
        var p = presets[index];
        if (p.Width != 0) { width.Text = p.Width.ToString(); height.Text = p.Height.ToString(); }
        updating = false;
        Refresh();
    }

    void ApplyRatio((int w, int h) ratio)
    {
        if (!int.TryParse(width.Text, out int w)) w = 2400;
        double factor = (double)ratio.h / ratio.w;
        w = Math.Clamp(w, Math.Max(64, (int)Math.Ceiling(64 / factor)), Math.Min(16384, (int)Math.Floor(16384 / factor)));
        SetSize(w.ToString(), Math.Round(w * factor).ToString());
    }

    void SetSize(string x, string y)
    {
        updating = true;
        width.Text = x; height.Text = y;
        updating = false;
        Refresh();
    }

    bool ValidateInputs()
    {
        if (busy) return false;
        bool goodWidth = int.TryParse(width.Text, out int w) && w is >= 64 and <= 16384;
        bool goodHeight = int.TryParse(height.Text, out int h) && h is >= 64 and <= 16384;
        bool goodName = !string.IsNullOrWhiteSpace(mapName.Text);
        bool goodSeed = !procedural || int.TryParse(seed.Text, out _);
        void State(TextBox box, bool ok) => box.BorderBrush = Brush(ok ? "#484653" : "#FC9484");
        State(mapName, goodName); State(width, goodWidth); State(height, goodHeight); State(seed, goodSeed);
        string? message = !goodName ? L("Saisis un nom.", "Enter a name.") :
            !goodWidth || !goodHeight ? L("Chaque dimension doit être comprise entre 64 et 16 384 px.", "Each dimension must be between 64 and 16,384 px.") :
            !goodSeed ? L("La graine doit être un entier signé sur 32 bits.", "Enter a signed 32-bit integer for the seed.") : null;
        validation.Text = message ?? $"{w} × {h} px    ·    {(w * (double)h / 1_000_000):0.##} Mpx";
        validation.Foreground = Brush(message == null ? Muted : "#FFAB9E");
        create.IsEnabled = message == null;
        return goodWidth && goodHeight && goodSeed;
    }

    void Refresh()
    {
        if (updating || busy || closed) return;
        int ticket = ++revision;
        prepared = null;
        for (int i = 0; i < cards.Children.Count; i++) Highlight((Button)cards.Children[i], preset == i);
        bool valid = ValidateInputs();
        int w = valid ? Number(width) : 0, h = valid ? Number(height) : 0;
        for (int i = 0; i < ratios.Length; i++)
            Highlight((Button)aspect.Children[i], valid && Math.Round(w * (double)ratios[i].h / ratios[i].w) == h);
        preview.Set(w, h, null, false);
        if (!valid)
        {
            orientation.Text = description.Text = "";
            previewState.Text = L("Format à vérifier", "Check the settings");
            return;
        }
        int a = w, b = h;
        while (b != 0) (a, b) = (b, a % b);
        orientation.Text = (w == h ? L("Carré", "Square") : w > h ? L("Paysage", "Landscape") : "Portrait") + $"    {w / a}:{h / a}";
        previewState.Text = "";
        if (procedural)
        {
            // The generator uses width and height only. Do not show a conflicting template size.
            updating = true;
            int same = Array.FindIndex(presets, p => p.Width == w && p.Height == h);
            formats.SelectedIndex = preset >= 0 && presets[preset].Width == w && presets[preset].Height == h
                ? preset : same >= 0 ? same : presets.Length - 1;
            updating = false;
            description.Text = L("Monde généré", "Generated world") + "   ·   " + L("Graine ", "Seed ") + seed.Text.Trim();
            previewState.Text = L("Calcul du monde…", "Building world…");
            _ = GeneratePreview(ticket);
        }
        else
        {
            var p = presets[preset];
            string surface = p.Surface switch
            {
                "dungeon" => L("Sol de donjon", "Dungeon floor"), "wood" => L("Bois", "Wood"),
                "grass" => L("Herbe", "Grass"), "cobble" => L("Pavés", "Cobblestone"),
                "parchment" => L("Parchemin", "Parchment"), _ => L("Océan", "Ocean")
            };
            description.Text = surface + "   ·   " + (p.Grid ? L("Grille carrée de 50 px", "50 px square grid") : L("Sans grille", "No grid"));
            _ = BlankPreview(ticket, w, h, p);
        }
    }

    async Task BlankPreview(int ticket, int w, int h, Preset p)
    {
        try
        {
            // The outline and the grid respond immediately. A late texture
            // cannot replace another preset or the generated world's preview.
            preview.Set(w, h, null, p.Grid);
            previewState.Text = L("Préparation du fond…", "Preparing background…");
            var tile = await preview.Tile(p.Surface);
            if (ticket != revision) return;
            var image = await Task.Run(() => FormatPreview.Sample(tile, w, h));
            if (ticket != revision) return;
            preview.Set(w, h, image, p.Grid);
            previewState.Text = "";
        }
        catch (Exception ex)
        {
            if (ticket == revision) previewState.Text = L("Aperçu indisponible", "Preview unavailable") + " · " + ex.Message;
        }
    }

    Func<Map> GenerationRequest()
    {
        int w = Number(width), h = Number(height), value = Number(seed, int.MinValue, int.MaxValue);
        bool territories = records.IsChecked == true;
        var v = parameters.Select(p => (int)p.Value).ToArray();
        return () => Generator.Generate("Atlas", w, h, value, v[0], v[1], v[2], v[3], v[4], v[5],
            v[6], v[7], v[8], v[9], territories, v[10]);
    }

    async Task GeneratePreview(int ticket)
    {
        // Only the newest settings may publish a map. Serialize the bounded
        // preview renders, including when a user changes sliders continuously.
        await Task.Delay(300);
        if (ticket != revision) return;
        await jobs.WaitAsync();
        try
        {
            if (ticket != revision) return;
            var build = GenerationRequest();
            var (map, png) = await Task.Run(() =>
            {
                var result = build();
                return (result, Exporter.Preview(result, 640));
            });
            if (ticket != revision) return;
            preview.Set(map.Width, map.Height, Decode(png), false);
            previewState.Text = "";
            prepared = map;
        }
        catch (Exception ex)
        {
            if (ticket == revision) previewState.Text = L("Aperçu indisponible", "Preview unavailable") + " · " + ex.Message;
        }
        finally { jobs.Release(); }
    }

    async Task CreateMap()
    {
        if (busy || closed || !ValidateInputs() || !create.IsEnabled) return;
        try
        {
            string title = Nonempty(mapName);
            var p = presets[preset];
            ++revision;
            busy = true;
            body.IsEnabled = blank.IsEnabled = generate.IsEnabled = create.IsEnabled = false;
            if (!procedural)
                Project = new Map
                {
                    Name = title, Width = Number(width), Height = Number(height), Ocean = p.Surface,
                    Grid = p.Grid ? GridKind.Square : GridKind.None, Cell = 50
                };
            else
            {
                validation.Text = L("Génération du monde…", "Generating world…");
                var map = prepared ?? await Task.Run(GenerationRequest());
                if (closed) return;
                map.Name = title;
                Project = map;
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            if (closed) return;
            busy = false;
            body.IsEnabled = blank.IsEnabled = generate.IsEnabled = true;
            Refresh();
            Error(ex);
        }
    }

    sealed class FormatPreview : FrameworkElement
    {
        // Pigments wraps at 512 texels. TexturePreview shows only an excerpt
        // intended for swatches, so it cannot be used as a repeating tile.
        const int Period = 512;
        readonly Dictionary<string, Task<byte[]>> textures = new() { ["ocean"] = RenderTile("ocean") };
        int w, h;
        BitmapSource? image;
        bool grid;

        public Task<byte[]> Tile(string material)
        {
            if (!textures.TryGetValue(material, out var tile))
                textures[material] = tile = RenderTile(material);
            return tile;
        }

        static Task<byte[]> RenderTile(string material) => Task.Run(() =>
        {
            var map = new Map { Width = Period, Height = Period, Ocean = material };
            using var renderer = new MapRenderer();
            using var bmp = new SKBitmap(Period, Period, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(bmp))
                renderer.Draw(canvas, WorldAtlas.Project(map, false), grid: false);
            return bmp.GetPixelSpan().ToArray();
        });

        // One continuous shader pass avoids WPF rounding each repeated tile
        // at a fractional device position. No map-size bitmap, even at 16K.
        public static BitmapSource Sample(byte[] source, int width, int height)
        {
            double scale = Math.Min(1d, 768d / Math.Max(width, height));
            int x = Math.Max(1, (int)Math.Round(width * scale));
            int y = Math.Max(1, (int)Math.Round(height * scale));
            using var tile = new SKBitmap(Period, Period, SKColorType.Bgra8888, SKAlphaType.Premul);
            source.AsSpan().CopyTo(tile.GetPixelSpan());
            tile.SetImmutable();
            using var bmp = new SKBitmap(x, y, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var shader = tile.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat,
                new SKSamplingOptions(SKFilterMode.Linear), SKMatrix.CreateScale(x / (float)width, y / (float)height));
            using var paint = new SKPaint { Shader = shader };
            using (var canvas = new SKCanvas(bmp)) canvas.DrawPaint(paint);
            var result = BitmapSource.Create(x, y, 96, 96, PixelFormats.Pbgra32, null,
                bmp.GetPixelSpan().ToArray(), bmp.RowBytes);
            result.Freeze();
            return result;
        }

        public void Set(int width, int height, BitmapSource? source, bool square)
        {
            w = width; h = height; image = source; grid = square;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            var marks = new Pen(Brush("#35313F"), 1);
            for (int i = 12; i < ActualWidth; i += 12)
                dc.DrawLine(marks, new(i, 0), new(i, i % 60 == 0 ? 10 : 5));
            for (int i = 12; i < ActualHeight; i += 12)
                dc.DrawLine(marks, new(0, i), new(i % 60 == 0 ? 10 : 5, i));
            if (w == 0 || h == 0 || ActualHeight <= 36 || ActualWidth <= 36) return;
            double scale = Math.Min((ActualWidth - 36) / w, (ActualHeight - 36) / h);
            var box = new Rect((ActualWidth - w * scale) / 2, (ActualHeight - h * scale) / 2, w * scale, h * scale);
            if (image != null) dc.DrawImage(image, box);
            if (grid && 50 * scale >= 2)
            {
                var lines = new Pen(Brush("#65332D36"), .8);
                for (int i = 50; i < w; i += 50)
                    dc.DrawLine(lines, new(box.Left + i * scale, box.Top), new(box.Left + i * scale, box.Bottom));
                for (int i = 50; i < h; i += 50)
                    dc.DrawLine(lines, new(box.Left, box.Top + i * scale), new(box.Right, box.Top + i * scale));
            }
            dc.DrawRectangle(null, new Pen(Brush("#887398"), 1), box);
            var edge = new Pen(Brush("#DCC3FD"), 2);
            foreach (var p in new[] { box.TopLeft, box.TopRight, box.BottomLeft, box.BottomRight })
            {
                dc.DrawLine(edge, p, p + new Vector(p.X == box.Left ? 8 : -8, 0));
                dc.DrawLine(edge, p, p + new Vector(0, p.Y == box.Top ? 8 : -8));
            }
        }
    }
}
