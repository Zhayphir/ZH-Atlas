using System.Windows.Threading;

namespace ZHAtlas.App;

sealed partial class Studio
{
    RailBridgeSettings? railBridge = new();
    GroundingSettings? stampGround;
    float? railSize;
    bool groundOverride, adaptiveStamps = true;
    CheckBox? adaptControl;
    static bool IsRail(Item i) => i.Kind == Kind.Road && i.Style == PathStyle.Railway && !i.Dashed;
    float TrackWidth => Math.Clamp(MathF.Round(Math.Min(Map.Width, Map.Height) * .01f), 3, 14);
    bool Town(string id) => Plugins.FindActive(id)?.Category is "Villes et forts" or "Towns and forts";
    float SuggestedSize(string id)
    {
        if (Map.Catalog.TryGetValue(id, out var custom)) return custom.Width;
        float factor = id switch
        {
            "zh-fir" or "zh-oak" or "zh-palm" => 3.5f,
            "zh-peak" or "zh-compass" or "zh-ridge" or "zh-volcano" => 10,
            _ when id.StartsWith("zh-rail-engines-") => 4.5f,
            _ when id.StartsWith("zh-rail-stations-") => 8,
            _ when id.StartsWith("zh-woodlands-") => 6,
            _ when id.StartsWith("zh-alpine-") && !id.Contains("village") => 11,
            _ when id.Contains("village") || id.Contains("castle") || id.Contains("city") => 9,
            _ when Town(id) => 8,
            _ when id.StartsWith("zh-fluvial-") || id.StartsWith("zh-highways-") => 4,
            _ => 6.5f
        };
        return MathF.Round(TrackWidth * factor);
    }

    static readonly GroundingSettings SoftContact = new();
    GroundingSettings? GroundFor(string id)
    {
        if (groundOverride) return stampGround;
        return id is "zh-guild-hall" or "zh-lighthouse" || Town(id)
            || Plugins.FindActive(id)?.Id is "world-wilds" or "regional-biomes"
            || id.Contains("village") || id.Contains("castle") || id.Contains("city")
            || id.StartsWith("zh-rail-stations-") || id.StartsWith("zh-woodlands-") || id.StartsWith("zh-alpine-")
            ? SoftContact : null;
    }

    void OpenSurfaceCommand(bool rail)
    {
        bool selected = currentTool == Tool.Select && vm.Writable &&
            vm.Selection.Any(i => !i.Locked && (rail ? IsRail(i) : i.Kind == Kind.Stamp));
        if (!selected)
        {
            if (rail)
            {
                if (currentTool != Tool.Road || roadStyle != PathStyle.Railway)
                { roadStyle = PathStyle.Railway; SetTool(Tool.Road); }
            }
            else if (currentTool != Tool.Stamp) SetTool(Tool.Stamp);
        }
        SurfaceDialog(rail, selected);
    }

    Button SurfaceButton(bool rail, bool selection)
    {
        var button = Btn(rail ? L("Voie et raccords du pont…", "Track and bridge approaches…")
            : L("Fondu au sol…", "Ground blending…"), () => SurfaceDialog(rail, selection));
        button.Name = rail ? "RailTransition" : "GroundBlend";
        return button;
    }

    // An isolated specimen, never a snapshot of hidden or unrelated layers.
    Map SurfaceSample(Item item, bool rail, string terrain)
    {
        var sample = new Map { Width = 500, Height = 168, Seed = 186, Coast = .85f,
            Land = terrain, Ocean = rail ? Map.Ocean : terrain };
        foreach (var key in new[] { sample.Land, sample.Ocean, item.Asset })
            if (Map.Assets.TryGetValue(key, out var bytes)) sample.Assets[key] = bytes;
        var items = sample.Layers[0].Items;
        if (rail)
        {
            foreach (int edge in new[] { 130, 370 })
            {
                int x = edge < 250 ? -40 : 540;
                items.Add(new() { Kind = Kind.Land, Size = 0, Roughness = .38f,
                    Points = [new(x,-25), new(edge-10,-25), new(edge+8,63), new(edge-10,145), new(edge,200), new(x,200)] });
            }
            items.Add(new() { Kind = Kind.Road, Style = PathStyle.Railway, Clip = ZHAtlas.Core.Clip.Land, IslandRail = true,
                RailBridge = item.RailBridge, TextureScale = item.TextureScale, Color = item.Color, AutoBridge = true,
                Points = [new(12,105), new(488,63)], Size = Math.Clamp(item.Size * 2.5f, 2, 68) });
        }
        else
        {
            var original = item with { Id = Guid.NewGuid(), Size = 144, Points = [new(125, 82)],
                Clip = ZHAtlas.Core.Clip.None, Group = null, Angle = 0, Grounding = null };
            items.Add(original);
            items.Add(original with { Id = Guid.NewGuid(), Points = [new(375, 82)], Grounding = item.Grounding });
        }
        return sample;
    }

    void SurfaceDialog(bool rail, bool selection)
    {
        bool Matches(Item i) => !i.Locked && (rail ? IsRail(i) : i.Kind == Kind.Stamp);
        if (player || home || selection && !vm.Writable) return;
        var targets = selection ? vm.Selection.Where(Matches).ToList() : [Make([new(0,0)])];
        if (targets.Count == 0) return;
        var initial = targets[0];
        var bridge = initial.RailBridge ?? new();
        var blend = initial.Grounding ?? SoftContact;
        var photo = new Image { Width = 500, Height = 168, Name = "SurfaceSample", Stretch = Stretch.Uniform };
        var message = Txt("", 12, Muted);
        var preview = Col(Box(photo, Base, 2, 5), message);
        var controls = Col();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
        int revision = 0;
        bool drawing = false, closed = false;
        void Queue()
        {
            revision++; timer.Stop();
            if (!closed && !drawing) timer.Start();
        }
        var enabled = Check(rail ? L("Raccord progressif", "Progressive approaches") : L("Fondre la base dans le sol", "Blend base into terrain"),
            rail ? initial.RailBridge != null : initial.Grounding != null);
        enabled.Name = "SurfaceEnabled";
        controls.IsEnabled = enabled.IsChecked == true;
        enabled.Click += (_,_) => { controls.IsEnabled = enabled.IsChecked == true; Queue(); };
        var width = Range(initial.Size, 1, Math.Max(90, initial.Size), .5);
        width.Name = "TrackWidth";
        var scale = Check(rail ? L("Uniformiser la largeur des voies", "Set all tracks to the same width")
            : L("Adapter la taille de chaque décor à la carte", "Size each subject to this map"), false);
        scale.Name = "ResizeSubjects";
        var main = Col(preview);
        if (rail)
        {
            if (targets.Count > 1)
            {
                main.Add(scale); width.IsEnabled = false;
                scale.Click += (_,_) => { width.IsEnabled = scale.IsChecked == true; Queue(); };
            }
            main.Add(ScaleField(L("Largeur de voie · px", "Track width · px"), width, _ => Queue()));
        }
        string terrain = Map.Land;
        if (!rail)
        {
            var options = new[] { Map.Land }.Concat(MapRenderer.Textures).Distinct().ToArray();
            var soil = Choice(options.Select(id => Map.AssetNames.GetValueOrDefault(id) ?? TextureTitle(id)), 0,
                index => { terrain = options[index]; Queue(); });
            soil.Name = "SoilSample";
            main.Add(Head(L("Sol de l’aperçu", "Preview surface")), soil);
            if (selection) main.Add(scale);
        }
        Item Adjust(Item i) => rail ? i with
        {
            RailBridge = enabled.IsChecked == true ? bridge : null,
            Size = targets.Count == 1 || scale.IsChecked == true ? (float)width.Value : i.Size
        } : i with
        {
            Grounding = enabled.IsChecked == true ? blend : null,
            Size = scale.IsChecked == true ? SuggestedSize(i.Asset) : i.Size
        };
        void Add(string label, string id, float current, int min, int max, Action<float> update, int mult = 100)
        {
            var slider = Range(Math.Round(current * mult, 2), min, max, mult == 1 ? .25 : 1);
            slider.Name = id;
            controls.Add(ScaleField(label, slider, x => { update((float)x / mult); Queue(); }));
        }
        if (rail)
        {
            Add(L("Largeur du tablier · % de la voie", "Deck width · % of track"), "DeckWidth", bridge.DeckWidth,
                100, 170, x => bridge = bridge with { DeckWidth = x });
            Add(L("Longueur du raccord · × largeur de voie", "Approach length · × track width"), "Approach", bridge.Approach,
                0, 4, x => bridge = bridge with { Approach = x }, 1);
            Add(L("Espacement des piles · × largeur de voie", "Pier spacing · × track width"), "PierSpacing", bridge.PierSpacing,
                2, 12, x => bridge = bridge with { PierSpacing = x }, 1);
        }
        else
        {
            Add(L("Intensité du fondu · %", "Fade strength · %"), "Fade", blend.Fade, 0, 100, x => blend = blend with { Fade = x });
            Add(L("Hauteur de la base · %", "Height from base · %"), "Depth", blend.Depth, 3, 55, x => blend = blend with { Depth = x });
            Add(L("Teinte du sol · %", "Terrain tint · %"), "Tint", blend.Tint, 0, 100, x => blend = blend with { Tint = x });
        }
        main.Add(enabled, controls);
        if (targets.Count > 1)
            main.Add(Txt(L($"Réglages du premier objet appliqués aux {targets.Count} objets compatibles.",
                $"Settings from the first item will be applied to {targets.Count} matching objects."), 12, Accent));
        timer.Tick += async (_,_) =>
        {
            timer.Stop();
            if (closed || drawing) return;
            drawing = true;
            int request = revision;
            try
            {
                var item = Adjust(initial);
                var scene = SurfaceSample(item, rail, terrain);
                var bytes = await Task.Run(() => Exporter.Preview(scene, 1000));
                if (closed || request != revision) return;
                photo.Source = Decode(bytes);
                message.Text = rail ? L("Exemple agrandi · les rails gardent le même écartement.", "Magnified sample · fixed rail gauge across the deck.")
                    : L("À gauche, sans fondu. À droite, avec les réglages choisis.", "Left, untreated. Right, with your settings.");
            }
            catch (Exception ex) { if (!closed) message.Text = ex.Message; }
            finally { drawing = false; if (!closed && request != revision) timer.Start(); }
        };
        Queue();
        try
        {
            if (!Dialog(this, rail ? L("Voie et raccords du pont", "Track and bridge approaches")
                : L("Fondu au sol", "Ground blending"), main, () =>
            {
                if (selection) vm.Transform(i => Matches(i) ? Adjust(i) : i);
                else if (rail)
                {
                    railBridge = Adjust(initial).RailBridge;
                    railSize = lineSize = (float)width.Value;
                }
                else { groundOverride = true; stampGround = Adjust(initial).Grounding; }
            }, L("Appliquer", "Apply"), 576)) return;
            ToolPanel(); Overlay();
        }
        finally { closed = true; timer.Stop(); }
    }
}
