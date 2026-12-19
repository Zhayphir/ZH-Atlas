using System.Globalization;

namespace ZHAtlas.App;

sealed partial class Studio
{
    void AddCompositeButton(StackPanel panel, List<Item> items)
    {
        if (items.Count < 2 || items.Any(i => i.Kind != Kind.Stamp)) return;
        if (vm.Layer.Secret || items.Any(i => WorldAtlas.Restricted(Map, i)))
        {
            panel.Add(Txt(L("Un assemblage nécessite des tampons et un calque publics.",
                "Composites require public stamps on a public layer."), 12, Muted));
            return;
        }
        panel.Add(Btn(L("Créer un tampon composite…", "Create composite stamp…"), CreateComposite, false,
            L("Enregistre les seuls tampons sélectionnés sur fond transparent. Les originaux restent modifiables.",
                "Save only the selected stamps on transparency. The originals stay editable.")));
    }

    static string CompositeMessage(CompositeProblem problem) => problem switch
    {
        CompositeProblem.Private => L("La sélection ou le calque est privé ou masqué.", "The selection or layer is private or hidden."),
        CompositeProblem.MissingImage => L("Une image manque ou est illisible.", "An image is missing or unreadable."),
        CompositeProblem.Invisible => L("Aucun pixel visible. Vérifie les masques et le brouillard.", "No visible pixels. Check masks and fog."),
        CompositeProblem.Size => L("Réduis l’échelle pour respecter les limites de 16 384 px par côté et 32 mégapixels.",
            "Reduce the scale. Images can be up to 16,384 px per side and 32 megapixels."),
        _ => L("Sélectionne au moins deux tampons sur le même calque.", "Select at least two stamps on one layer.")
    };

    static Border CompositePreview(CompositeImage preview)
    {
        var tile = new DrawingGroup();
        using (var c = tile.Open())
        {
            c.DrawRectangle(Brush("#31313A"), null, new Rect(0, 0, 24, 24));
            c.DrawRectangle(Brush("#44444D"), null, new Rect(0, 0, 12, 12));
            c.DrawRectangle(Brush("#44444D"), null, new Rect(12, 12, 12, 12));
        }
        var background = new DrawingBrush(tile)
        {
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, 24, 24),
            TileMode = TileMode.Tile
        };
        return new Border
        {
            Background = background,
            CornerRadius = new(5),
            Padding = new(10),
            Margin = new(2, 8, 2, 8),
            Child = new Image { Source = Decode(preview.Png), Height = 170, Stretch = Stretch.Uniform }
        };
    }

    async void CreateComposite()
    {
        if (!CanDraw()) return;
        try
        {
            var original = Map;
            var snapshot = original.Copy();
            var selected = vm.Selected.ToArray();
            var layerId = vm.Layer.Id;
            using var engine = new MapRenderer(Library);
            async Task<T> Prepare<T>(Func<T> work)
            {
                var previous = status.Text;
                IsEnabled = false;
                status.Text = L("Composition en cours…", "Compositing…");
                try { return await Task.Run(work); }
                finally { IsEnabled = true; status.Text = previous; }
            }
            var preview = await Prepare(() => engine.ComposeStamps(snapshot, layerId, selected));
            if (!IsLoaded || !ReferenceEquals(original, Map)) return;
            var name = Field(L("Assemblage", "Composite") + " " + (snapshot.Assets.Count + 1), 512);
            name.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
            var author = Field("", 512);
            var license = Field("", 1024);
            var group = Field(L("Assemblages", "Composites"), 512);
            var percent = Field("100", 10);
            percent.Width = 86;
            var size = Txt("", 12, Accent, true);
            float Scale()
            {
                if (!float.TryParse(percent.Text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out float value) || !(value > 0))
                    throw new InvalidDataException(L("Indique un pourcentage positif.", "Enter a positive percentage."));
                var (w, h) = preview.Dimensions(value / 100);
                size.Text = $"{w} × {h} px";
                return value / 100;
            }
            void UpdateSize()
            {
                try { Scale(); }
                catch (CompositeException e) { size.Text = CompositeMessage(e.Problem); }
                catch (InvalidDataException e) { size.Text = e.Message; }
            }
            percent.TextChanged += (_, _) => UpdateSize();
            UpdateSize();
            var row = Row(percent, Txt("%"));
            foreach (string factor in new[] { "25", "50", "100", "200", "400" })
                row.Add(Btn(factor + " %", () => percent.Text = factor));
            var options = Col(CompositePreview(preview),
                Txt(L("Le damier indique les zones transparentes. Les originaux restent dans la carte.",
                    "The checkerboard marks transparent areas. The originals stay on the map."), 12, Muted),
                Head(L("Nom du tampon", "Stamp name")), name, Head(L("Résolution du PNG", "PNG resolution")), row, size,
                Head("Collection"), group, Head(L("Auteur et crédits", "Author and credits")), author,
                Head(L("Licence", "License")), license,
                Txt(L("Import privé. Avant de partager un pack, vérifie les droits de chaque source et renseigne les crédits.",
                    "Private import. Before sharing a pack, check all source licenses and enter the credits."), 12, Muted));
            float scale = 1;
            if (!Dialog(this, L("Tampon composite", "Composite stamp"), options, () =>
                { Nonempty(name); scale = Scale(); }, L("Créer", "Create"), 510)) return;
            var title = name.Text.Trim();
            var info = new AssetInfo(author.Text.Trim(), license.Text.Trim(), group.Text.Trim(), "composite");
            int count = snapshot.Assets.Count;
            var id = await Prepare(() =>
            {
                var rendered = engine.ComposeStamps(snapshot, layerId, selected, scale);
                var key = AtlasFile.Add(snapshot, rendered.Png, title);
                if (snapshot.Assets.Count > count) snapshot.Catalog[key] = info with { Width = rendered.DefaultWidth };
                return key;
            });
            if (!IsLoaded || !ReferenceEquals(original, Map)) return;
            bool existing = snapshot.Assets.Count == count;
            if (!existing)
            {
                vm.Edit(() =>
                {
                    Map.Assets = snapshot.Assets;
                    Map.AssetNames = snapshot.AssetNames;
                    Map.Catalog = snapshot.Catalog;
                });
            }
            stamp = id;
            stampSize = Map.Catalog.GetValueOrDefault(id)?.Width ?? 96;
            mass = false;
            shadow = outline = false; // Already baked into the PNG.
            collection = L("Imports privés", "Custom images");
            SetTool(Tool.Stamp);
            status.Text = (existing ? L("Tampon déjà présent · ", "Existing stamp · ") : L("Tampon créé · ", "Stamp created · "))
                + Map.AssetNames[id];
        }
        catch (CompositeException e) { Error(new InvalidOperationException(CompositeMessage(e.Problem))); }
        catch (Exception e) { Error(e); }
    }
}
