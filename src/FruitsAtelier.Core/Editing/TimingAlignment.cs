namespace FruitsAtelier.Core;

public sealed class TimingAlignmentPlan
{
    internal Dictionary<Guid, double> ObjectTimes { get; init; } = [];
    internal Dictionary<int, double> TimingTimes { get; init; } = [];
    internal Dictionary<Guid, (double Start, double End)> SpinnerTimes { get; init; } = [];
    public int ObjectCount { get; internal init; }
    public int TimingPointCount => TimingTimes.Count;
    public bool HasChanges => ObjectCount > 0 || TimingPointCount > 0;
}

public static class TimingAlignment
{
    public static TimingAlignmentPlan Analyze(MapDocument document, bool alignTimingPoints = true, bool alignObjects = true,
        IReadOnlySet<double>? verifierOffsets = null)
    {
        var timingTimes = new Dictionary<int, double>();
        var occupiedTiming = document.TimingPoints.Select(p => (Time: OsuBeatmapWriter.QuantizeTime(p.TimeMs), p.Uninherited)).ToHashSet();
        var duplicates = document.TimingPoints.GroupBy(p => (p.TimeMs, p.Uninherited))
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        TimingPoint? previousRed = null;
        double previousRedTime = double.NaN;
        foreach (var item in document.TimingPoints.Select((point, index) => (point, index)).OrderBy(p => p.point.TimeMs).ThenBy(p => p.point.SourceOrder))
        {
            var point = item.point;
            if (!alignTimingPoints || !point.Uninherited) continue;
            if (duplicates.Contains((point.TimeMs, point.Uninherited)))
            {
                if (point.Uninherited && point.TimeMs != previousRedTime)
                { previousRed = point; previousRedTime = point.TimeMs; }
                continue;
            }
            double corrected = previousRed is null ? point.TimeMs : CorrectRed(previousRed, point.TimeMs);
            if (corrected != point.TimeMs && !occupiedTiming.Contains((OsuBeatmapWriter.QuantizeTime(corrected), point.Uninherited)))
            {
                timingTimes[item.index] = corrected;
                occupiedTiming.Add((OsuBeatmapWriter.QuantizeTime(corrected), point.Uninherited));
            }
            if (point.Uninherited)
            {
                previousRed = point.DeepClone();
                previousRed.TimeMs = timingTimes.GetValueOrDefault(item.index, point.TimeMs);
                previousRedTime = point.TimeMs;
            }
        }
        var timingDocument = new MapDocument { BeatLengthMs = document.BeatLengthMs, TimingOffsetMs = document.TimingOffsetMs };
        for (int i = 0; i < document.TimingPoints.Count; i++)
        {
            var point = document.TimingPoints[i].DeepClone();
            point.TimeMs = timingTimes.GetValueOrDefault(i, point.TimeMs);
            timingDocument.TimingPoints.Add(point);
        }
        var alignedTiming = new TimingMap.Lookup(timingDocument);
        for (int i = 0; i < document.TimingPoints.Count; i++)
        {
            var point = document.TimingPoints[i];
            if (!alignTimingPoints || point.Uninherited || duplicates.Contains((point.TimeMs, false))) continue;
            double corrected = ExportTiming.CorrectHead(alignedTiming, point.TimeMs);
            if (corrected == point.TimeMs || occupiedTiming.Contains((OsuBeatmapWriter.QuantizeTime(corrected), false))) continue;
            timingTimes[i] = corrected;
            occupiedTiming.Add((OsuBeatmapWriter.QuantizeTime(corrected), false));
        }
        if (!alignObjects) return new() { TimingTimes = timingTimes };
        var heads = document.Fruits.Select(f => (f.Id, Time: f.TimeMs, Spinner: false))
            .Concat(document.ImportedSliders.Select(s => (s.Id, Time: s.TimeMs, Spinner: false)))
            .Concat(document.Tracks.Where(t => t.Nodes.Count > 0).Select(t => (t.Id, Time: t.Nodes[0].TimeMs, Spinner: false)))
            .Concat(document.BananaShowers.Select(s => (s.Id, Time: s.TimeMs, Spinner: true))).ToArray();
        var occupied = heads.Select(h => OsuBeatmapWriter.QuantizeTime(h.Time)).ToHashSet();
        var objectTimes = new Dictionary<Guid, double>();
        var streamIds = new HashSet<Guid>();
        int streamChanges = 0;
        if (verifierOffsets is not null)
        {
            foreach (var track in document.Tracks.Where(t => t.StreamSnapDivisor is not null))
            {
                streamIds.Add(track.Id);
                var samples = SliderFruitStream.Sampling(track, alignedTiming);
                for (int i = 1; i <= samples.Last; i++) occupied.Add(OsuBeatmapWriter.QuantizeTime(samples.Time(i)));
            }
            foreach (var track in document.Tracks.Where(t => streamIds.Contains(t.Id)))
                streamChanges += AlignStream(track, alignedTiming, verifierOffsets, occupied, objectTimes);
        }
        bool Reported(double time) => verifierOffsets is null || verifierOffsets.Contains(OsuBeatmapWriter.QuantizeTime(time));
        var corrections = heads.Where(h => !streamIds.Contains(h.Id) && Reported(h.Time))
            .Select(h => (h.Id, h.Spinner, Original: h.Time,
                Corrected: h.Spinner ? ExportTiming.CorrectSpinnerHead(alignedTiming, h.Time, verifierOffsets is not null)
                    : ExportTiming.CorrectHead(alignedTiming, h.Time, verifierOffsets is not null)))
            .Where(p => p.Original != p.Corrected && !occupied.Contains(OsuBeatmapWriter.QuantizeTime(p.Corrected)))
            .Where(p => verifierOffsets is null || !VerifierTimingEditing.WouldIntroduceRedWarning(alignedTiming, Math.Truncate(p.Original), p.Corrected))
            .GroupBy(p => OsuBeatmapWriter.QuantizeTime(p.Corrected))
            .Where(g => g.Select(p => OsuBeatmapWriter.QuantizeTime(p.Original)).Distinct().Count() == 1)
            .SelectMany(g => g).ToArray();
        var spinnerHeads = corrections.Where(p => p.Spinner).ToDictionary(p => p.Id, p => p.Corrected);
        foreach (var correction in corrections.Where(p => !p.Spinner))
            objectTimes.Add(correction.Id, correction.Corrected);
        var spinnerTimes = new Dictionary<Guid, (double Start, double End)>();
        foreach (var spinner in document.BananaShowers)
        {
            double start = spinnerHeads.GetValueOrDefault(spinner.Id, spinner.TimeMs);
            double end = Reported(spinner.EndTimeMs) ? ExportTiming.CorrectHead(alignedTiming, spinner.EndTimeMs, verifierOffsets is not null) : spinner.EndTimeMs;
            double duration = OsuBeatmapWriter.QuantizeTime(end) - OsuBeatmapWriter.QuantizeTime(start);
            if (duration < 0 || duration == 0 && spinner.EndTimeMs > spinner.TimeMs)
            { start = spinner.TimeMs; end = spinner.EndTimeMs; }
            if (start != spinner.TimeMs || end != spinner.EndTimeMs) spinnerTimes[spinner.Id] = (start, end);
        }
        return new()
        {
            ObjectCount = corrections.Count(p => !p.Spinner) + spinnerTimes.Count + streamChanges,
            ObjectTimes = objectTimes,
            TimingTimes = timingTimes,
            SpinnerTimes = spinnerTimes
        };
    }

    private static int AlignStream(CurveTrack track, TimingMap.Lookup timing, IReadOnlySet<double> reported,
        HashSet<double> occupied, Dictionary<Guid, double> starts)
    {
        // A truncated head can be correct in .osu while every subsequent fruit inherits its fractional error.
        var samples = SliderFruitStream.Sampling(track, timing);
        double target = timing.Snap(samples.Start, samples.Divisor);
        if (target == samples.Start || target < 0 || Math.Abs(target - samples.Start) >= 2
            || timing.At(target).OffsetMs != timing.At(samples.Start).OffsetMs) return 0;
        var shifted = samples with { Start = target, End = target + (samples.End - samples.Start) };
        var destinations = new HashSet<double>();
        for (int i = 0; i <= samples.Last; i++)
        {
            double before = OsuBeatmapWriter.QuantizeTime(samples.Time(i));
            double after = OsuBeatmapWriter.QuantizeTime(shifted.Time(i));
            if (before == after) continue;
            if (!reported.Contains(before) || Math.Abs(after - before) != 1 || occupied.Contains(after)
                || !destinations.Add(after) || VerifierTimingEditing.GridDistance(after, timing.At(after)) != 0
                || VerifierTimingEditing.WouldIntroduceRedWarning(timing, before, after))
                return 0;
        }
        if (destinations.Count == 0) return 0;
        starts.Add(track.Id, target);
        occupied.UnionWith(destinations);
        return destinations.Count;
    }

    public static void Apply(MapDocument document, TimingAlignmentPlan plan)
    {
        TimingEditing.TransformObjects(document, (id, time) => (plan.ObjectTimes.GetValueOrDefault(id, time), 1),
            double.NegativeInfinity, double.PositiveInfinity, transformSpinners: false);
        foreach (var spinner in document.BananaShowers)
            if (plan.SpinnerTimes.TryGetValue(spinner.Id, out var times))
            { spinner.TimeMs = times.Start; spinner.EndTimeMs = times.End; }
        document.DurationMs = Math.Max(document.DurationMs, document.BananaShowers.Select(s => s.EndTimeMs).DefaultIfEmpty(0).Max());
        foreach (var (index, time) in plan.TimingTimes) document.TimingPoints[index].TimeMs = time;
        TimingEditing.Validate(document);
    }

    private static double CorrectRed(TimingPoint previous, double time)
    {
        var reference = new MapDocument { TimingOffsetMs = previous.TimeMs, BeatLengthMs = previous.BeatLengthMs };
        return ExportTiming.CorrectHead(new(reference), time);
    }
}
