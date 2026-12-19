using SkiaSharp;
namespace ZHAtlas.App;

sealed partial class Studio
{
    MapRenderer renderer = new();
    SKBitmap? staging;
    WriteableBitmap? surface;
    Task pump = Task.CompletedTask;
    bool stopping, fullCopy = true, movingMany;
    long requested, displayed = -1;
    bool traceFrames;
    double lastQueue, lastDraw, lastTransfer, lastReturn, lastCopy;
    Exception? renderError;
    bool FrameCurrent => requested == displayed && pump.IsCompleted && surface != null;

    // While a color is dragged, finish presenting each in-flight frame and sample
    // only the latest pending draft. Discarding every intermediate frame would
    // freeze the map until mouse-up on a slow machine.
    bool stylePending;
    void PreviewStyle()
    {
        if (appearance is not { Live: true } || home || player || stopping) return;
        if (pump.IsCompleted) Render();
        else
        {
            stylePending = true;
            DropDetail();
        }
    }

    void ClearFrame()
    {
        stylePending = false;
        requested++;
        ClearDetail();
        surface = null;
        mini.Source = picture.Source = null;
        fullCopy = true;
    }
    void Render()
    {
        stylePending = false;
        requested++;
        Position();
        if (pump.IsCompleted && !stopping) pump = PumpFrames();
    }
    async Task FrameReady()
    {
        while (!pump.IsCompleted) await pump;
        if (renderError != null) throw new InvalidOperationException("Viewport render failed", renderError);
        if (!home && !FrameCurrent) throw new InvalidOperationException("Stale viewport");
    }
    void StopRendering()
    {
        stopping = true;
        ClearDetail();
        if (pump.IsCompleted) ReleaseGraphics();
    }
    void ReleaseGraphics()
    {
        staging?.Dispose(); staging = null;
        renderer.Dispose();
    }

    // At most one worker owns Skia. Revision comparisons and all WPF writes run on the dispatcher.
    async Task PumpFrames()
    {
        try
        {
            while (!stopping && !home && (displayed != requested || pendingDetail != null || stylePending))
            {
                if (stylePending)
                {
                    stylePending = false;
                    requested++;
                    RequestDetail();
                }
                if (displayed == requested && pendingDetail is { } request)
                {
                    await PresentDetail(request);
                    continue;
                }
                long ticket = requested;
                bool timing = traceFrames;
                long beginCopy = timing ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                var snapshot = !player && appearance is { Live: true } edit ? edit.Draft.Snapshot() : Map.Copy();
                if (tonePreview is { } tone && snapshot.Layers[vm.Current].Id == tone.Id)
                    snapshot.Layers[vm.Current] = tone with { Items = snapshot.Layers[vm.Current].Items, Ground = snapshot.Layers[vm.Current].Ground };
                bool forPlayers = player;
                bool clearTiles = fullCopy || !settings.DetailedZoom;
                double scale = Math.Min(1, Math.Sqrt(5_000_000d / (snapshot.Width * snapshot.Height)));
                int w = Math.Max(1, (int)(snapshot.Width * scale)), h = Math.Max(1, (int)(snapshot.Height * scale));
                SKRectI region;
                try
                {
                    long queued = timing ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    long started = 0, finished = 0;
                    region = await Task.Run(() =>
                    {
                        if (timing) started = System.Diagnostics.Stopwatch.GetTimestamp();
                        if (clearTiles) renderer.ClearDetails();
                        if (staging == null || staging.Width != w || staging.Height != h)
                        {
                            staging?.Dispose();
                            staging = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
                        }
                        var dirty = renderer.DrawIncremental(staging, WorldAtlas.Project(snapshot, forPlayers), player: forPlayers);
                        if (timing) finished = System.Diagnostics.Stopwatch.GetTimestamp();
                        return dirty;
                    });
                    long resumed = timing ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    if (ticket != requested || home || stopping)
                    {
                        // The next delta is relative to a frame WPF never received.
                        fullCopy = true;
                        continue;
                    }
                    if (surface == null || surface.PixelWidth != w || surface.PixelHeight != h)
                    {
                        surface = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
                        fullCopy = true;
                    }
                    if (fullCopy) region = new SKRectI(0, 0, w, h);
                    if (region.Width > 0 && region.Height > 0)
                    {
                        var bitmap = staging!;
                        int offset = region.Top * bitmap.RowBytes + region.Left * 4;
                        surface.WritePixels(new Int32Rect(0, 0, region.Width, region.Height),
                            bitmap.GetPixels() + offset, bitmap.ByteCount - offset, bitmap.RowBytes, region.Left, region.Top);
                    }
                    mini.Source = picture.Source = surface;
                    if (timing)
                    {
                        static double Ms(long a, long b) => System.Diagnostics.Stopwatch.GetElapsedTime(a, b).TotalMilliseconds;
                        lastCopy = Ms(beginCopy, queued);
                        lastQueue = Ms(queued, started);
                        lastDraw = Ms(started, finished);
                        lastReturn = Ms(finished, resumed);
                        lastTransfer = Ms(resumed, System.Diagnostics.Stopwatch.GetTimestamp());
                    }
                    displayed = ticket;
                    fullCopy = false;
                    renderError = null;
                }
                catch (Exception e)
                {
                    ReleaseGraphics(); renderer = new();
                    fullCopy = true;
                    if (ticket != requested) continue;
                    ClearDetail();
                    renderError = e;
                    status.Text = L("Échec du rendu · ", "Rendering failed · ") + e.Message;
                    mini.Source = picture.Source = null;
                    break;
                }
            }
        }
        finally { if (stopping) ReleaseGraphics(); }
    }
}
