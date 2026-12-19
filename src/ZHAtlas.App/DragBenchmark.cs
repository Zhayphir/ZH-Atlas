using System.Diagnostics;
using System.Windows.Threading;

namespace ZHAtlas.App;

sealed partial class Studio
{
    // The WPF composition callback is a software fence, not a measure of monitor scan-out.
    static async Task NextFrame()
    {
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Rendered(object? s, EventArgs e) => source.TrySetResult();
        CompositionTarget.Rendering += Rendered;
        try { await source.Task.WaitAsync(TimeSpan.FromSeconds(4)); }
        finally { CompositionTarget.Rendering -= Rendered; }
    }


    async Task ProfileDrag(string folder)
    {
        var map = new Map { Name = "Atlas 10k" };
        var layer = map.Layers[0];
        var selected = new List<Item>();
        bool stress = args.Contains("--stress");
        int nx = stress ? 400 : 100, ny = stress ? 250 : 100;
        for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                Pt p = new((x + .5f) * map.Width / nx, (y + .5f) * map.Height / ny);
                var obj = ((x + 3 * y) % 10) switch
                {
                    0 => new Item { Kind = Kind.Text, Size = 9, Points = [p], Text = "Iris" },
                    1 => new Item { Kind = Kind.River, Size = 2, Points = [p, p + new Pt(11, 5)], Color = "#326C87" },
                    _ => new Item { Kind = Kind.Stamp, Size = 17, Points = [p], Asset = (x + y) % 2 == 0 ? "zh-fir" : "zh-village" }
                };
                layer.Items.Add(obj);
                if (x >= nx / 2 - 12 && x < nx / 2 + 13 && y >= ny / 2 - 10 && y < ny / 2 + 10) selected.Add(obj);
            }
        Start(map); SetTool(Tool.Select); vm.Select(selected); ToolPanel(); Overlay();
        await FrameReady();
        await Dispatcher.InvokeAsync(UpdateLayout, DispatcherPriority.ApplicationIdle);
        await NextFrame();
        var moves = new List<double>(); var ticks = new List<double>(); var commits = new List<double>();
        var present = new List<double>(); var allocations = new List<double>();
        List<double> copies = [], delays = [], draws = [], responses = [], transfers = [], fences = [];
        traceFrames = true;
        for (int rep = -3; rep < 24; rep++)
        {
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input);
            start = pointer = new Pt(1200, 800); BeginDrag();
            double sign = (rep & 1) == 0 ? 1 : -1;
            Point pos = default;
            for (int k = 1; k <= 4; k++)
            {
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input);
                pos = Screen(start + new Pt((float)(sign * k * 4), (float)(sign * k * 2)));
                long before = GC.GetAllocatedBytesForCurrentThread();
                var t = Stopwatch.GetTimestamp(); MoveAt(pos); var elapsed = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                var alloc = GC.GetAllocatedBytesForCurrentThread() - before;
                await NextFrame();
                if (rep >= 0) { moves.Add(elapsed); ticks.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); allocations.Add(alloc); }
            }
            var down = Stopwatch.GetTimestamp(); ReleaseAt(pos);
            var ui = Stopwatch.GetElapsedTime(down).TotalMilliseconds;
            await FrameReady();
            long fence = Stopwatch.GetTimestamp();
            await NextFrame();
            if (rep >= 0)
            {
                commits.Add(ui); present.Add(Stopwatch.GetElapsedTime(down).TotalMilliseconds);
                copies.Add(lastCopy); delays.Add(lastQueue); draws.Add(lastDraw);
                responses.Add(lastReturn); transfers.Add(lastTransfer);
                fences.Add(Stopwatch.GetElapsedTime(fence).TotalMilliseconds);
            }
        }
        if (vm.Selected.Count != 500 || vm.UndoCount < 1 || !stress && vm.UndoCount != 27 || vm.Selection.First().Points[0] != selected[0].Points[0] - new Pt(16, 8)) throw new InvalidDataException("Drag benchmark failed");
        traceFrames = false;
        VerifyFrame();
        static object Stats(List<double> list)
        {
            list.Sort();
            return new { n = list.Count, median = list[list.Count / 2], p95 = list[(int)Math.Ceiling(list.Count * .95) - 1], max = list[^1] };
        }
        var report = new
        {
            Runtime = Environment.Version.ToString(),
            Tier = RenderCapability.Tier >> 16,
            Width = viewport.ActualWidth,
            Height = viewport.ActualHeight,
            items = layer.Items.Count,
            selection = vm.Selected.Count,
            moveUiMs = Stats(moves),
            moveBytes = Stats(allocations),
            moveToCompositionMs = Stats(ticks),
            releaseUiMs = Stats(commits),
            releaseToCompositionMs = Stats(present),
            snapshotMs = Stats(copies),
            queueMs = Stats(delays),
            renderMs = Stats(draws),
            dispatchMs = Stats(responses),
            transferMs = Stats(transfers),
            nextCompositionMs = Stats(fences),
            peakMiB = Process.GetCurrentProcess().PeakWorkingSet64 / 1048576
        };
        File.WriteAllText(Path.Combine(folder, "profile.txt"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }
}
