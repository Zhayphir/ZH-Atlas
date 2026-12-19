using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using ZHAtlas.Core;
using ZHAtlas.Editor;

namespace ZHAtlas.Tests;

public class StampIndexTests(ITestOutputHelper report)
{
    static Item Stamp(float x, float y, float width) =>
        new() { Kind = Kind.Stamp, Points = [new(x, y)], Size = width };

    static bool Scan(List<Item> items, Pt p, float width, float spacing)
    {
        foreach (var item in items)
            if (item.Kind == Kind.Stamp && item.Points[0].Distance(p) < (width + item.Size) * .5f * spacing)
                return true;
        return false;
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(.05f)]
    [InlineData(.55f)]
    [InlineData(1f)]
    [InlineData(1.6f)]
    public void VariableSizesMatchLinearSearchThroughALiveBrushGesture(float spacing)
    {
        var random = new Random(324);
        var items = new List<Item>();
        for (int i = 0; i < 1300; i++)
        {
            var stamp = Stamp(random.Next(-400, 2400), random.Next(-400, 1600), .3f + random.NextSingle() * 85);
            items.Add(i % 8 == 0 ? stamp with { Kind = Kind.Text } : stamp);
        }
        items.Add(Stamp(-80_000, 70_000, 32768));
        var index = new StampIndex(items, spacing);
        for (int i = 0; i < 1750; i++)
        {
            var p = i % 47 == 0 ? new Pt(-71000, 73000) :
                new Pt(random.NextSingle() * 3500 - 500, random.NextSingle() * 2500 - 500);
            float width = i % 13 == 0 ? random.NextSingle() * 2500 : .2f + random.NextSingle() * 68;
            bool expected = Scan(items, p, width, spacing);
            Assert.Equal(expected, index.Overlaps(p, width));
            if (expected) continue;
            var next = Stamp(p.X, p.Y, width);
            items.Add(next);
            index.Add(next);
            Assert.Equal(spacing > 0, index.Overlaps(p, width));
        }
    }

    [Fact]
    public void HandlesExactTangencyAndNegativeCellBoundaries()
    {
        var index = new StampIndex([Stamp(-16, -32, 11), Stamp(8, -32, 50) with { Kind = Kind.Line }], 1);
        Assert.False(index.Overlaps(new(0, -32), 21));
        Assert.True(index.Overlaps(new(-.01f, -32), 21));
        Assert.False(index.Overlaps(new(-32, -32), 21));
        Assert.True(index.Overlaps(new(MathF.BitIncrement(-32), -32), 21));
        Assert.False(index.Overlaps(new(-32, -48), 21));
        index.Add(Stamp(0, -32, 4));
        Assert.True(index.Overlaps(new(0, -32), 21));
        Assert.False(index.Overlaps(new(99999, 0), 32768));
    }

    [Fact]
    public void SparseHundredThousandStampLayer()
    {
        var random = new Random(504);
        const float spacing = .55f;
        var items = new List<Item>(100000);
        for (int i = 0; i < 100000; i++)
            items.Add(Stamp(random.NextSingle() * 16384, random.NextSingle() * 16384,
                random.NextSingle() * 49 + 7));
        int count = Environment.GetEnvironmentVariable("ZH_RENDER_BENCH") == "1" ? 2048 : 64;
        var queries = new (Pt p, float width)[count];
        for (int i = 0; i < count; i++)
            queries[i] = (new(random.NextSingle() * 16384, random.NextSingle() * 16384), random.Next(5, 100));
        var hits = new bool[count];
        var reference = new bool[count];
        // Warm both paths before timing. The scan uses a direct loop, avoiding LINQ allocation.
        _ = new StampIndex(items.Take(500), spacing).Overlaps(queries[0].p, queries[0].width);
        _ = Scan(items, queries[0].p, queries[0].width, spacing);
        var start = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; i++) reference[i] = Scan(items, queries[i].p, queries[i].width, spacing);
        double scan = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        start = Stopwatch.GetTimestamp();
        var index = new StampIndex(items, spacing);
        double build = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        start = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; i++) hits[i] = index.Overlaps(queries[i].p, queries[i].width);
        double query = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Assert.Equal(reference, hits);
        Assert.Contains(true, hits);
        Assert.Contains(false, hits);
        report.WriteLine($"100000 stamps, {count} probes, {hits.Count(x => x)} hits. " +
            $"Scan {scan:F2} ms. Index build {build:F2} ms ({bytes / 1048576d:F2} MiB allocated), probes {query:F2} ms.");
    }
}
