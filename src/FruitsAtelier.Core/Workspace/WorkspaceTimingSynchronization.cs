using System.Globalization;

namespace FruitsAtelier.Core;

public static class WorkspaceTimingSynchronization
{
    public static List<TimingPoint> Normalize(IEnumerable<TimingPoint> points)
    {
        var result = new List<TimingPoint>();
        TimingPoint? previous = null;
        foreach (var source in points.OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder))
        {
            var point = source.DeepClone();
            if (!point.Uninherited)
            {
                point.BeatLengthMs = -100;
                point.Meter = previous?.Meter ?? 4;
                if (previous is not null && point.SampleSet == previous.SampleSet && point.SampleIndex == previous.SampleIndex
                    && point.Volume == previous.Volume && point.Effects == previous.Effects) continue;
            }
            point.OriginalLine = null;
            result.Add(point); previous = point;
        }
        return result;
    }

    public static void NormalizeDocument(MapDocument document)
    {
        LegacySliderVelocityEditing.Capture(document);
        var timing = new TimingMap.Lookup(document, applyMultiplierOverride: document.LegacySliderTicks);
        foreach (var track in document.Tracks.Where(t => t.Nodes.Count > 0))
            track.SliderVelocitySeed ??= (timing.At(track.Nodes[0].TimeMs).SliderVelocityMultiplier,
                document.LegacySliderTicks ? document.EffectiveSliderMultiplier : document.SliderMultiplier);
        var points = Normalize(document.TimingPoints);
        document.TimingPoints.Clear(); document.TimingPoints.AddRange(points);
    }

    private static string Key(TimingPoint point) => point.TimeMs.ToString("G15", CultureInfo.InvariantCulture);

    internal static void AdoptEquivalentRedPrecision(MapDocument target, MapDocument external)
    {
        var outside = Groups(external.TimingPoints.Where(p => p.Uninherited));
        foreach (var group in Groups(target.TimingPoints.Where(p => p.Uninherited)))
        {
            if (!outside.TryGetValue(group.Key, out var incoming) || incoming.Length != group.Value.Length) continue;
            for (int i = 0; i < incoming.Length; i++)
            {
                var point = group.Value[i];
                if (point.BeatLengthMs.ToString("G15", CultureInfo.InvariantCulture) != incoming[i].BeatLengthMs.ToString("G15", CultureInfo.InvariantCulture)) continue;
                // A stable save can change the double without changing the displayed BPM.
                point.BeatLengthMs = incoming[i].BeatLengthMs;
            }
        }
        var first = target.TimingPoints.Where(p => p.Uninherited).OrderBy(p => p.TimeMs).FirstOrDefault();
        if (first is not null) target.BeatLengthMs = TimingMap.EffectiveBeatLength(first.BeatLengthMs);
    }

    internal static string Text(IEnumerable<TimingPoint> points, bool comparison = false) => string.Join('\n', points.Select(point =>
        string.Join(',', point.TimeMs.ToString(comparison ? "G15" : "R", CultureInfo.InvariantCulture),
            point.BeatLengthMs.ToString(comparison ? "G15" : "R", CultureInfo.InvariantCulture), point.Meter,
            point.SampleSet, point.SampleIndex, point.Volume, point.Uninherited ? 1 : 0, point.Effects)));

    private static Dictionary<string, TimingPoint[]> Groups(IEnumerable<TimingPoint> points) => points.GroupBy(Key)
        .ToDictionary(group => group.Key, group => group.ToArray());

    private static HashSet<string> Changed(Dictionary<string, TimingPoint[]> before, Dictionary<string, TimingPoint[]> after)
        => before.Keys.Union(after.Keys).Where(key => Text(before.GetValueOrDefault(key) ?? [], true)
            != Text(after.GetValueOrDefault(key) ?? [], true)).ToHashSet();

    internal static List<TimingPoint> ProjectChanges(IEnumerable<TimingPoint> target, IEnumerable<TimingPoint> before, IEnumerable<TimingPoint> after)
    {
        target = Normalize(target);
        var oldPoints = Normalize(before).ToArray(); var newPoints = Normalize(after).ToArray();
        var shift = SummarizeShift(oldPoints, newPoints);
        // A pure offset moves authored points together instead of importing each
        // moved generated SV as a new authoring point.
        if (shift is { LocalRemainder.Length: 0, ExternalRemainder.Length: 0 }
            && oldPoints.Zip(newPoints).All(pair => Attributes(pair.First) == Attributes(pair.Second)
                && Math.Abs(pair.Second.TimeMs - pair.First.TimeMs - shift.OffsetMs) < .000001))
            return target.Select(point => { var moved = point.DeepClone(); moved.TimeMs += shift.OffsetMs; return moved; }).ToList();
        var previous = Groups(oldPoints); var next = Groups(newPoints);
        var authored = Groups(target);
        var changed = Changed(previous, next);
        var result = new List<TimingPoint>();
        var replaced = new HashSet<string>();
        foreach (var point in target)
        {
            string key = Key(point);
            if (!changed.Contains(key)) result.Add(point.DeepClone());
            else if (replaced.Add(key))
            {
                var old = previous.GetValueOrDefault(key) ?? []; var updated = next.GetValueOrDefault(key) ?? [];
                var current = authored[key];
                bool aligned = current.Length == old.Length && old.Length == updated.Length
                    && current.Zip(old).All(pair => pair.First.Uninherited == pair.Second.Uninherited)
                    && old.Zip(updated).All(pair => pair.First.Uninherited == pair.Second.Uninherited);
                result.AddRange(aligned ? current.Select((point, i) => Patch(point, old[i], updated[i])) : updated.Select(p => p.DeepClone()));
            }
        }
        foreach (var group in next.Where(group => changed.Contains(group.Key) && !replaced.Contains(group.Key))
            .OrderBy(group => group.Value[0].TimeMs))
        {
            int index = result.FindIndex(point => point.TimeMs > group.Value[0].TimeMs);
            result.InsertRange(index < 0 ? result.Count : index, group.Value.Select(point => point.DeepClone()));
        }
        return result;
    }

    private static TimingPoint Patch(TimingPoint target, TimingPoint before, TimingPoint after)
    {
        var result = target.DeepClone();
        // An emitted SV can replace an authored SV at the same timestamp. A sample
        // or effect edit at that point must not copy the unchanged generated SV back.
        if (before.BeatLengthMs.ToString("G15", CultureInfo.InvariantCulture) != after.BeatLengthMs.ToString("G15", CultureInfo.InvariantCulture)) result.BeatLengthMs = after.BeatLengthMs;
        if (before.Meter != after.Meter) result.Meter = after.Meter;
        if (before.SampleSet != after.SampleSet) result.SampleSet = after.SampleSet;
        if (before.SampleIndex != after.SampleIndex) result.SampleIndex = after.SampleIndex;
        if (before.Volume != after.Volume) result.Volume = after.Volume;
        if (before.Effects != after.Effects) result.Effects = after.Effects;
        return result;
    }

    internal static WorkspaceSyncConflict? Conflict(IEnumerable<TimingPoint> local, IEnumerable<TimingPoint> external)
    {
        var ours = Groups(Normalize(local)); var theirs = Groups(Normalize(external));
        var changed = Changed(ours, theirs);
        if (changed.Count == 0) return null;
        var ordered = changed.OrderBy(key => (ours.GetValueOrDefault(key) ?? theirs[key])[0].TimeMs).ToArray();
        var left = ordered.SelectMany(key => ours.GetValueOrDefault(key) ?? []).ToArray();
        var right = ordered.SelectMany(key => theirs.GetValueOrDefault(key) ?? []).ToArray();
        return new("TimingPoints/", Text(left, true), Text(right, true)) { TimingShift = SummarizeShift(left, right) };
    }

    private static string Attributes(TimingPoint point) => Text([point], true).Split(',', 2)[1];

    private static WorkspaceTimingShift? SummarizeShift(TimingPoint[] local, TimingPoint[] external)
    {
        if (local.Length < 2 || external.Length < 2) return null;
        var ours = local.GroupBy(Attributes).ToDictionary(g => g.Key, g => g.ToArray());
        var theirs = external.GroupBy(Attributes).ToDictionary(g => g.Key, g => g.ToArray());
        var offsets = ours.Where(g => g.Value.Length == 1 && theirs.GetValueOrDefault(g.Key) is { Length: 1 })
            .Select(g => theirs[g.Key][0].TimeMs - g.Value[0].TimeMs).Where(d => Math.Abs(d) > .000001)
            .Select(d => Math.Round(d, 6)).GroupBy(d => d).OrderByDescending(g => g.Count()).Take(2).Select(g => g.Key).ToArray();
        var localRows = local.Select(p => (Point: p, Attributes: Attributes(p))).ToArray();
        var externalRows = external.Select((p, i) => (Point: p, Index: i, Attributes: Attributes(p))).ToArray();
        WorkspaceTimingShift? best = null;
        bool ambiguous = false;
        foreach (double offset in offsets)
        {
            var available = externalRows.GroupBy(p => (Time: Math.Round(p.Point.TimeMs, 6), p.Attributes))
                .ToDictionary(g => g.Key, g => new Queue<int>(g.Select(p => p.Index)));
            var matched = new HashSet<int>(); var unmatched = new List<TimingPoint>(); int count = 0, previousIndex = -1;
            foreach (var row in localRows)
            {
                var key = (Time: Math.Round(row.Point.TimeMs + offset, 6), row.Attributes);
                if (!available.TryGetValue(key, out var indices) || indices.Count == 0 || indices.Peek() <= previousIndex) unmatched.Add(row.Point);
                else { previousIndex = indices.Dequeue(); matched.Add(previousIndex); count++; }
            }
            if (count < 2 || count * 2 < Math.Max(local.Length, external.Length)) continue;
            if (best is null || count > best.Count)
            { best = new(offset, count, Text(unmatched, true), Text(external.Where((_, i) => !matched.Contains(i)), true)); ambiguous = false; }
            else if (count == best.Count) ambiguous = true;
        }
        return ambiguous ? null : best;
    }
}
