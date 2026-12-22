namespace FruitsAtelier.Core;

public static class VerifierTimingEditing
{
    public static MapDocument? ResolveLines(MapDocument document, IReadOnlySet<double> timestamps,
        bool duplicates, bool compensation)
    {
        var candidate = document.DeepClone();
        var removed = new HashSet<TimingPoint>();
        foreach (var group in candidate.TimingPoints.Where(p => timestamps.Contains(Math.Truncate(p.TimeMs)))
                     .OrderBy(p => p.SourceOrder).GroupBy(p => p.TimeMs))
        {
            var red = group.FirstOrDefault(p => p.Uninherited);
            var green = group.LastOrDefault(p => !p.Uninherited);
            if (duplicates ? group.Count() <= (red is not null && green is not null ? 2 : 1)
                : red is null || green is null || group.Count() != 2) continue;
            // TimingMap locks BPM to the first red and SV to the last green. Samples and Kiai follow file order.
            var active = group.Last();
            foreach (var point in group)
            {
                if (point != red && point != green) { removed.Add(point); continue; }
                point.Volume = active.Volume;
                point.SampleSet = active.SampleSet;
                point.SampleIndex = active.SampleIndex;
                point.Effects = (point.Effects & ~1) | (active.Effects & 1);
            }
        }
        candidate.TimingPoints.RemoveAll(removed.Contains);
        if (candidate.ContentEquals(document)) return null;
        KiaiTimingEditing.ValidateGameplay(document, candidate, compensation);
        return candidate;
    }

    internal static double GridDistance(double time, TimingState state)
    {
        double distance = double.PositiveInfinity;
        foreach (int divisor in ExportTiming.VerifierDivisors)
        {
            double step = Math.Round((time - state.OffsetMs) * divisor / state.BeatLengthMs);
            double snapped = Math.Truncate(state.OffsetMs + step * state.BeatLengthMs / divisor);
            distance = Math.Min(distance, Math.Abs(snapped - time));
        }
        return distance;
    }

    internal static bool WouldIntroduceRedWarning(TimingMap.Lookup timing, double time, double target)
    {
        int index = Array.BinarySearch(timing.RedTimes, time);
        index = index < 0 ? ~index : index + 1;
        if (index >= timing.RedTimes.Length) return false;
        double next = timing.RedTimes[index];
        if (next - target > Math.Max(50, timing.At(time).BeatLengthMs / 8)) return false;
        var upcoming = timing.At(next);
        return GridDistance(target, upcoming) >= 2 && GridDistance(time, upcoming) < 2;
    }
}
