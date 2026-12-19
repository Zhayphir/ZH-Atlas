using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Threading;
using SkiaSharp;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // Run in a fresh validation process. Measure both scenes before allocating WPF
    // capture surfaces or an independent reference renderer.
    async Task ValidateZoom(string folder)
    {
        const int repetitions = 8;
        var scenes = new[] { ("Descordia", "AURÉLIE"), ("Auriane", "VAÉVEIL") };
        using var process = Process.GetCurrentProcess();
        long PeakMiB()
        {
            process.Refresh();
            return process.PeakWorkingSet64 / 1048576;
        }
        static double Since(long start) => Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        static object Summary(IEnumerable<double> timings)
        {
            var sorted = timings.Order().ToArray();
            int n = sorted.Length;
            return new
            {
                n,
                median = .5 * (sorted[(n - 1) / 2] + sorted[n / 2]),
                p95 = sorted[(int)Math.Ceiling(n * .95) - 1],
                max = sorted[^1]
            };
        }
        async Task Ready()
        {
            await FrameReady();
            await DetailReady().WaitAsync(TimeSpan.FromSeconds(30));
            await NextFrame();
            if (!FrameCurrent || player || overlay.Children.Count != 0)
                throw new InvalidOperationException("Unexpected state during zoom validation.");
        }
        async Task<(Pt Label, Pt Edge)> OpenSample(string name, string title)
        {
            Start(AtlasFile.Load(Path.Combine(Root, "samples", name + ".zhatlas"), Library));
            vm.Dirty = false;
            SetTool(Tool.Hand);
            await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
            Fit();
            await Ready();
            var items = Map.Layers.SelectMany(l => l.Items).ToArray();
            var label = items.Single(i => i.Kind == Kind.Text && i.Text == title);
            var river = items.Where(i => i.Kind == Kind.River).MaxBy(i => i.Points.Length)!;
            return (label.Points[0], river.Points[river.Points.Length / 2]);
        }
        var timings = new List<object>();
        var images = new List<object>();
        foreach (var (name, title) in scenes)
        {
            var targets = await OpenSample(name, title);
            var steps = new (string Key, Action Navigate, double Expected)[]
            {
                ("fit", Fit, fit),
                ("100", () => ZoomAt(1 / zoom), 1),
                ("200", () => ZoomAt(2), 2),
                ("400", () => ZoomAt(2), 4),
                ("label400", () => CenterOn(targets.Label), 4),
                ("river400", () => CenterOn(targets.Edge), 4)
            };
            var samples = new List<(string Key, double Ui, double Ready, double Composition)>();
            var cold = new List<object>();
            for (int pass = -1; pass < repetitions; pass++)
                foreach (var step in steps)
                {
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input);
                    long start = Stopwatch.GetTimestamp();
                    step.Navigate();
                    double ui = Since(start);
                    await FrameReady();
                    await DetailReady().WaitAsync(TimeSpan.FromSeconds(30));
                    double ready = Since(start);
                    await NextFrame();
                    double composed = Since(start);
                    if (!FrameCurrent || Math.Abs(zoom - step.Expected) > 1e-6)
                        throw new InvalidDataException($"Zoom did not settle at {step.Key}.");
                    if (pass < 0) cold.Add(new { key = step.Key, uiMs = ui, readyMs = ready, compositionMs = composed });
                    if (pass >= 0) samples.Add((step.Key, ui, ready, composed));
                }
            timings.Add(new
            {
                name,
                title,
                targets.Label,
                targets.Edge,
                width = Map.Width,
                height = Map.Height,
                sampleSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Root, "samples", name + ".zhatlas")))),
                fit,
                cold,
                processPeakMiB = PeakMiB(),
                steps = samples.GroupBy(s => s.Key).Select(g => new
                {
                    key = g.Key,
                    uiMs = Summary(g.Select(s => s.Ui)),
                    readyMs = Summary(g.Select(s => s.Ready)),
                    compositionMs = Summary(g.Select(s => s.Composition))
                }).ToArray()
            });
        }
        long navigationPeakMiB = PeakMiB();
        foreach (var (name, title) in scenes)
        {
            var targets = await OpenSample(name, title);
            using var reference = new MapRenderer();
            async Task Compare(string step)
            {
                await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
                await Ready();
                images.Add(CaptureZoom(folder, name + "-" + step, reference));
            }
            await Compare("fit");
            ZoomAt(1 / zoom); await Compare("100");
            ZoomAt(2); await Compare("200");
            ZoomAt(2); await Compare("400");
            CenterOn(targets.Label); await Compare("label400");
            CenterOn(targets.Edge); await Compare("river400");
        }
        var dpi = VisualTreeHelper.GetDpi(viewport);
        var report = new
        {
            runtime = Environment.Version.ToString(),
            tier = RenderCapability.Tier >> 16,
            widthDip = viewport.ActualWidth,
            heightDip = viewport.ActualHeight,
            dpiX = dpi.PixelsPerInchX,
            dpiY = dpi.PixelsPerInchY,
            repetitions,
            warmups = 1,
            navigationPeakMiB,
            includingCapturesPeakMiB = PeakMiB(),
            note = "Times start at handler entry and end at handler return, detail ready or next WPF composition. No physical display timing.",
            timings,
            images
        };
        File.WriteAllText(Path.Combine(folder, "zoom.json"), JsonSerializer.Serialize(report,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    object CaptureZoom(string folder, string stem, MapRenderer reference)
    {
        var dpi = VisualTreeHelper.GetDpi(viewport);
        // Rendering a nested Grid in isolation retains its offset inside the parent.
        // Crop a capture of the actual window so no inspector margin enters the sample.
        var root = (FrameworkElement)Content;
        var origin = viewport.TranslatePoint(new Point(), root);
        int left = (int)Math.Ceiling(origin.X * dpi.DpiScaleX);
        int top = (int)Math.Ceiling(origin.Y * dpi.DpiScaleY);
        int w = (int)Math.Floor((origin.X + viewport.ActualWidth) * dpi.DpiScaleX) - left;
        int h = (int)Math.Floor((origin.Y + viewport.ActualHeight) * dpi.DpiScaleY) - top;
        var capture = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        capture.Render(root);
        using var actual = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        capture.CopyPixels(new Int32Rect(left, top, w, h), actual.GetPixels(), actual.ByteCount, actual.RowBytes);
        using var expected = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(expected))
        {
            canvas.Clear(SKColor.Parse(Base));
            canvas.Translate((float)(origin.X * dpi.DpiScaleX - left), (float)(origin.Y * dpi.DpiScaleY - top));
            canvas.Scale((float)dpi.DpiScaleX, (float)dpi.DpiScaleY);
            canvas.Translate((float)offsetX, (float)offsetY);
            canvas.Scale((float)zoom);
            reference.Draw(canvas, WorldAtlas.Project(Map, player), player: player);
            canvas.Flush();
        }
        void Save(SKBitmap image, string suffix)
        {
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            using var stream = File.Create(Path.Combine(folder, stem + suffix + ".png"));
            data.SaveTo(stream);
        }
        Save(actual, "-wpf");
        Save(expected, "-reference");
        var a = actual.GetPixelSpan();
        var b = expected.GetPixelSpan();
        long sum = 0, edgeSum = 0;
        int max = 0, edges = 0, above8 = 0;
        // High-contrast edges are determined from the full-resolution reference alone.
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = y * expected.RowBytes + x * 4;
                int error = 0, gradient = 0;
                for (int channel = p; channel < p + 3; channel++)
                {
                    int diff = Math.Abs(a[channel] - b[channel]);
                    error += diff;
                    max = Math.Max(max, diff);
                    if (x > 0) gradient = Math.Max(gradient, Math.Abs(b[channel] - b[channel - 4]));
                    if (y > 0) gradient = Math.Max(gradient, Math.Abs(b[channel] - b[channel - expected.RowBytes]));
                }
                sum += error;
                if (error > 24) above8++;
                if (gradient >= 24) { edges++; edgeSum += error; }
            }
        if (actual.GetPixel(0, 0).Alpha != 255 || actual.GetPixel(w - 1, h - 1).Alpha != 255)
            throw new InvalidDataException("The WPF capture did not cover the viewport.");
        return new
        {
            stem,
            w,
            h,
            zoom,
            offsetX,
            offsetY,
            meanAbsoluteRgb = sum / (3d * w * h),
            maxChannel = max,
            above8,
            edges,
            edgeMeanAbsoluteRgb = edges == 0 ? (double?)null : edgeSum / (3d * edges)
        };
    }
}
