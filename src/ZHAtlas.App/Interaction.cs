using System.Windows.Shapes;
namespace ZHAtlas.App;

sealed partial class Studio
{
    readonly StampHitCache stampHits = new(Library);
    readonly List<Pt> draft = [];
    string? gesture;
    Point lastScreen;
    Pt start, pointer;
    int node;
    bool fullscreen, usePressure = true, stylusStroke, showMarkers;
    readonly List<float> pressures = [];
    float force = 1;
    void SamplePen(MouseEventArgs e)
    {
        if (e.StylusDevice is not { } pen || !usePressure || pen.TabletDevice.Type != TabletDeviceType.Stylus) return;
        var samples = pen.GetStylusPoints(viewport);
        if (samples.Count == 0) return;
        float f = samples[^1].PressureFactor;
        if (f > 0) force = Math.Clamp(f, .05f, 1);
        stylusStroke = true;
    }
    void StrokePoint(Pt point) { draft.Add(point); pressures.Add(force); }
    WindowState previousState;
    bool CanDraw()
    {
        if (!player && vm.Writable) return true;
        status.Text = player ? L("Aperçu joueur en lecture seule", "Player preview is read-only") : L("Calque verrouillé ou masqué", "Locked or hidden layer");
        return false;
    }
    Pt Locate(Point screen)
    {
        var p = World(screen);
        return snap ? Session.Snap(p, Map.Grid, Map.Cell) : p;
    }
    Item Make(Pt[] points) => new()
    {
        Kind = Enum.Parse<Kind>(currentTool.ToString()),
        Points = points,
        Style = CurrentStyle,
        RailBridge = CurrentStyle == PathStyle.Railway ? railBridge : null,
        Grounding = currentTool == Tool.Stamp ? GroundFor(stamp) : null,
        AutoBridge = currentTool == Tool.Road ? automaticBridges : null,
        FillOpacity = currentTool == Tool.Region ? areaFill : null,
        Pressure = Tapering && points.Length >= 2 ? PathStyles.Taper(points) : null,
        Size = polygon && currentTool is (Tool.Land or Tool.Water) ? 0 : size,
        Angle = angle,
        Color = ink,
        Opacity = opacity,
        Roughness = rough,
        Softness = soft,
        NaturalEdge = paintSurface && currentTool is (Tool.Paint or Tool.Erase) ? naturalEdge : null,
        FlipX = flipX,
        FlipY = flipY,
        Shadow = shadow,
        Outline = outline,
        Smooth = smooth,
        Dashed = dashed,
        Font = font,
        Bold = bold,
        Italic = italic,
        TextureScale = currentTool == Tool.Paint ? textureScale : IsLandTool ? materialScale : 1,
        TextureOffset = currentTool == Tool.Paint ? textureOffset : default,
        Asset = currentTool == Tool.Biome ? biomeId : currentTool == Tool.Stamp ? stamp : currentTool == Tool.Paint ? texture : "",
        Clip = currentTool switch
        {
            Tool.Paint or Tool.Erase => clip,
            Tool.Road or Tool.River or Tool.Border or Tool.Region or Tool.Biome => ZHAtlas.Core.Clip.Land,
            _ => ZHAtlas.Core.Clip.None
        }
    };
    void Place(Item item)
    {
        if (item.Kind == Kind.Biome) { PlaceBiome(item); return; }
        if (item.Kind is Kind.Paint or Kind.Erase)
        {
            if (!CanDraw()) return;
            if (paintSurface)
            {
                if (!vm.PaintGround(item))
                    status.Text = vm.Layer.Clip != ZHAtlas.Core.Clip.None && item.Clip != ZHAtlas.Core.Clip.None && vm.Layer.Clip != item.Clip
                        ? L("La zone choisie est exclue par l’écrêtage du calque.", "Layer clipping excludes the chosen surface.")
                        : L("Aucune matière à gommer sur cette surface du calque actif.", "No material to erase on this surface of the active layer.");
                else status.Text = item.Kind == Kind.Paint
                    ? L("Texture du sol modifiée · Ctrl+Z pour annuler", "Ground texture changed · Ctrl+Z to undo")
                    : L("Matière retirée · décor conservé", "Ground material erased · scenery preserved");
                return;
            }
            if (!vm.Paint(item, paintBelow))
                status.Text = !vm.TextureTarget(paintBelow).Writable
                    ? L("Calque cible verrouillé ou masqué.", "Target layer is locked or hidden.")
                    : L("Aucune peinture sous le décor à gommer.", "No paint below the scenery to erase.");
            return;
        }
        if (IsColorPath(item)) recentPath = item.Id;
        vm.Edit(() =>
        {
            var items = vm.Layer.Items;
            int index = item.Kind == Kind.Region ? items.FindIndex(AboveRegion) : -1;
            items.Insert(index < 0 ? items.Count : index, item);
        });
    }
    Item Anchor(Item item)
    {
        if (!Map.Catalog.TryGetValue(item.Asset, out var info)) return item;
        float x = (.5f - info.AnchorX) * item.Size * (item.FlipX ? -1 : 1);
        float y = (.5f - info.AnchorY) * item.Size * stampHits.Aspect(Map, item) * (item.FlipY ? -1 : 1);
        float a = item.Angle * MathF.PI / 180;
        return Session.Shift(item, new Pt(x * MathF.Cos(a) - y * MathF.Sin(a), x * MathF.Sin(a) + y * MathF.Cos(a)));
    }
    void Scatter(List<Pt> path)
    {
        if (!CanDraw() || !StampReady()) return;
        if (landOnly && !FrameCurrent)
        {
            status.Text = L("Attendre le rendu du terrain.", "Wait for the terrain to finish rendering."); return;
        }
        if (!mass)
        {
            if (StampIssue(path[0]) is { } issue) status.Text = issue;
            else Place(Anchor(Make([path[0]])));
            return;
        }
        var pool = variants.Where(AvailableStamp).Append(stamp).Distinct().ToArray();
        var rand = Random.Shared;
        var index = avoid && (long)path.Count * density >= 96 ? new StampIndex(vm.Layer.Items, spacing) : null;
        List<Item> batch = [];
        foreach (var center in path)
            for (int n = 0; n < density; n++)
            {
                float a = rand.NextSingle() * MathF.Tau, r = MathF.Sqrt(rand.NextSingle()) * spread;
                var p = center + new Pt(MathF.Cos(a) * r, MathF.Sin(a) * r);
                if (p.X < 0 || p.Y < 0 || p.X > Map.Width || p.Y > Map.Height || landOnly && !renderer.IsLand(p)) continue;
                string asset = pool[rand.Next(pool.Length)];
                float basis = adaptiveStamps && asset != stamp ? SuggestedSize(asset) : stampSize;
                float w = basis * (1 + (rand.NextSingle() * 2 - 1) * variation);
                var candidate = Anchor(Make([p]) with { Asset = asset, Grounding = GroundFor(asset), Size = w, Angle = angle + (rand.NextSingle() * 2 - 1) * variation * 45 });
                if (avoid && (index?.Overlaps(candidate.Points[0], candidate.Size) ??
                    vm.Layer.Items.Concat(batch).Any(i => i.Kind == Kind.Stamp &&
                        i.Points[0].Distance(candidate.Points[0]) < (candidate.Size + i.Size) * .5f * spacing))) continue;
                index?.Add(candidate); batch.Add(candidate);
            }
        if (batch.Count > 0) vm.Edit(() => vm.Layer.Items.AddRange(batch.OrderBy(i => i.Points[0].Y)));
    }
    void Finish()
    {
        if (!vector || draft.Count < 2) return;
        if (currentTool == Tool.Measure) { Measure(draft); return; }
        if (!CanDraw() || draft.Count < 3 && currentTool is Tool.Region or Tool.Land or Tool.Water) return;
        var item = Make(draft.ToArray());
        if (IsLandTool) { FinishLandPath(item); return; }
        draft.Clear(); Place(item);
    }
    void Measure(List<Pt> points)
    {
        double distance = 0, area = 0, f = Map.UnitsPerCell / Map.Cell;
        for (int i = 0; i < points.Count; i++)
        {
            var q = points[(i + 1) % points.Count]; var p = points[i];
            if (i < points.Count - 1) distance += p.Distance(q);
            area += p.X * q.Y - p.Y * q.X;
        }
        status.Text = $"{distance * f:N2} {Map.Unit}   ·   {Math.Abs(area * .5 * f * f):N2} {Map.Unit}²";
    }
    void BackPoint() { if (draft.Count > 0) draft.RemoveAt(draft.Count - 1); Overlay(); }
    void CancelGesture()
    {
        if (!pendingFrontier.IsCompleted) status.Text = L("Tracé annulé.", "Path cancelled.");
        pathGeneration++;
        division = null;
        draft.Clear(); gesture = null; batchMove = null;
        if (viewport.IsMouseCaptured) viewport.ReleaseMouseCapture();
        Overlay();
    }
    Item? PickCanvasItem(Pt position, bool skipTerrain)
    {
        if (player || !vm.Layer.Visible || vm.Layer.Opacity <= 0) return null;
        float margin = (float)(5 / zoom);
        bool Under(Item i)
        {
            if (!Session.IsCanvasObject(i) || i.Opacity <= 0) return false;
            if (i.Kind == Kind.Stamp) return stampHits.Hit(Map, i, position);
            if (i.Kind == Kind.Text)
            {
                if (i.Points.Length == 1 && i.Points[0].Distance(position) > margin + i.Size * 8 * (i.Text.Length + 1)) return false;
                return LabelTypesetter.Hit(i, position, margin);
            }
            if ((HasStyles(i.Kind) || i.Kind == Kind.Biome) && FrameCurrent && i.Clip != ZHAtlas.Core.Clip.None &&
                (i.Clip == ZHAtlas.Core.Clip.Land) != renderer.IsLand(position) &&
                (!i.IslandRail || IslandRails.Count(i, renderer.CaptureLand()) == 0)) return false;
            if (i.Kind == Kind.Region)
            {
                if (i.FillOpacity != 0 && PathArt.Contains(i, position)) return true;
                if (!i.Outline) return false;
            }
            return Session.Hit(i, position, margin);
        }
        // Terrain is composited underneath scenery, even when added later.
        bool Feature(Item i) => i.Kind is not (Kind.Land or Kind.Water) && Under(i);
        var hit = vm.Layer.SortY
            ? vm.Layer.Items.AsEnumerable().Reverse().Where(Feature).MaxBy(i => i.Points[0].Y)
            : vm.Layer.Items.LastOrDefault(Feature);
        if (hit is { Kind: Kind.Stamp } && !ExposedStamp(vm.Layer, hit, position)) hit = null;
        else if (hit == null && !skipTerrain)
            hit = vm.Layer.Items.LastOrDefault(i => i.Kind is (Kind.Land or Kind.Water) && i.Opacity > 0 &&
                (Session.Hit(i, position, margin) || i.Size == 0 && WorldAtlas.Inside(position, i.Points)));
        return hit;
    }
    void PointerDown(object sender, MouseButtonEventArgs e)
    {
        viewport.Focus(); e.Handled = true;
        lastScreen = e.GetPosition(viewport); start = pointer = Locate(lastScreen);
        if (appearance != null)
        {
            if (e.ChangedButton is MouseButton.Left or MouseButton.Middle)
            {
                gesture = "pan"; viewport.CaptureMouse();
            }
            return;
        }
        if (e.ChangedButton == MouseButton.Right)
        {
            if (vector) Finish();
            else if (gesture == null && StampMenu(World(lastScreen)) is { } menu) menu.IsOpen = true;
            else CancelGesture();
            return;
        }
        if (e.ChangedButton == MouseButton.Middle || Keyboard.IsKeyDown(Key.Space) || currentTool == Tool.Hand)
        {
            gesture = "pan"; viewport.CaptureMouse(); return;
        }
        if (e.ChangedButton != MouseButton.Left || start.X < 0 || start.Y < 0 || start.X > Map.Width || start.Y > Map.Height) return;
        if (currentTool == Tool.Lore) { Safe(() => WorldDialog(start)); return; }
        if (currentTool != Tool.Measure && !CanDraw()) return;
        if (!FrameCurrent && (bucket && currentTool is (Tool.Land or Tool.Water or Tool.Paint or Tool.Erase) || landOnly && currentTool == Tool.Stamp ||
            currentTool is (Tool.Paint or Tool.Biome) && (Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Alt)) != 0))
        {
            status.Text = L("Rendu en cours, réessayer après l’affichage.", "Rendering, retry once visible."); return;
        }
        if (currentTool is (Tool.Paint or Tool.Biome) && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            Safe(() => PickTexture(start)); return;
        }
        if (currentTool == Tool.Paint && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) && surface != null)
        {
            ink = ColorAt(World(lastScreen)); texture = ""; ToolPanel(); status.Text = ink; return;
        }
        if (bucket && currentTool is Tool.Land or Tool.Water or Tool.Paint or Tool.Erase)
        {
            FillConnected(start);
            return;
        }
        if (vector)
        {
            if (e.ClickCount >= 2) { Finish(); return; }
            if (IsLandTool) { AddLandVertex(start); return; }
            if (draft.Count == 0 || draft[^1] != start) draft.Add(start);
            if (currentTool == Tool.Measure) Measure(draft);
            Overlay(); return;
        }
        if (currentTool == Tool.Select)
        {
            bool add = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            var chosen = vm.Selection.FirstOrDefault();
            if (chosen != null && vm.Selected.Count == 1 && EditableNodes(chosen) && !chosen.Locked)
            {
                var probe = World(lastScreen);
                node = -1;
                double nearest = 7;
                for (int j = 0; j < chosen.Points.Length; j++)
                {
                    double distance = chosen.Points[j].Distance(probe) * zoom;
                    if (distance < nearest) { nearest = distance; node = j; }
                }
                if (node < 0 && chosen.Smooth && chosen.HandlesIn != null)
                {
                    for (int k = 0; k < chosen.Points.Length; k++)
                    {
                        bool left = (k > 0 || chosen.Kind == Kind.Region) && chosen.HandlesIn[k].Distance(probe) * zoom < 7;
                        bool right = (k + 1 < chosen.Points.Length || chosen.Kind == Kind.Region) && chosen.HandlesOut![k].Distance(probe) * zoom < 7;
                        if (!left && !right) continue;
                        node = k; gesture = left ? "in" : "out"; viewport.CaptureMouse(); return;
                    }
                }
                if (node >= 0)
                {
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
                    {
                        if (chosen.Points.Length > (chosen.Kind == Kind.Region ? 3 : 2))
                            vm.Transform(i => Curves.Remove(i, node));
                        return;
                    }
                    gesture = "node"; viewport.CaptureMouse(); return;
                }
            }
            var hit = PickCanvasItem(start, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            if (hit != null)
            {
                if (add || !vm.Selected.Contains(hit.Id)) vm.SelectObjects([hit], add);
                if (e.ClickCount >= 2 && !hit.Locked)
                {
                    if (hit.Kind == Kind.Text) EditText(hit);
                    else if (EditableNodes(hit))
                    {
                        vm.Transform(i => i.Id == hit.Id ? Curves.Insert(i, start) : i);
                    }
                    else if (hit.Kind == Kind.Region) TerritoryAppearance(hit);
                    else Properties(hit);
                    return;
                }
                if (vm.Selection.Any(i => !i.Locked)) BeginDrag();
                else { ToolPanel(); Overlay(); return; }
            }
            else
            {
                if (!add) vm.Selected.Clear(); gesture = lasso ? "lasso" : "box";
                if (lasso) { draft.Clear(); draft.Add(start); }
            }
            ToolPanel(); Overlay();
        }
        else if (currentTool == Tool.Text) { EditText(Make([start]), true); return; }
        else if (currentTool == Tool.Light) { Place(Make([start])); return; }
        else
        {
            draft.Clear(); pressures.Clear(); force = 1; stylusStroke = false;
            if (brush) SamplePen(e);
            StrokePoint(start); gesture = "stroke";
        }
        viewport.CaptureMouse();
    }
    void PointerMove(object sender, MouseEventArgs e)
    {
        if (gesture == "stroke" && stylusStroke) SamplePen(e);
        MoveAt(e.GetPosition(viewport));
    }
    void MoveAt(Point screen)
    {
        pointer = Locate(screen);
        coords.Text = $"X {pointer.X:0}   Y {pointer.Y:0}";
        if (gesture == null && currentTool == Tool.Select) return;
        if (gesture == "pan")
        {
            offsetX += screen.X - lastScreen.X; offsetY += screen.Y - lastScreen.Y; lastScreen = screen; Position(); return;
        }
        if (gesture == "stroke" && draft.Count > 0 && (currentTool != Tool.Stamp || mass) &&
            pointer.Distance(draft[^1]) >= (currentTool == Tool.Stamp ? Math.Max(2, spread * .32f) : Math.Max(.8f, size * .025f)))
            StrokePoint(pointer);
        if (gesture == "lasso" && pointer.Distance(draft[^1]) * zoom >= 3) draft.Add(pointer);
        if (currentTool == Tool.Measure && draft.Count > 0) Measure([.. draft, pointer]);
        Overlay();
    }
    void PointerUp(object sender, MouseButtonEventArgs e)
    {
        if (gesture == null) return;
        ReleaseAt(e.GetPosition(viewport));
    }
    void ReleaseAt(Point screen)
    {
        pointer = Locate(screen);
        var action = gesture; gesture = null; viewport.ReleaseMouseCapture();
        if (action == "pan") return;
        if (action == "stroke" && draft.Count != 0)
        {
            if (currentTool == Tool.Stamp && !mass) draft[0] = pointer;
            else if (pointer.Distance(draft[^1]) > 1) StrokePoint(pointer);
            var points = draft.ToList(); draft.Clear();
            if (currentTool == Tool.Stamp) Scatter(points);
            else Place(Make(points.ToArray()) with { Pressure = currentTool != Tool.Biome && stylusStroke ? pressures.ToArray() : null });
        }
        if (action == "move" && pointer.Distance(start) * zoom >= 2)
        {
            movingMany = vm.Selected.Count > 1;
            try { if (batchMove?.Apply(pointer - start) != true) Overlay(); }
            finally { movingMany = false; batchMove = null; }
            return;
        }
        batchMove = null;
        if (action is "node" or "in" or "out" && pointer != start)
            vm.Transform(i => Curves.Move(i, node, pointer, action == "in" ? -1 : action == "out" ? 1 : 0));
        if (action == "box")
        {
            var rect = new Rect(Screen(start), Screen(pointer));
            vm.SelectObjects(vm.Layer.Items.Where(i => i.Points.Any(p => rect.Contains(Screen(p)))), true); ToolPanel();
        }
        if (action == "lasso")
        {
            if (draft.Count >= 3)
            {
                var area = new PathGeometry([new PathFigure(Screen(draft[0]), [new PolyLineSegment(draft.Skip(1).Select(Screen), true)], true)]);
                vm.SelectObjects(vm.Layer.Items.Where(i => i.Points.Any(p => area.FillContains(Screen(p)))), true);
            }
            draft.Clear(); ToolPanel();
        }
        Overlay();
    }
    (Pt min, Pt max) SelectionBounds(Item[] items)
    {
        var (a, b) = Session.Bounds(items);
        foreach (var item in items.Where(i => i.Kind is Kind.Text or Kind.Stamp))
        {
            var (min, max) = item.Kind == Kind.Stamp ? stampHits.Bounds(Map, item) : LabelTypesetter.Bounds(item);
            if (items.Length == 1) return (min, max);
            a = new(Math.Min(a.X, min.X), Math.Min(a.Y, min.Y));
            b = new(Math.Max(b.X, max.X), Math.Max(b.Y, max.Y));
        }
        return (a, b);
    }
    static bool EditableNodes(Item i) => i.BorderIds == null && i.Kind is Kind.Road or Kind.Line or Kind.Border or Kind.River or Kind.Region || i.Kind == Kind.Text && i.Points.Length > 1;
    readonly TranslateTransform dragTransform = new();
    bool dragging;
    Session.MoveBatch? batchMove;
    void BeginDrag()
    {
        gesture = "move";
        batchMove = vm.PrepareMove();
        dragging = false;
        Overlay();
    }
    void Overlay()
    {
        if (gesture == null) UpdateHistoryButtons();
        if (gesture == "move" && dragging && !player && !home)
        {
            dragTransform.X = (pointer.X - start.X) * zoom;
            dragTransform.Y = (pointer.Y - start.Y) * zoom;
            return;
        }
        dragging = false;
        overlay.Children.Clear(); if (home || appearance != null) return;
        void At(FrameworkElement e, Point p, double offset = 0)
        {
            Canvas.SetLeft(e, p.X - offset); Canvas.SetTop(e, p.Y - offset); overlay.Add(e);
        }
        void Ring(Pt p, double radius, string color = "#F7EAFD")
        {
            At(new Ellipse { Width = 2 * radius, Height = 2 * radius, Stroke = Brush(color), StrokeThickness = 1.5, Fill = Brush("#20222222") }, Screen(p), radius);
        }
        void RectAt(Pt a, Pt b)
        {
            Rect r = new(Screen(a), Screen(b));
            At(new Rectangle { Width = r.Width, Height = r.Height, Stroke = Brush("#F8EAFF"), StrokeThickness = 1.5, StrokeDashArray = [5, 3], Fill = Brush("#208F64CC") }, r.TopLeft);
        }
        if (currentTool == Tool.Lore && showMarkers)
            foreach (var w in WorldAtlas.Records(Map, player))
            {
                Ring(w.Position, 6, w.Secret ? "#FF9683" : "#F6DB92"); At(Box(Txt(w.Name, 11), Bar, 1, 3), Screen(w.Position), -6);
            }
        if (gesture == "box") RectAt(start, pointer);
        if (vm.Selected.Count != 0 && !player && vm.Layer.Visible)
        {
            Pt d = gesture == "move" ? pointer - start : default;
            var items = (gesture == "move" || movingMany) && batchMove != null ? batchMove.Items : vm.Selection.ToArray();
            if (items.Length > 0)
            {
                var bounds = items.Length == 1 ? SelectionBounds(items) : Session.Bounds(items);
                if (!HighlightTerrain(items, bounds, d)) RectAt(bounds.min + d, bounds.max + d);
                if (items.Length == 1 && EditableNodes(items[0]))
                {
                    Item path = items[0];
                    if (gesture is "node" or "in" or "out")
                        path = Curves.Move(path, node, pointer, gesture == "in" ? -1 : gesture == "out" ? 1 : 0);
                    bool preview = gesture is "node" or "move" && path.Kind == Kind.Border;
                    bool handles = path.HandlesIn != null;
                    if (preview && !handles) path = Curves.Manual(path);
                    if (path.Smooth && path.HandlesIn != null)
                    {
                        var curve = new PathFigure { StartPoint = Screen(path.Points[0] + d) };
                        int n = path.Points.Length;
                        for (int i = 0; i < n - (path.Kind == Kind.Region ? 0 : 1); i++)
                        {
                            int j = (i + 1) % n;
                            Point a = Screen(path.Points[i] + d), b = Screen(path.Points[j] + d);
                            Pt u = path.HandlesOut![i] + d, v = path.HandlesIn[j] + d;
                            curve.Segments.Add(new BezierSegment(Screen(u), Screen(v), b, true));
                            void Handle(Point p, Pt q)
                            {
                                var target = Screen(q);
                                overlay.Add(new Line { X1 = p.X, Y1 = p.Y, X2 = target.X, Y2 = target.Y, Stroke = Brush("#D9BCFF"), StrokeThickness = 1.4 });
                                Ring(q, 4, "#D6A5FF");
                            }
                            if (handles) { Handle(a, u); Handle(b, v); }
                        }
                        overlay.Add(new System.Windows.Shapes.Path { Data = new PathGeometry([curve]), Stroke = Brush("#FFE7AE"), StrokeThickness = 1.4 });
                    }
                    if (path.Kind == Kind.Region && path.Points.Length > 200)
                    {
                        // Dense coastlines have thousands of editable vertices. Keep
                        // nearby points selectable without allocating an Ellipse per cell.
                        var curve = new Polyline { Stroke = Brush("#FFE7AE"), StrokeThickness = 1.4 };
                        int shown = 0;
                        Point last = new(-100, -100);
                        foreach (var pt in path.Points)
                        {
                            var q = Screen(pt + d);
                            curve.Points.Add(q);
                            if (q.X < 0 || q.X > viewport.ActualWidth || q.Y < 0 || q.Y > viewport.ActualHeight ||
                                (q - last).Length < 18 || shown >= 320) continue;
                            last = q; shown++; Ring(pt + d, 4);
                        }
                        curve.Points.Add(curve.Points[0]);
                        overlay.Add(curve);
                    }
                    else foreach (var pt in path.Points) Ring(pt + d, 5);
                }
            }
        }
        if (gesture == "move")
        {
            dragTransform.X = dragTransform.Y = 0;
            foreach (UIElement visual in overlay.Children) visual.RenderTransform = dragTransform;
            dragging = true;
        }
        if (currentTool == Tool.Stamp)
        {
            if (!player && gesture is null or "stroke" && (viewport.IsMouseOver || placementProbe))
                ShowStamp();
            if (!mass || player) return;
        }
        if (viewport.IsMouseOver && !player && !bucket && !vector && (brush || currentTool is Tool.Stamp or Tool.Light))
            Ring(pointer, (currentTool == Tool.Stamp && mass ? spread : size / 2) * zoom);
        if (division != null && !player) HighlightDivision(division);
        bool targetVisible = IsLandTool && !player && FrameCurrent && gesture == null && viewport.IsMouseOver;
        if (targetVisible) ShowLandTarget();
        if (draft.Count == 0) return;
        bool pathGuide = currentTool is Tool.Road or Tool.River or Tool.Line;
        var line = new Polyline
        {
            Stroke = Brush(pathGuide ? ink : vector ? "#F7DEA6" : "#85FFE9B6"),
            StrokeThickness = pathGuide ? Math.Max(2, size * zoom) : vector || gesture == "lasso" ? 2 : Math.Max(1, size * zoom),
            Opacity = pathGuide ? opacity : 1,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };
        var aim = targetVisible ? landTarget : IsLandTool && !viewport.IsMouseOver ? draft[^1] : pointer;
        var shore = CoastalMode && !player && FrameCurrent ? ShoreOf(renderer.CaptureLand()) : null;
        void Leg(Pt from, Pt to)
        {
            if (shore?.Follow(from, to) is { Length: > 2 } arc)
                for (int i = 1; i < arc.Length - 1; ++i) line.Points.Add(Screen(arc[i]));
            line.Points.Add(Screen(to));
        }
        if (shore != null && draft.Count is >= 2 and < 512 &&
            shore.Snap(aim, 1.5f) != null && draft.All(p => shore.Snap(p, 1.5f) != null) &&
            shore.Territory([.. draft, aim]) is { } coast)
        {
            foreach (var pt in draft) Ring(pt, 3);
            foreach (var pt in coast) line.Points.Add(Screen(pt));
            line.Points.Add(line.Points[0]);
            line.Fill = new SolidColorBrush(Brush(ink).Color) { Opacity = areaFill * opacity };
            overlay.Add(line);
            return;
        }
        // The guide goes below the vertex handles. Finished paths use the
        // renderer and retain their actual texture, curves and bridge details.
        if (pathGuide) overlay.Add(line);
        line.Points.Add(Screen(draft[0]));
        for (int i = 0; i < draft.Count; i++)
        {
            if (vector) Ring(draft[i], 3);
            if (i > 0) Leg(draft[i - 1], draft[i]);
        }
        Leg(draft[^1], aim);
        if (currentTool == Tool.Region)
        {
            Leg(aim, draft[0]);
            line.Fill = new SolidColorBrush(Brush(ink).Color) { Opacity = areaFill * opacity };
        }
        if (!pathGuide) overlay.Add(line);
    }
    void Wheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true; if (gesture != null) return; int dir = Math.Sign(e.Delta);
        if (appearance != null) ZoomAt(Math.Pow(1.15, e.Delta / 120d), e.GetPosition(viewport));
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) ResizeTool(dir);
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (currentTool == Tool.Select && !player) vm.Arrange(1, dir * 10); else if (!player && currentTool is Tool.Stamp or Tool.Paint or Tool.Text)
            {
                angle += dir * 10;
                if (angle > 180) angle -= 360;
                if (angle < -180) angle += 360;
                if (angleControl != null) angleControl.Value = angle;
                Overlay();
            }
        }
        else ZoomAt(Math.Pow(1.15, e.Delta / 120d), e.GetPosition(viewport));
    }
    void ResizeTool(int dir)
    {
        if (player) return;
        if (currentTool == Tool.Select) vm.Arrange(dir > 0 ? 1.1f : .9f, 0);
        else if (sizeControl != null)
        {
            size = Math.Clamp(size * (dir > 0 ? 1.1f : .9f), 1, (float)sizeControl.Maximum);
            sizeControl.Value = size;
            Overlay();
        }
    }
    void Shortcut(object sender, KeyEventArgs e)
    {
        if (exporting || Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;
        if (appearance != null)
        {
            if (e.Key == Key.Escape) { e.Handled = true; CancelAppearance(); }
            else if (e.Key == Key.D0 && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; Fit(); }
            else if (e.Key == Key.D1 && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; ZoomAt(1 / zoom); }
            return;
        }
        if (!home && e.Key == Key.F6 && gesture == null)
        {
            e.Handled = true; FocusNextArea(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); return;
        }
        if (!home && e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true; Safe(QuickFind); return;
        }
        if (Keyboard.FocusedElement is TextBox) return;
        // The map owns Tab in drawing mode. Controls keep standard keyboard navigation.
        if (Keyboard.FocusedElement != viewport && e.Key is Key.Tab or Key.Space or Key.Enter) return;
        e.Handled = true;
        if (gesture != null) { if (e.Key == Key.Escape) CancelGesture(); return; }
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key == Key.N) { New(); return; }
        if (ctrl && e.Key == Key.O) { Safe(ChooseFile); return; }
        if (e.Key == Key.F1) { Help(); return; }
        if (e.Key == Key.F11)
        {
            if (!fullscreen) { previousState = WindowState; WindowState = WindowState.Normal; WindowStyle = WindowStyle.None; WindowState = WindowState.Maximized; }
            else { WindowStyle = WindowStyle.SingleBorderWindow; WindowState = previousState; }
            fullscreen = !fullscreen; return;
        }
        if (home) { e.Handled = false; return; }
        if (ctrl)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                if (e.Key == Key.I) { ToggleInspector(); return; }
                if (e.Key == Key.L) { ToggleLayers(); return; }
            }
            switch (e.Key)
            {
                case Key.S: Save(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); return;
                case Key.P: ExportDialog(); return;
                case Key.D0: Fit(); return;
                case Key.D1: ZoomAt(1 / zoom); return;
            }
            if (player) return;
            switch (e.Key)
            {
                case Key.Z: UndoGesture(); break;
                case Key.Y: if (draft.Count == 0) { vm.Redo(); ToolPanel(); } break;
                case Key.A: SetTool(Tool.Select); vm.SelectObjects(vm.Layer.Items); ToolPanel(); Overlay(); break;
                case Key.C: vm.Copy(); break;
                case Key.X: vm.Copy(); vm.Delete(); break;
                case Key.D: vm.Copy(); vm.Paste(); break;
                case Key.V: vm.Paste(); break;
                case Key.G: vm.Group(!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); break;
                default: e.Handled = false; break;
            }
            return;
        }
        switch (e.Key)
        {
            case Key.Space: return;
            case Key.Tab: ToggleFocus(); return;
            case Key.Delete: if (!player) vm.Delete(); return;
            case Key.Escape: if (division != null) { CancelDivision(); return; } vm.Selected.Clear(); CancelGesture(); ToolPanel(); return;
            case Key.Back: BackPoint(); return;
            case Key.Enter: Finish(); return;
            case Key.W: ResizeTool(1); return;
            case Key.S: ResizeTool(-1); return;
            case Key.H:
            case Key.J:
                if (player) return;
                if (currentTool == Tool.Select) vm.Arrange(1, 0, e.Key == Key.H, e.Key == Key.J);
                else { if (e.Key == Key.H) flipX = !flipX; else flipY = !flipY; Overlay(); }
                return;
        }
        foreach (var tool in Enum.GetValues<Tool>()) if (KeyFor(tool) == e.Key.ToString()) { ActivateTool(tool); return; }
        e.Handled = false;
    }
}
