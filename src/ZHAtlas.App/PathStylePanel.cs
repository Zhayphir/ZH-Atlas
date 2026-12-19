using SkiaSharp;

namespace ZHAtlas.App;

sealed partial class Studio
{
    PathStyle roadStyle = PathStyle.Dirt, waterStyle = PathStyle.River, boundaryStyle = PathStyle.Frontier, areaStyle = PathStyle.Province;
    bool taper = true;
    bool makeProvince = true;
    CoastSide coastSide;
    float areaFill = .25f, materialScale = 1;
    static string StyleName(PathStyle style) => style switch
    {
        PathStyle.Dirt => L("Chemin de terre", "Dirt road"),
        PathStyle.Cobbles => L("Chaussée pavée", "Cobblestone road"),
        PathStyle.Railway => L("Voie ferrée", "Railway"),
        PathStyle.Trail => L("Sentier", "Footpath"),
        PathStyle.River => L("Cours naturel", "Natural river"),
        PathStyle.Rapids => L("Rapides", "Rapids"),
        PathStyle.Canal => L("Canal maçonné", "Stone-lined canal"),
        PathStyle.Province => L("Province", "Province"),
        PathStyle.March => L("Zone hachurée", "Hatched area"),
        PathStyle.Frontier => L("Frontière bornée", "Boundary markers"),
        _ => L("Classique", "Classic")
    };

    static string DefaultInk(PathStyle style, Kind kind) => PathStyles.DefaultInk(style, kind);

    PathStyle CurrentStyle => currentTool switch
    {
        Tool.Road => roadStyle,
        Tool.River => waterStyle,
        Tool.Border => boundaryStyle,
        Tool.Region => areaStyle,
        _ => PathStyle.Classic
    };
    static bool HasStyles(Kind kind) => kind is Kind.Road or Kind.Region or Kind.Border or Kind.River;
    bool Tapering => currentTool == Tool.River && taper && waterStyle is PathStyle.River or PathStyle.Rapids;
    void InitStyle()
    {
        if (currentTool is not (Tool.Road or Tool.River or Tool.Border or Tool.Region)) return;
        ink = DefaultInk(CurrentStyle, Enum.Parse<Kind>(currentTool.ToString()));
        dashed = currentTool == Tool.Border && CurrentStyle == PathStyle.Classic;
        opacity = currentTool == Tool.Region ? .9f : 1;
        smooth = currentTool != Tool.Region;
        lineSize = currentTool switch { Tool.Region => 4, Tool.Border => 5, Tool.Road when roadStyle == PathStyle.Railway => railSize ?? TrackWidth, _ => 12 };
    }

    // Reuse the actual renderer at double the presentation size. No preview scene on the worker.
    static BitmapSource StyleSample(PathStyle style, Kind kind, float scale = 1, string? color = null)
    {
        using var image = new SKBitmap(392, 88);
        using var canvas = new SKCanvas(image);
        canvas.Clear(new SKColor(225, 208, 167));
        var sample = new Item
        {
            Kind = kind,
            Style = style,
            Size = kind == Kind.Region ? 6 : 29,
            Color = color ?? DefaultInk(style, kind),
            TextureScale = scale,
            Points = kind == Kind.Region ? [new(-9, 70), new(120, 14), new(254, 48), new(402, 17), new(398, 102), new(-9, 102)]
                : [new(-9, 55), new(95, 25), new(253, 62), new(401, 28)],
            Smooth = kind != Kind.Region,
            FillOpacity = kind == Kind.Region ? .3f : null
        };
        if (kind == Kind.Region) PathArt.Territory(canvas, sample, null);
        else if (style == PathStyle.Classic)
        {
            using var paint = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                Color = SKColor.Parse(sample.Color),
                StrokeWidth = 16
            };
            canvas.DrawLine(0, 44, 392, 44, paint);
        }
        else PathArt.Draw(canvas, sample);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return Decode(data.ToArray());
    }

    static ComboBox Styles(Kind kind, PathStyle style, Action<PathStyle> change)
    {
        var values = Enum.GetValues<PathStyle>().Where(s => PathStyles.Supports(kind, s)).ToArray();
        var select = Choice(values.Select(StyleName), Array.IndexOf(values, style), n => change(values[n]));
        select.Name = "PathStylePicker";
        return select;
    }
    Action? updateStyleSample;
    void StylePanel(StackPanel p)
    {
        if (currentTool is not (Tool.Road or Tool.River or Tool.Border or Tool.Region)) return;
        var kind = Enum.Parse<Kind>(currentTool.ToString());
        p.Add(Styles(kind, CurrentStyle, selected =>
        {
            if (ink == DefaultInk(CurrentStyle, kind)) ink = DefaultInk(selected, kind);
            if (kind == Kind.Road)
            {
                if (selected == PathStyle.Railway && roadStyle != selected) lineSize = railSize ?? TrackWidth;
                else if (roadStyle == PathStyle.Railway && selected != roadStyle) lineSize = 12;
                roadStyle = selected;
            }
            if (kind == Kind.River) waterStyle = selected;
            if (kind == Kind.Border) boundaryStyle = selected;
            if (kind == Kind.Region) areaStyle = selected;
            dashed = kind == Kind.Border && selected == PathStyle.Classic;
            ToolPanel(); Overlay();
        }));
        if (CurrentStyle != PathStyle.Classic)
        {
            var sample = Pic(StyleSample(CurrentStyle, kind, materialScale, ink), 196, 44);
            updateStyleSample = () => sample.Source = StyleSample(CurrentStyle, kind, materialScale, ink);
            p.Add(sample, ScaleField(L("Échelle du motif %", "Pattern scale %"), Range(materialScale * 100, 50, 200),
                value =>
                {
                    materialScale = (float)value / 100;
                    updateStyleSample?.Invoke();
                }));
        }
        if (kind is Kind.Road or Kind.River) ColorField(p);
        if (kind == Kind.Road)
        {
            p.Add(Check(L("Ponts sur les rivières", "River bridges"), automaticBridges, v => automaticBridges = v));
            if (CurrentStyle == PathStyle.Railway)
                p.Add(Check(L("Ponts entre îles", "Island bridges"), islandBridges, v => { islandBridges = v; ToolPanel(); Overlay(); }),
                    SurfaceButton(true, false));
        }
        if (kind == Kind.Region)
            p.Add(Check(L("Suivre le littoral", "Follow shoreline"), followCoast, v => { followCoast = v; ToolPanel(); Overlay(); }));
        if (kind == Kind.River && CurrentStyle is PathStyle.River or PathStyle.Rapids)
            p.Add(Check(L("Élargir vers l’aval", "Widen downstream"), taper, value => taper = value));
        if (division != null) return;
        p.Add(Txt(kind switch
        {
            Kind.Border => L("Rejoins le premier point, une autre frontière ou le rivage. Un clic en mer termine le trait sur la côte.",
                "Meet the first point, another border or the shore. A click at sea ends on the coast."),
            Kind.River => L("De la source vers l’aval. Clique en mer pour terminer à l’embouchure.",
                "Draw downstream. Click at sea to end at the river mouth."),
            Kind.Road when CurrentStyle == PathStyle.Railway && islandBridges && vm.Layer.Clip != ZHAtlas.Core.Clip.None =>
                L("Pour relier deux îles, règle l’écrêtage du calque sur Partout.", "Set layer clipping to Everywhere to connect islands."),
            Kind.Road when CanSpanSea => L("Clique sur une île, puis sur une autre. Le cercle doré annonce un pont. Le second clic termine la voie.",
                "Click one island, then another. A gold ring indicates a bridge. The second click finishes the track."),
            Kind.Road => L("Sur terre uniquement. Les points proches d’une voie compatible s’y raccordent.",
                "Land only. Nearby compatible roads or rails snap together."),
            Kind.Region when followCoast => L("Cercle bleu · rive accrochée. Trois points sur la même côte prennent toute l’île. Pour une portion, ajoute un point intérieur. Alt ignore l’aimant.",
                "Blue ring · shore snapped. Three points on one coast take the entire island. Add an inland point for a portion. Alt skips snapping."),
            _ => L("Sommets sur terre. Les lacs restent visibles. Le mode Frontière et territoire ferme une province par le littoral.",
                "Place vertices on land. Lakes stay clear. Choose Border and territory to close a province by the shore.")
        }, 12, Muted));
        if (kind == Kind.Border)
        {
            p.Add(Btn(L("Fermer la boucle", "Close loop"), CloseBorder));
            if (makeProvince)
            {
                p.Add(Head(L("Découpe par la côte", "Coastal split")), Choice(L("Petit territoire|Grand territoire|Les deux territoires", "Smaller side|Larger side|Both sides").Split('|'),
                    (int)coastSide, i => coastSide = (CoastSide)i),
                    Choice(L("Province|Zone hachurée", "Province|Hatched area").Split('|'), areaStyle == PathStyle.March ? 1 : 0,
                        i => areaStyle = i == 1 ? PathStyle.March : PathStyle.Province));
            }
        }
        if (kind == Kind.Region || kind == Kind.Border && makeProvince)
            p.Add(ScaleField(L("Remplissage %", "Fill %"), Range(areaFill * 100, 0, 100), v => areaFill = (float)v / 100));
    }

    void SelectionStyle(StackPanel p, Item item)
    {
        p.Add(Head(L("Style du tracé", "Path style")), Styles(item.Kind, item.Style, selected =>
        {
            vm.Transform(i => i with
            {
                RailBridge = selected == PathStyle.Railway ? (i.Style == selected ? i.RailBridge : railBridge) : null,
                Style = selected,
                Dashed = false,
                Color = i.Color == DefaultInk(i.Style, i.Kind) ? DefaultInk(selected, i.Kind) : i.Color
            });
            ToolPanel();
        }));
        if (item.Style != PathStyle.Classic)
            p.Add(Pic(StyleSample(item.Style, item.Kind, item.TextureScale, item.Color), 196, 44));
        if (item.Kind == Kind.Road && !item.Dashed)
            p.Add(Check(L("Ponts sur les rivières", "River bridges"), item.HasBridges, v => vm.Transform(i => i with { AutoBridge = v })));
        if (item.IslandRail)
            p.Add(Txt(L("Viaduc inter-îles · déplace les extrémités sur terre pour ajuster le pont.",
                "Island viaduct · move the landings on dry land to adjust the span."), 12, Accent));
        if (item.BorderIds != null)
            p.Add(Txt(L("Surface liée. Déplace sa frontière pour la redessiner.", "Linked area. Move its border to reshape it."), 12, Muted),
                Btn(L("Choisir la frontière", "Select border"), () =>
                {
                    for (int k = 0; k < Map.Layers.Count; k++)
                    {
                        var l = Map.Layers[k];
                        if (!l.Visible || l.Items.FirstOrDefault(i => i.Id == item.BorderIds[0]) is not { } border) continue;
                        vm.Current = k; vm.Select([border]); LayerPanel(); ToolPanel(); Overlay();
                        return;
                    }
                    status.Text = L("Rends visible le calque de la frontière.", "Show the border layer first.");
                }),
                Btn(L("Détacher le territoire", "Detach territory"), () =>
                {
                    vm.Transform(i => vm.Independent(i));
                    ToolPanel(); Overlay();
                }));
        if (item.Kind == Kind.Border && Map.Layers.Any(l => l.Items.Any(i => i.BorderIds?.Contains(item.Id) == true)))
            p.Add(Txt(L("Les territoires liés suivront la frontière au relâchement.", "Linked territories update on release."), 12, Accent));
        if (item.Kind == Kind.Region && item.Text.Length != 0)
            p.Add(Txt(item.Text, 14, Accent, true));
        if (item.Clip != ZHAtlas.Core.Clip.Land)
            p.Add(Btn(L("Limiter aux terres", "Clip to land"), () => vm.Transform(i => i with { Clip = ZHAtlas.Core.Clip.Land })));
        if (item.Kind == Kind.River)
            p.Add(Row(Btn(L("Source → mer", "Source → sea"), () => vm.Transform(i => i with { Pressure = PathStyles.Taper(i.Points), Dashed = false })),
                Btn(L("Inverser le profil", "Flip widths"), () => vm.Transform(i => i with { Pressure = i.Pressure?.Reverse().ToArray() ?? PathStyles.Taper(i.Points, true), Dashed = false }))));
    }
}
