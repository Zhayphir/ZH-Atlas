using System.Windows.Shapes;

namespace ZHAtlas.App;

sealed partial class Studio
{
    sealed record OverlayImage(BitmapSource Image, SkiaSharp.SKRect Bounds);
    sealed record StampKey(string Id, byte[]? Source, bool Outline, bool Shadow, GroundingSettings? Grounding);
    StampKey? loadedStamp;
    OverlayImage? stampImage;
    string? stampFailure;
    Task loadingStamp = Task.CompletedTask;
    bool placementProbe, awaitingGround;
    Item? terrainSource;
    double terrainZoom;
    OverlayImage? terrainImage;

    static OverlayImage ToOverlay(PlacementRaster raster)
    {
        var bitmap = BitmapSource.Create(raster.Width, raster.Height, 96, 96, PixelFormats.Pbgra32,
            null, raster.Pixels, 4 * raster.Width);
        bitmap.Freeze();
        return new(bitmap, raster.Bounds);
    }

    // Never decode inside a pointer event. At most one worker and one cached
    // image, independent of mouse position, angle, transparency and map zoom.
    async Task LoadStampImage(StampKey key)
    {
        OverlayImage? result = null;
        string? error = null;
        try
        {
            result = await Task.Run(() => PlacementOverlay.Stamp(key.Id, key.Source, key.Outline, key.Shadow, Library, key.Grounding)
                is { } image ? ToOverlay(image) : null);
            if (result == null) error = L("Image indisponible", "Image unavailable");
        }
        catch (Exception ex) { error = ex.Message; }
        if (stopping || home || player || currentTool != Tool.Stamp) return;
        if (key.Id == stamp && ReferenceEquals(key.Source, Map.Assets.GetValueOrDefault(stamp)))
        {
            loadedStamp = key;
            stampImage = result;
            stampFailure = error;
        }
        // If the tool changed during decoding the next draw requests only
        // the latest image. The current task must complete before that draw.
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (!stopping && !home && !player && currentTool == Tool.Stamp) Overlay();
        });
    }

    string? StampIssue(Pt p)
    {
        if (player) return L("Lecture seule", "Read-only");
        if (!vm.Writable) return L("Calque verrouillé ou masqué", "Locked or hidden layer");
        if (p.X < 0 || p.Y < 0 || p.X > Map.Width || p.Y > Map.Height)
            return L("Hors de la carte", "Outside the map");
        if (!AvailableStamp(stamp)) return L("Tampon indisponible", "Stamp unavailable");
        if (landOnly && !FrameCurrent) return L("Calcul du terrain…", "Updating terrain…");
        if (!mass && landOnly && !renderer.IsLand(p)) return L("Ce point est en mer.", "This point is in the sea.");
        return null;
    }

    // Render() invalidates the previous mask before it starts the next pump.
    // Update a stationary cursor only after the new frame is ready.
    async Task WaitForGround()
    {
        awaitingGround = true;
        try
        {
            await System.Windows.Threading.Dispatcher.Yield();
            while (!stopping && !home && !player && currentTool == Tool.Stamp && !pump.IsCompleted) await pump;
            if (!stopping && !home && !player && currentTool == Tool.Stamp && FrameCurrent) Overlay();
        }
        finally { awaitingGround = false; }
    }

    void PlacementLabel(string message, Point at, string color)
    {
        var text = Txt(message, 12, color, true);
        text.TextWrapping = TextWrapping.NoWrap;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Margin = new(9, 4, 9, 4);
        var plate = Box(text, "#EE16151F", 0, 5);
        plate.MaxWidth = Math.Max(40, Math.Min(430, viewport.ActualWidth - 12));
        plate.BorderBrush = Brush(color);
        plate.BorderThickness = new(1);
        plate.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(plate, Math.Clamp(at.X, 6, Math.Max(6, viewport.ActualWidth - plate.DesiredSize.Width - 6)));
        Canvas.SetTop(plate, Math.Clamp(at.Y, 6, Math.Max(6, viewport.ActualHeight - plate.DesiredSize.Height - 6)));
        overlay.Add(plate);
    }

    void ShowStamp()
    {
        var anchor = Screen(pointer);
        var issue = StampIssue(pointer);
        if (landOnly && !FrameCurrent && !awaitingGround) _ = WaitForGround();
        bool available = AvailableStamp(stamp);
        var proposed = Make([pointer]);
        var key = new StampKey(stamp, Map.Assets.GetValueOrDefault(stamp), outline, shadow, proposed.Grounding);
        bool cached = loadedStamp == key;
        if (available && !cached && loadingStamp.IsCompleted) loadingStamp = LoadStampImage(key);
        if (cached) issue ??= stampFailure;
        string tint = issue != null ? "#FF978C" : vm.Layer.Opacity <= 0 ? "#FFE29B" : "#8FF3CE";
        double captionY = anchor.Y + 18;
        if (available && cached && stampImage is { } sprite)
        {
            var item = Anchor(proposed);
            var center = Screen(item.Points[0]);
            double w = sprite.Bounds.Width * item.Size * zoom, h = sprite.Bounds.Height * item.Size * zoom;
            var matrix = Matrix.Identity;
            matrix.Translate(-sprite.Image.PixelWidth * .5, -sprite.Image.PixelHeight * .5);
            matrix.Scale((item.FlipX ? -w : w) / sprite.Image.PixelWidth, (item.FlipY ? -h : h) / sprite.Image.PixelHeight);
            matrix.Rotate(item.Angle);
            matrix.Translate(center.X, center.Y);
            double radians = item.Angle * Math.PI / 180;
            double radius = (Math.Abs(Math.Sin(radians)) * w + Math.Abs(Math.Cos(radians)) * h) / 2;
            if (center.Y + radius + 42 <= viewport.ActualHeight)
                captionY = Math.Max(captionY, center.Y + radius + 6);
            else if (center.Y - radius > 42)
                captionY = Math.Min(anchor.Y - 38, center.Y - radius - 34);
            var image = new Image
            {
                Source = sprite.Image, Stretch = Stretch.None, RenderTransform = new MatrixTransform(matrix),
                Opacity = Math.Clamp(item.Opacity * vm.Layer.Opacity * (issue == null ? .82 : .35), 0, 1)
            };
            var area = new Canvas
            {
                Clip = new RectangleGeometry(new Rect(offsetX, offsetY, Map.Width * zoom, Map.Height * zoom))
            };
            area.Add(image);
            overlay.Add(area);
        }
        // A two-tone marker identifies the actual anchor, which may be away
        // from the artwork's centre or snapped away from the system cursor.
        var mark = new Ellipse { Width = 11, Height = 11, Stroke = Brush(tint), StrokeThickness = 2, Fill = Brush("#AB11101A") };
        Canvas.SetLeft(mark, anchor.X - 5.5); Canvas.SetTop(mark, anchor.Y - 5.5);
        overlay.Add(mark);
        string label = issue ?? (!cached ? L("Chargement…", "Loading…") :
            mass ? L("Dispersion", "Scatter") + $" × {density}" :
            vm.Layer.Opacity == 0 ? L("Calque transparent", "Transparent layer") :
            gesture == "stroke" ? L("Relâcher pour poser", "Release to place") :
            $"{stampSize:0} px   ·   {angle:0}°   ·   {opacity:P0}");
        PlacementLabel(label, new(anchor.X + 15, captionY), tint);
    }

    bool HighlightTerrain(Item[] items, (Pt min, Pt max) bounds, Pt delta)
    {
        // Keep large selections on the existing constant-cost translated frame.
        if (items.Length > 12) return false;
        int drawn = 0;
        foreach (var item in items)
        {
            if (item.Kind is not (Kind.Land or Kind.Water)) continue;
            OverlayImage shape;
            if (items.Length == 1 && ReferenceEquals(terrainSource, item) && terrainImage != null && terrainZoom == zoom)
                shape = terrainImage;
            else
            {
                shape = ToOverlay(PlacementOverlay.Terrain(item, zoom, items.Length == 1 ? 1536 : 384));
                if (items.Length == 1) { terrainSource = item; terrainImage = shape; terrainZoom = zoom; }
            }
            var box = shape.Bounds;
            var top = Screen(new Pt(box.Left, box.Top) + delta);
            var image = new Image
            {
                Source = shape.Image, Width = box.Width * zoom, Height = box.Height * zoom, Stretch = Stretch.Fill
            };
            Canvas.SetLeft(image, top.X); Canvas.SetTop(image, top.Y);
            overlay.Add(image); drawn++;
        }
        if (drawn == 0 || items.Length != 1) return false;
        var selected = items[0];
        bool water = selected.Kind == Kind.Water;
        string kind = water ? L("Eau", "Water") : L("Terre ajoutée", "Added land");
        string operation = selected.Size == 0 ? L("contour", "shape") : L("pinceau", "brush");
        bool moving = gesture == "move" && !selected.Locked && vm.Writable;
        string prefix = moving ? L("Déplacement", "Moving") + " · " :
            selected.Locked || !vm.Writable ? L("Verrouillé", "Locked") + " · " : "";
        int position = vm.Layer.Items.FindIndex(i => ReferenceEquals(i, selected)) + 1;
        string layer = vm.Layer.Name.Length > 0 ? vm.Layer.Name : L("Calque", "Layer") + $" {vm.Current + 1}";
        var at = Screen(bounds.min + delta) - new Vector(0, 35);
        if (moving || at.Y < 6)
        {
            double bottom = Screen(bounds.max + delta).Y + 8;
            if (bottom + 34 <= viewport.ActualHeight || at.Y < 6) at.Y = bottom;
        }
        PlacementLabel($"{prefix}{kind} · {operation} #{position} · {layer}", at, water ? "#89E8FF" : "#FFEC91");
        return true;
    }
}
