namespace ZHAtlas.App;

sealed partial class Studio
{
    // Reuse the central viewport and its zoom, panning and detail cache. The two
    // normal toolbars and the side panels stay mounted but cannot edit the map.
    sealed class StyleWorkspace(TerritoryStyleDraft draft, Guid source, FrameworkElement top, FrameworkElement left)
    {
        public TerritoryStyleDraft Draft { get; } = draft;
        public Guid Source { get; } = source;
        public FrameworkElement Top { get; } = top;
        public FrameworkElement Left { get; } = left;
        public bool Live { get; set; } = true;
    }
    StyleWorkspace? appearance;
    string PaletteFile => Path.Combine(validation ? Path.GetDirectoryName(recovery)! : Data, "palette.json");

    void ShowAppearance(TerritoryStyleDraft edit, Item source, FrameworkElement controls, Button apply)
    {
        var live = Check(L("Aperçu en direct", "Live preview"), true);
        void Compare(object sender, RoutedEventArgs e)
        {
            if (appearance == null) return;
            appearance.Live = live.IsChecked == true;
            Render();
        }
        live.Checked += Compare;
        live.Unchecked += Compare;
        live.Name = "LiveStyle";
        live.ToolTip = L("Décoche pour revoir la carte d’origine sans perdre tes réglages.",
            "Uncheck to compare with the original map without losing your edits.");
        live.Margin = new(7, 0, 15, 0);
        var cancel = Btn(L("Annuler", "Cancel"), CancelAppearance, tip: L("Annuler les retouches · Échap", "Discard edits · Esc"));
        cancel.Name = "CancelStyle";
        cancel.Padding = apply.Padding = new(17, 7, 17, 7);
        var header = Box(Docked(InlineBar(live, cancel, apply).DockAt(Dock.Right),
            InlineBar(Logo(34, horizontal: true), Divider(), Txt(IsColorPath(source) ? PathLabel(source) : L("Remplissage et frontière", "Fill and border"), 17, Ink, true))), Bar, 9);
        header.BorderBrush = Brush(Edge); header.BorderThickness = new(0, 0, 0, 1);
        var left = Box(controls, PanelBg, 12);
        left.BorderBrush = Brush(Edge); left.BorderThickness = new(0, 0, 1, 0);
        left.Width = 346;
        var root = (DockPanel)Content;
        appearance = new(edit, source.Id, header, left);
        headerBar.Visibility = footerBar.Visibility = Visibility.Collapsed;
        root.Children.Insert(0, header.DockAt(Dock.Top));
        root.Children.Insert(1, left.DockAt(Dock.Left));
        viewport.Cursor = Cursors.Hand;
        ApplyWorkspace();
        UpdateLayout();
        viewport.Focus();
        // A shape chosen from the layer list may be outside a zoomed-in view.
        var (a, b) = Session.Bounds([source]);
        var min = Screen(a); var max = Screen(b);
        if (min.X >= viewport.ActualWidth || min.Y >= viewport.ActualHeight || max.X <= 0 || max.Y <= 0)
            CenterOn(new((a.X + b.X) / 2, (a.Y + b.Y) / 2));
        else Position();
    }

    void CancelAppearance() => FinishAppearance(false);

    void FinishAppearance(bool commit)
    {
        if (appearance is not { } edit) return;
        if (gesture != null) CancelGesture();
        bool changed = commit && edit.Draft.HasChanges;
        if (commit)
        {
            bool wasLive = edit.Live;
            edit.Live = false; // A successful edit requests a frame of the committed document.
            try
            {
                if (player || home || !edit.Draft.Apply())
                    throw new InvalidOperationException(L("Tracé modifié ou verrouillé. Rouvre les réglages.",
                        "The shape changed or was locked. Reopen its settings."));
                if (IsColorPath(edit.Draft[edit.Source])) recentPath = edit.Source;
                else recentTerritory = edit.Source;
            }
            catch { edit.Live = wasLive; throw; }
        }
        appearance = null;
        var root = (DockPanel)Content;
        root.Children.Remove(edit.Top);
        root.Children.Remove(edit.Left);
        headerBar.Visibility = footerBar.Visibility = Visibility.Visible;
        ApplyWorkspace();
        ToolPanel();
        UpdateLayout();
        // Invalidate queued previews, even if the last input is still rendering
        // or the user cancelled while comparing against the original map.
        Render();
        viewport.Focus();
        if (changed) status.Text = L("Style modifié · Ctrl+Z pour annuler", "Style updated · Ctrl+Z to undo");
    }
}
