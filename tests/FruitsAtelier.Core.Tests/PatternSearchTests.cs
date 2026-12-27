using FruitsAtelier.Core;
using FruitsAtelier.Core.Patterns;

internal static class PatternSearchTests
{
    public static void Run()
    {
        var spacing = new PatternQuery { Mode = PatternSearchMode.Spacing, HardestFirst = false };
        var map = Map((1000, 100), (1125, 180), (1250, 90), (1376, 174), (2000, 50), (2100, 130));
        map.TimingPoints.AddRange([new() { TimeMs = 0, BeatLengthMs = 500 },
            new() { TimeMs = 900, BeatLengthMs = -50, Uninherited = false }, new() { TimeMs = 2000, BeatLengthMs = 400 }]);
        var index = Index(map);
        Check(index.Find(spacing).Select(m => m.StartMs).SequenceEqual([1000d, 1125, 1250, 2000]), "Snap, DPB and inclusive bounds");
        Check(index.Find(spacing with { IntervalMs = 125 }).Count == 2, "Exact milliseconds ignore snap rounding");
        Check(index.Find(spacing with { IntervalMs = 100, SnapDivisor = 8 }).Single().StartMs == 2000, "Milliseconds replace snap");
        Check(index.Find(spacing with { PixelsPerMs = true, Minimum = .64, Maximum = .64 }).Single().StartMs == 1000, "Absolute speed");
        Check(index.Find(spacing with { IntervalMs = 624, Minimum = 0, Maximum = 100 }).Count == 0, "MS search beat limit");
        var range = spacing with { IntervalRangeMs = (125, 126), SnapDivisor = 8 };
        Check(index.Find(range).Select(m => m.StartMs).SequenceEqual([1000d, 1125, 1250]),
            "Interval range includes both endpoints independently of beat snap");
        Check(index.Find(range with { IntervalRangeMs = (125.5, 126.5) }).Single().StartMs == 1250,
            "Fractional interval bounds use the actual gap");
        Check(index.Find(range with { IntervalRangeMs = (125, 125) }).SequenceEqual(index.Find(spacing with { IntervalMs = 125 })),
            "Equal interval bounds match exact timing");
        Check(index.Find(range with { PixelsPerMs = true, Minimum = .64, Maximum = .65 }).Single().StartMs == 1000,
            "Speed and time ranges both apply");
        Check(index.Find(range with { IntervalRangeMs = (126, 125) }).Count == 0, "Inverted time bounds reject all gaps");
        Check(index.Find(range with { IntervalRangeMs = (600, 640), Minimum = 0, Maximum = 100 }).Count == 0,
            "Interval ranges respect the one-beat limit");

        var uneven = Index(Map((1000, 0), (1625, 425), (1758, 335), (2000, 330), (2000, 350)));
        var any = spacing with { AnyInterval = true };
        Check(uneven.Find(any).Select(m => m.StartMs).SequenceEqual([1000d, 1625]),
            "Any timing matches DS across long and off-snap gaps");
        Check(uneven.Find(any with { PixelsPerMs = true, Minimum = .68, Maximum = .68 }).Single().EndMs == 1625,
            "Any timing still enforces speed bounds");
        Check(uneven.Find(any with { Minimum = 0, Maximum = 100 }).Count == 3, "Speed requires a positive interval");
        Check(uneven.Find(any with { Mode = PatternSearchMode.Difficulty }).All(m => m.EndMs - m.StartMs <= 500),
            "Unrestricted timing applies only to spacing");

        var timing = Map((1000, 0), (1250, 10), (1350, 400), (1351, 300));
        timing.TimingPoints.AddRange([new() { TimeMs = 0, BeatLengthMs = 500 }, new() { TimeMs = 1250, BeatLengthMs = 200 }]);
        var windows = Index(timing).Find(new() { HardestFirst = false });
        Check(windows.First().EndMs == 1350 && windows.Count == 3, "Beat limit across BPM changes");
        var chain = new PatternQuery { Mode = PatternSearchMode.Type, Type = PatternType.HyperChain, HardestFirst = false };
        var jumps = Map((1000, 0), (1125, 400), (1250, 0), (1375, 400), (1500, 0), (1625, 400),
            (3000, 0), (3062, 400), (3125, 0), (3187, 400), (4000, 0), (4125, 400), (4250, 0), (4312, 400));
        var chains = Index(jumps).Find(chain);
        Check(chains.Select(m => m.StartMs).SequenceEqual([1000d, 1125, 3000]) && chains.All(m => m.EndMs - m.StartMs <= 500),
            "Three or more consecutive equal-snap hyperdashes with a one-beat maximum");
        var edge = Index(Map((1000, 0), (1125, 160), (1250, 292), (1375, 10)));
        var type = chain with { Type = PatternType.EdgeDash };
        Check(edge.Find(type).Single().StartMs == 1125 && edge.Find(type with { EdgePixels = 1 }).Count == 0,
            "Edge Dash uses incoming movement excess");
        Check(edge.Find(type with { Type = PatternType.HyperDash }).Single().StartMs == 1250, "Hyperdash classification");
        Check(edge.Find(type with { Type = PatternType.Dash }).Count == 2, "Dash classification");

        var difficulty = Index(jumps).Find(new());
        Check(difficulty.SequenceEqual(difficulty.OrderByDescending(m => m.Strain).ThenBy(m => m.StartMs)), "Strain order");
        var curve = CatchDifficultyCalculator.CalculateWithCurve(CatchStreamConverter.Convert(jumps).Objects, jumps.CircleSize);
        foreach (var result in difficulty)
        {
            double sum = curve.Samples.Skip(result.First + 1).Take(result.Last - result.First).Sum(s => s.After - s.Before);
            Check(Math.Abs(result.Strain - sum) < 1e-10, "Use only contributions inside the window");
        }

        var longMap = Map((1000, 100), (1250, 200), (1750, 120), (3000, 300), (3251, 199), (3750, 280),
            (5000, 120), (5250, 220), (5750, 140));
        var patterns = Index(longMap);
        var reference = patterns.Capture(longMap.Fruits.Take(3).Select(f => f.Id).ToHashSet());
        Check(reference is { StartMs: 1000, EndMs: 1750 } && patterns.Capture(longMap.Fruits.Where((_, i) => i is 0 or 2)
            .Select(f => f.Id).ToHashSet()) is null, "Copy a continuous selection");
        var similar = new PatternQuery { Mode = PatternSearchMode.Similar, Reference = reference, HardestFirst = false };
        var results = patterns.Find(similar);
        Check(results.Count == 2 && results[0].StartMs == 3000 && results[1].StartMs == 5000
            && results.All(r => r.EndMs - r.StartMs == 750), "Translated and mirrored long windows exclude the source");
        Check(patterns.Find(similar with { ToleranceX = 0 }).Single().StartMs == 5000
            && patterns.Find(similar with { ToleranceMs = 0 }).Count == 1, "Independent tolerances");
        var shortMap = Map((1000, 80), (1500, 100), (2000, 100), (2501, 120));
        var shortIndex = Index(shortMap);
        Check(shortIndex.Find(similar with { Reference = shortIndex.Capture(shortMap.Fruits.Take(2).Select(f => f.Id).ToHashSet()) })
            .All(m => m.EndMs - m.StartMs <= 500), "Tolerance cannot extend short references beyond one beat");
        TestCurves();
    }

    private static void TestCurves()
    {
        var map = Map();
        foreach (var (time, x, bend) in new[] { (1000, 120, 40), (2000, 320, -40), (3000, 120, 0) })
        {
            var track = new CurveTrack { Kind = CurveKind.Bezier };
            track.Nodes.AddRange([new() { TimeMs = time, X = x, HandleOut = new(80, bend) },
                new() { TimeMs = time + 250, X = x, HandleIn = new(-80, bend) }]);
            map.Tracks.Add(track);
        }
        var index = Index(map);
        var query = new PatternQuery { Mode = PatternSearchMode.Similar, Reference = index.Capture(new HashSet<Guid> { map.Tracks[0].Id }) };
        var match = index.Find(query).Single();
        Check(match.StartMs == 2000 && index.Preview(match, out _).Paths.Single().Min(p => p.X) < 300,
            "Curved slider body distinguishes equal endpoints");
        map.Tracks.Clear();
        foreach (var (time, x, direction) in new[] { (1000, 100, 1), (2000, 300, -1) })
        {
            var slider = new ImportedSlider { TimeMs = time, X = x, Y = 192, PathType = 'B', PixelLength = 80, SpanCount = 2 };
            slider.ControlPoints.AddRange([new(x, 192), new(x + 40 * direction, 130), new(x + 60 * direction, 192)]);
            map.ImportedSliders.Add(slider);
        }
        index = Index(map);
        match = index.Find(query with { Reference = index.Capture(new HashSet<Guid> { map.ImportedSliders[0].Id }) }).Single();
        var paths = index.Preview(match, out _).Paths;
        Check(match.StartMs == 2000 && paths.Count == 2 && Math.Abs(paths[0][0].X - paths[1][^1].X) < .001, "Repeated Legacy body reversal");
    }

    private static MapDocument Map(params (int Time, int X)[] notes)
    {
        var map = new MapDocument { DurationMs = 10000, BeatLengthMs = 500, SliderMultiplier = 2, SliderTickRate = 1 };
        foreach (var (time, x) in notes) map.Fruits.Add(new() { TimeMs = time, X = x });
        return map;
    }

    private static PatternSearch Index(MapDocument map)
    {
        var source = CatchStreamConverter.Convert(map);
        Check(source.Success, string.Join(", ", source.Diagnostics));
        return new(map, source, source.Objects, new(map));
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }
}
