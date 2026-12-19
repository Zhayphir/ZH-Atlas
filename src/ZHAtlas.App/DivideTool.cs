using System.Windows.Shapes;

namespace ZHAtlas.App;

sealed partial class Studio
{
    Item? division;
    bool retainSmall;
    string divisionName = "", divisionColor = "";
    static readonly string[] provinceColors = ["#3C789C", "#B56443", "#578154", "#9271A4", "#CE9B39"];

    void StartDivision(Item source)
    {
        if (!vm.CanDivide(source) || player || home || CurrentGround() == null) return;
        SetTool(Tool.Border);
        division = source;
        smooth = false;
        retainSmall = false;
        var old = Brush(source.Color).Color;
        divisionColor = provinceColors.MaxBy(c =>
        {
            var sample = Brush(c).Color;
            return Math.Abs(old.R - sample.R) + Math.Abs(old.G - sample.G) + Math.Abs(old.B - sample.B);
        })!;
        divisionName = L("Territoire ", "Territory ") + (1 + vm.Layer.Items.Count(i => i.Kind == Kind.Region));
        status.Text = L("Clique sur le contour doré pour commencer.", "Click the gold outline to start.");
        ToolPanel(); Overlay();
    }

    void CancelDivision()
    {
        var source = division;
        SetTool(Tool.Select);
        if (source != null && vm.CanDivide(source)) vm.Select([source]);
        ToolPanel(); Overlay();
        status.Text = L("Division annulée.", "Split cancelled.");
    }

    void DivisionPanel(StackPanel p)
    {
        var name = Field(divisionName, 100);
        name.TextChanged += (_, _) => divisionName = name.Text;
        var palette = Row();
        foreach (var color in provinceColors)
        {
            var paint = Btn(color == divisionColor ? "✓" : "", () => { divisionColor = color; ToolPanel(); Overlay(); }, false, color);
            paint.Background = Brush(color); paint.Width = 33; paint.Height = 30;
            palette.Add(paint);
        }
        p.Add(Head(L("Diviser le territoire", "Split territory")),
            Txt(L("Pars du contour doré et rejoins-le ailleurs. Place des points à l’intérieur pour faire des virages.",
                "Start on the gold outline and meet it again elsewhere. Click inside to add bends."), 12, Muted),
            Head(L("Nouvelle province", "New province")), name, palette,
            Head(L("Garder le nom initial sur", "Keep original name on")),
            Choice(L("La grande partie|La petite partie", "The larger part|The smaller part").Split('|'),
                retainSmall ? 1 : 0, i => retainSmall = i == 1),
            Row(Btn(L("Retirer", "Back"), BackPoint), Btn(L("Annuler", "Cancel"), CancelDivision)));
    }

    float SplitTolerance => (float)(2 * Math.Max(1, Math.Sqrt((double)Map.Width * Map.Height / 2097152)));
    Pt? SplitEdge(Item source, Pt p, LandSurface land, float radius)
    {
        if (RegionSplit.Snap(source, p, radius) is not { } edge) return null;
        if (land.Contains(edge)) return edge;
        if (ShoreOf(land).Snap(edge, SplitTolerance) is { } bank) return bank;
        return LandPaths.NearLand(edge, SplitTolerance, land.Contains);
    }

    Item? FitDivider(Item source, Item line, LandSurface land, bool outerChanged)
    {
        float reach = outerChanged ? Map.Width + Map.Height : Math.Max(SplitTolerance, shoreRadius);
        int end = line.Points.Length - 1;
        foreach (int j in new[] { 0, end })
        {
            var p = line.Points[j];
            if (SplitEdge(source, p, land, reach) is not { } edge) return null;
            var neighbour = line.Points[j == 0 ? 1 : end - 1];
            if (ShoreOf(land).Approach(neighbour, edge, out _, out var dry)) edge = dry;
            if (edge != p) line = Curves.Move(line, j, edge);
        }
        return Curves.FitToLand(line, i => LandPaths.OnLand(i, land.Contains), true, true);
    }

    void AddDivisionPoint(Item source, Pt point, LandSurface land)
    {
        if (!vm.CanDivide(source)) { CancelDivision(); return; }
        var snapTo = SplitEdge(source, point, land, shoreRadius);
        if (snapTo != null) point = snapTo.Value;
        else if (draft.Count == 0 || !land.Contains(point) || !RegionSplit.Contains(source, point))
        {
            status.Text = L("Vise le bord doré pour les extrémités et la terre pour les points intermédiaires.",
                "Use the gold edge for the ends and the territory interior for intermediate points.");
            return;
        }
        if (draft.Count > 0 && (draft[^1].Distance(point) < .01f || draft[0].Distance(point) < .01f)) return;
        draft.Add(point);
        if (draft.Count >= 2 && snapTo != null) Finish();
        else status.Text = L("Rejoins un autre bord pour diviser.", "Meet another edge to split.");
        Overlay();
    }

    async Task FinishDivision(Item source, Item line, LandSurface land)
    {
        int token = ++pathGeneration, version = revision;
        int w = Map.Width, h = Map.Height;
        if (RegionSplit.Snap(source, line.Points[^1], SplitTolerance) == null)
        {
            status.Text = L("Termine sur le contour doré.", "Finish on the gold edge.");
            return;
        }
        var fitted = FitDivider(source, line, land, false);
        if (fitted == null)
        {
            status.Text = L("Le trait quitte les terres. Retire un point et corrige son trajet.",
                "The cut leaves dry land. Remove a point and adjust the path.");
            return;
        }
        status.Text = L("Vérification des deux surfaces…", "Checking both areas…");
        try
        {
            var pieces = await Task.Run(() => RegionSplit.Compute(w, h, land.Contains, source, fitted));
            if (stopping || player || home || token != pathGeneration || !ReferenceEquals(division, source)) return;
            if (version != revision || !vm.CanDivide(source) || !draft.SequenceEqual(line.Points))
            {
                status.Text = L("Carte modifiée · vérifie la découpe.", "Map changed · review the cut.");
                return;
            }
            if (pieces == null)
            {
                status.Text = L("Il faut deux zones fermées. Retire un point pour corriger le tracé.",
                    "Two closed areas are required. Remove a point to adjust the path.");
                return;
            }
            if (!vm.Divide(source, fitted, pieces, divisionName, divisionColor, retainSmall, PrivateTerrain()))
            {
                status.Text = L("Division refusée. Vérifie le calque et ses verrous.", "Split rejected. Check the layer and locks.");
                return;
            }
            var selected = vm.Selection.Single();
            division = null;
            SetTool(Tool.Select);
            vm.Select([selected]); ToolPanel(); Overlay();
            status.Text = L("Deux territoires liés · Ctrl+Z pour annuler", "Two linked regions · Ctrl+Z to undo");
        }
        catch (Exception ex)
        {
            if (validation) throw;
            if (!home && token == pathGeneration) Error(ex);
        }
    }

    void HighlightDivision(Item source)
    {
        var line = new Polyline
        {
            Stroke = Brush("#F5D585"), StrokeThickness = 2, StrokeDashArray = [5, 3],
            Fill = Brush("#1CFFDD87"), StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false
        };
        foreach (var p in source.Points) line.Points.Add(Screen(p));
        line.Points.Add(line.Points[0]);
        overlay.Add(line);
    }
}
