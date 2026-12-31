using System.Globalization;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Core;

public sealed record TimingApplyOptions(bool Scale = false, bool Snap = false, bool SliderLengths = false, bool Bookmarks = false, int Divisor = 4, bool OffsetMarkers = false);

public static class TimingEditing
{
    public static TimingPoint Copy(TimingPoint point) => point.DeepClone();
    public static TimingPoint? Current(MapDocument map, double time, bool redOnly = false)
    {
        IEnumerable<TimingPoint> ordered = map.TimingPoints.OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder);
        if (redOnly) ordered = ordered.Where(p => p.Uninherited).GroupBy(p => p.TimeMs).Select(g => g.First());
        return ordered.LastOrDefault(p => p.TimeMs <= time) ?? ordered.FirstOrDefault(p => p.Uninherited);
    }

    public static TimingPoint Create(MapDocument map, double time, bool inherited)
    {
        var point = Current(map, time)?.DeepClone() ?? new TimingPoint();
        // Timing points are stored in the source basis; the lookup applies the current base for playback.
        var state = new TimingMap.Lookup(map, applyMultiplierOverride: false).At(time);
        point.TimeMs = Math.Truncate(time); point.Uninherited = !inherited;
        point.BeatLengthMs = inherited ? -100 / state.SliderVelocityMultiplier : state.BeatLengthMs;
        point.Meter = state.Meter; point.OriginalLine = null;
        point.SourceOrder = map.TimingPoints.Count;
        return point;
    }

    public static bool CanGenerateVolumeRamp(TimingPoint start, TimingPoint end)
        => !start.Uninherited && !end.Uninherited && start.TimeMs < end.TimeMs && start.Volume != end.Volume
            && start.BeatLengthMs.Equals(end.BeatLengthMs) && start.Meter == end.Meter
            && start.SampleSet == end.SampleSet && start.SampleIndex == end.SampleIndex && start.Effects == end.Effects;

    public static void GenerateVolumeRamp(MapDocument map, TimingPoint start, TimingPoint end, int divisor)
    {
        if (!CanGenerateVolumeRamp(start, end) || !map.TimingPoints.Contains(start) || !map.TimingPoints.Contains(end)
            || start.TimeMs >= end.TimeMs || divisor is < 1 or > 192) throw new ArgumentException(L.Get("timing.range"));
        var timing = new TimingMap.Lookup(map, applyMultiplierOverride: false);
        var ordered = map.TimingPoints.OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).ToArray();
        var times = new SortedSet<double>();
        double position = start.TimeMs;
        for (int count = 0; position < end.TimeMs; count++)
        {
            if (count >= 10000) throw new ArgumentException(L.Get("timing.range"));
            double next = timing.OffsetBeats(position, 1d / divisor);
            if (next <= position || !double.IsFinite(next)) throw new ArgumentException(L.Get("timing.range"));
            position = next;
            double timestamp = Math.Truncate(position + 1e-7);
            if (timestamp > start.TimeMs && timestamp < end.TimeMs) times.Add(timestamp);
        }
        int startVolume = start.Volume, endVolume = end.Volume;
        int Volume(double time) => (int)Math.Round(startVolume + (endVolume - startVolume) * (time - start.TimeMs) / (end.TimeMs - start.TimeMs));
        var greens = ordered.Where(p => !p.Uninherited).Select(p => p.TimeMs).ToHashSet();
        var added = new List<TimingPoint>();
        int active = -1, order = ordered.Select(p => p.SourceOrder).Where(v => v < int.MaxValue).DefaultIfEmpty(-1).Max();
        int previousVolume = start.Volume;
        foreach (double time in times)
        {
            if (greens.Contains(time)) continue;
            while (active + 1 < ordered.Length && ordered[active + 1].TimeMs <= time)
            {
                active++;
                previousVolume = ordered[active].TimeMs > start.TimeMs ? Volume(ordered[active].TimeMs) : ordered[active].Volume;
            }
            int volume = Volume(time);
            if (volume == previousVolume) continue;
            previousVolume = volume;
            var point = active >= 0 ? Copy(ordered[active]) : new TimingPoint();
            var state = timing.At(time);
            point.BeatLengthMs = point.Uninherited ? -100 : point.BeatLengthMs;
            point.TimeMs = time; point.Uninherited = false;
            point.Meter = state.Meter; point.Volume = volume; point.OriginalLine = null; point.SourceOrder = ++order;
            added.Add(point);
        }
        foreach (var point in ordered)
            if (point.TimeMs > start.TimeMs && point.TimeMs < end.TimeMs) point.Volume = Volume(point.TimeMs);
        map.TimingPoints.AddRange(added);
    }

    public static void Apply(MapDocument map, IReadOnlyList<TimingPoint> points,
        IReadOnlyList<(TimingPoint Before, TimingPoint After)> changes, TimingApplyOptions options)
    {
        var before = map.DeepClone();
        map.TimingPoints.Clear(); map.TimingPoints.AddRange(points.Select(Copy));
        var first = map.TimingPoints.Where(p => p.Uninherited).OrderBy(p => p.TimeMs).FirstOrDefault();
        if (first is not null) { map.BeatLengthMs = TimingMap.EffectiveBeatLength(first.BeatLengthMs); map.TimingOffsetMs = first.TimeMs; }
        var oldReds = before.TimingPoints.Where(p => p.Uninherited).OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).GroupBy(p => p.TimeMs).Select(g => g.First()).ToArray();
        (double Time, double Scale) Transform(double time)
        {
            var red = oldReds.LastOrDefault(p => p.TimeMs <= time) ?? oldReds.FirstOrDefault();
            if (red is null) return (time, 1);
            var change = changes.LastOrDefault(c => c.Before.Uninherited && c.After.Uninherited
                && c.Before.TimeMs == red.TimeMs && c.Before.SourceOrder == red.SourceOrder);
            if (change.Before is null) return (time, 1);
            double scale = TimingMap.EffectiveBeatLength(change.After.BeatLengthMs) / TimingMap.EffectiveBeatLength(change.Before.BeatLengthMs);
            return (change.After.TimeMs + (time - change.Before.TimeMs) * scale, scale);
        }
        if (options.Scale) TransformObjects(map, Transform);
        if (options.Bookmarks)
        {
            OsuTimeline.TransformBookmarks(map, before, t => (int)Math.Clamp(Math.Round(Transform(t).Time), 0, int.MaxValue));
            if (double.TryParse(SongSetup.Get(before, "General", "PreviewTime"), CultureInfo.InvariantCulture, out double preview) && preview >= 0)
                SongSetup.Set(map, "General", "PreviewTime", Math.Clamp(Math.Round(Transform(preview).Time), 0, int.MaxValue).ToString(CultureInfo.InvariantCulture));
        }
        if (options.OffsetMarkers && changes.Any(c => c.Before.Uninherited && c.After.Uninherited && c.Before.TimeMs != c.After.TimeMs))
        {
            var offsets = oldReds.Select(p => p.TimeMs).ToArray();
            var deltas = oldReds.Select(red =>
            {
                var change = changes.LastOrDefault(c => c.Before.Uninherited && c.After.Uninherited
                    && c.Before.TimeMs == red.TimeMs && c.Before.SourceOrder == red.SourceOrder);
                return change.Before is null ? 0 : change.After.TimeMs - change.Before.TimeMs;
            }).ToArray();
            double MoveMarker(double time)
            {
                int index = Array.BinarySearch(offsets, time);
                if (index < 0) index = ~index - 1;
                return index < 0 ? time : time + deltas[index];
            }
            foreach (var point in map.TimingPoints.Where(p => !p.Uninherited))
            {
                double moved = MoveMarker(point.TimeMs);
                if (moved != point.TimeMs) point.TimeMs = Math.Truncate(moved);
            }
            OsuTimeline.TransformBookmarks(map, before, t => (int)Math.Clamp(Math.Round(MoveMarker(t)), 0, int.MaxValue));
        }
        if (options.Snap) Resnap(map, options.Divisor);
        if (options.SliderLengths) ResnapLengths(map, options.Divisor);
        if (options.Scale || options.Snap) ExtendDuration(map);
        Validate(map);
    }

    public static void TransformObjects(MapDocument map, Func<double, (double Time, double Scale)> transform,
        double start = double.NegativeInfinity, double end = double.PositiveInfinity)
        => TransformObjects(map, (_, time) => transform(time), start, end, transformSpinners: true);

    internal static void TransformObjects(MapDocument map, Func<Guid, double, (double Time, double Scale)> transform,
        double start, double end, bool transformSpinners)
    {
        bool Contains(double time) => time >= start && time < end;
        foreach (var fruit in map.Fruits.Where(f => Contains(f.TimeMs))) fruit.TimeMs = transform(fruit.Id, fruit.TimeMs).Time;
        foreach (var slider in map.ImportedSliders.Where(s => Contains(s.TimeMs)))
        {
            double next = transform(slider.Id, slider.TimeMs).Time;
            if (next == slider.TimeMs) continue;
            slider.TimeMs = next;
            UpdateSliderSource(slider, 2, next);
        }
        foreach (var track in map.Tracks.Where(t => t.Nodes.Count > 0 && Contains(t.Nodes[0].TimeMs)))
        {
            double old = track.Nodes[0].TimeMs;
            var next = transform(track.Id, old);
            if (next.Time == old && next.Scale == 1) continue;
            if (map.AutoCombo is { } combo && next.Scale != 1)
            {
                var targets = combo.Manual.Where(t => t.Id == track.Id && t.OffsetMs > 0).ToArray();
                combo.Manual.ExceptWith(targets);
                foreach (var t in targets) combo.Manual.Add(AutoComboState.Target(t.Id, t.OffsetMs * next.Scale));
            }
            TransformTrack(track, old, next.Time, next.Scale);
        }
        foreach (var shower in map.BananaShowers.Where(s => transformSpinners && Contains(s.TimeMs)))
        {
            var next = transform(shower.Id, shower.TimeMs);
            shower.EndTimeMs = next.Time + (shower.EndTimeMs - shower.TimeMs) * next.Scale;
            shower.TimeMs = next.Time;
        }
        ExtendDuration(map);
    }

    private static void ExtendDuration(MapDocument map)
    {
        var timing = map.ImportedSliders.Count > 0 ? new TimingMap.Lookup(map) : null;
        map.DurationMs = Math.Max(map.DurationMs, map.Fruits.Select(f => f.TimeMs)
            .Concat(map.ImportedSliders.Select(s => s.TimeMs + ImportedSliderConverter.DurationMs(map, s, timing)))
            .Concat(map.Tracks.Where(t => t.Nodes.Count > 0).Select(CurveMath.EndTimeMs))
            .Concat(map.BananaShowers.Select(s => s.EndTimeMs)).DefaultIfEmpty(0).Max());
    }

    public static void TransformTrack(CurveTrack track, double origin, double target, double scale)
    {
        for (int i = 0; i < track.StreamNewComboOffsets.Count; i++) track.StreamNewComboOffsets[i] *= scale;
        foreach (var node in track.Nodes)
        {
            node.TimeMs = target + (node.TimeMs - origin) * scale;
            node.HandleIn = node.HandleIn with { TimeMs = node.HandleIn.TimeMs * scale };
            node.HandleOut = node.HandleOut with { TimeMs = node.HandleOut.TimeMs * scale };
            if (node.OutgoingCurve is { } curve)
            {
                curve.ReferenceScale /= scale;
                foreach (var control in curve.Controls) control.Offset = control.Offset with { TimeMs = control.Offset.TimeMs * scale };
            }
        }
    }

    public static void Resnap(MapDocument map, int divisor, double start = double.NegativeInfinity, double end = double.PositiveInfinity)
    {
        var timing = new TimingMap.Lookup(map);
        TransformObjects(map, time => (timing.Snap(time, divisor), 1), start, end);
        Validate(map);
    }

    public static (List<(TimingPoint Point, double TimeMs)> Moves, int Conflicts) PlanGreenResnap(
        MapDocument map, int divisor, IReadOnlySet<TimingPoint>? selected = null)
    {
        var timing = new TimingMap.Lookup(map, applyMultiplierOverride: false);
        var moves = new List<(TimingPoint Point, double TimeMs)>();
        var reserved = map.TimingPoints.Where(p => !p.Uninherited).Select(p => p.TimeMs).ToHashSet();
        var conflicts = new HashSet<double>();
        foreach (var point in map.TimingPoints)
        {
            if (point.Uninherited || selected is not null && !selected.Contains(point)) continue;
            double target = Math.Truncate(timing.Snap(point.TimeMs, divisor));
            if (target == point.TimeMs) continue;
            moves.Add((point, target));
            if (!reserved.Add(target)) conflicts.Add(target);
        }
        // Resolve the whole batch before moving either line so selection order cannot decide which sample survives.
        int skipped = moves.RemoveAll(move => conflicts.Contains(move.TimeMs));
        return (moves, skipped);
    }

    public static void ResnapLengths(MapDocument map, int divisor)
    {
        var timing = new TimingMap.Lookup(map);
        foreach (var slider in map.ImportedSliders)
        {
            var state = timing.At(slider.TimeMs);
            double oldEnd = slider.TimeMs + ImportedSliderConverter.DurationMs(map, slider, timing);
            double duration = Math.Max(state.BeatLengthMs / divisor, timing.Snap(oldEnd, divisor) - slider.TimeMs);
            slider.PixelLength = duration / slider.SpanCount * 100 * map.EffectiveSliderMultiplier * ImportedSliderConverter.SliderVelocityAt(map, slider, timing) / state.BeatLengthMs;
            UpdateSliderSource(slider, 7, slider.PixelLength);
        }
        foreach (var track in map.Tracks.Where(t => t.Nodes.Count >= 2))
        {
            double start = track.Nodes[0].TimeMs, end = CurveMath.EndTimeMs(track);
            double duration = Math.Max(timing.At(start).BeatLengthMs / divisor, timing.Snap(end, divisor) - start);
            TransformTrack(track, start, start, duration / (end - start));
        }
        Validate(map);
    }

    public static void Validate(MapDocument map)
    {
        OsuBeatmapReader.Validate(map);
        var errors = CurveMath.Validate(map);
        if (errors.Count > 0) throw new ArgumentException(errors[0]);
        // A valid green point may exceed the exportable SV range after base-SV compensation.
        if (map.SliderMultiplierOverride is not null) _ = OsuBeatmapWriter.Serialize(map);
    }

    private static void UpdateSliderSource(ImportedSlider slider, int column, double value)
    {
        if (slider.OriginalLine is null) return;
        var fields = slider.OriginalLine.Split(',');
        if (double.TryParse(fields[column], NumberStyles.Float, CultureInfo.InvariantCulture, out double old) && old == value) return;
        fields[column] = value.ToString("R", CultureInfo.InvariantCulture);
        slider.OriginalLine = string.Join(',', fields);
    }

    public static string Serialize(IEnumerable<TimingPoint> points) => string.Join('\n', points.Select(p =>
        string.Create(CultureInfo.InvariantCulture, $"{p.TimeMs:R},{p.BeatLengthMs:R},{p.Meter},{p.SampleSet},{p.SampleIndex},{p.Volume},{(p.Uninherited ? 1 : 0)},{p.Effects}")));

    public static TimingPoint[] Parse(string text)
    {
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length is 0 or > 10000) throw new ArgumentException(L.Get("timing.invalidClipboard"));
        try
        {
            var points = lines.Select((line, index) => OsuBeatmapReader.ParseTiming(line, index)).ToArray();
            var map = new MapDocument(); map.TimingPoints.AddRange(points); OsuBeatmapReader.Validate(map);
            return points;
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or OverflowException or IndexOutOfRangeException)
        { throw new ArgumentException(L.Get("timing.invalidClipboard")); }
    }
}
