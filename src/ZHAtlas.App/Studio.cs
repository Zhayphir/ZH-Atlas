using SkiaSharp;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;

namespace ZHAtlas.App;

enum Tool { Select, Hand, Land, Water, Paint, Erase, Stamp, Road, River, Border, Line, Region, Text, Light, Measure, Lore, MaskHide, MaskReveal, Biome }
sealed partial class Studio
{

    int inspectorWidth = 259, stackWidth = 300;
    ScrollViewer? inspectorView;
    readonly Image picture = new(), mini = new() { Height = 108, Stretch = Stretch.Uniform };
    readonly Canvas overlay = new() { IsHitTestVisible = false };
    Grid viewport = new();
    readonly TextBlock status = Txt("", 12, Accent), count = Txt("", 12, Muted), coords = Txt("", 12, Muted), docTitle = Txt("", 14, Ink, true);
    readonly Button zoomLabel = new() { Content = "100 %" };
    StackPanel inspector = new(), layers = new();
    readonly Dictionary<Tool, Button> buttons = [];
    bool focus, player, snap, showNavigator = true;
    Tool currentTool = Tool.Land;
    double zoom = 1, offsetX, offsetY;
    double fit => Math.Max(.0001, Math.Min((viewport.ActualWidth - 52) / Map.Width, (viewport.ActualHeight - 52) / Map.Height));
    static readonly string[] Glyphs = [
        "M4 2 L20 13 12 14 9 21 Z",
        "M5 12 L5 8 Q6 6.5 8 8 L8 4 Q10 2 11 4 L11 10 11 3 Q13 1 14 3 L14 10 14 5 Q16 3 17 5 L17 11 17 8 Q19 7 20 9 L20 15 Q20 19 17 22 L8 22 3 15 Q2 12 5 12 L8 15 8 8",
        "M2 20 L10 4 15 13 18 8 23 20 Z M7 10 L10 12 13 10",
        "M2 7 Q5 3 9 7 T16 7 T23 7 M2 13 Q5 9 9 13 T16 13 T23 13 M2 19 Q5 15 9 19 T16 19 T23 19",
        "M9 14 L19 3 Q24 0 21 6 L12 17 Z M9 14 Q5 13 3 18 L2 21 Q12 23 12 17",
        "M3 13 L14 2 22 10 11 21 8 21 3 16 Z M8 8 L16 16 M10 21 L22 21",
        "M4 17 L4 14 Q4 12 8 12 L10 12 Q5 2 12 2 Q19 2 14 12 L16 12 Q20 12 20 14 L20 17 Z M5 21 L19 21",
        "M3 21 Q13 17 9 12 C5 7 11 4 15 2 M12 21 Q21 17 15 11 Q11 6 20 2",
        "M5 2 C22 8 1 14 19 22 M18 3 Q8 10 13 16 M3 8 Q6 13 10 13",
        "M2 20 L5 17 M7 15 L10 12 M12 10 L10 7 M12 5 L15 3 M17 3 L21 3 M19 20 L19 10 23 12 19 14",
        "M5 18 C6 3 17 21 19 5 M2 18 L6 18 6 22 2 22 Z M17 2 L21 2 21 6 17 6 Z",
        "M2 8 L9 3 21 6 17 20 8 21 Z M8 10 L15 7 M7 15 L16 11 M11 17 L15 15",
        "M3 8 L3 4 21 4 21 8 M12 4 L12 21 M8 21 L16 21",
        "M12 7 A5 5 0 1 0 12.1 7 M12 1 L12 4 M12 20 L12 23 M1 12 L4 12 M20 12 L23 12 M4 4 L6 6 M18 18 L20 20 M4 20 L6 18 M18 6 L20 4",
        "M2 16 L16 2 22 8 8 22 Z M6 12 L9 15 M10 8 L12 10 M14 4 L17 7",
        "M12 22 Q4 13 4 10 A8 8 0 1 1 20 10 Q20 13 12 22 Z M12 7 A3 3 0 1 0 12.1 7",
        "M12 2 A10 10 0 1 0 12.01 2 M6 12 H18",
        "M12 2 A10 10 0 1 0 12.01 2 M6 12 H18 M12 6 V18",
        "M3 20 Q8 6 21 3 Q22 19 9 20 L6 18 M3 22 L16 9 M11 14 L11 9 M11 14 L16 14"];
    static readonly string[] DefaultKeys = "V P M X B E O R I F L G T K U N D A C".Split();
    string ToolName(Tool t) => L("Sélection|Main|Terres|Océan|Peinture|Gomme|Tampons|Route|Rivière|Frontière|Tracé|Territoire|Texte|Lumière|Mesure|Univers|Masquer|Révéler|Biomes", "Select|Pan|Land|Ocean|Brush|Eraser|Stamps|Road|River|Border|Path|Territory|Text|Light|Measure|World|Hide mask|Reveal mask|Biomes").Split('|')[(int)t];
    string KeyFor(Tool t)
    {
        if (settings.Keys.TryGetValue(t.ToString(), out var saved)) return saved;
        var key = DefaultKeys[(int)t];
        if (t != Tool.Biome || !settings.Keys.ContainsValue(key)) return key;
        // A pre-biome shortcut file may have assigned C to a different tool.
        return "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Where(c => !"WSHJ".Contains(c)).Select(c => c.ToString())
            .First(k => !settings.Keys.ContainsValue(k));
    }
    static TextBlock IconText(string code, int size = 17)
    {
        var text = Txt(char.ConvertFromUtf32(Convert.ToInt32(code, 16)), size);
        text.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"); text.Margin = new(1); return text;
    }
    static Button IconBtn(string code, string tip, Action action)
    {
        var b = Btn(IconText(code), action, false, tip); b.Padding = new(7, 6, 7, 6); b.Background = Brush(Bar); b.BorderThickness = new(0); return b;
    }
    static void Detach(FrameworkElement e)
    {
        if (e.Parent is Panel p) p.Children.Remove(e);
        else if (e.Parent is Decorator d) d.Child = null;
        else if (e.Parent is ContentControl c) c.Content = null;
    }
    void Editor()
    {
        foreach (var e in new FrameworkElement[] { picture, detailImage, mini, viewFrame, overlay, status, count, coords, docTitle, zoomLabel }) Detach(e);
        viewport = new Grid { ClipToBounds = true, Background = Brush("#101014"), Focusable = true };
        picture.HorizontalAlignment = HorizontalAlignment.Left; picture.VerticalAlignment = VerticalAlignment.Top;
        picture.Stretch = Stretch.Fill; picture.IsHitTestVisible = false;
        // Canvas arranges the bitmap at its full logical size before the zoom matrix.
        var plane = new Canvas { IsHitTestVisible = false };
        plane.Add(picture, detailImage); viewport.Add(plane, overlay);
        viewport.PreviewMouseDown += PointerDown; viewport.MouseMove += PointerMove; viewport.PreviewMouseUp += PointerUp;
        viewport.PreviewMouseWheel += Wheel;
        viewport.MouseLeave += (_, _) => { if (gesture == null && (currentTool == Tool.Stamp || brush)) Overlay(); };
        viewport.LostMouseCapture += (_, _) => { if (gesture != null) CancelGesture(); };
        viewport.SizeChanged += ResizeViewport;
        mini.MouseLeftButtonDown -= MiniClick; mini.MouseLeftButtonDown += MiniClick;
        mini.Cursor = Cursors.Hand;
        inspector = Col(); layers = Col();
        inspectorView = Scroll(inspector);
        var left = Box(inspectorView, PanelBg, 11);
        var nav = new Grid { Height = 108, ClipToBounds = true };
        nav.Add(mini, new Canvas { IsHitTestVisible = false }.Add(viewFrame));
        nav.SizeChanged += (_, _) => UpdateNavigator();
        BuildWorkspace(left, nav);
        Refresh(); ToolPanel(); viewport.Focus();
    }
    void SwitchPlayer(bool value)
    {
        CancelAppearance();
        ClearFrame();
        status.Text = ""; player = value; vm.Selected.Clear(); CancelGesture(); Refresh(); ToolPanel();
    }
    void ToggleFocus() { focus = !focus; ApplyWorkspace(); viewport.Focus(); }
    void ZoomOne(object sender, RoutedEventArgs e) => ZoomAt(1 / zoom);
    void MiniClick(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(mini);
        var s = Math.Min(mini.ActualWidth / Map.Width, mini.ActualHeight / Map.Height);
        CenterOn(new((float)((p.X - mini.ActualWidth / 2) / s + Map.Width / 2d), (float)((p.Y - mini.ActualHeight / 2) / s + Map.Height / 2d)));
    }
    void CenterOn(Pt p) { offsetX = viewport.ActualWidth / 2 - p.X * zoom; offsetY = viewport.ActualHeight / 2 - p.Y * zoom; Position(); }
    void Fit() { zoom = fit; CenterOn(new(Map.Width / 2f, Map.Height / 2f)); }
    void ZoomAt(double factor, Point? origin = null)
    {
        Point screen = origin ?? new(viewport.ActualWidth / 2, viewport.ActualHeight / 2);
        var p = World(screen); zoom = Math.Clamp(zoom * factor, Math.Min(fit * .2, .1), Math.Max(fit * 10, 12));
        offsetX = screen.X - p.X * zoom; offsetY = screen.Y - p.Y * zoom; Position();
    }
    Pt World(Point p) => new((float)((p.X - offsetX) / zoom), (float)((p.Y - offsetY) / zoom));
    Point Screen(Pt p) => new(p.X * zoom + offsetX, p.Y * zoom + offsetY);
    void Position()
    {
        dragging = false;
        picture.Width = Map.Width; picture.Height = Map.Height;
        picture.RenderTransform = new MatrixTransform(zoom, 0, 0, zoom, offsetX, offsetY);
        RequestDetail();
        UpdateNavigator();
        zoomLabel.Content = $"{zoom * 100:0.#} %";
        Overlay();
    }
    void Refresh()
    {
        if (division != null && !vm.CanDivide(division))
        {
            division = null; draft.Clear(); currentTool = Tool.Select;
        }
        UpdateTitle();
        if (!movingMany) LayerPanel();
        Render();
        if (movingMany) return;
        NormalizePalette();
        if (currentTool is Tool.Paint or Tool.Erase) UpdatePaintTarget();
        if (SwitchedLayer || currentTool is Tool.Road or Tool.River or Tool.Line or Tool.Biome or Tool.Select or Tool.Lore or Tool.MaskHide or Tool.MaskReveal) ToolPanel();
    }
    void LayerPanel() => RefreshLayerPanel();
}
