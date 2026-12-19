using System.Diagnostics;
using System.Globalization;
using SkiaSharp;
using ZHAtlas.Core;
using ZHAtlas.Editor;
using ZHAtlas.Rendering;
using ZHAtlas.Storage;

// dotnet run --project scripts/GroundBench -c Release -- 10000 2
// Measure one process per workload. Only generated data is read or written.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int count = args.Length > 0 ? int.Parse(args[0]) : 1000;
float? edge = args.Length > 2 ? float.Parse(args[2]) : null;
if (edge.HasValue && edge is not (>= 0 and <= 1)) throw new ArgumentException("Edge intensity must be in [0,1].");
int layers = args.Length > 1 ? int.Parse(args[1]) : 2;
if (count is < 1 or > 100000 || layers is < 1 or > 16)
    throw new ArgumentException("Expected 1-100000 edits and 1-16 layers.");
string work = Path.Combine("artifacts", $"ground-{Guid.NewGuid():N}");
Directory.CreateDirectory(work);
string file = Path.Combine(work, "workload.zhatlas");
var random = new Random(42);
Item Mark(bool erase)
{
    int x = random.Next(90, 1100), y = random.Next(90, 640);
    return new Item
    {
        NaturalEdge = edge, Kind = erase ? Kind.Erase : Kind.Paint, Asset = erase ? "" : "forest",
        Points = [new(x, y), new(x + 13, y + 7), new(x + 21, y)],
        Pressure = [.45f, 1f, .72f], Clip = Clip.Land, Size = 28, Softness = .23f, Opacity = .82f
    };
}

var map = new Map { Width = 1200, Height = 750 };
map.Layers[0].Items.Add(new() { Kind = Kind.Land, Size = 0, Roughness = 0,
    Points = [new(36, 35), new(1164, 35), new(1164, 715), new(36, 715)] });
for (int i = 1; i < layers; ++i) map.Layers.Add(new() { Name = $"Sol {i}" });
for (int i = 0; i < count; ++i) map.Layers[i % layers].Ground.Add(Mark(i % 7 == 6));
using var placeholder = new SKBitmap(32, 32);
placeholder.Erase(SKColors.Transparent);
using var thumb = placeholder.Encode(SKEncodedImageFormat.Png, 90);
AtlasFile.Save(file, map, thumb.ToArray());
var session = new Session();
var timer = Stopwatch.StartNew();
session.Open(AtlasFile.Load(file), file);
double loadMs = timer.Elapsed.TotalMilliseconds;
using var renderer = new MapRenderer();
using var frame = new SKBitmap(map.Width, map.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
timer.Restart();
renderer.DrawIncremental(frame, session.Document);
double drawMs = timer.Elapsed.TotalMilliseconds;
var paint = new List<double>();
var erase = new List<double>();
for (int i = 0; i < 26; i++)
{
    bool remove = i % 2 == 1;
    var stroke = Mark(remove);
    timer.Restart();
    if (!session.PaintGround(stroke)) throw new InvalidOperationException("Stroke lost");
    renderer.DrawIncremental(frame, session.Document);
    timer.Stop();
    if (i >= 2) (remove ? erase : paint).Add(timer.Elapsed.TotalMilliseconds);
}
using var process = Process.GetCurrentProcess();
long peak = process.PeakWorkingSet64;
using var fresh = new MapRenderer();
using var check = new SKBitmap(frame.Info);
fresh.DrawIncremental(check, session.Document);
if (!check.GetPixelSpan().SequenceEqual(frame.GetPixelSpan()))
    throw new InvalidOperationException("Incremental paint differs from a full redraw");
static double Median(List<double> values)
{
    values.Sort();
    return (values[5] + values[6]) / 2;
}
string report = $"strokes={count} layers={layers} blend={edge.GetValueOrDefault():F2} loadMs={loadMs:F2} firstDrawMs={drawMs:F2} " +
    $"paintMedianMs={Median(paint):F2} eraseMedianMs={Median(erase):F2} peakMiB={peak / 1048576.0:F1} pixels=equal";
File.WriteAllText(Path.Combine(work, "result.txt"), report);
Console.WriteLine($"{work} {report}");
