using L = FruitsAtelier.Localization.Strings;
using static FruitsAtelier.Core.VerifierTimingEditing;

namespace FruitsAtelier.Core;

internal static class SliderBpmTiming
{
    internal static List<TimingPoint> AlignPairs(List<TimingPoint> timing)
    {
        var pairs = timing.GroupBy(p => p.TimeMs).Select(g => (
            Red: g.FirstOrDefault(p => p.Uninherited && p.SourceOrder == int.MaxValue - 1),
            Green: g.LastOrDefault(p => !p.Uninherited))).Where(p => p.Red is not null && p.Green is not null).ToArray();
        if (pairs.Length == 0) return timing;
        var result = timing.Select(p => p.DeepClone()).ToList();
        var byTime = pairs.ToDictionary(p => p.Red!.TimeMs, p => p.Green!);
        foreach (var red in result.Where(p => p.Uninherited && p.SourceOrder == int.MaxValue - 1))
        {
            if (!byTime.TryGetValue(red.TimeMs, out var green)) continue;
            red.Meter = green.Meter; red.SampleSet = green.SampleSet; red.SampleIndex = green.SampleIndex;
            red.Volume = green.Volume; red.Effects = green.Effects; red.OriginalLine = null;
        }
        return result;
    }

    internal static MapDocument Prepare(MapDocument document, CatchConversionResult converted)
    {
        if (!document.EnableSliderBpmMultiplier || converted.Sliders.Count == 0) return document;
        var source = new TimingMap.Lookup(document);
        var heads = new Dictionary<double, double>();
        double lastHead = double.NegativeInfinity, restore = 0;
        bool changesBpm = false;
        foreach (var slider in converted.Sliders)
        {
            double head = OsuBeatmapWriter.QuantizeTime(slider.StartTimeMs);
            if (!heads.TryAdd(head, slider.BeatLengthMs) && Math.Abs(heads[head] - slider.BeatLengthMs) > 1e-9)
                throw new InvalidDataException(L.Get("aspire.bpmCollision"));
            double baseBeat = source.At(head).BeatLengthMs;
            if (source.At(slider.StartTimeMs).BeatLengthMs != baseBeat)
                throw new InvalidDataException(L.Get("core.writer.bpmBoundary"));
            changesBpm |= Math.Abs(baseBeat - slider.BeatLengthMs) > 1e-9;
            double end = Math.Ceiling(slider.StartTimeMs + slider.DurationMs);
            if (head > lastHead) { lastHead = head; restore = end; }
            else if (head == lastHead) restore = Math.Max(restore, end);
        }
        if (!changesBpm) return document;

        var result = document.DeepClone();
        if (result.TimingPoints.Count == 0)
            result.TimingPoints.Add(new() { TimeMs = document.TimingOffsetMs, BeatLengthMs = document.BeatLengthMs });
        var original = result.TimingPoints.OrderBy(p => p.TimeMs).ThenBy(p => p.Uninherited ? 0 : 1).ThenBy(p => p.SourceOrder).ToArray();
        var replaced = new HashSet<double>();
        var generated = new List<TimingPoint>();
        int index = 0;
        TimingPoint template = original[0];
        var times = ObjectTimes(document, converted, heads.Keys);
        foreach (var (time, beatLength) in RedLines(source, original, heads, times, restore))
        {
            while (index < original.Length && original[index].TimeMs <= time) template = original[index++];
            var state = source.At(time);
            var red = template.DeepClone();
            red.TimeMs = time; red.Uninherited = true; red.BeatLengthMs = beatLength;
            red.Meter = state.Meter; red.OriginalLine = null; red.SourceOrder = int.MaxValue - 1;
            replaced.Add(time);
            generated.Add(red);
            // Between heads the red line already supplies default SV and tick generation.
            if (heads.ContainsKey(time) || !state.GenerateTicks || state.SliderVelocityMultiplier != 1 || template.TimeMs == time)
            {
                var green = red.DeepClone();
                green.Uninherited = false; green.BeatLengthMs = state.GenerateTicks ? -100 / state.SliderVelocityMultiplier : double.NaN;
                green.SourceOrder = int.MaxValue;
                generated.Add(green);
            }
        }
        result.TimingPoints.RemoveAll(p => replaced.Contains(p.TimeMs));
        result.TimingPoints.AddRange(generated);
        return result;
    }

    private static HashSet<double> ObjectTimes(MapDocument document, CatchConversionResult converted, IEnumerable<double> heads)
    {
        var times = new HashSet<double>(heads);
        foreach (var item in converted.Objects)
            if (item.IsStandalone) times.Add(OsuBeatmapWriter.QuantizeTime(item.TimeMs));
        foreach (var slider in converted.Sliders)
        {
            double start = OsuBeatmapWriter.QuantizeTime(slider.StartTimeMs);
            for (int span = 1; span <= slider.SpanCount; span++)
                times.Add(start + slider.DurationMs * span / slider.SpanCount);
        }
        foreach (var shower in document.BananaShowers)
        {
            var (start, end) = OsuBeatmapWriter.BananaTimes(shower);
            times.Add(start); times.Add(end);
        }
        return times;
    }

    private static IEnumerable<(double Time, double BeatLength)> RedLines(TimingMap.Lookup source, TimingPoint[] original,
        Dictionary<double, double> heads, HashSet<double> times, double restore)
    {
        var occupied = new HashSet<double>();
        var kiaiTimes = new HashSet<double>();
        int kiai = 0;
        foreach (var point in original)
        {
            occupied.Add(Math.Truncate(point.TimeMs));
            if ((point.Effects & 1) != kiai) kiaiTimes.Add(point.TimeMs);
            kiai = point.Effects & 1;
        }
        times.UnionWith(kiaiTimes);
        bool restoreOnly = times.Add(restore);
        var points = times.Order().Select(time =>
        {
            var authored = source.At(time);
            double? required = time == restore ? authored.BeatLengthMs : null;
            if (heads.TryGetValue(time, out double beat)) required = beat;
            bool snapped = (time != restore || !restoreOnly) && GridDistance(time, authored) < 1;
            bool kiaiSnapped = kiaiTimes.Contains(time) && Aimod.IsCommonSnap(authored, time);
            return new SnapPoint(time, authored, required, snapped, kiaiSnapped);
        }).ToArray();

        var current = source.At(double.MinValue);
        for (int i = 0; i < points.Length; i++)
        {
            var point = points[i];
            var authored = point.Authored;
            if (authored.OffsetMs > current.OffsetMs && authored.OffsetMs <= point.Time) current = authored;
            if (point.Matches(current)) continue;

            // Keep a mandatory BPM change at the head unless a precise grid origin covers a longer run.
            int end = i;
            var best = current;
            if (point.RequiredBeat is double required && Math.Abs(required - current.BeatLengthMs) > 1e-9)
                Consider(point.Time, required);
            foreach (int divisor in beatDivisors)
            {
                double step = Math.Floor((point.Time - authored.OffsetMs) * divisor / authored.BeatLengthMs);
                double offset = authored.OffsetMs + step * authored.BeatLengthMs / divisor;
                if (Math.Abs(offset - Math.Round(offset)) < 1e-7) offset = Math.Round(offset);
                double ms = Math.Truncate(offset);
                if (offset > point.Time || ms <= Math.Truncate(current.OffsetMs) || occupied.Contains(ms) || heads.ContainsKey(ms)) continue;
                Consider(offset, point.RequiredBeat ?? authored.BeatLengthMs);
                if (point.RequiredBeat is null && current.BeatLengthMs != authored.BeatLengthMs)
                    Consider(offset, current.BeatLengthMs);
            }
            // A dense run can occupy every earlier grid origin. The transition itself can anchor a red/green pair.
            if (end == i && point.KiaiSnapped) Consider(point.Time, point.RequiredBeat ?? authored.BeatLengthMs);
            if (end == i) continue;
            current = best;
            yield return (best.OffsetMs, best.BeatLengthMs);
            i = end - 1;

            void Consider(double offset, double beatLength)
            {
                var candidate = authored with { OffsetMs = offset, BeatLengthMs = beatLength };
                if (!point.Matches(candidate)) return;
                if (offset < point.Time)
                {
                    // Slider velocity is locked at the head. A shared origin may cover intervening edges
                    // only when they stay snapped and it does not cross the previous head.
                    int j = i - 1;
                    while (j >= 0 && points[j].Time >= Math.Truncate(offset))
                    {
                        if (points[j].RequiredBeat.HasValue || !points[j].Matches(candidate)) return;
                        j--;
                    }
                    if (j >= 0 && offset - points[j].Time <= Math.Max(50, current.BeatLengthMs / 8)
                        && GridDistance(points[j].Time, candidate) >= 2) return;
                }
                int stop = i + 1;
                while (stop < points.Length && points[stop].Authored.OffsetMs == authored.OffsetMs
                    && (point.Time >= authored.OffsetMs || points[stop].Time < authored.OffsetMs)
                    && points[stop].Matches(candidate)) stop++;
                // Restoring after a Kiai boundary can turn a straight eighth into a twelfth on an equally long grid.
                if (stop > end || stop == end && kiaiTimes.Contains(current.OffsetMs)
                    && !Aimod.IsCommonSnap(best, point.Time) && Aimod.IsCommonSnap(candidate, point.Time))
                { best = candidate; end = stop; }
            }
        }
    }

    private static readonly int[] beatDivisors = [1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 16];

    private readonly record struct SnapPoint(double Time, TimingState Authored, double? RequiredBeat, bool Snapped, bool KiaiSnapped)
    {
        public bool Matches(TimingState grid)
        {
            if (RequiredBeat is double beat && Math.Abs(beat - grid.BeatLengthMs) > 1e-9) return false;
            if (Snapped && GridDistance(Time, grid) >= 1) return false;
            if (!KiaiSnapped || grid.OffsetMs == Authored.OffsetMs && grid.BeatLengthMs == Authored.BeatLengthMs) return true;
            // Rounding a generated beat length for .osu can move a truncated subdivision back one millisecond.
            return Aimod.IsCommonSnap(grid with { BeatLengthMs = OsuBeatmapWriter.QuantizeBeatLength(grid.BeatLengthMs) }, Time);
        }
    }
}
