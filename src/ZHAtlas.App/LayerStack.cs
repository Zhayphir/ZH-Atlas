using System.Collections.ObjectModel;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // A row carries only presentation data. In particular, the list doesn't
    // enumerate the objects in the layer when a frame or selection changes.
    sealed record LayerLine(Guid Id, int Index, string Name, string Folder, int Count, bool Painted,
        bool Visible, bool Locked, bool Private, bool Active, Blend Mode, int Opacity);

    sealed class LayerStack : ListBox
    {
        readonly Studio owner;
        readonly ObservableCollection<LayerLine> rows = [];
        readonly Dictionary<Guid, Image> images = [];
        Point? mouseStart;
        Guid dragSource;
        Border? dropTarget;
        System.Windows.Media.Brush? savedBorder;

        public IEnumerable<Guid> Realized => images.Keys;
        public void Present(Guid key, BitmapSource? bitmap)
        {
            if (images.TryGetValue(key, out var image)) image.Source = bitmap;
        }

        static UIElement ThumbnailFace(Image image, bool painted)
        {
            if (!painted) return image;
            // A compact badge leaves room for the object count, even on a
            // private layer at the panel's narrowest supported width.
            var brush = new System.Windows.Shapes.Path
            {
                Data = System.Windows.Media.Geometry.Parse(Glyphs[(int)Tool.Paint]),
                Stretch = Stretch.Uniform, Width = 11, Height = 11,
                Stroke = Brushes.White, StrokeThickness = 1.1, StrokeLineJoin = PenLineJoin.Round
            };
            var badge = new Border
            {
                Background = Brush("#60447D"), CornerRadius = new(3, 0, 0, 0), Child = brush, Padding = new(2),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom
            };
            return new Grid { IsHitTestVisible = false }.Add(image, badge);
        }

        public LayerStack(Studio studio)
        {
            owner = studio;
            Name = "LayerStack";
            AutomationProperties.SetName(this, L("Pile de calques", "Layer stack"));
            BorderThickness = new Thickness(0);
            Background = Brush(Bar);
            Foreground = Brush(Ink);
            ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(this, ScrollBarVisibility.Auto);
            ScrollViewer.SetCanContentScroll(this, true);
            VirtualizingPanel.SetIsVirtualizing(this, true);
            VirtualizingPanel.SetVirtualizationMode(this, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(this, ScrollUnit.Pixel);
            ItemsSource = rows;
            SelectionChanged += (_, _) =>
            {
                if (SelectedItem is LayerLine entry) Safe(() => owner.SelectLayerAt(entry.Index));
            };
            PreviewMouseLeftButtonUp += (_, _) => { mouseStart = null; dragSource = Guid.Empty; };
            PreviewMouseMove += StartDrag;
            AllowDrop = true;
        }

        public void ClearRows()
        {
            foreach (var picture in images.Values) picture.Source = null;
            images.Clear();
            mouseStart = null;
            dragSource = Guid.Empty;
            ClearDrop();
            rows.Clear();
        }

        public void UpdateRows(bool reveal)
        {
            int selected = -1;
            int n = 0;
            for (int i = owner.Map.Layers.Count - 1; i >= 0; --i)
            {
                var layer = owner.Map.Layers[i];
                bool active = i == owner.vm.Current;
                if (owner.folderView != null && owner.folderView != layer.Folder && !active) continue;
                var row = new LayerLine(layer.Id, i, layer.Name, layer.Folder, layer.Items.Count, layer.Ground.Count > 0, layer.Visible,
                    layer.Locked, layer.Secret, active, layer.Blend, (int)Math.Round(100 * layer.Opacity));
                if (active) selected = n;
                if (n == rows.Count) rows.Add(row);
                else if (rows[n] != row) rows[n] = row;
                n++;
            }
            while (rows.Count > n) rows.RemoveAt(rows.Count - 1);
            SelectedIndex = selected;
            if (selected >= 0 && reveal) ScrollIntoView(rows[selected]);
        }

        protected override void ClearContainerForItemOverride(DependencyObject element, object item)
        {
            if (element is ListBoxItem cell && item is LayerLine row &&
                images.TryGetValue(row.Id, out var image) && ReferenceEquals(cell.Tag, image))
            {
                images.Remove(row.Id);
                image.Source = null;
                cell.Tag = null;
            }
            base.ClearContainerForItemOverride(element, item);
        }

        protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
        {
            base.PrepareContainerForItemOverride(element, item);
            if (element is not ListBoxItem cell || item is not LayerLine row) return;
            cell.Padding = cell.Margin = cell.BorderThickness = new Thickness(0);
            cell.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            cell.VerticalContentAlignment = VerticalAlignment.Stretch;
            cell.Background = Brush(Bar);
            AutomationProperties.SetName(cell, row.Name + (row.Painted ? L(" · sol peint", " · painted ground") : ""));
            var tile = new Border
            {
                Height = 56, Padding = new Thickness(1), CornerRadius = new CornerRadius(5),
                Background = Brush(row.Active ? "#3E3154" : PanelBg),
                BorderBrush = Brush(row.Active ? "#9878BB" : Bar), BorderThickness = new Thickness(1)
            };
            var eye = LayerButton(row.Visible ? "E7B3" : "ED1A",
                L(row.Visible ? "Masquer " : "Afficher ", row.Visible ? "Hide " : "Show ") + row.Name,
                () => Toggle(row, false), "ToggleLayerVisibility");
            var locked = LayerButton(row.Locked ? "E72E" : "E785",
                L(row.Locked ? "Déverrouiller " : "Verrouiller ", row.Locked ? "Unlock " : "Lock ") + row.Name,
                () => Toggle(row, true), "ToggleLayerLock");
            eye.Opacity = row.Visible ? 1 : .54;
            locked.Opacity = row.Locked ? 1 : .48;
            var image = new Image { Stretch = Stretch.Uniform, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var frame = new Border
            {
                Background = Checkers, BorderBrush = Brush(row.Active ? Accent : "#534F5A"),
                BorderThickness = new Thickness(1), Width = 49, Height = 37, CornerRadius = new CornerRadius(2),
                Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = ThumbnailFace(image, row.Painted)
            };
            frame.ToolTip = (row.Painted ? L("Sol peint", "Painted ground") + Environment.NewLine : "") +
                L("Aperçu isolé avant fusion. Les calques denses sont échantillonnés.",
                "Isolated preview before blending. Dense layers are sampled.");
            var name = LayerLabel(row.Name, 12, row.Visible ? Ink : Muted, row.Active);
            name.Margin = new Thickness(0, 0, 0, 2);
            string objects = $"{row.Count:N0} {L("obj.", row.Count == 1 ? "item" : "items")}";
            string content = row.Painted && row.Count == 0 ? L("Sol", "Ground") : objects;
            var caption = LayerLabel($"{row.Opacity}%  ·  {content}" +
                (row.Mode == Blend.Normal ? "" : "  ·  " + BlendLabel(row.Mode)), 11, row.Active ? Accent : Muted);
            caption.Margin = new Thickness(0);
            var labels = Col(name, caption);
            labels.VerticalAlignment = VerticalAlignment.Center;
            var nameTip = row.Folder.Length == 0 ? row.Name : row.Folder + "   /   " + row.Name;
            labels.ToolTip = nameTip + Environment.NewLine + BlendLabel(row.Mode) + "   ·   " + row.Opacity + " %" +
                (row.Painted ? Environment.NewLine + L("Textures et biomes au sol, sous les objets de la carte.",
                    "Ground textures and biomes beneath all map objects.") : "") +
                Environment.NewLine + L("Double-clic pour renommer. Glisser pour réordonner.", "Double-click to rename. Drag to reorder.");
            var body = Docked(frame.DockAt(Dock.Left), labels);
            body.Background = Brushes.Transparent;
            body.Cursor = Cursors.Hand;
            if (row.Private)
            {
                var secret = LayerLabel(L("MJ", "GM"), 10, "#F7C98A", true);
                secret.ToolTip = L("Secret MJ", "GM only");
                body.Children.Insert(1, secret.DockAt(Dock.Right));
            }
            tile.Child = Docked(eye.DockAt(Dock.Left), locked.DockAt(Dock.Right), body);
            body.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2)
                {
                    mouseStart = null;
                    e.Handled = true;
                    if (TryLayer(row, out var layer)) owner.RenameLayer(layer);
                }
                else
                {
                    mouseStart = e.GetPosition(this);
                    dragSource = row.Id;
                }
            };
            tile.DragOver += (_, e) =>
            {
                if (dragSource == Guid.Empty || mouseStart != null || owner.player) return;
                e.Handled = true;
                e.Effects = DragDropEffects.Move;
                ClearDrop();
                dropTarget = tile;
                savedBorder = tile.BorderBrush;
                bool above = e.GetPosition(tile).Y < tile.ActualHeight / 2;
                tile.BorderThickness = new Thickness(1, above ? 3 : 1, 1, above ? 1 : 3);
                tile.BorderBrush = Brush(Accent);
            };
            tile.DragLeave += (_, _) => ClearDrop();
            tile.Drop += (sender, e) =>
            {
                if (dragSource == Guid.Empty || mouseStart != null || owner.player) return;
                e.Handled = true;
                int from = owner.Map.Layers.FindIndex(l => l.Id == dragSource);
                if (!TryLayer(row, out _) || from < 0) return;
                bool above = e.GetPosition(tile).Y < tile.ActualHeight / 2;
                int to = row.Index + (above ? 1 : 0);
                if (to > from) to--;
                Safe(() => owner.ReorderLayer(from, to));
            };
            cell.Content = Box(tile, Bar, 1);
            cell.Tag = images[row.Id] = image;
            image.Source = row.Painted || row.Count != 0 ? owner.layerThumbs.GetValueOrDefault(row.Id)?.Image : null;
            owner.QueueLayerThumbnails();
        }

        bool TryLayer(LayerLine row, out Layer layer)
        {
            layer = null!;
            if (owner.player || owner.home || row.Index >= owner.Map.Layers.Count) return false;
            layer = owner.Map.Layers[row.Index];
            return layer.Id == row.Id;
        }

        void Toggle(LayerLine row, bool locked)
        {
            if (!TryLayer(row, out var layer)) return;
            owner.vm.Edit(() =>
            {
                if (locked) layer.Locked = !layer.Locked;
                else layer.Visible = !layer.Visible;
            });
        }

        void StartDrag(object sender, MouseEventArgs e)
        {
            if (mouseStart is not { } start || e.LeftButton != MouseButtonState.Pressed || owner.player) return;
            var now = e.GetPosition(this);
            if (Math.Abs(start.Y - now.Y) < SystemParameters.MinimumVerticalDragDistance &&
                Math.Abs(start.X - now.X) < SystemParameters.MinimumHorizontalDragDistance) return;
            mouseStart = null;
            try { DragDrop.DoDragDrop(this, new DataObject("ZHAtlas.Layer", dragSource.ToString("N")), DragDropEffects.Move); }
            finally { ClearDrop(); dragSource = Guid.Empty; }
        }

        void ClearDrop()
        {
            if (dropTarget == null) return;
            dropTarget.BorderThickness = new Thickness(1);
            dropTarget.BorderBrush = savedBorder;
            savedBorder = null;
            dropTarget = null;
        }

        static readonly DrawingBrush Checkers = CheckerPattern();
        static DrawingBrush CheckerPattern()
        {
            var tile = new DrawingGroup();
            using (var drawing = tile.Open())
            {
                drawing.DrawRectangle(Brush("#35343E"), null, new Rect(0, 0, 10, 10));
                drawing.DrawRectangle(Brush("#4D4B56"), null, new Rect(0, 0, 5, 5));
                drawing.DrawRectangle(Brush("#4D4B56"), null, new Rect(5, 5, 5, 5));
            }
            var pattern = new DrawingBrush(tile)
            {
                TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 10, 10)
            };
            pattern.Freeze();
            return pattern;
        }
    }
}
