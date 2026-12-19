using SkiaSharp;
using System.Runtime.InteropServices;

namespace ZHAtlas.App;

sealed partial class Studio
{
    readonly Image detailImage = new() { Stretch = Stretch.Fill, IsHitTestVisible = false };
    readonly record struct DetailRequest(long Ticket, DetailGrid Grid, SKRectI View, CancellationToken Token);
    DetailRequest? pendingDetail;
    Task settle = Task.CompletedTask;
    CancellationTokenSource? motion;
    Exception? detailError;
    SKRectI detailBounds;
    DetailGrid detailGrid;
    long detailTicket = -1;
    bool detailNeeded;
    WriteableBitmap? detailSurface;

    void DropDetail()
    {
        motion?.Cancel();
        motion?.Dispose();
        motion = null;
        pendingDetail = null;
        detailError = null;
        detailNeeded = false;
    }

    void ClearDetail()
    {
        DropDetail();
        detailTicket = -1;
        detailImage.Source = detailSurface = null;
    }

    void PositionDetail()
    {
        double factor = zoom / detailGrid.Scale;
        detailImage.Width = detailBounds.Width * factor;
        detailImage.Height = detailBounds.Height * factor;
        detailImage.RenderTransform = new TranslateTransform(offsetX + (detailBounds.Left - detailGrid.PhaseX) * factor,
            offsetY + (detailBounds.Top - detailGrid.PhaseY) * factor);
    }

    string ColorAt(Pt point)
    {
        if (!FrameCurrent || surface == null) throw new InvalidOperationException("Frame not ready");
        var bitmap = surface;
        int x = (int)(point.X * bitmap.PixelWidth / Map.Width);
        int y = (int)(point.Y * bitmap.PixelHeight / Map.Height);
        if (detailImage.Source != null && detailSurface != null && detailTicket == displayed)
        {
            int dx = (int)(point.X * detailGrid.Scale + detailGrid.PhaseX) - detailBounds.Left;
            int dy = (int)(point.Y * detailGrid.Scale + detailGrid.PhaseY) - detailBounds.Top;
            if (dx >= 0 && dy >= 0 && dx < detailSurface.PixelWidth && dy < detailSurface.PixelHeight)
            {
                bitmap = detailSurface; x = dx; y = dy;
            }
        }
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect(Math.Clamp(x, 0, bitmap.PixelWidth - 1),
            Math.Clamp(y, 0, bitmap.PixelHeight - 1), 1, 1), pixel, 4, 0);
        return $"#{pixel[2]:X2}{pixel[1]:X2}{pixel[0]:X2}";
    }

    void RequestDetail()
    {
        if (!settings.DetailedZoom) { ClearDetail(); return; }
        DropDetail();
        if (home || stopping || viewport.ActualWidth <= 0 || viewport.ActualHeight <= 0 || validation && args.Contains("--overview-only"))
        {
            detailImage.Source = null;
            return;
        }

        // Work in device pixels. Limit detail resolution on very large or unusually wide
        // monitors so even a partially aligned view fits within the tile cache.
        double dpi = VisualTreeHelper.GetDpi(viewport).DpiScaleX;
        double density = Math.Min(dpi, Math.Min(8.85 * MapRenderer.DetailEdge / viewport.ActualWidth,
            4.85 * MapRenderer.DetailEdge / viewport.ActualHeight));
        float scale = (float)Math.Min(256, zoom * density);
        double overviewScale = Math.Min(1, Math.Sqrt(5_000_000d / ((double)Map.Width * Map.Height)));
        if (scale < overviewScale * .995)
        {
            detailImage.Source = null;
            return;
        }

        double units = scale / zoom;
        // Rasterize at the device pixel phase rather than resampling the sharp layer twice.
        // Quantize to 1/64th of a device pixel so tiny rounding noise does not defeat cache hits.
        static float Phase(double v) => (float)(Math.Min(63, Math.Round((v - Math.Floor(v)) * 64)) / 64);
        Point origin = viewport.TranslatePoint(default, (FrameworkElement)Content);
        var grid = new DetailGrid(scale, Phase((origin.X + offsetX) * units), Phase((origin.Y + offsetY) * units));
        int left = (int)Math.Floor(Math.Clamp(-offsetX, 0, Map.Width * zoom) * units + grid.PhaseX);
        int top = (int)Math.Floor(Math.Clamp(-offsetY, 0, Map.Height * zoom) * units + grid.PhaseY);
        int right = (int)Math.Ceiling(Math.Clamp(viewport.ActualWidth - offsetX, 0, Map.Width * zoom) * units + grid.PhaseX);
        int bottom = (int)Math.Ceiling(Math.Clamp(viewport.ActualHeight - offsetY, 0, Map.Height * zoom) * units + grid.PhaseY);
        if (left >= right || top >= bottom)
        {
            detailImage.Source = null;
            return;
        }
        detailNeeded = true;
        if (detailTicket == requested && detailGrid == grid && detailSurface != null)
        {
            PositionDetail();
            detailImage.Source = detailSurface;
            if (detailBounds.Left <= left && detailBounds.Top <= top &&
                detailBounds.Right >= right && detailBounds.Bottom >= bottom) return;
        }
        else detailImage.Source = null;
        motion = new CancellationTokenSource();
        var view = new SKRectI(left, top, right, bottom);
        var request = new DetailRequest(requested, grid, view, motion.Token);
        if (FrameCurrent && renderer.DetailsCached(grid, view))
        {
            pendingDetail = request;
            pump = PumpFrames();
        }
        else settle = SettleMotion(request);
    }

    async Task SettleMotion(DetailRequest request)
    {
        // A wheel burst or a drag presents the existing bitmaps immediately. Only its last
        // stable position starts a detail replay. Never start a second concurrent Skia worker.
        try { await Task.Delay(24, request.Token); }
        catch (OperationCanceledException) { return; }
        if (request.Token.IsCancellationRequested || request.Ticket != requested || stopping || home || renderError != null) return;
        pendingDetail = request;
        if (pump.IsCompleted) pump = PumpFrames();
    }

    async Task PresentDetail(DetailRequest request)
    {
        pendingDetail = null;
        if (request.Ticket != displayed || request.Token.IsCancellationRequested) return;
        try
        {
            var frame = await Task.Run(() => renderer.DrawDetails(request.Grid, request.View, request.Token), request.Token);
            if (home || stopping || request.Token.IsCancellationRequested || request.Ticket != requested || frame.Bounds.IsEmpty) return;
            var bounds = frame.Bounds;
            if (detailSurface == null || detailSurface.PixelWidth != bounds.Width || detailSurface.PixelHeight != bounds.Height)
                detailSurface = new WriteableBitmap(bounds.Width, bounds.Height, 96, 96, PixelFormats.Pbgra32, null);
            foreach (var tile in frame.Tiles)
            {
                var rect = tile.Bounds;
                if (!MemoryMarshal.TryGetArray(tile.Pixels, out var data)) throw new InvalidDataException("Invalid tile");
                detailSurface.WritePixels(new Int32Rect(0, 0, rect.Width, rect.Height), data.Array!,
                    rect.Width * 4, rect.Left - bounds.Left, rect.Top - bounds.Top);
            }
            detailTicket = request.Ticket;
            detailBounds = bounds;
            detailGrid = request.Grid;
            PositionDetail();
            detailImage.Source = detailSurface;
        }
        catch (OperationCanceledException) when (request.Token.IsCancellationRequested) { }
        catch (Exception e)
        {
            if (request.Token.IsCancellationRequested) return;
            detailImage.Source = null;
            detailTicket = -1;
            detailError = e;
            status.Text = L("Aperçu détaillé indisponible · ", "Detail preview unavailable · ") + e.Message;
        }
    }

    async Task DetailReady()
    {
        do
        {
            await settle;
            await FrameReady();
        } while (!settle.IsCompleted || pendingDetail != null);
        if (detailError != null) throw new InvalidOperationException("Detail render failed", detailError);
        if (detailNeeded && (detailTicket != displayed || detailImage.Source == null))
            throw new InvalidOperationException("Stale or missing details");
    }
}
