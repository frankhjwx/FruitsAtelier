namespace FruitsAtelier.Core.Patterns;

public enum PatternSearchMode { Difficulty, Spacing, Type, Similar }
public enum PatternType { EdgeDash, HyperChain, Dash, HyperDash }

public sealed record PatternQuery
{
    public PatternSearchMode Mode { get; init; }
    public PatternType Type { get; init; }
    public bool HardestFirst { get; init; } = true;
    public bool PixelsPerMs { get; init; }
    public double Minimum { get; init; } = 1.6;
    public double Maximum { get; init; } = 1.8;
    public bool AnyInterval { get; init; }
    public int SnapDivisor { get; init; } = 4;
    public double? IntervalMs { get; init; }
    public (double Minimum, double Maximum)? IntervalRangeMs { get; init; }
    public bool HasInvalidRange => Mode == PatternSearchMode.Spacing
        && (Minimum > Maximum || !AnyInterval && IntervalRangeMs is { } range && range.Minimum > range.Maximum);
    public double EdgePixels { get; init; } = 5;
    public PatternReference? Reference { get; init; }
    public double ToleranceX { get; init; } = 5;
    public double ToleranceMs { get; init; } = 2;
}

public readonly record struct PatternMatch(int First, int Last, double StartMs, double EndMs, double Strain, double Spacing);

internal readonly record struct PatternPoint(ConvertedCatchObject Note, MapPoint[]? Path);

public sealed class PatternReference
{
    internal PatternReference(PatternPoint[] points, double beats) => (Points, Beats) = (points, beats);
    internal PatternPoint[] Points { get; }
    internal double Beats { get; }
    public double StartMs => Points[0].Note.TimeMs;
    public double EndMs => Points[^1].Note.TimeMs;
}

/// <summary>One committed difficulty. Windows share movement context, timing and sampled slider bodies.</summary>
public sealed class PatternSearch
{
    private readonly PatternPoint[] points;
    private readonly HyperDashState[] moves;
    private readonly double[] beats, strain, beatLengths;
    private readonly double dpb, cs, ar;
    private readonly Dictionary<Guid, (int First, int Last)> parents = [];

    public PatternSearch(MapDocument snapshot, CatchConversionResult conversion, IReadOnlyList<ConvertedCatchObject> playable,
        TimingMap.Lookup timing, CancellationToken cancellation = default)
    {
        cs = snapshot.CircleSize;
        ar = snapshot.ApproachRate;
        dpb = snapshot.DistancePerBeat;
        var notes = playable.Where(o => o.Kind is CatchObjectKind.Fruit or CatchObjectKind.Droplet)
            .OrderBy(o => o.TimeMs).ToArray();
        cancellation.ThrowIfCancellationRequested();
        var samples = CatchDifficultyCalculator.CalculateWithCurve(notes, cs, out moves).Samples;
        points = new PatternPoint[notes.Length];
        beats = new double[notes.Length];
        strain = new double[notes.Length];
        beatLengths = new double[notes.Length];
        var sliders = conversion.Sliders.ToDictionary(s => s.SourceId);
        var curves = snapshot.Tracks.Where(t => t.StreamSnapDivisor is null).ToDictionary(t => t.Id);
        int red = 0;
        for (int i = 0; i < notes.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            var note = notes[i];
            parents[note.SourceId] = (parents.TryGetValue(note.SourceId, out var range) ? range.First : i, i);
            beatLengths[i] = timing.At(note.TimeMs).BeatLengthMs;
            MapPoint[]? path = null;
            if (i + 1 < notes.Length && note.SourceId == notes[i + 1].SourceId
                && sliders.TryGetValue(note.SourceId, out var slider))
                path = SampleBody(slider, curves.GetValueOrDefault(note.SourceId), note, notes[i + 1]);
            points[i] = new(note, path);
            if (i == 0) continue;

            // Count elapsed beats across red lines, including tempo changes within a single gap.
            double previous = notes[i - 1].TimeMs;
            beats[i] = beats[i - 1];
            while (red < timing.RedTimes.Length && timing.RedTimes[red] <= note.TimeMs)
            {
                double boundary = timing.RedTimes[red++];
                if (boundary <= previous) continue;
                beats[i] += (boundary - previous) / timing.At(previous).BeatLengthMs;
                previous = boundary;
            }
            beats[i] += (note.TimeMs - previous) / beatLengths[i];
            // Remove decayed strain carried into each step while keeping its full-map movement context.
            strain[i] = strain[i - 1] + (samples[i].After - samples[i].Before);
        }
    }

    private static MapPoint[] SampleBody(GeneratedSlider slider, CurveTrack? curve, ConvertedCatchObject from, ConvertedCatchObject to)
    {
        var path = new MapPoint[17];
        for (int j = 0; j < path.Length; j++)
        {
            double time = from.TimeMs + (to.TimeMs - from.TimeMs) * j / (path.Length - 1);
            double x = from.X;
            if (curve is not null) x = CurveMath.PositionAtTime(curve, time);
            else if (slider.ImportedGeometry is { } geometry && slider.DurationMs > 0)
            {
                double spans = Math.Clamp((time - slider.StartTimeMs) * slider.SpanCount / slider.DurationMs, 0, slider.SpanCount);
                int span = Math.Min(slider.SpanCount - 1, (int)spans);
                double progress = spans - span;
                x = Math.Clamp(slider.Path[0].X, 0, 512) + geometry.PositionAt(span % 2 == 0 ? progress : 1 - progress).X;
            }
            path[j] = new(time, Math.Clamp(x, 0, 512));
        }
        return path;
    }

    public PatternReference? Capture(IReadOnlySet<Guid> selection)
    {
        int first = points.Length, last = -1;
        foreach (var id in selection)
        {
            if (!parents.TryGetValue(id, out var range)) return null;
            first = Math.Min(first, range.First);
            last = Math.Max(last, range.Last);
        }
        if (last <= first) return null;
        for (int i = first; i <= last; i++)
            if (!selection.Contains(points[i].Note.SourceId)) return null;
        var copy = points[first..(last + 1)];
        copy[^1] = copy[^1] with { Path = null };
        return new(copy, beats[last] - beats[first]);
    }

    public IReadOnlyList<PatternMatch> Find(PatternQuery query, CancellationToken cancellation = default)
    {
        if (query.HasInvalidRange) return [];
        bool anyInterval = query.Mode == PatternSearchMode.Spacing && query.AnyInterval;
        var results = new List<PatternMatch>();
        int windowEnd = 0, chainEnd = -1;
        for (int i = 0; i + 1 < points.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            int end = i + 1;
            var from = points[i].Note;
            var next = points[end].Note;
            double gap = next.TimeMs - from.TimeMs;
            double speed = gap > 0 ? Math.Abs(next.X - from.X) / gap : 0;
            double spacing = query.PixelsPerMs ? speed : speed * beatLengths[i] / dpb;
            if (query.Mode == PatternSearchMode.Similar)
            {
                if (query.Reference is not { } reference) break;
                end = i + reference.Points.Length - 1;
                if (end >= points.Length) break;
                if (reference.Beats <= 1 + 1e-9 && !WithinBeat(i, end)) continue;
                if (Math.Abs(points[end].Note.TimeMs - from.TimeMs - (reference.EndMs - reference.StartMs)) > query.ToleranceMs + 1e-7) continue;
                if (from.SourceId == reference.Points[0].Note.SourceId && from.EventIndex == reference.Points[0].Note.EventIndex) continue;
                if (!Matches(i, reference, query, 1, cancellation) && !Matches(i, reference, query, -1, cancellation)) continue;
            }
            else
            {
                if (!anyInterval && !WithinBeat(i, end)) continue;
                switch (query.Mode)
                {
                    case PatternSearchMode.Difficulty:
                        windowEnd = Math.Max(end, windowEnd);
                        while (windowEnd + 1 < points.Length && WithinBeat(i, windowEnd + 1)) windowEnd++;
                        end = windowEnd;
                        break;
                    case PatternSearchMode.Spacing:
                        if (gap <= 0 || spacing < query.Minimum - 1e-9 || spacing > query.Maximum + 1e-9) continue;
                        if (anyInterval) break;
                        if (query.IntervalRangeMs is { } range)
                        {
                            if (gap < range.Minimum - 1e-7 || gap > range.Maximum + 1e-7) continue;
                        }
                        else if (query.IntervalMs is { } ms ? Math.Abs(gap - ms) > 1e-7 : !Snapped(i, query.SnapDivisor)) continue;
                        break;
                    case PatternSearchMode.Type when query.Type == PatternType.HyperChain:
                        int divisor = Snapped(i, 4) ? 4 : Snapped(i, 8) ? 8 : 0;
                        if (divisor == 0 || !moves[i].IsHyperDash) continue;
                        while (end - i < divisor && end + 1 < points.Length && WithinBeat(i, end + 1)
                            && moves[end].IsHyperDash && Snapped(end, divisor)) end++;
                        if (end - i < 3 || end == chainEnd) continue;
                        chainEnd = end;
                        break;
                    case PatternSearchMode.Type:
                        if (gap <= 0 || !MatchesType(moves[i], query)) continue;
                        break;
                }
            }
            // Subtracting large prefix sums can break chronological ties between identical movements.
            double score = Math.Round(strain[end] - strain[i], 12);
            results.Add(new(i, end, from.TimeMs, points[end].Note.TimeMs, score, spacing));
        }
        if (query.HardestFirst)
            results.Sort((a, b) => a.Strain == b.Strain ? a.First.CompareTo(b.First) : b.Strain.CompareTo(a.Strain));
        return results;
    }

    private bool WithinBeat(int first, int last) => beats[last] - beats[first] <= 1 + 1e-9;
    private bool Snapped(int i, int divisor) => beats[i + 1] > beats[i]
        && Math.Abs(beats[i + 1] - beats[i] - 1d / divisor) * beatLengths[i] <= 2 + 1e-9;

    private static bool MatchesType(HyperDashState move, PatternQuery query) => query.Type switch
    {
        PatternType.EdgeDash => move.Movement?.Mode == CatchMovementMode.Dash && move.DistanceToHyperDash <= query.EdgePixels,
        PatternType.HyperDash => move.IsHyperDash,
        PatternType.Dash => move.Movement?.Mode == CatchMovementMode.Dash,
        _ => false
    };

    private bool Matches(int start, PatternReference reference, PatternQuery query, int direction, CancellationToken cancellation)
    {
        var origin = points[start].Note;
        var source = reference.Points;
        double offset = origin.X - direction * source[0].Note.X;
        bool Near(double actual, double expected) => Math.Abs(actual - (direction * expected + offset)) <= query.ToleranceX + 1e-6;
        for (int i = 0; i < source.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            var candidate = points[start + i];
            var expected = source[i];
            if (candidate.Note.Kind != expected.Note.Kind || !Near(candidate.Note.X, expected.Note.X)
                || Math.Abs((candidate.Note.TimeMs - origin.TimeMs) - (expected.Note.TimeMs - reference.StartMs)) > query.ToleranceMs + 1e-7)
                return false;
            if (i == source.Length - 1) break;
            if ((candidate.Path is null) != (expected.Path is null)) return false;
            if (candidate.Path is { } path)
                for (int j = 0; j < path.Length; j++)
                    if (!Near(path[j].X, expected.Path![j].X)) return false;
        }
        return true;
    }

    public IEnumerable<Guid> SourceIds(PatternMatch result)
    {
        for (int i = result.First; i <= result.Last; i++)
            yield return points[i].Note.SourceId;
    }

    public PatternPreviewData Preview(PatternMatch result, out double width)
    {
        var notes = new List<ConvertedCatchObject>();
        var paths = new List<IReadOnlyList<MapPoint>>();
        var hyper = new HashSet<(Guid, int)>();
        double min = 512, max = 0;
        int count = Math.Min(128, result.Last - result.First + 1);
        for (int j = 0; j < count; j++)
        {
            int i = result.First + (int)((long)j * (result.Last - result.First) / (count - 1));
            var (note, path) = points[i];
            notes.Add(note);
            Include(note.X);
            if (moves[i].IsHyperDash) hyper.Add((note.SourceId, note.EventIndex));
            if (i == result.Last || path is null) continue;
            paths.Add(path);
            foreach (var p in path) Include(p.X);
        }
        width = max - min;
        return new(notes, paths, result.StartMs, result.EndMs, cs, ar, (min + max) / 2, hyper);

        void Include(double x) { min = Math.Min(min, x); max = Math.Max(max, x); }
    }
}
